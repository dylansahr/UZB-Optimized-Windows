using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Controls;

namespace CodeImp.DoomBuilder.Windows
{
	internal sealed class RecentFolderHistory
	{
		private readonly string setting;
		private readonly List<string> folders = new List<string>();

		internal IReadOnlyList<string> Folders => folders;

		internal RecentFolderHistory(string setting)
		{
			this.setting = setting;
			IDictionary saved = General.Settings.ReadSetting(setting, new ListDictionary());
			foreach(DictionaryEntry entry in saved)
			{
				string folder = Normalize(entry.Value as string);
				if(folder != null && !folders.Contains(folder, StringComparer.OrdinalIgnoreCase)) folders.Add(folder);
			}
		}

		internal void Remember(IEnumerable<string> locations)
		{
			bool changed = false;
			foreach(string folder in locations.Select(Normalize).Where(path => path != null).Distinct(StringComparer.OrdinalIgnoreCase))
			{
				int previous = folders.FindIndex(path => string.Equals(path, folder, StringComparison.OrdinalIgnoreCase));
				if(previous == 0) continue;
				if(previous > 0) folders.RemoveAt(previous);
				folders.Insert(0, folder);
				changed = true;
			}
			if(changed) Save();
		}

		internal void Remove(string folder)
		{
			if(folders.Remove(folder)) Save();
		}

		internal void Clear()
		{
			if(folders.Count == 0) return;
			folders.Clear();
			Save();
		}

		private static string Normalize(string path)
		{
			if(string.IsNullOrWhiteSpace(path)) return null;
			try
			{
				if(!Path.IsPathRooted(path)) return null;
				string fullpath = Path.GetFullPath(path);
				string root = Path.GetPathRoot(fullpath);
				string trimmed = fullpath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
				return trimmed.Length < root.Length ? root : trimmed;
			}
			catch(Exception ex) when(ex is ArgumentException || ex is NotSupportedException || ex is IOException)
			{
				return null;
			}
		}

		private void Save()
		{
			var saved = new ListDictionary();
			for(int i = 0; i < folders.Count; i++) saved.Add("folder" + i, folders[i]);
			General.Settings.WriteSetting(setting, saved);
			General.SaveSettings();
		}
	}

	internal sealed class RecentFoldersForm : ThemedForm
	{
		private readonly RecentFolderHistory history;
		private readonly ListView folders;
		private readonly Button forget;
		private readonly Button clear;
		private readonly Button select;
		private readonly FlowLayoutPanel historyButtons;
		private readonly Label scanStatus;
		private readonly string initialFolder;
		private readonly string browseTitle;
		private readonly Func<IWin32Window, string, string[]> browseFiles;
		private CancellationTokenSource scanning;

		internal Func<string[], CancellationToken, Task<string>> LoadSourcesAsync { get; set; }

		private string HighlightedFolder =>
			folders.SelectedItems.Count == 0 ? null : (string)folders.SelectedItems[0].Tag;
		internal string SelectedFolder { get; private set; }
		internal string[] SelectedFiles { get; private set; } = Array.Empty<string>();

		internal RecentFoldersForm(string title, RecentFolderHistory history, string initialFolder,
			string selectionLabel, string browseTitle, Func<IWin32Window, string, string[]> browseFiles = null)
		{
			Text = title;
			Icon = Properties.Resources.UZB;
			ClientSize = new Size(640, 328);
			MinimumSize = new Size(480, 250);
			StartPosition = FormStartPosition.CenterParent;
			ShowInTaskbar = false;
			MinimizeBox = false;
			MaximizeBox = false;
			SuppressWindowTransitions = true;
			this.history = history;
			this.initialFolder = initialFolder;
			this.browseTitle = browseTitle;
			this.browseFiles = browseFiles;

			var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(8), ColumnCount = 1, RowCount = 5 };
			layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			Controls.Add(layout);

			layout.Controls.Add(new Label { Text = "Recent &Folders", AutoSize = true }, 0, 0);
			var icons = new ImageList { ColorDepth = ColorDepth.Depth32Bit };
			icons.Images.Add(Properties.Resources.Folder);
			Disposed += (s, e) => icons.Dispose();
			folders = new OptimizedListView
			{
				AccessibleName = "Recent Folders",
				Dock = DockStyle.Fill,
				View = View.Details,
				HeaderStyle = ColumnHeaderStyle.Nonclickable,
				MultiSelect = false,
				FullRowSelect = true,
				HideSelection = false,
				ShowItemToolTips = true,
				SmallImageList = icons
			};
			folders.Columns.Add("Folder", 155);
			folders.Columns.Add("Location", 440);
			folders.ClientSizeChanged += (s, e) => folders.Columns[1].Width = -2;
			folders.ItemActivate += (s, e) => SelectFolder();
			layout.Controls.Add(folders, 0, 1);

