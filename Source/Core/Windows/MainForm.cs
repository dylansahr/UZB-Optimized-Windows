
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
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

using CodeImp.DoomBuilder.Actions;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Controls;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.GZBuilder.Data;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Plugins;
using CodeImp.DoomBuilder.Properties;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.VisualModes;

#endregion

namespace CodeImp.DoomBuilder.Windows
{
	public partial class MainForm : DelayedForm, IMainForm
	{
		#region ================== Constants

		[DllImport("winmm.dll")]
		private static extern uint timeBeginPeriod(uint period);

		[DllImport("winmm.dll")]
		private static extern uint timeEndPeriod(uint period);

		[DllImport("winmm.dll")]
		private static extern uint timeSetEvent(uint delay, uint resolution, MultimediaTimerCallback callback, UIntPtr user, uint eventtype);

		[DllImport("winmm.dll")]
		private static extern uint timeKillEvent(uint timerid);

		[DllImport("user32.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr wparam, IntPtr lparam);

		[DllImport("user32.dll", CharSet = CharSet.Auto)]
		private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wparam, IntPtr lparam);

		[DllImport("shell32.dll")]
		private static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid riid,
			[MarshalAs(UnmanagedType.Interface)] out IPropertyStore propertystore);

		[DllImport("ole32.dll")]
		private static extern int PropVariantClear(IntPtr propvariant);

		[ComImport]
		[Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
		[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
		private interface IPropertyStore
		{
			[PreserveSig] int GetCount(out uint count);
			[PreserveSig] int GetAt(uint index, IntPtr key);
			[PreserveSig] int GetValue(IntPtr key, IntPtr value);
			[PreserveSig] int SetValue(IntPtr key, IntPtr value);
			[PreserveSig] int Commit();
		}

		private static readonly Guid APPUSERMODEL_PROPERTY_SET =
			new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");
		private static readonly Guid PROPERTY_STORE_INTERFACE =
			new Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99");

		private const int WM_PROCESSFRAME = General.WM_USER + 2;
		private const int WM_SETICON = 0x0080;
		private const int WM_SETREDRAW = 0x000b;
		private const int ICON_SMALL = 0;
		private const int ICON_BIG = 1;
		private const uint TIME_PERIODIC = 1;
		private const uint TIME_KILL_SYNCHRONOUS = 0x0100;
		
		private const int MAX_RECENT_FILES_PIXELS = 250;
		
		internal const int WARNING_FLASH_COUNT = 10;
		internal const int WARNING_FLASH_INTERVAL = 100;
		internal const int WARNING_RESET_DELAY = 5000;
		internal const int INFO_RESET_DELAY = 5000;
		internal const int ACTION_FLASH_COUNT = 3;
		internal const int ACTION_FLASH_INTERVAL = 50;
		internal const int ACTION_RESET_DELAY = 5000;
		
		internal readonly Image[,] STATUS_IMAGES = new Image[,]
		{
			{
			  Resources.Status0, Resources.Status1,
			  Resources.Status2, Resources.Warning
			},
			
			{
			  Resources.Status10, Resources.Status11,
			  Resources.Status12, Resources.WarningOff
			}
		};
		
		#endregion 

		#region ================== Delegates

		private delegate void CallBlink();
		private delegate void MultimediaTimerCallback(uint timerid, uint message, UIntPtr user, UIntPtr param1, UIntPtr param2);

		#endregion

		#region ================== mxd. Events

		public event EventHandler OnEditFormValuesChanged;

		#endregion

		#region ================== Variables

		private bool displayresized = true;
		private bool windowactive;
		
		private bool mouseinside;
		
		private bool shift, ctrl, alt;
		private MouseButtons mousebuttons;
		private MouseButtons classiceditbutton;
		private MouseInput mouseinput;
		private bool mouseexclusive;
		private int mouseexclusivebreaklevel;
		
		private object lastinfoobject;
		private long lastinfoversion = -1;
		private Sidedef lastinfosidedef;
		private SRB2WallPegging? lastinfopegging;
		private (bool Upper, bool Lower) lastinfopeggingflags;
		private bool lastinfohighlightceiling;
		private bool lastinfohighlightfloor;
		
		private ToolStripMenuItem[] recentitems;
		
		private ToolStripButton[] viewmodesbuttons;
		private ToolStripMenuItem[] viewmodesitems;

		private ToolStripButton[] geomergemodesbuttons;
		private ToolStripMenuItem[] geomergemodesitems;
		
		private List<ToolStripItem> editmodeitems;
		
		private List<PluginToolbarButton> pluginbuttons;
		private EventHandler buttonvisiblechangedhandler;
		private bool preventupdateseperators;
		private int toolbarupdatedepth;
		private IntPtr suspendedmodestoolbar;
		private bool toolbarupdatepending;
		private bool separatorupdatepending;
		private bool updatingfilters;
		private bool toolbarContextMenuShiftPressed;
		
		private StatusInfo status;
		private int statusflashcount;
		private bool statusflashicon;
		
		private IntPtr windowptr;
		private readonly string programwindowtitle;
		
		private int processingcount;
		private int processingpausecount;
		private long lastupdatetime;
		private long nextprocessframetick;
		private bool highresolutiontimeractive;
		private uint processframetimerid;
		private MultimediaTimerCallback processframetimercallback;
		private int processframemessagepending;
		private long lastdisplaycoordinatex = long.MinValue;
		private long lastdisplaycoordinatey = long.MinValue;

		private int lockupdatecount;
		private bool mapchanged;

		private Docker hintsDocker;
		private HintsPanel hintsPanel;

		private System.Timers.Timer blinkTimer; 
		private bool editformopen;

		private Graphics graphics;

		private CommandPaletteControl commandpalette;
		private ToolStripMenuItem snapmaptogrid;
		
		#endregion

		#region ================== Properties

		public bool ShiftState { get { return shift; } }
		public bool CtrlState { get { return ctrl; } }
		public bool AltState { get { return alt; } }
		new public MouseButtons MouseButtons { get { return mousebuttons; } }
		public bool MouseInDisplay { get { return mouseinside; } }
		public RenderTargetControl Display { get { return display; } }
		public bool SnapToGrid { get { return buttonsnaptogrid.Checked; } }
		public bool AutoMerge { get { return buttonautomerge.Checked; } }
		public bool MouseExclusive { get { return mouseexclusive; } }
		new public IntPtr Handle { get { return windowptr; } }
		public bool IsInfoPanelExpanded { get { return (panelinfo.Height == heightpanel1.Height); } }
		public string ActiveDockerTabName { get { return dockerspanel.IsCollpased ? "None" : dockerspanel.SelectedTabName; } }
		public bool IsActiveWindow { get { return windowactive; } }
		public StatusInfo Status { get { return status; } }
		public static Size ScaledIconSize = new Size(16, 16);
		public static SizeF DPIScaler = new SizeF(1.0f, 1.0f);
		public int ProcessingCount { get { return processingcount; } }

		#endregion

		#region ================== Constructor / Disposer

		internal MainForm()
		{
			string productversion = FileVersionInfo.GetVersionInfo(General.ThisAssembly.Location).ProductVersion;
			programwindowtitle = Application.ProductName + " v" + productversion
				+ (Environment.Is64BitProcess ? " (64-bit)" : " (32-bit)");

			using(Graphics dpigraphics = Graphics.FromHwnd(IntPtr.Zero))
				DPIScaler = new SizeF(dpigraphics.DpiX / 96, dpigraphics.DpiY / 96);

			if(DPIScaler.Width != 1.0f || DPIScaler.Height != 1.0f)
			{
				ScaledIconSize.Width = (int)Math.Round(ScaledIconSize.Width * DPIScaler.Width);
				ScaledIconSize.Height = (int)Math.Round(ScaledIconSize.Height * DPIScaler.Height);
			}
			
			InitializeComponent();
			AddThemeMenu();
			AddGridSizePresets();
			AddBatchNodebuildMenu();
			AddSettingsBackupMenu();
			AddSnapMapToGridMenu();
			this.Icon = Resources.UZB;

			windowptr = base.Handle;
			PublishTaskbarIcon();
			PublishTaskbarIdentity();
			graphics = Graphics.FromHwndInternal(windowptr);

			if(DPIScaler.Width != 1.0f)
			{
				gridlabel.Width = (int)Math.Round(gridlabel.Width * DPIScaler.Width);
				zoomlabel.Width = (int)Math.Round(zoomlabel.Width * DPIScaler.Width);
				xposlabel.Width = (int)Math.Round(xposlabel.Width * DPIScaler.Width);
				yposlabel.Width = (int)Math.Round(yposlabel.Width * DPIScaler.Width);
				warnsLabel.Width = (int)Math.Round(warnsLabel.Width * DPIScaler.Width);

				thingfilters.Size = new Size((int)(120 * DPIScaler.Width), (int)(22 * DPIScaler.Height));
				linedefcolorpresets.Size = new Size((int)(120 * DPIScaler.Width), (int)(22 * DPIScaler.Height));
				configlabel.Size = new Size((int)(280 * DPIScaler.Width), (int)(18 * DPIScaler.Height));
			}

			pluginbuttons = new List<PluginToolbarButton>();
			editmodeitems = new List<ToolStripItem>();
			labelcollapsedinfo.Text = "";
			display.Dock = DockStyle.Fill;
			
			viewmodesbuttons = new ToolStripButton[Renderer2D.NUM_VIEW_MODES];
			viewmodesbuttons[(int)ViewMode.Normal] = buttonviewnormal;
			viewmodesbuttons[(int)ViewMode.Brightness] = buttonviewbrightness;
			viewmodesbuttons[(int)ViewMode.FloorTextures] = buttonviewfloors;
			viewmodesbuttons[(int)ViewMode.CeilingTextures] = buttonviewceilings;
			viewmodesitems = new ToolStripMenuItem[Renderer2D.NUM_VIEW_MODES];
			viewmodesitems[(int)ViewMode.Normal] = itemviewnormal;
			viewmodesitems[(int)ViewMode.Brightness] = itemviewbrightness;
			viewmodesitems[(int)ViewMode.FloorTextures] = itemviewfloors;
			viewmodesitems[(int)ViewMode.CeilingTextures] = itemviewceilings;

			int numgeomodes = Enum.GetValues(typeof(MergeGeometryMode)).Length;
			geomergemodesbuttons = new ToolStripButton[numgeomodes];
			geomergemodesbuttons[(int)MergeGeometryMode.CLASSIC] = buttonmergegeoclassic;
			geomergemodesbuttons[(int)MergeGeometryMode.MERGE] = buttonmergegeo;
			geomergemodesbuttons[(int)MergeGeometryMode.REPLACE] = buttonplacegeo;
			geomergemodesitems = new ToolStripMenuItem[numgeomodes];
			geomergemodesitems[(int)MergeGeometryMode.CLASSIC] = itemmergegeoclassic;
			geomergemodesitems[(int)MergeGeometryMode.MERGE] = itemmergegeo;
			geomergemodesitems[(int)MergeGeometryMode.REPLACE] = itemreplacegeo;
			
			buttonzoom.Font = menufile.Font;
			buttonzoom.DropDownDirection = ToolStripDropDownDirection.AboveLeft;
			buttongrid.Font = menufile.Font;
			buttongrid.DropDownDirection = ToolStripDropDownDirection.AboveLeft;

			buttonvisiblechangedhandler = ToolbarButtonVisibleChanged;
			display.OnKeyReleased += display_OnKeyReleased;
			display.MouseCaptureChanged += display_MouseCaptureChanged;
			toolbarContextMenu.KeyDown += toolbarContextMenu_KeyDown;
			toolbarContextMenu.KeyUp += toolbarContextMenu_KeyUp;
			linedefcolorpresets.DropDown.MouseLeave += linedefcolorpresets_MouseLeave;
			this.MouseCaptureChanged += MainForm_MouseCaptureChanged;
			
			ApplyShortcutKeys();
			
			CreateRecentFiles();
			
			ShowSplashDisplay();

			blinkTimer = new System.Timers.Timer {Interval = 500};
			blinkTimer.Elapsed += blinkTimer_Elapsed;

#if DEBUG
			modename.Visible = false;
#else
			console.Visible = false;
#endif

			hintsPanel = new HintsPanel();
			hintsDocker = new Docker("hints", "Help", hintsPanel);

			KeyPreview = true;
			PreviewKeyDown += new PreviewKeyDownEventHandler(MainForm_PreviewKeyDown);
		}
		
		#endregion
		
		#region ================== General

		internal void EditModeChanged()
		{
			EditMode mode = (General.Editing != null ? General.Editing.Mode : null);

			if(mode != null)
			{
				General.MainWindow.CheckEditModeButton(mode.EditModeButtonName);
				General.MainWindow.DisplayModeName(mode.Attributes.DisplayName + (mode.Attributes.IsDeprecated ? " (deprecated)" : ""));
			}
			else
			{
				General.MainWindow.CheckEditModeButton("");
				General.MainWindow.DisplayModeName("");
			}

			bool isclassicmode = (mode is ClassicMode);
			for(int i = 0; i < Renderer2D.NUM_VIEW_MODES; i++)
			{
				viewmodesitems[i].Enabled = isclassicmode;
				viewmodesbuttons[i].Enabled = isclassicmode;
			}

			for(int i = 0; i < geomergemodesbuttons.Length; i++)
			{
				geomergemodesbuttons[i].Enabled = isclassicmode;
				geomergemodesitems[i].Enabled = isclassicmode;
			}

			UpdateEditMenu();
			UpdatePrefabsMenu();
			if(General.DiscordPresence != null) General.DiscordPresence.UpdateActivity();
		}

		public void MessageBeep(MessageBeepType type)
		{
			General.MessageBeep(type);
		}

		internal void SetupInterface()
		{
			dockerscollapser.Stop();
			bool visible = General.Settings.DockersPosition != 2 && General.Map != null;
			SuspendLayout();
			try
			{
				dockerspanel.Visible = visible;
				dockersspace.Visible = visible;
				if(!visible)
				{
					modestoolbar.Dock = DockStyle.Left;
					return;
				}
				dockerspanel.Expand();

				bool right = General.Settings.DockersPosition != 0;
				modestoolbar.Dock = right ? DockStyle.Left : DockStyle.Right;
				dockersspace.Dock = right ? DockStyle.Right : DockStyle.Left;
				int spacerIndex = Controls.IndexOf(display);
				if(Controls.IndexOf(dockersspace) > spacerIndex) spacerIndex++;
				Controls.SetChildIndex(dockersspace, spacerIndex);
				dockerspanel.Setup(right);
				dockerspanel.Anchor = (right ? AnchorStyles.Right : AnchorStyles.Left) | AnchorStyles.Top | AnchorStyles.Bottom;

				General.Settings.DockersWidth = Math.Max(General.Settings.DockersWidth, dockerspanel.GetCollapsedWidth());
				dockerspanel.Width = General.Settings.DockersWidth;
				dockerspanel.BringToFront();

				if(General.Settings.CollapseDockers) dockerspanel.Collapse();
			}
			finally
			{
				ResumeLayout(true);
			}
			RefreshDockersLayout();
		}

		internal void RefreshDockersLayout()
		{
			if(General.Map == null || General.Settings.DockersPosition == 2) return;
			int collapsedWidth = dockerspanel.GetCollapsedWidth();
			dockersspace.Width = General.Settings.CollapseDockers ? collapsedWidth : General.Settings.DockersWidth;
			PerformLayout();
			int width = dockerspanel.IsCollpased ? collapsedWidth : General.Settings.DockersWidth;
			int left = dockersspace.Dock == DockStyle.Right ? dockersspace.Right - width : dockersspace.Left;
			dockerspanel.SetBounds(left, dockersspace.Top, width, dockersspace.Height);
			DelayedRedraw();
		}
		
		internal void UpdateInterface()
		{
			UpdateTitle();

			UpdateStatusbar();
			
			UpdateFileMenu();
			UpdateEditMenu();
			UpdateViewMenu();
			UpdateModeMenu();
			UpdatePrefabsMenu();
			UpdateToolsMenu();
			UpdateToolbar();
			UpdateSkills();
			UpdateHelpMenu();
			if(General.DiscordPresence != null) General.DiscordPresence.UpdateActivity();
		}

		private void UpdateTitle()
		{
			string title = programwindowtitle;
			if (General.Map != null)
			{
				string maptitle = (!string.IsNullOrEmpty(General.Map.Data.MapInfo.Title) ? ": " + General.Map.Data.MapInfo.Title : "");
				title = (mapchanged ? "\u25CF " : "") + General.Map.FileTitle
					+ " (" + General.Map.Options.CurrentName + maptitle + ") - " + programwindowtitle;
			}
			if(this.Text != title) this.Text = title;
		}
		
		public void InvokeTaggedAction(object sender, EventArgs e)
		{
			this.Update();
			
			if(sender is ToolStripItem)
				General.Actions.InvokeAction(((ToolStripItem)sender).Tag.ToString());
			else if(sender is Control)
				General.Actions.InvokeAction(((Control)sender).Tag.ToString());
			else
				General.Fail("InvokeTaggedAction used on an unexpected control.");
			
			this.Update();
		}

		[EndAction("opencommandpalette")]
		public void OpenCommandPalette()
		{
			if (commandpalette == null)
			{
				commandpalette = new CommandPaletteControl();
				Controls.Add(commandpalette);

				Controls.SetChildIndex(commandpalette, 0xffff);
			}

			commandpalette.MakeVisible();
		}

		#endregion

		#region ================== Window

		protected override void OnLayout(LayoutEventArgs e)
		{
			if(statusbar != null && panelinfo != null
				&& statusbar.Parent == this && panelinfo.Parent == this
				&& Controls.GetChildIndex(statusbar) < Controls.GetChildIndex(panelinfo))
			{
				statusbar.SendToBack();
				panelinfo.Invalidate(true);
			}

			base.OnLayout(e);
		}

		protected override void OnClientSizeChanged(EventArgs e)
		{
			base.OnClientSizeChanged(e);
			if(redrawtimer == null || General.Map == null) return;
			displayresized = true;
			DelayedRedraw();
		}

		internal void LockUpdate()
		{
			lockupdatecount++;
			if(lockupdatecount == 1) General.LockWindowUpdate(this.Handle);
		}

		internal void UnlockUpdate()
		{
			lockupdatecount--;
			if(lockupdatecount == 0) General.LockWindowUpdate(IntPtr.Zero);
			if(lockupdatecount < 0) lockupdatecount = 0;
		}


		internal void UpdateMapChangedStatus()
		{
			if(General.Map == null || General.Map.IsChanged == mapchanged) return;
			mapchanged = General.Map.IsChanged;
			UpdateTitle();
		}
		
		public bool FocusDisplay()
		{
			return display.Focus();
		}

		private void MainForm_Shown(object sender, EventArgs e)
		{
			PublishTaskbarIcon();
			PublishTaskbarIdentity();

			if(!General.DelayMainWindow) PerformAutoMapLoading();
		}

		internal void PerformAutoMapLoading()
		{
			if(General.AutoLoadFile != null)
			{
				bool showdialog = false;
				MapOptions options = new MapOptions();
				
				if(General.AutoLoadMap != null)
				{
					Configuration mapsettings;

					string dbsfile = Path.ChangeExtension(General.AutoLoadFile, "dbs");
					if (File.Exists(dbsfile))
						try { mapsettings = new Configuration(dbsfile, true); }
						catch(Exception) { mapsettings = new Configuration(true); }
					else
						mapsettings = new Configuration(true);

					bool longtexturenamessupported = false;
					string configfile = null;
					string compiler = null;

					if (General.AutoLoadScriptConfig != null)
					{
						if(General.CompiledScriptConfigs.ContainsKey(General.AutoLoadScriptConfig))
						{
							compiler = General.AutoLoadScriptConfig;
						}
					}

					if(General.GetConfigurationInfo(General.AutoLoadConfig) != null)
						configfile = General.AutoLoadConfig;

					if (string.IsNullOrEmpty(configfile)) configfile = mapsettings.ReadSetting("gameconfig", "");
					if(configfile.Trim().Length == 0 || !General.ConfigurationInfoExist(configfile))
					{
						showdialog = true;
					}
					else
					{
						ConfigurationInfo configinfo = General.GetConfigurationInfo(configfile);
						longtexturenamessupported = configinfo.Configuration.ReadSetting("longtexturenames", false);
					}

					options = new MapOptions(mapsettings, General.AutoLoadMap, longtexturenamessupported);

					options.CopyResources(General.AutoLoadResources);

					options.StrictPatches = General.AutoLoadStrictPatches;
					
					options.ConfigFile = configfile;

					if (compiler != null)
					{
						options.ScriptCompiler = compiler;
					}
				}
				else
				{
					showdialog = true;
				}

				if(showdialog)
				{
					General.OpenMapFile(General.AutoLoadFile, null);
				}
				else
				{
					General.OpenMapFileWithOptions(General.AutoLoadFile, options);
				}
			}
		}

		private void MainForm_Load(object sender, EventArgs e)
		{
			this.AllowDrop = true;
			this.DragEnter += OnDragEnter;
			this.DragDrop += OnDragDrop;

			buttontest.DropDown.Closing += ButtonTestDropDown_Closing;

			bool expandedpanel = General.Settings.ReadSetting("windows." + configname + ".expandedinfopanel", true);
			if(expandedpanel != IsInfoPanelExpanded) ToggleInfoPanel();
		}

		private void MainForm_Activated(object sender, EventArgs e)
		{
			windowactive = true;

			ResumeExclusiveMouseInput();
			ReleaseAllKeys();
			FocusDisplay();
		}
		
		private void MainForm_Deactivate(object sender, EventArgs e)
		{
			windowactive = false;
			
			BreakExclusiveMouseInput();
			ReleaseAllKeys();
		}

		private void MainForm_MouseCaptureChanged(object sender, EventArgs e)
		{
			if(mouseexclusive && windowactive && mouseinside && Cursor.Clip != display.RectangleToScreen(display.ClientRectangle))
				Cursor.Clip = display.RectangleToScreen(display.ClientRectangle);
		}

		protected override void OnFormClosing(FormClosingEventArgs e) 
		{
			base.OnFormClosing(e);
			if(e.Cancel || e.CloseReason == CloseReason.ApplicationExitCall) return;

			if(General.CloseMap()) 
			{
				General.WriteLogLine("Closing main interface window...");

				statusflasher.Stop();
				statusresetter.Stop();
				blinkTimer.Stop();

				StopExclusiveMouseInput();
				StopProcessing();

				General.Actions.UnbindMethods(this);

				General.Settings.WriteSetting("windows." + configname + ".expandedinfopanel", IsInfoPanelExpanded);

				SaveRecentFiles();

				if(e.CloseReason == CloseReason.UserClosing) UpdateChecker.ConfirmEditorClosed();
				General.Terminate(true);
			} 
			else 
			{
				e.Cancel = true;
			}
		}

		private void OnDragEnter(object sender, DragEventArgs e) 
		{
			if(e.Data.GetDataPresent(DataFormats.FileDrop))
			{
				e.Effect = DragDropEffects.Copy;
			} 
			else 
			{
				e.Effect = DragDropEffects.None;
			}
		}

		private void OnDragDrop(object sender, DragEventArgs e)
		{
			if(e.Data.GetDataPresent(DataFormats.FileDrop)) 
			{
				string[] filepaths = (string[])e.Data.GetData(DataFormats.FileDrop);
				if(filepaths.Length != 1) 
				{
					General.Interface.DisplayStatus(StatusType.Warning, "Cannot open multiple files at once!");
					return;
				}

				if(!File.Exists(filepaths[0])) 
				{
					General.Interface.DisplayStatus(StatusType.Warning, "Cannot open \"" + filepaths[0] + "\": file does not exist!");
					return;
				}

				string ext = Path.GetExtension(filepaths[0]);
				if(!string.Equals(ext, ".wad", StringComparison.OrdinalIgnoreCase) && !MapPackageSession.IsPackage(filepaths[0]))
				{
					General.Interface.DisplayStatus(StatusType.Warning, "Cannot open \"" + filepaths[0] + "\": choose a WAD or PK3 file.");
					return;
				}

				Timer t = new Timer { Tag = filepaths[0], Interval = 10 };
				t.Tick += OnDragDropTimerTick;
				t.Start();
			}
		}

		private void OnDragDropTimerTick(object sender, EventArgs e)
		{
			Timer t = sender as Timer;
			if(t != null)
			{
				t.Stop();
				string targetwad = t.Tag.ToString();
				this.Update();
				General.OpenMapFile(targetwad, null);
				UpdateGZDoomPanel();
			}
		}

		#endregion

		#region ================== Statusbar

		private void UpdateStatusbar()
		{
			if(General.Map != null)
			{
				xposlabel.Enabled = true;
				yposlabel.Enabled = true;
				poscommalabel.Enabled = true;
				zoomlabel.Enabled = true;
				buttonzoom.Enabled = true;
				gridlabel.Enabled = true;
				buttongrid.Enabled = true;
				configlabel.Text = General.Map.Config.Name;
				
				if(!General.Map.UDMF && General.Map.Grid.GridSizeF < GridSetup.MINIMUM_GRID_SIZE)
					General.Map.Grid.SetGridSize(GridSetup.MINIMUM_GRID_SIZE);
			}
			else
			{
				xposlabel.Text = "--";
				yposlabel.Text = "--";
				xposlabel.Enabled = false;
				yposlabel.Enabled = false;
				poscommalabel.Enabled = false;
				zoomlabel.Enabled = false;
				buttonzoom.Enabled = false;
				gridlabel.Enabled = false;
				buttongrid.Enabled = false;
				configlabel.Text = "";
			}
			
			UpdateStatusIcon();
		}
		
		private void statusflasher_Tick(object sender, EventArgs e)
		{
			statusflashicon = !statusflashicon;
			UpdateStatusIcon();
			statusflashcount--;
			if(statusflashcount == 0) statusflasher.Stop();
		}
		
		private void statusresetter_Tick(object sender, EventArgs e)
		{
			DisplayReady();
		}
		
		public void DisplayStatus(StatusType type, string message) { DisplayStatus(new StatusInfo(type, message)); }
		public void DisplayStatus(StatusInfo newstatus)
		{
			if(!newstatus.displayed)
			{
				statusresetter.Stop();
				statusflasher.Stop();
				statusflashicon = false;
			}
			
			switch(newstatus.type)
			{
				case StatusType.Ready:
				case StatusType.Selection:
				case StatusType.Info:
					if(!newstatus.displayed)
					{
						statusresetter.Interval = INFO_RESET_DELAY;
						statusresetter.Start();
					}
					break;
					
				case StatusType.Action:
					if(!newstatus.displayed)
					{
						statusflashicon = true;
						statusflasher.Interval = ACTION_FLASH_INTERVAL;
						statusflashcount = ACTION_FLASH_COUNT;
						statusflasher.Start();
						statusresetter.Interval = ACTION_RESET_DELAY;
						statusresetter.Start();
					}
					break;
					
				case StatusType.Warning:
					if(!newstatus.displayed)
					{
						MessageBeep(MessageBeepType.Warning);
						statusflasher.Interval = WARNING_FLASH_INTERVAL;
						statusflashcount = WARNING_FLASH_COUNT;
						statusflasher.Start();
						statusresetter.Interval = WARNING_RESET_DELAY;
						statusresetter.Start();
					}
					break;
			}
			
			status = newstatus;
			status.displayed = true;
			statuslabel.Text = status.ToString();
			
			UpdateStatusIcon();
			
			statusbar.Invalidate();
		}

		private void PublishTaskbarIcon()
		{
			if(windowptr == IntPtr.Zero || this.Icon == null) return;

			SendMessage(windowptr, WM_SETICON, (IntPtr)ICON_BIG, this.Icon.Handle);
			SendMessage(windowptr, WM_SETICON, (IntPtr)ICON_SMALL, this.Icon.Handle);
		}

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);
			windowptr = base.Handle;
			PublishTaskbarIcon();
			PublishTaskbarIdentity();
		}

