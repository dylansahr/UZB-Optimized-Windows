using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using SharpCompress.Archives;

namespace CodeImp.DoomBuilder
{
	internal sealed class FileIntegrityCatalog
	{
		internal const string EditorFile = "Builder.exe";
		private const string CatalogMagic = "UZBCAT01";
		private const int CatalogFooterSize = 44;
		private const int PackageFooterSize = 64;
		private const int MaxArchiveSize = 128 * 1024 * 1024;

		private readonly string directory;
		private readonly byte[] catalogDigest;
		private readonly byte[] editorTrailer;
		private readonly string archiveHash;
		private readonly Dictionary<string, Entry> files;

		internal Version Version { get; }
		internal int Preview { get; }
		internal int FileCount => files.Count;

		private FileIntegrityCatalog(string directory, Version version, int preview, string archiveHash,
			byte[] catalogDigest, byte[] editorTrailer, Dictionary<string, Entry> files)
		{
			this.directory = directory;
			this.archiveHash = archiveHash;
			this.catalogDigest = catalogDigest;
			this.editorTrailer = editorTrailer;
			this.files = files;
			Version = version;
			Preview = preview;
		}

		internal static FileIntegrityCatalog Read(string editorPath, Version expectedVersion)
		{
			using(var input = new BinaryReader(File.OpenRead(editorPath)))
			{
				var file = input.BaseStream;
				if(file.Length <= CatalogFooterSize)
					throw new InvalidDataException("This build has no file integrity catalog.");
				file.Position = file.Length - CatalogFooterSize;
				if(Encoding.ASCII.GetString(input.ReadBytes(8)) != CatalogMagic)
					throw new InvalidDataException("This build has no file integrity catalog.");
				int size = input.ReadInt32();
				if(size <= 0 || size > 2 * 1024 * 1024 || size >= file.Length - CatalogFooterSize)
					throw InvalidCatalog();
				byte[] digest = input.ReadBytes(32);
				long baseLength = file.Length - CatalogFooterSize - size;
				file.Position = baseLength;
				byte[] trailer = input.ReadBytes(size + CatalogFooterSize);
				using(var hash = SHA256.Create())
					if(!hash.ComputeHash(trailer, 0, size).SequenceEqual(digest)) throw InvalidCatalog();

				var entries = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
				string[] rows = Encoding.UTF8.GetString(trailer, 0, size).Split('\n');
				string[] header = rows[0].Split('\t');
				if(header.Length != 3 || !System.Version.TryParse(header[0], out Version version) || version != expectedVersion ||
					!int.TryParse(header[1], NumberStyles.None, CultureInfo.InvariantCulture, out int preview) ||
					preview <= 0 || !IsHash(header[2])) throw InvalidCatalog();
				for(int index = 1; index < rows.Length; index++)
				{
					string[] fields = rows[index].Split('\t');
					if(fields.Length != 3 || !long.TryParse(fields[0], NumberStyles.None, CultureInfo.InvariantCulture, out long length) ||
						!IsHash(fields[1]) || !IsRelativeFile(fields[2]) || entries.ContainsKey(fields[2])) throw InvalidCatalog();
					entries.Add(fields[2], new Entry(fields[2], length, fields[1]));
				}
				if(!entries.TryGetValue(EditorFile, out Entry editor) || editor.Length != baseLength || entries.Count < 2)
					throw InvalidCatalog();

				return new FileIntegrityCatalog(Path.GetDirectoryName(Path.GetFullPath(editorPath)), version, preview,
					header[2], digest, trailer, entries);
			}
		}

		private static InvalidDataException InvalidCatalog() => new InvalidDataException("The file integrity catalog is damaged.");

		private static bool IsHash(string hash) => hash.Length == 64 && hash.All(Uri.IsHexDigit);

		private static bool IsRelativeFile(string path)
		{
			return path.Split('/').All(part => part.Length > 0 && part[part.Length - 1] != '.' &&
				part[part.Length - 1] != ' ' && part.IndexOfAny(Path.GetInvalidFileNameChars()) == -1);
		}

