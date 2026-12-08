using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeImp.DoomBuilder.IO;
using Microsoft.Win32.SafeHandles;

namespace CodeImp.DoomBuilder.Windows
{
	internal sealed class BatchMapDiscoveryResult
	{
		internal readonly List<BatchNodebuildMap> Maps = new List<BatchNodebuildMap>();
		internal readonly List<string> Messages = new List<string>();
	}

	internal static class BatchMapSources
	{
		private const string HistorySetting = "batchmaps.folders";

		internal static void ShowBatch(Form owner, string title, Func<BatchMapDiscoveryResult, Form> createBatch,
			bool modifiesSources = false, bool convertsMaps = false)
		{
			BatchMapDiscoveryResult initial = null;
			using(var picker = CreatePicker(title, title))
			{
				picker.LoadSourcesAsync = async (sources, cancellation) =>
				{
					var found = await DiscoverMapsAsync(sources, modifiesSources, cancellation);
					cancellation.ThrowIfCancellationRequested();

					string message = null;
					if(found.Maps.Count == 0)
						message = "No maps found. Choose another source.";
					else if(modifiesSources && found.Maps.All(map => IsOpenSource(map.FilePath)))
						message = "The maps found are in use by UZB. Choose another source.";
					else if(convertsMaps && !found.Maps.Any(SRB2UdmfConverter.CanConvert))
						message = "No supported binary maps found. Choose another source.";

					if(!modifiesSources || message != null)
					{
						ShowDiscoveryMessages(picker, found.Messages);
						found.Messages.Clear();
					}
					if(message == null) initial = found;
					return message;
				};
				if(picker.ShowDialog(owner) != DialogResult.OK) return;
			}

			using(Form batch = createBatch(initial))
			{
				if(batch is ThemedForm themed) themed.SuppressWindowTransitions = true;
				batch.ShowDialog(owner);
			}
		}

		internal static string[] ChooseSources(Form owner, string title)
		{
			using(var picker = CreatePicker(owner.Text, title))
			{
				if(picker.ShowDialog(owner) != DialogResult.OK) return Array.Empty<string>();
				return picker.SelectedFolder == null ? picker.SelectedFiles : new[] { picker.SelectedFolder };
			}
		}

		private static RecentFoldersForm CreatePicker(string title, string fileTitle)
		{
			return new RecentFoldersForm(title, new RecentFolderHistory(HistorySetting), General.Settings.LastUsedMapFolder,
				"&Add Folder", "Choose a folder to search for map files", (window, folder) => ChooseFiles(window, fileTitle, folder));
		}

		private static string[] ChooseFiles(IWin32Window owner, string title, string folder)
		{
			using(var dialog = new OpenFileDialog
			{
				Title = title,
				InitialDirectory = folder ?? string.Empty,
				Filter = "WAD and PK3 files (*.wad;*.pk3)|*.wad;*.pk3|WAD files (*.wad)|*.wad|PK3 files (*.pk3)|*.pk3",
				Multiselect = true,
				CheckFileExists = true
			})
				return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.FileNames : Array.Empty<string>();
		}

		internal static string[] RememberDroppedSources(IEnumerable<string> paths)
		{
			var sources = new List<string>();
			var folders = new List<string>();
			foreach(string path in paths)
			{
				if(Directory.Exists(path))
				{
					sources.Add(path);
					folders.Add(path);
				}
				else if(IsMapFile(path) && File.Exists(path))
				{
					sources.Add(path);
					folders.Add(Path.GetDirectoryName(path));
				}
			}
			var history = new RecentFolderHistory(HistorySetting);
			history.Remember(folders);
			return sources.ToArray();
		}

		internal static Task<BatchMapDiscoveryResult> DiscoverMapsAsync(string[] sources, bool rejectIwad,
			CancellationToken cancellation = default(CancellationToken))
		{
			return Task.Run(() => DiscoverMaps(sources, rejectIwad, cancellation), cancellation);
		}

		private static BatchMapDiscoveryResult DiscoverMaps(string[] sources, bool rejectIwad, CancellationToken cancellation)
		{
			var found = new BatchMapDiscoveryResult();
			var files = new List<string>();
			var directFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			var visitedFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach(string source in sources)
			{
				cancellation.ThrowIfCancellationRequested();
				try
				{
					string path = Path.GetFullPath(source);
					if(Directory.Exists(path)) FindMapFiles(path, files, found.Messages, visitedFolders, cancellation);
					else if(IsMapFile(path))
					{
						files.Add(path);
						directFiles.Add(path);
					}
					else found.Messages.Add("Could not find a folder, WAD or PK3 at " + path);
				}
				catch(Exception ex) when(!(ex is OperationCanceledException)) { found.Messages.Add(source + " — " + ex.Message); }
			}

			foreach(string file in files.Distinct(StringComparer.OrdinalIgnoreCase))
			{
				cancellation.ThrowIfCancellationRequested();
				try
				{
					var entries = BatchNodebuildPackage.IsPackage(file)
						? BatchNodebuildPackage.DiscoverMaps(file)
						: BatchNodebuildEngine.DiscoverMaps(file, rejectIwad);
					if(entries.Count == 0 && directFiles.Contains(file)) found.Messages.Add("No maps were found in " + file);
					found.Maps.AddRange(entries);
				}
				catch(Exception ex) { found.Messages.Add(file + " — " + ex.Message); }
			}
			cancellation.ThrowIfCancellationRequested();
			return found;
		}

		private static bool IsMapFile(string path)
		{
			return BatchNodebuildPackage.IsPackage(path)
				|| string.Equals(Path.GetExtension(path), ".wad", StringComparison.OrdinalIgnoreCase);
		}