		private void AddThemeMenu()
		{
			var menu = new ToolStripMenuItem("T&heme") { Name = "menutheme" };
			foreach(InterfaceTheme theme in Enum.GetValues(typeof(InterfaceTheme)))
			{
				var choice = new ToolStripMenuItem(theme.ToString()) { Tag = theme };
				choice.Click += (sender, args) =>
				{
					var selected = (InterfaceTheme)((ToolStripMenuItem)sender).Tag;
					if(General.Settings.Theme == selected) return;
					General.Settings.Theme = selected;
					QueueAppearanceRefresh(true);
				};
				menu.DropDownItems.Add(choice);
			}
			menu.DropDownOpening += (sender, args) =>
			{
				foreach(ToolStripMenuItem choice in menu.DropDownItems)
					choice.Checked = (InterfaceTheme)choice.Tag == General.Settings.Theme;
			};
			menuview.DropDownItems.Insert(0, menu);
			menuview.DropDownItems.Insert(1, new ToolStripSeparator());
			var mapItems = new List<ToolStripItem>();
			menuview.DropDownOpening += (sender, args) =>
			{
				if(General.Map != null) return;
				foreach(ToolStripItem item in menuview.DropDownItems)
				{
					if(item == menu || !item.Available) continue;
					item.Available = false;
					mapItems.Add(item);
				}
			};
			menuview.DropDownClosed += (sender, args) =>
			{
				foreach(ToolStripItem item in mapItems)
					if(!item.IsDisposed) item.Available = true;
				mapItems.Clear();
			};
		}

		private static int SetTaskbarStringProperty(IPropertyStore store, uint propertyid, string value)
		{
			IntPtr key = Marshal.AllocHGlobal(20);
			IntPtr variant = Marshal.AllocHGlobal(IntPtr.Size == 8 ? 24 : 16);
			try
			{
				byte[] keybytes = new byte[20];
				Array.Copy(APPUSERMODEL_PROPERTY_SET.ToByteArray(), 0, keybytes, 0, 16);
				Array.Copy(BitConverter.GetBytes(propertyid), 0, keybytes, 16, 4);
				Marshal.Copy(keybytes, 0, key, keybytes.Length);

				for(int i = 0; i < (IntPtr.Size == 8 ? 24 : 16); i++) Marshal.WriteByte(variant, i, 0);
				Marshal.WriteInt16(variant, 0, 31);
				Marshal.WriteIntPtr(variant, 8, Marshal.StringToCoTaskMemUni(value));
				return store.SetValue(key, variant);
			}
			finally
			{
				PropVariantClear(variant);
				Marshal.FreeHGlobal(variant);
				Marshal.FreeHGlobal(key);
			}
		}

		private void PublishTaskbarIdentity()
		{
			if(windowptr == IntPtr.Zero) return;

			IPropertyStore store = null;
			try
			{
				Guid interfaceid = PROPERTY_STORE_INTERFACE;
				int result = SHGetPropertyStoreForWindow(windowptr, ref interfaceid, out store);
				if(result != 0 || store == null) return;

				string executable = Application.ExecutablePath;
				string iconfile = Path.Combine(Application.StartupPath, "UZB.ico");

				result = SetTaskbarStringProperty(store, 2, "\"" + executable + "\"");
				if(result != 0) return;
				result = SetTaskbarStringProperty(store, 3, iconfile + ",0");
				if(result != 0) return;

				result = SetTaskbarStringProperty(store, 5, General.TASKBAR_APP_ID);
				if(result == 0) store.Commit();
			}
			catch(Exception e)
			{
				General.WriteLogLine("Unable to publish taskbar icon properties: " + e.Message);
			}
			finally
			{
				if(store != null && Marshal.IsComObject(store)) Marshal.FinalReleaseComObject(store);
			}
		}

		internal void DisplayLoadingProgress(string message)
		{
			DisplayStatus(StatusType.Busy, message);
			statusbar.Update();
		}
		
		public void DisplayReady()
		{
			DisplayStatus(StatusType.Ready, null);
		}
		
		private void UpdateStatusIcon()
		{
			int statusicon = 0;
			int statusflashindex = statusflashicon ? 1 : 0;
			
			if((General.Map != null) && (General.Map.Data != null) && General.Map.Data.IsLoading)
				statusicon = 1;
			
			switch(status.type)
			{
				case StatusType.Ready:
				case StatusType.Info:
				case StatusType.Action:
				case StatusType.Selection:
					statuslabel.Image = STATUS_IMAGES[statusflashindex, statusicon];
					break;
				
				case StatusType.Busy:
					statuslabel.Image = STATUS_IMAGES[statusflashindex, 2];
					break;
					
				case StatusType.Warning:
					statuslabel.Image = STATUS_IMAGES[statusflashindex, 3];
					break;
			}
		}
		
		public void UpdateCoordinates(Vector2D coords){ UpdateCoordinates(coords, false); }
		public void UpdateCoordinates(Vector2D coords, bool snaptogrid)
		{
			if(snaptogrid) coords = General.Map.Grid.SnappedToGrid(coords);

			long displayx = (double.IsNaN(coords.x) ? long.MinValue : (long)Math.Round(coords.x));
			long displayy = (double.IsNaN(coords.y) ? long.MinValue : (long)Math.Round(coords.y));
			if(displayx != lastdisplaycoordinatex)
			{
				lastdisplaycoordinatex = displayx;
				xposlabel.Text = (displayx == long.MinValue ? "--" : displayx.ToString(CultureInfo.InvariantCulture));
			}
			if(displayy != lastdisplaycoordinatey)
			{
				lastdisplaycoordinatey = displayy;
				yposlabel.Text = (displayy == long.MinValue ? "--" : displayy.ToString(CultureInfo.InvariantCulture));
			}
		}

		internal void UpdateZoom(float scale)
		{
			float percent = scale * 100f;
			zoomlabel.Text = (float.IsNaN(scale) ? "--" : percent.ToString(percent < 1f ? "0.##" : "##0") + "%");
		}

		private void itemzoomto_Click(object sender, EventArgs e)
		{
			if(General.Map != null && General.Editing.Mode is ClassicMode)
			{
				ToolStripMenuItem item = sender as ToolStripMenuItem;
				if(item != null)
				{
					int zoom = int.Parse(item.Tag.ToString(), CultureInfo.InvariantCulture);

					((ClassicMode)General.Editing.Mode).SetZoom(zoom / 100f);
				}
			}
		}

		private void itemzoomfittoscreen_Click(object sender, EventArgs e)
		{
			if(General.Map != null && General.Editing.Mode is ClassicMode)
				((ClassicMode)General.Editing.Mode).CenterInScreen();
		}

		internal void UpdateGrid(double gridsize)
		{
			gridlabel.Text = (gridsize == 0 ? "--" : gridsize + " mp");
		}

		private void AddGridSizePresets()
		{
			foreach(int size in GridSetup.StandardSizes)
			{
				string label = size.ToString(CultureInfo.InvariantCulture);
				ToolStripMenuItem item = new ToolStripMenuItem(label + " mp") { Tag = label };
				item.Click += itemgridsize_Click;
				buttongrid.DropDownItems.Insert(0, item);
			}
		}

		private void AddSnapMapToGridMenu()
		{
			snapmaptogrid = new ToolStripMenuItem("Snap Map to Grid");
			snapmaptogrid.ToolTipText = "Snap the entire map without a selection. Aligned points stay unchanged. Coarser grids can merge vertices and remove collapsed geometry. Undo restores the operation.";
			AddSnapGridSizes(snapmaptogrid, true, true);
			snapmaptogrid.DropDownItems.Add(new ToolStripSeparator());
			ToolStripMenuItem vertices = new ToolStripMenuItem("Vertices Only");
			ToolStripMenuItem objects = new ToolStripMenuItem("Objects Only");
			AddSnapGridSizes(vertices, true, false);
			AddSnapGridSizes(objects, false, true);
			snapmaptogrid.DropDownItems.Add(vertices);
			snapmaptogrid.DropDownItems.Add(objects);
			menuedit.DropDownItems.Insert(menuedit.DropDownItems.IndexOf(itemdosnaptogrid) + 1, snapmaptogrid);
		}

		private void AddSnapGridSizes(ToolStripMenuItem parent, bool vertices, bool things)
		{
			foreach(int size in GridSetup.StandardSizes)
			{
				int spacing = size;
				ToolStripMenuItem item = new ToolStripMenuItem(spacing + " MP" + (vertices && things ? " — vertices and objects" : ""));
				item.Click += delegate
				{
					if(General.Map == null) return;
					DisableDynamicGridResize();
					General.Map.Grid.SetGridSize(spacing);
					General.Map.SnapMapToGrid(spacing, vertices, things);
				};
				parent.DropDownItems.Add(item);
			}
		}

		private void itemgridsize_Click(object sender, EventArgs e)
		{
			if(General.Map == null) return;

			if(General.Editing.Mode is ClassicMode)
			{
				ToolStripMenuItem item = sender as ToolStripMenuItem;
				if(item != null)
				{
					float size = float.Parse(item.Tag.ToString(), CultureInfo.InvariantCulture);

					DisableDynamicGridResize();

					General.Map.Grid.SetGridSize(size);
					
					RedrawDisplay();
				}
			}
		}

		private void itemgridcustom_Click(object sender, EventArgs e)
		{
			if(General.Map != null) GridSetup.ShowGridSetup();
		}
		
		#endregion

		#region ================== Display

		internal void ShowSplashDisplay()
		{
			display.SetSplashLogoDisplay();
			display.Cursor = Cursors.Default;
			this.Update();
		}
		
		internal void ClearDisplay()
		{
			display.SetManualRendering();
			this.Update();
		}

		public void SetCursor(Cursor cursor)
		{
			if(General.Map != null) display.Cursor = cursor;
		}

		public void RedrawDisplay()
		{
			if((General.Map != null) && (General.Editing.Mode != null))
			{
				General.Plugins.OnEditRedrawDisplayBegin();
				General.Editing.Mode.OnRedrawDisplay();
				General.Plugins.OnEditRedrawDisplayEnd();
				if(statistics.Visible) statistics.UpdateStatistics();
			}
			else
			{
				display.Invalidate();
			}
		}

		private void display_Paint(object sender, PaintEventArgs e)
		{
			if(General.Map != null)
			{
				if(General.Editing.Mode != null)
				{
					if(!displayresized) General.Editing.Mode.OnPresentDisplay();
				}
				else
				{
					if(General.Colors != null)
						e.Graphics.Clear(Color.FromArgb(General.Colors.Background.ToInt()));
					else
						e.Graphics.Clear(SystemColors.ControlDarkDark);
				}
			}
		}
		
		private void redrawtimer_Tick(object sender, EventArgs e)
		{
			redrawtimer.Enabled = false;

			if(this.WindowState == FormWindowState.Minimized) return;


			if(General.Map != null)
			{
				if(displayresized)
				{
					PerformLayout();
					General.Map.CRenderer3D.CreateProjection();
					displayresized = false;
				}

				if(mouseinside)
				{
					Point mousepos = Cursor.Position;
					Cursor.Position = new Point(mousepos.X + 1, mousepos.Y + 1);
					Cursor.Position = mousepos;
				}
				
				RedrawDisplay();
			}

			else displayresized = false;
		}

		private void display_Resize(object sender, EventArgs e)
		{
			displayresized = true;

			UpdateSeparators();
			
			if(!redrawtimer.Enabled) redrawtimer.Enabled = true;
		}
		
		public void DelayedRedraw()
		{
			if(!redrawtimer.Enabled) redrawtimer.Enabled = true;
		}
		
		private void display_MouseClick(object sender, MouseEventArgs e)
		{
			if((General.Map != null) && (General.Editing.Mode != null))
			{
				General.Plugins.OnEditMouseClick(e);
				General.Editing.Mode.OnMouseClick(e);
			}
		}

		private void display_MouseDoubleClick(object sender, MouseEventArgs e)
		{
			if((General.Map != null) && (General.Editing.Mode != null))
			{
				General.Plugins.OnEditMouseDoubleClick(e);
				General.Editing.Mode.OnMouseDoubleClick(e);
			}
		}

		private static int MouseButtonKey(MouseButtons button)
		{
			switch(button)
			{
				case MouseButtons.Left: return (int)Keys.LButton;
				case MouseButtons.Middle: return (int)Keys.MButton;
				case MouseButtons.Right: return (int)Keys.RButton;
				case MouseButtons.XButton1: return (int)Keys.XButton1;
				case MouseButtons.XButton2: return (int)Keys.XButton2;
				default: return 0;
			}
		}

		private void display_MouseCaptureChanged(object sender, EventArgs e)
		{
			if(!display.Capture) ReleaseInterruptedMouseEdit();
		}

		private void ReleaseInterruptedMouseEdit()
		{
			MouseButtons button = classiceditbutton;
			if(button == MouseButtons.None) return;
			classiceditbutton = MouseButtons.None;
			mousebuttons &= ~button;
			if(General.Editing?.Mode is ClassicMode classic) classic.CancelMouseEdit(button);
			General.Actions.KeyReleased(MouseButtonKey(button));
		}

		private void display_MouseDown(object sender, MouseEventArgs e)
		{
			int key = MouseButtonKey(e.Button);
			
			LoseFocus(this, EventArgs.Empty);
			
			int mod = 0;
			if(alt) mod |= (int)Keys.Alt;
			if(shift) mod |= (int)Keys.Shift;
			if(ctrl) mod |= (int)Keys.Control;
			
			if(classiceditbutton == e.Button) ReleaseInterruptedMouseEdit();
			if(key != 0 && General.Actions.IsKeyPressed(key))
			{
				mousebuttons &= ~e.Button;
				General.Actions.KeyReleased(key);
			}

			mousebuttons |= e.Button;
			if(General.Map != null && General.Editing.Mode is ClassicMode classic)
			{
				classic.PrepareMouseDown(e);
				if(key != 0 && General.Actions.GetActionByName("builder_classicedit").KeyMatches(key | mod))
					classiceditbutton = e.Button;
			}

			General.Actions.KeyPressed(key | mod);
			
			if((General.Map != null) && (General.Editing.Mode != null))
			{
				General.Plugins.OnEditMouseDown(e);
				General.Editing.Mode.OnMouseDown(e);
			}
		}

		private void display_MouseEnter(object sender, EventArgs e)
		{
			mouseinside = true;
			if((General.Map != null) && (mouseinput == null) && (General.Editing.Mode != null) && !mouseexclusive)
			{
				General.Plugins.OnEditMouseEnter(e);
				General.Editing.Mode.OnMouseEnter(e);
				if((Application.OpenForms.Count == 1 || editformopen) && (commandpalette == null ? true : !commandpalette.Visible)) display.Focus();
			}
		}

		private void display_MouseLeave(object sender, EventArgs e)
		{
			mouseinside = false;
			if((General.Map != null) && (mouseinput == null) && (General.Editing.Mode != null))
			{
				General.Plugins.OnEditMouseLeave(e);
				General.Editing.Mode.OnMouseLeave(e);
			}
		}

		private void display_MouseMove(object sender, MouseEventArgs e)
		{
			if(classiceditbutton != MouseButtons.None && (e.Button & classiceditbutton) == 0)
				ReleaseInterruptedMouseEdit();

			if((General.Map != null) && (mouseinput == null) && (General.Editing.Mode != null))
			{
				General.Plugins.OnEditMouseMove(e);
				General.Editing.Mode.OnMouseMove(e);
			}
		}

		private void display_MouseUp(object sender, MouseEventArgs e)
		{
			if(classiceditbutton != MouseButtons.None && classiceditbutton == e.Button)
			{
				classiceditbutton = MouseButtons.None;
				if(General.Editing.Mode is ClassicMode classic) classic.UpdateEditReleasePosition(e);
			}

			int key = MouseButtonKey(e.Button);
			
			int mod = 0;
			if(alt) mod |= (int)Keys.Alt;
			if(shift) mod |= (int)Keys.Shift;
			if(ctrl) mod |= (int)Keys.Control;
			
			mousebuttons &= ~e.Button;
			
			General.Actions.KeyReleased(key | mod);

			if((General.Map != null) && (General.Editing.Mode != null))
			{
				General.Plugins.OnEditMouseUp(e);
				General.Editing.Mode.OnMouseUp(e);
			}
		}
		
		#endregion

		#region ================== Input
		
		private void StartMouseExclusive()
		{
			if(mouseinput == null)
			{
				mouseinput = new MouseInput(this);

				Cursor.Position = display.PointToScreen(new Point(display.ClientSize.Width / 2, display.ClientSize.Height / 2));
				Cursor.Clip = display.RectangleToScreen(display.ClientRectangle);
				Cursor.Hide();
			}
		}

		private void StopMouseExclusive()
		{
			if(mouseinput != null)
			{
				MouseInput oldmouseinput = mouseinput;
				mouseinput = null;
				oldmouseinput.Dispose();

				Cursor.Clip = Rectangle.Empty;
				Cursor.Position = display.PointToScreen(new Point(display.ClientSize.Width / 2, display.ClientSize.Height / 2));
				Cursor.Show();
			}
		}
		
