using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Controls;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Properties;

namespace CodeImp.DoomBuilder.Windows
{
	internal sealed class BatchMapCheckForm : DelayedForm
	{
		internal const string WindowTitle = "Batch Check Maps";
		private const string ReadyStatus = "Add a folder, WAD or PK3 to get started.";

		private readonly ListView maps;
		private readonly ListBox issues;
		private readonly TextBox details;
		private readonly Label status;
		private readonly ThemedProgressBar progress;
		private readonly Button add;
		private readonly Button remove;
		private readonly Button clearlist;
		private readonly Button checkall;
		private readonly Button uncheckall;
		private readonly Button choosechecks;
		private readonly Button start;
		private readonly Button cancel;
		private readonly Button close;
		private readonly BackgroundWorker worker;
		private List<ListViewItem> runningitems;
		private bool discovering;

		internal BatchMapCheckForm(BatchMapDiscoveryResult initial)
		{
			Text = WindowTitle;
			Icon = Resources.UZB;
			ClientSize = new Size(880, 570);
			MinimumSize = new Size(650, 440);
			StartPosition = FormStartPosition.CenterParent;
			ShowInTaskbar = false;
			MinimizeBox = false;

			var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(9), ColumnCount = 1, RowCount = 6 };
			layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			Controls.Add(layout);

			layout.Controls.Add(new Label
			{
				AutoSize = true,
				Text = "Check saved maps using the enabled Map Analysis checks. Select a map to see its results.",
				Margin = new Padding(3, 4, 3, 5)
			}, 0, 0);

			var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
			layout.Controls.Add(toolbar, 0, 1);
			add = AddButton(toolbar, "Add Sources...", (s, e) => ChooseSources());
			remove = AddButton(toolbar, "Remove selected", (s, e) =>
			{
				foreach(ListViewItem item in maps.SelectedItems.Cast<ListViewItem>().ToArray()) maps.Items.Remove(item);
				ShowResults();
				UpdateButtons();
			});
			clearlist = AddButton(toolbar, "Clear List", (s, e) => ClearList());
			checkall = AddButton(toolbar, "Check all", (s, e) => CheckMaps(true));
			uncheckall = AddButton(toolbar, "Uncheck all", (s, e) => CheckMaps(false));
			choosechecks = AddButton(toolbar, "&Choose Checks...", (s, e) => ChooseChecks());

			var split = new SplitContainer
			{
				Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, Size = new Size(840, 400),
				SplitterDistance = 188, Panel1MinSize = 90, Panel2MinSize = 115
			};
			layout.Controls.Add(split, 0, 2);

			maps = new OptimizedListView
			{
				Dock = DockStyle.Fill, View = View.Details, CheckBoxes = true,
				FullRowSelect = true, HideSelection = false, ShowItemToolTips = true
			};
			maps.Columns.Add("Map", 90);
			maps.Columns.Add("Source", 490);
			maps.Columns.Add("Result", 220);
			maps.ItemCheck += (s, e) =>
			{
				if(worker != null && worker.IsBusy) e.NewValue = e.CurrentValue;
			};
			maps.ItemChecked += (s, e) => { if(!discovering) UpdateButtons(); };
			maps.SelectedIndexChanged += (s, e) => { ShowResults(); UpdateButtons(); };
			split.Panel1.Controls.Add(maps);

			var results = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
			results.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			results.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
			issues = new ListBox { Dock = DockStyle.Fill, HorizontalScrollbar = true, IntegralHeight = false };
			issues.SelectedIndexChanged += (s, e) =>
				details.Text = (issues.SelectedItem as BatchMapCheckMessage)?.Detail ?? string.Empty;
			results.Controls.Add(issues, 0, 0);
			details = new TextBox
			{
				Dock = DockStyle.Fill, ReadOnly = true, Multiline = true,
				ScrollBars = ScrollBars.Vertical, BackColor = SystemColors.Window
			};
			results.Controls.Add(details, 0, 1);
			split.Panel2.Controls.Add(results);

			status = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Text = ReadyStatus };
			layout.Controls.Add(status, 0, 3);
			progress = new ThemedProgressBar { Dock = DockStyle.Fill, Height = 17, Margin = new Padding(3, 4, 3, 4) };
			layout.Controls.Add(progress, 0, 4);

