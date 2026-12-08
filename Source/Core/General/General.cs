
#region ================== Copyright (c) 2007 Pascal vd Heiden

/*
 * Copyright (c) 2007 Pascal vd Heiden, www.codeimp.com
 * This program is released under GNU General Public License
 * 
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 * 
 */

#endregion

#region ================== Namespaces

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Actions;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Plugins;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Types;
using CodeImp.DoomBuilder.Windows;

#endregion

namespace CodeImp.DoomBuilder
{
	public static class General
	{
		#region ================== API Declarations and Mono compatibility

#if MONO_WINFORMS
		public static void ApplyMonoListViewFix(System.Windows.Forms.ListView listview)
		{
			if (listview.View == System.Windows.Forms.View.List)
			{
				listview.View = System.Windows.Forms.View.SmallIcon;
			}
		}
		
		public static void ApplyDataGridViewFix(System.Windows.Forms.DataGridView gridview)
		{
			if (gridview.RowsDefaultCellStyle != null && gridview.RowsDefaultCellStyle.Padding != new System.Windows.Forms.Padding(0,0,0,0))
			{
				gridview.RowsDefaultCellStyle.Padding = new System.Windows.Forms.Padding(0,0,0,0);
			}
		}
#else
		public static void ApplyMonoListViewFix(System.Windows.Forms.ListView listview) {}
		public static void ApplyDataGridViewFix(System.Windows.Forms.DataGridView gridview) {}
#endif

#if NO_WIN32
	internal const string TASKBAR_APP_ID = "UltimateZoneBuilder.Editor";
	internal static void SetTaskbarIdentity() { }

	internal static void InvokeUIActions(MainForm mainform)
    {
		mainform.Invoke(new System.Action(() => { mainform.ProcessQueuedUIActions(); }));
	}

	internal static bool MessageBeep(MessageBeepType type)
	{
		System.Media.SystemSounds.Beep.Play();
		return true;
	}

	internal static bool LockWindowUpdate(IntPtr hwnd)
	{
		return true;
	}

	internal unsafe static void ZeroPixels(PixelColor* pixels, int size)
	{
		var transparent = new PixelColor(0,0,0,0);
		for (int i = 0; i < size; i++)
			pixels[i] = transparent;
	}

	internal static void SetComboBoxItemHeight(ComboBox combobox, int height)
	{
	}

#else
		internal const string TASKBAR_APP_ID = "UltimateZoneBuilder.Editor";

