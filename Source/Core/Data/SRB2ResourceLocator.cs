using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using CodeImp.DoomBuilder.IO;
using Microsoft.Win32;

namespace CodeImp.DoomBuilder.Data
{
	internal static class SRB2ResourceLocator
	{
		internal const string ArchiveName = "srb2.pk3";
		private const string InstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Sonic Robo Blast 2 v2.2_is1";

		private static readonly ConcurrentDictionary<string, (long Length, DateTime Modified, bool IsBaseArchive)> archiveChecks =
			new ConcurrentDictionary<string, (long, DateTime, bool)>(StringComparer.OrdinalIgnoreCase);

		internal static bool IsSupported(Configuration config)
		{
			return config.ReadSetting("srb2resourcefinder", config.ReadSetting("autoloadsrb2resources", false));
		}

		internal static bool IsBaseResource(DataLocation location)
		{
			return location.type == DataLocation.RESOURCE_PK3
				&& string.Equals(Path.GetFileName(location.location), ArchiveName, StringComparison.OrdinalIgnoreCase);
		}

		internal static string Find(string gameFolder, string testProgram, string searchFolder = null)
		{
			var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach(string candidate in GetCandidateFolders(gameFolder, testProgram, searchFolder))
			{
				string directory = candidate?.Trim().Trim('"');
				if(!Directory.Exists(directory)) continue;

				string path = Path.GetFullPath(Path.Combine(directory, ArchiveName));
				if(visited.Add(path) && IsBaseArchive(path)) return path;
			}
			return null;
		}

		private static IEnumerable<string> GetCandidateFolders(string gameFolder, string testProgram, string searchFolder)
		{
			yield return gameFolder;
			if(File.Exists(testProgram)) yield return Path.GetDirectoryName(testProgram);
			yield return searchFolder;
			yield return Environment.GetEnvironmentVariable("SRB2WADDIR");
			yield return General.AppPath;

			if(Path.DirectorySeparatorChar != '\\') yield break;

			foreach(RegistryHive hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
			{
				yield return ReadInstallFolder(hive, RegistryView.Registry32);
				if(Environment.Is64BitOperatingSystem) yield return ReadInstallFolder(hive, RegistryView.Registry64);
			}

			string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			var roots = new List<string>
			{
				profile,
				Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
				Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
				Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
			};
			if(!string.IsNullOrEmpty(profile))
			{
				roots.Add(Path.Combine(profile, "Games"));
				roots.Add(Path.Combine(profile, "Downloads"));
			}
			foreach(string root in roots)
			{
				if(string.IsNullOrEmpty(root)) continue;

				yield return Path.Combine(root, "SRB2 v2.2");
				yield return Path.Combine(root, "Sonic Robo Blast 2");
				yield return Path.Combine(root, "SRB2");
			}
			yield return Path.Combine(Path.GetPathRoot(Environment.SystemDirectory), "games", "srb2");
		}

		private static string ReadInstallFolder(RegistryHive hive, RegistryView view)
		{
			try
			{
				using(RegistryKey root = RegistryKey.OpenBaseKey(hive, view))
				using(RegistryKey key = root.OpenSubKey(InstallKey))
					return key?.GetValue("InstallLocation") as string;
			}
			catch(Exception e) when(e is IOException || e is UnauthorizedAccessException || e is SecurityException)
			{
				return null;
			}
		}

		internal static bool IsBaseArchive(string path)
		{
			if(!string.Equals(Path.GetFileName(path), ArchiveName, StringComparison.OrdinalIgnoreCase)) return false;
			try
			{
				var file = new FileInfo(path);
				if(!file.Exists) return false;

				long length = file.Length;
				DateTime modified = file.LastWriteTimeUtc;
				if(archiveChecks.TryGetValue(path, out var previous) && previous.Length == length && previous.Modified == modified)
					return previous.IsBaseArchive;

				using(var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
				using(var archive = new ZipArchive(stream, ZipArchiveMode.Read))
				{
					bool hasPalette = HasLump(archive, "PLAYPAL");
					bool hasColorMap = HasLump(archive, "COLORMAP");
					bool isBaseArchive = hasPalette && hasColorMap;
					archiveChecks[path] = (length, modified, isBaseArchive);
					return isBaseArchive;
				}
			}
			catch(Exception e) when(e is InvalidDataException || e is IOException || e is UnauthorizedAccessException || e is SecurityException)
			{
				return false;
			}
		}

		private static bool HasLump(ZipArchive archive, string name) => archive.GetEntry(name) != null ||
			archive.Entries.Any(entry => string.Equals(entry.FullName, name, StringComparison.OrdinalIgnoreCase));
	}
}