			var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
			layout.Controls.Add(buttons, 0, 5);
			close = AddButton(buttons, "Close", (s, e) => Close());
			cancel = AddButton(buttons, "Cancel Check", (s, e) => CancelCheck());
			start = AddButton(buttons, "Start Check", (s, e) => StartCheck());
			AcceptButton = start;
			CancelButton = close;

			worker = new BackgroundWorker { WorkerReportsProgress = true, WorkerSupportsCancellation = true };
			worker.DoWork += (s, e) =>
			{
				var request = (BatchMapCheckRequest)e.Argument;
				e.Result = BatchMapCheckWorker.Start(request, worker);
			};
			worker.ProgressChanged += WorkerProgressChanged;
			worker.RunWorkerCompleted += WorkerCompleted;

			discovering = true;
			AddMaps(initial);
			discovering = false;
			UpdateButtons();
		}

		private static Button AddButton(FlowLayoutPanel panel, string text, EventHandler click)
		{
			var button = new Button { Text = text, AutoSize = true };
			button.Click += click;
			panel.Controls.Add(button);
			return button;
		}

		private async void ChooseSources()
		{
			if(worker.IsBusy || discovering) return;
			string[] sources = BatchMapSources.ChooseSources(this, "Add maps to check");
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
			var existing = new HashSet<string>(maps.Items.Cast<ListViewItem>()
				.Select(item => ((BatchNodebuildMap)item.Tag).Key), StringComparer.OrdinalIgnoreCase);
			maps.BeginUpdate();
			try
			{
				foreach(BatchNodebuildMap map in found.Maps)
				{
					if(!existing.Add(map.Key)) continue;
					var item = new ListViewItem(map.MapName) { Tag = map, Checked = true, ToolTipText = map.FilePath };
					item.SubItems.Add(BatchMapCheckWorker.SourceLabel(map));
					item.SubItems.Add("Ready");
					maps.Items.Add(item);
				}
			}
			finally { maps.EndUpdate(); }
			status.Text = maps.Items.Count == 0 ? "No maps to check." : maps.Items.Count + " maps available.";
			if(maps.SelectedItems.Count == 0 && maps.Items.Count != 0) maps.Items[0].Selected = true;
		}

		private void CheckMaps(bool value)
		{
			maps.BeginUpdate();
			try
			{
				foreach(ListViewItem item in maps.Items) item.Checked = value;
			}
			finally { maps.EndUpdate(); }
		}

		private void ChooseChecks()
		{
			if(worker.IsBusy || discovering) return;
			foreach(var plugin in General.Plugins.Plugins)
				if(plugin.Plug.OnShowBatchMapCheckOptions(this)) return;

			ThemedMessageBox.Show(this, "Map Analysis options are unavailable.", WindowTitle,
				MessageBoxButtons.OK, MessageBoxIcon.Information);
		}

		private void StartCheck()
		{
			if(worker.IsBusy || discovering || maps.CheckedItems.Count == 0) return;
			runningitems = maps.CheckedItems.Cast<ListViewItem>().ToList();
			BatchMapCheckRequest request;
			try
			{
				request = BatchMapCheckWorker.Prepare(runningitems.Select(item => (BatchNodebuildMap)item.Tag).ToList());
			}
			catch(Exception ex)
			{
				General.ShowErrorMessage("Could not start Batch Check Maps. " + ex.Message, MessageBoxButtons.OK);
				return;
			}

			maps.BeginUpdate();
			try
			{
				foreach(ListViewItem item in runningitems)
				{
					item.SubItems[2].Tag = null;
					item.SubItems[2].Text = "Waiting";
				}
			}
			finally { maps.EndUpdate(); }
			progress.Maximum = runningitems.Count;
			progress.Value = 0;
			status.Text = "Starting Map Analysis...";
			worker.RunWorkerAsync(request);
			ShowResults();
			UpdateButtons();
		}

		private void WorkerProgressChanged(object sender, ProgressChangedEventArgs e)
		{
			var reports = (List<(int Index, BatchMapCheckReport Report)>)e.UserState;
			bool selectedChanged = false;
			maps.BeginUpdate();
			try
			{
				foreach(var completed in reports)
				{
					ListViewItem item = runningitems[completed.Index];
					ApplyReport(item, completed.Report);
					selectedChanged |= item.Selected;
				}
			}
			finally { maps.EndUpdate(); }
			if(selectedChanged) ShowResults();
			progress.Value += reports.Count;
			if(!worker.CancellationPending)
				status.Text = string.Format("Checked {0} of {1} maps.", progress.Value, progress.Maximum);
		}

		private void WorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
		{
			var outcome = e.Error == null ? (BatchMapCheckOutcome)e.Result : new BatchMapCheckOutcome { Error = e.Error.Message };
			int completed = 0;
			int issuesfound = 0;
			int flaggedmaps = 0;
			int incomplete = 0;
			bool selectedChanged = false;
			maps.BeginUpdate();
			try
			{
				foreach(ListViewItem item in runningitems)
				{
					var report = item.SubItems[2].Tag as BatchMapCheckReport;
					if(report == null)
					{
						report = new BatchMapCheckReport
						{
							Canceled = outcome.Canceled,
							Error = outcome.Canceled ? null : outcome.Error ?? "The analysis process stopped."
						};
						ApplyReport(item, report);
						selectedChanged |= item.Selected;
					}
					if(report.Complete) completed++;
					else incomplete++;
					if(report.Issues.Count != 0) flaggedmaps++;
					issuesfound += report.Issues.Count;
				}
			}
			finally { maps.EndUpdate(); }
			if(selectedChanged) ShowResults();
			status.Text = string.Format("{0}{1} of {2} checked. {3} issues across {4} maps."
				+ (incomplete > 0 ? " {5} incomplete." : ""),
				outcome.Canceled ? "Canceled. " : "", completed, runningitems.Count, issuesfound, flaggedmaps, incomplete);
			runningitems = null;
			UpdateButtons();
		}

		private static void ApplyReport(ListViewItem item, BatchMapCheckReport report)
		{
			item.SubItems[2].Tag = report;
			item.SubItems[2].Text = report.Status;
		}

		private void ShowResults()
		{
			issues.BeginUpdate();
			try
			{
				issues.Items.Clear();
				details.Clear();
				if(maps.SelectedItems.Count != 1) return;
				var row = maps.SelectedItems[0].SubItems[2];
				var report = row.Tag as BatchMapCheckReport;
				if(report == null)
				{
					issues.Items.Add(row.Text);
					return;
				}
				if(report.Issues.Count == 0 || !report.Complete) issues.Items.Add(report.Status);
				if(!string.IsNullOrEmpty(report.Error)) issues.Items.Add(new BatchMapCheckMessage("Check stopped", report.Error));
				foreach(BatchMapCheckMessage issue in report.Issues) issues.Items.Add(issue);
				foreach(BatchMapCheckMessage note in report.Notes) issues.Items.Add(note);
				if(issues.Items.Count > 0) issues.SelectedIndex = 0;
			}
			finally { issues.EndUpdate(); }
		}

		private void ClearList()
		{
			if(worker.IsBusy || discovering) return;
			maps.Items.Clear();
			ShowResults();
			progress.Value = 0;
			progress.Maximum = 100;
			status.Text = ReadyStatus;
			UpdateButtons();
		}

		private void CancelCheck()
		{
			if(!worker.IsBusy) return;
			worker.CancelAsync();
			status.Text = "Canceling...";
			UpdateButtons();
		}

		private void UpdateButtons()
		{
			bool idle = !worker.IsBusy && !discovering;
			add.Enabled = idle;
			remove.Enabled = idle && maps.SelectedItems.Count > 0;
			clearlist.Enabled = idle && maps.Items.Count > 0;
			checkall.Enabled = uncheckall.Enabled = idle && maps.Items.Count > 0;
			choosechecks.Enabled = idle;
			start.Enabled = idle && maps.CheckedItems.Count > 0;
			cancel.Enabled = worker.IsBusy && !worker.CancellationPending;
			close.Enabled = idle;
		}

		protected override void OnFormClosing(FormClosingEventArgs e)
		{
			if(e.CloseReason == CloseReason.UserClosing && (worker.IsBusy || discovering))
			{
				CancelCheck();
				e.Cancel = true;
			}
			base.OnFormClosing(e);
		}
	}
}
