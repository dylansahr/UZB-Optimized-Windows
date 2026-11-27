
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
using System.Text;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Actions;
using CodeImp.DoomBuilder.Compilers;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Data.Scripting;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.GZBuilder.Data;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.VisualModes;
using CodeImp.DoomBuilder.Windows;
using CodeImp.DoomBuilder.ZDoom.Scripting;


#endregion

namespace CodeImp.DoomBuilder 
{
	public sealed class MapManager : IDisposable
	{
		#region ================== Constants

		internal const string TEMP_MAP_HEADER = "TEMPMAP";
		internal const string BUILD_MAP_HEADER = "MAP01";
		public const string CONFIG_MAP_HEADER = "~MAP";
		public const string CONFIG_MAP_NAME_FORMAT_EPISODE = "ExMy";
		public const string CONFIG_MAP_NAME_FORMAT_NO_EPISODE = "MAPxy";
		private const int REPLACE_TARGET_MAP = -1;

		#endregion

		#region ================== Variables

		private bool changed;
		private bool scriptschanged;
		private bool maploading;
		private long changeversion;

		private string filetitle;
		private string filepathname;
		private MapPackageSession packagesession;
		private string temppath;
		private string origmapconfigname;

		private MapSet map;
		private MapSetIO io;
		private MapOptions options;
		private ConfigurationInfo configinfo;
		private GameConfiguration config;
		private DataManager data;
		private RenderDevice graphics;
		private Renderer2D renderer2d;
		private Renderer3D renderer3d;
		private WADReader tempwadreader;
		private GridSetup grid;
		private UndoManager undoredo;
		private CopyPasteManager copypaste;
		private Launcher launcher;
		private ThingsFilter thingsfilter;
		private ScriptEditorForm scriptwindow;
		private List<CompilerError> errors;
		private VisualCamera visualcamera;
		private VisualBlockMap cachedvisualblockmap;
		private long cachedvisualblockmapversion = -1;
		private List<Line3D> cachedeventlines;
		private long cachedeventlinesversion = -1;
		private ICollection<Thing> cachedeventlinesvisiblethings;
		private Vector2D[] nodebuildervertexorder;
		private long nodebuildervertexorderversion = -1;

		private Dictionary<string, ScriptItem> namedscripts;
		private Dictionary<int, ScriptItem> numberedscripts;

		private bool isdisposed;

		#endregion

		#region ================== Properties

		public string FilePathName { get { return packagesession == null ? filepathname : packagesession.PackagePath; } }
		public string FileTitle { get { return packagesession == null ? filetitle : Path.GetFileName(packagesession.PackagePath) + " [" + packagesession.ArchiveEntry + "]"; } internal set { filetitle = value; } }
		internal string WorkingFilePathName { get { return filepathname; } }
		internal bool IsPackageMap { get { return packagesession != null; } }
		internal string SettingsFilePath { get { return packagesession != null ? packagesession.SettingsPath : string.IsNullOrEmpty(filepathname) ? null : Path.ChangeExtension(filepathname, ".dbs"); } }
		public string TempPath { get { return temppath; } }
		public MapOptions Options { get { return options; } }
		public MapSet Map { get { return map; } }
		public DataManager Data { get { return data; } }
		public bool IsChanged { get { return changed | CheckScriptChanged(); } set { if(value) changeversion++; changed |= value; if(!maploading) General.MainWindow.UpdateMapChangedStatus(); } }
		public long ChangeVersion { get { return changeversion; } }
		public bool IsDisposed { get { return isdisposed; } }
		internal RenderDevice Graphics { get { return graphics; } }
		public IRenderer2D Renderer2D { get { return renderer2d; } }
		public IRenderer3D Renderer3D { get { return renderer3d; } }
		internal Renderer2D CRenderer2D { get { return renderer2d; } }
		internal Renderer3D CRenderer3D { get { return renderer3d; } }
		public GameConfiguration Config { get { return config; } }
		public ConfigurationInfo ConfigSettings { get { return configinfo; } }
		public GridSetup Grid { get { return grid; } }
		public UndoManager UndoRedo { get { return undoredo; } }
		internal CopyPasteManager CopyPaste { get { return copypaste; } }
		public IMapSetIO FormatInterface { get { return io; } }
		internal Launcher Launcher { get { return launcher; } }
		public ThingsFilter ThingsFilter { get { return thingsfilter; } }
		internal List<CompilerError> Errors { get { return errors; } }
		internal ScriptEditorForm ScriptEditor { get { return scriptwindow; } }
		public VisualCamera VisualCamera { get { return visualcamera; } set { visualcamera = value; } }
		public bool IsScriptsWindowOpen { get { return (scriptwindow != null) && !scriptwindow.IsDisposed; } }
		internal WADReader TemporaryMapFile { get { return tempwadreader; } }
		public bool HasNodebuilderVertexOrder(int vertexcount)
		{
			return nodebuildervertexorder != null && nodebuildervertexorder.Length == vertexcount
				&& nodebuildervertexorderversion == changeversion;
		}
		public Vector2D[] GetNodebuilderVertexOrder(int vertexcount)
		{
			if(!HasNodebuilderVertexOrder(vertexcount)) return null;
			return (Vector2D[])nodebuildervertexorder.Clone();
		}

		public bool UDMF { get { return config.UDMF; } }
		public bool HEXEN { get { return config.HEXEN; } }
		public bool DOOM { get { return config.DOOM; } }

		internal VisualBlockMap AcquireVisualBlockMap(out bool iscurrent)
		{
			if(cachedvisualblockmap != null && cachedvisualblockmapversion == changeversion)
			{
				VisualBlockMap result = cachedvisualblockmap;
				cachedvisualblockmap = null;
				iscurrent = true;
				return result;
			}

			if(cachedvisualblockmap != null) cachedvisualblockmap.Dispose();
			cachedvisualblockmap = null;
			iscurrent = false;
			return new VisualBlockMap();
		}

		internal void ReleaseVisualBlockMap(VisualBlockMap visualblockmap, bool iscurrent)
		{
			if(visualblockmap == null) return;

			if(!iscurrent || isdisposed || map == null)
			{
				visualblockmap.Dispose();
				return;
			}

			if(cachedvisualblockmap != null) cachedvisualblockmap.Dispose();
			cachedvisualblockmap = visualblockmap;
			cachedvisualblockmapversion = changeversion;
		}

		public List<Line3D> GetVisualEventLines(VisualBlockMap visualblockmap)
		{
			ICollection<Thing> visiblethings = thingsfilter.VisibleThings;
			if(cachedeventlines == null || cachedeventlinesversion != changeversion
				|| !ReferenceEquals(cachedeventlinesvisiblethings, visiblethings))
			{
				cachedeventlines = LinksCollector.GetHelperShapes(visiblethings, visualblockmap);
				cachedeventlinesversion = changeversion;
				cachedeventlinesvisiblethings = visiblethings;
			}

			return cachedeventlines;
		}

		internal Dictionary<string, ScriptItem> NamedScripts { get { return namedscripts; } }
		internal Dictionary<int, ScriptItem> NumberedScripts { get { return numberedscripts; } }

		public ViewMode ViewMode { get { return renderer2d.ViewMode; } }

		#endregion

		#region ================== Constructor / Disposer

		internal MapManager() 
		{
			GC.SuppressFinalize(this);

			temppath = General.MakeTempDirname();
			Directory.CreateDirectory(temppath);
			General.WriteLogLine("Temporary directory:  " + temppath);

			grid = new GridSetup();
			undoredo = new UndoManager();
			copypaste = new CopyPasteManager();
			launcher = new Launcher(this);
			thingsfilter = new NullThingsFilter();
			errors = new List<CompilerError>();

			numberedscripts = new Dictionary<int, ScriptItem>();
			namedscripts = new Dictionary<string, ScriptItem>(StringComparer.OrdinalIgnoreCase);
		}

		public void Dispose()
		{
			if(!isdisposed) 
			{
				if(!General.IsBatchMapCheck)
				{
					General.Plugins.OnMapCloseBegin();
					General.AutoSaver.StopTimer();
					General.MainWindow.StopProcessing();
					CloseScriptEditor(false);
					General.Editing.ChangeMode((EditMode)null);
					General.Actions.UnbindMethods(this);
				}

				maploading = true;
				if(cachedvisualblockmap != null)
				{
					cachedvisualblockmap.Dispose();
					cachedvisualblockmap = null;
				}
				cachedeventlines = null;
				cachedeventlinesvisiblethings = null;
				if(grid != null) grid.Dispose();
				if(launcher != null) launcher.Dispose();
				if(copypaste != null) copypaste.Dispose();
				if(undoredo != null) undoredo.Dispose();
				General.WriteLogLine("Unloading data resources...");
				if(data != null) data.Dispose();
				if(packagesession != null) { packagesession.Dispose(); packagesession = null; }
				General.WriteLogLine("Closing temporary file...");
				if(tempwadreader != null) tempwadreader.Dispose();
				General.WriteLogLine("Unloading map data...");
				if(map != null) map.Dispose();
				General.WriteLogLine("Stopping graphics device...");
				if(renderer2d != null) renderer2d.Dispose();
				if(renderer3d != null) renderer3d.Dispose();
				if(graphics != null) graphics.Dispose();
				visualcamera = null;
				grid = null;
				launcher = null;
				copypaste = null;
				undoredo = null;
				data = null;
				tempwadreader = null;
				map = null;
				renderer2d = null;
				renderer3d = null;
				graphics = null;

				General.WriteLogLine("Removing temporary directory...");
				try
				{
					Directory.Delete(temppath, true);
				}
				catch(IOException)
				{
					GC.Collect(1, GCCollectionMode.Optimized, true);
					GC.WaitForPendingFinalizers();
					try { Directory.Delete(temppath, true); }
					catch(Exception e)
					{
						General.WriteLogLine(e.GetType().Name + ": " + e.Message);
						General.WriteLogLine("Failed to remove temporary directory!");
					}
				}
				catch(Exception e)
				{
					General.WriteLogLine(e.GetType().Name + ": " + e.Message);
					General.WriteLogLine("Failed to remove temporary directory!");
				}

				if(!General.IsBatchMapCheck) General.Plugins.OnMapCloseEnd();

				isdisposed = true;
			}
		}

		#endregion

		#region ================== New / Open

		internal bool InitializeNewMap(MapOptions options) 
		{
#if DEBUG
			DebugConsole.Clear();
#endif
			
			this.filetitle = options.CurrentName + ".wad";
			this.filepathname = string.Empty;
			this.maploading = true;
			this.changed = false;
			this.options = options;

			General.WriteLogLine("Creating new map \"" + options.CurrentName + "\" with configuration \"" + options.ConfigFile + "\"");

			General.WriteLogLine("Initializing graphics device...");
			graphics = new RenderDevice(General.MainWindow.Display);

			renderer2d = new Renderer2D(graphics);
			renderer3d = new Renderer3D(graphics);

			General.WriteLogLine("Loading game configuration...");
			configinfo = General.GetConfigurationInfo(options.ConfigFile);
			config = new GameConfiguration(configinfo.Configuration);
			origmapconfigname = configinfo.Filename;
			configinfo.ApplyDefaults(config);
			General.Editing.UpdateCurrentEditModes();

			if(string.IsNullOrEmpty(configinfo.DefaultScriptCompiler))
			{
				foreach(MapLumpInfo info in config.MapLumps.Values)
				{
					if(info.ScriptBuild)
					{
						General.ErrorLogger.Add(ErrorType.Error, "\"DefaultScriptCompiler\" property is not set in \"" + configinfo + "\" game configuration. The editor may fail to compile ACC scripts.");
						break;
					}
				}
			}

			map = new MapSet();

			DataLocation templocation = new DataLocation(DataLocation.RESOURCE_WAD, General.MakeTempFilename(temppath), false, false, false, null);
			General.WriteLogLine("Creating temporary file: " + templocation.location);
#if DEBUG
			tempwadreader = new WADReader(templocation, General.Map.Config, false, true);
#else
			try { tempwadreader = new WADReader(templocation, General.Map.Config, false, true); }
			catch(Exception e)
			{
				General.ShowErrorMessage("Error while creating a temporary wad file:\n" + e.GetType().Name + ": " + e.Message, MessageBoxButtons.OK);
				return false;
			}
#endif

			General.WriteLogLine("Initializing map format interface " + config.FormatInterface + "...");
			io = MapSetIO.Create(config.FormatInterface, tempwadreader.WadFile, this);

			General.WriteLogLine("Creating map data structures...");
			tempwadreader.WadFile.Insert(TEMP_MAP_HEADER, 0, 0);
			io.Write(map, TEMP_MAP_HEADER, 1);
			CreateRequiredLumps(tempwadreader.WadFile, TEMP_MAP_HEADER);

			General.WriteLogLine("Loading data resources...");
			data = new DataManager();
			data.Load(configinfo.Resources, options.Resources);

			options.ApplyGridSettings();
			map.UpdateConfiguration();
			map.Update();
			thingsfilter.Update();

			namedscripts = new Dictionary<string, ScriptItem>(StringComparer.OrdinalIgnoreCase);
			numberedscripts = new Dictionary<int, ScriptItem>();

			General.Actions.BindMethods(this);

			this.visualcamera = new VisualCamera();
			General.Editing.ChangeMode(configinfo.StartMode);
			ClassicMode cmode = (General.Editing.Mode as ClassicMode);
			if(cmode != null) cmode.SetZoom(0.5f);
			renderer2d.SetViewMode((ViewMode)General.Settings.DefaultViewMode);
			General.Settings.SetDefaultThingFlags(config.DefaultThingFlags);

			General.AutoSaver.InitializeTimer();

			this.changed = false;
			this.maploading = false;
			General.WriteLogLine("Map creation done");
			General.MainWindow.UpdateMapChangedStatus();
			return true;
		}

