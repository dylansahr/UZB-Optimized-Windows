using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;

namespace CodeImp.DoomBuilder.Windows
{
	internal static class BatchNodebuildPackage
	{
		internal static bool IsPackage(string path)
		{
			return string.Equals(Path.GetExtension(path), ".pk3", StringComparison.OrdinalIgnoreCase);
		}

		internal static List<BatchNodebuildMap> DiscoverMaps(string path)
		{
			return ReadMaps(path, null);
		}

		internal static List<BatchNodebuildMap> ReadMaps(string path, Action<string, string> readwad)
		{
			string temporarywad = Path.GetTempFileName();
			try
			{
				var maps = new List<BatchNodebuildMap>();
				using(FileStream input = File.OpenRead(path))
				using(ZipArchive package = new ZipArchive(input, ZipArchiveMode.Read))
				{
					var entries = package.Entries.Where(entry => string.Equals(Path.GetExtension(entry.Name), ".wad", StringComparison.OrdinalIgnoreCase))
						.ToLookup(entry => entry.FullName, StringComparer.OrdinalIgnoreCase);
					foreach(var group in entries)
					{
						if(group.Count() != 1) throw new InvalidDataException("The PK3 has more than one entry named " + group.Key + ".");
						ExtractWad(group.First(), temporarywad);
						List<BatchNodebuildMap> wadmaps = BatchNodebuildEngine.DiscoverMaps(temporarywad, true);
						if(wadmaps.Count > 0 && readwad != null) readwad(group.Key, temporarywad);
						foreach(BatchNodebuildMap map in wadmaps)
							maps.Add(new BatchNodebuildMap(path, map.MapName, map.IsUdmf, group.Key));
					}
				}
				return maps;
			}
			finally { File.Delete(temporarywad); }
		}

		internal static bool Process(string path, List<BatchNodebuildMap> maps, BatchNodebuildRequest request,
			BackgroundWorker worker, out bool changed, out string backup, out string error,
			out bool canceled, out int restored)
		{
			changed = false;
			backup = string.Empty;
			error = string.Empty;
			canceled = false;
			restored = 0;
			string work = Path.Combine(Path.GetTempPath(), "uzb-pk3-" + Guid.NewGuid().ToString("N"));
			string output = Path.Combine(Path.GetDirectoryName(path), ".uzb-" + Guid.NewGuid().ToString("N") + ".tmp");

			try
			{
				if((File.GetAttributes(path) & FileAttributes.ReadOnly) != 0)
					throw new InvalidOperationException("The PK3 is marked read-only.");
				byte[] originalhash = BatchNodebuildEngine.HashFile(path);
				Directory.CreateDirectory(work);
				var replacements = new Dictionary<string, string>(StringComparer.Ordinal);
				using(FileStream input = File.OpenRead(path))
				using(ZipArchive package = new ZipArchive(input, ZipArchiveMode.Read))
				{
					int index = 0;
					var groups = maps.GroupBy(map => map.ArchiveEntry, StringComparer.Ordinal);
					foreach(var group in groups)
					{
						if(BatchNodebuildEngine.IsCancellationPending(worker))
						{
							canceled = true;
							return false;
						}
						string wadpath = Path.Combine(work, "entry-" + index++ + ".wad");
						ExtractWad(package, group.Key, wadpath);
						var selected = group.ToList();
						bool wadchanged;
						string unusedbackup, waderror;
						int wadrestored;
						if(!BatchNodebuildEngine.ProcessFile(wadpath, selected, request, false, worker,
							out wadchanged, out unusedbackup, out waderror, out canceled, out wadrestored))
						{
							error = group.Key + ": " + waderror;
							return false;
						}
						if(wadchanged) replacements.Add(group.Key, wadpath);
						restored += wadrestored;
					}
				}
				if(replacements.Count == 0) return true;

				WriteReplacedCopy(path, output, replacements);
				lock(BatchNodebuildEngine.SourceCommitLock)
				{
					if(BatchNodebuildEngine.IsCancellationPending(worker))
					{
						canceled = true;
						return false;
					}
					if(!BatchNodebuildEngine.HashesEqual(originalhash, BatchNodebuildEngine.HashFile(path)))
						throw new IOException("The source PK3 changed during the rebuild. Add it again and retry.");
					if(request.KeepBackups) backup = BatchNodebuildEngine.CreateUniqueBackupPath(path);
					File.Replace(output, path, request.KeepBackups ? backup : null, true);
				}
				changed = true;
				return true;
			}
			catch(Exception ex)
			{
				error = ex.Message;
				General.WriteLogLine("Batch node rebuild rejected " + path + ": " + ex.GetType().Name + ": " + ex.Message);
				return false;
			}
			finally
			{
				try
				{
					File.Delete(output);
					if(Directory.Exists(work)) Directory.Delete(work, true);
				}
				catch(Exception ex) { General.WriteLogLine("Unable to remove PK3 staging data: " + ex.Message); }
			}
		}

