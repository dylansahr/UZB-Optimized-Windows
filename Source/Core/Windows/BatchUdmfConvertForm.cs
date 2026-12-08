using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Controls;
using MessageBox = CodeImp.DoomBuilder.Windows.ThemedMessageBox;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Properties;

namespace CodeImp.DoomBuilder.Windows
{
	internal sealed class BatchUdmfConvertForm : DelayedForm
	{
		internal const string WindowTitle = "Convert Maps to SRB2 UDMF";
		private const string ReadyStatus = "Add a folder, WAD or PK3 to get started.";

		private readonly ListView maps;
		private readonly Label status;
		private readonly FlowLayoutPanel toolbar;
		private readonly Button clearlist;
		private readonly Button convert;
		private readonly Button replacePk3;
		private readonly Button cancel;
		private readonly Button close;
		private readonly List<DataLocation> resources = new List<DataLocation>();
		private CancellationTokenSource conversion;
		private bool discovering;
		private string game;

		internal BatchUdmfConvertForm(BatchMapDiscoveryResult initial)
		{
			Text = WindowTitle;
			Icon = Resources.UZB;
			ClientSize = new Size(775, 416);
			MinimumSize = new Size(605, 350);
			StartPosition = FormStartPosition.CenterParent;
			ShowInTaskbar = false;
			MinimizeBox = false;

			ConfigurationInfo binary = General.GetConfigurationInfo("SRB2-22binary.cfg");
			ConfigurationInfo udmf = General.GetConfigurationInfo("SRB2_22UDMF.cfg");
			game = File.Exists(binary?.TestProgram) ? binary.TestProgram : udmf?.TestProgram;
			if(binary != null) resources.AddRange(binary.GetResources());
			if(resources.Count == 0 && udmf != null) resources.AddRange(udmf.GetResources());

			var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(9), ColumnCount = 1, RowCount = 5 };
			layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			Controls.Add(layout);
			layout.Controls.Add(new Label
			{
				AutoSize = true,
				Text = "Convert checked binary maps. PK3 copies include all maps and resources."
			}, 0, 0);

			toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
			ButtonFor(toolbar, "Add Sources...", async (s, e) => await ChooseSources());
			clearlist = ButtonFor(toolbar, "Clear List", (s, e) => ClearList());
			ButtonFor(toolbar, "Extra Resources...", (s, e) => AddResources());
			ButtonFor(toolbar, "SRB2 Executable...", (s, e) => ChooseGame());
			layout.Controls.Add(toolbar, 0, 1);

			maps = new OptimizedListView { Dock = DockStyle.Fill, View = View.Details, CheckBoxes = true, FullRowSelect = true, ShowItemToolTips = true };
			maps.Columns.Add("Map", 90);
			maps.Columns.Add("Source", 310);
			maps.Columns.Add("Result", 325);
			maps.ItemCheck += (s, e) =>
			{
				if(conversion != null) e.NewValue = e.CurrentValue;
				else if(e.NewValue == CheckState.Checked && maps.Items[e.Index].Tag is BatchNodebuildMap map
					&& !SRB2UdmfConverter.CanConvert(map)) e.NewValue = CheckState.Unchecked;
			};
			maps.ItemChecked += (s, e) => { if(!discovering) UpdateButtons(); };
			layout.Controls.Add(maps, 0, 2);
			status = new Label { AutoSize = true, Text = ReadyStatus };
			layout.Controls.Add(status, 0, 3);

			var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
			close = ButtonFor(buttons, "Close", (s, e) => Close());
			cancel = ButtonFor(buttons, "Cancel Conversion", (s, e) => conversion?.Cancel());
			replacePk3 = ButtonFor(buttons, "Replace Original PK3s...", async (s, e) => await ConvertChecked(true));
			convert = ButtonFor(buttons, "Save Copies...", async (s, e) => await ConvertChecked(false));
			layout.Controls.Add(buttons, 0, 4);
			AcceptButton = convert;
			CancelButton = close;
			discovering = true;
			AddMaps(initial);
			discovering = false;
			UpdateButtons();
		}

		private static Button ButtonFor(FlowLayoutPanel panel, string text, EventHandler clicked)
		{
			var button = new Button { AutoSize = true, Text = text };
			button.Click += clicked;
			panel.Controls.Add(button);
			return button;
		}

		private static string[] ChooseFiles(IWin32Window owner, string title)
		{
			using(var dialog = new OpenFileDialog
			{
				Title = title, Filter = "WAD and PK3 files (*.wad;*.pk3)|*.wad;*.pk3", Multiselect = true, CheckFileExists = true
			})
				return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.FileNames : Array.Empty<string>();
		}