		internal bool InitializeOpenMap(string filepathname, MapOptions options)
		{
			return InitializeSavedMap(filepathname, options, false);
		}

		internal bool InitializeAnalysisMap(string filepathname, MapOptions options)
		{
			return InitializeSavedMap(filepathname, options, true);
		}

		private bool InitializeSavedMap(string filepathname, MapOptions options, bool analysisOnly)
		{
			Stopwatch maploadwatch = Stopwatch.StartNew();
			WAD mapwad;
			if(MapPackageSession.IsPackage(filepathname))
			{
				try
				{
					packagesession = new MapPackageSession(filepathname, options.PackageEntry, temppath);
					packagesession.IncludeResources(options);
					filepathname = packagesession.WadPath;
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
				{
					General.ShowErrorMessage("Could not open the PK3 map: " + ex.Message, MessageBoxButtons.OK);
					return false;
				}
			}

#if DEBUG
			DebugConsole.Clear();
#endif

			this.filetitle = Path.GetFileName(filepathname);
			this.filepathname = filepathname;
			this.changed = false;
			this.maploading = true;
			this.options = options;

			General.WriteLogLine("Opening map \"" + options.CurrentName + "\" with configuration \"" + options.ConfigFile + "\"");
			if(!analysisOnly)
			{
				General.MainWindow.DisplayLoadingProgress("Opening map and graphics...");
				General.WriteLogLine("Initializing graphics device...");
				graphics = new RenderDevice(General.MainWindow.Display);
				renderer2d = new Renderer2D(graphics);
				renderer3d = new Renderer3D(graphics);
			}

			General.WriteLogLine("Loading game configuration...");
			configinfo = General.GetConfigurationInfo(options.ConfigFile);
			config = new GameConfiguration(configinfo.Configuration);
			origmapconfigname = configinfo.Filename;
			configinfo.ApplyDefaults(config);
			if(!analysisOnly) General.Editing.UpdateCurrentEditModes();

			General.MainWindow.DisplayLoadingProgress("Reading map geometry...");
			map = new MapSet();

			DataLocation templocation = new DataLocation(DataLocation.RESOURCE_WAD, General.MakeTempFilename(temppath), false, false, false, null);
			General.WriteLogLine("Creating temporary file: " + templocation.location);
#if DEBUG
			tempwadreader = new WADReader(templocation, General.Map.Config, false, true);
#else
			try { tempwadreader = new WADReader(templocation, General.Map.Config, false, true); } catch(Exception e) 
			{
				General.ShowErrorMessage("Error while creating a temporary wad file:\n" + e.GetType().Name + ": " + e.Message, MessageBoxButtons.OK);
				return false;
			}
#endif

			General.WriteLogLine("Opening source file: " + filepathname);
#if DEBUG
			mapwad = new WAD(filepathname, true);
#else
			try { mapwad = new WAD(filepathname, true); } catch(Exception e) 
			{
				General.ShowErrorMessage("Error while opening source wad file:\n" + e.GetType().Name + ": " + e.Message, MessageBoxButtons.OK);
				return false;
			}
#endif

			using(mapwad)
			{
				if(analysisOnly)
				{
					bool udmf = config.FormatInterface == "UniversalMapSetIO";
					if(!BatchNodebuildEngine.DiscoverMapRanges(mapwad, requireSafeNames: false).Any(range =>
						range.IsUdmf == udmf && string.Equals(range.Name, options.CurrentName, StringComparison.OrdinalIgnoreCase)))
						throw new InvalidDataException("This map was removed or changed format after it was added.");
				}

				General.WriteLogLine("Copying map lumps to temporary file...");
				if(!CopyLumpsByType(mapwad, options.CurrentName, tempwadreader.WadFile, TEMP_MAP_HEADER, true, true, !analysisOnly, true))
				{
					General.ErrorLogger.Add(ErrorType.Error, $"Map \"{options.CurrentName}\" does not exist in file \"{filepathname}\".");
					return false;
				}
			}

			bool maprestored;
			if(!CreateMapSet(map, filepathname, options, out maprestored, !analysisOnly)) return false;
			General.WriteLogLine("Map load timing: graphics, configuration and geometry " + maploadwatch.ElapsedMilliseconds + " ms");
			long resourcesstart = maploadwatch.ElapsedMilliseconds;

			General.WriteLogLine("Loading data resources...");
			General.MainWindow.DisplayLoadingProgress("Loading textures and game resources...");
			data = new DataManager(analysisOnly);
			DataLocation maplocation = new DataLocation(DataLocation.RESOURCE_WAD, filepathname, options.StrictPatches, false, false, null);
			data.Load(configinfo.Resources, options.Resources, maplocation);
			General.WriteLogLine("Map load timing: resources " + (maploadwatch.ElapsedMilliseconds - resourcesstart) + " ms");
			long finalizestart = maploadwatch.ElapsedMilliseconds;
			General.MainWindow.DisplayLoadingProgress("Finalizing map geometry and editor state...");

			map.RemoveUnusedSectors(true);

			int flipsdone = MapSet.FlipBackwardLinedefs(map.Linedefs);
			if(flipsdone > 0) General.WriteLogLine(flipsdone + " single-sided linedefs were flipped.");

			if(analysisOnly)
			{
				map.UpdateConfiguration();
				map.SnapAllToAccuracy();
				map.Update(true, false);
				foreach(Sector sector in map.Sectors) sector.UpdateBBox();
				LoadACS();
				this.maploading = false;
				return true;
			}

			options.ApplyGridSettings();
			map.UpdateConfiguration();
			map.SnapAllToAccuracy();
			map.Update();
			thingsfilter.Update();

			LoadACS();

			options.ReadSelectionGroups();

			options.ReadGroups3D();

			General.Actions.BindMethods(this);

			this.visualcamera = new VisualCamera();
			General.Editing.ChangeMode(configinfo.StartMode);
			renderer2d.SetViewMode((ViewMode)General.Settings.DefaultViewMode);
			General.Settings.SetDefaultThingFlags(config.DefaultThingFlags);


			General.AutoSaver.InitializeTimer();

			this.changed = maprestored;
			this.maploading = false;
			General.WriteLogLine("Map load timing: finalization " + (maploadwatch.ElapsedMilliseconds - finalizestart)
				+ " ms; total " + maploadwatch.ElapsedMilliseconds + " ms");
			General.WriteLogLine("Map loading done");
			General.MainWindow.UpdateMapChangedStatus();
			return true;
		}

		internal bool InitializeSwitchMap(MapOptions options)
		{
#if DEBUG
			DebugConsole.Clear();
#endif
			
			this.changed = false;
			this.maploading = true;
			this.options = options;

			MapSet newmap = new MapSet();
			WAD mapwad;

			DataLocation templocation = new DataLocation(DataLocation.RESOURCE_WAD, General.MakeTempFilename(temppath), false, false, false, null);
			General.WriteLogLine("Creating temporary file: " + templocation.location);
			if(tempwadreader != null) tempwadreader.Dispose();

#if DEBUG
			tempwadreader = new WADReader(templocation, General.Map.Config, false, true);
#else
			try { tempwadreader = new WADReader(templocation, General.Map.Config, false, true); } catch(Exception e) 
			{
				General.ShowErrorMessage("Error while creating a temporary wad file:\n" + e.GetType().Name + ": " + e.Message, MessageBoxButtons.OK);
				return false;
			}
#endif

			General.WriteLogLine("Opening source file: " + filepathname);
			
#if DEBUG
			mapwad = new WAD(filepathname, true);
#else
			try { mapwad = new WAD(filepathname, true); } catch(Exception e) 
			{
				General.ShowErrorMessage("Error while opening source wad file:\n" + e.GetType().Name + ": " + e.Message, MessageBoxButtons.OK);
				return false;
			}
#endif

			General.WriteLogLine("Copying map lumps to temporary file...");
			CopyLumpsByType(mapwad, options.CurrentName, tempwadreader.WadFile, TEMP_MAP_HEADER, true, true, true, true);

			mapwad.Dispose();

			bool maprestored;
			if(!CreateMapSet(newmap, filepathname, options, out maprestored)) return false;

			ChangeMapSet(newmap);

			data.UpdateUsedTextures();

			data.ReloadMapInfoPartial();

			data.SetupSkybox();

			LoadACS();

			options.ReadSelectionGroups();

			options.ReadGroups3D();

			if(General.Editing.Mode != null)
			{
				if (General.Editing.Mode is ClassicMode)
				{
					ClassicMode mode = (ClassicMode)General.Editing.Mode;
					mode.OnRedoEnd();

					General.Editing.CancelMode();

					if (options.ViewPosition.IsFinite() && !float.IsNaN(options.ViewScale))
						mode.CenterOnCoordinates(options.ViewPosition, options.ViewScale);
					else
						mode.CenterInScreen();
				}
				else if(General.Editing.Mode is VisualMode)
				{
					VisualMode mode = (VisualMode)General.Editing.Mode;

					General.Editing.CancelMode();

					General.Editing.Mode.OnReloadResources();

					if (options.ViewPosition.IsFinite()) mode.CenterOnCoordinates(options.ViewPosition);
				}
			}

			General.AutoSaver.InitializeTimer();

			this.changed = maprestored;
			this.maploading = false;
			General.WriteLogLine("Map switching done");
			General.MainWindow.UpdateMapChangedStatus();
			return true;
		}

		private bool CreateMapSet(MapSet newmap, string filepathname, MapOptions options, out bool maprestored, bool allowRestore = true)
		{
			maprestored = false;
			string wadname = allowRestore ? Path.GetFileNameWithoutExtension(filepathname) : null;
			if(!string.IsNullOrEmpty(wadname))
			{
				string hash = MurmurHash2.Hash(wadname + options.LevelName + File.GetLastWriteTime(filepathname)).ToString();
				string backuppath = Path.Combine(General.MapRestorePath, wadname + "." + hash + ".restore");

				if(File.Exists(backuppath) && File.GetLastWriteTime(backuppath) > File.GetLastWriteTime(filepathname))
				{
					if(General.ShowWarningMessage("Looks like your previous editing session has gone terribly wrong." + Environment.NewLine
						   + "Would you like to restore the map from the backup?", MessageBoxButtons.YesNo) == DialogResult.Yes)
					{
						General.WriteLogLine("Initializing map format interface " + config.FormatInterface + "...");
						io = MapSetIO.Create(config.FormatInterface, tempwadreader.WadFile, this);
						General.WriteLogLine("Restoring map from \"" + backuppath + "\"...");
						
#if DEBUG
						newmap.Deserialize(SharpCompressHelper.DecompressStream(new MemoryStream(File.ReadAllBytes(backuppath))));
#else
						try
						{
							newmap.Deserialize(SharpCompressHelper.DecompressStream(new MemoryStream(File.ReadAllBytes(backuppath))));

							File.Delete(backuppath);
						}
						catch(Exception e) 
						{
							General.ErrorLogger.Add(ErrorType.Error, "Unable to restore the map data structures from the backup. " + e.GetType().Name + ": " + e.Message);
							General.ShowErrorMessage("Unable to restore the map data structures from the backup.", MessageBoxButtons.OK);
							return false;
						}	
#endif
						maprestored = true;
					}
				}
			}

			if(!maprestored)
			{
				newmap.BeginAddRemove();
				General.WriteLogLine("Initializing map format interface " + config.FormatInterface + "...");
				io = MapSetIO.Create(config.FormatInterface, tempwadreader.WadFile, this);
				General.WriteLogLine("Reading map data from file...");
#if DEBUG
				newmap = io.Read(newmap, TEMP_MAP_HEADER);
#else
				try { newmap = io.Read(newmap, TEMP_MAP_HEADER); } catch(Exception e) 
				{
					General.ErrorLogger.Add(ErrorType.Error, "Unable to read the map data with the specified configuration. " + e.GetType().Name + ": " + e.Message);
					General.ShowErrorMessage("Unable to read the map data with the specified configuration." + Environment.NewLine + Environment.NewLine + e.Message, MessageBoxButtons.OK);
					return false;
				}
#endif
				newmap.EndAddRemove();
			}

			return true;
		}

		#endregion

		#region ================== Save

		/// <summary>
		/// This exports the structures from memory into a WAD file with the current map format.
		/// </summary>
		public bool ExportToFile(string filepathname) 
		{
			General.Plugins.OnMapSaveBegin(SavePurpose.Testing);
			bool result = SaveMap(filepathname, SavePurpose.Testing);
			General.Plugins.OnMapSaveEnd(SavePurpose.Testing);
			return result;
		}

		/// <summary>
		/// Autosaves the map.
		/// </summary>
		/// <returns>The result of the autosave</returns>
		internal AutosaveResult AutoSave()
		{
			if (string.IsNullOrWhiteSpace(filepathname))
				return AutosaveResult.NoFileName;

			string autosavefilename = packagesession == null ? filepathname + "." + options.CurrentName : packagesession.GetAutosavePath(options.CurrentName);
			Stopwatch watch = Stopwatch.StartNew();
			General.Plugins.OnMapSaveBegin(SavePurpose.Autosave);
			bool result;
			try
			{
				result = SaveMap(autosavefilename, SavePurpose.Autosave);
			}
			finally
			{
				General.Plugins.OnMapSaveEnd(SavePurpose.Autosave);
				General.WriteLogLine("Autosave finished in " + watch.ElapsedMilliseconds + " ms");
			}
			return result ? AutosaveResult.Success : AutosaveResult.Error;
		}

		/// <summary>
		/// This writes the map structures to the temporary file.
		/// </summary>
		private bool WriteMapToTempFile()
		{
			UniversalMapSetIO universal = io as UniversalMapSetIO;
			if(universal != null && !string.IsNullOrEmpty(universal.FOFRestoreError))
			{
				General.ShowErrorMessage(universal.FOFRestoreError, MessageBoxButtons.OK);
				return false;
			}
			Stopwatch writewatch = Stopwatch.StartNew();
			StatusInfo oldstatus = General.MainWindow.Status;
			nodebuildervertexorder = null;
			nodebuildervertexorderversion = -1;

			bool clonedoutput = !UDMF || map.Sidedefs.Count > io.MaxSidedefs;
			MapSet outputset = (clonedoutput ? map.Clone() : map);
			long cloneready = writewatch.ElapsedMilliseconds;

			if(clonedoutput)
			{
				foreach(Thing t in outputset.Things)
				{
					if(t.Type == config.Start3DModeThingType)
					{
						List<string> flagkeys = new List<string>(t.Flags.Keys);
						foreach(string k in flagkeys) t.Flags[k] = false;
					}
				}
			}

			if(map.Sidedefs.Count > io.MaxSidedefs)
			{
				int initialsidescount = outputset.Sidedefs.Count;
				General.MainWindow.DisplayStatus(StatusType.Busy, "Compressing sidedefs...");
				outputset.CompressSidedefs();

				if(outputset.Sidedefs.Count > io.MaxSidedefs)
				{
					General.ShowErrorMessage("Unable to save the map: there are too many unique sidedefs!" + Environment.NewLine + Environment.NewLine
						+ "Sidedefs before compression: " + initialsidescount + Environment.NewLine
						+ "Sidedefs after compression: " + outputset.Sidedefs.Count
						+ " (" + (outputset.Sidedefs.Count - io.MaxSidedefs) + " sidedefs above the limit)", MessageBoxButtons.OK);
					General.MainWindow.DisplayStatus(oldstatus);
					return false;
				}
			}

			if(map.Things.Count > io.MaxThings)
			{
				General.ShowErrorMessage("Unable to save the map: There are too many things!", MessageBoxButtons.OK);
				General.MainWindow.DisplayStatus(oldstatus);
				return false;
			}

			if(map.Sectors.Count > io.MaxSectors)
			{
				General.ShowErrorMessage("Unable to save the map: There are too many sectors!", MessageBoxButtons.OK);
				General.MainWindow.DisplayStatus(oldstatus);
				return false;
			}

			if(map.Linedefs.Count > io.MaxLinedefs)
			{
				General.ShowErrorMessage("Unable to save the map: There are too many linedefs!", MessageBoxButtons.OK);
				General.MainWindow.DisplayStatus(oldstatus);
				return false;
			}

			if(map.Vertices.Count > io.MaxVertices)
			{
				General.ShowErrorMessage("Unable to save the map: There are too many vertices!", MessageBoxButtons.OK);
				General.MainWindow.DisplayStatus(oldstatus);
				return false;
			}


			General.WriteLogLine("Writing map data structures to file...");
			int index = Math.Max(0, tempwadreader.WadFile.FindLumpIndex(TEMP_MAP_HEADER));
			try
			{
				io.Write(outputset, TEMP_MAP_HEADER, index);
			}
			finally
			{
				if(clonedoutput) outputset.Dispose();
			}
			General.WriteLogLine("Map serialization timing: clone " + cloneready + " ms, write "
				+ (writewatch.ElapsedMilliseconds - cloneready) + " ms, total "
				+ writewatch.ElapsedMilliseconds + " ms");

			General.MainWindow.DisplayStatus(oldstatus);
			return true;
		}

		internal bool SaveMap(string newfilepathname, SavePurpose purpose) 
		{
			if(packagesession != null && purpose == SavePurpose.Normal
				&& string.Equals(newfilepathname, packagesession.PackagePath, StringComparison.OrdinalIgnoreCase))
				return SavePackageMap();
			if(MapPackageSession.IsPackage(newfilepathname))
			{
				General.ShowWarningMessage("Use Save to update the open PK3, or choose a .wad filename to export with Save As.", MessageBoxButtons.OK);
				return false;
			}
			bool result = SaveWadMap(newfilepathname, purpose);
			if(result && packagesession != null && purpose != SavePurpose.Autosave && purpose != SavePurpose.Testing)
			{
				packagesession.Dispose();
				packagesession = null;
				options.PackageEntry = null;
				General.MainWindow.UpdateMapChangedStatus();
			}
			return result;
		}

		private bool SavePackageMap()
		{
			try
			{
				if(!SaveWadMap(filepathname, SavePurpose.Normal)) return false;
				data.Suspend();
				try { packagesession.Commit(); }
				finally { data.Resume(); }
				SaveSettingsFile(packagesession.PackagePath);
				General.MainWindow.UpdateMapChangedStatus();
				return true;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
			{
				changed = true;
				General.MainWindow.UpdateMapChangedStatus();
				General.ShowErrorMessage("Could not save the PK3. Your edits are still open.\n" + ex.Message, MessageBoxButtons.OK);
				General.WriteLogLine(ex.ToString());
				return false;
			}
		}

		private bool SaveWadMap(string newfilepathname, SavePurpose purpose)
		{
			Stopwatch savewatch = Stopwatch.StartNew();
			if (purpose == SavePurpose.Autosave)
				newfilepathname += ".autosave1";

			string settingsfile;
			WAD targetwad = null;
			bool includenodes;
			bool fileexists = File.Exists(newfilepathname);
			UniversalMapSetIO universalmap = io as UniversalMapSetIO;

			General.WriteLogLine("Saving map to file: " + newfilepathname);

			if(fileexists)
			{
				WAD hashtest = new WAD(newfilepathname, true);
				if(hashtest.IsOfficialIWAD)
				{
					General.WriteLogLine("Map saving aborted: attempt to modify an official IWAD");
					General.ShowErrorMessage("Official IWADs should not be modified.\nConsider making a PWAD instead", MessageBoxButtons.OK);
					return false;
				}

				hashtest.Dispose();
			}

			if (purpose != SavePurpose.Autosave)
			{
				bool localscriptschanged = CheckScriptChanged();

				if (IsScriptsWindowOpen) scriptwindow.Editor.ImplicitSave();

				if ((localscriptschanged || errors.Count > 0) && !CompileScriptLumps())
				{
					if (errors.Count > 0)
						General.ShowErrorMessage("Error while compiling scripts: " + errors[0].description, MessageBoxButtons.OK);
					else
						General.ShowErrorMessage("Unknown compiler error while compiling scripts!", MessageBoxButtons.OK);
				}

				if ((errors.Count > 0) && (scriptwindow == null) && (purpose == SavePurpose.Testing)) ShowScriptEditor();
				if (scriptwindow != null) scriptwindow.Editor.ShowErrors(errors, false);
			}

			if(changed || (purpose != SavePurpose.Autosave && universalmap != null && universalmap.LegacyFOFExport))
			{
				if(!WriteMapToTempFile()) return false;

				if (purpose != SavePurpose.Autosave)
				{
					string nodebuildername = (purpose == SavePurpose.Testing) ? configinfo.NodebuilderTest : configinfo.NodebuilderSave;
					bool buildnodes = !string.IsNullOrEmpty(nodebuildername);
					bool requirevalidnodes = buildnodes && universalmap != null && universalmap.LegacyFOFExport;

					StatusInfo oldstatus = General.MainWindow.Status;
					General.MainWindow.DisplayStatus(StatusType.Busy, "Building map nodes...");
					includenodes = buildnodes && BuildNodes(ResolveAutomaticNodebuilder(nodebuildername), !requirevalidnodes);
					General.MainWindow.DisplayStatus(oldstatus);
					if(requirevalidnodes && !includenodes) return false;
				}
				else
				{
					includenodes = false;
				}

				tempwadreader.WadFile.Compress();
			}
			else 
			{
				includenodes = VerifyNodebuilderLumps(tempwadreader.WadFile, TEMP_MAP_HEADER);
			}

			if(fileexists)
			{
				FileInfo info = new FileInfo(newfilepathname);
				if(info.IsReadOnly)
				{
					if(General.ShowWarningMessage("Unable to save the map: target file is read-only.\nRemove read-only flag and save the map anyway?", MessageBoxButtons.YesNo) == DialogResult.Yes)
					{
						General.WriteLogLine("Removing read-only flag from the map file...");
						try
						{
							info.IsReadOnly = false;
						}
						catch(Exception e)
						{
							General.ShowErrorMessage("Failed to remove read-only flag from \"" + filepathname + "\":" + Environment.NewLine + Environment.NewLine + e.Message, MessageBoxButtons.OK);
							General.WriteLogLine("Failed to remove read-only flag from \"" + filepathname + "\":" + e.Message);
							return false;
						}
					}
					else
					{
						General.WriteLogLine("Map saving cancelled...");
						return false;
					}
				}
			}

			bool suspendresources = (purpose != SavePurpose.Autosave);
			if(suspendresources) data.Suspend();

			if(fileexists)
			{
				FileLockChecker.FileLockCheckResult checkresult = FileLockChecker.CheckFile(newfilepathname);
				if(!string.IsNullOrEmpty(checkresult.Error))
				{
					if(checkresult.Processes.Count > 0)
					{
						string rest = Environment.NewLine + "Press 'Retry' to close " + (checkresult.Processes.Count > 1 ? "all processes" : "the process")
							+ " and retry." + Environment.NewLine + "Press 'Cancel' to cancel saving.";

						if(General.ShowErrorMessage(checkresult.Error + rest, MessageBoxButtons.RetryCancel) == DialogResult.Retry)
						{
							foreach(Process process in checkresult.Processes)
							{
								try
								{
									if(!process.HasExited) process.Kill();
								}
								catch(Exception e)
								{
									General.ShowErrorMessage("Failed to close " + Path.GetFileName(process.MainModule.FileName) + ":" + Environment.NewLine + Environment.NewLine + e.Message, MessageBoxButtons.OK);
									if(suspendresources) data.Resume();
									General.WriteLogLine("Map saving failed: failed to close " + Path.GetFileName(process.MainModule.FileName));
									return false;
								}
							}

							if(suspendresources) data.Resume();
							General.WriteLogLine("Map saving restarted...");
							return SaveWadMap(newfilepathname, purpose);
						}
						else
						{
							if(suspendresources) data.Resume();
							General.WriteLogLine("Map saving cancelled...");
							return false;
						}
					}
					else
					{
						General.ShowErrorMessage(checkresult.Error, MessageBoxButtons.OK);
						if(suspendresources) data.Resume();
						General.WriteLogLine("Map saving failed: " + checkresult.Error);
						return false;
					}
				}
			}

			string origmapname = (!string.IsNullOrEmpty(options.PreviousName) && purpose != SavePurpose.IntoFile) ? options.PreviousName : options.CurrentName;
			string origwadfile = string.Empty;

			try 
			{
				if(fileexists) 
				{
					if(purpose == SavePurpose.IntoFile) 
					{
						WAD wad = new WAD(newfilepathname, true);
                        int mapindex = FindAndRemoveMap(wad, origmapname, false);
						wad.Dispose();

						if(mapindex != -1 && MessageBox.Show(General.MainWindow, "Target file already contains map \"" + origmapname + "\"\nDo you want to replace it?", "Map already exists!", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.No) 
						{
							if(suspendresources) data.Resume();
							General.WriteLogLine("Map saving cancelled...");
							return false;
						}
					}

					if (purpose == SavePurpose.Autosave)
					{
						string autosavefilepathname = Path.Combine(Path.GetDirectoryName(newfilepathname), Path.GetFileNameWithoutExtension(newfilepathname));

						if (File.Exists($"{autosavefilepathname}.autosave{General.Settings.AutosaveCount}"))
							File.Delete($"{autosavefilepathname}.autosave{General.Settings.AutosaveCount}");

						for (int i = General.Settings.AutosaveCount-1; i > 0; i--)
						{
							if (File.Exists($"{autosavefilepathname}.autosave{i}"))
								File.Move($"{autosavefilepathname}.autosave{i}", $"{autosavefilepathname}.autosave{i + 1}");
						}
					}
					else
					{
						if (File.Exists(newfilepathname + ".backup3")) File.Delete(newfilepathname + ".backup3");
						if (File.Exists(newfilepathname + ".backup2")) File.Move(newfilepathname + ".backup2", newfilepathname + ".backup3");
						if (File.Exists(newfilepathname + ".backup1")) File.Move(newfilepathname + ".backup1", newfilepathname + ".backup2");
						File.Copy(newfilepathname, newfilepathname + ".backup1");
					}
				}

				if ((purpose != SavePurpose.IntoFile) && (newfilepathname != filepathname))
				{
					if(File.Exists(newfilepathname)) File.Delete(newfilepathname);

					settingsfile = newfilepathname.Substring(0, newfilepathname.Length - 4) + ".dbs";
					if(File.Exists(settingsfile)) File.Delete(settingsfile);
				}

                bool isSaveAs = (purpose == SavePurpose.AsNewFile) && (newfilepathname != filepathname);
				if (isSaveAs)
				{
					if (File.Exists(filepathname))
						File.Copy(filepathname, newfilepathname, true);
				}

				if (File.Exists(newfilepathname))
				{
					origwadfile = newfilepathname + ".temp";
					File.Move(newfilepathname, origwadfile);

					WAD origwad = new WAD(origwadfile, true);

					targetwad = new WAD(newfilepathname) { IsIWAD = origwad.IsIWAD };

					CopyAllLumps(origwad, targetwad);

					origwad.Dispose();
					File.Delete(origwadfile);
				}
				else
				{
					targetwad = new WAD(newfilepathname);
				}
			} 
			catch(Exception e) 
			{
				General.ShowErrorMessage("Unable to write the map to target file \"" + newfilepathname + "\":\n" + e.Message, MessageBoxButtons.OK);
				if(!string.IsNullOrEmpty(origwadfile) && File.Exists(origwadfile))
				{
					if(File.Exists(newfilepathname))
					{
						if(targetwad != null) targetwad.Dispose();
						File.Delete(newfilepathname);
						File.Move(origwadfile, newfilepathname);
					}
					else
					{
						File.Delete(origwadfile); 
					}
				}

				if(suspendresources) data.Resume();
				General.WriteLogLine("Map saving failed: " + e.Message);
				return false;
			}

			CopyLumpsByType(tempwadreader.WadFile, TEMP_MAP_HEADER, targetwad, origmapname, true, true, includenodes, true, true);

			if(options.LevelNameChanged) 
			{
				if(purpose != SavePurpose.IntoFile) 
				{
					General.WriteLogLine("Changing map name from \"" + options.PreviousName + "\" to \"" + options.CurrentName + "\"");

					int index = targetwad.FindLumpIndex(options.PreviousName);
					if(index > -1) 
					{
						targetwad.Lumps[index].Rename(options.CurrentName);
					} 
					else 
					{
						General.ShowErrorMessage("Error renaming map lump name: the original map lump could not be found!", MessageBoxButtons.OK);
						options.CurrentName = options.PreviousName;
					}
				}

				options.PreviousName = string.Empty;
			}

			targetwad.Dispose();

			if(suspendresources) data.Resume();

			if(purpose != SavePurpose.Testing && purpose != SavePurpose.Autosave) 
			{
				if(newfilepathname != filepathname) 
				{
					filepathname = newfilepathname;
					filetitle = Path.GetFileName(filepathname);

					ReloadResources(true, false);
				}

				try 
				{
					settingsfile = newfilepathname.Substring(0, newfilepathname.Length - 4) + ".dbs";
					options.WriteConfiguration(settingsfile);
				} 
				catch(Exception e) 
				{
					General.ErrorLogger.Add(ErrorType.Warning, "Could not write the map settings configuration file. " + e.GetType().Name + ": " + e.Message);
				}

				General.AutoSaver.InitializeTimer();

				changed = false;
				scriptschanged = false;
				if(universalmap != null) universalmap.LegacyFOFExport = false;
			}

			General.WriteLogLine("Map saving done in " + savewatch.ElapsedMilliseconds + " ms");
			General.MainWindow.UpdateMapChangedStatus();
			return true;
		}

		internal bool MapSaveRequired(string newfilepathname, SavePurpose purpose)
		{
			UniversalMapSetIO universalmap = io as UniversalMapSetIO;
			return changed || scriptschanged || (universalmap != null && universalmap.LegacyFOFExport)
				|| CheckScriptChanged() || options.LevelNameChanged || newfilepathname != FilePathName || purpose != SavePurpose.Normal;
		}

		internal bool SaveSettingsFile(string newfilepathname)
		{
			try 
			{
				string settingsfile = packagesession != null && string.Equals(newfilepathname, packagesession.PackagePath, StringComparison.OrdinalIgnoreCase)
					? packagesession.SettingsPath : Path.ChangeExtension(newfilepathname, ".dbs");
				options.WriteConfiguration(settingsfile);
			} 
			catch(Exception e) 
			{
				General.ErrorLogger.Add(ErrorType.Warning, "Could not write the map settings configuration file. " + e.GetType().Name + ": " + e.Message);
				return false;
			}

			return true;
		}

		internal void SaveMapBackup()
		{
			if(isdisposed || map == null || map.IsDisposed || string.IsNullOrEmpty(filepathname) || options == null)
			{
				General.WriteLogLine("Map backup saving failed: required structures already disposed...");
				return;
			}

#if !DEBUG
			try
			{
#endif
				string wadname = Path.GetFileNameWithoutExtension(filepathname);
				if(!string.IsNullOrEmpty(wadname))
				{
					if(!Directory.Exists(General.MapRestorePath)) Directory.CreateDirectory(General.MapRestorePath);
					string hash = MurmurHash2.Hash(wadname + options.LevelName + File.GetLastWriteTime(filepathname)).ToString();
					string backuppath = Path.Combine(General.MapRestorePath, wadname + "." + hash + ".restore");

					MemoryStream ms = map.Serialize();
					ms.Seek(0, SeekOrigin.Begin);
					File.WriteAllBytes(backuppath, SharpCompressHelper.CompressStream(ms).ToArray());

					General.WriteLogLine("Map backup saved to \"" + backuppath + "\"");
				}
				else
				{
					General.WriteLogLine("Map backup saving failed: invalid map WAD name");
				}
#if !DEBUG
			}
			catch(Exception e)
			{
				General.WriteLogLine("Map backup saving failed: " + e.Source + ": " + e.Message);
			}
#endif
		}

		#endregion

		#region ================== Nodebuild

		/// <summary>
		/// This stores the current structures in memory to the temporary file and rebuilds the nodes.
		/// The 'nodebuildername' must be a valid nodebuilder configuration profile.
		/// Returns True on success, False when failed.
		/// </summary>
		public bool RebuildNodes(string nodebuildername, bool failaswarning)
		{
			return RebuildNodes(nodebuildername, failaswarning, false);
		}

		/// <summary>
		/// Rebuilds the generated node lumps and optionally records an explicit,
		/// user-requested rebuild as an unsaved map change. Node data is not part
		/// of the editable geometry, so this deliberately avoids increasing the
		/// geometry change version and invalidating the captured UDMF vertex order.
		/// </summary>
		public bool RebuildNodes(string nodebuildername, bool failaswarning, bool marknodechange)
		{
			bool result;

			if(!WriteMapToTempFile()) return false;

			StatusInfo oldstatus = General.MainWindow.Status;
			General.MainWindow.DisplayStatus(StatusType.Busy, "Building map nodes...");
			if(!string.IsNullOrEmpty(nodebuildername))
				result = BuildNodes(ResolveAutomaticNodebuilder(nodebuildername), failaswarning);
			else
				result = false;
			General.MainWindow.DisplayStatus(oldstatus);

			tempwadreader.WadFile.Compress();

			if(result && marknodechange)
			{
				changed = true;
				if(!maploading) General.MainWindow.UpdateMapChangedStatus();
			}

			return result;
		}

		private bool BuildNodes(string nodebuildername, bool failaswarning)
		{
			bool lumpscomplete = false;
			WAD buildwad;

			if(string.Equals(nodebuildername, "zdbsp_udmf_balanced_compromise", StringComparison.Ordinal)
				|| string.Equals(nodebuildername, "zdbsp_udmf_balanced_curves", StringComparison.Ordinal)
				|| string.Equals(nodebuildername, "zdbsp-linux_udmf_balanced_compromise", StringComparison.Ordinal)
				|| string.Equals(nodebuildername, "zdbsp-linux_udmf_balanced_curves", StringComparison.Ordinal))
			{
				General.WriteLogLine("Replacing unsafe experimental nodebuilder profile \"" + nodebuildername
					+ "\" with the SRB2-compatible UDMF Normal profile.");
				nodebuildername = (nodebuildername.StartsWith("zdbsp-linux_", StringComparison.Ordinal)
					? "zdbsp-linux_udmf_normal" : "zdbsp_udmf_normal");
			}

			NodebuilderInfo nodebuilder = General.GetNodebuilderByName(nodebuildername);
			if(nodebuilder == null) 
			{
				General.ShowWarningMessage("Unable to build the nodes: The configured nodebuilder cannot be found.\nPlease check your game configuration settings!", MessageBoxButtons.OK);
				return false;
			}
			else 
			{
				Compiler compiler = nodebuilder.CreateCompiler();

				string tempfile1 = General.MakeTempFilename(compiler.Location);

				General.WriteLogLine("Creating temporary build file: " + tempfile1);
#if DEBUG
				buildwad = new WAD(tempfile1);
#else
				try { buildwad = new WAD(tempfile1); }
				catch(Exception e)
				{
					General.ShowErrorMessage("Error while creating a temporary wad file:\n" + e.GetType().Name + ": " + e.Message, MessageBoxButtons.OK);
					return false;
				}
#endif

				string sourcefile = (filepathname.Length > 0 ? filepathname : tempwadreader.WadFile.Filename);

				RemoveUnneededLumps(tempwadreader.WadFile, TEMP_MAP_HEADER, true);

				General.WriteLogLine("Copying map lumps to temporary build file...");
				CopyLumpsByType(tempwadreader.WadFile, TEMP_MAP_HEADER, buildwad, BUILD_MAP_HEADER, true, false, false, true);

				UniversalMapSetIO universal = io as UniversalMapSetIO;
				UdmfNodeInput restoredinput = universal != null && universal.LegacyFOFExport
					? UdmfNodeInput.Capture(buildwad, BUILD_MAP_HEADER) : null;
				buildwad.Dispose();

				string tempfile2;
				if(nodebuilder.HasSpecialOutputFile) 
				{
					tempfile2 = General.MakeTempFilename(compiler.Location);
					General.WriteLogLine("Temporary output file: " + tempfile2);
				}
				else 
				{
					tempfile2 = tempfile1;
				}

				compiler.Parameters = nodebuilder.Parameters;
				compiler.InputFile = Path.GetFileName(tempfile1);
				compiler.OutputFile = Path.GetFileName(tempfile2);
				compiler.SourceFile = sourcefile;
				compiler.WorkingDirectory = Path.GetDirectoryName(tempfile1);
				if(compiler.Run()) 
				{
					string geometryerror = string.Empty;
					try { buildwad = new WAD(tempfile2); } 
					catch(Exception e) 
					{
						General.WriteLogLine(e.GetType().Name + " while reading build wad file: " + e.Message);
						buildwad = null;
					}

					if(buildwad != null) 
					{
						lumpscomplete = VerifyNodebuilderLumps(buildwad, BUILD_MAP_HEADER);
						if(lumpscomplete && restoredinput != null)
						{
							try { restoredinput.ValidateAndFixNodes(buildwad, BUILD_MAP_HEADER); }
							catch(Exception e) when (e is IOException || e is InvalidDataException)
							{
								lumpscomplete = false;
								geometryerror = Environment.NewLine + e.Message;
								General.WriteLogLine(e.Message);
							}
						}
					}

					if(lumpscomplete)
					{
						// Extended UDMF nodes refer to the original vertices in the order
						// written by the node builder. ZDBSP is allowed to reorder those
						// vertices while rewriting TEXTMAP, so preserve that exact order for
						// tools which read ZNODES without reloading the rewritten map.
						nodebuildervertexorder = restoredinput == null ? CaptureNodebuilderVertexOrder(buildwad, BUILD_MAP_HEADER)
							: CaptureNodebuilderVertexOrder(tempwadreader.WadFile, TEMP_MAP_HEADER);
						nodebuildervertexorderversion = (nodebuildervertexorder != null ? changeversion : -1);

						General.WriteLogLine("Copying nodebuilder lumps to temporary file...");
						CopyLumpsByType(buildwad, BUILD_MAP_HEADER, tempwadreader.WadFile, TEMP_MAP_HEADER, false, false, true, false);
					}
					else 
					{
						string compilererrors = geometryerror;
						foreach(CompilerError e in compiler.Errors)
							compilererrors += Environment.NewLine + e.description;

						if(failaswarning)
							General.ShowWarningMessage("Unable to build the nodes: The nodebuilder failed to build the expected data structures.\nThe map will be saved without the nodes." + compilererrors, MessageBoxButtons.OK);
						else
							General.ShowErrorMessage("Unable to build the nodes: The nodebuilder failed to build the expected data structures." + compilererrors, MessageBoxButtons.OK);
					}

					if(buildwad != null) buildwad.Dispose();
				}
				else
				{
					string compilererrors = string.Empty;
					foreach(CompilerError e in compiler.Errors)
						compilererrors += Environment.NewLine + e.description;

					General.ShowErrorMessage("Unable to build the nodes: The nodebuilder failed to build the expected data structures" + (compiler.Errors.Length > 0 ? ":" + Environment.NewLine + compilererrors : "."), MessageBoxButtons.OK);
				}

				compiler.Dispose();

				if(lumpscomplete) General.Plugins.OnMapNodesRebuilt();

				return lumpscomplete;
			}
		}

		private string ResolveAutomaticNodebuilder(string requestedname)
		{
			if(!string.Equals(requestedname, NodebuilderInfo.AutomaticName, StringComparison.Ordinal))
				return requestedname;

			bool large = NodebuilderInfo.IsLargeMap(tempwadreader.WadFile, TEMP_MAP_HEADER, UDMF);
			string normal = NodebuilderInfo.GetAutomaticProfileName(UDMF, false);
			NodebuilderInfo selected = General.GetNodebuilderByName(NodebuilderInfo.GetAutomaticProfileName(UDMF, large))
				?? General.GetNodebuilderByName(normal);
			if(selected == null) return normal;
			General.WriteLogLine("Automatic nodebuilder selected " + selected.Title + ".");
			General.MainWindow.DisplayStatus(StatusType.Busy, "Building map nodes with " + selected.Title + "...");
			return selected.Name;
		}

		private Vector2D[] CaptureNodebuilderVertexOrder(WAD wad, string mapheader)
		{
			if(!UDMF || wad == null) return null;

			try
			{
				int headerindex = wad.FindLumpIndex(mapheader);
				if(headerindex < 0) return null;

				int lumpindex = FindSpecificLump(wad, "TEXTMAP", headerindex, mapheader, config.MapLumps);
				if(lumpindex < 0) return null;

				Lump textmaplump = wad.Lumps[lumpindex];
				byte[] bytes = new byte[textmaplump.Length];
				textmaplump.Stream.Position = 0;
				int offset = 0;
				while(offset < bytes.Length)
				{
					int read = textmaplump.Stream.Read(bytes, offset, bytes.Length - offset);
					if(read == 0) break;
					offset += read;
				}

				if(offset != bytes.Length) return null;

				UniversalParser parser = new UniversalParser();
				parser.StrictChecking = false;
				string text = Encoding.ASCII.GetString(bytes);
				if(!parser.InputConfiguration(text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'), "vertex"))
				{
					General.WriteLogLine("Unable to capture nodebuilder vertex order: TEXTMAP parse error on line " + parser.ErrorLine + ": " + parser.ErrorDescription);
					return null;
				}

				List<Vector2D> result = new List<Vector2D>(map.Vertices.Count);
				foreach(UniversalEntry entry in parser.Root)
				{
					if(entry.Key != "vertex") continue;
					UniversalCollection collection = entry.Value as UniversalCollection;
					if(collection == null) continue;

					object xvalue = null;
					object yvalue = null;
					foreach(UniversalEntry field in collection)
					{
						if(field.Key == "x") xvalue = field.Value;
						else if(field.Key == "y") yvalue = field.Value;
					}

					if(xvalue == null || yvalue == null) return null;
					double x = Convert.ToDouble(xvalue, CultureInfo.InvariantCulture);
					double y = Convert.ToDouble(yvalue, CultureInfo.InvariantCulture);
					if(double.IsNaN(x) || double.IsInfinity(x) || double.IsNaN(y) || double.IsInfinity(y)) return null;
					result.Add(new Vector2D(x, y));
				}

				if(result.Count != map.Vertices.Count)
				{
					General.WriteLogLine("Unable to capture nodebuilder vertex order: builder wrote " + result.Count + " original vertices, map has " + map.Vertices.Count + ".");
					return null;
				}

				int reordered = 0;
				int vertexindex = 0;
				foreach(Vertex vertex in map.Vertices)
				{
					if(Vector2D.DistanceSq(vertex.Position, result[vertexindex]) > 0.0000001) reordered++;
					vertexindex++;
				}

				General.WriteLogLine("Captured nodebuilder vertex order for " + result.Count + " UDMF vertices; " + reordered + " positions differ from editable array order.");
				return result.ToArray();
			}
			catch(Exception e)
			{
				General.WriteLogLine("Unable to capture nodebuilder vertex order: " + e.GetType().Name + ": " + e.Message);
				return null;
			}
		}

		private bool VerifyNodebuilderLumps(WAD wad, string mapheader) 
		{
			bool lumpscomplete = false;

			int srcindex = wad.FindLumpIndex(mapheader);
			
			if(srcindex > -1) 
			{
				lumpscomplete = true;
				
				foreach(KeyValuePair<string, MapLumpInfo> group in config.MapLumps) 
				{
					if(group.Value.NodeBuild && !group.Value.AllowEmpty && group.Value.Required) 
					{
						string lumpname = group.Key;
						if(lumpname.Contains(CONFIG_MAP_HEADER)) lumpname = lumpname.Replace(CONFIG_MAP_HEADER, mapheader);
						
						if(wad.FindLump(lumpname, srcindex, srcindex + config.MapLumps.Count + 2) == null) 
						{
							lumpscomplete = false;
							break;
						}
					}
				}
			}

			return lumpscomplete;
		}

		#endregion

		#region ================== Lumps

		public MemoryStream GetLumpData(string lumpname) 
		{
			Lump l = tempwadreader.WadFile.FindLump(lumpname);
			if(l != null) 
			{
				l.Stream.Seek(0, SeekOrigin.Begin);
				return new MemoryStream(l.Stream.ReadAllBytes());
			}
			return null;
		}

		public void SetLumpData(string lumpname, MemoryStream lumpdata) 
		{
			int insertindex = tempwadreader.WadFile.Lumps.Count;

			int li = tempwadreader.WadFile.FindLumpIndex(lumpname);
			if(li > -1)
			{
				insertindex = li;
				tempwadreader.WadFile.RemoveAt(li);
			}

			Lump l = tempwadreader.WadFile.Insert(lumpname, insertindex, (int)lumpdata.Length);
			l.Stream.Seek(0, SeekOrigin.Begin);
			lumpdata.WriteTo(l.Stream);

			IsChanged = true;
		}

		public bool LumpExists(string lumpname) 
		{
			return (tempwadreader.WadFile.FindLumpIndex(lumpname) > -1);
		}

		private void CreateRequiredLumps(WAD target, string mapname) 
		{
			int headerindex = target.FindLumpIndex(mapname);
			if(headerindex == -1) 
			{
				headerindex = target.Lumps.Count;
			}

			int insertindex = headerindex;

			foreach(KeyValuePair<string, MapLumpInfo> group in config.MapLumps)
			{
				if(group.Value.Required) 
				{
					string lumpname = (group.Key.Contains(CONFIG_MAP_HEADER) ? group.Key.Replace(CONFIG_MAP_HEADER, mapname) : group.Key);

					int targetindex = FindSpecificLump(target, lumpname, headerindex, mapname, config.MapLumps);
					if(targetindex == -1) 
					{
						insertindex++;
						if(insertindex > target.Lumps.Count) insertindex = target.Lumps.Count;

						General.WriteLogLine(lumpname + " is required! Created empty lump.");
						target.Insert(lumpname, insertindex, 0, false);
					}
					else
					{
						insertindex = targetindex;
					}
				}
			}

			target.WriteHeaders();
		}

		private void RemoveUnneededLumps(WAD target, string mapname, bool glnodesonly) 
		{
			List<string> requiredLumps = new List<string>();
			foreach(KeyValuePair<string, MapLumpInfo> group in config.MapLumps) 
			{
				if(group.Value.NodeBuild && (!glnodesonly || group.Key.ToUpperInvariant().StartsWith("GL_"))) continue; 

				string lumpname = group.Key;
				if(lumpname == CONFIG_MAP_HEADER) lumpname = mapname;
				requiredLumps.Add(lumpname);
			}

			List<Lump> toRemove = new List<Lump>();
			foreach(Lump lump in target.Lumps)
				if(!requiredLumps.Contains(lump.Name)) toRemove.Add(lump);

			foreach(Lump lump in toRemove) target.Remove(lump);
		}

        private int FindAndRemoveMap(WAD target, string targetmapname, bool reallyremove)
        {
            int tgtheaderindex = -1;
            int lastindex = -1;
            
            bool writeheaders = false;
            while (true)
            {
                int nextindex = target.FindLumpIndex(targetmapname, lastindex+1);
                if (nextindex < 0) break;
                lastindex = nextindex;

                List<List<MapLumpInfo>> trylists = new List<List<MapLumpInfo>>();
                foreach (ConfigurationInfo cinfo in General.Configs)
                {
                    List<MapLumpInfo> maplumps = new List<MapLumpInfo>();
                    Configuration cfg = cinfo.Configuration;
                    IDictionary dic = cfg.ReadSetting("maplumpnames", new Hashtable());
                    foreach (string k in dic.Keys)
                        maplumps.Add(new MapLumpInfo(k, cfg));

                    bool found = false;
                    foreach (List<MapLumpInfo> ctrylist in trylists)
                    {
                        if (ctrylist.Count == maplumps.Count &&
                            ctrylist.SequenceEqual(maplumps))
                        {
                            found = true;
                            break;
                        }
                    }

                    if (!found)
                        trylists.Add(maplumps);
                }

                General.WriteLogLine(string.Format("Found {0} different map lump lists in the {1} registered game configurations", trylists.Count, General.Configs.Count));

                int maxmatches = 0;
                List<MapLumpInfo> trylist = null;
                foreach (List<MapLumpInfo> lst in trylists)
                {
                    int matches = 0;
                    int maxcnt = lst.Count;
                    int checkindex = nextindex+1;
                    for (int i = 0; i < lst.Count; i++)
                    {
                        if (checkindex >= target.Lumps.Count)
                            break;
                        int mliIdx = lst.FindIndex(e => e.Name == target.Lumps[checkindex].Name);
                        if (mliIdx < 0) break;
                        MapLumpInfo mli = lst[mliIdx];
                        if (mli.Forbidden)
                        {
                            matches = 0;
                            break;
                        }

                        matches++;
                        checkindex++;
                    }

                    if (matches > maxmatches)
                    {
                        trylist = lst;
                        maxmatches = matches;
                    }
                }

                if (trylist != null)
                {
                    if (reallyremove)
                    {
                        int checkindex = nextindex + 1;
                        for (int i = 0; i < trylist.Count; i++)
                        {
                            if (checkindex >= target.Lumps.Count)
                                break;
                            bool match = (trylist.FindIndex(e => e.Name == target.Lumps[checkindex].Name) >= 0);
                            if (match) target.RemoveAt(checkindex);
                            else break;
                        }

                        target.RemoveAt(nextindex, false);
                        writeheaders = true;
                        lastindex--;
                    }

                    tgtheaderindex = nextindex;
                }
            }

            if (writeheaders) target.WriteHeaders();
            return tgtheaderindex;
        }

		/// <summary>
		/// Copies all lumps from one WAD to another
		/// </summary>
		/// <param name="source">Source WAD</param>
		/// <param name="target">Target WAD</param>
		private static void CopyAllLumps(WAD source, WAD target)
		{
			for (int i = 0; i < source.Lumps.Count; i++)
			{
				Lump srclump = source.Lumps[i];

				Lump tgtlump = target.Insert(srclump.Name, target.Lumps.Count, srclump.Length, false);
				srclump.CopyTo(tgtlump);
			}

			target.WriteHeaders();
		}

		private bool CopyLumpsByType(WAD source, string sourcemapname,
									 WAD target, string targetmapname,
									 bool copyrequired, bool copyblindcopy,
									 bool copynodebuild, bool copyscript,
                                     bool deleteold = false)
		{
            int tgtheaderindex = FindAndRemoveMap(target, targetmapname, deleteold);
            bool replacetargetmap = !(deleteold && (tgtheaderindex > -1));

            if (tgtheaderindex == -1)
            {
                tgtheaderindex = target.Lumps.Count;
            }

            int targetindex = tgtheaderindex;

            int srcheaderindex = FindAndRemoveMap(source, sourcemapname, false);
			if(srcheaderindex > -1) 
			{
				foreach(KeyValuePair<string, MapLumpInfo> group in config.MapLumps) 
				{
					if((group.Value.Required && copyrequired) || (group.Value.BlindCopy && copyblindcopy) ||
					   (group.Value.NodeBuild && copynodebuild) || ((group.Value.Script != null || group.Value.ScriptBuild) && copyscript)) 
					{
						string srclumpname = (group.Key.Contains(CONFIG_MAP_HEADER) ? group.Key.Replace(CONFIG_MAP_HEADER, sourcemapname) : group.Key);
						string tgtlumpname = (group.Key.Contains(CONFIG_MAP_HEADER) ? group.Key.Replace(CONFIG_MAP_HEADER, targetmapname) : group.Key);

						int sourceindex = FindSpecificLump(source, srclumpname, srcheaderindex, sourcemapname, config.MapLumps);
						if(sourceindex > -1) 
						{
                            if (replacetargetmap)
                            {
                                int lumpindex = RemoveSpecificLump(target, tgtlumpname, tgtheaderindex, targetmapname, config.MapLumps);

                                if (lumpindex > -1) targetindex = lumpindex; else targetindex++;
                            }
                            if (targetindex > target.Lumps.Count) targetindex = target.Lumps.Count;

                            Lump lump = source.Lumps[sourceindex];
                            Lump newlump = target.Insert(tgtlumpname, targetindex, lump.Length, false);
                            lump.CopyTo(newlump);

                            if (!replacetargetmap) targetindex++;
                        }
						else 
						{
							if(group.Value.Required) 
							{
								General.ErrorLogger.Add(ErrorType.Warning, group.Key + " (required lump) should be read but was not found in the WAD file.");
							}
						}
					}
				}

				target.WriteHeaders();
                target.Compress();

				return true;
			}

			return false;
		}

		private static int FindSpecificLump(WAD source, string lumpname, int mapheaderindex, string mapheadername, Dictionary<string, MapLumpInfo> maplumps) 
		{

			for(int i = 0; i < maplumps.Count + 1; i++) 
			{
				if((mapheaderindex + i) < source.Lumps.Count) 
				{
					string srclumpname = source.Lumps[mapheaderindex + i].Name;
					if(srclumpname.Contains(mapheadername)) srclumpname = srclumpname.Replace(mapheadername, CONFIG_MAP_HEADER);

					if(maplumps.ContainsKey(srclumpname))
					{
						if(source.Lumps[mapheaderindex + i].Name == lumpname) 
						{
							return mapheaderindex + i;
						}
					}
					else
					{
						break;
					}
				}
			}

			return -1;
		}

		internal static int RemoveSpecificLump(WAD source, string lumpname, int mapheaderindex, string mapheadername, Dictionary<string, MapLumpInfo> maplumps) 
		{
			int lumpindex = FindSpecificLump(source, lumpname, mapheaderindex, mapheadername, maplumps);
			if(lumpindex > -1) 
			{
				source.RemoveAt(lumpindex);
			}

			return lumpindex;
		}

		#endregion

		#region ================== Selection Groups

		private void AddSelectionToGroup(int groupindex) 
		{
			General.Interface.SetCursor(Cursors.WaitCursor);

			map.AddSelectionToGroup(groupindex);

			General.Interface.DisplayStatus(StatusType.Action, "Assigned selection to group " + (groupindex + 1));
			General.Interface.SetCursor(Cursors.Default);
		}

		private void SelectGroup(int groupindex)
		{
			int groupmask = 0x01 << groupindex;
			map.SelectVerticesByGroup(groupmask);
			map.SelectLinedefsByGroup(groupmask);
			map.SelectSectorsByGroup(groupmask);
			map.SelectThingsByGroup(groupmask);

			General.Interface.DisplayStatus(StatusType.Action, "Selected group " + (groupindex + 1));
			General.Interface.RedrawDisplay();
		}

		private void ClearGroup(int groupindex)
		{
			General.Interface.SetCursor(Cursors.WaitCursor);

			map.ClearGroup(0x01 << groupindex);

			General.Interface.DisplayStatus(StatusType.Action, "Cleared group " + (groupindex + 1));
			General.Interface.SetCursor(Cursors.Default);
		}

		[BeginAction("selectgroup1")]
		internal void SelectGroup1() { SelectGroup(0); }
		[BeginAction("selectgroup2")]
		internal void SelectGroup2() { SelectGroup(1); }
		[BeginAction("selectgroup3")]
		internal void SelectGroup3() { SelectGroup(2); }
		[BeginAction("selectgroup4")]
		internal void SelectGroup4() { SelectGroup(3); }
		[BeginAction("selectgroup5")]
		internal void SelectGroup5() { SelectGroup(4); }
		[BeginAction("selectgroup6")]
		internal void SelectGroup6() { SelectGroup(5); }
		[BeginAction("selectgroup7")]
		internal void SelectGroup7() { SelectGroup(6); }
		[BeginAction("selectgroup8")]
		internal void SelectGroup8() { SelectGroup(7); }
		[BeginAction("selectgroup9")]
		internal void SelectGroup9() { SelectGroup(8); }
		[BeginAction("selectgroup10")]
		internal void SelectGroup10() { SelectGroup(9); }

		[BeginAction("assigngroup1")]
		internal void AssignGroup1() { AddSelectionToGroup(0); }
		[BeginAction("assigngroup2")]
		internal void AssignGroup2() { AddSelectionToGroup(1); }
		[BeginAction("assigngroup3")]
		internal void AssignGroup3() { AddSelectionToGroup(2); }
		[BeginAction("assigngroup4")]
		internal void AssignGroup4() { AddSelectionToGroup(3); }
		[BeginAction("assigngroup5")]
		internal void AssignGroup5() { AddSelectionToGroup(4); }
		[BeginAction("assigngroup6")]
		internal void AssignGroup6() { AddSelectionToGroup(5); }
		[BeginAction("assigngroup7")]
		internal void AssignGroup7() { AddSelectionToGroup(6); }
		[BeginAction("assigngroup8")]
		internal void AssignGroup8() { AddSelectionToGroup(7); }
		[BeginAction("assigngroup9")]
		internal void AssignGroup9() { AddSelectionToGroup(8); }
		[BeginAction("assigngroup10")]
		internal void AssignGroup10() { AddSelectionToGroup(9); }

		[BeginAction("cleargroup1")]
		internal void ClearGroup1() { ClearGroup(0); }
		[BeginAction("cleargroup2")]
		internal void ClearGroup2() { ClearGroup(1); }
		[BeginAction("cleargroup3")]
		internal void ClearGroup3() { ClearGroup(2); }
		[BeginAction("cleargroup4")]
		internal void ClearGroup4() { ClearGroup(3); }
		[BeginAction("cleargroup5")]
		internal void ClearGroup5() { ClearGroup(4); }
		[BeginAction("cleargroup6")]
		internal void ClearGroup6() { ClearGroup(5); }
		[BeginAction("cleargroup7")]
		internal void ClearGroup7() { ClearGroup(6); }
		[BeginAction("cleargroup8")]
		internal void ClearGroup8() { ClearGroup(7); }
		[BeginAction("cleargroup9")]
		internal void ClearGroup9() { ClearGroup(8); }
		[BeginAction("cleargroup10")]
		internal void ClearGroup10() { ClearGroup(9); }

		#endregion

		#region ================== [mxd] GZDB actions

		[BeginAction("gztogglemodels")]
		internal void ToggleModelsRenderingMode()
		{
			switch(General.Settings.GZDrawModelsMode)
			{
				case ModelRenderMode.NONE:
					General.Settings.GZDrawModelsMode = ModelRenderMode.SELECTION;
					General.MainWindow.DisplayStatus(StatusType.Action, "Models rendering mode: SELECTION ONLY");
					break;

				case ModelRenderMode.SELECTION:
					General.Settings.GZDrawModelsMode = ModelRenderMode.ACTIVE_THINGS_FILTER;
					General.MainWindow.DisplayStatus(StatusType.Action, "Models rendering mode: ACTIVE THINGS FILTER ONLY");
					break;

				case ModelRenderMode.ACTIVE_THINGS_FILTER:
					General.Settings.GZDrawModelsMode = ModelRenderMode.ALL;
					General.MainWindow.DisplayStatus(StatusType.Action, "Models rendering mode: ALL");
					break;

				case ModelRenderMode.ALL:
					General.Settings.GZDrawModelsMode = ModelRenderMode.NONE;
					General.MainWindow.DisplayStatus(StatusType.Action, "Models rendering mode: NONE");
					break;
			}

			General.MainWindow.RedrawDisplay();
			General.MainWindow.UpdateGZDoomPanel();
		}

		[BeginAction("gztogglelights")]
		internal void ToggleLightsRenderingMode()
		{
			if(General.Editing.Mode is ClassicMode)
			{
				switch(General.Settings.GZDrawLightsMode)
				{
					case LightRenderMode.NONE:
						General.Settings.GZDrawLightsMode = LightRenderMode.ALL;
						General.MainWindow.DisplayStatus(StatusType.Action, "Dynamic lights rendering mode: ALL");
						break;

					default:
						General.Settings.GZDrawLightsMode = LightRenderMode.NONE;
						General.MainWindow.DisplayStatus(StatusType.Action, "Dynamic lights rendering mode: NONE");
						break;
				}
			}
			else
			{
				switch(General.Settings.GZDrawLightsMode)
				{
					case LightRenderMode.NONE:
						General.Settings.GZDrawLightsMode = LightRenderMode.ALL;
						General.MainWindow.DisplayStatus(StatusType.Action, "Dynamic lights rendering mode: ALL");
						break;

					case LightRenderMode.ALL:
						General.Settings.GZDrawLightsMode = LightRenderMode.ALL_ANIMATED;
						General.MainWindow.DisplayStatus(StatusType.Action, "Dynamic lights rendering mode: ANIMATED");
						break;

					case LightRenderMode.ALL_ANIMATED:
						General.Settings.GZDrawLightsMode = LightRenderMode.NONE;
						General.MainWindow.DisplayStatus(StatusType.Action, "Dynamic lights rendering mode: NONE");
						break;
				}
			}

			General.MainWindow.RedrawDisplay();
			General.MainWindow.UpdateGZDoomPanel();
		}

		[BeginAction("gzreloadmodeldef")]
		internal void ReloadModeldef()
		{
			data.ReloadModeldef();
		}

		[BeginAction("gzreloadgldefs")]
		internal void ReloadGldefs()
		{
			data.ReloadGldefs();
		}

		#endregion

		#region ================== Script Editing

		[BeginAction("openscripteditor")]
		internal void ShowScriptEditor() 
		{
			if (!General.Map.Config.HasScriptLumps())
				return;

			Cursor.Current = Cursors.WaitCursor;

			if(scriptwindow == null) scriptwindow = new ScriptEditorForm();

			if(!scriptwindow.Visible) scriptwindow.Show();

			scriptwindow.TopMost = General.Settings.ScriptOnTop;
			if(scriptwindow.WindowState == FormWindowState.Minimized)
				scriptwindow.WindowState = FormWindowState.Normal;

			scriptwindow.Activate();
			scriptwindow.Focus();

			Cursor.Current = Cursors.Default;
		}

		internal bool AskSaveScriptChanges() 
		{
			if(scriptwindow != null) 
			{
				return scriptwindow.AskSaveAll();
			}

			return true;
		}

		internal void ApplyScriptChanged() 
		{
			if(scriptwindow != null)
			{
				scriptschanged |= scriptwindow.Editor.CheckImplicitChanges();
			}
		}

		internal void CloseScriptEditor(bool closing) 
		{
			if(scriptwindow != null) 
			{
				if(!scriptwindow.IsDisposed) 
				{
					scriptwindow.Editor.WriteOpenFilesToConfiguration();

					if(!closing) scriptwindow.Close();
				}

				scriptwindow = null;
			}
		}

		private bool CheckScriptChanged() 
		{
			if(scriptwindow != null) 
			{
				return scriptschanged || scriptwindow.Editor.CheckImplicitChanges();
			}
	
			return scriptschanged;
		}

		private bool CompileScriptLumps() 
		{
			bool success = true;
			errors.Clear();

			foreach(MapLumpInfo lumpinfo in config.MapLumps.Values) 
			{
				if(lumpinfo.Script != null)
				{
					if(lumpinfo.Required || tempwadreader.WadFile.FindLumpIndex(lumpinfo.Name) != -1)
						success &= tempwadreader.CompileLump(lumpinfo.Name, lumpinfo.Script, errors);
				}
				else if(lumpinfo.ScriptBuild)
				{
					ScriptConfiguration cfg = General.GetScriptConfiguration(ScriptType.ACS);
					if(cfg != null)
					{
						success &= tempwadreader.CompileLump(lumpinfo.Name, cfg, errors);
					}
					else
					{
						General.ErrorLogger.Add(ErrorType.Error, "Unable to compile \"" + lumpinfo.Name + "\" script lump: unable to find suitable Script Configuration!");
						success = false;
					}
				}
			}

			return success;
		}

		private void LoadACS()
		{
			
			General.Map.Data.ScriptResources[ScriptType.ACS] = new HashSet<ScriptResource>();

			foreach(MapLumpInfo maplumpinfo in config.MapLumps.Values) 
			{
				if((maplumpinfo.ScriptBuild || maplumpinfo.Script != null) && maplumpinfo.Name == "SCRIPTS") 
				{
					ScriptConfiguration scriptconfig;
					if(maplumpinfo.ScriptBuild)
					{
						if(!General.CompiledScriptConfigs.ContainsKey(General.Map.Options.ScriptCompiler))
						{
							string error = "Unable to compile lump \"" + maplumpinfo.Name +
							               "\". Unable to find required script compiler configuration (\"" +
							               General.Map.Options.ScriptCompiler + "\").";

							General.ErrorLogger.Add(ErrorType.Error, error);
							return;
						}

						scriptconfig = General.CompiledScriptConfigs[General.Map.Options.ScriptCompiler];
					}
					else
					{
						scriptconfig = maplumpinfo.Script;
					}
					
					MemoryStream stream = GetLumpData(maplumpinfo.Name);
					if(stream != null && stream.Length > 0 && scriptconfig != null && scriptconfig.Compiler != null && scriptconfig.ScriptType == ScriptType.ACS)
					{
						AcsParserSE parser = new AcsParserSE
						{
							IsMapScriptsLump = true,
							IgnoreErrors = true,
							OnInclude = delegate(AcsParserSE se, string includefile, AcsParserSE.IncludeType includetype)
							{
								TextResourceData includedata = General.Map.Data.GetTextResourceData(includefile);
								if (includedata == null)
								{
									General.ErrorLogger.Add(ErrorType.Error, "Could not find file to include while loading " + maplumpinfo.Name + ": " + includefile);
									return false;
								}
								return se.Parse(includedata, true, includetype, false);
							}
						};

						DataLocation location = new DataLocation { location = tempwadreader.WadFile.Filename, type = DataLocation.RESOURCE_WAD };
						TextResourceData trd = new TextResourceData(stream, location, "?SCRIPTS");
						if(parser.Parse(trd, scriptconfig.Compiler.Files, true, AcsParserSE.IncludeType.NONE, false))
						{
							General.Map.Data.ScriptResources[parser.ScriptType].UnionWith(parser.ScriptResources.Values);

							UpdateScriptNames(parser);
						}
						else
						{
							namedscripts.Clear();
							numberedscripts.Clear();
						}

						if(parser.HasError) parser.LogError();

						break;
					}
				}
			}


			Dictionary<string, HashSet<string>> existingacsfiles = new Dictionary<string, HashSet<string>>();

			foreach(ScriptResource sr in General.Map.Data.ScriptResources[ScriptType.ACS])
			{
				if(!existingacsfiles.ContainsKey(sr.Resource.Location.location))
					existingacsfiles.Add(sr.Resource.Location.location, new HashSet<string>());

				existingacsfiles[sr.Resource.Location.location].Add(sr.Filename);
			}

			HashSet<ScriptResource> looseacsfiles = new HashSet<ScriptResource>();
			foreach(DataReader dr in General.Map.Data.Containers)
			{
				if(dr is PK3StructuredReader)
				{
					PK3StructuredReader pkr = (PK3StructuredReader)dr;
					string[] acsfiles = pkr.GetFilesWithExt("", "acs", true);
					foreach(string acsfile in acsfiles)
					{
						if(!existingacsfiles.ContainsKey(pkr.Location.location) || !existingacsfiles[pkr.Location.location].Contains(acsfile))
						{
							TextResourceData trd = new TextResourceData(dr, dr.LoadFile(acsfile), acsfile, true);
							looseacsfiles.Add(new ScriptResource(trd, ScriptType.ACS));
						}
					}
				}
			}

			General.Map.Data.ScriptResources[ScriptType.ACS].UnionWith(looseacsfiles);
		}

		internal void UpdateScriptNames(AcsParserSE parser)
		{
			if(parser.HasError)
			{
				namedscripts.Clear();
				numberedscripts.Clear();
			}
			else
			{
				namedscripts = new Dictionary<string, ScriptItem>(parser.NamedScripts.Count, StringComparer.OrdinalIgnoreCase);
				numberedscripts = new Dictionary<int, ScriptItem>(parser.NumberedScripts.Count);

				parser.NamedScripts.Sort(ScriptItem.SortByName);
				parser.NumberedScripts.Sort(ScriptItem.SortByIndex);

				foreach(ScriptItem item in parser.NamedScripts)
				{
					if(!item.Skip && !namedscripts.ContainsKey(item.Name.ToLowerInvariant()))
						namedscripts.Add(item.Name.ToLowerInvariant(), item);
				}

				foreach (ScriptItem item in parser.NumberedScripts)
				{
					if(!item.Skip && !numberedscripts.ContainsKey(item.Index))
						numberedscripts.Add(item.Index, item);
				}
			}
		}

		public bool ScriptNumberExists(int scriptnumber)
		{
			return numberedscripts.ContainsKey(scriptnumber);
		}

		public bool ScriptNameExists(string scriptname)
		{
			return namedscripts.ContainsKey(scriptname);
		}

		#endregion

		#region ================== Methods

		internal void UpdateConfiguration() 
		{
			map.UpdateConfiguration();

			renderer3d.CreateProjection();
			renderer3d.UpdateVertexHandle();
			renderer3d.UpdateVisualSlopeHandle();

			General.MainWindow.UpdateThingsFilters();
		}

		public void ChangeThingFilter(ThingsFilter newfilter) 
		{
			if(newfilter == null) newfilter = new NullThingsFilter();

			if(thingsfilter != null) thingsfilter.Deactivate();

			thingsfilter = newfilter;

			thingsfilter.Activate();

			General.MainWindow.ReflectThingsFilter();

			General.MainWindow.RedrawDisplay();
		}

		private void ChangeMapSet(MapSet newmap) 
		{
			General.Plugins.OnMapSetChangeBegin();
			if(General.Editing.Mode != null) General.Editing.Mode.OnMapSetChangeBegin();
			this.visualcamera.Sector = null;

			map.ClearAllSelected();

			renderer2d.Surfaces.Reset();

			map.Dispose();
			map = newmap;
			map.UpdateConfiguration();
			map.SnapAllToAccuracy();
			map.Update();
			thingsfilter.Update();

			General.Plugins.OnMapSetChangeEnd();
			if(General.Editing.Mode != null) General.Editing.Mode.OnMapSetChangeEnd();
		}

		[BeginAction("reloadresources")]
		internal void DoReloadResource() 
		{
			General.ErrorLogger.Clear();
			
			General.ErrorLogger.IsErrorAdded = false;

#if DEBUG 
			DebugConsole.Clear();
#endif

			ReloadResources(true, true);

			if(General.ErrorLogger.IsErrorAdded)
			{
				General.MainWindow.DisplayStatus(StatusType.Warning, "There were errors during resources loading!");
				if(General.Settings.ShowErrorsWindow) General.MainWindow.ShowErrors();
			}
			else
			{
				General.MainWindow.DisplayReady();
			}

		}

		internal void ReloadResources(bool clearerrors, bool runprepostcommands)
		{
			StatusInfo oldstatus = General.MainWindow.Status;
			Cursor oldcursor = Cursor.Current;

			if (runprepostcommands && !string.IsNullOrWhiteSpace(options.ReloadResourcePreCommand.Commands))
			{
				if(!ExecuteExternalCommand(options.ReloadResourcePreCommand))
				{
					General.WriteLogLine("Reloading resources was canceled when executing the reload resource pre command.");

					General.MainWindow.DisplayStatus(StatusType.Warning, "Reloading resourcess was canceled.");
					Cursor.Current = oldcursor;

					return;
				}
			}

			General.MainWindow.DisplayStatus(StatusType.Busy, "Reloading data resources...");
			Cursor.Current = Cursors.WaitCursor;

			General.Editing.DisposeCachedVisualMode();
			data.Dispose();
			data = null;
			config = null;
			configinfo = null;

			if(clearerrors) General.ErrorLogger.Clear();

			General.WriteLogLine("Reloading game configuration...");
			configinfo = General.GetConfigurationInfo(options.ConfigFile);
			config = new GameConfiguration(configinfo.Configuration);
			General.Editing.UpdateCurrentEditModes();

			General.WriteLogLine("Reloading data resources...");
			data = new DataManager();
			if(!string.IsNullOrEmpty(filepathname)) 
			{
				DataLocation maplocation = new DataLocation(DataLocation.RESOURCE_WAD, filepathname, options.StrictPatches, false, false, null);
				data.Load(configinfo.Resources, options.Resources, maplocation);
			}
			else 
			{
				data.Load(configinfo.Resources, options.Resources);
			}

			map.UpdateConfiguration();

			grid.LinkBackground();

			General.Plugins.ReloadResources();

			if(General.Editing.Mode != null)
			{
				General.Editing.Mode.OnReloadResources();

				General.MainWindow.CheckEditModeButton(General.Editing.Mode.EditModeButtonName); 
			}

			LoadACS();

			if (runprepostcommands && !string.IsNullOrWhiteSpace(options.ReloadResourcePostCommand.Commands))
			{
				if (!ExecuteExternalCommand(options.ReloadResourcePostCommand))
				{
					General.WriteLogLine("Failed to execute the reload resource post command successfully.");
				}
			}

			General.MainWindow.DisplayStatus(oldstatus);
			Cursor.Current = oldcursor;
		}

		public bool ExecuteExternalCommand(ExternalCommandSettings cmdsettings, string arguments = "")
		{
			string filename;

			do
			{
				filename = Path.ChangeExtension(Path.GetTempFileName(), ".cmd");
			}
			while (File.Exists(filename));

			File.WriteAllText(filename, cmdsettings.Commands);
			
			ProcessStartInfo startinfo = new ProcessStartInfo();
			startinfo.FileName = "cmd.exe";
			startinfo.Arguments = "/C " + filename + " " + arguments;
			if(!string.IsNullOrWhiteSpace(cmdsettings.WorkingDirectory))
				startinfo.WorkingDirectory = cmdsettings.WorkingDirectory;

			RunExternalCommandForm f = new RunExternalCommandForm(startinfo, cmdsettings);
			f.ShowDialog();

			File.Delete(filename);

			return f.DialogResult == DialogResult.OK;
		}

		[BeginAction("mapoptions")]
		internal void ShowMapOptions() 
		{
			General.Editing.DisengageVolatileMode();

			MapOptionsForm optionsform = new MapOptionsForm(options, false);
			if(optionsform.ShowDialog(General.MainWindow) == DialogResult.OK) 
			{

				data.Dispose();

				General.ErrorLogger.Clear();

				this.options = optionsform.Options;

				General.WriteLogLine("Loading game configuration \"" + options.ConfigFile + "\"...");
				configinfo = General.GetConfigurationInfo(options.ConfigFile);
				Type oldiotype = io.GetType();

				if(oldiotype == typeof(DoomMapSetIO) && configinfo.FormatInterface != "doommapsetio")
				{
					foreach(Thing t in General.Map.Map.Things) t.TranslateToUDMF();
				}

				if (oldiotype == typeof(DoomMapSetIO) || oldiotype == typeof(HexenMapSetIO))
				{
					foreach (Thing t in General.Map.map.Things)
						t.UpdateRawFlagsFromFlags();

					foreach (Linedef ld in General.Map.Map.Linedefs)
						ld.UpdateRawFlagsFromFlags();
				}

				config = new GameConfiguration(configinfo.Configuration);
				configinfo.ApplyDefaults(config);
				General.Editing.UpdateCurrentEditModes();

				General.WriteLogLine("Initializing map format interface " + config.FormatInterface + "...");
				io = MapSetIO.Create(config.FormatInterface, tempwadreader.WadFile, this);

				if(oldiotype != io.GetType())
					RemoveUnneededLumps(tempwadreader.WadFile, TEMP_MAP_HEADER, false);

				CreateRequiredLumps(tempwadreader.WadFile, TEMP_MAP_HEADER);

				General.Plugins.MapReconfigure();

				if(oldiotype == typeof(UniversalMapSetIO) && !(io is UniversalMapSetIO)) 
				{
					foreach(Linedef l in General.Map.Map.Linedefs) l.TranslateFromUDMF();
					foreach(Thing t in General.Map.Map.Things) t.TranslateFromUDMF();
				} 
				else if(oldiotype == typeof(DoomMapSetIO))
				{
					if(io is UniversalMapSetIO)
					{
						foreach(Linedef l in General.Map.Map.Linedefs) l.TranslateToUDMF(oldiotype);
					}
					else if(io is HexenMapSetIO)
					{
						foreach(Thing t in General.Map.Map.Things) t.TranslateFromUDMF();
					}
				}
				else if(oldiotype != typeof(UniversalMapSetIO) && io is UniversalMapSetIO)
				{
					foreach(Linedef l in General.Map.Map.Linedefs) l.TranslateToUDMF(oldiotype);
					foreach(Thing t in General.Map.Map.Things) t.TranslateToUDMF();
				}

				if(oldiotype != typeof(DoomMapSetIO) && io is DoomMapSetIO)
				{
					
					foreach(Linedef l in General.Map.Map.Linedefs)
						for(int i = 0; i < l.Args.Length; i++) l.Args[i] = 0;
					foreach(Thing t in General.Map.Map.Things)
						for(int i = 0; i < t.Args.Length; i++) t.Args[i] = 0;
				}

				if ((oldiotype == typeof(DoomMapSetIO) || oldiotype == typeof(HexenMapSetIO)) && (io is DoomMapSetIO || io is HexenMapSetIO))
				{
					foreach (Thing t in General.Map.Map.Things)
						t.UpdateFlagsFromRawFlags();

					foreach (Linedef ld in General.Map.Map.Linedefs)
						ld.UpdateFlagsFromRawFlags();
				}

				map.UpdateCustomLinedefColors();

				ReloadResources(false, false);

				General.MainWindow.SetupInterface();
				General.MainWindow.UpdateThingsFilters();
				General.MainWindow.UpdateLinedefColorPresets();
				General.MainWindow.UpdateInterface();

				General.MainWindow.DisplayReady();
				General.MainWindow.RedrawDisplay();
			}

			optionsform.Dispose();
		}

		[BeginAction("thingsfilterssetup")]
		internal void ShowThingsFiltersSetup() 
		{
			new ThingsFiltersForm().ShowDialog(General.MainWindow);
		}

		[BeginAction("linedefcolorssetup")]
		internal void ShowLinedefColorsSetup()
		{
			new LinedefColorPresetsForm().ShowDialog(General.MainWindow);
		}

		public bool IsType(Type t) 
		{
			return io.GetType() == t;
		}

		[BeginAction("snapvertstogrid")]
		private void SnapSelectedMapElementsToGrid() 
		{
			ICollection<Vertex> verts = map.GetSelectedVertices(true);
			ICollection<Linedef> lines = map.GetSelectedLinedefs(true);
			ICollection<Thing> things = map.GetSelectedThings(true);

			Dictionary<int, Vertex> vertstosnap = new Dictionary<int, Vertex>(verts.Count);
			foreach(Vertex v in verts) vertstosnap.Add(v.Index, v);
			foreach(Linedef l in lines)
			{
				if(!vertstosnap.ContainsKey(l.Start.Index)) vertstosnap.Add(l.Start.Index, l.Start);
				if(!vertstosnap.ContainsKey(l.End.Index)) vertstosnap.Add(l.End.Index, l.End);
			}

			if(vertstosnap.Count == 0 && things.Count == 0) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Select any map element first!");
				return;
			}

			undoredo.CreateUndo("Snap map elements to grid");

			Cursor.Current = Cursors.AppStarting;

			int snappedverts = (vertstosnap.Count > 0 ? SnapVertices(vertstosnap.Values) : 0);

			int snappedthings = (things.Count > 0 ? SnapThings(things) : 0);

			List<string> message = new List<string>();
			if(snappedverts > 0) message.Add(snappedverts + " vertices");
			if(snappedthings > 0) message.Add(snappedthings + " things");

			if(message.Count > 0) 
			{
				General.Interface.DisplayStatus(StatusType.Info, "Snapped " + string.Join(" and ", message.ToArray()));


				General.Actions.InvokeAction("builder_clearselection");

				General.Map.Map.Update();

				General.Map.IsChanged = true;
			}
			else 
			{
				General.Interface.DisplayStatus(StatusType.Info, "Selected map elements were already on the grid.");

				undoredo.WithdrawUndo();
			}

			General.Editing.Mode.OnMapElementsChanged();

			General.Interface.RedrawDisplay();
			Cursor.Current = Cursors.Default;
		}

		internal bool SnapMapToGrid(double spacing, bool snapvertices = true, bool snapthings = true)
		{
			EditMode mode = General.Editing.Mode;
			if(mode == null || mode.Attributes.Volatile)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Finish the current editing gesture before snapping the map.");
				return false;
			}
			RectangleF bounds = RectangleF.FromLTRB(config.LeftBoundary, config.BottomBoundary, config.RightBoundary, config.TopBoundary);
			GridSnapPlan plan = GridSnapPlan.Create(snapvertices ? map.Vertices : Enumerable.Empty<Vertex>(),
				snapthings ? map.Things.Where(thing => thing.Type != config.Start3DModeThingType) : Enumerable.Empty<Thing>(),
				spacing, grid.GridRotate, new Vector2D(grid.GridOriginX, grid.GridOriginY), bounds);
			string gridname = spacing.ToString(System.Globalization.CultureInfo.InvariantCulture) + " MP";
			if(!plan.HasChanges)
			{
				General.Interface.DisplayStatus(StatusType.Info, "Map elements are already on the " + gridname + " grid.");
				return false;
			}
			undoredo.CreateUndo("Snap map to " + gridname + " grid");
			Cursor previous = Cursor.Current;
			Cursor.Current = Cursors.WaitCursor;
			try
			{
				ApplyGridSnapPlan(plan);
				IsChanged = true;
				mode.OnMapElementsChanged();
				General.Interface.RefreshInfo();
				General.Interface.RedrawDisplay();
				General.Interface.DisplayStatus(StatusType.Action, "Snapped " + plan.Vertices.Count + " vertices and "
					+ plan.Things.Count + " objects to the " + gridname + " grid.");
				return true;
			}
			finally { Cursor.Current = previous; }
		}

		internal void ApplyGridSnapPlan(GridSnapPlan plan)
		{
			if(!plan.HasChanges) return;
			if(plan.Vertices.Count > 0) SnapVertices(plan.Vertices.Keys, plan.Vertices);
			foreach(KeyValuePair<Thing, Vector2D> move in plan.Things) move.Key.Move(move.Value);
			if(plan.Vertices.Count > 0) map.Update();
			IEnumerable<Thing> affectedthings = plan.Vertices.Count > 0 ? map.Things : plan.Things.Keys;
			foreach(Thing thing in affectedthings) thing.DetermineSector();
			thingsfilter.Update();
		}

		private int SnapVertices(IEnumerable<Vertex> verts, Dictionary<Vertex, Vector2D> positions = null)
		{
			int snappedCount = 0;
			List<Vertex> movedVerts = new List<Vertex>();
			HashSet<Linedef> movedLines = new HashSet<Linedef>();

			foreach(Vertex v in verts) 
			{
				Vector2D pos = v.Position;
				if(positions == null) v.SnapToGrid();
				else v.Move(positions[v]);

				if(v.Position.x != pos.x || v.Position.y != pos.y) 
				{
					snappedCount++;
					movedVerts.Add(v);
					foreach(Linedef l in v.Linedefs) 
					{
						movedLines.Add(l);
					}
				}
			}

			RectangleF area = MapSet.CreateArea(General.Map.Map.Vertices);
			BlockMap<BlockEntry> blockmap = new BlockMap<BlockEntry>(area);
			blockmap.AddVerticesSet(General.Map.Map.Vertices);

			foreach(Vertex v in movedVerts) 
			{
				if(v.IsDisposed) continue;
				BlockEntry block = blockmap.GetBlockAt(v.Position);
				if(block == null) continue;

				foreach(Vertex blockVert in block.Vertices) 
				{
					if(blockVert.IsDisposed || blockVert.Index == v.Index || blockVert.Position != v.Position)
						continue;

					foreach(Linedef l in blockVert.Linedefs) 
					{
						movedLines.Add(l);
					}
					v.Join(blockVert);
					break;
				}
			}

			General.Map.Map.Update(true, false);

			General.Map.Map.BeginAddRemove();
			MapSet.RemoveLoopedLinedefs(movedLines);
			MapSet.JoinOverlappingLines(movedLines);
			General.Map.Map.EndAddRemove();

			List<Sector> changedSectors = new List<Sector>();
			foreach(Linedef l in movedLines) 
			{
				if(l == null || l.IsDisposed) continue;
				if(l.Front != null && l.Front.Sector != null && !changedSectors.Contains(l.Front.Sector))
					changedSectors.Add(l.Front.Sector);
				if(l.Back != null && l.Back.Sector != null && !changedSectors.Contains(l.Back.Sector))
					changedSectors.Add(l.Back.Sector);
			}

			General.Map.Map.Update(false, true);

			foreach(Sector s in changedSectors) 
			{
				if(s.BBox.IsEmpty) 
				{
					s.Dispose();
				} 
				else if(s.Sidedefs.Count < 3) 
				{
					bool merged = false;
					foreach(Sidedef side in s.Sidedefs) 
					{
						if(side.Other != null && side.Other.Sector != null) 
						{
							s.Join(side.Other.Sector);
							merged = true;
							break;
						}
					}

					if(!merged) s.Dispose();
				}
			}

			return snappedCount;
		}

		private static int SnapThings(IEnumerable<Thing> things)
		{
			int snappedCount = 0;

			foreach(Thing t in things) 
			{
				Vector2D pos = t.Position;
				t.SnapToGrid();
				if(t.Position.x != pos.x || t.Position.y != pos.y) snappedCount++;
			}

			return snappedCount;
		}

		public void GridVisibilityChanged()
		{
			renderer2d.GridVisibilityChanged();
		}

		/// <summary>
		/// This forces the "changed" variable to "false", which is normally not possible when setting the "IsChanged" property.
		/// USE WITH CARE! This should only be used in very specific circumstances, where the "IsChanged" property is set to true
		/// because of internal behavior
		/// </summary>
		internal void ForceMapIsChangedFalse()
		{
			changed = false;
			General.MainWindow.UpdateMapChangedStatus();
		}

		#endregion
	}
}