		public void StartExclusiveMouseInput()
		{
			if(!mouseexclusive)
			{
				General.WriteLogLine("Starting exclusive mouse input mode...");
				
				StartMouseExclusive();
				mouseexclusive = true;
				mouseexclusivebreaklevel = 0;
			}
		}
		
		public void StopExclusiveMouseInput()
		{
			if(mouseexclusive)
			{
				General.WriteLogLine("Stopping exclusive mouse input mode...");

				StopMouseExclusive();
				mouseexclusive = false;
				mouseexclusivebreaklevel = 0;
			}
		}

		public void BreakExclusiveMouseInput()
		{
			if(mouseexclusive)
			{
				StopMouseExclusive();
				
				mouseexclusivebreaklevel++;
			}
		}

		public void ResumeExclusiveMouseInput()
		{
			if(mouseexclusive && (mouseexclusivebreaklevel > 0))
			{
				mouseexclusivebreaklevel--;

				if(mouseexclusivebreaklevel == 0)
					StartMouseExclusive();
			}
		}

		internal void ReleaseAllKeys()
		{
			ReleaseInterruptedMouseEdit();
			General.Actions.ReleaseAllKeys();
			mousebuttons = MouseButtons.None;
			shift = false;
			ctrl = false;
			alt = false;
		}
		
		protected override void OnMouseWheel(MouseEventArgs e)
		{
			int mod = 0;
			if(alt) mod |= (int)Keys.Alt;
			if(shift) mod |= (int)Keys.Shift;
			if(ctrl) mod |= (int)Keys.Control;

			if (CanFocus)
			{
				if (e.Delta > 0)
				{
					General.Actions.KeyPressed((int)SpecialKeys.MScrollUp | mod);
					General.Actions.KeyReleased((int)SpecialKeys.MScrollUp | mod);
				}
				else if (e.Delta < 0)
				{
					General.Actions.KeyPressed((int)SpecialKeys.MScrollDown | mod);
					General.Actions.KeyReleased((int)SpecialKeys.MScrollDown | mod);
				}
			}
			
			base.OnMouseWheel(e);
		}

		private void OnMouseHWheel(int delta)
		{
			int mod = 0;
			if (alt) mod |= (int)Keys.Alt;
			if (shift) mod |= (int)Keys.Shift;
			if (ctrl) mod |= (int)Keys.Control;

			if (delta < 0)
			{
				General.Actions.KeyPressed((int)SpecialKeys.MScrollLeft | mod);
				General.Actions.KeyReleased((int)SpecialKeys.MScrollLeft | mod);
			}
			else if (delta > 0)
			{
				General.Actions.KeyPressed((int)SpecialKeys.MScrollRight | mod);
				General.Actions.KeyReleased((int)SpecialKeys.MScrollRight | mod);
			}

		}
		
		private void MainForm_PreviewKeyDown(object sender, PreviewKeyDownEventArgs e)
		{
			if (e.KeyCode == Keys.F10)
				e.IsInputKey = true;
		}

		private void MainForm_KeyDown(object sender, KeyEventArgs e)
		{
			int mod = 0;
			
			alt = e.Alt;
			shift = e.Shift;
			ctrl = e.Control;
			if(alt) mod |= (int)Keys.Alt;
			if(shift) mod |= (int)Keys.Shift;
			if(ctrl) mod |= (int)Keys.Control;

			if((e.KeyData != Keys.None) && ((ActiveControl == null) || (ActiveControl == display)))
			{
				General.Actions.UpdateModifiers(mod);
				e.Handled = General.Actions.KeyPressed((int)e.KeyData);
				
				if((General.Map != null) && (General.Editing.Mode != null))
				{
					General.Plugins.OnEditKeyDown(e);
					General.Editing.Mode.OnKeyDown(e);
				}

				if(e.Handled)
					e.SuppressKeyPress = true;
			}
			
			if((e.KeyCode == Keys.F1) && (e.Modifiers == Keys.None))
			{
				Actions.Action[] f1actions = General.Actions.GetActionsByKey((int)e.KeyData);
				if(f1actions.Length == 0)
				{
					if((General.Map == null) || (General.Editing.Mode == null))
					{
						General.ShowHelp("introduction.html");
					}
					else
					{
						General.Editing.Mode.OnHelp();
					}
				}
			}

			if (e.KeyCode == Keys.F10)
			{
				Actions.Action[] f10actions = General.Actions.GetActionsByKey((int)e.KeyData);
				if (f10actions.Length > 0)
				{
					e.SuppressKeyPress = true;
					e.Handled = true;
				}
			}
		}

		private void MainForm_KeyUp(object sender, KeyEventArgs e)
		{
			int mod = 0;

			alt = e.Alt;
			shift = e.Shift;
			ctrl = e.Control;
			if(alt) mod |= (int)Keys.Alt;
			if(shift) mod |= (int)Keys.Shift;
			if(ctrl) mod |= (int)Keys.Control;
			
			if((ActiveControl == null) || (ActiveControl == display))
			{
				General.Actions.UpdateModifiers(mod);
				e.Handled = General.Actions.KeyReleased((int)e.KeyData);
				
				if((General.Map != null) && (General.Editing.Mode != null))
				{
					General.Plugins.OnEditKeyUp(e);
					General.Editing.Mode.OnKeyUp(e);
				}
				
				if(e.Handled)
					e.SuppressKeyPress = true;
			}

			if (e.KeyCode == Keys.F10)
			{
				Actions.Action[] f10actions = General.Actions.GetActionsByKey((int)e.KeyData);
				if (f10actions.Length > 0)
				{
					e.SuppressKeyPress = true;
					e.Handled = true;
				}
			}
		}

		private void display_OnKeyReleased(object sender, KeyEventArgs e)
		{
			MainForm_KeyUp(sender, e);
		}
		
		protected override bool IsInputChar(char charCode) { return false; }
		protected override bool IsInputKey(Keys keyData) { return false; }
		protected override bool ProcessKeyPreview(ref Message m) { return false; }
		protected override bool ProcessDialogKey(Keys keyData) { return false; }
		protected override bool ProcessCmdKey(ref Message msg, Keys keyData) { return false; }
		
		private void display_PreviewKeyDown(object sender, PreviewKeyDownEventArgs e)
		{
			if((ActiveControl == null) || (ActiveControl == display))
			{
				LoseFocus(this, EventArgs.Empty);
				KeyEventArgs ea = new KeyEventArgs(e.KeyData);
				MainForm_KeyDown(sender, ea);
			}
		}
		
		#endregion

		#region ================== Toolbar
		
		private void UpdateSkills()
		{
			for (int i=0; i < buttontest.DropDownItems.Count; i++)
			{
				if (buttontest.DropDownItems[i] is PlaceholderToolStripTextBox item)
				{
					item.Dispose();
				}
			}
			buttontest.DropDownItems.Clear();

			if (General.Map != null)
			{
				int maxwidth = 0;

				List<ToolStripItem> items = new List<ToolStripItem>(General.Map.Config.Skills.Count * 2 + General.Map.ConfigSettings.TestEngines.Count + 2);


				if (General.Map.Config.Skills.Count > 0)
				{ 
					foreach (SkillInfo si in General.Map.Config.Skills)
					{
						ToolStripMenuItem menuitem = new ToolStripMenuItem(si.ToString());
						menuitem.Image = Resources.Monster2;
						menuitem.Click += TestSkill_Click;
						menuitem.Tag = si.Index;
						menuitem.Checked = (General.Settings.TestMonsters && (General.Map.ConfigSettings.TestSkill == si.Index));
						items.Add(menuitem);

						int width = (int)MeasureString(si.ToString(), menuitem.Font).Width;
						if (width > maxwidth)
							maxwidth = width;
					}

					items.Add(new ToolStripSeparator { Padding = new Padding(0, 3, 0, 3) });

					foreach (SkillInfo si in General.Map.Config.Skills)
					{
						ToolStripMenuItem menuitem = new ToolStripMenuItem(si.ToString());
						menuitem.Image = Resources.Monster3;
						menuitem.Click += TestSkill_Click;
						menuitem.Tag = -si.Index;
						menuitem.Checked = (!General.Settings.TestMonsters && (General.Map.ConfigSettings.TestSkill == si.Index));
						items.Add(menuitem);

						int width = (int)MeasureString(si.ToString(), menuitem.Font).Width;
						if (width > maxwidth)
							maxwidth = width;
					}

					items.Add(new ToolStripSeparator { Padding = new Padding(0, 3, 0, 3) });
				}

				for (int i = 0; i < General.Map.ConfigSettings.TestEngines.Count; i++)
				{
					if(General.Map.ConfigSettings.TestEngines[i].TestProgramName == EngineInfo.DEFAULT_ENGINE_NAME) continue;
					ToolStripMenuItem menuitem = new ToolStripMenuItem(General.Map.ConfigSettings.TestEngines[i].TestProgramName);
					menuitem.Image = General.Map.ConfigSettings.TestEngines[i].TestProgramIcon;
					menuitem.Click += TestEngine_Click;
					menuitem.Tag = i;
					menuitem.Checked = (i == General.Map.ConfigSettings.CurrentEngineIndex);
					items.Add(menuitem);

					int width = (int)MeasureString(General.Map.ConfigSettings.TestEngines[i].TestProgramName, menuitem.Font).Width;
					if (width > maxwidth)
						maxwidth = width;
				}

				items.Add(new ToolStripSeparator { Padding = new Padding(0, 3, 0, 3) });

				PlaceholderToolStripTextBox ptstb = new PlaceholderToolStripTextBox();
				ptstb.BorderStyle = BorderStyle.FixedSingle;
				ptstb.PlaceholderText = "Additional parameters";
				ptstb.AutoSize = false;
				ptstb.Width = maxwidth;
				ptstb.Text = General.Map.ConfigSettings.TestAdditionalParameters;
				ptstb.TextChanged += (sender, e) =>
				{
					General.Map.ConfigSettings.TestAdditionalParameters = ptstb.Text;
					General.Map.ConfigSettings.Changed = true;
				};
				ptstb.KeyDown += (sender, e) => { if(e.KeyCode == Keys.Enter) General.Map.Launcher.TestAtSkill(General.Map.ConfigSettings.TestSkill); };
				items.Add(ptstb);

				buttontest.DropDownItems.AddRange(items.ToArray());
			}
		}

		internal void DisableDynamicGridResize()
		{
			if(General.Settings.DynamicGridSize)
			{
				General.Settings.DynamicGridSize = false;
				itemdynamicgridsize.Checked = false;
				buttontoggledynamicgrid.Checked = false;
			}
		}

		private void TestEngine_Click(object sender, EventArgs e)
		{
			MapManager map = General.Map;
			ConfigurationInfo config = map.ConfigSettings;
			int index = (int)((ToolStripMenuItem)sender).Tag;
			if(index != config.CurrentEngineIndex)
			{
				DataLocationList before = config.GetMapResources(map.Options.Resources);
				config.CurrentEngineIndex = index;
				config.Changed = true;

				if(!before.MatchesResources(config.GetMapResources(map.Options.Resources)))
				{
					map.ReloadResources(true, false);
					RedrawDisplay();
				}

				config.SaveSettings();
				General.SaveSettings();
			}

			if(General.Settings.AutoLaunchOnTest)
				map.Launcher.TestAtSkill(config.TestSkill);

			UpdateSkills();
		}
		
		private void TestSkill_Click(object sender, EventArgs e)
		{
			int skill = (int)((sender as ToolStripMenuItem).Tag);
			General.Settings.TestMonsters = (skill > 0);
			General.Map.ConfigSettings.TestSkill = Math.Abs(skill);
			General.Map.ConfigSettings.Changed = true;

			if(General.Settings.AutoLaunchOnTest)
				General.Map.Launcher.TestAtSkill(Math.Abs(skill));

			UpdateSkills();
		}
		
		private void LoseFocus(object sender, EventArgs e)
		{
			try { display.Focus(); } catch(Exception) { }
			this.ActiveControl = null;
		}

		private void thingfilters_DropDownItemClicked(object sender, EventArgs e)
		{
			if((General.Map != null) && !updatingfilters)
			{
				updatingfilters = true;
				ToolStripMenuItem clickeditem = sender as ToolStripMenuItem;

				if(!clickeditem.Checked)
				{
					clickeditem.Checked = true;
					updatingfilters = false;
					return;
				}

				ThingsFilter f = clickeditem.Tag as ThingsFilter;
				General.Map.ChangeThingFilter(f);

				foreach(var item in thingfilters.DropDown.Items)
				{
					if(item != clickeditem) ((ToolStripMenuItem)item).Checked = false;
				}

				thingfilters.Text = f.Name;

				updatingfilters = false;
			}
			
			LoseFocus(sender, e);
		}
		
		internal void UpdateThingsFilters()
		{
			if(General.Map != null)
			{
				ThingsFilter oldfilter = null;

				foreach(var item in thingfilters.DropDown.Items)
				{
					if(((ToolStripMenuItem)item).Checked)
					{
						oldfilter = ((ToolStripMenuItem)item).Tag as ThingsFilter;
						break;
					}
				}
				
				updatingfilters = true;

				thingfilters.DropDown.Items.Clear();

				if(General.Map.ThingsFilter is NullThingsFilter)
					thingfilters.DropDown.Items.Add(CreateThingsFilterMenuItem(General.Map.ThingsFilter));
				else
					thingfilters.DropDown.Items.Add(CreateThingsFilterMenuItem(new NullThingsFilter()));

				foreach(ThingsFilter f in General.Map.ConfigSettings.ThingsFilters)
					thingfilters.DropDown.Items.Add(CreateThingsFilterMenuItem(f));

				updatingfilters = false;
				
				ToolStripMenuItem selecteditem = null;
				foreach(var i in thingfilters.DropDown.Items)
				{
					ToolStripMenuItem item = i as ToolStripMenuItem;
					if(item.Checked)
					{
						selecteditem = item;
						break;
					}
				}

				if(selecteditem == null)
				{
					ToolStripMenuItem first = thingfilters.DropDown.Items[0] as ToolStripMenuItem;
					first.Checked = true;
				}
				else if(selecteditem.Tag != oldfilter)
				{
					selecteditem.Checked = true;
				}

				if(selecteditem != null)
					thingfilters.Text = ((ThingsFilter)selecteditem.Tag).Name;
			}
			else
			{
				thingfilters.DropDown.Items.Clear();
				thingfilters.Text = "(show all)";
			}
		}

		internal void ReflectThingsFilter()
		{
			if(!updatingfilters)
			{
				updatingfilters = true;
				
				bool selecteditemfound = false;
				foreach(var i in thingfilters.DropDown.Items)
				{
					ToolStripMenuItem item = i as ToolStripMenuItem;
					ThingsFilter f = item.Tag as ThingsFilter;

					if(f == General.Map.ThingsFilter)
					{
						item.Checked = true;
						thingfilters.Text = f.Name;
						selecteditemfound = true;
					}
					else
					{
						item.Checked = false;
					}
				}

				if(!selecteditemfound)
				{
					thingfilters.Text = "(show all)";
				}

				updatingfilters = false;
			}
		}

		private ToolStripMenuItem CreateThingsFilterMenuItem(ThingsFilter f)
		{
			string name = f.Name;
			if(f.Invert) name = "!" + name;
			switch(f.DisplayMode)
			{
				case ThingsFilterDisplayMode.CLASSIC_MODES_ONLY: name += " [2D]"; break;
				case ThingsFilterDisplayMode.VISUAL_MODES_ONLY: name += " [3D]"; break;
			}

			ToolStripMenuItem item = new ToolStripMenuItem(name) { CheckOnClick = true, Tag = f };
			item.CheckedChanged += thingfilters_DropDownItemClicked;
			item.Checked = (f == General.Map.ThingsFilter);
			
			if(!(f is NullThingsFilter) && !f.IsValid())
			{
				item.Image = Resources.Warning;
			}

			return item;
		}

		private void linedefcolorpresets_ItemClicked(object sender, EventArgs e)
		{
			ToolStripMenuItem item = sender as ToolStripMenuItem;
			((LinedefColorPreset)item.Tag).Enabled = item.Checked;

			List<string> enablednames = new List<string>();
			foreach(LinedefColorPreset p in General.Map.ConfigSettings.LinedefColorPresets)
			{
				if(p.Enabled) enablednames.Add(p.Name);
			}

			UpdateColorPresetsButtonText(linedefcolorpresets, enablednames);
			
			General.Map.Map.UpdateCustomLinedefColors();
			General.Map.ConfigSettings.Changed = true;

			if(General.Editing.Mode is ClassicMode) General.Interface.RedrawDisplay();
		}

		private void linedefcolorpresets_DropDownItemClicked(object sender, ToolStripItemClickedEventArgs e)
		{
			linedefcolorpresets.DropDown.AutoClose = (ModifierKeys != Keys.Shift);
		}

		private void linedefcolorpresets_MouseLeave(object sender, EventArgs e)
		{
			linedefcolorpresets.DropDown.AutoClose = true;
		}

		internal void UpdateLinedefColorPresets()
		{
			List<string> enablednames = new List<string>();
			linedefcolorpresets.DropDown.Items.Clear();

			if(General.Map != null)
			{
				foreach(LinedefColorPreset p in General.Map.ConfigSettings.LinedefColorPresets)
				{
					ToolStripMenuItem item = new ToolStripMenuItem(p.Name)
					{
						CheckOnClick = true,
						Tag = p,
						Checked = p.Enabled,
						ToolTipText = "Hold Shift to toggle several items at once"
					};

					if(p.IsValid())
					{
						Bitmap icon = new Bitmap(16, 16);
						using(Graphics g = Graphics.FromImage(icon))
						{
							g.FillRectangle(new SolidBrush(p.Color.ToColor()), 2, 3, 12, 10);
							g.DrawRectangle(Pens.Black, 2, 3, 11, 9);
						}

						item.Image = icon;
					}
					else
					{
						item.Image = Resources.Warning;
					}

					item.CheckedChanged += linedefcolorpresets_ItemClicked;
					linedefcolorpresets.DropDown.Items.Add(item);
					if(p.Enabled) enablednames.Add(p.Name);
				}
			}

			UpdateColorPresetsButtonText(linedefcolorpresets, enablednames);
		}

		private static void UpdateColorPresetsButtonText(ToolStripItem button, List<string> names)
		{
			if(names.Count == 0)
			{
				button.Text = "No active presets";
			}
			else
			{
				string text = string.Join(", ", names.ToArray());
				if(TextRenderer.MeasureText(text, button.Font).Width > button.Width)
					button.Text = names.Count + (names.Count.ToString(CultureInfo.InvariantCulture).EndsWith("1") ? " preset" : " presets") + " active";
				else
					button.Text = text;
			}
		}