		private static void FindMapFiles(string root, List<string> files, List<string> messages,
			HashSet<string> visitedFolders, CancellationToken cancellation)
		{
			var pending = new Queue<DirectoryInfo>();
			pending.Enqueue(new DirectoryInfo(root));
			while(pending.Count > 0)
			{
				cancellation.ThrowIfCancellationRequested();
				DirectoryInfo folder = pending.Dequeue();
				if(!visitedFolders.Add(folder.FullName.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))) continue;
				try
				{
					foreach(FileSystemInfo entry in folder.EnumerateFileSystemInfos())
					{
						cancellation.ThrowIfCancellationRequested();
						bool directory = entry is DirectoryInfo;
						if(!directory && !IsMapFile(entry.Name)) continue;
						if(IsRedirected(entry)) continue;
						if(directory) pending.Enqueue((DirectoryInfo)entry);
						else files.Add(entry.FullName);
					}
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException)
				{
					messages.Add("Could not read folder " + folder.FullName + " — " + ex.Message);
				}
			}
		}

		private static bool IsRedirected(FileSystemInfo entry)
		{
			if((entry.Attributes & FileAttributes.ReparsePoint) == 0) return false;
			if(Environment.OSVersion.Platform != PlatformID.Win32NT) return true;

			using(SafeFileHandle handle = CreateFile(entry.FullName, 0, FileShare.ReadWrite | FileShare.Delete,
				IntPtr.Zero, FileMode.Open, FileFlagOpenReparsePoint | FileFlagBackupSemantics, IntPtr.Zero))
			{
				return handle.IsInvalid
					|| !GetFileInformationByHandleEx(handle, FileAttributeTagInfo, out ReparseInfo info, Marshal.SizeOf<ReparseInfo>())
					|| (info.ReparseTag & NameSurrogateBit) != 0;
			}
		}

		private const uint FileFlagOpenReparsePoint = 0x00200000;
		private const uint FileFlagBackupSemantics = 0x02000000;
		private const int FileAttributeTagInfo = 9;
		private const uint NameSurrogateBit = 0x20000000;

		[StructLayout(LayoutKind.Sequential)]
		private struct ReparseInfo
		{
			internal uint FileAttributes;
			internal uint ReparseTag;
		}

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern SafeFileHandle CreateFile(string path, uint access, FileShare share, IntPtr security,
			FileMode mode, uint flags, IntPtr template);

		[DllImport("kernel32.dll", SetLastError = true)]
		private static extern bool GetFileInformationByHandleEx(SafeFileHandle file, int infoClass, out ReparseInfo info, int size);

		internal static void AddGroupedMaps(ListView list, Dictionary<string, ListViewItem> rows,
			List<BatchNodebuildMap> maps, Action<string> log)
		{
			var groups = list.Groups.Cast<ListViewGroup>().ToDictionary(group => group.Name, StringComparer.OrdinalIgnoreCase);
			list.BeginUpdate();
			try
			{
				foreach(var source in maps.GroupBy(map => map.FilePath, StringComparer.OrdinalIgnoreCase))
				{
					string path = source.Key;
					string filename = Path.GetFileName(path);
					if(IsOpenSource(path))
					{
						log("Close the map using " + filename + " before making batch changes.");
						continue;
					}

					if(!groups.TryGetValue(path, out ListViewGroup group))
					{
						group = new ListViewGroup(path, filename);
						list.Groups.Add(group);
						groups.Add(path, group);
					}

					int added = 0;
					foreach(BatchNodebuildMap map in source)
					{
						if(rows.ContainsKey(map.Key)) continue;
						var item = new ListViewItem(new[]
						{
							map.MapName, map.IsUdmf ? "UDMF" : "Binary", map.ArchiveEntry ?? filename,
							map.ArchiveEntry == null ? Path.GetDirectoryName(path) : path, "Ready"
						})
						{
							Tag = map, Group = group, Checked = true,
							ToolTipText = path + (map.ArchiveEntry == null ? "" : " | " + map.ArchiveEntry) + " | " + map.MapName
						};
						list.Items.Add(item);
						rows.Add(map.Key, item);
						added++;
					}
					if(added > 0) log("Added " + added + " map" + (added == 1 ? "" : "s") + " from " + path);
				}
			}
			finally { list.EndUpdate(); }
		}

		private static bool IsOpenSource(string path)
		{
			MapManager map = General.Map;
			if(map == null) return false;
			bool IsSameFile(string location) => !string.IsNullOrEmpty(location)
				&& string.Equals(Path.GetFullPath(location), path, StringComparison.OrdinalIgnoreCase);
			return IsSameFile(map.FilePathName)
				|| map.Data?.Containers?.Any(reader => IsSameFile(reader.Location.location)) == true
				|| map.Options.Resources.Concat(map.ConfigSettings.GetPresetResources()).Any(resource => IsSameFile(resource.location));
		}

		internal static void ShowDiscoveryMessages(Form owner, List<string> messages)
		{
			if(messages.Count == 0) return;
			foreach(string message in messages) General.WriteLogLine(message);
			const int visibleCount = 8;
			string text = string.Join(Environment.NewLine, messages.Take(visibleCount));
			if(messages.Count > visibleCount) text += Environment.NewLine + Environment.NewLine
				+ (messages.Count - visibleCount) + " more notices are in the UZB log.";
			MessageBox.Show(owner, text, "Map Sources", MessageBoxButtons.OK, MessageBoxIcon.Warning);
		}
	}
}
