using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Windows;
using Microsoft.Win32.SafeHandles;

namespace CodeImp.DoomBuilder.IO
{
	internal static class SRB2UdmfConverter
	{
		private static readonly Dictionary<string, int> RecordSizes = new Dictionary<string, int>
		{
			{ "THINGS", 10 }, { "VERTEXES", 4 }, { "LINEDEFS", 14 }, { "SIDEDEFS", 30 }, { "SECTORS", 26 }
		};

		internal static bool CanConvert(BatchNodebuildMap map)
		{
			string name = map.MapName;
			return !map.IsUdmf && name.Length == 5 && name.StartsWith("MAP", StringComparison.Ordinal)
				&& name != "MAP00" && (IsDigit(name[3]) ? IsDigit(name[4])
					: IsLetter(name[3]) && (IsDigit(name[4]) || IsLetter(name[4])));
		}

		private static bool IsDigit(char c) => c >= '0' && c <= '9';
		private static bool IsLetter(char c) => c >= 'A' && c <= 'Z';
		internal static bool CanParallelize => Environment.ProcessorCount >= 4;

		internal static bool CanOverlapWadExports(string destination, IEnumerable<DataLocation> resources,
			CancellationToken cancellation)
		{
			if(!CanParallelize) return false;
			string output = null;
			try
			{
				foreach(DataLocation resource in resources)
				{
					cancellation.ThrowIfCancellationRequested();
					string pathroot = Path.GetPathRoot(resource.location);
					if(string.IsNullOrEmpty(pathroot) || (Path.DirectorySeparatorChar == '\\'
						&& (pathroot.Length == 1 || pathroot[pathroot.Length - 1] == ':'))) return false;
					if(resource.type != DataLocation.RESOURCE_DIRECTORY)
					{
						if(!File.Exists(resource.location) || (File.GetAttributes(resource.location) & FileAttributes.ReparsePoint) != 0)
							return false;
						continue;
					}

					output = output ?? ResolveLocalDirectory(destination);
					string root = ResolveLocalDirectory(resource.location);
					if(output == null || root == null || string.Equals(root, output, StringComparison.OrdinalIgnoreCase)
						|| output.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
						|| ContainsLinkedEntries(resource.location, cancellation)) return false;
				}
				return true;
			}
			catch(IOException) { return false; }
			catch(UnauthorizedAccessException) { return false; }
			catch(ArgumentException) { return false; }
			catch(NotSupportedException) { return false; }
		}

		private static bool ContainsLinkedEntries(string path, CancellationToken cancellation)
		{
			var directories = new Stack<DirectoryInfo>();
			directories.Push(new DirectoryInfo(path));
			while(directories.Count > 0)
			{
				cancellation.ThrowIfCancellationRequested();
				foreach(FileSystemInfo entry in directories.Pop().EnumerateFileSystemInfos())
				{
					if((entry.Attributes & FileAttributes.ReparsePoint) != 0) return true;
					if(entry is DirectoryInfo directory) directories.Push(directory);
				}
			}
			return false;
		}

		private const uint FileFlagBackupSemantics = 0x02000000;
		private const uint VolumeNameGuid = 1;

		private static string ResolveLocalDirectory(string path)
		{
			if(Environment.OSVersion.Platform != PlatformID.Win32NT) return null;
			using(SafeFileHandle handle = CreateFile(Path.GetFullPath(path), 0, FileShare.ReadWrite | FileShare.Delete,
				IntPtr.Zero, FileMode.Open, FileFlagBackupSemantics, IntPtr.Zero))
			{
				if(handle.IsInvalid) return null;
				var resolved = new StringBuilder(512);
				uint length = GetFinalPathNameByHandle(handle, resolved, (uint)resolved.Capacity, VolumeNameGuid);
				return length > 0 && length < resolved.Capacity ? resolved.ToString().TrimEnd(Path.DirectorySeparatorChar) : null;
			}
		}

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
		private static extern SafeFileHandle CreateFile(string path, uint access, FileShare share, IntPtr security,
			FileMode disposition, uint flags, IntPtr template);

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
		private static extern uint GetFinalPathNameByHandle(SafeFileHandle handle, StringBuilder path, uint length, uint flags);