		public void BeginToolbarUpdate()
		{
			if(toolbarupdatedepth++ != 0) return;
			toolbar.SuspendLayout();
			modestoolbar.SuspendLayout();
			modecontrolsloolbar.SuspendLayout();
#if !NO_WIN32
			if(modestoolbar.Visible && modestoolbar.IsHandleCreated)
			{
				suspendedmodestoolbar = modestoolbar.Handle;
				SendMessage(suspendedmodestoolbar, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
			}
#endif
		}

		public void EndToolbarUpdate()
		{
			if(toolbarupdatedepth == 0 || --toolbarupdatedepth != 0) return;

			bool refresh = toolbarupdatepending;
			bool refreshseparators = separatorupdatepending;
			toolbarupdatepending = false;
			separatorupdatepending = false;
			try
			{
#if !NO_WIN32
				if(suspendedmodestoolbar != IntPtr.Zero && modestoolbar.IsHandleCreated
					&& modestoolbar.Handle == suspendedmodestoolbar)
					SendMessage(suspendedmodestoolbar, WM_SETREDRAW, new IntPtr(1), IntPtr.Zero);
				suspendedmodestoolbar = IntPtr.Zero;
#endif
				if(refresh) UpdateToolbar();
				else if(refreshseparators) UpdateSeparators();
			}
			finally
			{
				toolbar.ResumeLayout(true);
				modestoolbar.ResumeLayout(true);
				modestoolbar.Invalidate();
				modecontrolsloolbar.ResumeLayout(true);
			}
		}

		public void AddButton(ToolStripItem button) { AddButton(button, ToolbarSection.Custom, General.Plugins.FindPluginByAssembly(Assembly.GetCallingAssembly())); }
		public void AddButton(ToolStripItem button, ToolbarSection section) { AddButton(button, section, General.Plugins.FindPluginByAssembly(Assembly.GetCallingAssembly())); }
		private void AddButton(ToolStripItem button, ToolbarSection section, Plugin plugin)
		{
			ToolStripItemCollection items = new ToolStripItemCollection(toolbar, new ToolStripItem[0]);
			items.Add(button);
			RenameTagsToFullActions(items, plugin);

			PluginToolbarButton buttoninfo = new PluginToolbarButton();
			buttoninfo.button = button;
			buttoninfo.section = section;
			pluginbuttons.Add(buttoninfo);
			
			if(!(button is ToolStripSeparator)) button.VisibleChanged += buttonvisiblechangedhandler;

			if (button is ToolStripActionButton) ((ToolStripActionButton)button).UpdateToolTip();
			
			switch(section)
			{
				case ToolbarSection.File: toolbar.Items.Insert(toolbar.Items.IndexOf(seperatorfile), button); break;
				case ToolbarSection.Script: toolbar.Items.Insert(toolbar.Items.IndexOf(seperatorscript), button); break;
				case ToolbarSection.UndoRedo: toolbar.Items.Insert(toolbar.Items.IndexOf(seperatorundo), button); break;
				case ToolbarSection.CopyPaste: toolbar.Items.Insert(toolbar.Items.IndexOf(seperatorcopypaste), button); break;
				case ToolbarSection.Prefabs: toolbar.Items.Insert(toolbar.Items.IndexOf(seperatorprefabs), button); break;
				case ToolbarSection.Things: toolbar.Items.Insert(toolbar.Items.IndexOf(buttonviewnormal), button); break;
				case ToolbarSection.Views: toolbar.Items.Insert(toolbar.Items.IndexOf(seperatorviews), button); break;
				case ToolbarSection.Geometry: toolbar.Items.Insert(toolbar.Items.IndexOf(seperatorgeometry), button); break;
				case ToolbarSection.Helpers: toolbar.Items.Insert(toolbar.Items.IndexOf(separatorgzmodes), button); break;
				case ToolbarSection.Testing: toolbar.Items.Insert(toolbar.Items.IndexOf(seperatortesting), button); break;
				case ToolbarSection.Modes: modestoolbar.Items.Add(button); break;
				case ToolbarSection.Custom: modecontrolsloolbar.Items.Add(button); modecontrolsloolbar.Visible = true; break;
			}
			
			UpdateToolbar();
		}

		public void AddModesButton(ToolStripItem button, string group) 
		{
			button.Padding = new Padding(0, 1, 0, 1);
			button.Margin = new Padding();
			
			ToolStripItemCollection items = new ToolStripItemCollection(toolbar, new ToolStripItem[0]);
			items.Add(button);
			RenameTagsToFullActions(items, General.Plugins.FindPluginByAssembly(Assembly.GetCallingAssembly()));

			PluginToolbarButton buttoninfo = new PluginToolbarButton();
			buttoninfo.button = button;
			buttoninfo.section = ToolbarSection.Modes;
			pluginbuttons.Add(buttoninfo);

			button.VisibleChanged += buttonvisiblechangedhandler;

			for(int i = 0; i < modestoolbar.Items.Count; i++) 
			{
				if(modestoolbar.Items[i] is ToolStripSeparator && modestoolbar.Items[i].Text == group) 
				{
					modestoolbar.Items.Insert(i + 1, button);
					break;
				}
			}

			UpdateToolbar();
		}

		public void RemoveButton(ToolStripItem button)
		{
			PluginToolbarButton buttoninfo = new PluginToolbarButton();
			for(int i = 0; i < pluginbuttons.Count; i++)
			{
				if(pluginbuttons[i].button == button)
				{
					buttoninfo = pluginbuttons[i];
					pluginbuttons.RemoveAt(i);
					break;
				}
			}

			if(buttoninfo.button != null)
			{
				if(!(button is ToolStripSeparator)) button.VisibleChanged -= buttonvisiblechangedhandler;

				switch(buttoninfo.section) 
				{
					case ToolbarSection.Modes:
						modestoolbar.Items.Remove(button);
						break;
					case ToolbarSection.Custom:
						modecontrolsloolbar.Items.Remove(button);
						modecontrolsloolbar.Visible = (modecontrolsloolbar.Items.Count > 0);
						break;
					default:
						toolbar.Items.Remove(button);
						break;
				}
				
				UpdateSeparators();
			}
		}

		private void ToolbarButtonVisibleChanged(object sender, EventArgs e)
		{
			if(!preventupdateseperators)
			{
				UpdateSeparators();
			}
		}

		internal void UpdateSeparators()
		{
			if(toolbarupdatedepth > 0)
			{
				separatorupdatepending = true;
				return;
			}

			UpdateToolStripSeparators(toolbar.Items, false);
			UpdateToolStripSeparators(menumode.DropDownItems, true);

			UpdateToolStripSeparators(modestoolbar.Items, true);
			UpdateToolStripSeparators(modecontrolsloolbar.Items, true);
		}
		
		private static void UpdateToolStripSeparators(ToolStripItemCollection items, bool defaultvisible)
		{
			ToolStripItem pvi = null;
			foreach(ToolStripItem i in items) 
			{
				bool separatorvisible = false;

				if(i is ToolStripSeparator) 
				{
					separatorvisible = !(pvi is ToolStripSeparator) && (pvi != null);
					i.Visible = separatorvisible;
				}

				if(i.Visible || separatorvisible || (defaultvisible && !(i is ToolStripSeparator))) pvi = i;
			}

			if(pvi is ToolStripSeparator) pvi.Visible = false;
		}
		
		private void UpdateToolbar()
		{
			if(toolbarupdatedepth > 0)
			{
				toolbarupdatepending = true;
				return;
			}

			preventupdateseperators = true;
			
			bool maploaded = (General.Map != null);
			buttonnewmap.Visible = General.Settings.ToolbarFile;
			buttonopenmap.Visible = General.Settings.ToolbarFile;
			buttonsavemap.Visible = General.Settings.ToolbarFile;
			buttonscripteditor.Visible = General.Settings.ToolbarScript && maploaded && General.Map.Config.HasScriptLumps();
			buttonundo.Visible = General.Settings.ToolbarUndo && maploaded;
			buttonredo.Visible = General.Settings.ToolbarUndo && maploaded;
			buttoncut.Visible = General.Settings.ToolbarCopy && maploaded;
			buttoncopy.Visible = General.Settings.ToolbarCopy && maploaded;
			buttonpaste.Visible = General.Settings.ToolbarCopy && maploaded;
			buttoninsertprefabfile.Visible = General.Settings.ToolbarPrefabs && maploaded;
			buttoninsertpreviousprefab.Visible = General.Settings.ToolbarPrefabs && maploaded;
			buttonthingsfilter.Visible = General.Settings.ToolbarFilter && maploaded;
			thingfilters.Visible = General.Settings.ToolbarFilter && maploaded;
			separatorlinecolors.Visible = General.Settings.ToolbarFilter && maploaded;
			buttonlinededfcolors.Visible = General.Settings.ToolbarFilter && maploaded;
			linedefcolorpresets.Visible = General.Settings.ToolbarFilter && maploaded;
			separatorfilters.Visible = General.Settings.ToolbarViewModes && maploaded;
			buttonfullbrightness.Visible = General.Settings.ToolbarViewModes && maploaded;
			buttonfullbrightness.Checked = Renderer.FullBrightness;
			buttontogglegrid.Visible = General.Settings.ToolbarViewModes && maploaded;
			buttontogglegrid.Checked = General.Settings.RenderGrid;
			buttontogglecomments.Visible = General.Settings.ToolbarViewModes && maploaded && General.Map.UDMF;
			buttontogglecomments.Checked = General.Settings.RenderComments;
			buttontogglefixedthingsscale.Visible = General.Settings.ToolbarViewModes && maploaded;
			buttontogglefixedthingsscale.Checked = General.Settings.FixedThingsScale;
			separatorfullbrightness.Visible = General.Settings.ToolbarViewModes && maploaded;
			buttonviewbrightness.Visible = General.Settings.ToolbarViewModes && maploaded;
			buttonviewceilings.Visible = General.Settings.ToolbarViewModes && maploaded;
			buttonviewfloors.Visible = General.Settings.ToolbarViewModes && maploaded;
			buttonviewnormal.Visible = General.Settings.ToolbarViewModes && maploaded;
			separatorgeomergemodes.Visible = General.Settings.ToolbarGeometry && maploaded;
			buttonmergegeoclassic.Visible = General.Settings.ToolbarGeometry && maploaded;
			buttonmergegeo.Visible = General.Settings.ToolbarGeometry && maploaded;
			buttonplacegeo.Visible = General.Settings.ToolbarGeometry && maploaded;
			buttonsnaptogrid.Visible = General.Settings.ToolbarGeometry && maploaded;
			buttontoggledynamicgrid.Visible = General.Settings.ToolbarGeometry && maploaded;
			buttontoggledynamicgrid.Checked = General.Settings.DynamicGridSize;
			buttonautomerge.Visible = General.Settings.ToolbarGeometry && maploaded;
			buttonsplitjoinedsectors.Visible = General.Settings.ToolbarGeometry && maploaded;
			buttonsplitjoinedsectors.Checked = General.Settings.SplitJoinedSectors;
			buttonautoclearsidetextures.Visible = General.Settings.ToolbarGeometry && maploaded;
			buttontest.Visible = General.Settings.ToolbarTesting && maploaded;
			buttontoggleclassicrendering.Visible = General.Settings.GZToolbarGZDoom && maploaded;
			buttontogglerendernights.Visible = General.Settings.ToolbarViewModes && maploaded;
			buttontogglerenderzoomtubes.Visible = General.Settings.ToolbarViewModes && maploaded;
			buttontogglerenderpolyobjects.Visible = General.Settings.ToolbarViewModes && maploaded;

			modelrendermode.Visible = maploaded && General.Map.Config.ModelRenderSupport;
			dynamiclightmode.Visible = maploaded && General.Map.Config.DynamicLightSupport;
			buttontogglefog.Visible = General.Settings.GZToolbarGZDoom && maploaded;
			buttontogglesky.Visible = General.Settings.GZToolbarGZDoom && maploaded;
			buttontoggleeventlines.Visible = General.Settings.GZToolbarGZDoom && maploaded;
			buttontogglevisualvertices.Visible = General.Settings.GZToolbarGZDoom && maploaded && General.Map.UDMF;
			separatorgzmodes.Visible = General.Settings.GZToolbarGZDoom && maploaded;

			foreach (ToolStripItem item in toolbar.Items)
			{
				if (item is ToolStripActionButton)
					((ToolStripActionButton)item).UpdateToolTip();
			}

			modestoolbar.Visible = maploaded;
			panelinfo.Visible = maploaded;
			modecontrolsloolbar.Visible = (maploaded && modecontrolsloolbar.Items.Count > 0);
			
			if(modestoolbar.Visible) 
			{
				int toolbarpos = this.Controls.IndexOf(toolbar);
				if(this.Controls.IndexOf(modestoolbar) > toolbarpos) 
				{
					this.Controls.SetChildIndex(modestoolbar, toolbarpos);
				}
			}

			foreach(PluginToolbarButton p in pluginbuttons)
			{
				switch(p.section)
				{
					case ToolbarSection.File: p.button.Visible = General.Settings.ToolbarFile; break;
					case ToolbarSection.Script: p.button.Visible = General.Settings.ToolbarScript; break;
					case ToolbarSection.UndoRedo: p.button.Visible = General.Settings.ToolbarUndo; break;
					case ToolbarSection.CopyPaste: p.button.Visible = General.Settings.ToolbarCopy; break;
					case ToolbarSection.Prefabs: p.button.Visible = General.Settings.ToolbarPrefabs; break;
					case ToolbarSection.Things: p.button.Visible = General.Settings.ToolbarFilter; break;
					case ToolbarSection.Views: p.button.Visible = General.Settings.ToolbarViewModes; break;
					case ToolbarSection.Geometry: p.button.Visible = General.Settings.ToolbarGeometry; break;
					case ToolbarSection.Helpers: p.button.Visible = General.Settings.GZToolbarGZDoom && maploaded; break;
					case ToolbarSection.Testing: p.button.Visible = General.Settings.ToolbarTesting; break;
				}

				if (p.button is ToolStripActionButton)
					((ToolStripActionButton)p.button).UpdateToolTip();
			}

			preventupdateseperators = false;

			UpdateSeparators();
		}

		internal void CheckEditModeButton(string modeclassname)
		{
			int itemCount = editmodeitems.Count;
			for(int i = 0; i < itemCount; i++)
			{
				ToolStripItem item = editmodeitems[i];
				if(item is ToolStripMenuItem)
				{
					(item as ToolStripMenuItem).Checked = ((item.Tag as EditModeInfo).Type.Name == modeclassname);
				}
				else if(item is ToolStripButton)
				{
					(item as ToolStripButton).Checked = ((item.Tag as EditModeInfo).Type.Name == modeclassname);
				}
			}
		}
		
		internal void RemoveEditModeButtons()
		{
			int itemCount = editmodeitems.Count;
			for (int i = 0; i < itemCount; i++)
			{
				ToolStripItem item = editmodeitems[i];
				menumode.DropDownItems.Remove(item);
				item.Dispose();
			}
			
			modestoolbar.Items.Clear();
			editmodeitems.Clear();
			UpdateSeparators();
		}
		
		internal void AddEditModeSeperator(string group)
		{
			ToolStripSeparator item = new ToolStripSeparator();
			item.Text = group;
			item.Margin = new Padding(0, 3, 0, 3);
			modestoolbar.Items.Add(item);
			editmodeitems.Add(item);
			
			int index = menumode.DropDownItems.Count;
			item = new ToolStripSeparator();
			item.Text = group;
			item.Margin = new Padding(0, 3, 0, 3);
			menumode.DropDownItems.Insert(index, item);
			editmodeitems.Add(item);
			
			UpdateSeparators();
		}
		
		internal void AddEditModeButton(EditModeInfo modeinfo)
		{
			string controlname = modeinfo.ButtonDesc.Replace("&", "&&");
			
			ToolStripItem item = new ToolStripActionButton(modeinfo.ButtonDesc, modeinfo.ButtonImage, EditModeButtonHandler);
			item.DisplayStyle = ToolStripItemDisplayStyle.Image;
			item.Padding = new Padding(0, 2, 0, 2);
			item.Margin = new Padding();
			item.Tag = modeinfo;
			((ToolStripActionButton)item).UpdateToolTip();
			modestoolbar.Items.Add(item);
			editmodeitems.Add(item);
			
			int index = menumode.DropDownItems.Count;
			item = new ToolStripMenuItem(controlname, modeinfo.ButtonImage, EditModeButtonHandler);
			item.Tag = modeinfo;
			menumode.DropDownItems.Insert(index, item);
			editmodeitems.Add(item);
			item.Visible = true;
			
			ApplyShortcutKeys(menumode.DropDownItems);
			UpdateSeparators();
		}

		private void EditModeButtonHandler(object sender, EventArgs e)
		{
			this.Update();
			EditModeInfo modeinfo = (EditModeInfo)((sender as ToolStripItem).Tag);
			General.Actions.InvokeAction(modeinfo.SwitchAction.GetFullActionName(modeinfo.Plugin.Assembly));
			this.Update();
		}

		public void UpdateGZDoomPanel() 
		{
			if(General.Map != null && General.Settings.GZToolbarGZDoom) 
			{
				foreach(ToolStripMenuItem item in modelrendermode.DropDownItems)
				{
					item.Checked = ((ModelRenderMode)item.Tag == General.Settings.GZDrawModelsMode);
					if(item.Checked) modelrendermode.Image = item.Image;
				}

				foreach(ToolStripMenuItem item in dynamiclightmode.DropDownItems)
				{
					item.Checked = ((LightRenderMode)item.Tag == General.Settings.GZDrawLightsMode);
					if(item.Checked) dynamiclightmode.Image = item.Image;
				}
				
				buttontogglefog.Checked = General.Settings.GZDrawFog;
				buttontogglesky.Checked = General.Settings.GZDrawSky;
				buttontoggleclassicrendering.Checked = General.Settings.ClassicRendering;
				buttontoggleeventlines.Checked = General.Settings.GZShowEventLines;
				buttontogglevisualvertices.Visible = General.Map.UDMF;
				buttontogglevisualvertices.Checked = General.Settings.GZShowVisualVertices;
				buttontogglerendernights.Checked = General.Settings.SRB2RenderNiGHTS;
				buttontogglerenderzoomtubes.Checked = General.Settings.SRB2RenderZoomTubes;
				buttontogglerenderpolyobjects.Checked = General.Settings.SRB2RenderPolyobjects;
			} 
		}

		/// <summary>
		/// Called when the test button drop down wants to close. Prevents closing when auto-launching is disabled
		/// </summary>
		/// <param name="sender">The sneder</param>
		/// <param name="e">The event</param>
		private void ButtonTestDropDown_Closing(object sender, ToolStripDropDownClosingEventArgs e)
		{
			if (General.Settings.AutoLaunchOnTest == false && e.CloseReason == ToolStripDropDownCloseReason.ItemClicked)
			{
				e.Cancel = true;
			}
		}

		#endregion

		#region ================== Toolbar context menu (mxd)

		private void toolbarContextMenu_Opening(object sender, CancelEventArgs e)
		{
			if(General.Map == null)
			{
				e.Cancel = true;
				return;
			}

			toggleFile.Image = General.Settings.ToolbarFile ? Resources.Check : null;
			toggleScript.Image = General.Settings.ToolbarScript ? Resources.Check : null;
			toggleUndo.Image = General.Settings.ToolbarUndo ? Resources.Check : null;
			toggleCopy.Image = General.Settings.ToolbarCopy ? Resources.Check : null;
			togglePrefabs.Image = General.Settings.ToolbarPrefabs ? Resources.Check : null;
			toggleFilter.Image = General.Settings.ToolbarFilter ? Resources.Check : null;
			toggleViewModes.Image = General.Settings.ToolbarViewModes ? Resources.Check : null;
			toggleGeometry.Image = General.Settings.ToolbarGeometry ? Resources.Check : null;
			toggleTesting.Image = General.Settings.ToolbarTesting ? Resources.Check : null;
			toggleRendering.Image = General.Settings.GZToolbarGZDoom ? Resources.Check : null;
		}

		private void toolbarContextMenu_Closing(object sender, ToolStripDropDownClosingEventArgs e) 
		{
			e.Cancel = (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked && toolbarContextMenuShiftPressed);
		}

		private void toolbarContextMenu_KeyDown(object sender, KeyEventArgs e) 
		{
			toolbarContextMenuShiftPressed = (e.KeyCode == Keys.ShiftKey);
		}

		private void toolbarContextMenu_KeyUp(object sender, KeyEventArgs e) 
		{
			toolbarContextMenuShiftPressed = (e.KeyCode != Keys.ShiftKey);
		}

		private void toggleFile_Click(object sender, EventArgs e) 
		{
			General.Settings.ToolbarFile = !General.Settings.ToolbarFile;
			UpdateToolbar();

			if(toolbarContextMenuShiftPressed) 
				toggleFile.Image = General.Settings.ToolbarFile ? Resources.Check : null;
		}

		private void toggleScript_Click(object sender, EventArgs e) 
		{
			General.Settings.ToolbarScript = !General.Settings.ToolbarScript;
			UpdateToolbar();

			if(toolbarContextMenuShiftPressed) 
				toggleScript.Image = General.Settings.ToolbarScript ? Resources.Check : null;
		}

		private void toggleUndo_Click(object sender, EventArgs e) 
		{
			General.Settings.ToolbarUndo = !General.Settings.ToolbarUndo;
			UpdateToolbar();

			if(toolbarContextMenuShiftPressed) 
				toggleUndo.Image = General.Settings.ToolbarUndo ? Resources.Check : null;
		}

		private void toggleCopy_Click(object sender, EventArgs e) 
		{
			General.Settings.ToolbarCopy = !General.Settings.ToolbarCopy;
			UpdateToolbar();

			if(toolbarContextMenuShiftPressed) 
				toggleCopy.Image = General.Settings.ToolbarCopy ? Resources.Check : null;
		}

		private void togglePrefabs_Click(object sender, EventArgs e) 
		{
			General.Settings.ToolbarPrefabs = !General.Settings.ToolbarPrefabs;
			UpdateToolbar();

			if(toolbarContextMenuShiftPressed) 
				togglePrefabs.Image = General.Settings.ToolbarPrefabs ? Resources.Check : null;
		}

		private void toggleFilter_Click(object sender, EventArgs e) 
		{
			General.Settings.ToolbarFilter = !General.Settings.ToolbarFilter;
			UpdateToolbar();

			if(toolbarContextMenuShiftPressed) 
				toggleFilter.Image = General.Settings.ToolbarFilter ? Resources.Check : null;
		}

		private void toggleViewModes_Click(object sender, EventArgs e) 
		{
			General.Settings.ToolbarViewModes = !General.Settings.ToolbarViewModes;
			UpdateToolbar();

			if(toolbarContextMenuShiftPressed) 
				toggleViewModes.Image = General.Settings.ToolbarViewModes ? Resources.Check : null;
		}

		private void toggleGeometry_Click(object sender, EventArgs e) 
		{
			General.Settings.ToolbarGeometry = !General.Settings.ToolbarGeometry;
			UpdateToolbar();

			if(toolbarContextMenuShiftPressed) 
				toggleGeometry.Image = General.Settings.ToolbarGeometry ? Resources.Check : null;
		}

		private void toggleTesting_Click(object sender, EventArgs e) 
		{
			General.Settings.ToolbarTesting = !General.Settings.ToolbarTesting;
			UpdateToolbar();

			if(toolbarContextMenuShiftPressed) 
				toggleTesting.Image = General.Settings.ToolbarTesting ? Resources.Check : null;
		}

		private void toggleRendering_Click(object sender, EventArgs e) 
		{
			General.Settings.GZToolbarGZDoom = !General.Settings.GZToolbarGZDoom;
			UpdateToolbar();

			if(toolbarContextMenuShiftPressed) 
				toggleRendering.Image = General.Settings.GZToolbarGZDoom ? Resources.Check : null;
		}

		#endregion

		#region ================== Menus

		public void AddMenu(ToolStripItem menu) { AddMenu(menu, MenuSection.Top, General.Plugins.FindPluginByAssembly(Assembly.GetCallingAssembly())); }
		public void AddMenu(ToolStripItem menu, MenuSection section) { AddMenu(menu, section, General.Plugins.FindPluginByAssembly(Assembly.GetCallingAssembly())); }
		private void AddMenu(ToolStripItem menu, MenuSection section, Plugin plugin)
		{
			ToolStripItemCollection items = new ToolStripItemCollection(this.menumain, new ToolStripItem[0]);
			items.Add(menu);
			RenameTagsToFullActions(items, plugin);
			
			switch(section)
			{
				case MenuSection.FileNewOpenClose: menufile.DropDownItems.Insert(menufile.DropDownItems.IndexOf(seperatorfileopen), menu); break;
				case MenuSection.FileSave: menufile.DropDownItems.Insert(menufile.DropDownItems.IndexOf(seperatorfilesave), menu); break;
				case MenuSection.FileImport: itemimport.DropDownItems.Add(menu); break;
				case MenuSection.FileExport: itemexport.DropDownItems.Add(menu); break;
				case MenuSection.FileRecent: menufile.DropDownItems.Insert(menufile.DropDownItems.IndexOf(seperatorfilerecent), menu); break;
				case MenuSection.FileExit: menufile.DropDownItems.Insert(menufile.DropDownItems.IndexOf(itemexit), menu); break;
				case MenuSection.EditUndoRedo: menuedit.DropDownItems.Insert(menuedit.DropDownItems.IndexOf(seperatoreditundo), menu); break;
				case MenuSection.EditCopyPaste: menuedit.DropDownItems.Insert(menuedit.DropDownItems.IndexOf(seperatoreditcopypaste), menu); break;
				case MenuSection.EditGeometry: menuedit.DropDownItems.Insert(menuedit.DropDownItems.IndexOf(seperatoreditgeometry), menu); break;
				case MenuSection.EditGrid: menuedit.DropDownItems.Insert(menuedit.DropDownItems.IndexOf(seperatoreditgrid), menu); break;
				case MenuSection.EditMapOptions: menuedit.DropDownItems.Add(menu); break;
				case MenuSection.ViewHelpers: menuview.DropDownItems.Insert(menuview.DropDownItems.IndexOf(separatorhelpers), menu); break;
				case MenuSection.ViewRendering: menuview.DropDownItems.Insert(menuview.DropDownItems.IndexOf(separatorrendering), menu); break;
				case MenuSection.ViewThings: menuview.DropDownItems.Insert(menuview.DropDownItems.IndexOf(seperatorviewthings), menu); break;
				case MenuSection.ViewViews: menuview.DropDownItems.Insert(menuview.DropDownItems.IndexOf(seperatorviewviews), menu); break;
				case MenuSection.ViewZoom: menuview.DropDownItems.Insert(menuview.DropDownItems.IndexOf(seperatorviewzoom), menu); break;
				case MenuSection.ViewScriptEdit: menuview.DropDownItems.Add(menu); break;
				case MenuSection.PrefabsInsert: menuprefabs.DropDownItems.Insert(menuprefabs.DropDownItems.IndexOf(seperatorprefabsinsert), menu); break;
				case MenuSection.PrefabsCreate: menuprefabs.DropDownItems.Add(menu); break;
				case MenuSection.ToolsResources: menutools.DropDownItems.Insert(menutools.DropDownItems.IndexOf(seperatortoolsresources), menu); break;
				case MenuSection.ToolsConfiguration: menutools.DropDownItems.Insert(menutools.DropDownItems.IndexOf(seperatortoolsconfig), menu); break;
				case MenuSection.ToolsTesting: menutools.DropDownItems.Add(menu); break;
				case MenuSection.HelpManual: menuhelp.DropDownItems.Insert(menuhelp.DropDownItems.IndexOf(seperatorhelpmanual), menu); break;
				case MenuSection.HelpAbout: menuhelp.DropDownItems.Add(menu); break;
				case MenuSection.Top: menumain.Items.Insert(menumain.Items.IndexOf(menutools), menu); break;
			}
			
			ApplyShortcutKeys(items);
		}

		public void AddModesMenu(ToolStripItem menu, string group) 
		{
			ToolStripItemCollection items = new ToolStripItemCollection(this.menumain, new ToolStripItem[0]);
			items.Add(menu);
			RenameTagsToFullActions(items, General.Plugins.FindPluginByAssembly(Assembly.GetCallingAssembly()));
			
			for(int i = 0; i < menumode.DropDownItems.Count; i++) 
			{
				if(menumode.DropDownItems[i] is ToolStripSeparator && menumode.DropDownItems[i].Text == group) 
				{
					menumode.DropDownItems.Insert(i + 1, menu);
					break;
				}
			}

			ApplyShortcutKeys(items);
		}
		
		public void RemoveMenu(ToolStripItem menu)
		{
			menufile.DropDownItems.Remove(menu);
			menuedit.DropDownItems.Remove(menu);
			menumode.DropDownItems.Remove(menu);
			menuview.DropDownItems.Remove(menu);
			menuprefabs.DropDownItems.Remove(menu);
			menutools.DropDownItems.Remove(menu);
			menuhelp.DropDownItems.Remove(menu);
			menumain.Items.Remove(menu);
		}
		
		internal void ApplyShortcutKeys()
		{
			ApplyShortcutKeys(menumain.Items);
		}
		
		private static void ApplyShortcutKeys(ToolStripItemCollection items)
		{
			foreach(ToolStripItem item in items)
			{
				if(item is ToolStripMenuItem)
				{
					ToolStripMenuItem menuitem = (item as ToolStripMenuItem);

					if(menuitem.Tag is string)
					{
						string actionname = menuitem.Tag.ToString();
						if(General.Actions.Exists(actionname))
						{
							menuitem.ShortcutKeyDisplayString = Actions.Action.GetShortcutKeyDesc(General.Actions[actionname].ShortcutKey);
						}
					}
					else if(menuitem.Tag is EditModeInfo)
					{
						EditModeInfo modeinfo = (EditModeInfo)menuitem.Tag;
						string actionname = modeinfo.SwitchAction.GetFullActionName(modeinfo.Plugin.Assembly);
						if(General.Actions.Exists(actionname))
						{
							menuitem.ShortcutKeyDisplayString = Actions.Action.GetShortcutKeyDesc(General.Actions[actionname].ShortcutKey);
						}
					}

					ApplyShortcutKeys(menuitem.DropDownItems);
				}
			}
		}

		private static void RenameTagsToFullActions(ToolStripItemCollection items, Plugin plugin)
		{
			foreach(ToolStripItem item in items)
			{
				if(item.Tag is string)
				{
					if(!((string)item.Tag).StartsWith(plugin.Name + "_", StringComparison.OrdinalIgnoreCase))
					{
						item.Tag = plugin.Name.ToLowerInvariant() + "_" + (string)item.Tag;
					}
				}

				if(item is ToolStripMenuItem)
				{
					ToolStripMenuItem menuitem = (item as ToolStripMenuItem);
					
					RenameTagsToFullActions(menuitem.DropDownItems, plugin);
				}
			}
		}
		
		#endregion

		#region ================== File Menu

		private void UpdateFileMenu()
		{
			bool show = (General.Map != null);
			itemclosemap.Visible = show;
			itemsavemap.Visible = show;
			itemsavemapas.Visible = show;
			itemsavemapinto.Visible = show;
			itemopenmapincurwad.Visible = show;
			itemimport.Visible = show;
			itemexport.Visible = show;
			seperatorfileopen.Visible = show;
			seperatorfilesave.Visible = show;

			buttonsavemap.Enabled = show;
		}

		private void CreateRecentFiles()
		{
			bool anyitems = false;

			int insertindex = menufile.DropDownItems.IndexOf(itemnorecent);
			
			recentitems = new ToolStripMenuItem[General.Settings.MaxRecentFiles];
			for(int i = 0; i < General.Settings.MaxRecentFiles; i++)
			{
				recentitems[i] = new ToolStripMenuItem("");
				recentitems[i].Tag = "";
				recentitems[i].Click += recentitem_Click;
				menufile.DropDownItems.Insert(insertindex + i, recentitems[i]);

				string filename = General.Settings.ReadSetting("recentfiles.file" + i, "");
				if(!string.IsNullOrEmpty(filename) && File.Exists(filename))
				{
					int number = i + 1;
					recentitems[i].Text = "&" + number + "  " + GetDisplayFilename(filename);
					recentitems[i].Tag = filename;
					recentitems[i].Visible = true;
					anyitems = true;
				}
				else
				{
					recentitems[i].Visible = false;
				}
			}

			itemnorecent.Visible = !anyitems;
		}
		
		private void SaveRecentFiles()
		{
			for(int i = 0; i < recentitems.Length; i++)
			{
				if(!string.IsNullOrEmpty(recentitems[i].Text))
				{
					General.Settings.WriteSetting("recentfiles.file" + i, recentitems[i].Tag.ToString());
				}
			}

			General.SaveSettings();
		}
		
		internal void AddRecentFile(string filename)
		{
			if(recentitems.Length != General.Settings.MaxRecentFiles)
			{
				UpdateRecentItems();
			}

			int movedownto = General.Settings.MaxRecentFiles - 1;
			
			for(int i = 0; i < General.Settings.MaxRecentFiles; i++)
			{
				if(string.Compare(filename, recentitems[i].Tag.ToString(), true) == 0)
				{
					movedownto = i;
					break;
				}
			}
			
			for(int i = movedownto - 1; i >= 0; i--)
			{
				int number = i + 2;
				recentitems[i + 1].Text = "&" + number + "  " + GetDisplayFilename(recentitems[i].Tag.ToString());
				recentitems[i + 1].Tag = recentitems[i].Tag.ToString();
				recentitems[i + 1].Visible = !string.IsNullOrEmpty(recentitems[i].Tag.ToString());
			}

			recentitems[0].Text = "&1  " + GetDisplayFilename(filename);
			recentitems[0].Tag = filename;
			recentitems[0].Visible = true;

			itemnorecent.Visible = false;

			SaveRecentFiles();
		}

		private void UpdateRecentItems()
		{
			foreach(ToolStripMenuItem item in recentitems)
				menufile.DropDownItems.Remove(item);

			CreateRecentFiles();
		}

		private string GetDisplayFilename(string filename)
		{
			if(MeasureString(filename, this.Font).Width > MAX_RECENT_FILES_PIXELS)
			{
				for(int i = filename.Length - 6; i >= 0; i--)
				{
					string newname = filename.Substring(0, 3) + "..." + filename.Substring(filename.Length - i, i);
					if(MeasureString(newname, this.Font).Width <= MAX_RECENT_FILES_PIXELS) return newname;
				}

				return "wtf?!";
			}
			else
			{
				return filename;
			}
		}
		
		private void itemexit_Click(object sender, EventArgs e) { this.Close(); }

		private void recentitem_Click(object sender, EventArgs e)
		{
			ToolStripItem item = (sender as ToolStripItem);

			string filename = item.Tag.ToString();
			string[] possiblefiles = Directory.GetFiles(Path.GetDirectoryName(filename), Path.GetFileName(filename));

			if (!possiblefiles.Contains(filename))
			{
				if (possiblefiles.Length == 0)
				{
					General.Interface.DisplayStatus(StatusType.Warning, $"The file '{filename}  could not be found.");
					return;
				}

				filename = possiblefiles[0];
			}

			General.OpenMapFile(filename, null);
		}

		private void menufile_DropDownOpening(object sender, EventArgs e)
		{
			UpdateRecentItems();
		}
		
		#endregion

		#region ================== Edit Menu

		private void UpdateEditMenu()
		{
			MapManager map = General.Map;
			EditMode mode = (General.Editing != null ? General.Editing.Mode : null);
			UndoManager undoredo = (map != null ? map.UndoRedo : null);
			UndoSnapshot nextundo = (undoredo != null ? undoredo.NextUndo : null);
			UndoSnapshot nextredo = (undoredo != null ? undoredo.NextRedo : null);
			bool allowcopypaste = (map != null) && (mode != null) && mode.Attributes.AllowCopyPaste;

			menuedit.Visible = (map != null);

			itemundo.Enabled = (nextundo != null);
			itemredo.Enabled = (nextredo != null);
			itemcut.Enabled = allowcopypaste;
			itemcopy.Enabled = allowcopypaste;
			itempaste.Enabled = allowcopypaste;
			itempastespecial.Enabled = allowcopypaste;
			itemsplitjoinedsectors.Checked = General.Settings.SplitJoinedSectors;
			itemautoclearsidetextures.Checked = General.Settings.AutoClearSidedefTextures;
			itemdynamicgridsize.Enabled = (map != null);
			itemdynamicgridsize.Checked = General.Settings.DynamicGridSize;
			if(snapmaptogrid != null) snapmaptogrid.Enabled = map != null && mode != null && !mode.Attributes.Volatile
				&& (mode is ClassicMode || mode is VisualMode) && mode.Attributes.AllowCopyPaste;

			if(nextundo != null)
				itemundo.Text = "Undo " + nextundo.Description;
			else
				itemundo.Text = "Undo";

			if(nextredo != null)
				itemredo.Text = "Redo " + nextredo.Description;
			else
				itemredo.Text = "Redo";
			
			buttonundo.Enabled = itemundo.Enabled;
			buttonredo.Enabled = itemredo.Enabled;
			buttonundo.ToolTipText = itemundo.Text;
			buttonredo.ToolTipText = itemredo.Text;
			buttonautoclearsidetextures.Checked = itemautoclearsidetextures.Checked;
			buttoncut.Enabled = itemcut.Enabled;
			buttoncopy.Enabled = itemcopy.Enabled;
			buttonpaste.Enabled = itempaste.Enabled;

			if(map != null)
			{
				for(int i = 0; i < geomergemodesbuttons.Length; i++)
				{
					geomergemodesbuttons[i].Checked = (i == (int)General.Settings.MergeGeometryMode);
					geomergemodesitems[i].Checked = (i == (int)General.Settings.MergeGeometryMode);
				}
			}
		}

		private void menuedit_DropDownOpening(object sender, EventArgs e) 
		{
			if(General.Map == null) 
			{
				selectGroup.Enabled = false;
				clearGroup.Enabled = false;
				addToGroup.Enabled = false;
				return;
			}

			ToolStripItem item;
			GroupInfo[] infos = new GroupInfo[10];
			for(int i = 0; i < infos.Length; i++) infos[i] = General.Map.Map.GetGroupInfo(i);

			addToGroup.Enabled = true;
			addToGroup.DropDownItems.Clear();
			foreach(GroupInfo gi in infos) 
			{
				item = addToGroup.DropDownItems.Add(gi.ToString());
				item.Tag = "builder_assigngroup" + gi.Index;
				item.Click += InvokeTaggedAction;
			}

			selectGroup.DropDownItems.Clear();
			foreach(GroupInfo gi in infos) 
			{
				if(gi.Empty) continue;
				item = selectGroup.DropDownItems.Add(gi.ToString());
				item.Tag = "builder_selectgroup" + gi.Index;
				item.Click += InvokeTaggedAction;
			}

			clearGroup.DropDownItems.Clear();
			foreach(GroupInfo gi in infos) 
			{
				if(gi.Empty) continue;
				item = clearGroup.DropDownItems.Add(gi.ToString());
				item.Tag = "builder_cleargroup" + gi.Index;
				item.Click += InvokeTaggedAction;
			}

			selectGroup.Enabled = selectGroup.DropDownItems.Count > 0;
			clearGroup.Enabled = clearGroup.DropDownItems.Count > 0;
		}

		[BeginAction("togglecomments")]
		internal void ToggleComments()
		{
			buttontogglecomments.Checked = !buttontogglecomments.Checked;
			itemtogglecomments.Checked = buttontogglecomments.Checked;
			General.Settings.RenderComments = buttontogglecomments.Checked;
			DisplayStatus(StatusType.Action, "Comment icons are " + (buttontogglecomments.Checked ? "SHOWN" : "HIDDEN"));

			RedrawDisplay();
		}

		[BeginAction("togglefixedthingsscale")]
		internal void ToggleFixedThingsScale()
		{
			buttontogglefixedthingsscale.Checked = !buttontogglefixedthingsscale.Checked;
			itemtogglefixedthingsscale.Checked = buttontogglefixedthingsscale.Checked;
			General.Settings.FixedThingsScale = buttontogglefixedthingsscale.Checked;
			DisplayStatus(StatusType.Action, "Fixed things scale is " + (buttontogglefixedthingsscale.Checked ? "ENABLED" : "DISABLED"));

			RedrawDisplay();
		}
		
		[BeginAction("togglealwaysshowvertices")]
		internal void ToggleAlwaysShowVertices()
		{
			General.Settings.AlwaysShowVertices = !General.Settings.AlwaysShowVertices;
			itemtogglealwaysshowvertices.Checked = General.Settings.AlwaysShowVertices;
			
			DisplayStatus(StatusType.Action, "Always show vertices is " + (General.Settings.AlwaysShowVertices ? "ENABLED" : "DISABLED"));

			RedrawDisplay();
		}

		[BeginAction("togglesnap")]
		internal void ToggleSnapToGrid()
		{
			buttonsnaptogrid.Checked = !buttonsnaptogrid.Checked;
			itemsnaptogrid.Checked = buttonsnaptogrid.Checked;
			DisplayStatus(StatusType.Action, "Snap to grid is " + (buttonsnaptogrid.Checked ? "ENABLED" : "DISABLED"));
		}

		[BeginAction("toggleautomerge")]
		internal void ToggleAutoMerge()
		{
			buttonautomerge.Checked = !buttonautomerge.Checked;
			itemautomerge.Checked = buttonautomerge.Checked;
			DisplayStatus(StatusType.Action, "Snap to geometry is " + (buttonautomerge.Checked ? "ENABLED" : "DISABLED"));
		}

		[BeginAction("togglejoinedsectorssplitting")]
		internal void ToggleJoinedSectorsSplitting()
		{
			buttonsplitjoinedsectors.Checked = !buttonsplitjoinedsectors.Checked;
			itemsplitjoinedsectors.Checked = buttonsplitjoinedsectors.Checked;
			General.Settings.SplitJoinedSectors = buttonsplitjoinedsectors.Checked;
			DisplayStatus(StatusType.Action, "Joined sectors splitting is " + (General.Settings.SplitJoinedSectors ? "ENABLED" : "DISABLED"));
		}

		[BeginAction("togglebrightness")]
		internal void ToggleBrightness() 
		{
			Renderer.FullBrightness = !Renderer.FullBrightness;
			buttonfullbrightness.Checked = Renderer.FullBrightness;
			itemfullbrightness.Checked = Renderer.FullBrightness;

			string shorttext = "Full brightness is now " + (Renderer.FullBrightness ? "ON" : "OFF") + ".";
			string text = shorttext;
			string key = Actions.Action.GetShortcutKeyDesc(General.Actions.Current.ShortcutKey);

			if (!string.IsNullOrEmpty(key))
				text += $" Press '{key}' to toggle.";

			General.ToastManager.ShowToast("togglebrightness", ToastType.INFO, "Changed full brightness", text, shorttext);

			General.Interface.RedrawDisplay();
		}

		[BeginAction("togglegrid")]
		protected void ToggleGrid()
		{
			if (General.Map == null)
				return;

			General.Settings.RenderGrid = !General.Settings.RenderGrid;
			itemtogglegrid.Checked = General.Settings.RenderGrid;
			buttontogglegrid.Checked = General.Settings.RenderGrid;
			General.Interface.DisplayStatus(StatusType.Action, "Grid rendering is " + (General.Settings.RenderGrid ? "ENABLED" : "DISABLED"));

			General.Map.CRenderer2D.GridVisibilityChanged();
			General.Interface.RedrawDisplay();
		}
		
		[BeginAction("aligngridtolinedef")]
		protected void AlignGridToLinedef()
		{
			if (General.Map == null)
				return;

			if (General.Map.Map.SelectedLinedefsCount != 1)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Exactly one linedef must be selected");
				General.Interface.MessageBeep(MessageBeepType.Warning);
				return;
			}
			Linedef line = General.Map.Map.SelectedLinedefs.First.Value;
			Vertex vertex = line.Start;
			General.Map.Grid.SetGridRotation(line.Angle);
			General.Map.Grid.SetGridOrigin(vertex.Position.x, vertex.Position.y);
			General.Map.CRenderer2D.GridVisibilityChanged();
			General.Interface.RedrawDisplay();
		}