		[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
		private static extern int SetCurrentProcessExplicitAppUserModelID(string appid);

		private static void SetTaskbarIdentity()
		{
			SetCurrentProcessExplicitAppUserModelID(TASKBAR_APP_ID);
		}

		[DllImport("user32.dll")]
		internal static extern bool LockWindowUpdate(IntPtr hwnd);

		[DllImport("kernel32.dll", EntryPoint = "RtlZeroMemory", SetLastError = false)]
		static extern void ZeroMemory(IntPtr dest, int size);

		internal unsafe static void ZeroPixels(PixelColor* pixels, int size) { ZeroMemory(new IntPtr(pixels), size * sizeof(PixelColor)); }

		[DllImport("user32.dll", EntryPoint = "SendMessage", SetLastError = true, CallingConvention = CallingConvention.StdCall)]
		static extern int SendMessage(IntPtr hwnd, uint Msg, IntPtr wParam, IntPtr lParam);

		internal static void SetComboBoxItemHeight(ComboBox combobox, int height)
		{
			SendMessage(combobox.Handle, General.CB_SETITEMHEIGHT, new IntPtr(-1), new IntPtr(height));
		}

		[DllImport("user32.dll", EntryPoint = "PostMessage", SetLastError = true, CallingConvention = CallingConvention.StdCall)]
        static extern int PostMessage(IntPtr hwnd, uint Msg, IntPtr wParam, IntPtr lParam);

		internal static void InvokeUIActions(MainForm mainform)
        {
			PostMessage(mainform.Handle, General.WM_UIACTION, IntPtr.Zero, IntPtr.Zero);
		}

		[DllImport("user32.dll", SetLastError = true)]
		internal static extern bool MessageBeep(MessageBeepType type);

		[DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
		private static extern uint GetShortPathName([MarshalAs(UnmanagedType.LPTStr)] string longpath, [MarshalAs(UnmanagedType.LPTStr)]StringBuilder shortpath, uint buffersize);
#endif

		#endregion

		#region ================== Constants

		internal const int WM_USER = 0x400;
        internal const int WM_UIACTION = WM_USER + 1;
		internal const int WM_SYSCOMMAND = 0x112;
        internal const int WM_MOUSEHWHEEL = 0x020E;
		internal const int WM_MOUSEWHEEL = 0x20A;
        internal const int SC_KEYMENU = 0xF100;
		internal const int CB_SETITEMHEIGHT = 0x153;
		
		private const string LEGACY_SETTINGS_FILE = "UDBuilder.cfg";
		internal const string SETTINGS_FILE = "UZBuilder.cfg";
		private const string DEFAULT_SETTINGS_FILE = "UZBuilder.default.cfg";
		private const string SETTINGS_DIR = "Ultimate Zone Builder";
		private const string LOG_FILE = "UZBuilder.log";
		private const string GAME_CONFIGS_DIR = "Configurations";
		private const string COMPILERS_DIR = "Compilers";
		private const string PLUGINS_DIR = "Plugins";
		private const string SCRIPTS_DIR = "Scripting";
		private const string SCREENSHOTS_DIR = "Screenshots";
		private const string SNIPPETS_DIR = "Snippets";
		private const string MAP_RESTORE_DIR = "Restore";
		private const string SPRITES_DIR = "Sprites";
		private const string TEXTURES_DIR = "Textures";
		private const string HELP_FILE = "Refmanual.chm";

		#endregion

		#region ================== Variables

		private static string apppath;
		private static string settingspath;
		private static string restorepath;
		private static string logfile;
		private static string temppath;
		private static string configspath;
		private static string compilerspath;
		private static string scriptspath;
		private static string snippetspath;
		private static string screenshotspath;
		private static string pluginspath;
		private static string spritespath;
		private static string texturespath;
		
		private static Assembly thisasm;
		private static MainForm mainwindow;
		private static ProgramConfiguration settings;
		private static MapManager map;
		private static EditingManager editing;
		private static ActionManager actions;
		private static HintsManager hints;
		private static PluginManager plugins;
		private static ColorCollection colors;
		private static TypesManager types;
		private static ErrorLogger errorlogger;
		private static string commithash;
		
		private static List<ConfigurationInfo> configs;
		private static List<CompilerInfo> compilers;
		private static List<NodebuilderInfo> nodebuilders;
		private static Dictionary<string, ScriptConfiguration> scriptconfigs;
		private static Dictionary<string, ScriptConfiguration> compiledscriptconfigs;
		
		private static bool debugbuild;
		
		private static string[] cmdargs;
		private static string autoloadfile;
		private static string autoloadmap;
		private static string autoloadconfig;
		private static string autoloadscriptconfig;
		private static bool autoloadstrictpatches;
		private static DataLocationList autoloadresources;
		private static bool delaymainwindow;
		private static bool nosettings;
		private static bool skipupdate;
		private static bool portablemode;
		private static bool debugrenderdevice;

		private static readonly Random random = new Random();

		private static ToastManager toastmanager;

		private static AutoSaver autosaver;
		private static DiscordRichPresence discordpresence;

		#endregion

		#region ================== Properties

		public static Assembly ThisAssembly { get { return thisasm; } }
		public static string AppPath { get { return apppath; } }
		public static string TempPath { get { return temppath; } }
		public static string ConfigsPath { get { return configspath; } }
		internal static string SettingsPath { get { return settingspath; } }
		internal static string UserSettingsFile => Path.Combine(settingspath, SETTINGS_FILE);
		internal static string MapRestorePath { get { return restorepath; } }
		internal static string LogFile { get { return logfile; } }
		public static string CompilersPath { get { return compilerspath; } }
		public static string PluginsPath { get { return pluginspath; } }
		public static string SpritesPath { get { return spritespath; } }
		internal static string TexturesPath { get { return texturespath; } }
		public static string SnippetsPath { get { return snippetspath; } }
		public static string DefaultScreenshotsPath { get { return screenshotspath; } }
		public static ICollection<string> CommandArgs { get { return Array.AsReadOnly(cmdargs); } }
		internal static MainForm MainWindow { get { return mainwindow; } }
		public static IMainForm Interface { get { return mainwindow; } }
		public static ProgramConfiguration Settings { get { return settings; } }
		public static ColorCollection Colors { get { return colors; } }
		internal static List<ConfigurationInfo> Configs { get { return configs; } }
		internal static List<NodebuilderInfo> Nodebuilders { get { return nodebuilders; } }
		internal static List<CompilerInfo> Compilers { get { return compilers; } }
		internal static Dictionary<string, ScriptConfiguration> ScriptConfigs { get { return scriptconfigs; } }
		internal static Dictionary<string, ScriptConfiguration> CompiledScriptConfigs { get { return compiledscriptconfigs; } }
		public static MapManager Map { get { return map; } }
		public static ActionManager Actions { get { return actions; } }
		public static HintsManager Hints { get { return hints; } }
		internal static PluginManager Plugins { get { return plugins; } }
		public static bool DebugBuild { get { return debugbuild; } }
		public static TypesManager Types { get { return types; } }
		public static string AutoLoadFile { get { return autoloadfile; } }
		public static string AutoLoadMap { get { return autoloadmap; } }
		public static string AutoLoadConfig { get { return autoloadconfig; } }
		public static string AutoLoadScriptConfig { get { return autoloadscriptconfig; } }
		public static bool AutoLoadStrictPatches { get { return autoloadstrictpatches; } }
		public static DataLocationList AutoLoadResources { get { return new DataLocationList(autoloadresources); } }
		public static bool DelayMainWindow { get { return delaymainwindow; } }
		public static bool NoSettings { get { return nosettings; } }
		internal static bool IsBatchMapCheck { get; private set; }
		public static bool DebugRenderDevice { get { return debugrenderdevice; } }
		public static EditingManager Editing { get { return editing; } }
		public static ErrorLogger ErrorLogger { get { return errorlogger; } }
		public static string CommitHash { get { return commithash; } }
		public static ToastManager ToastManager { get => toastmanager; }
		internal static AutoSaver AutoSaver { get => autosaver; }
		internal static DiscordRichPresence DiscordPresence { get { return discordpresence; } }

		#endregion

		#region ================== Configurations

		/// <summary>
		/// Checks if a given game configuration file exists.
		/// </summary>
		/// <param name="filename">The file name of the game configuration file.</param>
		/// <returns>true if the game configuration exists, false if it doesn't</returns>
		internal static bool ConfigurationInfoExist(string filename) => configs.Any(ci => string.Compare(Path.GetFileNameWithoutExtension(ci.Filename), Path.GetFileNameWithoutExtension(filename), true) == 0);

		internal static ConfigurationInfo GetConfigurationInfo(string filename)
		{
			foreach(ConfigurationInfo ci in configs)
			{
				if(string.Compare(Path.GetFileNameWithoutExtension(ci.Filename),
								  Path.GetFileNameWithoutExtension(filename), true) == 0)
				{
					return ci;
				}
			}

			return null;
		}

		private static Configuration LoadGameConfiguration(string filename)
		{
			string filepathname = Path.Combine(configspath, filename);
			
			try
			{
				Configuration cfg = new Configuration(filepathname, true);

				if(cfg.ErrorResult)
				{
					errorlogger.Add(ErrorType.Error, "Unable to load the game configuration file \"" + filename + "\". " +
													 "Error in file \"" + cfg.ErrorFile + "\" near line " + cfg.ErrorLine + ": " + cfg.ErrorDescription);
					return null;
				}
				if(cfg.ReadSetting("type", "") != "Doom Builder 2 Game Configuration")
				{
					errorlogger.Add(ErrorType.Error, "Unable to load the game configuration file \"" + filename + "\". " +
													 "This configuration is not a Doom Builder 2 game configuration.");
					return null;
				}

				return cfg;
			}
			catch(Exception e)
			{
				errorlogger.Add(ErrorType.Error, "Unable to load the game configuration file \"" + filename + "\". " + e.GetType().Name + ": " + e.Message);
				General.WriteLog(e.StackTrace);
				return null;
			}
		}

		private static void LoadAllGameConfigurations()
		{
			mainwindow.DisplayLoadingProgress("Loading game configurations...");

			configs = new List<ConfigurationInfo>();

			string[] filenames = Directory.GetFiles(configspath, "*.cfg", SearchOption.TopDirectoryOnly);

			foreach(string filepath in filenames)
			{
				Configuration cfg = LoadGameConfiguration(Path.GetFileName(filepath));
				if(cfg != null)
				{
					string fullfilename = Path.GetFileName(filepath);
					ConfigurationInfo cfginfo = new ConfigurationInfo(cfg, fullfilename);
					
					General.WriteLogLine("Registered game configuration \"" + cfginfo.Name + "\" from \"" + fullfilename + "\"");
					configs.Add(cfginfo);
				}
			}

			configs.Sort();
		}

		private static void LoadAllNodebuilderConfigurations(List<KeyValuePair<string, Configuration>> configurations)
		{
			mainwindow.DisplayLoadingProgress("Loading nodebuilder configurations...");

			nodebuilders = new List<NodebuilderInfo>();

			foreach(var entry in configurations)
			{
				string filename = Path.GetFileName(entry.Key);
				Configuration cfg = entry.Value;
				try
				{
					IDictionary builderslist = cfg.ReadSetting("nodebuilders", new Hashtable());
					foreach(DictionaryEntry builder in builderslist)
					{
						if(!(builder.Value is IDictionary)) continue;
						try
						{
							nodebuilders.Add(new NodebuilderInfo(filename, builder.Key.ToString(), cfg));
						}
						catch(Exception e)
						{
							errorlogger.Add(ErrorType.Error, "Unable to load the nodebuilder configuration \"" + builder.Key + "\" from \"" + filename + "\". Error: " + e.Message);
						}
					}
				}
				catch(Exception)
				{
					errorlogger.Add(ErrorType.Error, "Unable to load the compiler configuration file \"" + filename + "\".");
				}
			}

			nodebuilders.Sort();
		}

		private static void LoadAllScriptConfigurations()
		{
			mainwindow.DisplayLoadingProgress("Loading script configurations...");
			
			scriptconfigs = new Dictionary<string, ScriptConfiguration>(StringComparer.Ordinal);
			compiledscriptconfigs = new Dictionary<string, ScriptConfiguration>(StringComparer.Ordinal);
			
			string[] filenames = Directory.GetFiles(scriptspath, "*.cfg", SearchOption.TopDirectoryOnly);
			foreach(string filepath in filenames)
			{
				try
				{
					Configuration cfg = new Configuration(filepath, true);

					if(cfg.ErrorResult)
					{
						errorlogger.Add(ErrorType.Error, "Unable to load the script configuration file \"" + Path.GetFileName(filepath) + "\". " +
														"Error in file \"" + cfg.ErrorFile + "\" near line " + cfg.ErrorLine + ": " + cfg.ErrorDescription);
					}
					else
					{
						try
						{
							ScriptConfiguration scfg = new ScriptConfiguration(cfg);
							string filename = Path.GetFileName(filepath);
							scriptconfigs.Add(filename.ToLowerInvariant(), scfg);

							if(scfg.ScriptType == ScriptType.ACS)
								compiledscriptconfigs.Add(filename.ToLowerInvariant(), scfg);
						}
						catch(Exception e)
						{
							errorlogger.Add(ErrorType.Error, "Unable to load the script configuration \"" + Path.GetFileName(filepath) + "\". Error: " + e.Message);
						}
					}
				}
				catch(Exception e)
				{
					errorlogger.Add(ErrorType.Error, "Unable to load the script configuration file \"" + Path.GetFileName(filepath) + "\". Error: " + e.Message);
					General.WriteLogLine(e.StackTrace);
				}
			}
		}

		private static List<KeyValuePair<string, Configuration>> LoadAllCompilerConfigurations()
		{
			Dictionary<string, CompilerInfo> addedcompilers = new Dictionary<string, CompilerInfo>(StringComparer.Ordinal);
			var configurations = new List<KeyValuePair<string, Configuration>>();

			mainwindow.DisplayLoadingProgress("Loading compiler configurations...");

			compilers = new List<CompilerInfo>();

			string[] filenames = Directory.GetFiles(compilerspath, "*.cfg", SearchOption.AllDirectories);
			foreach(string filepath in filenames)
			{
				try
				{
					Configuration cfg = new Configuration(filepath, true);

					if(cfg.ErrorResult)
					{
						errorlogger.Add(ErrorType.Error, "Unable to load the compiler configuration file \"" + Path.GetFileName(filepath) + "\". " +
														 "Error in file \"" + cfg.ErrorFile + "\" near line " + cfg.ErrorLine + ": " + cfg.ErrorDescription);
					}
					else
					{
						configurations.Add(new KeyValuePair<string, Configuration>(filepath, cfg));

						IDictionary compilerslist = cfg.ReadSetting("compilers", new Hashtable());
						foreach(DictionaryEntry de in compilerslist)
						{
							if(de.Value is IDictionary)
							{
								CompilerInfo info = new CompilerInfo(Path.GetFileName(filepath), de.Key.ToString(), Path.GetDirectoryName(filepath), cfg);
								if(!addedcompilers.ContainsKey(info.Name))
								{
									compilers.Add(info);
									addedcompilers.Add(info.Name, info);
								}
								else
								{
									errorlogger.Add(ErrorType.Error, "Compiler \"" + info.Name + "\" is defined more than once. The first definition in " + addedcompilers[info.Name].FileName + " will be used.");
								}
							}
						}
					}
				}
				catch(Exception e)
				{
					errorlogger.Add(ErrorType.Error, "Unable to load the compiler configuration file \"" + Path.GetFileName(filepath) + "\". " + e.GetType().Name + ": " + e.Message);
					General.WriteLogLine(e.StackTrace);
				}
			}
			return configurations;
		}
		
		internal static NodebuilderInfo GetNodebuilderByName(string name)
		{
			foreach(NodebuilderInfo n in nodebuilders)
			{
				if(n.Name == name) return n;
			}

			return null;
		}

		/// <summary>
		/// Saves the program's configuration
		/// </summary>
		internal static void SaveSettings()
		{
			if (!General.NoSettings)
				General.Settings.Save(UserSettingsFile);
		}

		/// <summary>
		/// Saves the game configuration settings, like engine, resources etc.
		/// </summary>
		internal static void SaveGameSettings(bool includeDefaults = false)
		{
			if (configs != null) foreach (ConfigurationInfo ci in configs) ci.SaveSettings(includeDefaults);
		}
		
		#endregion

		#region ================== Startup

		[STAThread]
		internal static void Main(string[] args)
		{
			if(args.Length == 2 && args[0] == FileIntegrityForm.RepairArgument)
			{
				FileIntegrityForm.RunStandalone(args[1]);
				return;
			}
			if(args.Length != 2 || args[0] != BatchMapCheckWorker.Argument)
			{
				RunApplication(args, null);
				return;
			}

			string directory = Path.GetFullPath(args[1]);
			if(!BatchMapCheckWorker.HasRequest(directory)) return;
			IsBatchMapCheck = true;
			try { RunApplication(new[] { "-delaywindow" }, directory); }
			catch(Exception ex) { BatchMapCheckWorker.WriteFailure(directory, ex); }
		}

		private static void PrefetchStartupFiles(string directory, string pattern)
		{
			string[] files;
			try { files = Directory.GetFiles(directory, pattern); }
			catch(IOException) { return; }
			catch(UnauthorizedAccessException) { return; }

			var options = new ParallelOptions { MaxDegreeOfParallelism = Math.Min(Environment.ProcessorCount, 4) };
			Parallel.ForEach(files, options, () => new byte[64 * 1024], (filename, state, buffer) =>
			{
				try
				{
					using(var stream = File.Open(filename, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
					{
						int remaining = 2 * 1024 * 1024;
						while(remaining > 0)
						{
							int count = stream.Read(buffer, 0, Math.Min(remaining, buffer.Length));
							if(count == 0) break;
							remaining -= count;
						}
					}
				}
				catch(IOException) { }
				catch(UnauthorizedAccessException) { }
				return buffer;
			}, buffer => { });
		}

		private static void RunApplication(string[] args, string batchCheckDirectory)
		{
			Stopwatch startupwatch = Stopwatch.StartNew();
			if(!IsBatchMapCheck) SetTaskbarIdentity();
			#if DEBUG
				debugbuild = true;
			#else
				debugbuild = false;
				if(!IsBatchMapCheck)
				{
					AppDomain.CurrentDomain.UnhandledException += CurrentDomainOnUnhandledException;
					Application.ThreadException += Application_ThreadException;
				}
			#endif

			Application.EnableVisualStyles();
			Application.SetCompatibleTextRenderingDefault(false);

			Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;

			CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;

			Thread.CurrentThread.Name = "Main Application";

			
			thisasm = Assembly.GetExecutingAssembly();
			
			apppath = Path.GetDirectoryName(Application.ExecutablePath);

			ParseCommandLineArgs(args);

			temppath = batchCheckDirectory ?? Path.GetTempPath();
			settingspath = batchCheckDirectory ?? (portablemode ? apppath : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), SETTINGS_DIR));
			restorepath = Path.Combine(settingspath, MAP_RESTORE_DIR);
			configspath = Path.Combine(apppath, GAME_CONFIGS_DIR);
			compilerspath = Path.Combine(apppath, COMPILERS_DIR);
			pluginspath = Path.Combine(apppath, PLUGINS_DIR);
			scriptspath = Path.Combine(apppath, SCRIPTS_DIR);
			snippetspath = Path.Combine(apppath, SNIPPETS_DIR);
			screenshotspath = Path.Combine(apppath, SCREENSHOTS_DIR).Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
			spritespath = Path.Combine(apppath, SPRITES_DIR);
			texturespath = Path.Combine(apppath, TEXTURES_DIR);
			logfile = Path.Combine(settingspath, LOG_FILE);
			
			if(!portablemode && !Directory.Exists(settingspath)) Directory.CreateDirectory(settingspath);

			Task.Run(() =>
			{
				PrefetchStartupFiles(pluginspath, "*.dll");
				PrefetchStartupFiles(scriptspath, "*.cfg");
			});

			var hashes = (AssemblyHashAttribute[])thisasm.GetCustomAttributes(typeof(AssemblyHashAttribute), false);
			if(hashes.Length == 1)
			{
				commithash = hashes[0].CommitHash;
			}
			else
			{
				WriteLogLine("Unable to determine commit hash. Missing AssemblyHashAttribute?");
				commithash = "0000000";
			}
			
			if(!IsBatchMapCheck && File.Exists(logfile)) File.Delete(logfile);
            string platform = Environment.Is64BitProcess ? "x64" : "x86";
			General.WriteLogLine("Ultimate Zone Builder v" + thisasm.GetName().Version + " (" + platform + ", " + commithash + ") startup");
			General.WriteLogLine("Application path:        \"" + apppath + "\"");
			General.WriteLogLine("Temporary path:          \"" + temppath + "\"");
			General.WriteLogLine("Local settings path:     \"" + settingspath + "\"");
			General.WriteLogLine("Command-line arguments:  \"" + string.Join(" ", args) + "\"");

			General.WriteLogLine("Loading program configuration...");
			settings = new ProgramConfiguration();
			string defaultsettingsfile = Path.Combine(apppath, DEFAULT_SETTINGS_FILE);
			string usersettingsfile = nosettings ? defaultsettingsfile : UserSettingsFile;
			string legacysettingsfile = nosettings ? String.Empty : Path.Combine(settingspath, LEGACY_SETTINGS_FILE);

			if(!nosettings && !IsBatchMapCheck) ApplySettingsImport(usersettingsfile);

			if(settings.Load(usersettingsfile, defaultsettingsfile, legacysettingsfile))
			{
				if(!IsBatchMapCheck) EditorAppearance.Refresh();
				General.WriteLogLine("Startup timing: platform and program configuration " + startupwatch.ElapsedMilliseconds + " ms");
				long startupphasestart = startupwatch.ElapsedMilliseconds;
				errorlogger = new ErrorLogger();

				autosaver = new AutoSaver();

				actions = new ActionManager();
				
				General.Actions.BindMethods(typeof(General));

				hints = new HintsManager();

				MapSet.Initialize();

				General.WriteLogLine("Loading main interface window...");
				mainwindow = new MainForm();
				mainwindow.SetupInterface();
				mainwindow.UpdateInterface();
				mainwindow.UpdateThingsFilters();
				if(!IsBatchMapCheck)
				{
					discordpresence = DiscordRichPresence.CreateFromSettings();
					if(discordpresence != null) discordpresence.UpdateActivity();
				}
				General.WriteLogLine("Startup timing: main interface " + (startupwatch.ElapsedMilliseconds - startupphasestart) + " ms");
				startupphasestart = startupwatch.ElapsedMilliseconds;

				if(!delaymainwindow)
				{
					General.WriteLogLine("Showing main interface window...");
					mainwindow.DisplayStatus(StatusType.Busy, "Loading plugins...");
					mainwindow.Show();
					mainwindow.Update();
				}

				toastmanager = new ToastManager(mainwindow.Display);
				RegisterToasts();
				
				General.WriteLogLine("Loading plugins...");
				plugins = new PluginManager();
				mainwindow.BeginToolbarUpdate();
				try { plugins.LoadAllPlugins(); }
				finally { mainwindow.EndToolbarUpdate(); }
				General.WriteLogLine("Startup timing: plugins " + (startupwatch.ElapsedMilliseconds - startupphasestart) + " ms");
				startupphasestart = startupwatch.ElapsedMilliseconds;

				toastmanager.RegisterActions();
				toastmanager.LoadSettings(settings.Config);
				
				General.WriteLogLine("Loading game configurations...");
				LoadAllGameConfigurations();

				General.WriteLogLine("Creating editing modes manager...");
				editing = new EditingManager();
				General.WriteLogLine("Startup timing: game configurations and editing modes " + (startupwatch.ElapsedMilliseconds - startupphasestart) + " ms");
				startupphasestart = startupwatch.ElapsedMilliseconds;
				
				General.WriteLogLine("Applying configuration settings...");
				actions.ApplyDefaultShortcutKeys();
				mainwindow.ApplyShortcutKeys();
				foreach(ConfigurationInfo info in configs) info.ApplyDefaults(null);
				
				General.WriteLogLine("Loading compiler configurations...");
				var compilerconfigurations = LoadAllCompilerConfigurations();

				General.WriteLogLine("Loading nodebuilder configurations...");
				LoadAllNodebuilderConfigurations(compilerconfigurations);
				
				General.WriteLogLine("Loading script configurations...");
				LoadAllScriptConfigurations();
				
				General.WriteLogLine("Loading color settings...");
				colors = new ColorCollection(settings.Config);
				
				General.WriteLogLine("Creating types manager...");
				types = new TypesManager();
				
				if(IsBatchMapCheck)
				{
					BatchMapCheckWorker.Run(batchCheckDirectory);
					return;
				}

				if(delaymainwindow) mainwindow.PerformAutoMapLoading();
				
				General.WriteLogLine("Startup timing: compilers, scripts, colors and types " + (startupwatch.ElapsedMilliseconds - startupphasestart)
					+ " ms; total " + startupwatch.ElapsedMilliseconds + " ms");
				General.WriteLogLine("Startup done");
				mainwindow.DisplayReady();
				
				if(errorlogger.IsErrorAdded)
				{
					mainwindow.DisplayStatus(StatusType.Warning, "There were errors during program startup!");
					if(!delaymainwindow && General.Settings.ShowErrorsWindow) mainwindow.ShowErrors();
				}

				bool noneenabled = true;
				for(int i = 0; i < configs.Count; i++) 
				{
					if(configs[i].Enabled) 
					{
						noneenabled = false;
						break;
					}
				}

				if(noneenabled) 
				{
					if(MessageBox.Show("No game configurations are currently enabled.\nPlease enable at least one game configuration", "Warning", MessageBoxButtons.OK) == DialogResult.OK) 
						mainwindow.ShowConfiguration();
				}

				if(Directory.Exists(restorepath))
				{
					foreach(string backup in Directory.GetFiles(restorepath, "*.restore"))
					{
						if((DateTime.Now - File.GetLastWriteTime(backup)).TotalDays > 30)
						{
							File.Delete(backup);
							WriteLogLine("Removed \"" + backup + "\" map backup.");
						}
					}
				}

				UpdateChecker.Initialize(!nosettings && !skipupdate && settings.CheckForUpdates);

				Application.Run(mainwindow);
			}
			else
			{
				if(IsBatchMapCheck) throw new InvalidOperationException("Could not load the editor settings for analysis.");
				Terminate(false);
			}
		}

		internal static void SaveBatchCheckSettings(string directory)
		{
			if(!settings.Config.SaveConfiguration(Path.Combine(directory, SETTINGS_FILE)))
				throw new IOException("Could not copy the program settings for analysis.");
		}

		private static void ApplySettingsImport(string path)
		{
			try
			{
				if(SettingsBackup.ApplyPendingImport(path, out string previous))
					WriteLogLine(previous == null
						? "Imported program settings."
						: "Imported program settings. Previous settings saved to \"" + previous + "\".");
			}
			catch(Exception ex) when(SettingsBackup.IsFileError(ex))
			{
				WriteLogLine("Could not import program settings. " + ex.Message);
				MessageBox.Show("Could not import your settings. " + ex.Message + Environment.NewLine + Environment.NewLine
					+ "UZB will open with its current settings.", "Import Settings",
					MessageBoxButtons.OK, MessageBoxIcon.Warning);
			}
		}

		internal static void WithBatchAnalysisMap(string filename, MapOptions options, System.Action analyze)
		{
			if(!IsBatchMapCheck) throw new InvalidOperationException("Batch analysis requires an isolated process.");
			map = new MapManager();
			try
			{
				if(!map.InitializeAnalysisMap(filename, options))
					throw new InvalidDataException("Could not load map " + options.CurrentName + ".");
				analyze();
			}
			finally
			{
				try { map.Dispose(); }
				finally { map = null; }
			}
		}

		private static void RegisterToasts()
		{
			toastmanager.RegisterToast("resourcewarningsanderrors", "Resource warnings and errors", "When there are errors or warning while (re)loading the resources");
			toastmanager.RegisterToast("autosave", "Autosave", "Notifications related to autosaving");
		}

		private static void ParseCommandLineArgs(string[] args)
		{
			autoloadresources = new DataLocationList();
			
			cmdargs = args;
			
			Queue<string> argslist = new Queue<string>(args);
			
			while(argslist.Count > 0)
			{
				string curarg = argslist.Dequeue();
				
				if(string.Compare(curarg, "-DELAYWINDOW", true) == 0)
				{
					delaymainwindow = true;
				}
				else if(string.Compare(curarg, "-NOSETTINGS", true) == 0)
				{
					nosettings = true;
				}
				else if(string.Equals(curarg, "-skipupdate", StringComparison.OrdinalIgnoreCase))
				{
					skipupdate = true;
				}
				else if(string.Compare(curarg, "-MAP", true) == 0)
				{
					autoloadmap = argslist.Dequeue()?.ToUpperInvariant();
				}
				else if((string.Compare(curarg, "-CFG", true) == 0) ||
						(string.Compare(curarg, "-CONFIG", true) == 0))
				{
					autoloadconfig = argslist.Dequeue();
				}
				else if (string.Compare(curarg, "-SCRIPTCONFIG", true) == 0)
				{
					autoloadscriptconfig = argslist.Dequeue().ToLowerInvariant();
				}
				else if(string.Compare(curarg, "-STRICTPATCHES", true) == 0)
				{
					autoloadstrictpatches = true;
				}
				else if(string.Compare(curarg, "-PORTABLE", true) == 0)
				{
					try
					{
						WindowsIdentity identity = WindowsIdentity.GetCurrent();
						if(identity != null)
						{
							WindowsPrincipal principal = new WindowsPrincipal(identity);
							DirectorySecurity security = Directory.GetAccessControl(apppath);
							AuthorizationRuleCollection authrules = security.GetAccessRules(true, true, typeof(SecurityIdentifier));

							foreach(FileSystemAccessRule accessrule in authrules)
							{
								SecurityIdentifier id = accessrule.IdentityReference as SecurityIdentifier;
								if(id == null || !principal.IsInRole(id)) continue;
								if((FileSystemRights.WriteData & accessrule.FileSystemRights) != FileSystemRights.WriteData) continue;
								
								if(accessrule.AccessControlType == AccessControlType.Allow) 
								{
									portablemode = true;
								} 
								else if(accessrule.AccessControlType == AccessControlType.Deny) 
								{
									portablemode = false;
									break;
								}
							}
						}
					} 
					catch(Exception) { }

					if(!portablemode) ShowWarningMessage("Failed to enable portable mode.\nMake sure you have write premission for \"" + apppath + "\" directory.", MessageBoxButtons.OK);
				}
				else if(string.Compare(curarg, "-RESOURCE", true) == 0)
				{
					DataLocation dl = new DataLocation();

					string resourcetype = argslist.Dequeue();
					if(string.Compare(resourcetype, "WAD", true) == 0)
						dl.type = DataLocation.RESOURCE_WAD;
					else if(string.Compare(resourcetype, "DIR", true) == 0)
						dl.type = DataLocation.RESOURCE_DIRECTORY;
					else if(string.Compare(resourcetype, "PK3", true) == 0)
						dl.type = DataLocation.RESOURCE_PK3;
					else
					{
						General.WriteLogLine("Unexpected resource type \"" + resourcetype + "\" in program parameters. Expected \"wad\", \"dir\" or \"pk3\".");
						break;
					}

					while(string.IsNullOrEmpty(dl.location))
					{
						curarg = argslist.Dequeue();

						if((string.Compare(curarg, "ROOTTEXTURES", true) == 0) &&
						   (dl.type == DataLocation.RESOURCE_DIRECTORY))
						{
							dl.option1 = true;
						}
						else if((string.Compare(curarg, "ROOTFLATS", true) == 0) &&
								(dl.type == DataLocation.RESOURCE_DIRECTORY))
						{
							dl.option2 = true;
						}
						else if((string.Compare(curarg, "STRICTPATCHES", true) == 0) &&
								(dl.type == DataLocation.RESOURCE_WAD))
						{
							dl.option1 = true;
						}
						else if(string.Compare(curarg, "NOTEST", true) == 0)
						{
							dl.notfortesting = true;
						}
						else
						{
							if(dl.type == DataLocation.RESOURCE_DIRECTORY)
							{
								if(Directory.Exists(curarg))
									dl.location = curarg;
							}
							else
							{
								if(File.Exists(curarg))
									dl.location = curarg;
							}
							
							if(string.IsNullOrEmpty(dl.location))
							{
								General.WriteLogLine("Unexpected argument \"" + curarg + "\" in program parameters. Expected a valid resource option or a resource filename.");
								break;
							}
						}
					}

					if(!string.IsNullOrEmpty(dl.location))
						autoloadresources.Add(dl);
				}
				else if (string.Compare(curarg, "-DEBUGRENDERDEVICE", true) == 0)
				{
					debugrenderdevice = true;
				}
				else
				{
					if(autoloadfile == null)
					{
						if(File.Exists(curarg))
						{
							autoloadfile = curarg.Trim();
						}
						else
						{
							General.WriteLogLine("Cannot find the specified file \"" + curarg + "\"");
						}
					}
				}
			}
		}
		
		internal static void CancelAutoMapLoad()
		{
			autoloadfile = null;
		}
		
#endregion
		
#region ================== Terminate

		public static void Exit(bool properexit)
		{
			if(properexit)
			{
				while((Form.ActiveForm != mainwindow) && (Form.ActiveForm != null))
					Form.ActiveForm.Close();

				mainwindow.Close();
			}
			else
			{
				Terminate(true);
			}
		}
		
		internal static void Terminate(bool properexit)
		{
			if(properexit)
			{
				General.WriteLogLine("Termination requested");
				
				General.Actions.UnbindMethods(typeof(General));
				
				if(colors != null) colors.SaveColors(settings.Config);
				
				actions.SaveSettings();

				SaveGameSettings();

				SaveSettings();
				
				if(discordpresence != null) { discordpresence.Dispose(); discordpresence = null; }
				if(map != null) { map.Dispose(); map = null; }
				if(editing != null) { editing.Dispose(); editing = null; }
				if(plugins != null) { plugins.Dispose(); plugins = null; }
				if(mainwindow != null) { mainwindow.Dispose(); mainwindow = null; }
				if(actions != null) { actions.Dispose(); actions = null; }
				if(types != null) { types.Dispose(); types = null; }

				General.WriteLogLine("Termination done");
				Application.Exit();
				UpdateChecker.FinishShutdown();
			}
			else
			{
				General.WriteLogLine("Immediate program termination");
				Application.Exit();
			}

			Process.GetCurrentProcess().Kill();
		}
		
#endregion
		
#region ================== Management
		
		[BeginAction("newmap")]
		internal static void NewMap()
		{
			MapOptions newoptions = new MapOptions();

			editing.DisengageVolatileMode();
			
			if(AskSaveMap())
			{
				MapOptionsForm optionswindow = new MapOptionsForm(newoptions, true);
				if(optionswindow.ShowDialog(mainwindow) == DialogResult.OK)
				{
					mainwindow.DisplayStatus(StatusType.Busy, "Creating new map...");
					Cursor.Current = Cursors.WaitCursor;
					
					mainwindow.ClearDisplay();
					mainwindow.RemoveHintsDocker();

					if(map != null) map.Dispose();
					
					plugins.OnMapNewBegin();

					errorlogger.Clear();
					
					map = new MapManager();
					if(map.InitializeNewMap(newoptions))
					{
						settings.FindDefaultDrawSettings();

						plugins.OnMapNewEnd();

						mainwindow.SetupInterface();
						mainwindow.RedrawDisplay();
						mainwindow.UpdateThingsFilters();
						mainwindow.UpdateLinedefColorPresets();
						mainwindow.UpdateInterface();
						mainwindow.AddHintsDocker();
						mainwindow.UpdateGZDoomPanel();
						mainwindow.HideInfo();
					}
					else
					{
						map.Dispose();
						map = null;

						mainwindow.ShowSplashDisplay();
					}

					if(errorlogger.IsErrorAdded)
					{
						mainwindow.DisplayStatus(StatusType.Warning, "There were errors during loading!");
						if(!delaymainwindow && settings.ShowErrorsWindow) mainwindow.ShowErrors();
					}
					else
						mainwindow.DisplayReady();

					MainWindow.ResetClock();

					Cursor.Current = Cursors.Default;
				}
			}
		}

		[BeginAction("closemap")]
		internal static void ActionCloseMap() { CloseMap(); }
		internal static bool CloseMap()
		{
			editing.DisengageVolatileMode();

			if(AskSaveMap())
			{
				mainwindow.DisplayStatus(StatusType.Busy, "Closing map...");
				WriteLogLine("Unloading map...");
				Cursor.Current = Cursors.WaitCursor;
				
				if(map != null) map.Dispose();
				map = null;
				
				errorlogger.Clear();

#if DEBUG
				DebugConsole.Clear();
#endif
				
				mainwindow.ShowSplashDisplay();
				
				Cursor.Current = Cursors.Default;
				editing.UpdateCurrentEditModes();
				mainwindow.SetupInterface();
				mainwindow.RedrawDisplay();
				mainwindow.HideInfo();
				mainwindow.UpdateThingsFilters();
				mainwindow.UpdateLinedefColorPresets();
				mainwindow.RemoveHintsDocker();
				mainwindow.UpdateGZDoomPanel();
				mainwindow.UpdateInterface();
				mainwindow.DisplayReady();
				WriteLogLine("Map unload done");
				return true;
			}
			else
			{
				return false;
			}
		}

		[BeginAction("openmap")]
		internal static void OpenMap()
		{
			editing.DisengageVolatileMode();

			OpenFileDialog openfile = new OpenFileDialog();
			openfile.Title = "Open Map";

#if NO_WIN32
			openfile.Filter = "Map files (*.wad;*.pk3)|*.wad;*.WAD;*.pk3;*.PK3";
#else
			openfile.Filter = "Map files (*.wad;*.pk3)|*.wad;*.pk3|Doom WAD Files (*.wad)|*.wad|PK3 Packages (*.pk3)|*.pk3";
#endif			

			if (!string.IsNullOrEmpty(settings.LastUsedMapFolder) && Directory.Exists(settings.LastUsedMapFolder))
			{
				openfile.RestoreDirectory = true;
				openfile.InitialDirectory = settings.LastUsedMapFolder;
			} 
			openfile.AddExtension = false;
			openfile.CheckFileExists = true;
			openfile.Multiselect = false;
			openfile.ValidateNames = true;
			if(openfile.ShowDialog(mainwindow) == DialogResult.OK)
			{
				mainwindow.Update();

				OpenMapFile(openfile.FileName, null);
			}

			openfile.Dispose();
		}

		[BeginAction("openmapincurrentwad")]
		internal static void OpenMapInCurrentWad() 
		{
			if(map == null || string.IsNullOrEmpty(map.FilePathName) || !File.Exists(map.FilePathName))
			{
				Interface.DisplayStatus(StatusType.Warning, "Unable to open map from current WAD!");
				return;
			}

			Editing.DisengageVolatileMode();

			if(!AskSaveMap()) return;
			if(map.IsPackageMap)
			{
				OpenMapFile(map.FilePathName, null);
				return;
			}

			ChangeMapForm changemapwindow = new ChangeMapForm(map.FilePathName, map.Options);
			if(changemapwindow.ShowDialog(mainwindow) != DialogResult.OK) return;

			mainwindow.DisplayStatus(StatusType.Busy, "Switching to map \"" + changemapwindow.Options.CurrentName + "\"...");
			WriteLogLine("Switching to map \"" + changemapwindow.Options.CurrentName + "\"...");
			
			Cursor.Current = Cursors.WaitCursor;

			mainwindow.BeginToolbarUpdate();
			try
			{
				plugins.OnMapCloseBegin();

				mainwindow.ClearDisplay();
				mainwindow.RemoveHintsDocker();

				map.CloseScriptEditor(false);

				plugins.OnMapCloseEnd();
				plugins.OnMapOpenBegin();
				ErrorLogger.Clear();

				if(!map.InitializeSwitchMap(changemapwindow.Options)) return;

				map.UndoRedo.ClearAllUndos();
				map.UndoRedo.ClearAllRedos();
				settings.FindDefaultDrawSettings();
				plugins.OnMapOpenEnd();

				mainwindow.SetupInterface();
				mainwindow.UpdateThingsFilters();
				mainwindow.UpdateLinedefColorPresets();
				mainwindow.UpdateInterface();
				mainwindow.HideInfo();
				mainwindow.AddHintsDocker();
				mainwindow.UpdateGZDoomPanel();
			}
			finally
			{
				mainwindow.EndToolbarUpdate();
				Cursor.Current = Cursors.Default;
			}
			mainwindow.RedrawDisplay();

			if(errorlogger.IsErrorAdded)
			{
				mainwindow.DisplayStatus(StatusType.Warning, "There were errors during loading!");
				if(!delaymainwindow && Settings.ShowErrorsWindow)
					mainwindow.ShowErrors();
			} 
			else 
			{
				mainwindow.DisplayReady();
			}
		}

		internal static void OpenMapFile(string filename, MapOptions options)
		{
			editing.DisengageVolatileMode();
			
			if(AskSaveMap())
			{
				if(MapPackageSession.IsPackage(filename))
				{
					OpenPackageMap(filename, options, true);
					return;
				}
				MapOptions chosen;
				using(var form = new OpenMapOptionsForm(filename, options))
				{
					if(!form.TryChooseMap(mainwindow)) return;
					chosen = form.Options;
				}
				OpenMapFileWithOptions(filename, chosen);
			}
		}

		private static void OpenPackageMap(string filename, MapOptions options, bool showoptions)
		{
			try
			{
				if(!showoptions && options != null)
				{
					List<BatchNodebuildMap> maps = BatchNodebuildPackage.DiscoverMaps(filename);
					var matches = maps.FindAll(m => string.Equals(m.MapName, options.CurrentName, StringComparison.OrdinalIgnoreCase));
					if(matches.Count == 1)
					{
						options.PackageEntry = matches[0].ArchiveEntry;
						options.CurrentName = matches[0].MapName;
						options.PreviousName = string.Empty;
						OpenMapFileWithOptions(filename, options);
						return;
					}
				}
				MapOptions chosen;
				using(var form = new OpenMapOptionsForm(filename, options))
				{
					if(!form.TryChooseMap(mainwindow)) return;
					chosen = form.Options;
				}
				OpenMapFileWithOptions(filename, chosen);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
			{
				ShowErrorMessage("Could not open the PK3: " + ex.Message, MessageBoxButtons.OK);
			}
		}
		
		internal static void OpenMapFileWithOptions(string filename, MapOptions options)
		{
			if(MapPackageSession.IsPackage(filename) && string.IsNullOrEmpty(options.PackageEntry))
			{
				OpenPackageMap(filename, options, false);
				return;
			}

			mainwindow.DisplayStatus(StatusType.Busy, "Opening map file...");
			Cursor.Current = Cursors.WaitCursor;

			mainwindow.BeginToolbarUpdate();
			try { LoadSelectedMap(filename, options); }
			finally { mainwindow.EndToolbarUpdate(); }

			if(map != null) mainwindow.RedrawDisplay();
			if(errorlogger.IsErrorAdded)
			{
				mainwindow.DisplayStatus(StatusType.Warning, "There were errors during loading!");
				if(!delaymainwindow && settings.ShowErrorsWindow) mainwindow.ShowErrors();
			}
			else
				mainwindow.DisplayReady();

			Cursor.Current = Cursors.Default;
		}

		private static void LoadSelectedMap(string filename, MapOptions options)
		{
			mainwindow.ClearDisplay();
			mainwindow.RemoveHintsDocker();

			if(map != null) map.Dispose();

			plugins.OnMapOpenBegin();

			errorlogger.Clear();

			map = new MapManager();
			if(map.InitializeOpenMap(filename, options))
			{
				mainwindow.AddRecentFile(filename);

				mainwindow.UpdateGZDoomPanel();
				settings.LastUsedMapFolder = Path.GetDirectoryName(filename);
				settings.FindDefaultDrawSettings();

				plugins.OnMapOpenEnd();

				mainwindow.SetupInterface();
				mainwindow.UpdateThingsFilters();
				mainwindow.UpdateLinedefColorPresets();
				mainwindow.UpdateInterface();
				mainwindow.HideInfo();
				mainwindow.AddHintsDocker();

				ClassicMode mode = Editing.Mode as ClassicMode;
				if(mode != null)
				{
					if(options != null && options.ViewPosition.IsFinite() && !float.IsNaN(options.ViewScale))
						mode.CenterOnCoordinates(options.ViewPosition, options.ViewScale);
					else
						mode.CenterInScreen();
				}
			}
			else
			{
				map.Dispose();
				map = null;

				editing.UpdateCurrentEditModes();
				mainwindow.SetupInterface();
				mainwindow.UpdateInterface();

				mainwindow.ShowSplashDisplay();
			}
		}
		
		[BeginAction("savemap")]
		internal static void ActionSaveMap() { SaveMap(); }
		internal static bool SaveMap()
		{
			if(map == null) return false;
			bool result = false;
			
			editing.DisengageVolatileMode();
			
			if(string.IsNullOrEmpty(map.FilePathName))
			{
				result = SaveMapAs();
			}
			else
			{
				if(!map.MapSaveRequired(map.FilePathName, SavePurpose.Normal))
				{
					result = map.SaveSettingsFile(map.FilePathName);
					
					mainwindow.DisplayStatus(StatusType.Info, "Map is up to date. Updated map settings file.");

					mainwindow.UpdateInterface();
					return result;
				}
				
				mainwindow.DisplayStatus(StatusType.Busy, "Saving map file...");
				Cursor.Current = Cursors.WaitCursor;

				errorlogger.IsErrorAdded = false;
				
				plugins.OnMapSaveBegin(SavePurpose.Normal);
				if(map.SaveMap(map.FilePathName, SavePurpose.Normal))
				{
					mainwindow.AddRecentFile(map.FilePathName);
					result = true;
				}
				plugins.OnMapSaveEnd(SavePurpose.Normal);

				mainwindow.UpdateInterface();

				if(errorlogger.IsErrorAdded)
				{
					mainwindow.DisplayStatus(StatusType.Warning, "There were errors during saving!");
					if(!delaymainwindow && settings.ShowErrorsWindow) mainwindow.ShowErrors();
				}
				else if(result)
				{
					mainwindow.DisplayStatus(StatusType.Info, "Map saved in " + map.FileTitle + ".");
				}
				else
				{
					mainwindow.DisplayStatus(StatusType.Info, "Map saving cancelled.");
				}

				Cursor.Current = Cursors.Default;
			}

			MainWindow.ResetClock();

			return result;
		}


		[BeginAction("savemapas")]
		internal static void ActionSaveMapAs() { SaveMapAs(); }
		internal static bool SaveMapAs()
		{
			if(map == null) return false;
			bool result = false;

			editing.DisengageVolatileMode();

			SaveFileDialog savefile = new SaveFileDialog();
#if NO_WIN32
			savefile.Filter = "Doom WAD Files (*.wad)|*.wad;*.Wad;*.wAd;*.WAd;*.waD;*.WaD;*.wAD;*.WAD";
#else
			savefile.Filter = "Doom WAD Files (*.wad)|*.wad";
#endif
			savefile.Title = "Save Map As";
			savefile.AddExtension = true;
			savefile.CheckPathExists = true;
			savefile.OverwritePrompt = true;
			savefile.ValidateNames = true;
			savefile.FileName = map.IsPackageMap ? map.Options.LevelName + ".wad" : map.FileTitle;
			if(map.FilePathName.Length > 0)
			{
				savefile.RestoreDirectory = true;
				savefile.InitialDirectory = Path.GetDirectoryName(map.FilePathName);
			}

			if(savefile.ShowDialog(mainwindow) == DialogResult.OK)
			{
				string currentfilename = (map.FilePathName.Length > 0) ? Path.GetFullPath(map.FilePathName).ToLowerInvariant() : "";
				string savefilename = Path.GetFullPath(savefile.FileName).ToLowerInvariant();
				if(currentfilename == savefilename)
				{
					SaveMap();
				}
				else
				{
					mainwindow.DisplayStatus(StatusType.Busy, "Saving map file...");
					Cursor.Current = Cursors.WaitCursor;
					
					errorlogger.IsErrorAdded = false;
					
					plugins.OnMapSaveBegin(SavePurpose.AsNewFile);
					if(map.SaveMap(savefile.FileName, SavePurpose.AsNewFile))
					{
						mainwindow.AddRecentFile(map.FilePathName);
						settings.LastUsedMapFolder = Path.GetDirectoryName(map.FilePathName);
						result = true;
					}
					plugins.OnMapSaveEnd(SavePurpose.AsNewFile);
					
					mainwindow.UpdateInterface();
					
					if(errorlogger.IsErrorAdded)
					{
						mainwindow.DisplayStatus(StatusType.Warning, "There were errors during saving!");
						if(!delaymainwindow && settings.ShowErrorsWindow) mainwindow.ShowErrors();
					}
					else if(result)
					{
						mainwindow.DisplayStatus(StatusType.Info, "Map saved in " + map.FileTitle + ".");
					}
					else
					{
						mainwindow.DisplayStatus(StatusType.Info, "Map saving cancelled.");
					}
					
					Cursor.Current = Cursors.Default;
				}
			}
			
			savefile.Dispose();

			MainWindow.ResetClock();

			Interface.FocusDisplay();

			return result;
		}


		[BeginAction("savemapinto")]
		internal static void ActionSaveMapInto() { SaveMapInto(); }
		internal static bool SaveMapInto()
		{
			if(map == null) return false;
			bool result = false;

			editing.DisengageVolatileMode();

			SaveFileDialog savefile = new SaveFileDialog();
#if NO_WIN32
			savefile.Filter = "Doom WAD Files (*.wad)|*.wad;*.Wad;*.wAd;*.WAd;*.waD;*.WaD;*.wAD;*.WAD";
#else
			savefile.Filter = "Doom WAD Files (*.wad)|*.wad";
#endif
			savefile.Title = "Save Map Into";
			savefile.AddExtension = true;
			savefile.CheckPathExists = true;
			savefile.OverwritePrompt = false;
			savefile.ValidateNames = true;
			if(savefile.ShowDialog(mainwindow) == DialogResult.OK)
			{
				mainwindow.DisplayStatus(StatusType.Busy, "Saving map file...");
				Cursor.Current = Cursors.WaitCursor;

				errorlogger.IsErrorAdded = false;
				
				plugins.OnMapSaveBegin(SavePurpose.IntoFile);
				if(map.SaveMap(savefile.FileName, SavePurpose.IntoFile))
				{
					mainwindow.AddRecentFile(map.FilePathName);
					result = true;
				}
				plugins.OnMapSaveEnd(SavePurpose.IntoFile);

				mainwindow.UpdateInterface();

				if(errorlogger.IsErrorAdded)
				{
					mainwindow.DisplayStatus(StatusType.Warning, "There were errors during saving!");
					if(!delaymainwindow && settings.ShowErrorsWindow) mainwindow.ShowErrors();
				}
				else if(result)
				{
					mainwindow.DisplayStatus(StatusType.Info, "Map saved in " + map.FileTitle + ".");
				}
				else
				{
					mainwindow.DisplayStatus(StatusType.Info, "Map saving cancelled.");
				}

				Cursor.Current = Cursors.Default;
			}

			savefile.Dispose();

			MainWindow.ResetClock();

			return result;
		}
		
		internal static bool AskSaveMap()
		{
			if (map == null)
				return true;

			bool returnvalue;

			if (map.IsChanged)
			{
				DialogResult result = MessageBox.Show(mainwindow, "Do you want to save changes to " + map.FileTitle + " (" + map.Options.CurrentName + ")?", Application.ProductName, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
				if (result == DialogResult.Yes)
				{
					if (SaveMap())
					{
						returnvalue = map.AskSaveScriptChanges();
					}
					else
					{
						returnvalue = false;
					}
				}
				else if (result == DialogResult.Cancel)
				{
					returnvalue = false;
				}
				else
				{
					returnvalue = map.AskSaveScriptChanges();
				}
			}
			else
			{
				returnvalue = map.AskSaveScriptChanges();
			}

			Interface.FocusDisplay();

			return returnvalue;
		}
		
#endregion

#region ================== Debug
		
		public static void Fail(string message)
		{
			WriteLogLine("FAIL: " + message);
#if DEBUG
			Debug.Fail(message);
#else
			ShowErrorMessage(message, MessageBoxButtons.OK);
#endif
			Terminate(false);
		}
		
		public static void WriteLogLine(string line)
		{
			lock (random)
			{
#if DEBUG
				Console.WriteLine(line);
				DebugConsole.WriteLine(DebugMessageType.LOG, line);
#endif
				try { File.AppendAllText(logfile, line + Environment.NewLine); }
				catch (Exception) { }
			}
		}

		public static void WriteLog(string text)
		{
			lock (random)
			{
#if DEBUG
				Console.Write(text);
				DebugConsole.Write(DebugMessageType.LOG, text);
#endif

				try { File.AppendAllText(logfile, text); }
				catch (Exception) { }
			}
		}
		
#endregion

#region ================== Tools
		
		public static void Swap<T>(ref T a, ref T b)
		{
			T t = a;
			a = b;
			b = t;
		}

		public static int BitsForInt(int v)
		{
			int[] LOGTABLE = new[] {
			  0, 0, 1, 1, 2, 2, 2, 2, 3, 3, 3, 3, 3, 3, 3, 3,
			  4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4,
			  5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5,
			  5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5,
			  6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6,
			  6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6,
			  6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6,
			  6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6,
			  7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7,
			  7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7,
			  7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7,
			  7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7,
			  7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7,
			  7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7,
			  7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7,
			  7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7 };
			
			int r;
			int t, tt;

			if(Int2Bool(tt = v >> 16))
			{
				r = Int2Bool(t = tt >> 8) ? 24 + LOGTABLE[t] : 16 + LOGTABLE[tt];
			}
			else
			{
				r = Int2Bool(t = v >> 8) ? 8 + LOGTABLE[t] : LOGTABLE[v];
			}
			
			return r;
		}
		
		public static float Clamp(float value, float min, float max)
		{
			return Math.Min(Math.Max(min, value), max);
		}

		public static double Clamp(double value, double min, double max)
		{
			return Math.Min(Math.Max(min, value), max);
		}

		public static int Clamp(int value, int min, int max)
		{
			return Math.Min(Math.Max(min, value), max);
		}

		public static byte Clamp(byte value, byte min, byte max)
		{
			return Math.Min(Math.Max(min, value), max);
		}

		public static int ClampAngle(int angle) 
		{
			angle %= 360;
			if(angle < 0) angle += 360;
			return angle;
		}

		public static float ClampAngle(float angle) 
		{
			angle %= 360;
			if(angle < 0) angle += 360;
			return angle;
		}

		public static double ClampAngle(double angle)
		{
			angle %= 360;
			if (angle < 0) angle += 360;
			return angle;
		}

		public static int Random(int min, int max) 
		{
			return random.Next(min, max + 1);
		}

		public static float Random(float min, float max) 
		{
			return (float)Math.Round(min + (max - min) * random.NextDouble(), 2);
		}

		public static double Random(double min, double max)
		{
			return Math.Round(min + (max - min) * random.NextDouble(), 2);
		}

		public static T GetByIndex<T>(ICollection<T> collection, int index)
		{
			IEnumerator<T> e = collection.GetEnumerator();
			for(int i = -1; i < index; i++) e.MoveNext();
			return e.Current;
		}


		public static int NextPowerOf2(int x)
		{
			x--;
			x |= x >> 1;
			x |= x >> 2;
			x |= x >> 4;
			x |= x >> 8;
			x |= x >> 16;
			x++;

			return x;
		}
		
		internal static int Bool2Int(bool v)
		{
			return v ? 1 : 0;
		}

		internal static bool Int2Bool(int v)
		{
			return (v != 0);
		}

		public static DialogResult ShowErrorMessage(string message, MessageBoxButtons buttons)
		{
			return ShowErrorMessage(message, buttons, true);
		}

		public static DialogResult ShowErrorMessage(string message, MessageBoxButtons buttons, bool log)
		{
			if(IsBatchMapCheck) throw new InvalidOperationException(message);

			if(log) WriteLogLine(message);
			
			Cursor oldcursor = Cursor.Current;
			Cursor.Current = Cursors.Default;
			
			IWin32Window window = null;
			if((Form.ActiveForm != null) && Form.ActiveForm.Visible) window = Form.ActiveForm;
			DialogResult result = MessageBox.Show(window, message, Application.ProductName, buttons, MessageBoxIcon.Error);

			Cursor.Current = oldcursor;
			
			return result;
		}

		public static DialogResult ShowWarningMessage(string message, MessageBoxButtons buttons)
		{
			return ShowWarningMessage(message, buttons, MessageBoxDefaultButton.Button1, true);
		}

		public static DialogResult ShowWarningMessage(string message, MessageBoxButtons buttons, MessageBoxDefaultButton defaultbutton)
		{
			return ShowWarningMessage(message, buttons, defaultbutton, true);
		}

		public static DialogResult ShowWarningMessage(string message, MessageBoxButtons buttons, MessageBoxDefaultButton defaultbutton, bool log)
		{
			if(IsBatchMapCheck)
			{
				ErrorLogger.Add(ErrorType.Warning, message);
				return DialogResult.Cancel;
			}

			if(log) WriteLogLine(message);

			Cursor oldcursor = Cursor.Current;
			Cursor.Current = Cursors.Default;

			IWin32Window window = null;
			if((Form.ActiveForm != null) && Form.ActiveForm.Visible) window = Form.ActiveForm;
			DialogResult result = MessageBox.Show(window, message, Application.ProductName, buttons, MessageBoxIcon.Warning, defaultbutton);

			Cursor.Current = oldcursor;

			return result;
		}

		public static void ShowHelp(string pagefile)
		{
			ShowHelp(pagefile, HELP_FILE);
		}

		public static void ShowHelp(string pagefile, string chmfile)
		{
			if(string.Equals(chmfile, HELP_FILE, StringComparison.OrdinalIgnoreCase))
			{
				string folder = Path.Combine(apppath, "Help") + Path.DirectorySeparatorChar;
				string topic = string.IsNullOrEmpty(pagefile) || pagefile == "introduction.html"
					? "index.html" : pagefile.TrimStart('/', '\\');
				string local = Path.GetFullPath(Path.Combine(folder, topic));
				if(local.StartsWith(folder, StringComparison.OrdinalIgnoreCase) && File.Exists(local))
				{
					OpenHelpDocument(local);
					return;
				}
			}

			string filepathname = Path.Combine(apppath, chmfile);
			if(!File.Exists(filepathname))
			{
				filepathname = Path.Combine(pluginspath, chmfile);
				if(!File.Exists(filepathname))
				{
					WriteLogLine("ERROR: Can't find the help file \"" + chmfile + "\"");
					ShowWarningMessage("The requested Help page is missing.", MessageBoxButtons.OK);
					return;
				}
			}
			
			Help.ShowHelp(mainwindow, filepathname, HelpNavigator.Topic, pagefile);
		}

		internal static void OpenHelpDocument(string path)
		{
			try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
			catch(System.ComponentModel.Win32Exception ex)
			{
				ShowErrorMessage("Could not open the Help page.\n" + ex.Message, MessageBoxButtons.OK);
			}
		}

		internal static string MakeTempFilename(string tempdir)
		{
			return MakeTempFilename(tempdir, "tmp");
		}

		internal static string MakeTempFilename(string tempdir, string extension)
		{
			string filename;
			const string chars = "abcdefghijklmnopqrstuvwxyz1234567890";

			do
			{
				filename = "";
				for(int i = 0; i < 8; i++) filename += chars[Random(0, chars.Length - 1)];
				filename = Path.Combine(tempdir, filename + "." + extension);
			}
			while(File.Exists(filename) || Directory.Exists(filename));

			return filename;
		}

		internal static string MakeTempDirname()
		{
			string dirname;
			const string chars = "abcdefghijklmnopqrstuvwxyz1234567890";

			do
			{
				dirname = "";
				for(int i = 0; i < 8; i++) dirname += chars[Random(0, chars.Length - 1)];
				dirname = Path.Combine(temppath, dirname);
			}
			while(File.Exists(dirname) || Directory.Exists(dirname));

			return dirname;
		}

		public static void DisplayZoomedImage(Panel panel, Image image)
		{
			if(image != null)
			{
				panel.BackgroundImage = image;

				panel.BackgroundImageLayout = ImageLayout.Zoom;
			}
		}

		public static RectangleF MakeZoomedRect(Size source, RectangleF target)
		{
			return MakeZoomedRect(new SizeF(source.Width, source.Height), target);
		}

		public static RectangleF MakeZoomedRect(Size source, Rectangle target)
		{
			return MakeZoomedRect(new SizeF(source.Width, source.Height),
								  new RectangleF(target.Left, target.Top, target.Width, target.Height));
		}
		
		public static RectangleF MakeZoomedRect(SizeF source, RectangleF target)
		{
			float scale;
			
			if((source.Width <= target.Width) && (source.Height <= target.Height))
			{
				scale = 1.0f;
			}
			else if((source.Width - target.Width) > (source.Height - target.Height))
			{
				scale = target.Width / source.Width;
			}
			else
			{
				scale = target.Height / source.Height;
			}
			
			return new RectangleF(target.Left + (target.Width - source.Width * scale) * 0.5f,
								  target.Top + (target.Height - source.Height * scale) * 0.5f,
								  source.Width * scale, source.Height * scale);
		}

		public static void OpenWebsite(string url)
		{
            string url2 = url.ToLowerInvariant();
            if (!url2.StartsWith("http://") && !url2.StartsWith("https://") && !url2.StartsWith("ftp://") && !url2.StartsWith("mailto:"))
                return;
            System.Diagnostics.Process.Start(url);
        }
		
		public static string GetShortFilePath(string longpath)
		{
#if NO_WIN32
			return longpath;
#else
			const int maxlen = 256;
			StringBuilder shortname = new StringBuilder(maxlen);
			GetShortPathName(longpath, shortname, maxlen);
			return shortname.ToString();
#endif
		}

		public static string GetLinuxFilePath(string longpath)
		{
			string linuxpath;
			linuxpath = longpath.Replace('\\', '/');
			string wineprefix = Environment.GetEnvironmentVariable("WINEPREFIX");

			if (linuxpath.Substring(0, 2) == "C:")
			{
				linuxpath = wineprefix + "/drive_c" + linuxpath.Substring(2);
			}
			else if (linuxpath.Substring(0,2) == "Z:")
			{
				linuxpath = linuxpath.Substring(2);
			}
			return linuxpath;
        }
		
		internal static ScriptConfiguration GetScriptConfiguration(ScriptType type)
		{
			if(type == ScriptType.ACS)
			{
				string compiler = (!string.IsNullOrEmpty(Map.Options.ScriptCompiler) ? Map.Options.ScriptCompiler : Map.ConfigSettings.DefaultScriptCompiler);
				foreach(KeyValuePair<string, ScriptConfiguration> group in scriptconfigs)
				{
					if(group.Key == compiler) return group.Value;
				}
			}
			else
			{
				foreach(ScriptConfiguration cfg in scriptconfigs.Values)
				{
					if(cfg.ScriptType == type) return cfg;
				}
			}

			return null;
		}

		public static bool CheckWritePremissions(string path)
		{
            try
            {
                string testFile = path + "/GZDBWriteTest.tmp";
                if (File.Exists(testFile))
                    File.Delete(testFile);
                FileStream fs = File.OpenWrite(testFile);
                fs.Close();
                File.Delete(testFile);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

		public static List<Assembly> GetPluginAssemblies()
		{
			return plugins.GetPluginAssemblies();
		}
		
#endregion

#region ==================  mxd. Uncaught exceptions handling

		private static void Application_ThreadException(object sender, ThreadExceptionEventArgs e) 
		{
			try 
			{
				ExceptionDialog dlg = new ExceptionDialog(e);
				dlg.Setup();
				if(dlg.ShowDialog() == DialogResult.Cancel) Terminate(false);
			} 
			catch
			{
				string exceptionmsg;

				try { exceptionmsg = "Fatal Windows Forms error occurred: " + e.Exception.Message + "\n\nStack Trace:\n" + e.Exception.StackTrace; }
				catch(Exception exc) { exceptionmsg = "Failed to get initial exception details: " + exc.Message + "\n\nStack Trace:\n" + exc.StackTrace; }

				try { WriteLogLine(exceptionmsg); } catch { }

				try { MessageBox.Show(exceptionmsg, "Fatal Windows Forms Error", MessageBoxButtons.OK, MessageBoxIcon.Stop); }
				finally { Process.GetCurrentProcess().Kill(); }
			}
		}

		private static void CurrentDomainOnUnhandledException(object sender, UnhandledExceptionEventArgs e) 
		{
			try
			{
				ExceptionDialog dlg = new ExceptionDialog(e);
				dlg.Setup();
				if(dlg.ShowDialog() == DialogResult.Cancel) Terminate(false);
			}
			catch
			{
				string exceptionmsg;

				try
				{
					Exception ex = (Exception)e.ExceptionObject;
					exceptionmsg = "Fatal Non-UI error:\n" + ex.Message + "\n\nStack Trace:\n" + ex.StackTrace;
				}
				catch(Exception exc)
				{
					exceptionmsg = "Failed to get initial exception details:\n" + exc.Message + "\n\nStack Trace:\n" + exc.StackTrace;
				}

				try { WriteLogLine(exceptionmsg); } catch {}

				try { MessageBox.Show(exceptionmsg, "Fatal Non-UI Error", MessageBoxButtons.OK, MessageBoxIcon.Stop); }
				finally { Process.GetCurrentProcess().Kill(); }
			}
		}

#endregion

	}
}

