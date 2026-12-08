using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Controls;

namespace CodeImp.DoomBuilder.Windows
{
	internal sealed class FileIntegrityForm : ThemedForm
	{
		internal const string RepairArgument = "-repairintegrity";
		private const string WindowTitle = "Check File Integrity";

		private readonly string editorPath = General.ThisAssembly.Location;
		private readonly bool standalone;
		private readonly Label status;
		private readonly OptimizedListView results;
		private readonly ThemedProgressBar progress;
		private readonly Button repair;
		private readonly Button browse;
		private readonly Button close;
		private CancellationTokenSource operation;
		private FileIntegrityCatalog catalog;
		private List<FileIntegrityCatalog.Finding> findings;

		internal FileIntegrityForm(bool standalone = false)
		{
			this.standalone = standalone;
			Text = WindowTitle;
			Icon = Properties.Resources.UZB;
			StartPosition = standalone ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
			ShowInTaskbar = standalone;
			MinimizeBox = false;
			SuppressWindowTransitions = true;
			ClientSize = new Size(670, 365);
			MinimumSize = new Size(520, 285);

			var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(9), ColumnCount = 1, RowCount = 4 };
			layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			Controls.Add(layout);
			status = new Label { AutoSize = true, Margin = new Padding(3, 5, 3, 8), Text = "Checking UZB files..." };
			layout.Controls.Add(status, 0, 0);
			results = new OptimizedListView
			{
				Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, ShowItemToolTips = true, MultiSelect = false
			};
			results.Columns.Add("File", 360);
			results.Columns.Add("Status", 240);
			layout.Controls.Add(results, 0, 1);
			progress = new ThemedProgressBar { Dock = DockStyle.Fill, Height = 15, Margin = new Padding(3, 6, 3, 3) };
			layout.Controls.Add(progress, 0, 2);

			var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
			layout.Controls.Add(buttons, 0, 3);
			close = AddButton(buttons, "Close", (sender, args) =>
			{
				if(operation != null) operation.Cancel();
				else Close();
			});
			repair = AddButton(buttons, "&Repair", async (sender, args) => await RepairAsync(null));
			browse = AddButton(buttons, "Use &Installer...", async (sender, args) => await BrowseAsync());
			CancelButton = close;
			UpdateButtons();
		}

		private static Button AddButton(Control parent, string text, EventHandler click)
		{
			var button = new Button { Text = text, AutoSize = true, MinimumSize = new Size(82, 25) };
			button.Click += click;
			parent.Controls.Add(button);
			return button;
		}

		protected override async void OnShown(EventArgs e)
		{
			base.OnShown(e);
			await RunAsync(async cancel =>
			{
				catalog = await Task.Run(() => FileIntegrityCatalog.Read(editorPath, General.ThisAssembly.GetName().Version), cancel);
				await CheckAsync(cancel);
			});
		}

		protected override void OnFormClosing(FormClosingEventArgs e)
		{
			if(operation != null)
			{
				operation.Cancel();
				e.Cancel = true;
			}
			base.OnFormClosing(e);
		}

		private async Task CheckAsync(CancellationToken cancel, Dictionary<string, string> failures = null)
		{
			progress.Maximum = catalog.FileCount;
			progress.Value = 0;
			var report = new Progress<int>(done => progress.Value = Math.Min(progress.Maximum, done));
			var observed = await Task.Run(() => catalog.Check(report, cancel), cancel);
			findings = observed;
			results.BeginUpdate();
			try
			{
				results.Items.Clear();
				foreach(var finding in findings)
				{
					string detail = failures == null || !failures.TryGetValue(finding.File.Path, out string error)
						? finding.Status : error;
					results.Items.Add(new ListViewItem(new[] { finding.File.Path, detail }) { ToolTipText = detail });
				}
			}
			finally { results.EndUpdate(); }

			status.Text = findings.Count == 0 ? "Verified all " + catalog.FileCount + " UZB files."
				: findings.Count + (findings.Count == 1 ? " file needs attention." : " files need attention.");
		}

		private async Task BrowseAsync()
		{
			if(TryStartAdministratorRepair()) return;
			using(var dialog = new OpenFileDialog
			{
				Title = "Choose the installer for UZB Preview " + catalog.Preview,
				Filter = "UZB installer (*.exe)|*.exe",
				CheckFileExists = true
			})
			{
				if(dialog.ShowDialog(this) == DialogResult.OK) await RepairAsync(dialog.FileName);
			}
		}

