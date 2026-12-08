using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.VisualBasic.FileIO;
using MessageBox = CodeImp.DoomBuilder.Windows.ThemedMessageBox;

namespace CodeImp.DoomBuilder.Windows
{
	internal static class MapFileCleanup
	{
		[Flags]
		internal enum FileKinds { Backups = 1, Settings = 2, Both = Backups | Settings }

		private static readonly Regex BatchBackupName = new Regex(
			@"\.(wad|pk3)\.before-batch-(nodes|edit|udmf)-\d{8}-\d{6}(-\d+)?\.bak$",
			RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

		internal static void Show(Form owner, bool settings)
		{
			ShowCleanup(owner, settings ? FileKinds.Settings : FileKinds.Backups);
		}

		internal static void ShowCombined(Form owner) { ShowCleanup(owner, FileKinds.Both); }

		private static void ShowCleanup(Form owner, FileKinds kinds)
		{
			bool settings = (kinds & FileKinds.Settings) != 0;
			string title = kinds == FileKinds.Both ? "Delete Map Backups and Settings (.dbs)"
				: settings ? "Delete Map Settings (.dbs)" : "Delete Map Backups";
			string openwad = General.Map == null ? null : General.Map.FilePathName;
			string protectedsettings = General.Map == null ? null : General.Map.SettingsFilePath;
			string folder;
			using(var picker = new RecentFoldersForm(title, new RecentFolderHistory("mapcleanup.folders"),
				string.IsNullOrEmpty(openwad) ? null : Path.GetDirectoryName(openwad),
				"&Scan Folder", "Choose a mod folder to scan, including its subfolders"))
			{
				if(picker.ShowDialog(owner) != DialogResult.OK) return;
				folder = picker.SelectedFolder;
			}

			try
			{
				List<string> files = FindMatchingFiles(folder, kinds, protectedsettings);
				if(files.Count == 0)
				{
					string prefix = kinds == FileKinds.Both ? "No .bak or .dbs files found in " : "No matching files were found in ";
					MessageBox.Show(owner, prefix + folder, title, MessageBoxButtons.OK, MessageBoxIcon.Information);
					return;
				}
				DialogResult choice = PreviewFiles(owner, title, folder, files, settings);
				if(choice != DialogResult.OK && choice != DialogResult.Yes) return;
				bool permanent = choice == DialogResult.Yes;

				var errors = new List<string>();
				int removed = 0;
				foreach(string file in files)
				{
					try
					{
						if(!IsOrdinaryFileInFolder(folder, file) || !Matches(file, kinds, protectedsettings))
							throw new IOException("The file or its folder changed since the preview.");
						if(permanent) File.Delete(file);
						else FileSystem.DeleteFile(file, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
						removed++;
					}
					catch(OperationCanceledException) { break; }
					catch(Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
					{
						errors.Add(file + " — " + ex.Message);
						General.WriteLogLine("Map file cleanup skipped " + errors[errors.Count - 1]);
					}
				}
				string count = removed + (removed == 1 ? " file" : " files");
				string message = permanent ? "Deleted " + count + "." : "Sent " + count + " to the Recycle Bin.";
				if(removed + errors.Count < files.Count) message += "\r\n\r\nCleanup stopped before all files were processed.";
				if(errors.Count > 0) message += "\r\n\r\n" + errors.Count + " could not be removed.\r\n" + errors[0];
				MessageBox.Show(owner, message, title, MessageBoxButtons.OK,
					errors.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
			}
			catch(Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				MessageBox.Show(owner, ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
			}
		}

		internal static List<string> FindFiles(string folder, bool settings, string openwad)
		{
			return FindMatchingFiles(folder, settings ? FileKinds.Settings : FileKinds.Backups, openwad);
		}

		internal static List<string> FindMatchingFiles(string folder, FileKinds kinds, string openwad)
		{
			folder = Path.GetFullPath(folder);
			var pending = new Stack<string>();
			var files = new List<string>();
			pending.Push(folder);
			while(pending.Count > 0)
			{
				string directory = pending.Pop();
				if((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) continue;
				foreach(string path in Directory.EnumerateFiles(directory))
					if(Matches(path, kinds, openwad) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0)
						files.Add(path);
				foreach(string child in Directory.EnumerateDirectories(directory)) pending.Push(child);
			}
			files.Sort(StringComparer.OrdinalIgnoreCase);
			return files;
		}

		private static bool Matches(string file, FileKinds kinds, string openwad)
		{
			string name = Path.GetFileName(file);
			if((kinds & FileKinds.Settings) != 0 && name.EndsWith(".dbs", StringComparison.OrdinalIgnoreCase))
				return (string.IsNullOrEmpty(openwad)
						|| !string.Equals(file, Path.GetFullPath(Path.ChangeExtension(openwad, ".dbs")), StringComparison.OrdinalIgnoreCase));

			if((kinds & FileKinds.Backups) == 0) return false;
			string lower = name.ToLowerInvariant();
			if(lower.EndsWith(".wad.backup1") || lower.EndsWith(".wad.backup2") || lower.EndsWith(".wad.backup3")
				|| lower.EndsWith(".pk3.backup1") || lower.EndsWith(".pk3.backup2") || lower.EndsWith(".pk3.backup3")
				|| lower.EndsWith(".wad.bak") || lower.EndsWith(".pk3.bak") || BatchBackupName.IsMatch(name)) return true;
			return lower.EndsWith(".bak") && (File.Exists(Path.ChangeExtension(file, ".wad")) || File.Exists(Path.ChangeExtension(file, ".pk3")));
		}

		private static bool IsOrdinaryFileInFolder(string folder, string path)
		{
			string root = folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
			path = Path.GetFullPath(path);
			if(!path.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(path)
				|| (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return false;
			for(string directory = Path.GetDirectoryName(path); directory != null; directory = Path.GetDirectoryName(directory))
			{
				if((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) return false;
				if(string.Equals(directory.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, root, StringComparison.OrdinalIgnoreCase))
					return true;
			}
			return false;
		}

		private static DialogResult PreviewFiles(Form owner, string title, string folder, List<string> files, bool settings)
		{
			using(var preview = new ThemedForm { SuppressWindowTransitions = true })
			{
				preview.Text = title;
				preview.ClientSize = new Size(640, 360);
				preview.MinimumSize = new Size(480, 290);
				preview.StartPosition = FormStartPosition.CenterParent;
				preview.ShowInTaskbar = false;
				preview.Icon = owner.Icon;
				var heading = new Label
				{
					Dock = DockStyle.Top, Height = 78, Padding = new Padding(8),
					Text = "Review " + files.Count + " files from " + folder
						+ (settings ? "\r\n\r\n.dbs files store map resources and editor settings." : "")
				};
				var list = new ListBox { Dock = DockStyle.Fill, HorizontalScrollbar = true, SelectionMode = SelectionMode.None };
				string root = folder.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
				foreach(string file in files) list.Items.Add(file.Substring(root.Length));
				var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 38, FlowDirection = FlowDirection.RightToLeft };
				var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
				var recycle = new Button { Text = "Move to Recycle Bin", AutoSize = true, DialogResult = DialogResult.OK };
				var delete = new Button { Text = "Delete All", AutoSize = true };
				delete.Click += (s, e) =>
				{
					string count = files.Count + (files.Count == 1 ? " file" : " files");
					if(MessageBox.Show(preview, "Delete " + count + "? This cannot be undone.",
						title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
						preview.DialogResult = DialogResult.Yes;
				};
				buttons.Controls.Add(cancel);
				buttons.Controls.Add(recycle);
				buttons.Controls.Add(delete);
				preview.Controls.Add(list);
				preview.Controls.Add(buttons);
				preview.Controls.Add(heading);
				preview.CancelButton = cancel;
				preview.ActiveControl = cancel;
				return preview.ShowDialog(owner);
			}
		}
	}
}