		internal sealed class StagedWad : IDisposable
		{
			private readonly string path;
			private readonly string destination;
			private readonly string name;
			internal readonly bool Warning;

			internal StagedWad(string path, string destination, string name, bool warning)
			{
				this.path = path;
				this.destination = destination;
				this.name = name;
				Warning = warning;
			}

			internal string Save(CancellationToken cancellation)
			{
				cancellation.ThrowIfCancellationRequested();
				return PublishFile(path, destination, name);
			}

			public void Dispose() => CleanUp(null, path);
		}

		internal static string ConvertWad(BatchNodebuildMap map, string game, IEnumerable<DataLocation> resources,
			string destination, CancellationToken cancellation, out bool warning)
		{
			using(StagedWad staged = StageWad(map, game, resources, destination, cancellation))
			{
				warning = staged.Warning;
				return staged.Save(cancellation);
			}
		}

		internal static StagedWad StageWad(BatchNodebuildMap map, string game, IEnumerable<DataLocation> resources,
			string destination, CancellationToken cancellation)
		{
			cancellation.ThrowIfCancellationRequested();
			string staged = StagingPath(destination);
			string work = CreateWorkDirectory();
			try
			{
				string output = ConvertMap(map, map.FilePath, game, resources, work, cancellation, out bool warning);
				File.Copy(output, staged);
				cancellation.ThrowIfCancellationRequested();
				return new StagedWad(staged, destination, map.MapName + ".wad", warning);
			}
			catch
			{
				CleanUp(null, staged);
				throw;
			}
			finally
			{
				CleanUp(work, null);
			}
		}