		private async Task RepairAsync(string localInstaller)
		{
			if(operation != null || findings == null || !findings.Any(finding => finding.Repairable)) return;
			if(TryStartAdministratorRepair()) return;

			if(findings.Any(finding => finding.Repairable && finding.Status == "Changed") &&
				ThemedMessageBox.Show(this, "Restore the listed files to the copies included with this version of UZB?",
					WindowTitle, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
				return;

			await RunAsync(async cancel =>
			{
				progress.Maximum = findings.Count(finding => finding.Repairable);
				progress.Value = 0;
				var report = new Progress<int>(done => progress.Value = Math.Min(progress.Maximum, done));
				using(Stream installer = await OpenInstallerAsync(localInstaller, cancel))
				{
					status.Text = "Verifying replacements and restoring files...";
					Dictionary<string, string> failures = await Task.Run(() => catalog.Repair(installer, findings, report, cancel), cancel);
					await CheckAsync(cancel, failures);
					if(findings.Count == 0) status.Text += " Restart UZB to load the restored files.";
				}
			});
		}

		private async Task<Stream> OpenInstallerAsync(string selectedInstaller, CancellationToken cancel)
		{
			if(selectedInstaller != null) return File.OpenRead(selectedInstaller);
			string nearby = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(editorPath)) ?? Path.GetDirectoryName(editorPath),
				WorkshopUpdateRelease.InstallerName);
			if(File.Exists(nearby))
			{
				FileStream local = File.OpenRead(nearby);
				if(catalog.IsMatchingInstaller(local)) return local;
				local.Dispose();
			}

			status.Text = "Downloading repair files for UZB Preview " + catalog.Preview + "...";
			string temp = Path.Combine(Path.GetTempPath(), "uzb-repair-" + Guid.NewGuid().ToString("N") + ".part");
			var download = new FileStream(temp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
				65536, FileOptions.Asynchronous | FileOptions.DeleteOnClose);
			try
			{
				using(var client = WorkshopUpdateRelease.CreateClient())
				using(var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel))
				{
					timeout.CancelAfter(TimeSpan.FromMinutes(3));
					if(await TryDownloadAsync(client, WorkshopUpdateRelease.InstallerUrl, download, timeout.Token)) return download;
					foreach(Uri link in await WorkshopUpdateRelease.FindRepairInstallersAsync(client, catalog.Version, catalog.Preview, timeout.Token))
					{
						if(await TryDownloadAsync(client, link, download, timeout.Token)) return download;
					}
				}
				throw new InvalidDataException("SRB2 Workshop did not have a matching repair download. Use the installer for Preview " + catalog.Preview + ".");
			}
			catch
			{
				download.Dispose();
				throw;
			}
		}

		private async Task<bool> TryDownloadAsync(HttpClient client, Uri source, Stream download, CancellationToken cancel)
		{
			download.SetLength(0);
			download.Position = 0;
			try
			{
				await WorkshopUpdateRelease.DownloadInstallerAsync(client, source, download, cancel);
				return catalog.IsMatchingInstaller(download);
			}
			catch(InvalidDataException) { return false; }
		}

		private bool TryStartAdministratorRepair()
		{
			if(standalone || !UpdateChecker.TryGetInstallation(out bool allUsers) || !allUsers) return false;
			using(var user = WindowsIdentity.GetCurrent())
				if(new WindowsPrincipal(user).IsInRole(WindowsBuiltInRole.Administrator)) return false;

			if(findings.Any(finding => finding.File.IsEditor))
			{
				status.Text = "Builder.exe needs repair. Close UZB and run the matching installer.";
				return true;
			}

			try
			{
				using(Process process = Process.Start(new ProcessStartInfo
				{
					FileName = editorPath, WorkingDirectory = General.AppPath, UseShellExecute = true, Verb = "runas",
					Arguments = RepairArgument + (EditorAppearance.IsDark ? " Dark" : " Light")
				})) { }
				Close();
			}
			catch(Win32Exception ex)
			{
				status.Text = ex.NativeErrorCode == 1223 ? "Administrator repair canceled." : "Could not start administrator repair.";
			}
			return true;
		}

		private async Task RunAsync(Func<CancellationToken, Task> action)
		{
			using(var cancel = new CancellationTokenSource())
			{
				operation = cancel;
				UpdateButtons();
				try { await action(cancel.Token); }
				catch(OperationCanceledException)
				{
					status.Text = cancel.IsCancellationRequested ? "Canceled. Open Check File Integrity to scan again."
						: "The repair download timed out. Try again or use the matching installer.";
				}
			catch(Exception ex)
				{
					status.Text = ex.Message;
				if(!standalone) General.WriteLogLine("File integrity check: " + ex);
				}
				finally
				{
					operation = null;
					UpdateButtons();
				}
			}
		}

		private void UpdateButtons()
		{
			bool idle = operation == null;
			repair.Enabled = browse.Enabled = idle && findings != null && findings.Any(finding => finding.Repairable);
			close.Text = idle ? "Close" : "Cancel";
		}

		internal static void RunStandalone(string theme)
		{
			Application.EnableVisualStyles();
			Application.SetCompatibleTextRenderingDefault(false);
			EditorAppearance.Refresh(theme == "Dark" ? InterfaceTheme.Dark : InterfaceTheme.Light);
			using(var form = new FileIntegrityForm(standalone: true)) form.ShowDialog();
		}
	}
}