		private async Task ChooseSources()
		{
			if(discovering || conversion != null) return;
			string[] sources = BatchMapSources.ChooseSources(this, "Add maps to convert");
			if(sources.Length == 0) return;
			discovering = true;
			status.Text = "Finding maps...";
			UpdateButtons();
			try
			{
				var found = await BatchMapSources.DiscoverMapsAsync(sources, false);
				AddMaps(found);
				BatchMapSources.ShowDiscoveryMessages(this, found.Messages);
			}
			finally
			{
				discovering = false;
				UpdateButtons();
			}
		}

		private void AddMaps(BatchMapDiscoveryResult found)
		{
			int skipped = 0;
			var keys = new HashSet<string>(maps.Items.Cast<ListViewItem>().Select(item => ((BatchNodebuildMap)item.Tag).Key), StringComparer.OrdinalIgnoreCase);
			maps.BeginUpdate();
			try
			{
				foreach(BatchNodebuildMap map in found.Maps)
				{
					if(!SRB2UdmfConverter.CanConvert(map)) { skipped++; continue; }
					if(!keys.Add(map.Key)) continue;
					maps.Items.Add(new ListViewItem(new[] { map.MapName, BatchMapCheckWorker.SourceLabel(map), "Ready" })
					{ Tag = map, Checked = true, ToolTipText = map.FilePath });
				}
			}
			finally { maps.EndUpdate(); }
			status.Text = maps.Items.Count + " binary map(s) available." + (skipped == 0 ? "" : " Skipped " + skipped + " in other formats or map slots.");
		}

		private bool ChooseGame()
		{
			using(var dialog = new OpenFileDialog { Title = "Select the SRB2 executable", Filter = "Game executable (*.exe)|*.exe", CheckFileExists = true })
			{
				if(File.Exists(game)) dialog.FileName = game;
				if(dialog.ShowDialog(this) != DialogResult.OK) return false;
				game = dialog.FileName;
				return true;
			}
		}

		private void AddResources()
		{
			string[] files = ChooseFiles(this, "Add resource WAD or PK3 files");
			foreach(string path in files)
				resources.Add(new DataLocation(BatchNodebuildPackage.IsPackage(path) ? DataLocation.RESOURCE_PK3 : DataLocation.RESOURCE_WAD,
					path, false, false, false, null));
			if(files.Length > 0) status.Text = "Added " + files.Length + " resource file(s).";
		}