		private static ZipArchiveEntry FindWad(ZipArchive archive, string name)
		{
			var matches = archive.Entries.Where(entry => string.Equals(entry.FullName, name, StringComparison.OrdinalIgnoreCase)).ToList();
			if(matches.Count != 1 || matches[0].FullName != name
				|| !string.Equals(Path.GetExtension(matches[0].Name), ".wad", StringComparison.OrdinalIgnoreCase))
				throw new InvalidDataException("The PK3 entry " + name + " is missing or has an ambiguous name.");
			return matches[0];
		}

		internal static void ExtractWad(ZipArchive archive, string name, string path)
		{
			ExtractWad(FindWad(archive, name), path);
		}

		private static void ExtractWad(ZipArchiveEntry entry, string path)
		{
			using(Stream source = entry.Open())
			using(FileStream target = File.Create(path))
			{
				source.CopyTo(target);
				if(target.Length != entry.Length) throw new InvalidDataException("The PK3 entry " + entry.FullName + " is incomplete.");
			}
		}

		internal static void WriteReplacedCopy(string original, string output, Dictionary<string, string> replacements)
		{
			using(FileStream file = new FileStream(output, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
			{
				using(FileStream source = File.OpenRead(original)) source.CopyTo(file);
				file.Position = 0;
				using(var archive = new ZipArchive(file, ZipArchiveMode.Update))
				{
					foreach(var replacement in replacements)
					{
						using(Stream entry = FindWad(archive, replacement.Key).Open())
						using(FileStream wad = File.OpenRead(replacement.Value))
						{
							entry.SetLength(0);
							wad.CopyTo(entry);
						}
					}
				}
			}
			VerifyPackage(original, output, replacements);
		}

		internal static void VerifyPackage(string original, string output, Dictionary<string, string> replacements)
		{
			using(FileStream input = File.OpenRead(original))
			using(FileStream rebuilt = File.OpenRead(output))
			using(ZipArchive before = new ZipArchive(input, ZipArchiveMode.Read))
			using(ZipArchive after = new ZipArchive(rebuilt, ZipArchiveMode.Read))
			using(SHA256 sha = SHA256.Create())
			{
				if(before.Entries.Count != after.Entries.Count)
					throw new InvalidDataException("The rebuilt PK3 has a different number of entries.");
				for(int i = 0; i < before.Entries.Count; i++)
				{
					ZipArchiveEntry oldentry = before.Entries[i];
					ZipArchiveEntry newentry = after.Entries[i];
					if(oldentry.FullName != newentry.FullName)
						throw new InvalidDataException("The rebuilt PK3 changed the order or name of " + oldentry.FullName + ".");
					string replacement;
					using(Stream expected = replacements.TryGetValue(oldentry.FullName, out replacement)
						? File.OpenRead(replacement) : oldentry.Open())
					using(Stream actual = newentry.Open())
						if(!BatchNodebuildEngine.HashesEqual(sha.ComputeHash(expected), sha.ComputeHash(actual)))
							throw new InvalidDataException("The rebuilt PK3 did not preserve the expected data in " + oldentry.FullName + ".");
				}
			}
		}
	}
}