		[BeginAction("setgridorigintovertex")]
		protected void SetGridOriginToVertex()
		{
			if (General.Map == null)
				return;

			if (General.Map.Map.SelectedVerticessCount != 1)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Exactly one vertex must be selected");
				General.Interface.MessageBeep(MessageBeepType.Warning);
				return;
			}
			Vertex vertex = General.Map.Map.SelectedVertices.First.Value;
			General.Map.Grid.SetGridOrigin(vertex.Position.x, vertex.Position.y);
			General.Map.CRenderer2D.GridVisibilityChanged();
			General.Interface.RedrawDisplay();
		}

		[BeginAction("resetgrid")]
		protected void ResetGrid()
		{
			if (General.Map == null)
				return;

			General.Map.Grid.SetGridRotation(0.0f);
			General.Map.Grid.SetGridOrigin(0, 0);
			General.Map.CRenderer2D.GridVisibilityChanged();
			General.Interface.RedrawDisplay();
		}

		[BeginAction("toggledynamicgrid")]
		protected void ToggleDynamicGrid()
		{
			General.Settings.DynamicGridSize = !General.Settings.DynamicGridSize;
			itemdynamicgridsize.Checked = General.Settings.DynamicGridSize;
			buttontoggledynamicgrid.Checked = General.Settings.DynamicGridSize;
			General.Interface.DisplayStatus(StatusType.Action, "Dynamic grid size is " + (General.Settings.DynamicGridSize ? "ENABLED" : "DISABLED"));

			if(General.Editing.Mode is ClassicMode) ((ClassicMode)General.Editing.Mode).MatchGridSizeToDisplayScale();
			General.Interface.RedrawDisplay();
		}

		[BeginAction("toggleautoclearsidetextures")]
		internal void ToggleAutoClearSideTextures() 
		{
			buttonautoclearsidetextures.Checked = !buttonautoclearsidetextures.Checked;
			itemautoclearsidetextures.Checked = buttonautoclearsidetextures.Checked;
			General.Settings.AutoClearSidedefTextures = buttonautoclearsidetextures.Checked;
			DisplayStatus(StatusType.Action, "Auto removal of unused sidedef textures is " + (buttonautoclearsidetextures.Checked ? "ENABLED" : "DISABLED"));
		}

		[BeginAction("viewusedtags")]
		internal void ViewUsedTags() 
		{
			if (General.Map == null)
				return;

			TagStatisticsForm f = new TagStatisticsForm();
			f.ShowDialog(this);
		}

		[BeginAction("viewthingtypes")]
		internal void ViewThingTypes()
		{
			if (General.Map == null)
				return;

			ThingStatisticsForm f = new ThingStatisticsForm();
			f.ShowDialog(this);
		}

		[BeginAction("geomergeclassic")]
		private void GeoMergeClassic()
		{
			General.Settings.MergeGeometryMode = MergeGeometryMode.CLASSIC;
			UpdateToolbar();
			UpdateEditMenu();
			DisplayStatus(StatusType.Action, "\"Merge Dragged Vertices Only\" mode selected");
		}

		[BeginAction("geomerge")]
		private void GeoMerge()
		{
			General.Settings.MergeGeometryMode = MergeGeometryMode.MERGE;
			UpdateToolbar();
			UpdateEditMenu();
			DisplayStatus(StatusType.Action, "\"Merge Dragged Geometry\" mode selected");
		}

		[BeginAction("georeplace")]
		private void GeoReplace()
		{
			General.Settings.MergeGeometryMode = MergeGeometryMode.REPLACE;
			UpdateToolbar();
			UpdateEditMenu();
			DisplayStatus(StatusType.Action, "\"Replace with Dragged Geometry\" mode selected");
		}
		
		#endregion

		#region ================== View Menu

