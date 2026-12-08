using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Windows;
using Microsoft.Win32;

namespace CodeImp.DoomBuilder
{
	internal static class UpdateChecker
	{
		private const string EditorMutexName = "ultimatezonebuilder";
		private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{36c5ad8a-1415-43f1-9677-67f079eef10b}_is1";
		private const string DownloadPrefix = "uzb-update-";
		private static Mutex editormutex;
		private static bool checking;
		private static PendingUpdate pending;
		private static bool installonshutdown;

		private sealed class PendingUpdate
		{
			internal WorkshopUpdateRelease Release;
			internal string Path;
			internal string Checksum;
			internal bool AllUsers;
			internal bool Silent;
			internal bool Restart;
		}

		internal static void Initialize(bool checkatstartup)
		{
			try { editormutex = new Mutex(false, EditorMutexName); }
			catch(UnauthorizedAccessException) { }
			if(checkatstartup) Application.Idle += CheckAtStartup;
		}

		private static void CheckAtStartup(object sender, EventArgs e)
		{
			Application.Idle -= CheckAtStartup;
			PerformCheck(false);
		}

		internal static bool CanInstallHere()
		{
			return TryGetInstallation(out _);
		}

		internal static bool TryGetInstallation(out bool allusers)
		{
			allusers = false;
			if(!Environment.Is64BitProcess) return false;

			foreach(RegistryHive hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
			{
				try
				{
					using(RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
					using(RegistryKey key = root.OpenSubKey(UninstallKey))
					{
						var location = key?.GetValue("InstallLocation") as string;
						if(string.IsNullOrEmpty(location)) continue;

						string installed = Path.GetFullPath(location).TrimEnd('\\', '/');
						string running = Path.GetFullPath(General.AppPath).TrimEnd('\\', '/');
						if(!string.Equals(installed, running, StringComparison.OrdinalIgnoreCase)) continue;

						allusers = hive == RegistryHive.LocalMachine;
						return true;
					}
				}
				catch(Exception ex) when (ex is IOException || ex is UnauthorizedAccessException
					|| ex is System.Security.SecurityException || ex is ArgumentException)
				{
				}
			}
			return false;
		}

		internal static async void PerformCheck(bool manual)
		{
			MainForm window = General.MainWindow;
			if(window == null || window.IsDisposed || !Environment.Is64BitProcess) return;
			if(checking || pending != null)
			{
				if(manual) window.DisplayStatus(StatusType.Info, pending == null
					? "An update check or download is in progress."
					: "The update is ready and will install when you close UZB.");
				return;
			}

			checking = true;
			string download = null;
			bool requesteddownload = false;
			try
			{
				using(HttpClient client = WorkshopUpdateRelease.CreateClient())
				{
					Version installed = General.ThisAssembly.GetName().Version;
					WorkshopUpdateRelease release;
					using(var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12)))
						release = await WorkshopUpdateRelease.CheckAsync(client, installed, timeout.Token);

					if(window.IsDisposed) return;
					if(release == null)
					{
						if(manual) ThemedMessageBox.Show(window, "No update's avaiable", "UZB updates",
							MessageBoxButtons.OK, MessageBoxIcon.Information);
						return;
					}

					bool caninstall = TryGetInstallation(out bool allusers);
					bool automatic = !manual && caninstall && General.Settings.InstallUpdatesAutomatically;
					string destination = null;
					if(!automatic)
					{
						using(var prompt = new UpdateForm(release.Version, caninstall))
							if(prompt.ShowDialog(window) != DialogResult.OK) return;

						if(!caninstall)
						{
							using(var dialog = new SaveFileDialog())
							{
								dialog.Title = "Save the UZB update";
								dialog.Filter = "Windows installer (*.exe)|*.exe";
								dialog.FileName = WorkshopUpdateRelease.InstallerName;
								if(dialog.ShowDialog(window) != DialogResult.OK) return;
								destination = dialog.FileName;
							}
						}
					}

					requesteddownload = !automatic;
					window.DisplayStatus(StatusType.Info, "Downloading UZB " + release.Version + "...");
					string folder = Path.Combine(General.SettingsPath, "UpdateCache");
					Directory.CreateDirectory(folder);
					PruneDownloads(folder);
					download = Path.Combine(folder, DownloadPrefix + Guid.NewGuid().ToString("N") + ".part");
					string checksum;
					using(var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5)))
						checksum = await release.DownloadAsync(client, download, installed, timeout.Token);

					if(window.IsDisposed) return;
					if(destination != null)
					{
						File.Copy(download, destination, true);
						window.DisplayStatus(StatusType.Info, "Saved the UZB update to " + destination);
						return;
					}

					if(automatic && !General.Settings.InstallUpdatesAutomatically) return;
					string verified = Path.ChangeExtension(download, ".exe");
					File.Move(download, verified);
					pending = new PendingUpdate
					{
						Release = release, Path = verified, Checksum = checksum, AllUsers = allusers, Silent = automatic
					};
					download = null;
					if(General.Map == null && Form.ActiveForm == window)
					{
						pending.Restart = true;
						window.Close();
						if(pending != null) pending.Restart = false;
					}
					if(pending != null)
						General.ToastManager.ShowToast(ToastType.INFO, "UZB update ready", "The update will install when you close UZB.");
				}
			}
			catch(Exception ex)
			{
				General.WriteLogLine("UZB update check or download failed: " + ex.Message);
				if(!window.IsDisposed && (manual || requesteddownload))
					ThemedMessageBox.Show(window, "UZB couldn't complete the update. You can retry from Help > Check for updates or visit SRB2 Workshop.",
						"UZB updates", MessageBoxButtons.OK, MessageBoxIcon.Warning);
			}
			finally
			{
				if(download != null) DeleteDownload(download);
				checking = false;
			}
		}

		internal static void ConfirmEditorClosed()
		{
			installonshutdown = true;
		}

		internal static void FinishShutdown()
		{
			PendingUpdate update = pending;
			pending = null;
			if(update == null) return;
			if(!installonshutdown || (update.Silent && !General.Settings.InstallUpdatesAutomatically))
			{
				DeleteDownload(update.Path);
				return;
			}

			try
			{
				using(FileStream installerfile = File.OpenRead(update.Path))
				using(Process editor = Process.GetCurrentProcess())
				{
					if(update.Release.GetVerifiedChecksum(update.Path, General.ThisAssembly.GetName().Version) != update.Checksum)
						throw new InvalidDataException("The UZB installer changed after it was downloaded.");
					if(!TryGetInstallation(out bool allusers) || allusers != update.AllUsers)
						throw new IOException("The registered UZB installation changed after the download.");

					string directory = Path.GetFullPath(General.AppPath);
					if(directory.EndsWith("\\", StringComparison.Ordinal)) directory += "\\";
					string arguments = "/DIR=\"" + directory + "\" /NORESTART /NOCLOSEAPPLICATIONS"
						+ (allusers ? " /ALLUSERS" : " /CURRENTUSER")
						+ " /UZBUPDATEPID=" + editor.Id.ToString(CultureInfo.InvariantCulture)
						+ (update.Restart ? " /UZBRESTART=1" : string.Empty)
						+ (update.Silent ? " /VERYSILENT /SUPPRESSMSGBOXES" : string.Empty);
					editormutex?.Dispose();
					using(Process installer = Process.Start(new ProcessStartInfo
					{
						FileName = update.Path,
						Arguments = arguments,
						WorkingDirectory = Path.GetDirectoryName(update.Path),
						UseShellExecute = true
					})) { }
				}
			}
			catch(Exception ex)
			{
				General.WriteLogLine("Could not launch the UZB installer: " + ex.Message);
				DeleteDownload(update.Path);
				if(!(ex is System.ComponentModel.Win32Exception win32 && win32.NativeErrorCode == 1223))
					MessageBox.Show("UZB couldn't start its update installer. Open UZB again to retry.",
						"UZB updates", MessageBoxButtons.OK, MessageBoxIcon.Warning);
				if(update.Restart)
				{
					try
					{
						using(Process editor = Process.Start(new ProcessStartInfo
						{
							FileName = Application.ExecutablePath,
							Arguments = "-skipupdate",
							WorkingDirectory = General.AppPath,
							UseShellExecute = true
						})) { }
					}
					catch(Exception restartError)
					{
						General.WriteLogLine("Could not reopen UZB: " + restartError.Message);
					}
				}
			}
		}

		private static void PruneDownloads(string folder)
		{
			foreach(string file in Directory.EnumerateFiles(folder, DownloadPrefix + "*"))
			{
				string name = Path.GetFileNameWithoutExtension(file);
				string extension = Path.GetExtension(file);
				if((extension == ".exe" || extension == ".part") && name.StartsWith(DownloadPrefix, StringComparison.Ordinal)
					&& Guid.TryParseExact(name.Substring(DownloadPrefix.Length), "N", out _)
					&& File.GetLastWriteTimeUtc(file) < DateTime.UtcNow.AddDays(-7))
					DeleteDownload(file);
			}
		}

		private static void DeleteDownload(string file)
		{
			try { File.Delete(file); }
			catch(IOException) { }
			catch(UnauthorizedAccessException) { }
		}
	}
}