		private string GetFilePath(Entry entry)
		{
			string path = directory;
			foreach(string part in entry.Path.Split('/'))
			{
				path = Path.Combine(path, part);
				try
				{
					if((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
						throw new IOException("The path is redirected. Move the installation file to its original location.");
				}
				catch(FileNotFoundException) { }
				catch(DirectoryNotFoundException) { }
			}
			return path;
		}

		internal List<Finding> Check(IProgress<int> progress, CancellationToken cancel)
		{
			var findings = new List<Finding>();
			int done = 0;
			using(var sha = SHA256.Create())
			{
				foreach(Entry entry in files.Values)
				{
					cancel.ThrowIfCancellationRequested();
					try
					{
						using(FileStream stream = File.OpenRead(GetFilePath(entry)))
							if(!Matches(stream, entry, sha, cancel)) findings.Add(new Finding(entry, "Changed"));
					}
					catch(FileNotFoundException) { findings.Add(new Finding(entry, "Missing")); }
					catch(DirectoryNotFoundException) { findings.Add(new Finding(entry, "Missing")); }
					catch(Exception ex) when(IsAccessError(ex)) { findings.Add(new Finding(entry, ex.Message, false)); }
					done++;
					if(done % 16 == 0 || done == files.Count) progress?.Report(done);
				}
			}
			return findings;
		}

		private bool Matches(Stream file, Entry entry, SHA256 sha, CancellationToken cancel)
		{
			if(!entry.IsEditor) return file.Length == entry.Length && MatchesHash(sha.ComputeHash(file), entry.Hash);
			// Builder carries its catalog after the original executable bytes.
			if(file.Length != entry.Length + editorTrailer.Length) return false;
			using(var editorHash = SHA256.Create())
			using(var hashStream = new CryptoStream(Stream.Null, editorHash, CryptoStreamMode.Write))
			{
				CopyBytes(file, hashStream, entry.Length, cancel);
				hashStream.FlushFinalBlock();
				if(!MatchesHash(editorHash.Hash, entry.Hash)) return false;
			}
			using(var reader = new BinaryReader(file, Encoding.UTF8, true))
				return reader.ReadBytes(editorTrailer.Length).SequenceEqual(editorTrailer);
		}

		private static bool MatchesHash(byte[] bytes, string expected) =>
			string.Equals(BitConverter.ToString(bytes).Replace("-", ""), expected, StringComparison.OrdinalIgnoreCase);

		private static void CopyBytes(Stream source, Stream destination, long remaining, CancellationToken cancel)
		{
			byte[] buffer = new byte[65536];
			while(remaining > 0)
			{
				cancel.ThrowIfCancellationRequested();
				int count = source.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
				if(count == 0) throw new EndOfStreamException("The repair data is incomplete.");
				destination.Write(buffer, 0, count);
				remaining -= count;
			}
		}

		internal bool IsMatchingInstaller(Stream installer)
		{
			using(var reader = new BinaryReader(installer, Encoding.UTF8, true))
			{
				if(installer.Length <= PackageFooterSize) return false;
				installer.Position = installer.Length - PackageFooterSize;
				if(Encoding.ASCII.GetString(reader.ReadBytes(8)) != "UZBPKG01") return false;
				installer.Position += 24;
				return reader.ReadBytes(32).SequenceEqual(catalogDigest);
			}
		}

		internal Dictionary<string, string> Repair(Stream installer, IEnumerable<Finding> findings,
			IProgress<int> progress, CancellationToken cancel)
		{
			if(!IsMatchingInstaller(installer))
				throw new InvalidDataException("Choose the installer for UZB Preview " + Preview + ".");
			long dataEnd = installer.Length - PackageFooterSize;
			long archiveOffset, archiveSize, editorOffset;
			using(var reader = new BinaryReader(installer, Encoding.UTF8, true))
			{
				installer.Position = dataEnd + 8;
				archiveOffset = reader.ReadInt64();
				archiveSize = reader.ReadInt64();
				editorOffset = reader.ReadInt64();
			}
			long editorSize = files[EditorFile].Length + editorTrailer.Length;
			if(archiveSize <= 0 || archiveSize > MaxArchiveSize || archiveOffset <= 0 ||
				archiveOffset > dataEnd - archiveSize || editorOffset <= 0 || editorOffset > dataEnd - editorSize)
				throw new InvalidDataException("The installer repair index is damaged.");

			var needed = findings.Where(f => f.Repairable).ToDictionary(f => f.File.Path, f => f.File, StringComparer.OrdinalIgnoreCase);
			var failures = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			int done = 0;
			using(var payload = new MemoryStream((int)archiveSize))
			using(var sha = SHA256.Create())
			{
				installer.Position = archiveOffset;
				CopyBytes(installer, payload, archiveSize, cancel);
				payload.Position = 0;
				// The running build pins the archive hash. Authenticate it before opening the archive.
				if(!MatchesHash(sha.ComputeHash(payload), archiveHash))
					throw new InvalidDataException("The installer repair data failed verification.");
				payload.Position = 0;
				if(needed.TryGetValue(EditorFile, out Entry editor))
				{
					installer.Position = editorOffset;
					RestoreFile(editor, target => CopyBytes(installer, target, editorSize, cancel), failures, cancel);
					needed.Remove(EditorFile);
					progress?.Report(++done);
				}

				using(var archive = ArchiveFactory.Open(payload))
				using(var reader = archive.ExtractAllEntries())
				{
					while(needed.Count > 0 && reader.MoveToNextEntry())
					{
						cancel.ThrowIfCancellationRequested();
						if(reader.Entry.IsDirectory || !needed.TryGetValue(reader.Entry.Key.Replace('\\', '/'), out Entry entry))
							continue;
						RestoreFile(entry, target => reader.WriteEntryTo(target), failures, cancel);
						needed.Remove(entry.Path);
						progress?.Report(++done);
					}
				}
			}
			foreach(string missing in needed.Keys) failures.Add(missing, "The installer does not contain this file.");
			return failures;
		}

		private void RestoreFile(Entry entry, Action<Stream> extract, Dictionary<string, string> failures, CancellationToken cancel)
		{
			string temporary = null;
			try
			{
				string destination = GetFilePath(entry);
				string parent = Path.GetDirectoryName(destination);
				Directory.CreateDirectory(parent);
				temporary = Path.Combine(parent, ".uzb-repair-" + Guid.NewGuid().ToString("N") + ".tmp");
				using(var file = File.Open(temporary, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
				using(var sha = SHA256.Create())
				{
					extract(file);
					file.Position = 0;
					if(!Matches(file, entry, sha, cancel)) throw new InvalidDataException("The replacement failed verification.");
				}

				cancel.ThrowIfCancellationRequested();
				GetFilePath(entry);
				if(File.Exists(destination)) File.Replace(temporary, destination, null);
				else File.Move(temporary, destination);
				temporary = null;
			}
			catch(Exception ex) when(IsAccessError(ex) || ex is InvalidDataException) { failures.Add(entry.Path, ex.Message); }
			finally
			{
				if(temporary != null)
				{
					try { File.Delete(temporary); }
					catch(Exception ex) when(IsAccessError(ex)) { }
				}
			}
		}

		internal static bool IsAccessError(Exception error) =>
			error is IOException || error is UnauthorizedAccessException || error is System.Security.SecurityException;

		internal sealed class Entry
		{
			internal readonly string Path;
			internal readonly long Length;
			internal readonly string Hash;
			internal bool IsEditor => string.Equals(Path, EditorFile, StringComparison.OrdinalIgnoreCase);

			internal Entry(string path, long length, string hash)
			{
				Path = path;
				Length = length;
				Hash = hash;
			}
		}

		internal sealed class Finding
		{
			internal readonly Entry File;
			internal readonly string Status;
			internal readonly bool Repairable;

			internal Finding(Entry file, string status, bool repairable = true)
			{
				File = file;
				Status = status;
				Repairable = repairable;
			}
		}
	}
}