		private async Task ConvertChecked(bool replace)
		{
			var selection = maps.CheckedItems.Cast<ListViewItem>()
				.Where(item => !replace || ((BatchNodebuildMap)item.Tag).ArchiveEntry != null).ToArray();
			if(selection.Length == 0 || conversion != null) return;

			var groups = selection.GroupBy(item =>
			{
				var map = (BatchNodebuildMap)item.Tag;
				return map.ArchiveEntry == null ? map.Key : map.FilePath;
			}, StringComparer.OrdinalIgnoreCase).Select(group => group.ToArray()).ToArray();
			if(replace)
			{
				string message = "Replace " + groups.Length + (groups.Length == 1 ? " original PK3" : " original PK3s")
					+ " with the checked converted maps? UZB will save a .bak backup beside each original.";
				if(selection.Length != maps.CheckedItems.Count)
					message += Environment.NewLine + Environment.NewLine + "Use Save Copies to convert the checked standalone WADs.";
				if(MessageBox.Show(this, message, "Replace Original PK3s", MessageBoxButtons.YesNo,
					MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
			}
			if(!File.Exists(game) && !ChooseGame()) return;

			string folder = null;
			if(!replace)
			{
				using(var dialog = new FolderBrowserDialog { Description = "Choose a folder for the converted WADs and PK3 copies" })
				{
					if(dialog.ShowDialog(this) != DialogResult.OK) return;
					folder = dialog.SelectedPath;
				}
			}

			await ConvertSelection(groups, selection.Length, folder, replace);
		}

		private async Task ConvertSelection(ListViewItem[][] groups, int total, string folder, bool replace)
		{
			conversion = new CancellationTokenSource();
			CancellationToken token = conversion.Token;
			var progress = new Progress<string>(message => status.Text = message);
			UpdateButtons();
			int complete = 0, failed = 0, warnings = 0;
			Task<SRB2UdmfConverter.StagedWad> nextWad = null;
			bool? overlapWads = null;
			Task<SRB2UdmfConverter.StagedWad> StageWad(BatchNodebuildMap map) =>
				Task.Run(() => SRB2UdmfConverter.StageWad(map, game, resources, folder, token), token);
			try
			{
				for(int i = 0; i < groups.Length; i++)
				{
					token.ThrowIfCancellationRequested();
					var items = groups[i];
					var selectedMaps = items.Select(item => (BatchNodebuildMap)item.Tag).ToArray();
					var first = selectedMaps[0];
					status.Text = "Converting " + Path.GetFileName(first.FilePath) + " (" + (complete + failed) + " of " + total + " maps done)...";
					var stagedTask = nextWad;
					nextWad = null;
					if(!replace && overlapWads != false && first.ArchiveEntry == null && i + 1 < groups.Length)
					{
						var next = (BatchNodebuildMap)groups[i + 1][0].Tag;
						if(next.ArchiveEntry == null)
						{
							if(!overlapWads.HasValue)
								overlapWads = await Task.Run(() => SRB2UdmfConverter.CanOverlapWadExports(folder, resources, token), token);
							if(overlapWads.Value)
							{
								stagedTask = stagedTask ?? StageWad(first);
								nextWad = StageWad(next);
							}
						}
					}
					try
					{
						(string Output, string Backup, HashSet<string> Warnings) result;
						if(stagedTask == null)
							result = await Task.Run(() => ConvertGroup(selectedMaps, folder, replace, progress, token), token);
						else
						{
							result = await Task.Run(async () =>
							{
								using(var staged = await stagedTask.ConfigureAwait(false))
								{
									var mapWarnings = new HashSet<string>(StringComparer.Ordinal);
									if(staged.Warning) mapWarnings.Add(first.Key);
									return (staged.Save(token), (string)null, mapWarnings);
								}
							});
						}
						foreach(ListViewItem item in items)
						{
							var map = (BatchNodebuildMap)item.Tag;
							bool warning = result.Warnings.Contains(map.Key);
							item.SubItems[2].Text = (replace ? "Replaced PK3. Backup saved." : Path.GetFileName(result.Output))
								+ (warning ? " Review in SRB2." : "");
							item.ToolTipText = result.Backup == null ? result.Output
								: result.Output + Environment.NewLine + "Backup saved to " + result.Backup;
							if(replace)
							{
								item.Tag = new BatchNodebuildMap(map.FilePath, map.MapName, true, map.ArchiveEntry);
								item.Checked = false;
							}
						}
						complete += items.Length;
						warnings += result.Warnings.Count;
					}
					catch(Exception ex) when(!(ex is OperationCanceledException))
					{
						foreach(ListViewItem item in items)
						{
							item.SubItems[2].Text = ex.Message;
							item.ToolTipText = ex.Message;
						}
						failed += items.Length;
					}
				}
			}
			catch(OperationCanceledException) { }
			finally
			{
				if(nextWad != null)
				{
					try { (await nextWad).Dispose(); }
					catch(OperationCanceledException) { }
					catch(Exception ex) { General.WriteLogLine("Could not stage WAD conversion: " + ex.Message); }
				}
				status.Text = (token.IsCancellationRequested ? "Canceled. " : "") + complete + " converted, " + failed + " failed."
					+ (warnings == 0 ? "" : " Review " + warnings + " conversion(s) in SRB2.");
				conversion.Dispose();
				conversion = null;
				UpdateButtons();
			}
		}

		private (string Output, string Backup, HashSet<string> Warnings) ConvertGroup(BatchNodebuildMap[] selectedMaps,
			string folder, bool replace, IProgress<string> progress, CancellationToken token)
		{
			BatchNodebuildMap first = selectedMaps[0];
			if(first.ArchiveEntry != null)
				return SRB2UdmfConverter.ConvertPackage(first.FilePath, selectedMaps, game, resources, folder, replace, progress, token);

			string output = SRB2UdmfConverter.ConvertWad(first, game, resources, folder, token, out bool warning);
			var warnings = new HashSet<string>(StringComparer.Ordinal);
			if(warning) warnings.Add(first.Key);
			return (output, null, warnings);
		}

		private void ClearList()
		{
			if(discovering || conversion != null) return;
			maps.Items.Clear();
			status.Text = ReadyStatus;
			UpdateButtons();
		}

		private void UpdateButtons()
		{
			bool busy = discovering || conversion != null;
			toolbar.Enabled = close.Enabled = !busy;
			clearlist.Enabled = !busy && maps.Items.Count > 0;
			var selection = maps.CheckedItems.Cast<ListViewItem>().Select(item => (BatchNodebuildMap)item.Tag).ToArray();
			int packages = selection.Count(map => map.ArchiveEntry != null);
			convert.Text = packages == 0 ? (selection.Length == 0 ? "Save Copies..." : "Save WADs...")
				: packages == selection.Length ? "Create PK3 Copies..." : "Save Copies...";
			convert.Enabled = !busy && selection.Length > 0;
			replacePk3.Enabled = !busy && packages > 0;
			cancel.Enabled = conversion != null;
		}

		protected override void OnFormClosing(FormClosingEventArgs e)
		{
			base.OnFormClosing(e);
			if(discovering || conversion != null)
			{
				conversion?.Cancel();
				e.Cancel = true;
			}
		}
	}
}
