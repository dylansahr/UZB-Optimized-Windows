using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Windows;

namespace CodeImp.DoomBuilder.IO
{
	// Keeps the editor's WAD working copy separate from the user's PK3 archive.
	internal sealed class MapPackageSession : IDisposable
	{
		private readonly string workdirectory;
		private readonly string workparent;
		private byte[] entryhash;
		internal string PackagePath { get; private set; }
		internal string ArchiveEntry { get; private set; }
		internal string WadPath { get; private set; }
		internal string SettingsPath { get { return GetSettingsPath(PackagePath, ArchiveEntry); } }

		internal static bool IsPackage(string path) { return BatchNodebuildPackage.IsPackage(path); }

		internal static string GetSettingsPath(string package, string entry)
		{
			// Separate settings for WADs with the same map slots in different folders.
			string name = Path.GetFileNameWithoutExtension(entry.Replace('/', Path.DirectorySeparatorChar));
			foreach(char invalid in Path.GetInvalidFileNameChars()) name = name.Replace(invalid, '_');
			if(name.Length > 64) name = name.Substring(0, 64);
			return Path.ChangeExtension(package, name + "." + MurmurHash2.Hash(entry).ToString("x8") + ".dbs");
		}

		internal MapPackageSession(string package, string entry, string parent)
		{
			PackagePath = Path.GetFullPath(package);
			ArchiveEntry = entry;
			workparent = Path.GetFullPath(parent).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
			workdirectory = Path.Combine(workparent, "uzb-pk3-map-" + Guid.NewGuid().ToString("N"));
			WadPath = Path.Combine(workdirectory, "map-" + MurmurHash2.Hash(PackagePath + "|" + ArchiveEntry).ToString("x8") + ".wad");
			Directory.CreateDirectory(workdirectory);
			try
			{
				using(FileStream input = File.OpenRead(PackagePath))
				using(ZipArchive archive = new ZipArchive(input, ZipArchiveMode.Read))
				{
					ZipArchiveEntry selected = FindEntry(archive);
					using(Stream source = selected.Open())
					using(FileStream output = File.Create(WadPath)) source.CopyTo(output);
					File.SetLastWriteTimeUtc(WadPath, selected.LastWriteTime.UtcDateTime);
				}
				entryhash = BatchNodebuildEngine.HashFile(WadPath);
				if(File.Exists(SettingsPath)) File.Copy(SettingsPath, Path.ChangeExtension(WadPath, ".dbs"));
			}
			catch { Dispose(); throw; }
		}

		private ZipArchiveEntry FindEntry(ZipArchive archive)
		{
			var matches = archive.Entries.Where(e => string.Equals(e.FullName, ArchiveEntry, StringComparison.OrdinalIgnoreCase)).ToList();
			if(matches.Count != 1 || matches[0].FullName != ArchiveEntry
				|| !string.Equals(Path.GetExtension(matches[0].Name), ".wad", StringComparison.OrdinalIgnoreCase))
				throw new InvalidDataException("The selected map WAD is missing or has an ambiguous name in the PK3.");
			return matches[0];
		}

		internal void IncludeResources(MapOptions options)
		{
			if(!options.Resources.Any(r => string.Equals(r.location, PackagePath, StringComparison.OrdinalIgnoreCase)))
				options.Resources.Add(new DataLocation(DataLocation.RESOURCE_PK3, PackagePath, false, false, false, null));
		}

		internal string GetAutosavePath(string mapname)
		{
			return PackagePath + "." + MurmurHash2.Hash(ArchiveEntry).ToString("x8") + "." + mapname;
		}

		internal void Commit()
		{
			if((File.GetAttributes(PackagePath) & FileAttributes.ReadOnly) != 0)
				throw new IOException("The PK3 is read-only. Save a WAD copy with Save As, or make the PK3 writable.");
			string output = Path.Combine(Path.GetDirectoryName(PackagePath), ".uzb-map-" + Guid.NewGuid().ToString("N") + ".tmp");
			try
			{
				DateTime now = DateTime.Now;
				DateTime stamp = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second - now.Second % 2);
				byte[] packagehash = BatchNodebuildEngine.HashFile(PackagePath);
				byte[] replacementhash = BatchNodebuildEngine.HashFile(WadPath);
				File.Copy(PackagePath, output);
				using(FileStream file = File.Open(output, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
				using(ZipArchive archive = new ZipArchive(file, ZipArchiveMode.Update))
				{
					ZipArchiveEntry selected = FindEntry(archive);
					using(SHA256 sha = SHA256.Create())
					using(Stream original = selected.Open())
						if(!BatchNodebuildEngine.HashesEqual(entryhash, sha.ComputeHash(original)))
							throw new IOException("This map's WAD changed in the PK3 since it was opened. Save As a WAD to keep your edits, then reopen the PK3.");
					using(Stream target = selected.Open())
					using(FileStream source = File.OpenRead(WadPath))
					{
						target.SetLength(0);
						source.CopyTo(target);
					}
					selected.LastWriteTime = new DateTimeOffset(stamp);
				}
				BatchNodebuildPackage.VerifyPackage(PackagePath, output, new Dictionary<string, string> { { ArchiveEntry, WadPath } });
				if(!BatchNodebuildEngine.HashesEqual(packagehash, BatchNodebuildEngine.HashFile(PackagePath)))
					throw new IOException("The PK3 changed while saving. Your edits remain open; try saving again.");
				if(File.Exists(PackagePath + ".backup3")) File.Delete(PackagePath + ".backup3");
				if(File.Exists(PackagePath + ".backup2")) File.Move(PackagePath + ".backup2", PackagePath + ".backup3");
				if(File.Exists(PackagePath + ".backup1")) File.Move(PackagePath + ".backup1", PackagePath + ".backup2");
				File.Replace(output, PackagePath, PackagePath + ".backup1", true);
				entryhash = replacementhash;
				// Keep crash-recovery identity stable across extraction on the next open.
				try { File.SetLastWriteTime(WadPath, stamp); }
				catch(IOException ex) { General.WriteLogLine("Could not update PK3 working-copy timestamp: " + ex.Message); }
			}
			finally { if(File.Exists(output)) File.Delete(output); }
		}

		public void Dispose()
		{
			string path = Path.GetFullPath(workdirectory);
			if(!path.StartsWith(workparent, StringComparison.OrdinalIgnoreCase)
				|| !Path.GetFileName(path).StartsWith("uzb-pk3-map-", StringComparison.Ordinal))
				throw new IOException("Unexpected PK3 working directory.");
			if(Directory.Exists(path)) Directory.Delete(path, true);
		}
	}
}