		private void UpdateViewMenu()
		{
			itemfullbrightness.Checked = Renderer.FullBrightness;
			itemtogglegrid.Checked = General.Settings.RenderGrid;
			itemtoggleinfo.Checked = IsInfoPanelExpanded;
			itemtogglecomments.Visible = (General.Map != null && General.Map.UDMF);
			itemtogglecomments.Checked = General.Settings.RenderComments;
			itemtogglefixedthingsscale.Visible = (General.Map != null);
			itemtogglefixedthingsscale.Checked = General.Settings.FixedThingsScale;
			itemtogglefog.Checked = General.Settings.GZDrawFog;
			itemtogglesky.Checked = General.Settings.GZDrawSky;
			itemtoggleclassicrendering.Checked = General.Settings.ClassicRendering;
			itemtoggleeventlines.Checked = General.Settings.GZShowEventLines;
			itemtogglevisualverts.Visible = (General.Map != null && General.Map.UDMF);
			itemtogglevisualverts.Checked = General.Settings.GZShowVisualVertices;
			itemtogglerendernights.Checked = General.Settings.SRB2RenderNiGHTS;
			itemtogglerenderzoomtubes.Checked = General.Settings.SRB2RenderZoomTubes;
			itemtogglerenderpolyobjects.Checked = General.Settings.SRB2RenderPolyobjects;

			itemmodelmodes.Visible = false;
			itemdynlightmodes.Visible = false;

			foreach (ToolStripMenuItem item in itemmodelmodes.DropDownItems)
			{
				item.Checked = ((ModelRenderMode)item.Tag == General.Settings.GZDrawModelsMode);
				if(item.Checked) itemmodelmodes.Image = item.Image;
			}

			foreach(ToolStripMenuItem item in itemdynlightmodes.DropDownItems)
			{
				item.Checked = ((LightRenderMode)item.Tag == General.Settings.GZDrawLightsMode);
				if(item.Checked) itemdynlightmodes.Image = item.Image;
			}
			
			if(General.Map != null)
			{
				for(int i = 0; i < Renderer2D.NUM_VIEW_MODES; i++)
				{
					viewmodesbuttons[i].Checked = (i == (int)General.Map.CRenderer2D.ViewMode);
					viewmodesitems[i].Checked = (i == (int)General.Map.CRenderer2D.ViewMode);
				}
			}
		}

		[BeginAction("gztoggleenhancedrendering")]
		public void ToggleEnhancedRendering()
		{
			General.Settings.EnhancedRenderingEffects = !General.Settings.EnhancedRenderingEffects;

			General.Settings.GZDrawFog = General.Settings.EnhancedRenderingEffects;
			General.Settings.GZDrawSky = General.Settings.EnhancedRenderingEffects;
			General.Settings.GZDrawLightsMode = (General.Settings.EnhancedRenderingEffects ? LightRenderMode.ALL : LightRenderMode.NONE);
			General.Settings.GZDrawModelsMode = (General.Settings.EnhancedRenderingEffects ? ModelRenderMode.ALL : ModelRenderMode.NONE);

			string shorttext = "Enhanced rendering effects are " + (General.Settings.EnhancedRenderingEffects ? "ENABLED" : "DISABLED") + ".";
			string text = shorttext;
			string key = Actions.Action.GetShortcutKeyDesc(General.Actions.Current.ShortcutKey);

			if (!string.IsNullOrEmpty(key))
				text += $" Press '{key}' to toggle.";

			General.ToastManager.ShowToast("gztoggleenhancedrendering", ToastType.INFO, "Changed enhanced rendering", text, shorttext);

			UpdateGZDoomPanel();
			UpdateViewMenu();
		}

		[BeginAction("gztogglefog")]
		internal void ToggleFog()
		{
			General.Settings.GZDrawFog = !General.Settings.GZDrawFog;

			itemtogglefog.Checked = General.Settings.GZDrawFog;
			buttontogglefog.Checked = General.Settings.GZDrawFog;

			General.MainWindow.DisplayStatus(StatusType.Action, "Fog rendering is " + (General.Settings.GZDrawFog ? "ENABLED" : "DISABLED"));
			General.MainWindow.RedrawDisplay();
			General.MainWindow.UpdateGZDoomPanel();
		}

		[BeginAction("gztogglesky")]
		internal void ToggleSky()
		{
			General.Settings.GZDrawSky = !General.Settings.GZDrawSky;

			itemtogglesky.Checked = General.Settings.GZDrawSky;
			buttontogglesky.Checked = General.Settings.GZDrawSky;

			General.MainWindow.DisplayStatus(StatusType.Action, "Sky rendering is " + (General.Settings.GZDrawSky ? "ENABLED" : "DISABLED"));
			General.MainWindow.RedrawDisplay();
			General.MainWindow.UpdateGZDoomPanel();
		}
		
		[BeginAction("toggleclassicrendering")]
		internal void ToggleClassicRendering()
		{
			General.Settings.ClassicRendering = !General.Settings.ClassicRendering;

			itemtoggleclassicrendering.Checked = General.Settings.ClassicRendering;
			buttontoggleclassicrendering.Checked = General.Settings.ClassicRendering;

			General.MainWindow.DisplayStatus(StatusType.Action, "Classic rendering is " + (General.Settings.ClassicRendering ? "ENABLED" : "DISABLED"));
			General.MainWindow.RedrawDisplay();
			General.MainWindow.UpdateGZDoomPanel();
		}

		[BeginAction("gztoggleeventlines")]
		internal void ToggleEventLines()
		{
			General.Settings.GZShowEventLines = !General.Settings.GZShowEventLines;

			itemtoggleeventlines.Checked = General.Settings.GZShowEventLines;
			buttontoggleeventlines.Checked = General.Settings.GZShowEventLines;

			string shorttext = "Event lines are now " + (General.Settings.GZShowEventLines ? "ENABLED" : "DISABLED") + ".";
			string text = shorttext;
			string key = Actions.Action.GetShortcutKeyDesc(General.Actions.Current.ShortcutKey);

			if (!string.IsNullOrEmpty(key))
				text += $" Press '{key}' to toggle.";

			General.ToastManager.ShowToast("gztoggleeventlines", ToastType.INFO, "Changed event line visibility", text, shorttext);

			General.MainWindow.RedrawDisplay();
			General.MainWindow.UpdateGZDoomPanel();
		}

		[BeginAction("gztogglevisualvertices")]
		internal void ToggleVisualVertices()
		{
			General.Settings.GZShowVisualVertices = !General.Settings.GZShowVisualVertices;

			itemtogglevisualverts.Checked = General.Settings.GZShowVisualVertices;
			buttontogglevisualvertices.Checked = General.Settings.GZShowVisualVertices;

			General.MainWindow.DisplayStatus(StatusType.Action, "Visual vertices are " + (General.Settings.GZShowVisualVertices ? "ENABLED" : "DISABLED"));
			General.MainWindow.RedrawDisplay();
			General.MainWindow.UpdateGZDoomPanel();
		}

		[BeginAction("togglesrb2invisiblefof")]
		internal void ToggleSRB2InvisibleFOFs()
		{
			bool show = !General.Settings.ShowSRB2InvisibleFOFPreviews;
			General.Settings.ShowSRB2InvisibleFOFPreviews = show;
			DisplayStatus(StatusType.Action, show ? "Invisible FOF previews shown." : "Invisible FOF previews hidden.");
		}

		[BeginAction("srb2togglenights")]
		internal void SRB2ToggleNiGHTS()
		{
			General.Settings.SRB2RenderNiGHTS = !General.Settings.SRB2RenderNiGHTS;

			itemtogglerendernights.Checked = General.Settings.SRB2RenderNiGHTS;
			buttontogglerendernights.Checked = General.Settings.SRB2RenderNiGHTS;

			General.MainWindow.DisplayStatus(StatusType.Action, "NiGHTS track rendering " + (General.Settings.SRB2RenderNiGHTS ? "ENABLED" : "DISABLED"));
			General.MainWindow.RedrawDisplay();
			General.MainWindow.UpdateGZDoomPanel();
		}

		[BeginAction("srb2togglezoomtubes")]
		internal void SRB2ToggleZoomTubes()
		{
			General.Settings.SRB2RenderZoomTubes = !General.Settings.SRB2RenderZoomTubes;

			itemtogglerenderzoomtubes.Checked = General.Settings.SRB2RenderZoomTubes;
			buttontogglerenderzoomtubes.Checked = General.Settings.SRB2RenderZoomTubes;

			General.MainWindow.DisplayStatus(StatusType.Action, "Zoom tube waypoint rendering is " + (General.Settings.SRB2RenderZoomTubes ? "ENABLED" : "DISABLED"));
			General.MainWindow.RedrawDisplay();
			General.MainWindow.UpdateGZDoomPanel();
		}

		[BeginAction("srb2togglepolyobjects")]
		internal void SRB2TogglePolyobjects()
		{
			General.Settings.SRB2RenderPolyobjects = !General.Settings.SRB2RenderPolyobjects;

			itemtogglerenderpolyobjects.Checked = General.Settings.SRB2RenderPolyobjects;
			buttontogglerenderpolyobjects.Checked = General.Settings.SRB2RenderPolyobjects;

			General.MainWindow.DisplayStatus(StatusType.Action, "Polyobject preview rendering is " + (General.Settings.SRB2RenderPolyobjects ? "ENABLED" : "DISABLED"));
			General.MainWindow.RedrawDisplay();
			General.MainWindow.UpdateGZDoomPanel();
		}

		#endregion

		#region ================== Mode Menu

		private void UpdateModeMenu()
		{
			menumode.Visible = (General.Map != null);
		}
		
		#endregion

		#region ================== Help Menu
		
		private void UpdateHelpMenu()
		{
			itemhelpeditmode.Visible = (General.Map != null);
			itemhelpeditmode.Enabled = (General.Map != null && General.Editing.Mode != null);
			itemhelpissues.Visible = false;
		}

		private void itemhelpcheckupdates_Click(object sender, EventArgs e)
		{
            UpdateChecker.PerformCheck(true);
		}

		private void itemhelpcheckintegrity_Click(object sender, EventArgs e)
		{
			using(var dialog = new FileIntegrityForm()) dialog.ShowDialog(this);
		}

		private void itemhelpissues_Click(object sender, EventArgs e)
		{
			MessageBox.Show(this,
				"No issue tracker has been configured for this custom build.",
				"Issue tracker not configured",
				MessageBoxButtons.OK,
				MessageBoxIcon.Information);
		}
		
		private void itemhelpabout_Click(object sender, EventArgs e)
		{
			AboutForm aboutform = new AboutForm();
			aboutform.ShowDialog(this);
		}

		private void itemhelprefmanual_Click(object sender, EventArgs e)
		{
			General.ShowHelp("introduction.html");
		}

		private void itemhelpeditmode_Click(object sender, EventArgs e)
		{
			if((General.Map != null) && (General.Editing.Mode != null))
				General.Editing.Mode.OnHelp();
		}

		private void itemShortcutReference_Click(object sender, EventArgs e)
		{
			string path;
			try { path = WriteShortcutReference(); }
			catch(Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				General.ShowErrorMessage("Could not save the shortcut reference.\n" + ex.Message, MessageBoxButtons.OK);
				return;
			}
			DisplayStatus(StatusType.Info, "Shortcut reference saved to \"" + path + "\"");
			General.OpenHelpDocument(path);
		}

		internal string WriteShortcutReference()
		{
			const string columnLabels = "<tr><td width=\"240px;\"><strong>Action</strong></td><td width=\"120px;\"><div align=\"center\"><strong>Shortcut</strong></div></td><td width=\"120px;\"><div align=\"center\"><strong>Modifiers</strong></div></td><td><strong>Description</strong></td></tr>";
			const string categoryPadding = "<tr><td colspan=\"4\"></td></tr>";
			const string categoryStart = "<tr><td colspan=\"4\" bgcolor=\"#333333\"><strong style=\"color:#FFFFFF\">";
			const string categoryEnd = "</strong><div style=\"text-align:right; float:right\"><a style=\"color:#FFFFFF\" href=\"#top\">[to top]</a></div></td></tr>";
			const string fileName = "UZB Keyboard Shortcuts.html";

			Actions.Action[] actions = General.Actions.GetAllActions();
			Dictionary<string, List<Actions.Action>> sortedActions = new Dictionary<string, List<Actions.Action>>(StringComparer.Ordinal);

			foreach(Actions.Action action in actions) 
			{
				if(!sortedActions.ContainsKey(action.Category))
					sortedActions.Add(action.Category, new List<Actions.Action>());
				sortedActions[action.Category].Add(action);
			}

			System.Text.StringBuilder html = new System.Text.StringBuilder();

			html.AppendLine("<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Transitional//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-transitional.dtd\">" + Environment.NewLine +
								"<html xmlns=\"http://www.w3.org/1999/xhtml\">" + Environment.NewLine +
								"<head><meta http-equiv=\"Content-Type\" content=\"text/html; charset=utf-8\" /><title>UZB Keyboard Shortcuts</title></head>" + Environment.NewLine +
								"<body bgcolor=\"#666666\">" + Environment.NewLine +
									"<div style=\"padding-left:60px; padding-right:60px; padding-top:20px; padding-bottom:20px;\">" + Environment.NewLine);

			html.AppendLine("<table bgcolor=\"#FFFFFF\" width=\"100%\" border=\"0\" cellspacing=\"6\" cellpadding=\"6\" style=\"font-family: 'Trebuchet MS',georgia,Verdana,Sans-serif;\">" + Environment.NewLine +
							"<tr><td colspan=\"4\" bgcolor=\"#333333\"><span style=\"font-size: 24px\"><a name=\"top\" id=\"top\"></a><strong style=\"color:#FFFFFF\">UZB Keyboard Shortcuts</strong></span></td></tr>");

			List<string> catnames = new List<string>(sortedActions.Count);
			int counter = 0;
			int numActions = 0;
			foreach(KeyValuePair<string, List<Actions.Action>> category in sortedActions) 
			{
				string name = General.Actions.Categories.TryGetValue(category.Key, out string title) ? title : category.Key;
				catnames.Add("<a href=\"#cat" + (counter++) + "\">" + WebUtility.HtmlEncode(name) + "</a>");
				numActions += category.Value.Count;
			}

			html.AppendLine("<tr><td colspan=\"4\"><strong>Total number of actions:</strong> " + numActions + "<br/><strong>Jump to:</strong> ");
			html.AppendLine(string.Join(" | ", catnames.ToArray()));
			html.AppendLine("</td></tr>" + Environment.NewLine);

			counter = 0;
			foreach(KeyValuePair<string, List<Actions.Action>> category in sortedActions) 
			{
				html.AppendLine(categoryPadding);
				string name = General.Actions.Categories.TryGetValue(category.Key, out string title) ? title : category.Key;
				html.AppendLine(categoryStart + "<a name=\"cat" + counter + "\" id=\"cat" + counter + "\"></a>" + WebUtility.HtmlEncode(name) + categoryEnd);
				html.AppendLine(columnLabels);
				counter++;

				foreach(Actions.Action a in category.Value.OrderBy(action => action.Title).ThenBy(action => action.Name, StringComparer.Ordinal))
				{
					List<string> modifiers = new List<string>();

					html.AppendLine("<tr>");
					html.AppendLine("<td>" + WebUtility.HtmlEncode(a.Title) + "</td>");
					html.AppendLine("<td><div align=\"center\">" + WebUtility.HtmlEncode(Actions.Action.GetShortcutKeyDesc(a.ShortcutKey)) + "</div></td>");

					if(a.DisregardControl) modifiers.Add("Ctrl");
					if(a.DisregardAlt) modifiers.Add("Alt");
					if(a.DisregardShift) modifiers.Add("Shift");

					html.AppendLine("<td><div align=\"center\">" + string.Join(", ", modifiers.ToArray()) + "</div></td>");
					html.AppendLine("<td>" + WebUtility.HtmlEncode(a.Description) + "</td>");
					html.AppendLine("</tr>");
				}
			}

			html.AppendLine("</table></div></body></html>");

			string path = Path.Combine(General.SettingsPath, fileName);
			File.WriteAllText(path, html.ToString());
			return path;
		}

		private void itemopenconfigfolder_Click(object sender, EventArgs e)
		{
			if(Directory.Exists(General.SettingsPath)) Process.Start(General.SettingsPath);
			else General.ShowErrorMessage("Huh? Where did Settings folder go?.." + Environment.NewLine
				+ "I swear it was here: \"" + General.SettingsPath + "\"!", MessageBoxButtons.OK);
		}
		
		#endregion

		#region ================== Prefabs Menu

		private void UpdatePrefabsMenu()
		{
			MapManager map = General.Map;
			EditMode mode = (General.Editing != null ? General.Editing.Mode : null);
			bool allowcopypaste = (map != null) && (mode != null) && mode.Attributes.AllowCopyPaste;

			menuprefabs.Visible = (map != null);

			itemcreateprefab.Enabled = allowcopypaste;
			iteminsertprefabfile.Enabled = allowcopypaste;
			iteminsertpreviousprefab.Enabled = allowcopypaste && (map.CopyPaste != null) && map.CopyPaste.IsPreviousPrefabAvailable;
			
			buttoninsertprefabfile.Enabled = iteminsertprefabfile.Enabled;
			buttoninsertpreviousprefab.Enabled = iteminsertpreviousprefab.Enabled;
		}
		
		#endregion
		
		#region ================== Tools Menu

		private const string SettingsBackupFilter = "UZB Settings Backup (*.uzbsettings)|*.uzbsettings";

		private void AddSettingsBackupMenu()
		{
			var menu = new ToolStripMenuItem("Settings &Backup");
			menu.DropDownItems.Add(new ToolStripMenuItem("&Export Settings...", null, (s, e) => ExportSettings()));
			menu.DropDownItems.Add(new ToolStripMenuItem("&Import Settings...", null, (s, e) => ImportSettings())
			{
				Enabled = !General.NoSettings
			});
			menutools.DropDownItems.Insert(menutools.DropDownItems.IndexOf(preferencesToolStripMenuItem) + 1, menu);
		}

		private void ExportSettings()
		{
			using(var dialog = new SaveFileDialog
			{
				Title = "Export Settings",
				Filter = SettingsBackupFilter,
				DefaultExt = "uzbsettings",
				FileName = "UZB Settings.uzbsettings",
				RestoreDirectory = true,
				InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
			})
			{
				if(dialog.ShowDialog(this) != DialogResult.OK) return;
				try
				{
					ExportSettingsTo(dialog.FileName);
					DisplayStatus(StatusType.Info, "Exported settings to " + dialog.FileName);
				}
				catch(Exception ex) when(SettingsBackup.IsFileError(ex))
				{
					ThemedMessageBox.Show(this, "Could not export your settings. " + ex.Message, "Export Settings",
						MessageBoxButtons.OK, MessageBoxIcon.Warning);
				}
			}
		}

		private void ExportSettingsTo(string path)
		{
			foreach(DelayedForm form in Application.OpenForms.OfType<DelayedForm>())
				if(form.Visible) form.SaveWindowPlacement();
			General.Settings.WriteSetting("windows." + configname + ".expandedinfopanel", IsInfoPanelExpanded);
			General.Map?.ScriptEditor?.Editor.SaveSettings();
			General.Colors.SaveColors(General.Settings.Config);
			General.Actions.SaveSettings();
			General.SaveGameSettings(includeDefaults: true);
			General.Settings.WriteSettings();
			SettingsBackup.Export(path, General.UserSettingsFile, General.Settings.Config);
		}