		internal static (string Output, string Backup, HashSet<string> Warnings) ConvertPackage(string path,
			IReadOnlyList<BatchNodebuildMap> maps, string game, IEnumerable<DataLocation> resources,
			string destination, bool replace, IProgress<string> progress, CancellationToken cancellation)
		{
			cancellation.ThrowIfCancellationRequested();
			if(replace && (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0)
				throw new IOException("The original PK3 is read-only. You can save a copy.");

			string staged = StagingPath(replace ? Path.GetDirectoryName(path) : destination);
			string work = CreateWorkDirectory();
			var warnings = new HashSet<string>(StringComparer.Ordinal);
			try
			{
				byte[] original = replace ? BatchNodebuildEngine.HashFile(path) : null;
				using(FileStream input = File.OpenRead(path))
				using(var package = new ZipArchive(input, ZipArchiveMode.Read))
				{
					var entries = maps.GroupBy(map => map.ArchiveEntry, StringComparer.Ordinal).Select((entry, index) =>
					{
						cancellation.ThrowIfCancellationRequested();
						string entryWork = Path.Combine(work, "entry-" + index);
						Directory.CreateDirectory(entryWork);
						string sourceWad = Path.Combine(entryWork, "original.wad");
						BatchNodebuildPackage.ExtractWad(package, entry.Key, sourceWad);
						return (Name: entry.Key, Work: entryWork, Source: sourceWad, Maps: entry.ToArray());
					}).ToArray();
					var jobs = entries.SelectMany(entry => entry.Maps.Select((map, index) =>
						(Map: map, Source: entry.Source, Work: Path.Combine(entry.Work, "map-" + index)))).ToArray();
					var exports = new (string Output, bool Warning, Exception Error)[jobs.Length];
					var options = new ParallelOptions { MaxDegreeOfParallelism = CanParallelize ? 2 : 1, CancellationToken = cancellation };
					object progressLock = new object();
					Parallel.For(0, jobs.Length, options, (index, loop) =>
					{
						var job = jobs[index];
						try
						{
							lock(progressLock)
							{
								cancellation.ThrowIfCancellationRequested();
								progress?.Report("Converting " + job.Map.MapName + " in " + Path.GetFileName(path) + "...");
							}
							cancellation.ThrowIfCancellationRequested();
							Directory.CreateDirectory(job.Work);
							string output = ConvertMap(job.Map, job.Source, game, resources, job.Work, cancellation, out bool warning);
							exports[index] = (output, warning, null);
						}
						catch(Exception ex) when(!(ex is OperationCanceledException))
						{
							exports[index].Error = ex;
							loop.Break();
						}
					});

					var replacements = new Dictionary<string, string>(StringComparer.Ordinal);
					int jobIndex = 0;
					foreach(var entry in entries)
					{
						cancellation.ThrowIfCancellationRequested();
						var convertedMaps = new Dictionary<string, string>(StringComparer.Ordinal);
						foreach(BatchNodebuildMap map in entry.Maps)
						{
							var export = exports[jobIndex++];
							if(export.Error != null)
								throw new InvalidDataException(map.MapName + " in " + entry.Name + " could not be converted. " + export.Error.Message, export.Error);
							convertedMaps.Add(map.MapName, export.Output);
							if(export.Warning) warnings.Add(map.Key);
						}

						string rebuilt = Path.Combine(entry.Work, "converted-entry.wad");
						WriteConvertedEntry(entry.Source, rebuilt, convertedMaps);
						replacements.Add(entry.Name, rebuilt);
					}

					cancellation.ThrowIfCancellationRequested();
					progress?.Report("Verifying " + Path.GetFileName(path) + "...");
					BatchNodebuildPackage.WriteReplacedCopy(path, staged, replacements);
				}

				cancellation.ThrowIfCancellationRequested();
				if(!replace) return (PublishFile(staged, destination, Path.GetFileName(path)), null, warnings);
				lock(BatchNodebuildEngine.SourceCommitLock)
				{
					if(!BatchNodebuildEngine.HashesEqual(original, BatchNodebuildEngine.HashFile(path)))
						throw new IOException("The original PK3 changed during conversion. Add it again and retry.");
					string backup = BatchNodebuildEngine.CreateUniqueBackupPath(path, "udmf");
					cancellation.ThrowIfCancellationRequested();
					File.Replace(staged, path, backup, true);
					return (path, backup, warnings);
				}
			}
			finally
			{
				CleanUp(work, staged);
			}
		}

		private static string ConvertMap(BatchNodebuildMap map, string sourceWad, string game,
			IEnumerable<DataLocation> resources, string work, CancellationToken cancellation, out bool warning)
		{
			if(!CanConvert(map)) throw new InvalidDataException("This map needs a binary SRB2 map slot such as MAP01 or MAPA0.");
			cancellation.ThrowIfCancellationRequested();
			string input = Path.Combine(work, "binary.wad");
			var counts = CopyBinaryMap(sourceWad, map.MapName, input, out bool hasNodes);
			if(!hasNodes)
				input = BuildNodes(map.MapName, input, Path.Combine(work, "binary-nodes.wad"), false);

			byte[] textmap = RunGame(game, map, input, work, resources, cancellation, out warning);
			ValidateTextmap(textmap, counts);
			cancellation.ThrowIfCancellationRequested();
			string converted = Path.Combine(work, "udmf.wad");
			using(WAD wad = new WAD(converted))
			{
				wad.Insert(map.MapName, 0, 0);
				wad.Insert("TEXTMAP", 1, textmap.Length).Stream.Write(textmap, 0, textmap.Length);
				wad.Insert("ENDMAP", 2, 0);
				wad.WriteHeaders();
			}
			return BuildNodes(map.MapName, converted, Path.Combine(work, "converted.wad"), true);
		}

		private static void WriteConvertedEntry(string source, string output, Dictionary<string, string> replacements)
		{
			using(WAD original = new WAD(source, true))
			using(WAD rebuilt = new WAD(output))
			{
				var ranges = BatchNodebuildEngine.DiscoverMapRanges(original)
					.Where(range => !range.IsUdmf && replacements.ContainsKey(range.Name))
					.ToDictionary(range => range.StartIndex);
				if(ranges.Count != replacements.Count)
					throw new InvalidDataException("A selected map is missing or has changed format.");

				for(int i = 0; i < original.Lumps.Count; i++)
				{
					AppendLump(rebuilt, original.Lumps[i]);
					if(!ranges.TryGetValue(i, out var oldRange)) continue;
					using(WAD converted = new WAD(replacements[oldRange.Name], true))
					{
						var newRange = BatchNodebuildEngine.DiscoverMapRanges(converted)
							.SingleOrDefault(range => range.Name == oldRange.Name && range.IsUdmf);
						if(newRange == null) throw new InvalidDataException("The converted map " + oldRange.Name + " is missing.");
						for(int p = newRange.StartIndex + 1; p < newRange.EndIndex; p++) AppendLump(rebuilt, converted.Lumps[p]);

						for(int p = i + 1; p <= oldRange.EndIndex; p++)
						{
							Lump lump = original.Lumps[p];
							if(lump.Name == "SCRIPTS" || lump.Name == "DIALOGUE"
								|| lump.Name == "LIGHTS" || lump.Name == "MACROS") AppendLump(rebuilt, lump);
						}
						AppendLump(rebuilt, converted.Lumps[newRange.EndIndex]);
					}
					i = oldRange.EndIndex;
				}
				rebuilt.WriteHeaders();
			}
		}

		private static void AppendLump(WAD wad, Lump lump)
		{
			lump.CopyTo(wad.Insert(lump.Name, wad.Lumps.Count, lump.Length));
		}

		private static Dictionary<string, int> CopyBinaryMap(string source, string mapName, string output, out bool hasNodes)
		{
			using(WAD wad = new WAD(source, true))
			using(WAD copy = new WAD(output))
			{
				var range = BatchNodebuildEngine.DiscoverMapRanges(wad).SingleOrDefault(r => r.Name == mapName && !r.IsUdmf);
				if(range == null) throw new InvalidDataException("The selected binary map is missing or has changed format.");
				var counts = new Dictionary<string, int>();
				var lumps = new HashSet<string>(StringComparer.Ordinal);
				for(int i = range.StartIndex; i <= range.EndIndex; i++)
				{
					Lump lump = wad.Lumps[i];
					if(lump.Name == "BEHAVIOR") throw new InvalidDataException("Hexen maps need a different converter.");
					if(!lumps.Add(lump.Name)) throw new InvalidDataException("The source map contains duplicate " + lump.Name + " lumps.");
					if(RecordSizes.TryGetValue(lump.Name, out int size))
					{
						if(lump.Stream.Length % size != 0) throw new InvalidDataException("Invalid SRB2 " + lump.Name + " data.");
						counts.Add(lump.Name, (int)(lump.Stream.Length / size));
					}
					AppendLump(copy, lump);
				}
				copy.WriteHeaders();
				hasNodes = lumps.Contains("NODES") && lumps.Contains("SEGS") && lumps.Contains("SSECTORS");
				return counts;
			}
		}

		private static string BuildNodes(string mapName, string input, string output, bool udmf)
		{
			BatchNodebuildTool tool = BatchNodebuildForm.FindSafeNodebuilder(udmf);
			if(tool == null || !File.Exists(tool.Program)) throw new FileNotFoundException("UZB’s ZDBSP node builder is missing.");
			UdmfNodeInput original = null;
			if(udmf)
			{
				using(WAD wad = new WAD(input, true)) original = UdmfNodeInput.Capture(wad, mapName);
			}
			if(!BatchNodebuildEngine.RunNodebuilder(tool, mapName, input, output, out string messages))
				throw new InvalidDataException("ZDBSP could not build nodes. " + messages);
			if(original != null)
			{
				using(WAD wad = new WAD(output))
				{
					original.Restore(wad, mapName);
					wad.Compress();
				}
			}
			return output;
		}

		private static byte[] RunGame(string game, BatchNodebuildMap map, string input, string home,
			IEnumerable<DataLocation> resources, CancellationToken cancellation, out bool warning)
		{
			var arguments = new List<string>
			{
				"-home", Quote(home), "-logfile", "log-conversion.txt", "-writetextmap", "-software", "-win", "-nosound", "-nomusic",
				"-nomouse", "-nodiscord", "-noupload", "-warp", map.MapName.Substring(3), "+pauseifunfocused", "Off"
			};
			string gameDirectory = Path.GetDirectoryName(game);
			var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			var files = new List<string>();
			foreach(DataLocation resource in resources)
			{
				if(resource.type == DataLocation.RESOURCE_DIRECTORY && Directory.Exists(resource.location) && folders.Add(resource.location))
				{
					arguments.Add("-folder");
					arguments.Add(Quote(resource.location));
				}
				else if(File.Exists(resource.location) && (resource.type == DataLocation.RESOURCE_WAD || resource.type == DataLocation.RESOURCE_PK3))
					files.Add(resource.location);
			}
			files.Add(map.FilePath);
			arguments.Add("-file");
			foreach(string resource in files.Distinct(StringComparer.OrdinalIgnoreCase))
			{
				string name = Path.GetFileName(resource);
				if(IsBaseArchive(name) && File.Exists(Path.Combine(gameDirectory, name))) continue;
				arguments.Add(Quote(resource));
			}
			arguments.Add(Quote(input));

			var start = new ProcessStartInfo(game, string.Join(" ", arguments))
			{
				WorkingDirectory = gameDirectory,
				UseShellExecute = false,
				CreateNoWindow = true,
				WindowStyle = ProcessWindowStyle.Hidden,
				RedirectStandardOutput = true,
				RedirectStandardError = true
			};
			start.EnvironmentVariables["SDL_VIDEODRIVER"] = "dummy";
			start.EnvironmentVariables["SDL_RENDER_DRIVER"] = "software";
			var messages = new StringBuilder();
			DataReceivedEventHandler record = (sender, e) =>
			{
				if(string.IsNullOrEmpty(e.Data)) return;
				lock(messages)
				{
					if(messages.Length > 65536) messages.Remove(0, 32768);
					messages.AppendLine(e.Data);
				}
			};

			byte[] result = null;
			using(var process = new Process { StartInfo = start })
			{
				process.OutputDataReceived += record;
				process.ErrorDataReceived += record;
				if(!process.Start()) throw new InvalidOperationException("Could not start SRB2.");
				try
				{
					process.BeginOutputReadLine();
					process.BeginErrorReadLine();
					var watch = Stopwatch.StartNew();
					do
					{
						cancellation.ThrowIfCancellationRequested();
						result = TryReadExport(home);
						if(result != null) break;
					}
					while(!process.WaitForExit(100) && watch.Elapsed < TimeSpan.FromSeconds(45));
					if(result == null) result = TryReadExport(home);
				}
				finally
				{
					if(!process.HasExited)
					{
						try { process.Kill(); }
						catch(InvalidOperationException) { }
					}
					if(process.WaitForExit(2000)) process.WaitForExit();
				}
			}
			string[] diagnostics;
			lock(messages) diagnostics = messages.ToString().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
				.Concat(ReadDiagnostics(home)).ToArray();
			warning = diagnostics.Any(line => line.IndexOf("context drift", StringComparison.OrdinalIgnoreCase) >= 0
				|| line.IndexOf("texture", StringComparison.OrdinalIgnoreCase) >= 0 && line.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0);
			if(result == null)
			{
				string detail = diagnostics.LastOrDefault(line => line.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0);
				throw new InvalidOperationException("SRB2 did not export the map. Check that this is an SRB2 binary map and its resources are available."
					+ (detail == null ? "" : " " + detail));
			}
			return result;
		}

		private static bool IsBaseArchive(string name)
		{
			return name.Equals("srb2.pk3", StringComparison.OrdinalIgnoreCase) || name.Equals("zones.pk3", StringComparison.OrdinalIgnoreCase)
				|| name.Equals("characters.pk3", StringComparison.OrdinalIgnoreCase) || name.Equals("music.pk3", StringComparison.OrdinalIgnoreCase);
		}

		private static IEnumerable<string> ReadDiagnostics(string home)
		{
			foreach(string folder in new[] { home, Path.Combine(home, "srb2"), Path.Combine(home, ".srb2") })
			{
				string logs = Path.Combine(folder, "logs");
				var files = Directory.Exists(logs) ? Directory.EnumerateFiles(logs, "log*.txt").ToList() : new List<string>();
				files.Add(Path.Combine(folder, "log.txt"));
				foreach(string path in files)
				{
					if(!File.Exists(path)) continue;
					foreach(string line in File.ReadLines(path))
						if(line.IndexOf("warning", StringComparison.OrdinalIgnoreCase) >= 0
							|| line.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0
							|| line.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0) yield return line;
				}
			}
		}

		private static byte[] TryReadExport(string home)
		{
			foreach(string folder in new[] { home, Path.Combine(home, "srb2"), Path.Combine(home, ".srb2") })
			{
				string path = Path.Combine(folder, "TEXTMAP");
				if(!File.Exists(path)) continue;
				try
				{
					using(FileStream stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
					{
						if(stream.Length == 0) continue;
						using(var buffer = new MemoryStream())
						{
							stream.CopyTo(buffer);
							return buffer.ToArray();
						}
					}
				}
				catch(IOException) { }
			}
			return null;
		}

		private static string Quote(string path) => "\"" + path.Replace("\"", "\\\"") + (path.EndsWith("\\", StringComparison.Ordinal) ? "\\" : "") + "\"";

		private static void ValidateTextmap(byte[] bytes, Dictionary<string, int> counts)
		{
			var textmap = new UniversalParser();
			if(!textmap.InputConfiguration(Encoding.UTF8.GetString(bytes).Split('\n'))
				|| !textmap.Root.Any(entry => entry.Key == "namespace" && Equals(entry.Value, "srb2")))
				throw new InvalidDataException("The SRB2 export did not contain a valid UDMF TEXTMAP.");
			foreach(var entry in new[] { ("THINGS", "thing"), ("LINEDEFS", "linedef"), ("SIDEDEFS", "sidedef"), ("SECTORS", "sector") })
			{
				if(textmap.Root.Count(field => field.Key == entry.Item2) != counts[entry.Item1])
					throw new InvalidDataException("The export's " + entry.Item2 + " count differs from the selected map.");
			}
		}

		private static string PublishFile(string staged, string destination, string filename)
		{
			string name = Path.GetFileNameWithoutExtension(filename);
			string extension = Path.GetExtension(filename);
			for(int i = 1; ; i++)
			{
				string path = Path.Combine(destination, i == 1 ? filename : name + "-" + i + extension);
				try { File.Move(staged, path); return path; }
				catch(IOException) when(File.Exists(path) || Directory.Exists(path)) { }
			}
		}

		private static string StagingPath(string destination)
		{
			return Path.Combine(destination, ".uzb-udmf-" + Guid.NewGuid().ToString("N") + ".tmp");
		}

		private static string CreateWorkDirectory()
		{
			return Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "uzb-udmf-" + Guid.NewGuid().ToString("N"))).FullName;
		}

		private static void CleanUp(string work, string staged)
		{
			try
			{
				try { if(staged != null) File.Delete(staged); }
				finally { if(Directory.Exists(work)) Directory.Delete(work, true); }
			}
			catch(IOException ex) { General.WriteLogLine("Could not clean up UDMF conversion files: " + ex.Message); }
			catch(UnauthorizedAccessException ex) { General.WriteLogLine("Could not clean up UDMF conversion files: " + ex.Message); }
		}
	}
}