			historyButtons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false };
			layout.Controls.Add(historyButtons, 0, 2);
			AddButton(historyButtons, browseFiles == null ? "&Browse..." : "Browse &Folder...", (s, e) => Browse());
			if(browseFiles != null) AddButton(historyButtons, "Browse &WAD / PK3...", (s, e) => BrowseFiles());
			forget = AddButton(historyButtons, "&Remove from History", (s, e) =>
			{
				history.Remove(HighlightedFolder);
				UpdateFolders();
			});
			clear = AddButton(historyButtons, "C&lear History", (s, e) =>
			{
				history.Clear();
				UpdateFolders();
			});

			scanStatus = new Label { AutoSize = true, Visible = false };
			layout.Controls.Add(scanStatus, 0, 3);

			var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
			layout.Controls.Add(buttons, 0, 4);
			var cancel = AddButton(buttons, "Cancel", null);
			cancel.DialogResult = DialogResult.Cancel;
			select = AddButton(buttons, selectionLabel, (s, e) => SelectFolder());
			AcceptButton = select;
			CancelButton = cancel;
			folders.SelectedIndexChanged += (s, e) => UpdateButtons();
			UpdateFolders();
		}

		private static Button AddButton(FlowLayoutPanel panel, string text, EventHandler click)
		{
			var button = new Button { Text = text, AutoSize = true };
			if(click != null) button.Click += click;
			panel.Controls.Add(button);
			return button;
		}

		private void Browse()
		{
			var dialog = new FolderSelectDialog
			{
				Title = browseTitle,
				InitialDirectory = BrowseLocation()
			};
			if(!dialog.ShowDialog(Handle)) return;
			if(browseFiles != null) AcceptFolder(dialog.FileName);
			else
			{
				history.Remember(new[] { dialog.FileName });
				UpdateFolders();
			}
		}

		private string BrowseLocation()
		{
			string folder = HighlightedFolder;
			return Directory.Exists(folder) ? folder : initialFolder;
		}

		private async void BrowseFiles()
		{
			string[] files = browseFiles(this, BrowseLocation());
			if(files.Length == 0) return;
			history.Remember(files.Select(Path.GetDirectoryName));
			if(!await LoadSelection(files)) return;
			SelectedFiles = files;
			DialogResult = DialogResult.OK;
		}

		private void SelectFolder() => AcceptFolder(HighlightedFolder);

		private async void AcceptFolder(string folder)
		{
			if(folder == null || scanning != null) return;
			if(!Directory.Exists(folder))
			{
				MessageBox.Show(this, "This folder is unavailable. Choose another folder.",
					Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
				return;
			}

			history.Remember(new[] { folder });
			if(!await LoadSelection(new[] { folder })) return;
			SelectedFolder = folder;
			DialogResult = DialogResult.OK;
		}

		private async Task<bool> LoadSelection(string[] sources)
		{
			if(LoadSourcesAsync == null) return true;
			if(scanning != null) return false;

			using(var scan = new CancellationTokenSource())
			{
				scanning = scan;
				scanStatus.Text = "Finding maps...";
				scanStatus.Visible = true;
				UpdateButtons();
				try
				{
					string message = await LoadSourcesAsync(sources, scan.Token);
					if(scan.IsCancellationRequested || IsDisposed) return false;
					if(message == null) return true;
					scanStatus.Text = message;
					UpdateFolders();
					return false;
				}
				catch(OperationCanceledException) when(scan.IsCancellationRequested) { return false; }
				catch(Exception ex)
				{
					General.WriteLogLine("Could not load batch sources. " + ex.Message);
					if(!scan.IsCancellationRequested && !IsDisposed)
						scanStatus.Text = "Could not load maps. Choose another source.";
					return false;
				}
				finally
				{
					scanning = null;
					if(!IsDisposed) UpdateButtons();
				}
			}
		}

		protected override void OnFormClosing(FormClosingEventArgs e)
		{
			base.OnFormClosing(e);
			if(!e.Cancel) scanning?.Cancel();
		}

		private void UpdateFolders()
		{
			folders.BeginUpdate();
			try
			{
				folders.Items.Clear();
				foreach(string path in history.Folders)
				{
					var directory = new DirectoryInfo(path);
					var row = new ListViewItem(directory.Name, 0) { Tag = path, ToolTipText = path };
					row.SubItems.Add(directory.Parent?.FullName ?? path);
					folders.Items.Add(row);
				}
				if(folders.Items.Count > 0)
				{
					folders.Items[0].Selected = true;
					folders.Items[0].Focused = true;
					folders.EnsureVisible(0);
				}
			}
			finally { folders.EndUpdate(); }
			UpdateButtons();
		}

		private void UpdateButtons()
		{
			bool idle = scanning == null;
			// Windows paints the disabled list background in the light theme. Only lock the actions.
			historyButtons.Enabled = idle;
			forget.Enabled = select.Enabled = idle && HighlightedFolder != null;
			clear.Enabled = idle && history.Folders.Count > 0;
		}
	}
}