		private void ImportSettings()
		{
			using(var dialog = new OpenFileDialog
			{
				Title = "Import Settings",
				Filter = SettingsBackupFilter + "|UZB Configuration (*.cfg)|*.cfg",
				CheckFileExists = true,
				RestoreDirectory = true
			})
			{
				if(dialog.ShowDialog(this) != DialogResult.OK) return;
				try
				{
					Configuration imported = SettingsBackup.Read(dialog.FileName);
					if(ThemedMessageBox.Show(this, "Import these settings the next time UZB opens? UZB will save a copy of your current settings before replacing them.",
						"Import Settings", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;

					SettingsBackup.StageImport(General.UserSettingsFile, imported);
					ThemedMessageBox.Show(this, "Restart UZB to apply the imported settings.", "Import Settings",
						MessageBoxButtons.OK, MessageBoxIcon.Information);
				}
				catch(Exception ex) when(SettingsBackup.IsFileError(ex))
				{
					ThemedMessageBox.Show(this, "Could not import your settings. " + ex.Message, "Import Settings",
						MessageBoxButtons.OK, MessageBoxIcon.Warning);
				}
			}
		}

		private void AddBatchNodebuildMenu()
		{
			ToolStripMenuItem nodesitem = new ToolStripMenuItem("Batch &Rebuild Nodes...");
			nodesitem.ToolTipText = "Rebuild nodes for selected maps in WAD or PK3 files.";
			nodesitem.Click += (s, e) => BatchMapSources.ShowBatch(this,
				BatchNodebuildForm.WindowTitle, maps => new BatchNodebuildForm(maps), modifiesSources: true);

			ToolStripMenuItem edititem = new ToolStripMenuItem("Batch &Edit Maps...");
			edititem.ToolTipText = "Preview and apply texture or object changes across selected maps.";
			edititem.Click += (s, e) => BatchMapSources.ShowBatch(this,
				BatchMapEditForm.WindowTitle, maps => new BatchMapEditForm(maps), modifiesSources: true);

			ToolStripMenuItem checkitem = new ToolStripMenuItem("Batch &Check Maps...");
			checkitem.ToolTipText = "Run Map Analysis on selected saved maps.";
			checkitem.Click += (s, e) => BatchMapSources.ShowBatch(this,
				BatchMapCheckForm.WindowTitle, maps => new BatchMapCheckForm(maps));

			ToolStripMenuItem convertitem = new ToolStripMenuItem("Convert Maps to SRB2 &UDMF...");
			convertitem.Click += (s, e) => BatchMapSources.ShowBatch(this,
				BatchUdmfConvertForm.WindowTitle, maps => new BatchUdmfConvertForm(maps), convertsMaps: true);

			ToolStripMenuItem cleanup = new ToolStripMenuItem("Clean Up &Mod Folder");
			cleanup.DropDownItems.Add("Delete Backups and Map Settings (.dbs)...", null, delegate { MapFileCleanup.ShowCombined(this); });
			cleanup.DropDownItems.Add(new ToolStripSeparator());
			cleanup.DropDownItems.Add("Delete Map Backups...", null, delegate { MapFileCleanup.Show(this, false); });
			cleanup.DropDownItems.Add("Delete Map Settings (.dbs)...", null, delegate { MapFileCleanup.Show(this, true); });

			int insertindex = menutools.DropDownItems.IndexOf(seperatortoolsresources);
			if(insertindex < 0) insertindex = menutools.DropDownItems.Count;
			menutools.DropDownItems.Insert(insertindex++, nodesitem);
			menutools.DropDownItems.Insert(insertindex++, edititem);
			menutools.DropDownItems.Insert(insertindex++, checkitem);
			menutools.DropDownItems.Insert(insertindex++, convertitem);
			menutools.DropDownItems.Insert(insertindex, cleanup);
		}

		private void UpdateToolsMenu()
		{
			bool enabled = (General.Map != null);
			itemreloadresources.Visible = enabled;
			seperatortoolsconfig.Visible = enabled;
			itemsavescreenshot.Visible = enabled;
			itemsaveeditareascreenshot.Visible = enabled;
			separatortoolsscreenshots.Visible = enabled;
			itemtestmap.Visible = enabled;

			bool supported = (enabled && !string.IsNullOrEmpty(General.Map.Config.DecorateGames));
			itemReloadGldefs.Visible = supported;
			itemReloadModedef.Visible = supported;
		}
		
		[BeginAction("showerrors")]
		internal void ShowErrors()
		{
			ErrorsForm errform = new ErrorsForm();
			errform.ShowDialog(this);
			errform.Dispose();
			SetWarningsCount(General.ErrorLogger.ErrorsCount, false);
		}
		
		[BeginAction("configuration")]
		internal void ShowConfiguration()
		{
			ShowConfigurationPage(-1);
		}

		internal void ShowConfigurationPage(int pageindex)
		{
			ConfigForm cfgform = new ConfigForm();
			if(pageindex > -1) cfgform.ShowTab(pageindex);
			if(cfgform.ShowDialog(this) == DialogResult.OK)
			{
				SetupInterface();
				UpdateInterface();
				General.Editing.UpdateCurrentEditModes();
				General.Plugins.ProgramReconfigure();

				General.SaveSettings();

				if ((General.Map != null) && cfgform.ReloadResources) General.Actions.InvokeAction("builder_reloadresources");
				
				RedrawDisplay();
			}

			cfgform.Dispose();
		}

		[BeginAction("preferences")]
		internal void ShowPreferences()
		{
			bool oldautosavestate = General.Settings.Autosave;

			PreferencesForm prefform;
			DialogResult result;
			SuspendProcessing();
			try
			{
				prefform = new PreferencesForm();
				result = prefform.ShowDialog(this);
			}
			finally { ResumeProcessing(); }

			if(result == DialogResult.OK)
			{
				SetupInterface();
				UpdateInterface();
				ApplyShortcutKeys();
				General.Colors.CreateCorrectionTable();
				General.Plugins.ProgramReconfigure();
				ApplyVisualFrameRateSettings();

				General.SaveSettings();
				
				if(General.Map != null)
				{
					if(General.Map.ScriptEditor != null) General.Map.ScriptEditor.Editor.RefreshSettings();
					General.Map.Graphics.SetupSettings();
					General.Map.UpdateConfiguration();
					if(prefform.ReloadResources) General.Actions.InvokeAction("builder_reloadresources");

					if(oldautosavestate != General.Settings.Autosave)
					{
						if (General.Settings.Autosave)
							General.AutoSaver.InitializeTimer();
						else
							General.AutoSaver.StopTimer();
					}
				}
				
				RedrawDisplay();
			}

			prefform.Dispose();
		}

		internal void SaveScreenshot(bool activeControlOnly) 
		{
			string folder = General.Settings.ScreenshotsPath;
			if(!Directory.Exists(folder)) 
			{
				if(folder != General.DefaultScreenshotsPath
					&& General.ShowErrorMessage("Screenshots save path \"" + folder
					+ "\" does not exist!\nPress OK to save to the default folder (\"" 
					+ General.DefaultScreenshotsPath
					+ "\").\nPress Cancel to abort.", MessageBoxButtons.OKCancel) == DialogResult.Cancel) return;


				folder = General.DefaultScreenshotsPath;
				if (!Directory.Exists(folder))
				{
					try
					{
						Directory.CreateDirectory(folder);
					}
					catch(Exception e)
					{
						General.ShowErrorMessage($"Could not create folder \"{folder}\":\n{e}", MessageBoxButtons.OK);
						return;
					}
				}
			}

			string name;
			Rectangle bounds;
			bool displayextrainfo = false;
			string mapname = (General.Map != null ? Path.GetFileNameWithoutExtension(General.Map.FileTitle) : General.ThisAssembly.GetName().Name);

			if(activeControlOnly)
			{
				if(Form.ActiveForm != null && Form.ActiveForm != this)
				{
					name = mapname + " (" + Form.ActiveForm.Text + ") at ";
					bounds = (Form.ActiveForm.WindowState == FormWindowState.Maximized ? 
						Screen.GetWorkingArea(Form.ActiveForm) : 
						Form.ActiveForm.Bounds);
				}
				else
				{
					name = mapname + " (edit area) at ";
					bounds = this.display.Bounds;
					bounds.Offset(this.PointToScreen(new Point()));
					displayextrainfo = true;
				}
			} 
			else
			{
				name = mapname + " at ";
				bounds = (this.WindowState == FormWindowState.Maximized ? Screen.GetWorkingArea(this) : this.Bounds);
			}

			Point cursorLocation = Point.Empty;
			if(General.Editing.Mode == null || !(General.Editing.Mode is VisualMode))
				cursorLocation = Cursor.Position - new Size(bounds.Location);

			string date = DateTime.Now.ToString("yyyy.MM.dd HH-mm-ss.fff");
			string revision = (General.DebugBuild ? "DEVBUILD" : "R" + General.ThisAssembly.GetName().Version.MinorRevision);
			string path = Path.Combine(folder, name + date + " [" + revision + "].jpg");

			using(Bitmap bitmap = new Bitmap(bounds.Width, bounds.Height)) 
			{
				using(Graphics g = Graphics.FromImage(bitmap)) 
				{
					g.CopyFromScreen(new Point(bounds.Left, bounds.Top), Point.Empty, bounds.Size);

					if(!cursorLocation.IsEmpty) g.DrawImage(Resources.Cursor, cursorLocation);

					string info;
					if(displayextrainfo && General.Editing.Mode != null) 
					{
						info = General.Map.FileTitle + " | " + General.Map.Options.CurrentName + " | ";

						if(General.Editing.Mode is ClassicMode) 
						{
							Vector2D pos = ((ClassicMode) General.Editing.Mode).MouseMapPos;

							if(pos.IsFinite()) 
							{
								info += "X:" + Math.Round(pos.x) + " Y:" + Math.Round(pos.y);
							} 
							else 
							{
								info += "X:" + Math.Round(General.Map.Renderer2D.TranslateX) + " Y:" + Math.Round(General.Map.Renderer2D.TranslateY);
							}
						} 
						else 
						{
							info += "X:" + Math.Round(General.Map.VisualCamera.Position.x) + " Y:" + Math.Round(General.Map.VisualCamera.Position.y) + " Z:" + Math.Round(General.Map.VisualCamera.Position.z);
						}

						info += " | " + revision;
					} 
					else 
					{
						info = revision;
					}

					Font font = new Font("Tahoma", 10);
					SizeF rect = g.MeasureString(info, font);
					float px = bounds.Width - rect.Width - 4;
					float py = 4;

					g.FillRectangle(Brushes.Black, px, py, rect.Width, rect.Height + 3);
					using(SolidBrush brush = new SolidBrush(Color.White))
					{
						g.DrawString(info, font, brush, px + 2, py + 2);
					}
				}

				try 
				{
					ImageCodecInfo jpegCodec = null;
					ImageCodecInfo[] codecs = ImageCodecInfo.GetImageDecoders();
					foreach(ImageCodecInfo codec in codecs) 
					{
						if(codec.FormatID == ImageFormat.Jpeg.Guid) 
						{
							jpegCodec = codec;
							break;
						}
					}

					EncoderParameter qualityParam = new EncoderParameter(Encoder.Quality, 90L);
					EncoderParameters encoderParams = new EncoderParameters(1);
					encoderParams.Param[0] = qualityParam;

					bitmap.Save(path, jpegCodec, encoderParams);
					DisplayStatus(StatusType.Info, "Screenshot saved to \"" + path + "\"");
				} 
				catch(ExternalException e) 
				{
					DisplayStatus(StatusType.Warning, "Failed to save screenshot...");
					General.ErrorLogger.Add(ErrorType.Error, "Failed to save screenshot: " + e.Message);
				}
			}
		}
		
		#endregion

		#region ================== Models and Lights mode (mxd)

		private void ChangeModelRenderingMode(object sender, EventArgs e)
		{
			General.Settings.GZDrawModelsMode = (ModelRenderMode)((ToolStripMenuItem)sender).Tag;

			switch(General.Settings.GZDrawModelsMode) 
			{
				case ModelRenderMode.NONE:
					General.MainWindow.DisplayStatus(StatusType.Action, "Models rendering mode: NONE");
					break;

				case ModelRenderMode.SELECTION:
					General.MainWindow.DisplayStatus(StatusType.Action, "Models rendering mode: SELECTION ONLY");
					break;

				case ModelRenderMode.ACTIVE_THINGS_FILTER:
					General.MainWindow.DisplayStatus(StatusType.Action, "Models rendering mode: ACTIVE THINGS FILTER ONLY");
					break;

				case ModelRenderMode.ALL:
					General.MainWindow.DisplayStatus(StatusType.Action, "Models rendering mode: ALL");
					break;
			}

			UpdateViewMenu();
			UpdateGZDoomPanel();
			RedrawDisplay();
		}

		private void ChangeLightRenderingMode(object sender, EventArgs e) 
		{
			General.Settings.GZDrawLightsMode = (LightRenderMode)((ToolStripMenuItem)sender).Tag;

			switch(General.Settings.GZDrawLightsMode) 
			{
				case LightRenderMode.NONE:
					General.MainWindow.DisplayStatus(StatusType.Action, "Dynamic lights rendering mode: NONE");
					break;

				case LightRenderMode.ALL:
					General.MainWindow.DisplayStatus(StatusType.Action, "Models rendering mode: ALL");
					break;

				case LightRenderMode.ALL_ANIMATED:
					General.MainWindow.DisplayStatus(StatusType.Action, "Models rendering mode: ANIMATED");
					break;
			}

			UpdateViewMenu();
			UpdateGZDoomPanel();
			RedrawDisplay();
		}


		#endregion

		#region ================== Info Panels

		[BeginAction("toggleinfopanel")]
		internal void ToggleInfoPanel()
		{
			if(IsInfoPanelExpanded)
			{
				panelinfo.Height = buttontoggleinfo.Height + buttontoggleinfo.Top;
				buttontoggleinfo.Image = Resources.InfoPanelExpand;
				if(linedefinfo.Visible) linedefinfo.Hide();
				if(vertexinfo.Visible) vertexinfo.Hide();
				if(sectorinfo.Visible) sectorinfo.Hide();
				if(thinginfo.Visible) thinginfo.Hide();
				modename.Visible = false;
#if DEBUG
				console.Visible = false;
#endif
				statistics.Visible = false;
				labelcollapsedinfo.Visible = true;
				itemtoggleinfo.Checked = false;
			}
			else
			{
				panelinfo.Height = heightpanel1.Height;
				buttontoggleinfo.Image = Resources.InfoPanelCollapse;
				labelcollapsedinfo.Visible = false;
				itemtoggleinfo.Checked = true;
				if(lastinfoobject is Vertex) ShowVertexInfo((Vertex)lastinfoobject);
				else if(lastinfoobject is Linedef) ShowLinedefInfo((Linedef)lastinfoobject, lastinfosidedef, lastinfopegging);
				else if(lastinfoobject is Sector) ShowSectorInfo((Sector)lastinfoobject);
				else if(lastinfoobject is Thing) ShowThingInfo((Thing)lastinfoobject);
				else HideInfo();
			}

			dockerspanel.Height = dockersspace.Height;
			FocusDisplay();
		}

		private void buttontoggleinfo_MouseUp(object sender, MouseEventArgs e)
		{
			dockerspanel.Height = dockersspace.Height;
			FocusDisplay();
		}
		
		internal void DisplayModeName(string name)
		{
			if(lastinfoobject == null) 
			{
				labelcollapsedinfo.Text = name;
				labelcollapsedinfo.Invalidate();
			}
			modename.Text = name;
			modename.Refresh();
		}
		
		public void HideInfo()
		{
			panelinfo.SuspendLayout();
			bool showModeName = ((General.Map != null) && IsInfoPanelExpanded);
			lastinfoobject = null;
			lastinfoversion = -1;
			lastinfosidedef = null;
			lastinfopegging = null;
			lastinfohighlightceiling = false;
			lastinfohighlightfloor = false;
			if(linedefinfo.Visible) linedefinfo.Hide();
			if(vertexinfo.Visible) vertexinfo.Hide();
			if(sectorinfo.Visible) sectorinfo.Hide();
			if(thinginfo.Visible) thinginfo.Hide();
			labelcollapsedinfo.Text = modename.Text;
			labelcollapsedinfo.Invalidate();
#if DEBUG
			console.Visible = true;
#else
			modename.Visible = showModeName;
#endif
			modename.Refresh();
			statistics.Visible = showModeName;

			General.Plugins.OnHighlightLost();
			panelinfo.ResumeLayout();
		}
		
		public void RefreshInfo()
		{
			lastinfoversion = -1;
			if(lastinfoobject is Vertex) ShowVertexInfo((Vertex)lastinfoobject);
			else if(lastinfoobject is Linedef) ShowLinedefInfo((Linedef)lastinfoobject, lastinfosidedef, lastinfopegging);
			else if(lastinfoobject is Sector) ShowSectorInfo((Sector)lastinfoobject);
			else if(lastinfoobject is Thing) ShowThingInfo((Thing)lastinfoobject);

			panelinfo.SuspendLayout();
			General.Plugins.OnHighlightRefreshed(lastinfoobject);
			panelinfo.ResumeLayout();
		}

		public void ShowHints(string hintsText) 
		{
			if(!string.IsNullOrEmpty(hintsText)) 
			{
				hintsPanel.SetHints(hintsText);
			} 
			else 
			{
				ClearHints();
			}
		}

		public void ClearHints() 
		{
			hintsPanel.ClearHints();
		}

		internal void AddHintsDocker() 
		{
			if(!dockerspanel.Contains(hintsDocker)) dockerspanel.Add(hintsDocker, false);
		}

		internal void RemoveHintsDocker() 
		{
			dockerspanel.Remove(hintsDocker);
		}

		public void ShowLinedefInfo(Linedef l) 
		{
			ShowLinedefInfo(l, null);
		}
		
		public void ShowLinedefInfo(Linedef l, Sidedef highlightside)
		{
			ShowLinedefInfo(l, highlightside, null);
		}

		public void ShowLinedefInfo(Linedef l, Sidedef highlightside, SRB2WallPegging? pegging)
		{
			if(l == null || l.IsDisposed)
			{
				HideInfo();
				return;
			}

			long currentversion = General.Map.ChangeVersion;
			var peggingflags = (pegging?.IsUnpegged(true) ?? false, pegging?.IsUnpegged(false) ?? false);
			if(object.ReferenceEquals(lastinfoobject, l) && object.ReferenceEquals(lastinfosidedef, highlightside)
				&& Nullable.Equals(lastinfopegging, pegging) && lastinfopeggingflags.Equals(peggingflags) && lastinfoversion == currentversion
				&& (!IsInfoPanelExpanded || linedefinfo.Visible)) return;

			panelinfo.SuspendLayout();
			lastinfoobject = l;
			lastinfoversion = currentversion;
			lastinfosidedef = highlightside;
			lastinfopegging = pegging;
			lastinfopeggingflags = peggingflags;
			lastinfohighlightceiling = false;
			lastinfohighlightfloor = false;
			modename.Visible = false;
#if DEBUG
			console.Visible = console.AlwaysOnTop;
#endif
			statistics.Visible = false;
			if(vertexinfo.Visible) vertexinfo.Hide();
			if(sectorinfo.Visible) sectorinfo.Hide();
			if(thinginfo.Visible) thinginfo.Hide();
			if(IsInfoPanelExpanded) linedefinfo.ShowInfo(l, highlightside, pegging);

			if(General.Map.Config.LinedefActions.ContainsKey(l.Action)) 
			{
				LinedefActionInfo act = General.Map.Config.LinedefActions[l.Action];
				labelcollapsedinfo.Text = act.ToString();
			} 
			else if(l.Action == 0)
			{
				labelcollapsedinfo.Text = l.Action + " - None";
			}
			else
			{
				labelcollapsedinfo.Text = l.Action + " - Unknown";
			}
			labelcollapsedinfo.Invalidate();

			General.Plugins.OnHighlightLinedef(l);
			panelinfo.ResumeLayout();
		}

		public void ShowVertexInfo(Vertex v) 
		{
			if(v.IsDisposed) 
			{
				HideInfo();
				return;
			}

			long currentversion = General.Map.ChangeVersion;
			if(object.ReferenceEquals(lastinfoobject, v) && lastinfoversion == currentversion
				&& (!IsInfoPanelExpanded || vertexinfo.Visible)) return;
			
			panelinfo.SuspendLayout();
			lastinfoobject = v;
			lastinfoversion = currentversion;
			lastinfosidedef = null;
			lastinfohighlightceiling = false;
			lastinfohighlightfloor = false;
			modename.Visible = false;
#if DEBUG
			console.Visible = console.AlwaysOnTop;
#endif
			statistics.Visible = false;
			if(linedefinfo.Visible) linedefinfo.Hide();
			if(sectorinfo.Visible) sectorinfo.Hide();
			if(thinginfo.Visible) thinginfo.Hide();
			if(IsInfoPanelExpanded) vertexinfo.ShowInfo(v);

			labelcollapsedinfo.Text = v.Position.x.ToString("0.##") + ", " + v.Position.y.ToString("0.##");
			labelcollapsedinfo.Invalidate();

			General.Plugins.OnHighlightVertex(v);
			panelinfo.ResumeLayout();
		}

		public void ShowSectorInfo(Sector s) 
		{
			ShowSectorInfo(s, false, false);
		}

		public void ShowSectorInfo(Sector s, bool highlightceiling, bool highlightfloor) 
		{
			if(s.IsDisposed) 
			{
				HideInfo();
				return;
			}

			long currentversion = General.Map.ChangeVersion;
			if(object.ReferenceEquals(lastinfoobject, s) && lastinfoversion == currentversion
				&& lastinfohighlightceiling == highlightceiling && lastinfohighlightfloor == highlightfloor
				&& (!IsInfoPanelExpanded || sectorinfo.Visible)) return;

			panelinfo.SuspendLayout();
			lastinfoobject = s;
			lastinfoversion = currentversion;
			lastinfosidedef = null;
			lastinfohighlightceiling = highlightceiling;
			lastinfohighlightfloor = highlightfloor;
			modename.Visible = false;
#if DEBUG
			console.Visible = console.AlwaysOnTop;
#endif
			statistics.Visible = false;
			if(linedefinfo.Visible) linedefinfo.Hide();
			if(vertexinfo.Visible) vertexinfo.Hide();
			if(thinginfo.Visible) thinginfo.Hide();
			if(IsInfoPanelExpanded) sectorinfo.ShowInfo(s, highlightceiling, highlightfloor);

			if(General.Map.Config.SectorEffects.ContainsKey(s.Effect))
				labelcollapsedinfo.Text = General.Map.Config.SectorEffects[s.Effect].ToString();
			else if(s.Effect == 0)
				labelcollapsedinfo.Text = s.Effect + " - Normal";
			else
				labelcollapsedinfo.Text = s.Effect + " - Unknown";

			labelcollapsedinfo.Invalidate();

			General.Plugins.OnHighlightSector(s);
			panelinfo.ResumeLayout();
		}

		public void ShowThingInfo(Thing t)
		{
			if(t.IsDisposed)
			{
				HideInfo();
				return;
			}

			long currentversion = General.Map.ChangeVersion;
			if(object.ReferenceEquals(lastinfoobject, t) && lastinfoversion == currentversion
				&& (!IsInfoPanelExpanded || thinginfo.Visible)) return;

			panelinfo.SuspendLayout();
			lastinfoobject = t;
			lastinfoversion = currentversion;
			lastinfosidedef = null;
			lastinfohighlightceiling = false;
			lastinfohighlightfloor = false;
			modename.Visible = false;
#if DEBUG
			console.Visible = console.AlwaysOnTop;
#endif
			statistics.Visible = false;
			if(linedefinfo.Visible) linedefinfo.Hide();
			if(vertexinfo.Visible) vertexinfo.Hide();
			if(sectorinfo.Visible) sectorinfo.Hide();
			if(IsInfoPanelExpanded) thinginfo.ShowInfo(t);

			ThingTypeInfo ti = General.Map.Data.GetThingInfo(t.Type);
			labelcollapsedinfo.Text = t.Type + " - " + ti.Title;
			labelcollapsedinfo.Invalidate();

			General.Plugins.OnHighlightThing(t);
			panelinfo.ResumeLayout();
		}

		#endregion

		#region ================== Dialogs

		public string BrowseTexture(IWin32Window owner, string initialvalue)
		{
			SuspendProcessing();
			#if MONO_WINFORMS
			BreakExclusiveMouseInput();
			ReleaseAllKeys();
			#endif
			try
			{
				return TextureBrowserForm.Browse(owner, initialvalue, false);
			}
			finally
			{
				#if MONO_WINFORMS
				ResumeExclusiveMouseInput();
				#endif
				ResumeProcessing();
			}
		}

		public string BrowseFlat(IWin32Window owner, string initialvalue)
		{
			SuspendProcessing();
			#if MONO_WINFORMS
			BreakExclusiveMouseInput();
			ReleaseAllKeys();
			#endif
			try
			{
				return TextureBrowserForm.Browse(owner, initialvalue, true);
			}
			finally
			{
				#if MONO_WINFORMS
				ResumeExclusiveMouseInput();
				#endif
				ResumeProcessing();
			}
		}
		
		public int BrowseLinedefActions(IWin32Window owner, int initialvalue)
		{
			return BrowseLinedefActions(owner, initialvalue, false);
		}

		public int BrowseLinedefActions(IWin32Window owner, int initialvalue, bool addanyaction)
		{
			SuspendProcessing();
			try
			{
				return ActionBrowserForm.BrowseAction(owner, initialvalue, addanyaction);
			}
			finally { ResumeProcessing(); }
		}

		public int BrowseSectorEffect(IWin32Window owner, int initialvalue)
		{
			return EffectBrowserForm.BrowseEffect(owner, initialvalue, false);
		}

		public int BrowseSectorEffect(IWin32Window owner, int initialvalue, bool addanyeffect)
		{
			return EffectBrowserForm.BrowseEffect(owner, initialvalue, addanyeffect);
		}

		public int BrowseThingType(IWin32Window owner, int initialvalue)
		{
			return ThingBrowserForm.BrowseThing(owner, initialvalue);
		}

		public DialogResult ShowEditVertices(ICollection<Vertex> vertices) 
		{
			return ShowEditVertices(vertices, true);
		}

		public DialogResult ShowEditVertices(ICollection<Vertex> vertices, bool allowPositionChange)
		{
			VertexEditForm f = null;
			SuspendProcessing();
			#if NO_WIN32
			BreakExclusiveMouseInput();
			#endif
			try
			{
				f = new VertexEditForm();
				f.Setup(vertices, allowPositionChange);
				f.OnValuesChanged += EditForm_OnValuesChanged;
				return ShowPropertyDialog(() => f.ShowDialog(this));
			}
			finally
			{
				if(f != null)
				{
					f.OnValuesChanged -= EditForm_OnValuesChanged;
					f.Dispose();
				}
				#if NO_WIN32
				ResumeExclusiveMouseInput();
				#endif
				ResumeProcessing();
			}
		}
		
		public DialogResult ShowEditLinedefs(ICollection<Linedef> lines)
		{
			return ShowEditLinedefs(lines, false, false);
		}
		
		public DialogResult ShowEditLinedefs(ICollection<Linedef> lines, bool selectfront, bool selectback)
		{
			return ShowEditLinedefs(lines, selectfront, selectback, null, null);
		}

		public DialogResult ShowEditLinedefs(ICollection<Linedef> lines, bool selectfront, bool selectback,
			string lowerPeggingHint, SRB2WallPegging? pegging)
		{
			ILinedefEditForm f = null;
			SuspendProcessing();
			#if NO_WIN32
			BreakExclusiveMouseInput();
			#endif
			try
			{
				f = GetLinedefEditForm(selectfront, selectback, lowerPeggingHint, pegging);
				f.Setup(lines, selectfront, selectback);
				f.OnValuesChanged += EditForm_OnValuesChanged;
				return ShowPropertyDialog(() => f.ShowDialog(this));
			}
			finally
			{
				if(f != null)
				{
					f.OnValuesChanged -= EditForm_OnValuesChanged;
					f.Dispose();
				}
				#if NO_WIN32
				ResumeExclusiveMouseInput();
				#endif
				ResumeProcessing();
			}
		}

		private DialogResult ShowPropertyDialog(Func<DialogResult> showDialog)
		{
			bool alreadyopen = editformopen;
			editformopen = true;
			try
			{
				if(!(General.Editing.Mode is VisualMode mode) || alreadyopen) return showDialog();

				using(Timer preview = new Timer { Interval = 50 })
				{
					long previous = Clock.CurrentTime;
					preview.Tick += (sender, args) =>
					{
						if(General.Map == null || !ReferenceEquals(General.Editing.Mode, mode)
							|| processingpausecount > 1) return;

						long now = Clock.CurrentTime;
						long elapsed = Math.Max(0, now - previous);
						previous = now;
						DrainPriorityUIActions(MAX_UI_ACTIONS_PER_MESSAGE);
						mode.OnPropertyPreview(elapsed);
						RedrawDisplay();
					};
					preview.Start();
					return showDialog();
				}
			}
			finally
			{
				editformopen = alreadyopen;
			}
		}

		private ILinedefEditForm GetLinedefEditForm(bool selectfront, bool selectback, string lowerPeggingHint,
			SRB2WallPegging? pegging)
		{
			if (General.Map.UDMF)
			{
				return new LinedefEditFormSRB2(selectfront, selectback, lowerPeggingHint, pegging);
			}
			else
			{
				return new LinedefEditForm();
			}
		}

		public DialogResult ShowEditSectors(ICollection<Sector> sectors)
		{
			ISectorEditForm f = null;
			SuspendProcessing();
			#if NO_WIN32
			BreakExclusiveMouseInput();
			#endif
			try
			{
				f = GetSectorEditForm();
				f.Setup(sectors);
				f.OnValuesChanged += EditForm_OnValuesChanged;
				return ShowPropertyDialog(() => f.ShowDialog(this));
			}
			finally
			{
				if(f != null)
				{
					f.OnValuesChanged -= EditForm_OnValuesChanged;
					f.Dispose();
				}
				#if NO_WIN32
				ResumeExclusiveMouseInput();
				#endif
				ResumeProcessing();
			}
		}

		private ISectorEditForm GetSectorEditForm()
		{
			if (General.Map.UDMF)
			{
				return new SectorEditFormSRB2();
			}
			else
			{
				return new SectorEditForm();
			}
		}

		public DialogResult ShowEditThings(ICollection<Thing> things)
		{
			IThingEditForm f = null;
			SuspendProcessing();
			#if NO_WIN32
			BreakExclusiveMouseInput();
			#endif
			try
			{
				f = GetThingEditForm();
				f.Setup(things);
				f.OnValuesChanged += EditForm_OnValuesChanged;
				return ShowPropertyDialog(() => f.ShowDialog(this));
			}
			finally
			{
				if(f != null)
				{
					f.OnValuesChanged -= EditForm_OnValuesChanged;
					f.Dispose();
				}
				#if NO_WIN32
				ResumeExclusiveMouseInput();
				#endif
				ResumeProcessing();
			}
		}

		private IThingEditForm GetThingEditForm()
		{
			if (General.Map.UDMF)
			{
				return new ThingEditFormSRB2();
			}
			else
			{
				return new ThingEditForm();
			}
		}

		private void EditForm_OnValuesChanged(object sender, EventArgs e) 
		{
			if(OnEditFormValuesChanged != null) 
			{
				OnEditFormValuesChanged(sender, e);
			} 
			else 
			{
				General.Map.Map.Update();
				RedrawDisplay();
			}
		}

        #endregion

        #region ================== Threadsafe updates

        object syncobject = new object();
        List<System.Action> queuedActions = new List<System.Action>();
		List<System.Action> queuedPriorityActions = new List<System.Action>();
		private const int MAX_UI_ACTIONS_PER_MESSAGE = 8;
		private readonly HashSet<long> pendingloadedflatnames = new HashSet<long>();
		private bool processingqueueduiactions;

        internal void ProcessQueuedUIActions()
        {
            List<System.Action> queue;
			bool hasmore;
            lock (syncobject)
            {
				queue = new List<System.Action>(MAX_UI_ACTIONS_PER_MESSAGE);
				int prioritycount = Math.Min(MAX_UI_ACTIONS_PER_MESSAGE, queuedPriorityActions.Count);
				if(prioritycount > 0)
				{
					queue.AddRange(queuedPriorityActions.GetRange(0, prioritycount));
					queuedPriorityActions.RemoveRange(0, prioritycount);
				}

				int normalcount = Math.Min(MAX_UI_ACTIONS_PER_MESSAGE - queue.Count, queuedActions.Count);
				if(normalcount > 0)
				{
					queue.AddRange(queuedActions.GetRange(0, normalcount));
					queuedActions.RemoveRange(0, normalcount);
				}

				hasmore = (queuedPriorityActions.Count > 0 || queuedActions.Count > 0);
            }

			processingqueueduiactions = true;
			try
			{
				foreach(System.Action action in queue) action();
			}
			finally
			{
				processingqueueduiactions = false;
			}

			ProcessPendingImageUpdates();

			if(hasmore) General.InvokeUIActions(this);
        }

		internal void ProcessPriorityUIActions()
		{
			DrainPriorityUIActions(int.MaxValue);
		}

		private void DrainPriorityUIActions(int maximum)
		{
			if(InvokeRequired) return;

			List<System.Action> queue;
			lock(syncobject)
			{
				int count = Math.Min(maximum, queuedPriorityActions.Count);
				if(count == 0) return;
				queue = queuedPriorityActions.GetRange(0, count);
				queuedPriorityActions.RemoveRange(0, count);
			}

			processingqueueduiactions = true;
			try
			{
				foreach(System.Action action in queue) action();
			}
			finally
			{
				processingqueueduiactions = false;
			}

			ProcessPendingImageUpdates();
		}

		public void RunOnUIThread(System.Action action)
		{
			RunOnUIThread(action, false);
		}

		internal void PrioritizeQueuedUIAction(System.Action action)
		{
			lock(syncobject)
			{
				if(queuedActions.Remove(action)) queuedPriorityActions.Add(action);
			}
		}

		internal void RunOnUIThread(System.Action action, bool priority)
        {
            if (!InvokeRequired)
            {
                action();
            }
            else
            {
                bool notify;
                lock (syncobject)
                {
					notify = (queuedPriorityActions.Count == 0 && queuedActions.Count == 0);
					if(priority) queuedPriorityActions.Add(action);
					else queuedActions.Add(action);
                }

                if (notify)
                    General.InvokeUIActions(this);
            }
        }

        public void UpdateStatus()
        {
            RunOnUIThread(() =>
            {
                DisplayStatus(status);
            });
        }

        public void ImageDataLoaded(string imagename)
        {
            RunOnUIThread(() =>
            {
                if ((General.Map != null) && (General.Map.Data != null))
                {
                    ImageData img = General.Map.Data.GetTextureImage(imagename);
                    if(img is UnknownImage) img = General.Map.Data.GetFlatImage(imagename);
                    ImageDataLoaded(img);
                }
            });
        }

        public void SpriteDataLoaded(string spritename)
        {
            RunOnUIThread(() =>
            {
                if ((General.Map != null) && (General.Map.Data != null))
                {
                    ImageData img = General.Map.Data.GetSpriteImage(spritename);
                    if (img != null && img.UsedInMap && !img.IsDisposed)
                    {
                        DelayedRedraw();
                    }
                }
            });
        }

        #endregion

        #region ================== Message Pump

		private const int WM_SETTINGCHANGE = 0x001a;
		private const int WM_SYSCOLORCHANGE = 0x0015;
		private const int WM_THEMECHANGED = 0x031a;
		private bool appearanceRefreshPending;
		private bool appearanceSavePending;

		private void QueueAppearanceRefresh(bool saveSettings = false)
		{
			if(!IsHandleCreated || Disposing || General.Settings == null || General.IsBatchMapCheck) return;
			appearanceSavePending |= saveSettings;
			if(appearanceRefreshPending) return;
			appearanceRefreshPending = true;
			BeginInvoke(new MethodInvoker(() =>
			{
				appearanceRefreshPending = false;
				EditorAppearance.Refresh();
				if(!appearanceSavePending) return;
				appearanceSavePending = false;
				if(General.Map != null && (ContainsFocus || ActiveForm == this))
				{
					ReleaseAllKeys();
					ActiveControl = display;
					FocusDisplay();
				}
				General.SaveSettings();
			}));
		}

        protected override void WndProc(ref Message m)
		{
			switch(m.Msg)
			{
				case General.WM_UIACTION:
					ProcessQueuedUIActions();
					break;

				case WM_SETTINGCHANGE:
				case WM_SYSCOLORCHANGE:
				case WM_THEMECHANGED:
					base.WndProc(ref m);
					QueueAppearanceRefresh();
					break;

				case WM_PROCESSFRAME:
					try
					{
						if((processframetimerid != 0 || processor.Enabled) && processingcount > 0 && processingpausecount == 0)
							ProcessFrame();
					}
					finally
					{
						System.Threading.Interlocked.Exchange(ref processframemessagepending, 0);
					}
					break;

                case General.WM_SYSCOMMAND:
					if(m.WParam.ToInt32() != General.SC_KEYMENU)
					{
						base.WndProc(ref m);
					}
					break;

				case General.WM_MOUSEHWHEEL:
                    int delta = unchecked((short)(m.WParam.ToInt64() >> 16));
                    OnMouseHWheel(delta);
					m.Result = new IntPtr(delta);
					break;

				default:
					base.WndProc(ref m);
					break;
			}
		}

		private delegate void SetWarningsCountCallback(int count, bool blink);
		internal void SetWarningsCount(int count, bool blink) 
		{
            RunOnUIThread(() =>
            {
                if (count > 0)
                {
                    if (blink && !blinkTimer.Enabled) blinkTimer.Start();
                    warnsLabel.Image = Resources.Warning;
                }
                else
                {
                    blinkTimer.Stop();
                    warnsLabel.Image = Resources.WarningOff;
                    warnsLabel.BackColor = SystemColors.Control;
                }

                warnsLabel.Text = count.ToString();
            });
		}

		private void Blink() 
		{
			warnsLabel.BackColor = (warnsLabel.BackColor == Color.Red ? SystemColors.Control : Color.Red);
		}

		private void warnsLabel_Click(object sender, EventArgs e) 
		{
			ShowErrors();
		}

		private void blinkTimer_Elapsed(object sender, System.Timers.ElapsedEventArgs e) 
		{
			if(!blinkTimer.Enabled) return;
			try 
			{
                RunOnUIThread(() =>
                {
                    Blink();
                });
			} catch(ObjectDisposedException) { }
		}
		
		#endregion
		
		#region ================== Processing
		
		internal void ImageDataLoaded(ImageData img)
		{
			if(img == null || img.IsDisposed || General.Map == null || General.Map.Data == null
				|| !General.Map.Map.IsSafeToAccess) return;

			General.Map.Data.NotifyImageLoadCompleted();

			if(linedefinfo.Visible) linedefinfo.ImageLoaded(img);
			if(sectorinfo.Visible) sectorinfo.ImageLoaded(img);

			bool isflat = object.ReferenceEquals(General.Map.Data.GetFlatImage(img.LongName), img);
			if(img.UsedInMap && isflat)
			{
				long imgshorthash = General.Map.Data.GetShortLongFlatName(img.LongName);
				pendingloadedflatnames.Add(img.LongName);
				pendingloadedflatnames.Add(imgshorthash);

				if(!processingqueueduiactions) ProcessPendingImageUpdates();
			}
		}

		private void ProcessPendingImageUpdates()
		{
			if(pendingloadedflatnames.Count == 0) return;
			if(General.Map == null || General.Map.Data == null || !General.Map.Map.IsSafeToAccess)
			{
				pendingloadedflatnames.Clear();
				return;
			}

			bool updated = false;

			foreach(Sector s in General.Map.Map.Sectors)
			{
				if(pendingloadedflatnames.Contains(s.LongFloorTexture))
				{
					s.UpdateFloorSurface();
					updated = true;
				}

				if(pendingloadedflatnames.Contains(s.LongCeilTexture))
				{
					s.UpdateCeilingSurface();
					updated = true;
				}
			}

			pendingloadedflatnames.Clear();
			if(updated) DelayedRedraw();
		}

		public void EnableProcessing()
		{
			processingcount++;

			if(!IsProcessingTimerRunning && (processingpausecount == 0))
			{
				StartProcessingTimer();
				lastupdatetime = Clock.CurrentTime;
				nextprocessframetick = 0;
			}
		}

		public void DisableProcessing()
		{
			processingcount--;
			if(processingcount < 0) processingcount = 0;
			
			if(IsProcessingTimerRunning && (processingcount == 0))
			{
				StopProcessingTimer();
			}
		}
		internal void StopProcessing()
		{
			processingcount = 0;
			processingpausecount = 0;
			StopProcessingTimer();
			nextprocessframetick = 0;
		}

		private void SuspendProcessing()
		{
			processingpausecount++;
			StopProcessingTimer();
		}

		private void ResumeProcessing()
		{
			if(processingpausecount > 0) processingpausecount--;

			if((processingpausecount == 0) && (processingcount > 0) && !IsProcessingTimerRunning)
			{
				StartProcessingTimer();
				lastupdatetime = Clock.CurrentTime;
				nextprocessframetick = 0;
			}
		}

		private bool IsProcessingTimerRunning
		{
			get { return processor.Enabled || processframetimerid != 0; }
		}

		private void StartProcessingTimer()
		{
			StartHighResolutionTimer();
			if(Environment.OSVersion.Platform == PlatformID.Win32NT)
			{
				if(processframetimerid == 0)
				{
					if(processframetimercallback == null) processframetimercallback = MultimediaProcessFrame;
					processframetimerid = timeSetEvent(1, 1, processframetimercallback, UIntPtr.Zero,
						TIME_PERIODIC | TIME_KILL_SYNCHRONOUS);
					if(processframetimerid == 0) processor.Enabled = true;
				}
			}
			else
			{
				processor.Enabled = true;
			}
		}

		private void StopProcessingTimer()
		{
			processor.Enabled = false;
			uint timerid = processframetimerid;
			processframetimerid = 0;
			if(timerid != 0) timeKillEvent(timerid);
			System.Threading.Interlocked.Exchange(ref processframemessagepending, 0);
			StopHighResolutionTimer();
		}

		private void MultimediaProcessFrame(uint timerid, uint message, UIntPtr user, UIntPtr param1, UIntPtr param2)
		{
			QueueProcessFrame();
		}

		private void QueueProcessFrame()
		{
			if(processframetimerid == 0) return;
			if(System.Threading.Interlocked.CompareExchange(ref processframemessagepending, 1, 0) != 0) return;
			if(!PostMessage(windowptr, WM_PROCESSFRAME, IntPtr.Zero, IntPtr.Zero))
				System.Threading.Interlocked.Exchange(ref processframemessagepending, 0);
		}

		private void StartHighResolutionTimer()
		{
			if(highresolutiontimeractive || Environment.OSVersion.Platform != PlatformID.Win32NT) return;
			highresolutiontimeractive = (timeBeginPeriod(1) == 0);
		}

		private void StopHighResolutionTimer()
		{
			if(!highresolutiontimeractive) return;
			timeEndPeriod(1);
			highresolutiontimeractive = false;
		}

		internal void ApplyVisualFrameRateSettings()
		{
			nextprocessframetick = 0;
		}

		internal void ResetClock()
		{
			General.AutoSaver.BeforeClockReset();

			Clock.Reset();
			lastupdatetime = 0;
			
			if(General.Editing.Mode != null)
				General.Editing.Mode.OnClockReset();
		}
		
		private void processor_Tick(object sender, EventArgs e)
		{
			ProcessFrame();
		}

		private void ProcessFrame()
		{
			long tick = Stopwatch.GetTimestamp();
			int fpslimit = (General.Settings != null ? General.Settings.VisualModeFPSLimit : 165);
			if(fpslimit > 0)
			{
				long frameticks = Math.Max(1L, Stopwatch.Frequency / fpslimit);
				if(nextprocessframetick == 0) nextprocessframetick = tick;
				if(tick < nextprocessframetick) return;

				if((tick - nextprocessframetick) > (frameticks * 4L))
				{
					nextprocessframetick = tick + frameticks;
				}
				else
				{
					do { nextprocessframetick += frameticks; }
					while(nextprocessframetick <= tick);
				}
			}
			else
			{
				nextprocessframetick = tick;
			}

			long curtime = Clock.CurrentTime;
			long deltatime = curtime - lastupdatetime;
			lastupdatetime = curtime;
			
			if((General.Map != null) && (General.Editing.Mode != null))
			{
				MouseInput currentmouseinput = mouseinput;
				EditMode currentmode = General.Editing.Mode;
				if(currentmouseinput != null)
				{
					Vector2D deltamouse = currentmouseinput.Process();

					if(windowactive && ReferenceEquals(currentmouseinput, mouseinput)
						&& General.Map != null && ReferenceEquals(currentmode, General.Editing.Mode))
					{
						General.Plugins.OnEditMouseInput(deltamouse);
						currentmode.OnMouseInput(deltamouse);
					}
				}

				if(General.Editing.Mode is VisualMode) DrainPriorityUIActions(MAX_UI_ACTIONS_PER_MESSAGE);

				if(General.Map != null && General.Editing.Mode != null)
					General.Editing.Mode.OnProcess(deltatime);
			}
		}

		#endregion

		#region ================== Dockers
		
		public void AddDocker(Docker d)
		{
			if(dockerspanel.Contains(d)) return;
			
			Plugin plugin = General.Plugins.FindPluginByAssembly(Assembly.GetCallingAssembly());
			d.MakeFullName(plugin.Name.ToLowerInvariant());

			dockerspanel.Add(d, false);
		}

		public void AddDocker(Docker d, bool notify)
		{
			if(dockerspanel.Contains(d)) return;

			Plugin plugin = General.Plugins.FindPluginByAssembly(Assembly.GetCallingAssembly());
			d.MakeFullName(plugin.Name.ToLowerInvariant());
			
			dockerspanel.Add(d, notify);
		}
		
		public bool RemoveDocker(Docker d)
		{
			if(!dockerspanel.Contains(d)) return true;
			
			
			ReleaseAllKeys();
			
			return dockerspanel.Remove(d);
		}
		
		public bool SelectDocker(Docker d)
		{
			if(!dockerspanel.Contains(d)) return false;
			
			Plugin plugin = General.Plugins.FindPluginByAssembly(Assembly.GetCallingAssembly());
			d.MakeFullName(plugin.Name.ToLowerInvariant());
			
			ReleaseAllKeys();
			
			return dockerspanel.SelectDocker(d);
		}
		
		public void SelectPreviousDocker()
		{
			ReleaseAllKeys();
			
			dockerspanel.SelectPrevious();
		}
		
		private void dockerspanel_MouseContainerEnter(object sender, EventArgs e)
		{
			if(General.Settings.CollapseDockers)
				dockerscollapser.Start();
			
			dockerspanel.Expand();
		}
		
		private void dockerscollapser_Tick(object sender, EventArgs e)
		{
			if(!General.Settings.CollapseDockers || !dockerspanel.Visible)
			{
				dockerscollapser.Stop();
				return;
			}
			if(!dockerspanel.IsFocused && !dockerspanel.Bounds.Contains(PointToClient(Cursor.Position)))
			{
				dockerspanel.Collapse();
				RefreshDockersLayout();
				dockerscollapser.Stop();
			}
		}
		
		private void dockerspanel_UserResize(object sender, EventArgs e)
		{
			General.Settings.DockersWidth = dockerspanel.Width;

			if(!General.Settings.CollapseDockers)
			{
				dockersspace.Width = dockerspanel.Width;
				dockerspanel.Left = dockersspace.Left;
			}
		}
		
		#endregion

		#region ================== Graphics (mxd)

		public SizeF MeasureString(string text, Font font)
		{
			SizeF length;

			lock(graphics)
			{
				length = graphics.MeasureString(text, font);
			}

			return length;
		}

		public SizeF MeasureString(string text, Font font, int width, StringFormat format)
		{
			SizeF length;

			lock (graphics)
			{

				length = graphics.MeasureString(text, font, width, format);
			}

			return length;
		}

		#endregion
	}
}
