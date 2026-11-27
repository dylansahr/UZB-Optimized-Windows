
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
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data.Scripting;
using CodeImp.DoomBuilder.GZBuilder.Data;
using CodeImp.DoomBuilder.GZBuilder.Models;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Windows;
using CodeImp.DoomBuilder.ZDoom;
using Matrix = CodeImp.DoomBuilder.Rendering.Matrix;
using CodeImp.DoomBuilder.Controls;
using CodeImp.DoomBuilder.Dehacked;
using System.Diagnostics;

#endregion

namespace CodeImp.DoomBuilder.Data
{
	public sealed class DataManager
	{
		#region ================== Constants
		
		public const string INTERNAL_PREFIX = "internal:";
		public const int CLASIC_IMAGE_NAME_LENGTH = 8;
		private const int MAX_SKYTEXTURE_SIZE = 2048;
		internal static readonly char[] CATEGORY_SPLITTER = { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar };

		private long UNKNOWN_THING;
		private long MISSING_THING;
		
		#endregion

		#region ================== Variables
		
		private List<DataReader> containers;
		private DataReader currentreader;
		
		private Playpal palette;
		private ColorMap mainColormap;

		private Dictionary<long, ImageData> textures;
		private Dictionary<long, long> texturenamesshorttofull;
		private List<string> texturenames;
		private Dictionary<long, ImageData> flats;
		private HashSet<ImageData> usedtextureimages;
		private HashSet<ImageData> usedflatimages;
		private MapSet usedtexturemap;
		private long usedtexturechangeversion = -1;
		private Dictionary<long, long> flatnamesshorttofull;
		private Dictionary<long, long> flatnamesfulltoshort;
		private List<string> flatnames;
		private Dictionary<long, ImageData> sprites;
		private List<MatchingTextureSet> texturesets;
		private List<ResourceTextureSet> resourcetextures;
		private AllTextureSet alltextures;
		private AllTextureSet walltextureset;
		private AllTextureSet flattextureset;

		private Dictionary<int, ModelData> modeldefentries;
		private Dictionary<int, DynamicLightData> gldefsentries;
		private MapInfo mapinfo;
		private Dictionary<string, KeyValuePair<int, int>> reverbs;
		private Dictionary<long, GlowingFlatData> glowingflats;
		private Dictionary<string, SkyboxInfo> skyboxes; 
		private string[] soundsequences;
		private string[] terrainnames; 
		private string[] damagetypes;
		private Dictionary<string, PixelColor> knowncolors;
		private CvarsCollection cvars;
		private Dictionary<int, PixelColor> lockcolors;
		private Dictionary<int, int> lockableactions;
		private Dictionary<int, AmbientSoundInfo> ambientsounds;

		private Dictionary<ScriptType, HashSet<ScriptResource>> scriptresources;

		private readonly object syncobject = new object();
		private Queue<ImageData> imageque;
		private Queue<ImageData> priorityimageque;
		private Queue<ImageData> visibleimageque;
		private Stack<ImageData> immediateimageque;
		private HashSet<ImageData> visibleimagequeueset;
		private HashSet<ImageData> immediateimagequeueset;
		private HashSet<ImageData> activelyloadingimages;
		private bool backgroundloaderstopping;
		private long imageloadcompletionversion;
		private Thread[] backgroundloader;
		private bool resourcessuspended;
		private readonly bool analysisOnly;
		private int visualtextureuploadbudget = -1;
		private long visualtextureuploadpixelbudget = -1;
		private int visualtextureuploadsstarted;
		
		private ImageData missingtexture3d;
		private ImageData unknowntexture3d;
		private UnknownImage unknownimage;
		private ImageData hourglass3d;
		private ImageData crosshair;
		private ImageData crosshairbusy;
		private Dictionary<string, long> internalspriteslookup;
		private ImageData whitetexture;
		private ImageData blacktexture;
		private ImageData thingtexture;

		private ImageData foldertexture;
		private ImageData folderuptexture;

		private CubeTexture skybox;

		private ImageData[] commenttextures;
		
		private DecorateParser decorate;
        private ZScriptParser zscript;
		private LuaParser lua;
		private SOCParser soc;
		private Dictionary<string, ActorStructure> zdoomclasses;
		private List<ThingCategory> thingcategories;
		private Dictionary<int, ThingTypeInfo> thingtypes;

		private DehackedParser dehacked;
		
		private bool isdisposed;

		#endregion

		#region ================== Properties

		internal Dictionary<int, ModelData> ModeldefEntries { get { return modeldefentries; } }
		internal Dictionary<int, DynamicLightData> GldefsEntries { get { return gldefsentries; } }
		public MapInfo MapInfo { get { return mapinfo; } }
		public Dictionary<string, KeyValuePair<int, int>> Reverbs { get { return reverbs; } }
		public Dictionary<long, GlowingFlatData> GlowingFlats { get { return glowingflats; } }
		public string[] SoundSequences { get { return soundsequences; } }
		public string[] TerrainNames { get { return terrainnames; } }
		public string[] DamageTypes { get { return damagetypes; } }
		public Dictionary<string, PixelColor> KnownColors { get { return knowncolors; } }
		internal Dictionary<ScriptType, HashSet<ScriptResource>> ScriptResources { get { return scriptresources; } }
		internal CvarsCollection CVars { get { return cvars; } }
		public Dictionary<int, PixelColor> LockColors { get { return lockcolors; } }
		public Dictionary<int, int> LockableActions { get { return lockableactions; } }
		public Dictionary<int, AmbientSoundInfo> AmbientSounds { get { return ambientsounds; } }

		internal IEnumerable<DataReader> Containers { get { return containers; } }

		public Playpal Palette { get { return palette; } }
		public ColorMap MainColorMap { get { return mainColormap; } }		
		public ICollection<ImageData> Textures { get { return textures.Values; } }
		public ICollection<ImageData> Flats { get { return flats.Values; } }
		public List<string> TextureNames { get { return texturenames; } }
		public List<string> FlatNames { get { return flatnames; } }
		public bool IsDisposed { get { return isdisposed; } }
		public ImageData MissingTexture3D { get { return missingtexture3d; } }
		public ImageData UnknownTexture3D { get { return unknowntexture3d; } }
        public ImageData UnknownImage {  get { return unknownimage; } }
		public ImageData Hourglass3D { get { return hourglass3d; } }
		public ImageData Crosshair3D { get { return crosshair; } }
		public ImageData CrosshairBusy3D { get { return crosshairbusy; } }
        public Texture LoadingTexture { get; private set; }
        public Texture FailedTexture { get; private set; }
        public ImageData WhiteTexture { get { return whitetexture; } }
		public ImageData BlackTexture { get { return blacktexture; } }
		public ImageData ThingTexture { get { return thingtexture; } }
		internal ImageData FolderTexture { get { return foldertexture; } }
		internal ImageData FolderUpTexture { get { return folderuptexture; } }
		public ImageData[] CommentTextures { get { return commenttextures; } }
		internal CubeTexture SkyBox { get { return skybox; } }
		public long ImageLoadCompletionVersion { get { return imageloadcompletionversion; } }
		public List<ThingCategory> ThingCategories { get { return thingcategories; } }
		public ICollection<ThingTypeInfo> ThingTypes { get { return thingtypes.Values; } }
		public DecorateParser Decorate { get { return decorate; } }
        public ZScriptParser ZScript { get { return zscript; } }
		internal ICollection<MatchingTextureSet> TextureSets { get { return texturesets; } }
		internal ICollection<ResourceTextureSet> ResourceTextureSets { get { return resourcetextures; } }
		internal AllTextureSet AllTextureSet { get { return alltextures; } }
		internal AllTextureSet WallTextureSet { get { return walltextureset; } }
		internal AllTextureSet FlatTextureSet { get { return flattextureset; } }
		
		public bool IsLoading
		{
			get
			{
				if(imageque == null) return false;
				lock(syncobject)
					return imageque != null && (immediateimageque.Count > 0 || visibleimageque.Count > 0
						|| priorityimageque.Count > 0 || imageque.Count > 0 || activelyloadingimages.Count > 0);
			}
		}

        internal const float DOOM_PIXEL_RATIO = 1.2f;

        public float VerticalViewStretch
        {
            get
            {
                if (mapinfo == null)
                    return DOOM_PIXEL_RATIO;
                return mapinfo.PixelRatio;
            }
        }

        public float InvertedVerticalViewStretch
        {
            get
            {
                return 1.0f / VerticalViewStretch;
            }
        }

        #endregion

        #region ================== Constructor / Disposer

        internal DataManager(bool analysisOnly = false)
		{
			this.analysisOnly = analysisOnly;
			if(!analysisOnly)
			{
				FailedTexture = new Texture(General.Map.Graphics, Properties.Resources.Failed);
				LoadingTexture = new Texture(General.Map.Graphics, Properties.Resources.Hourglass);
			}

            whitetexture = new ResourceImage("CodeImp.DoomBuilder.Resources.White.png") { UseColorCorrection = false };
			blacktexture = new ResourceImage("CodeImp.DoomBuilder.Resources.Black.png") { UseColorCorrection = false };
			unknownimage = new UnknownImage();

			foldertexture = new ResourceImage("CodeImp.DoomBuilder.Resources.Folder96.png") { UseColorCorrection = false };
			folderuptexture = new ResourceImage("CodeImp.DoomBuilder.Resources.Folder96Up.png") { UseColorCorrection = false };

			commenttextures = new ImageData[]
			                  {
				                  new ResourceImage("CodeImp.DoomBuilder.Resources.CommentRegular.png") { UseColorCorrection = false },
								  new ResourceImage("CodeImp.DoomBuilder.Resources.CommentInfo.png") { UseColorCorrection = false },
								  new ResourceImage("CodeImp.DoomBuilder.Resources.CommentQuestion.png") { UseColorCorrection = false },
								  new ResourceImage("CodeImp.DoomBuilder.Resources.CommentProblem.png") { UseColorCorrection = false },
								  new ResourceImage("CodeImp.DoomBuilder.Resources.CommentSmile.png") { UseColorCorrection = false },
			                  };
		}
		
		internal void Dispose()
		{
			if(!isdisposed)
			{
				Unload();
				missingtexture3d?.Dispose();
				missingtexture3d = null;
				unknowntexture3d?.Dispose();
				unknowntexture3d = null;
				hourglass3d?.Dispose();
				hourglass3d = null;
				crosshair?.Dispose();
				crosshair = null;
				crosshairbusy?.Dispose();
				crosshairbusy = null;
				whitetexture.Dispose();
				whitetexture = null;
				blacktexture.Dispose();
				blacktexture = null;
				thingtexture?.Dispose();
				thingtexture = null;
				unknownimage.Dispose();
				unknownimage = null;
				foldertexture.Dispose();
				foldertexture = null;
				folderuptexture.Dispose();
				folderuptexture = null;
				for(int i = 0; i < commenttextures.Length; i++)
				{
					commenttextures[i].Dispose();
					commenttextures[i] = null;
				}
				commenttextures = null;
				if(skybox != null)
				{
					skybox.Dispose();
					skybox = null;
				}
				
				isdisposed = true;
			}
		}

		#endregion

		#region ================== Loading / Unloading

		internal void Load(DataLocationList configlist, DataLocationList maplist, DataLocation maplocation)
		{
			DataLocationList configlistcopy = new DataLocationList(configlist);
			DataLocationList maplistcopy = new DataLocationList(maplist);

			configlistcopy.Remove(maplocation);
			maplistcopy.Remove(maplocation);
			maplistcopy.Add(maplocation);

			Load(configlistcopy, maplistcopy);
		}

		internal void Load(DataLocationList configlist, DataLocationList maplist)
		{
			Stopwatch loadwatch = Stopwatch.StartNew();
			Dictionary<long, ImageData> texturesonly = new Dictionary<long, ImageData>();
			Dictionary<long, ImageData> colormapsonly = new Dictionary<long, ImageData>();
			Dictionary<long, ImageData> flatsonly = new Dictionary<long, ImageData>();

			containers = new List<DataReader>();
			textures = new Dictionary<long, ImageData>();
			flats = new Dictionary<long, ImageData>();
			usedtextureimages = new HashSet<ImageData>();
			usedflatimages = new HashSet<ImageData>();
			usedtexturemap = null;
			usedtexturechangeversion = -1;
			sprites = new Dictionary<long, ImageData>();
			texturenames = new List<string>();
			flatnames = new List<string>();
			texturenamesshorttofull = new Dictionary<long, long>();
			flatnamesshorttofull = new Dictionary<long, long>();
			flatnamesfulltoshort = new Dictionary<long, long>();
			imageque = new Queue<ImageData>();
			priorityimageque = new Queue<ImageData>();
			visibleimageque = new Queue<ImageData>();
			immediateimageque = new Stack<ImageData>();
			visibleimagequeueset = new HashSet<ImageData>();
			immediateimagequeueset = new HashSet<ImageData>();
			activelyloadingimages = new HashSet<ImageData>();
			texturesets = new List<MatchingTextureSet>();
			thingcategories = General.Map.Config.GetThingCategories();
			thingtypes = General.Map.Config.GetThingTypes();

			modeldefentries = new Dictionary<int, ModelData>();
			gldefsentries = new Dictionary<int, DynamicLightData>();
			reverbs = new Dictionary<string, KeyValuePair<int, int>>(StringComparer.Ordinal);
			glowingflats = new Dictionary<long, GlowingFlatData>();
			skyboxes = new Dictionary<string, SkyboxInfo>(StringComparer.Ordinal);
			soundsequences = new string[0];
			terrainnames = new string[0];
			scriptresources = new Dictionary<ScriptType, HashSet<ScriptResource>>();
			damagetypes = new string[0];
			knowncolors = new Dictionary<string, PixelColor>(StringComparer.OrdinalIgnoreCase);
			cvars = new CvarsCollection();
			ambientsounds = new Dictionary<int, AmbientSoundInfo>();

			foreach(DefinedTextureSet ts in General.Map.ConfigSettings.TextureSets)
				texturesets.Add(new MatchingTextureSet(ts));
			
			texturesets.Sort();
			
			alltextures = new AllTextureSet();
			walltextureset = new AllTextureSet();
			flattextureset = new AllTextureSet();
			resourcetextures = new List<ResourceTextureSet>();
			
			General.MainWindow.DisplayLoadingProgress("Opening resource containers...");
			DataLocationList locations = DataLocationList.Combined(configlist, maplist);
			string prevofficialiwad = string.Empty;
			foreach(DataLocation dl in locations)
			{
				DataReader c = null;


				try
				{
					switch (dl.type)
					{

						case DataLocation.RESOURCE_WAD:
							c = new WADReader(dl, General.Map.Config, true);
							if (((WADReader)c).WadFile.IsOfficialIWAD)
							{
								if (!string.IsNullOrEmpty(prevofficialiwad))
									General.ErrorLogger.Add(ErrorType.Warning, "Using more than one official IWAD as a resource is not recommended. Consider removing \"" + prevofficialiwad + "\" or \"" + dl.GetDisplayName() + "\".");
								prevofficialiwad = dl.GetDisplayName();
							}
							break;

						case DataLocation.RESOURCE_DIRECTORY:
							c = new DirectoryReader(dl, General.Map.Config, true);
							break;

						case DataLocation.RESOURCE_PK3:
							c = new PK3Reader(dl, General.Map.Config, true);
							break;
					}
				}
				catch (Exception e)
				{
					General.ErrorLogger.Add(ErrorType.Error, "Unable to load resources from location \"" + dl.location + "\". Please make sure the location is accessible and not in use by another program. The resources will now be loaded with this location excluded. You may reload the resources to try again.\n" + e.GetType().Name + " when creating data reader: " + e.Message);
					General.WriteLogLine(e.StackTrace);
					continue;
				}

				if(c != null)
				{
					containers.Add(c);
					resourcetextures.Add(c.TextureSet);
				}
			}
			General.WriteLogLine("Resource load timing: containers " + loadwatch.ElapsedMilliseconds + " ms");
			long imagesstart = loadwatch.ElapsedMilliseconds;
			General.MainWindow.DisplayLoadingProgress("Indexing textures, flats, and sprites...");

			LoadX11R6RGB();
			LoadPalette();
			LoadMainColorMap();
			Dictionary<string, TexturesParser> cachedparsers = new Dictionary<string, TexturesParser>();
			int texcount = LoadTextures(texturesonly, texturenamesshorttofull, cachedparsers);
			int flatcount = LoadFlats(flatsonly, flatnamesshorttofull, cachedparsers);
			int colormapcount = LoadColormaps(colormapsonly);
			LoadSprites(cachedparsers);
			cachedparsers = null;
			General.WriteLogLine("Resource load timing: image definitions " + (loadwatch.ElapsedMilliseconds - imagesstart) + " ms");
			long definitionsstart = loadwatch.ElapsedMilliseconds;
			General.MainWindow.DisplayLoadingProgress("Parsing actor and game definitions...");

			LoadMapInfo(out Dictionary<int, string> spawnnums, out Dictionary<int, string> doomednums);
			LoadCvarInfo();
			LoadLockDefs();

			LoadDecalDefs();

			LoadExtraTextLumps();

			LoadDehackedThings();
            LoadZScriptThings();
            LoadDecorateThings();
			LoadLuaThings();
			LoadSOCThings();
			ApplyDehackedThings();
			FixRenamedDehackedSprites();
            int thingcount = ApplyZDoomThings(spawnnums, doomednums);
			int spritecount = analysisOnly ? 0 : LoadThingSprites();
			LoadInternalSprites();
			LoadInternalTextures();

			string mapname = General.Map.Options.LevelName.ToLowerInvariant();
			if (soc.MapHeaders.ContainsKey(mapname))
				mapinfo = soc.MapHeaders[mapname];

			LoadReverbs();
			LoadSndSeq();
			LoadSndInfo();
			if(!analysisOnly) LoadVoxels();
			General.MainWindow.DisplayReady();
			General.WriteLogLine("Resource load timing: actor and game definitions " + (loadwatch.ElapsedMilliseconds - definitionsstart) + " ms");
			long indexingstart = loadwatch.ElapsedMilliseconds;
			General.MainWindow.DisplayLoadingProgress("Finalizing resource indexes...");
			
			foreach(KeyValuePair<long, ImageData> t in colormapsonly)
			{
				textures.Add(t.Key, t.Value);
				texturenames.Add(t.Value.Name);
			}
			
			foreach(KeyValuePair<long, ImageData> t in texturesonly)
			{
				if(!textures.ContainsKey(t.Key))
				{
					textures.Add(t.Key, t.Value);

					if(t.Value.HasLongName) texturenames.Add(t.Value.ShortName);
					texturenames.Add(t.Value.Name);
				}
			}

			foreach(KeyValuePair<long, ImageData> f in flatsonly) 
			{
				flats.Add(f.Key, f.Value);

				if(f.Value.HasLongName) flatnames.Add(f.Value.ShortName);
				flatnames.Add(f.Value.Name);
			}

			if(General.Map.Config.MixTexturesFlats)
			{
				HashSet<string> texturenameslookup = new HashSet<string>(texturenames, StringComparer.Ordinal);

				foreach(KeyValuePair<long, ImageData> t in texturesonly) 
				{
					if(!flats.ContainsKey(t.Key)) 
					{
						flats.Add(t.Key, t.Value);

						if(t.Value.HasLongName) flatnames.Add(t.Value.ShortName);
						flatnames.Add(t.Value.Name);
					}
					else if(t.Value.TextureNamespace == TextureNamespace.TEXTURE)
					{
						flats[t.Key] = t.Value;
					}
				}

				foreach(KeyValuePair<long, long> t in texturenamesshorttofull)
					if(!flatnamesshorttofull.ContainsKey(t.Key)) flatnamesshorttofull.Add(t.Key, t.Value);

				flatnamesfulltoshort = flatnamesshorttofull.ToDictionary(t => t.Value, t => t.Key);

				foreach(KeyValuePair<long, ImageData> f in flatsonly) 
				{
					if(!textures.ContainsKey(f.Key)) 
					{
						textures.Add(f.Key, f.Value);

						if(f.Value.HasLongName && texturenameslookup.Add(f.Value.ShortName)) texturenames.Add(f.Value.ShortName);
						if(texturenameslookup.Add(f.Value.Name)) texturenames.Add(f.Value.Name);
					}
				}

				foreach(KeyValuePair<long, long> t in flatnamesshorttofull)
					if(!texturenamesshorttofull.ContainsKey(t.Key)) texturenamesshorttofull.Add(t.Key, t.Value);

				foreach(DataReader dr in containers)
					dr.TextureSet.MixTexturesAndFlats();
			}

			int hirestexcount = LoadHiResTextures();

			LoadAnimdefs();

			if(analysisOnly) return;

			LoadTerrain();
			
			texturenames.Sort();
			flatnames.Sort();

			Dictionary<string, int> actorsbyclass = CreateActorsByClassList();
			LoadModeldefs(actorsbyclass);
			foreach (Thing t in General.Map.Map.Things) t.UpdateCache();

			LoadGldefs(actorsbyclass);

			foreach (ThingCategory tc in thingcategories) tc.SortIfNeeded();

			General.Map.Data.UpdateUsedTextures();
			
			foreach(KeyValuePair<long, ImageData> img in textures)
			{
				foreach(MatchingTextureSet ms in texturesets)
					ms.AddTexture(img.Value);

				alltextures.AddTexture(img.Value);
				walltextureset.AddTexture(img.Value);
			}
			
			foreach(KeyValuePair<long, ImageData> img in flats)
			{
				foreach(MatchingTextureSet ms in texturesets)
					ms.AddFlat(img.Value);
				
				alltextures.AddFlat(img.Value);
				flattextureset.AddFlat(img.Value);
			}

			SetupSkybox();

            ImageSelectorPanel.ClearCachedPreviews();
			
			QueueUsedImagesForLoading();

			StartBackgroundLoader();
			General.WriteLogLine("Resource load timing: indexing and map setup " + (loadwatch.ElapsedMilliseconds - indexingstart)
				+ " ms; total " + loadwatch.ElapsedMilliseconds + " ms");
			
			General.WriteLogLine("Loaded " + texcount + " textures, " + flatcount + " flats, " + hirestexcount + " hires textures, " +
				colormapcount + " colormaps, " + spritecount + " sprites, " + 
				thingcount + " decorate things, " + modeldefentries.Count + " model/voxel definitions, " + 
				gldefsentries.Count + " dynamic light definitions, " + 
				glowingflats.Count + " glowing flat definitions, " + skyboxes.Count + " skybox definitions, " +
				reverbs.Count + " sound environment definitions");

			if (General.ErrorLogger.HasChanged)
			{
				string key = Actions.Action.GetShortcutKeyDesc(General.Actions.GetActionByName("builder_showerrors").ShortcutKey);
				string keymessage = "";

				if (!string.IsNullOrEmpty(key))
					keymessage = $" ({key})";

				if (General.ErrorLogger.IsWarningAdded)
					General.ToastManager.ShowToast("resourcewarningsanderrors", ToastType.WARNING, ToastManager.TITLE_WARNING, $"There were warnings while loading the resources. Please review the messages in the Warnings and Errors window{keymessage}.", "There were warnings while loading the resources.");
				else if(General.ErrorLogger.IsErrorAdded)
					General.ToastManager.ShowToast("resourcewarningsanderrors", ToastType.ERROR, ToastManager.TITLE_ERROR, $"There were errors while loading the resources. Please review the messages in the Warnings and Errors window{keymessage}.", "There were errors while loading the resources.");
			}
		}
		
		private void Unload()
		{
			StopBackgroundLoader();
			
			decorate?.Dispose();
			
			foreach(KeyValuePair<long, ImageData> i in textures) i.Value.Dispose();
			foreach(KeyValuePair<long, ImageData> i in flats) i.Value.Dispose();
			foreach(KeyValuePair<long, ImageData> i in sprites) i.Value.Dispose();
			palette = null;

			foreach(ModelData md in modeldefentries.Values) md.Dispose();
		
			foreach(DataReader c in containers) c.Dispose();
			containers.Clear();
			
			decorate = null;
			containers = null;
			textures = null;
			flats = null;
			usedtextureimages = null;
			usedflatimages = null;
			usedtexturemap = null;
			sprites = null;
			modeldefentries = null;
			gldefsentries = null;
			reverbs = null;
			glowingflats = null;
			skyboxes = null;
			soundsequences = null;
			terrainnames = null;
			scriptresources = null;
			damagetypes = null;
			knowncolors = null;
			cvars = null;
			texturenames = null;
			flatnames = null;
			imageque = null;
			priorityimageque = null;
			mapinfo = null;
		}
		
#endregion
		
#region ================== Suspend / Resume

		internal void Suspend()
		{
			if(resourcessuspended)
			{
				General.WriteLogLine("Data resources are already suspended; ignoring duplicate suspend request");
				return;
			}

			resourcessuspended = true;
			List<DataReader> suspendedreaders = new List<DataReader>();

			try
			{
				StopBackgroundLoader(true);
				General.MainWindow.ProcessPriorityUIActions();

				foreach(DataReader d in containers)
				{
					General.WriteLogLine("Suspended data resource \"" + d.Location.location + "\"");
					if(!d.IsSuspended)
					{
						d.Suspend();
						suspendedreaders.Add(d);
					}
				}
			}
			catch
			{
				for(int i = suspendedreaders.Count - 1; i >= 0; i--)
				{
					try { suspendedreaders[i].Resume(); }
					catch(Exception e) { General.WriteLogLine("Failed to roll back data resource suspension: " + e.Message); }
				}

				resourcessuspended = false;
				StartBackgroundLoader();
				throw;
			}
		}

		internal void Resume()
		{
			if(!resourcessuspended)
			{
				General.WriteLogLine("Data resources are not suspended; ignoring unmatched resume request");
				return;
			}

			foreach(DataReader d in containers)
			{
				if(!d.IsSuspended) continue;

				try
				{
					General.WriteLogLine("Resumed data resource \"" + d.Location.location + "\"");
					d.Resume();
				}
				catch(Exception e)
				{
					General.ErrorLogger.Add(ErrorType.Error, "Unable to load resources from location \"" + d.Location.location + "\". Please make sure the location is accessible and not in use by another program. The resources will now be loaded with this location excluded. You may reload the resources to try again.\n" + e.GetType().Name + " when resuming data reader: " + e.Message + ")");
					General.WriteLogLine(e.StackTrace);
				}
			}

			resourcessuspended = false;

			StartBackgroundLoader();
		}
		
#endregion

#region ================== Background Loading
		
		private void StartBackgroundLoader()
		{
			if(backgroundloader != null) StopBackgroundLoader();

			lock(syncobject) backgroundloaderstopping = false;

			General.WriteLogLine("Starting background resource loading...");
            int numThreads = Math.Min(Math.Max(Environment.ProcessorCount * 3 / 4, 2), 8);
            backgroundloader = new Thread[numThreads];
            for (int i = 0; i < numThreads; i++)
            {
				backgroundloader[i] = new Thread(BackgroundLoad)
				{
					Name = "Background Loader",
					IsBackground = true,
					Priority = ThreadPriority.BelowNormal
				};
				backgroundloader[i].Start();
            }
		}
		
		private void StopBackgroundLoader(bool preservependingloads = false)
		{
			General.WriteLogLine("Stopping background resource loading...");
			if(backgroundloader != null)
			{
				lock(syncobject)
				{
					backgroundloaderstopping = true;
					Monitor.PulseAll(syncobject);
				}

				foreach(Thread t in backgroundloader) t.Join();

				if(!preservependingloads)
				{
					while(immediateimageque.Count > 0)
					{
						ImageData img = immediateimageque.Pop();
						if(img.ImageState == ImageLoadState.Loading) img.ImageState = ImageLoadState.None;
						if(img.PreviewState == ImageLoadState.Loading) img.PreviewState = ImageLoadState.None;
					}
					immediateimagequeueset.Clear();

					while(visibleimageque.Count > 0)
					{
						ImageData img = visibleimageque.Dequeue();
						if(img.ImageState == ImageLoadState.Loading) img.ImageState = ImageLoadState.None;
						if(img.PreviewState == ImageLoadState.Loading) img.PreviewState = ImageLoadState.None;
					}
					visibleimagequeueset.Clear();
					activelyloadingimages.Clear();

					while(priorityimageque.Count > 0)
					{
						ImageData img = priorityimageque.Dequeue();
						if(img.ImageState == ImageLoadState.Loading) img.ImageState = ImageLoadState.None;
						if(img.PreviewState == ImageLoadState.Loading) img.PreviewState = ImageLoadState.None;
					}

					while(imageque.Count > 0)
					{
						ImageData img = imageque.Dequeue();
						if(img.ImageState == ImageLoadState.Loading) img.ImageState = ImageLoadState.None;
						if(img.PreviewState == ImageLoadState.Loading) img.PreviewState = ImageLoadState.None;
					}
				}
				
				backgroundloaderstopping = false;
				backgroundloader = null;
				General.MainWindow.UpdateStatus();
			}
		}
		
		private void BackgroundLoad()
		{
			try
			{
				while (true)
				{
					ImageData image = null;
					bool priority = false;
					lock(syncobject)
					{
						while(!backgroundloaderstopping && immediateimageque.Count == 0 && visibleimageque.Count == 0
							&& priorityimageque.Count == 0 && imageque.Count == 0)
							Monitor.Wait(syncobject);

						if(backgroundloaderstopping) return;

						if(immediateimageque.Count > 0)
						{
							image = immediateimageque.Pop();
							immediateimagequeueset.Remove(image);
							priority = true;
						}
						else if(visibleimageque.Count > 0)
						{
							image = visibleimageque.Dequeue();
							visibleimagequeueset.Remove(image);
							priority = true;
						}
						else if(priorityimageque.Count > 0)
						{
							image = priorityimageque.Dequeue();
						}
						else
						{
							image = imageque.Dequeue();
						}

						if(image != null && !activelyloadingimages.Add(image)) image = null;
					}

					if(image == null) continue;

					Thread.CurrentThread.Priority = (priority ? ThreadPriority.Normal : ThreadPriority.BelowNormal);
					ImageData loadingimage = image;
					bool completionqueued = false;
					try
					{
						image.BackgroundLoadImage(() => CompleteImageLoad(loadingimage));
						completionqueued = true;
					}
					finally
					{
						if(!completionqueued)
							lock(syncobject) activelyloadingimages.Remove(image);
					}
                }
			}
			catch(ThreadInterruptedException) { }
		}

		private void CompleteImageLoad(ImageData image)
		{
			lock(syncobject)
			{
				activelyloadingimages.Remove(image);
				if(!image.IsDisposed && image.ImageState == ImageLoadState.Loading && priorityimageque != null)
				{
					priorityimageque.Enqueue(image);
					Monitor.PulseAll(syncobject);
				}
			}
		}
		
		internal void QueueLoadImage(ImageData img)
		{
			QueueLoadImage(img, false);
		}

		private void QueueLoadImage(ImageData img, bool priority)
		{
			if(img.ImageState == ImageLoadState.None)
			{
				img.ImageState = ImageLoadState.Loading;
                img.PreviewState = ImageLoadState.Loading;
                lock (syncobject)
                {
					if(priority) priorityimageque.Enqueue(img);
					else imageque.Enqueue(img);
					Monitor.PulseAll(syncobject);
                }
			}
		}

		internal void QueueLoadVisibleImage(ImageData img)
		{
			if(img == null || img.IsDisposed || img.ImageState == ImageLoadState.Ready) return;
			img.PrioritizeUICompletion();

			lock(syncobject)
			{
				if(img.ImageState == ImageLoadState.None)
				{
					img.ImageState = ImageLoadState.Loading;
					img.PreviewState = ImageLoadState.Loading;
				}

				if(img.ImageState == ImageLoadState.Loading
					&& !activelyloadingimages.Contains(img) && visibleimagequeueset.Add(img))
				{
					visibleimageque.Enqueue(img);
					Monitor.PulseAll(syncobject);
				}
			}
		}

		internal void QueueLoadImmediateImage(ImageData img)
		{
			if(img == null || img.IsDisposed || img.ImageState == ImageLoadState.Ready) return;
			img.PrioritizeUICompletion();

			lock(syncobject)
			{
				if(img.ImageState == ImageLoadState.None)
				{
					img.ImageState = ImageLoadState.Loading;
					img.PreviewState = ImageLoadState.Loading;
				}

				if(img.ImageState == ImageLoadState.Loading
					&& !activelyloadingimages.Contains(img) && immediateimagequeueset.Add(img))
				{
					immediateimageque.Push(img);
					Monitor.PulseAll(syncobject);
				}
			}
		}

		internal void NotifyImageLoadCompleted()
		{
			imageloadcompletionversion++;
		}

		private void QueueUsedImagesForLoading()
		{
			foreach(ImageData image in textures.Values)
				if(image.UsedInMap && !image.LoadFailed) QueueLoadImage(image, true);

			foreach(ImageData image in flats.Values)
				if(image.UsedInMap && !image.LoadFailed) QueueLoadImage(image, true);

			foreach(ImageData image in sprites.Values)
				if(image.UsedInMap && !image.LoadFailed) QueueLoadImage(image, true);

			var types = new HashSet<int>();
			foreach(Thing thing in General.Map.Map.Things)
			{
				if(!types.Add(thing.Type) || !thingtypes.TryGetValue(thing.Type, out ThingTypeInfo info)) continue;
				foreach(SpriteFrameInfo frame in info.SpriteFrame)
					if(sprites.TryGetValue(frame.SpriteLongName, out ImageData image) && !image.LoadFailed)
						QueueLoadImage(image, true);
			}
		}

		internal void BeginVisualTextureUploadFrame(int maximumuploads, long maximumpixels)
		{
			visualtextureuploadbudget = Math.Max(0, maximumuploads);
			visualtextureuploadpixelbudget = Math.Max(0L, maximumpixels);
			visualtextureuploadsstarted = 0;
		}

		internal void EndVisualTextureUploadFrame()
		{
			visualtextureuploadbudget = -1;
			visualtextureuploadpixelbudget = -1;
			visualtextureuploadsstarted = 0;
		}

		internal bool TryBeginTextureUpload(int width, int height)
		{
			if(visualtextureuploadbudget < 0) return true;
			if(visualtextureuploadbudget == 0) return false;

			long pixels = Math.Max(1L, (long)width * height);
			if(visualtextureuploadsstarted > 0 && pixels > visualtextureuploadpixelbudget) return false;

			visualtextureuploadbudget--;
			visualtextureuploadpixelbudget = Math.Max(0L, visualtextureuploadpixelbudget - pixels);
			visualtextureuploadsstarted++;
			return true;
		}

        internal void QueueLoadPreview(ImageData img)
        {
            if (img.PreviewState == ImageLoadState.None)
            {
                img.PreviewState = ImageLoadState.Loading;
                lock (syncobject)
                {
                    imageque.Enqueue(img);
					Monitor.PulseAll(syncobject);
                }
            }
        }

        internal bool ProcessModel(int type) 
		{
			if(modeldefentries[type].LoadState != ModelLoadState.None) return true;

			ModelLoader.Load(modeldefentries[type], containers);

			if(modeldefentries[type].Model != null) 
			{
				modeldefentries[type].LoadState = ModelLoadState.Ready;
				return true;
			}

			modeldefentries.Remove(type);
			return false;
		}

#endregion

#region ================== Palette

        private void LoadPalette()
		{
			for(int i = containers.Count - 1; i >= 0; i--)
			{
				palette = containers[i].LoadPalette();
				if(palette != null) break;
			}

			if(palette == null)
			{
				General.ErrorLogger.Add(ErrorType.Warning, "None of the loaded resources define a color palette. Did you forget to configure an IWAD for this game configuration?");
				palette = new Playpal();
			}
		}

        private void LoadMainColorMap() 
        {
	        for(int i = containers.Count - 1; i >= 0; i--)
	        {
		        mainColormap = containers[i].LoadMainColorMap(palette);
		        if(mainColormap != null) break;
	        }

	        if(mainColormap == null)
	        {
		        General.ErrorLogger.Add(ErrorType.Warning, "None of the loaded resources define a colormap. Did you forget to configure an IWAD for this game configuration?");
		        mainColormap = new ColorMap();
	        }
        }

#endregion

#region ================== Colormaps

		private int LoadColormaps(Dictionary<long, ImageData> list)
		{
			int counter = 0;

			foreach(DataReader dr in containers)
			{
				ICollection<ImageData> images = dr.LoadColormaps();
				if(images != null)
				{
					foreach(ImageData img in images)
					{
						list.Remove(img.LongName);
						list.Add(img.LongName, img);
						counter++;
					}
				}
			}

			return counter;
		}

		internal Stream GetColormapData(string pname)
		{
			for(int i = containers.Count - 1; i >= 0; i--)
			{
				Stream colormap = containers[i].GetColormapData(pname);
				if(colormap != null) return colormap;
			}

			return null;
		}

#endregion

#region ================== Textures

		private int LoadTextures(Dictionary<long, ImageData> list, Dictionary<long, long> nametranslation, Dictionary<string, TexturesParser> cachedparsers)
		{
			PatchNames pnames = new PatchNames();
			int counter = 0;

			foreach(DataReader dr in containers)
			{
				PatchNames newpnames = dr.LoadPatchNames();
				if(newpnames != null) pnames = newpnames;

				IEnumerable<ImageData> images = dr.LoadTextures(pnames, cachedparsers);
				if(images != null)
				{
					foreach(ImageData img in images)
					{
						list[img.LongName] = img;
						counter++;

						if(img.HasLongName) 
						{
							long longshortname = Lump.MakeLongName(Path.GetFileNameWithoutExtension(img.Name), false);
							nametranslation[longshortname] = img.LongName;
						} 
						else if(img is TextureImage && nametranslation.ContainsKey(img.LongName))
						{
							nametranslation.Remove(img.LongName);
						}
                    }
				}
			}
			
			return counter;
		}
		
		internal Stream GetPatchData(string pname, bool longname, ref string patchlocation)
		{
			for(int i = containers.Count - 1; i > -1; i--)
			{
				Stream patch = containers[i].GetPatchData(pname, longname, ref patchlocation);
				if(patch != null) return patch;
			}

			return null;
		}

		internal Stream GetTextureData(string pname, bool longname, ref string texturelocation)
		{
			for(int i = containers.Count - 1; i >= 0; i--)
			{
				Stream patch = containers[i].GetTextureData(pname, longname, ref texturelocation);
				if(patch != null) return patch;
			}

			return null;
		}
		
		public bool GetTextureExists(string name)
		{
			return GetTextureExists(Lump.MakeLongName(name));
		}
		
		public bool GetTextureExists(long longname)
		{
			return textures.ContainsKey(longname) || texturenamesshorttofull.ContainsKey(longname);
		}
		
		public ImageData GetTextureImage(string name)
		{
			long longname = Lump.MakeLongName(name);
			return GetTextureImage(longname);
		}
		
		public ImageData GetTextureImage(long longname)
		{
			if (textures.ContainsKey(longname))
				return textures[longname];
			if (texturenamesshorttofull.ContainsKey(longname)) return textures[texturenamesshorttofull[longname]];
			if (textures.ContainsKey(longname)) return textures[longname];

			return unknownimage;
		}

		internal Bitmap GetTextureBitmap(string name) { return GetTextureBitmap(name, out _); }
		internal Bitmap GetTextureBitmap(string name, out Vector2D scale)
		{
			ImageData img = GetTextureImage(name);
			if(img is UnknownImage && !General.Map.Config.MixTexturesFlats)
				img = GetFlatImage(name);

			if(!(img is UnknownImage))
			{
				img.LoadImageNow();
				if(!img.LoadFailed)
				{
					Bitmap texture = img.GetSkyboxBitmap();
                    lock (texture)
                    {
                        scale = new Vector2D((float)img.Width / texture.Width, (float)img.Height / texture.Height);
                    }
					return texture;
				}
			}
			
			scale = new Vector2D(1.0f, 1.0f);
			for(int i = containers.Count - 1; i >= 0; i--)
			{
				if (containers[i] is PK3StructuredReader reader)
				{
					string foundname = reader.FindFirstFile(name, true);
					if(string.IsNullOrEmpty(foundname)) continue;
					name = foundname;
				}
				else if(!(containers[i] is WADReader))
				{
					throw new NotImplementedException("Unsupported container type!");
				}

				if(!containers[i].FileExists(name)) continue;
				MemoryStream mem = containers[i].LoadFile(name);
				if(mem == null) continue;

				Bitmap bitmap = ImageDataFormat.TryLoadImage(mem, ImageDataFormat.DOOMPICTURE, General.Map.Data.Palette);
				if(bitmap != null) return bitmap;
			}

			return null;
		}

		public string GetFullTextureName(string name)
		{
			if(string.IsNullOrEmpty(name)) return name;
			if(Path.GetFileNameWithoutExtension(name) == name && name.Length > CLASIC_IMAGE_NAME_LENGTH) 
				name = name.Substring(0, CLASIC_IMAGE_NAME_LENGTH);
			long hash = MurmurHash2.Hash(name.Trim().ToUpperInvariant());

			if(textures.ContainsKey(hash) && (textures[hash] is TEXTURESImage || textures[hash] is HiResImage))
				return textures[hash].Name;
			if(texturenamesshorttofull.ContainsKey(hash)) return textures[texturenamesshorttofull[hash]].Name;
			if(textures.ContainsKey(hash)) return textures[hash].Name;
			return name;
		}

		internal long GetFullLongTextureName(long hash)
		{
			if(textures.ContainsKey(hash) && (textures[hash] is TEXTURESImage || textures[hash] is HiResImage))
				return hash;
			return (General.Map.Config.UseLongTextureNames && texturenamesshorttofull.ContainsKey(hash) ? texturenamesshorttofull[hash] : hash);
		}

		private void LoadInternalTextures()
		{
			missingtexture3d = LoadInternalTexture("MissingTexture3D.png");
			unknowntexture3d = LoadInternalTexture("UnknownTexture3D.png");
			thingtexture = LoadInternalTexture("ThingTexture2D.png");
			hourglass3d = LoadInternalTexture("Hourglass3D.png");
			crosshair = LoadInternalTexture("Crosshair.png");
			crosshairbusy = LoadInternalTexture("CrosshairBusy.png");

			thingtexture.UseColorCorrection = false;
		}

		private static ImageData LoadInternalTexture(string name)
		{
			ImageData result;
			string path = Path.Combine(General.TexturesPath, name);
			if(File.Exists(path))
			{
				result = new FileImage(name, path) { AllowUnload = false };
                result.LoadImageNow();
            }
            else
			{
				General.ErrorLogger.Add(ErrorType.Warning, "Unable to load editor texture \"" + name + "\". Using built-in one instead.");
				result = new ResourceImage("CodeImp.DoomBuilder.Resources." + name);
			}

			return result;
		}
		
#endregion

#region ================== Flats

		private int LoadFlats(Dictionary<long, ImageData> list, Dictionary<long, long> nametranslation, Dictionary<string, TexturesParser> cachedparsers)
		{
			int counter = 0;
			
			foreach(DataReader dr in containers)
			{
				IEnumerable<ImageData> images = dr.LoadFlats(cachedparsers);
				if(images != null)
				{
					foreach(ImageData img in images)
					{
						list[img.LongName] = img;
						counter++;

						if(img.HasLongName)
						{
							long longshortname = Lump.MakeLongName(Path.GetFileNameWithoutExtension(img.Name), false);
							nametranslation[longshortname] = img.LongName;
						} 
						else if(img is FlatImage && nametranslation.ContainsKey(img.LongName)) 
						{
							nametranslation.Remove(img.LongName);
						}
                    }
				}
			}

			return counter;
		}

		internal Stream GetFlatData(string pname, bool longname, ref string flatlocation)
		{
			for(int i = containers.Count - 1; i >= 0; i--)
			{
				Stream flat = containers[i].GetFlatData(pname, longname, ref flatlocation);
				if(flat != null) return flat;
			}

			return null;
		}

		public bool GetFlatExists(string name)
		{
			return GetFlatExists(Lump.MakeLongName(name));
		}

        public bool GetFlatExists(long longname)
        {
            if (flats.ContainsKey(longname))
                return true;

            return flatnamesshorttofull.ContainsKey(longname);
        }
		
		public ImageData GetFlatImage(string name)
		{
			long longname = Lump.MakeLongName(name);
			return GetFlatImage(longname);
		}

		public ImageData GetFlatImage(long longname)
		{
			if (flats.ContainsKey(longname) && (flats[longname] is TEXTURESImage || flats[longname] is HiResImage))
				return flats[longname];
			if (flatnamesshorttofull.ContainsKey(longname))
				return flats[flatnamesshorttofull[longname]];
			if (flats.ContainsKey(longname))
				return flats[longname];

			return unknownimage;
		}


		public string GetFullFlatName(string name)
		{
			if(Path.GetFileNameWithoutExtension(name) == name && name.Length > CLASIC_IMAGE_NAME_LENGTH)
				name = name.Substring(0, CLASIC_IMAGE_NAME_LENGTH);
			long hash = MurmurHash2.Hash(name.ToUpperInvariant());

			if(flats.ContainsKey(hash) && (flats[hash] is TEXTURESImage || flats[hash] is HiResImage))
				return flats[hash].Name;
			if(flatnamesshorttofull.ContainsKey(hash)) return flats[flatnamesshorttofull[hash]].Name;
			if(flats.ContainsKey(hash)) return flats[hash].Name;
			return name;
		}

		internal long GetFullLongFlatName(long hash)
		{
			if(flats.ContainsKey(hash) && (flats[hash] is TEXTURESImage || flats[hash] is HiResImage))
				return hash;
			return (General.Map.Config.UseLongTextureNames && flatnamesshorttofull.ContainsKey(hash) ? flatnamesshorttofull[hash] : hash);
		}

		internal long GetShortLongFlatName(long hash)
		{
			return (flatnamesfulltoshort.ContainsKey(hash) ? flatnamesfulltoshort[hash] : hash);
		}
		
#endregion

#region ================== mxd. HiRes textures

		private int LoadHiResTextures()
		{
			int counter = 0;

			foreach(DataReader dr in containers)
			{
				IEnumerable<HiResImage> hiresimages = dr.LoadHiResTextures();
				if(hiresimages != null)
				{
					foreach(HiResImage img in hiresimages)
					{
						
						long hash = GetFullLongTextureName(img.LongName);
						if(textures.ContainsKey(hash) && (hash == img.LongName || Path.GetFileNameWithoutExtension(textures[hash].Name).Length <= CLASIC_IMAGE_NAME_LENGTH))
						{
							HiResImage replacer = new HiResImage(img);
							replacer.ApplySettings(textures[hash]);
							textures[img.LongName] = replacer;

                            counter++;
						}

						hash = GetFullLongFlatName(img.LongName);
						if(flats.ContainsKey(hash) && (hash == img.LongName || Path.GetFileNameWithoutExtension(flats[hash].Name).Length <= CLASIC_IMAGE_NAME_LENGTH))
						{
							HiResImage replacer = new HiResImage(img);
							replacer.ApplySettings(flats[hash]);
							flats[img.LongName] = replacer;

                            counter++;
						}

						if(sprites.ContainsKey(img.LongName))
						{
							HiResImage replacer = new HiResImage(img);
							replacer.ApplySettings(sprites[img.LongName]);
							sprites[img.LongName] = replacer;

                            counter++;
						}

					}
				}
			}

			return counter;
		}

		internal Stream GetHiResTextureData(string name, ref string hireslocation)
		{
			for(int i = containers.Count - 1; i >= 0; i--)
			{
				Stream data = containers[i].GetHiResTextureData(name, ref hireslocation);
				if(data != null) return data;
			}

			return null;
		}

#endregion

#region ================== Sprites

		private int LoadSprites(Dictionary<string, TexturesParser> cachedparsers)
		{
			int counter = 0;
			
			foreach(DataReader dr in containers)
			{
				IEnumerable<ImageData> images = dr.LoadSprites(cachedparsers);
				if(images != null)
				{
					foreach(ImageData img in images)
					{
						sprites[img.LongName] = img;
						counter++;
					}
				}
			}
			
			return counter;
		}
		
		private int LoadThingSprites()
		{
			HashSet<string> spritenames = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> loadedspritenames = new HashSet<string>(StringComparer.Ordinal);
            for (int i = containers.Count-1; i >= 0; i--)
            {
                IEnumerable<string> result = containers[i].GetSpriteNames();
                if (result != null)
                {
                    result = result.Where(str => !loadedspritenames.Contains(str.Substring(0, 4)));
                    spritenames.UnionWith(result);
                    foreach (string spr in result)
                        loadedspritenames.Add(spr.Substring(0, 4));
                }
            }

			foreach(ImageData data in sprites.Values)
				if(WADReader.IsValidSpriteName(data.Name))
					spritenames.Add(data.Name);
			
			HashSet<string> voxelnames = new HashSet<string>(StringComparer.Ordinal);
			foreach(DataReader dr in containers)
			{
				IEnumerable<string> result = dr.GetVoxelNames();
				if(result != null) voxelnames.UnionWith(result);
			}
			
			var spriteframes = IndexSpriteNamesByPrefix(spritenames);
			var voxelframes = IndexSpriteNamesByPrefix(voxelnames);

			foreach(ThingTypeInfo ti in General.Map.Data.ThingTypes)
			{
				if(ti.Sprite.Length == 0 || ti.Sprite.Length > CLASIC_IMAGE_NAME_LENGTH) continue;
					
				bool isvoxel = ti.SetupSpriteFrame(spriteframes, voxelframes);

				if(isvoxel)
				{
					if(!sprites.ContainsKey(Lump.MakeLongName(ti.Sprite)))
					{
						VoxelImage image = new VoxelImage(ti.Sprite, ti.Sprite);

						sprites.Add(image.LongName, image);
                    }
				}
				else
				{
					foreach(SpriteFrameInfo info in ti.SpriteFrame)
					{
						ImageData image = null;

						if(!sprites.ContainsKey(info.SpriteLongName))
						{
							bool spritefound = false;
							if(!string.IsNullOrEmpty(info.Sprite))
							{
								for(int i = containers.Count - 1; i >= 0; i--)
								{
									if(containers[i].GetSpriteExists(info.Sprite))
									{
										spritefound = true;
										break;
									}
								}
							}

							if(spritefound)
							{
								image = new SpriteImage(info.Sprite);

								sprites.Add(info.SpriteLongName, image);
							}
							else
							{
                                if (!ti.Optional)
								    General.ErrorLogger.Add(ErrorType.Error, "Unable to find sprite lump \"" + info.Sprite + "\" used by actor \"" + ti.Title + "\":" + ti.Index + ". Forgot to include required resources?");
							}
						}
						else
						{
							image = sprites[info.SpriteLongName];
						}
                    }
				}
			}
			
			return sprites.Count;
		}

		private static Dictionary<string, List<string>> IndexSpriteNamesByPrefix(IEnumerable<string> names)
		{
			var index = new Dictionary<string, List<string>>(StringComparer.Ordinal);
			foreach(string name in names)
			{
				string prefix = name.Substring(0, 4);
				List<string> frames;
				if(!index.TryGetValue(prefix, out frames))
				{
					frames = new List<string>();
					index.Add(prefix, frames);
				}
				frames.Add(name);
			}
			return index;
		}
		
		internal Stream GetSpriteData(string pname, ref string spritelocation)
		{
			if(!string.IsNullOrEmpty(pname))
			{
				for(int i = containers.Count - 1; i >= 0; i--)
				{
					Stream spritedata = containers[i].GetSpriteData(pname, ref spritelocation);
					if(spritedata != null)
                        return spritedata;
				}
			}
			
			return null;
		}

		internal bool GetSpriteExists(string pname)
		{
			if(!string.IsNullOrEmpty(pname))
			{
				long longname = Lump.MakeLongName(pname);
				if(sprites.ContainsKey(longname)) return true;
				
				for(int i = containers.Count - 1; i >= 0; i--)
				{
					if(containers[i].GetSpriteExists(pname)) return true;
				}
			}
			
			return false;
		}
		
		private void LoadInternalSprites()
		{
			string name;
			string[] files = Directory.GetFiles(General.SpritesPath, "*.png", SearchOption.TopDirectoryOnly);
			internalspriteslookup = new Dictionary<string, long>(files.Length + 2);
			foreach(string spritefile in files)
			{
				ImageData img = new FileImage(Path.GetFileNameWithoutExtension(spritefile).ToLowerInvariant(), spritefile);
				img.LoadImageNow(false);
				img.AllowUnload = false;
				name = INTERNAL_PREFIX + img.Name;
				long hash = Lump.MakeLongName(name, true);
				sprites[hash] = img;
				internalspriteslookup[name] = hash;
			}
			

			name = INTERNAL_PREFIX + "unknownthing";
			UNKNOWN_THING = Lump.MakeLongName(name, true);
			if(!internalspriteslookup.ContainsKey(name))
			{
				ImageData img = new ResourceImage("CodeImp.DoomBuilder.Resources.UnknownThing.png")
				{
					AllowUnload = false
				};
				sprites[UNKNOWN_THING] = img;
				internalspriteslookup[name] = UNKNOWN_THING;
			}

			name = INTERNAL_PREFIX + "missingthing";
			MISSING_THING = Lump.MakeLongName(name, true);
			if(!internalspriteslookup.ContainsKey(name)) 
			{
				ImageData img = new ResourceImage("CodeImp.DoomBuilder.Resources.MissingThing.png")
				{
					AllowUnload = false
				};
				sprites[MISSING_THING] = img;
				internalspriteslookup[name] = MISSING_THING;
			}
		}
		
		public ImageData GetSpriteImage(string name)
		{
			if((name.Length > INTERNAL_PREFIX.Length) && name.ToLowerInvariant().StartsWith(INTERNAL_PREFIX))
			{
				string internalname = name.ToLowerInvariant();
				if(internalspriteslookup.ContainsKey(internalname))
					return sprites[internalspriteslookup[internalname]];

				ImageData img = sprites[UNKNOWN_THING];
                if (img != null)
                {
                    img.UsedInMap = true;
                }
                return img;
			}
			else
			{
				long longname = Lump.MakeLongName(name);

				if(sprites.ContainsKey(longname))
				{
					ImageData img = sprites[longname];
                    if (img != null)
                    {
                        img.UsedInMap = true;
                    }
                    return img;
                }
                else
				{
					bool spritefound = false;
					if(!string.IsNullOrEmpty(name))
					{
						for(int i = containers.Count - 1; i >= 0; i--)
						{
							if(containers[i].GetSpriteExists(name))
							{
								spritefound = true;
								break;
							}
						}
					}
					
					if(spritefound)
					{
						SpriteImage image = new SpriteImage(name);

						sprites.Add(longname, image);

                        if (image != null)
                        {
                            image.UsedInMap = true;
                        }
                        return image;
					}
					else
					{
						ImageData img = string.IsNullOrEmpty(name) ? sprites[UNKNOWN_THING] : sprites[MISSING_THING];
						
						sprites.Add(longname, img);

                        if (img != null)
                        {
                            img.UsedInMap = true;
                        }
                        return img; 
					}
				}
			}
		}

		internal IEnumerable<string> GetSpriteNames()
		{
			HashSet<string> result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

			foreach(DataReader reader in containers)
				result.UnionWith(reader.GetSpriteNames());

			return result;
		}
		
#endregion

#region ================== mxd. Voxels

		internal Stream GetVoxelData(string pname, ref string voxellocation)
		{
			if(!string.IsNullOrEmpty(pname))
			{
				for(int i = containers.Count - 1; i >= 0; i--)
				{
					Stream spritedata = containers[i].GetVoxelData(pname, ref voxellocation);
					if(spritedata != null) return spritedata;
				}
			}

			return null;
		}

#endregion

#region ================== Things
		
        private void LoadZScriptThings()
        {
            zscript = new ZScriptParser { OnInclude = LoadZScriptFromLocation };

            if (!string.IsNullOrEmpty(General.Map.Config.DecorateGames))
            {
                foreach (DataReader dr in containers)
                {
					Stopwatch t = new Stopwatch();
					t.Start();

					currentreader = dr;
                    foreach (TextResourceData data in dr.GetZScriptData("ZSCRIPT", false))
                    {
                        data.Stream.Seek(0, SeekOrigin.Begin);
                        zscript.Parse(data, true);

                        if (zscript.HasError)
                        {
                            zscript.LogError();
                            break;
                        }
					}

					DebugConsole.WriteLine(string.Format("Loading ZScript lumps from {0} took {1}ms", dr.Location.location, t.ElapsedMilliseconds));
                }

				Stopwatch t2 = new Stopwatch();
				t2.Start();
                zscript.Finalize();
				DebugConsole.WriteLine(string.Format("Finalizing ZScript lumps took {0}ms", t2.ElapsedMilliseconds));
				if (zscript.HasError)
                    zscript.LogError();

                scriptresources[zscript.ScriptType] = new HashSet<ScriptResource>(zscript.ScriptResources.Values);
                currentreader = null;
            }

            if (zscript.HasError)
                zscript.ClearActors();
        }

		private void LoadDecorateThings()
		{
			decorate = new DecorateParser(zscript.AllActorsByClass) { OnInclude = LoadDecorateFromLocation };

			if(!string.IsNullOrEmpty(General.Map.Config.DecorateGames))
			{
				foreach(DataReader dr in containers)
				{
					currentreader = dr;
					foreach(TextResourceData data in dr.GetDecorateData("DECORATE", false))
					{
						data.Stream.Seek(0, SeekOrigin.Begin);
						decorate.Parse(data, true);

						if (decorate.HasError)
						{
							decorate.LogError();
							break;
						}
					}
				}

				scriptresources[decorate.ScriptType] = new HashSet<ScriptResource>(decorate.ScriptResources.Values);
				currentreader = null;
			}

            if (decorate.HasError)
                decorate.ClearActors();
		}

		/// <summary>
		/// Loads Dehacked things
		/// </summary>
		private void LoadDehackedThings()
		{
			dehacked = new DehackedParser();

			HashSet<string> availablesprites = new HashSet<string>();

			foreach(DataReader dr in containers)
			{
				availablesprites.UnionWith(dr.GetSpriteNames());
			}

			foreach(DataReader dr in containers)
			{
				List<TextResourceData> dehackedstreams = new List<TextResourceData>(dr.GetDehackedData());

				foreach(TextResourceData trd in dehackedstreams)
				{
					trd.Stream.Seek(0, SeekOrigin.Begin);
					dehacked.Parse(trd, General.Map.Config.DehackedData, availablesprites);
				}
			}
		}

		private void LoadLuaThings()
		{
			lua = new LuaParser();

			foreach (DataReader dr in containers)
			{
				currentreader = dr;
				foreach (TextResourceData data in dr.GetLuaData())
				{
					data.Stream.Seek(0, SeekOrigin.Begin);
					lua.Parse(data, true);

					if (lua.HasError)
					{
						lua.LogError();
					}
				}
			}

			currentreader = null;

		}

		private void LoadSOCThings()
		{
			soc = new SOCParser();

			foreach (DataReader dr in containers)
			{
				currentreader = dr;
				foreach (TextResourceData data in dr.GetSOCData())
				{
					data.Stream.Seek(0, SeekOrigin.Begin);
					soc.Parse(data, true);

					if (soc.HasError)
					{
						soc.LogError();
					}
				}
			}

			currentreader = null;

		}

		public ActorStructure GetZDoomActor(string classname)
        {
            classname = classname.ToLowerInvariant();
			if (!zdoomclasses.TryGetValue(classname, out ActorStructure outv))
				return null;
			return outv;
        }

        private int ApplyZDoomThings(Dictionary<int, string> spawnnumsoverride, Dictionary<int, string> doomednumsoverride)
        {
            int counter = 0;

            HashSet<string> dtset = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            dtset.UnionWith(General.Map.Config.DamageTypes);
            if (!decorate.HasError) dtset.UnionWith(decorate.DamageTypes);

            List<string> dtypes = new List<string>(dtset);
            dtypes.Sort();

            damagetypes = new string[dtypes.Count];
            dtypes.CopyTo(damagetypes);

            Dictionary<string, ThingTypeInfo> thingtypesbyclass = new Dictionary<string, ThingTypeInfo>(thingtypes.Count, StringComparer.OrdinalIgnoreCase);
            foreach (ThingTypeInfo info in thingtypes.Values)
                if (!string.IsNullOrEmpty(info.ClassName)) thingtypesbyclass[info.ClassName] = info;

            IEnumerable<ActorStructure> mergedActors = zscript.Actors.Union(decorate.Actors);
            IEnumerable<ActorStructure> mergedAllActors = zscript.AllActors.Union(decorate.AllActors);
            Dictionary<string, ActorStructure> mergedActorsByClass = decorate.ActorsByClass.Concat(zscript.ActorsByClass.Where(x => !decorate.ActorsByClass.ContainsKey(x.Key))).ToDictionary(k => k.Key, v => v.Value);
            Dictionary<string, ActorStructure> mergedAllActorsByClass = decorate.AllActorsByClass.Concat(zscript.AllActorsByClass.Where(x => !decorate.AllActorsByClass.ContainsKey(x.Key))).ToDictionary(k => k.Key, v => v.Value);
            zdoomclasses = mergedAllActorsByClass;

			IEnumerable<ActorStructure> mobjs = lua.Mobjs.Union(soc.Mobjs);

			foreach (ActorStructure actor in mobjs)
			{
				if (actor.DoomEdNum > 0)
				{
					if (thingtypes.ContainsKey(actor.DoomEdNum))
					{
						thingtypes[actor.DoomEdNum].ModifyByDecorateActor(actor);

						thingtypes[actor.DoomEdNum].Category.RemoveThing(thingtypes[actor.DoomEdNum]);
						ThingCategory tc = GetThingCategory(null, thingcategories, GetCategoryInfo(actor));
						tc.AddThing(thingtypes[actor.DoomEdNum]);
					}
					else
					{
						ThingCategory cat = GetThingCategory(null, thingcategories, GetCategoryInfo(actor));

						ThingTypeInfo t = new ThingTypeInfo(cat, actor);

						cat.AddThing(t);
						thingtypes.Add(t.Index, t);
					}

					counter++;
				}
			}

			Dictionary<int, ActorStructure> recategorizeactors = new Dictionary<int, ActorStructure>();

            foreach (ActorStructure actor in mergedActors)
            {
                if (!string.IsNullOrEmpty(actor.ReplacesClass) && thingtypesbyclass.ContainsKey(actor.ReplacesClass))
                {
					thingtypesbyclass[actor.ReplacesClass].ModifyByDecorateActor(actor);

					if (actor.HasPropertyWithValue("$category"))
						recategorizeactors[thingtypesbyclass[actor.ReplacesClass].Index] = actor;
					else
						recategorizeactors.Remove(thingtypesbyclass[actor.ReplacesClass].Index);

					counter++;
                }

                if (actor.DoomEdNum > 0)
                {
                    if (thingtypes.ContainsKey(actor.DoomEdNum))
                    {
                        thingtypes[actor.DoomEdNum].ModifyByDecorateActor(actor);
                    }
                    else
                    {
                        ThingCategory cat = GetThingCategory(null, thingcategories, GetCategoryInfo(actor));

                        ThingTypeInfo t;

						if (!string.IsNullOrEmpty(actor.InheritsClass) && thingtypesbyclass.ContainsKey(actor.InheritsClass))
							t = new ThingTypeInfo(cat, actor, thingtypesbyclass[actor.InheritsClass]);
						else
							t = new ThingTypeInfo(cat, actor);

						cat.AddThing(t);
                        thingtypes.Add(t.Index, t);
                    }

                    counter++;
                }
            }

			foreach(KeyValuePair<int, ActorStructure> kvp in recategorizeactors)
			{
				int i = kvp.Key;
				ActorStructure actor = kvp.Value;

				thingtypes[i].Category.RemoveThing(thingtypes[i]);

				ThingCategory tc = GetThingCategory(null, thingcategories, GetCategoryInfo(actor));

				thingtypes.Remove(thingtypesbyclass[actor.ReplacesClass].Index);
				thingtypes[i] = new ThingTypeInfo(i, thingtypesbyclass[actor.ReplacesClass]);

				tc.AddThing(thingtypes[i]);
			}

            if (doomednumsoverride.Count > 0)
            {
                List<int> toremove = new List<int>();
                foreach (KeyValuePair<int, string> group in doomednumsoverride)
                {
                    if (group.Value == "none")
                    {
                        toremove.Add(group.Key);
                        continue;
                    }

                    if (thingtypes.ContainsKey(group.Key) && thingtypes[group.Key].ClassName.ToLowerInvariant() == group.Value)
                    {
                        continue;
                    }

                    ActorStructure actor = null;

                    if (mergedActorsByClass.ContainsKey(group.Value))
                    {
                        actor = mergedActorsByClass[group.Value];
                    }
                    else if (mergedAllActorsByClass.ContainsKey(group.Value))
                    {
                        actor = mergedAllActorsByClass[group.Value];
                    }

                    if (actor != null)
                    {
                        ThingCategory cat = GetThingCategory(null, thingcategories, GetCategoryInfo(actor));

                        ThingTypeInfo info = new ThingTypeInfo(cat, actor, group.Key);
                        thingtypes[group.Key] = info;
                        cat.AddThing(info);
                    }
                    else if (thingtypesbyclass.ContainsKey(group.Value))
                    {
                        ThingTypeInfo t = new ThingTypeInfo(group.Key, thingtypesbyclass[group.Value]);

                        t.Category.AddThing(t);
                        thingtypes[group.Key] = t;
                    }
                    else
                    {
                        General.ErrorLogger.Add(ErrorType.Warning, "Failed to apply MAPINFO DoomEdNum override \"" + group.Key + " = " + group.Value + "\": failed to find corresponding actor class...");
                    }
                }

                foreach (int id in toremove)
                {
                    if (thingtypes.ContainsKey(id))
                    {
                        thingtypes[id].Category.RemoveThing(thingtypes[id]);
                        thingtypes.Remove(id);
                    }
                }
            }

            Dictionary<int, EnumItem> configspawnnums = new Dictionary<int, EnumItem>();

            if (General.Map.Config.Enums.ContainsKey("spawnthing"))
            {
                foreach (EnumItem item in General.Map.Config.Enums["spawnthing"])
                    configspawnnums.Add(item.GetIntValue(), item);
            }

            bool spawnidschanged = false;
            foreach (ActorStructure actor in mergedActors)
            {
                int spawnid = actor.GetPropertyValueInt("spawnid", 0);
                if (spawnid != 0)
                {
                    configspawnnums[spawnid] = new EnumItem(spawnid.ToString(), (actor.HasPropertyWithValue("$title") ? actor.GetPropertyAllValues("$title") : actor.ClassName));
                    spawnidschanged = true;
                }
            }

            if (spawnnumsoverride.Count > 0)
            {
                foreach (KeyValuePair<int, string> group in spawnnumsoverride)
                    configspawnnums[group.Key] = new EnumItem(group.Key.ToString(), (thingtypes.ContainsKey(group.Key) ? thingtypes[group.Key].Title : group.Value));

                spawnidschanged = true;
            }

            if (spawnidschanged)
            {
                EnumList newenums = new EnumList();
                newenums.AddRange(configspawnnums.Values);
                newenums.Sort((a, b) => a.Title.CompareTo(b.Title));
                General.Map.Config.Enums["spawnthing"] = newenums;

                foreach (ThingTypeInfo info in thingtypes.Values)
                {
                    foreach (ArgumentInfo ai in info.Args)
                        if (ai.Enum.Name == "spawnthing") ai.Enum = newenums;
                }

                foreach (LinedefActionInfo info in General.Map.Config.LinedefActions.Values)
                {
                    foreach (ArgumentInfo ai in info.Args)
                        if (ai.Enum.Name == "spawnthing") ai.Enum = newenums;
                }
            }

            return counter;
        }

		/// <summary>
		/// Adds things defined in a Dehacked patch to the list of things
		/// </summary>
		/// <returns>Number of changed/added Dehacked things</returns>
		private int ApplyDehackedThings()
		{
			int numaddthings = 0;

			foreach(DehackedThing t in dehacked.Things)
			{
				if (!t.HasDoomEdNum)
					continue;

				DecorateCategoryInfo dci = GetCategoryInfo(t, thingcategories);
				ThingCategory cat = GetThingCategory(null, thingcategories, dci);
				ThingTypeInfo tti = new ThingTypeInfo(cat, t);

				if (!thingtypes.ContainsKey(t.DoomEdNum))
				{
					thingtypes[t.DoomEdNum] = tti;
					cat.AddThing(tti);
				}
				else
				{
					if (!string.IsNullOrEmpty(t.Category))
					{
						thingtypes[t.DoomEdNum].Category.RemoveThing(thingtypes[t.DoomEdNum]);
						thingtypes[t.DoomEdNum] = tti;

						cat.AddThing(tti);
					}
					else
					{
						thingtypes[t.DoomEdNum].ModifyByDehackedThing(t);
					}
				}

				numaddthings++;				
			}

			return numaddthings;
		}

		/// <summary>
		/// Fixes all thing type infos to use the sprites that were renamed through Dehacked
		/// </summary>
		private void FixRenamedDehackedSprites()
		{
			if (dehacked.Things.Count == 0)
				return;

			foreach(ThingTypeInfo tti in thingtypes.Values)
			{
				tti.ModifyBySpriteReplacement(dehacked.GetSpriteReplacements());
			}
		}

        private static ThingCategory GetThingCategory(ThingCategory parent, List<ThingCategory> categories, DecorateCategoryInfo catinfo) 
		{
			ThingCategory cat = null;
			string catname = (catinfo.Category.Count > 0 ? catinfo.Category[0].Trim().ToLowerInvariant() : string.Empty);
			if(string.IsNullOrEmpty(catname)) catname = "custom";

			foreach(ThingCategory c in categories) 
			{
				if(string.Equals(c.Title, catname, StringComparison.OrdinalIgnoreCase))
				{
					cat = c;
					break;
				}
			}

			if(parent != null) catname = parent.Name.ToLowerInvariant() + "." + catname;

			if(cat == null) 
			{
				foreach(ThingCategory c in categories) 
				{
					if(string.Equals(c.Name, catname, StringComparison.OrdinalIgnoreCase))
					{
						cat = c;
						break;
					}
				}
			}

			if(cat == null)
			{
				string cattitle = (catinfo.Category.Count > 0 ? catinfo.Category[0].Trim() : string.Empty);
				if(string.IsNullOrEmpty(cattitle)) cattitle = "User-defined";
				cat = new ThingCategory(parent, catname, cattitle, catinfo);
				categories.Add(cat);
			}

			if(catinfo.Category.Count > 1)
			{
				catinfo.Category.RemoveAt(0);
				return GetThingCategory(cat, cat.Children, catinfo);
			}

			return cat;
		}

		private static DecorateCategoryInfo GetCategoryInfo(DehackedThing thing, List<ThingCategory> categories)
		{
			string catname = null;

			foreach(ThingCategory c in categories)
			{
				foreach (ThingTypeInfo tti in c.Things)
				{
					if (tti.Index == thing.DoomEdNum)
					{
						catname = c.Title;
						break;
					}
				}

				if (!string.IsNullOrEmpty(catname))
					break;
			}

			DecorateCategoryInfo catinfo = new DecorateCategoryInfo();
			if(string.IsNullOrEmpty(thing.Category))
			{
				if (!string.IsNullOrEmpty(catname))
					catinfo.Category = catname.Split(CATEGORY_SPLITTER, StringSplitOptions.RemoveEmptyEntries).ToList();
				else
					catinfo.Category = new List<string> { "User-defined" };
			}
			else
			{
				catinfo.Category = thing.Category.Split(CATEGORY_SPLITTER, StringSplitOptions.RemoveEmptyEntries).ToList();
			}

			return catinfo;
		}

		private static DecorateCategoryInfo GetCategoryInfo(ActorStructure actor)
		{
			string catname = ZDTextParser.StripQuotes(actor.GetPropertyAllValues("$category")).Trim();
			
			DecorateCategoryInfo catinfo = new DecorateCategoryInfo();
			if(string.IsNullOrEmpty(catname))
			{
				if(actor.CategoryInfo != null)
				{
					catinfo.Category = new List<string>(actor.CategoryInfo.Category);
					catinfo.Properties = new Dictionary<string, List<string>>(actor.CategoryInfo.Properties);
				}
				else
				{
					catinfo.Category = new List<string> { "User-defined" };
				}
			}
			else
			{
				catinfo.Category = catname.Split(CATEGORY_SPLITTER, StringSplitOptions.RemoveEmptyEntries).ToList();
			}

			return catinfo;
		}
		
		private void LoadDecorateFromLocation(DecorateParser parser, string location)
		{
			IEnumerable<TextResourceData> decostreams = currentreader.GetDecorateData(location, true);
			foreach(TextResourceData data in decostreams)
			{
				parser.Parse(data, false);

				if(parser.HasError)
				{
					parser.LogError();
					return;
				}
			}
		}

        private void LoadZScriptFromLocation(ZScriptParser parser, string location)
        {
			IEnumerable<TextResourceData> streams = currentreader.GetZScriptData(location, true);
			foreach (TextResourceData data in streams)
            {
                parser.Parse(data, false);

                if (parser.HasError)
                {
                    parser.LogError();
                    return;
                }
            }
        }

        private void LoadModeldefFromLocation(ModeldefParser parser, string location)
        {
            IEnumerable<TextResourceData> streams = currentreader.GetModeldefData(location);
            foreach (TextResourceData data in streams)
            {
                parser.Parse(data, false);

                if (parser.HasError)
                {
                    parser.LogError();
                    return;
                }
            }
        }
		
		public ThingTypeInfo GetThingInfo(int thingtype)
		{
			if(thingtypes.ContainsKey(thingtype))
			{
				return thingtypes[thingtype];
			}

			return new ThingTypeInfo(thingtype);
		}

		public ThingTypeInfo GetThingInfoEx(int thingtype)
		{
			if(thingtypes.ContainsKey(thingtype))
			{
				return thingtypes[thingtype];
			}

			return null;
		}
		
#endregion

#region ================== mxd. Modeldef, Voxeldef, Gldefs, Mapinfo

		private Dictionary<string, int> CreateActorsByClassList() 
		{
			Dictionary<string, int> actors = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
			if(string.IsNullOrEmpty(General.Map.Config.DecorateGames)) return actors;

			foreach(KeyValuePair<int, ThingTypeInfo> ti in thingtypes) 
			{
				if(!string.IsNullOrEmpty(ti.Value.ClassName))
				{
					if(actors.ContainsKey(ti.Value.ClassName) && actors[ti.Value.ClassName] != ti.Key)
						General.ErrorLogger.Add(ErrorType.Warning, "Actor \"" + ti.Value.ClassName + "\" has several editor numbers (" + actors[ti.Value.ClassName] + " and " + ti.Key + "). Only the last one will be used.");
					actors[ti.Value.ClassName] = ti.Key;
				}
			}

			if(actors.Count == 0) 
				General.ErrorLogger.Add(ErrorType.Warning, "Unable to find any DECORATE actor definitions!");

			return actors;
		}

		public void ReloadModeldef() 
		{
			if(modeldefentries != null) 
				foreach(ModelData md in modeldefentries.Values) md.Dispose();

			if(string.IsNullOrEmpty(General.Map.Config.DecorateGames)) return;

			General.MainWindow.DisplayStatus(StatusType.Busy, "Reloading model definitions...");
			LoadModeldefs(CreateActorsByClassList());

			General.MainWindow.DisplayStatus(StatusType.Busy, "Reloading voxel definitions...");
			LoadVoxels();

			foreach(Thing t in General.Map.Map.Things) t.UpdateCache();

			if(General.Editing.Mode != null && General.Editing.Mode.GetType().Name == "BaseVisualMode") 
			{
				General.Editing.Mode.OnReloadResources();
			}

			General.MainWindow.DisplayReady();
		}

		public void ReloadGldefs() 
		{
			if(string.IsNullOrEmpty(General.Map.Config.DecorateGames)) return;
			
			General.MainWindow.DisplayStatus(StatusType.Busy, "Reloading GLDEFS...");

			try 
			{
				LoadGldefs(CreateActorsByClassList());
			} 
			catch(ArgumentNullException) 
			{
				MessageBox.Show("GLDEFS reload failed. Try using 'Reload Resources' instead.\nCheck 'Errors and Warnings' window for more details.");
				General.MainWindow.DisplayReady();
				return;
			}

			SetupSkybox();

			if(General.Editing.Mode != null && General.Editing.Mode.GetType().Name == "BaseVisualMode") 
			{
				General.Editing.Mode.OnReloadResources();
			}

			General.MainWindow.DisplayReady();
		}

		private void LoadModeldefs(Dictionary<string, int> actorsbyclass) 
		{
			if(actorsbyclass.Count == 0) return;

			ModeldefParser parser = new ModeldefParser(actorsbyclass) { OnInclude = LoadModeldefFromLocation };
			foreach(DataReader dr in containers)
			{
				currentreader = dr;

				IEnumerable<TextResourceData> streams = dr.GetTextLumpData(ScriptType.MODELDEF, false, true);
				foreach(TextResourceData data in streams) 
				{
					parser.Parse(data, true);

					if(parser.HasError) parser.LogError();
				}
			}

			scriptresources[parser.ScriptType] = new HashSet<ScriptResource>(parser.ScriptResources.Values);
			currentreader = null;

			foreach(KeyValuePair<string, ModelData> e in parser.Entries) 
			{
				if(actorsbyclass.ContainsKey(e.Key))
					modeldefentries[actorsbyclass[e.Key]] = parser.Entries[e.Key];
				else if(!decorate.ActorsByClass.ContainsKey(e.Key))
					General.ErrorLogger.Add(ErrorType.Warning, "MODELDEF model \"" + e.Key + "\" doesn't match any Decorate actor class");
			}
		}

		private void LoadVoxels() 
		{
			if(string.IsNullOrEmpty(General.Map.Config.DecorateGames)) return;
			
			Dictionary<string, List<int>> allsprites = new Dictionary<string, List<int>>(StringComparer.Ordinal);
			foreach(ThingTypeInfo ti in thingtypes.Values) 
			{
				if(string.IsNullOrEmpty(ti.Sprite) || ti.Sprite.Length > CLASIC_IMAGE_NAME_LENGTH) continue;
				if(!allsprites.ContainsKey(ti.Sprite)) allsprites.Add(ti.Sprite, new List<int>());
				allsprites[ti.Sprite].Add(ti.Index);
			}

			VoxeldefParser parser = new VoxeldefParser();
			HashSet<string> processed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

			foreach(DataReader dr in containers) 
			{
				currentreader = dr;

				IEnumerable<TextResourceData> streams = dr.GetTextLumpData(ScriptType.VOXELDEF, false, false);
				foreach(TextResourceData data in streams)
				{
					if(parser.Parse(data, true))
					{
						foreach(KeyValuePair<string, ModelData> entry in parser.Entries)
						{
							foreach(KeyValuePair<string, List<int>> sc in allsprites)
							{
								if(sc.Key.StartsWith(entry.Key, StringComparison.OrdinalIgnoreCase))
								{
									foreach(int id in sc.Value) modeldefentries[id] = entry.Value;
									processed.Add(sc.Key);

									ImageData sprite = GetSpriteImage(sc.Key);
									if(sprite == null)
									{
										sprite = new VoxelImage(sc.Key, entry.Value.ModelNames[0]);

										sprites.Add(sprite.LongName, sprite);
                                    }

									if (sprite is VoxelImage vi)
									{
										vi.AngleOffset = (int)Math.Round(entry.Value.AngleOffset);
										vi.OverridePalette = entry.Value.OverridePalette;
									}
								}
							}
						}
					}

					if(parser.HasError) parser.LogError();
				}
			}

			scriptresources[parser.ScriptType] = new HashSet<ScriptResource>(parser.ScriptResources.Values);
			currentreader = null;

			foreach(KeyValuePair<string, List<int>> sc in allsprites)
			{
				if(processed.Contains(sc.Key)) continue;

				if (GetSpriteImage(sc.Key) is VoxelImage vi)
				{
					ModelData data = new ModelData { IsVoxel = true };
					data.ModelNames.Add(vi.VoxelName);

					foreach (int id in sc.Value) modeldefentries[id] = data;
				}
			}
		}

		private void LoadGldefs(Dictionary<string, int> actorsbyclass) 
		{
			if(actorsbyclass.Count == 0) return;

			GldefsParser parser = new GldefsParser { OnInclude = ParseFromLocation };

			foreach(DataReader dr in containers) 
			{
				if(parser.HasError) break;

				currentreader = dr;
				parser.ClearIncludesList();
				IEnumerable<TextResourceData> streams = dr.GetGldefsData(General.Map.Config.BaseGame);

				foreach(TextResourceData data in streams)
				{
					parser.Parse(data, false);
					
					if(parser.HasError)
					{
						parser.LogError();
						break;
					}
				}
			}

			scriptresources[parser.ScriptType] = new HashSet<ScriptResource>(parser.ScriptResources.Values);
			currentreader = null;

			if(parser.HasError) return;

			foreach(KeyValuePair<string, string> e in parser.Objects)
			{
				if(actorsbyclass.ContainsKey(e.Key))
				{
					if(parser.LightsByName.ContainsKey(e.Value))
					{
						gldefsentries[actorsbyclass[e.Key]] = parser.LightsByName[e.Value];
					}
					else
					{
						General.ErrorLogger.Add(ErrorType.Error, "GLDEFS object \"" + e.Key + "\" references undefined light \"" + e.Value + "\"");
					}
				}
			}

			foreach(ThingTypeInfo info in thingtypes.Values)
			{
				if(string.IsNullOrEmpty(info.LightName)) continue;
				if(parser.LightsByName.ContainsKey(info.LightName))
					gldefsentries[info.Index] = parser.LightsByName[info.LightName];
				else
					General.ErrorLogger.Add(ErrorType.Error, "Actor \"" + info.Title + "\":" + info.Index + " references undefined light \"" + info.LightName + "\"");
			}

			glowingflats = parser.GlowingFlats;

			skyboxes = parser.Skyboxes;
		}

		internal void ReloadMapInfoPartial()
		{
			LoadMapInfo(out _, out _);
			LoadSOCThings();

			string mapname = General.Map.Options.LevelName.ToLowerInvariant();
			if (soc.MapHeaders.ContainsKey(mapname))
				mapinfo = soc.MapHeaders[mapname];
		}

		private void LoadMapInfo(out Dictionary<int, string> spawnnums, out Dictionary<int, string> doomednums)
		{
			MapinfoParser parser = new MapinfoParser { OnInclude = ParseFromLocation };

			foreach(DataReader dr in containers)
			{
				currentreader = dr;
				IEnumerable<TextResourceData> streams = dr.GetMapinfoData();

				foreach(TextResourceData data in streams)
				{
					parser.Parse(data, General.Map.Options.LevelName, false);

					if(parser.HasError)
					{
						parser.LogError();
						break;
					}
				}
			}
			
			if(!parser.HasError)
			{
				spawnnums = parser.SpawnNums;
				doomednums = parser.DoomEdNums;
				mapinfo = parser.MapInfo;
			}
			else
			{
				spawnnums = new Dictionary<int, string>();
				doomednums = new Dictionary<int, string>();
				mapinfo = new MapInfo();
			}

			scriptresources[parser.ScriptType] = new HashSet<ScriptResource>(parser.ScriptResources.Values);
			currentreader = null;
		}

		private void ParseFromLocation(ZDTextParser parser, string location, bool clearerrors)
		{
			if(currentreader.IsSuspended) throw new Exception("Data reader is suspended");
			parser.Parse(new TextResourceData(currentreader, currentreader.LoadFile(location), location, true), clearerrors);
		}

		private void LoadReverbs() 
		{
			reverbs.Clear();

			if(string.IsNullOrEmpty(General.Map.Config.DecorateGames)) return;

			ReverbsParser parser = new ReverbsParser();
			foreach(DataReader dr in containers) 
			{
				currentreader = dr;
				IEnumerable<TextResourceData> streams = dr.GetTextLumpData(ScriptType.REVERBS, false, false);
				foreach(TextResourceData data in streams) 
				{
					parser.Parse(data, true);

					if(parser.HasError) parser.LogError();
				}
			}

			scriptresources[parser.ScriptType] = new HashSet<ScriptResource>(parser.ScriptResources.Values);
			currentreader = null;
			reverbs = parser.GetReverbs();
		}

		private void LoadSndInfo()
		{
			if(string.IsNullOrEmpty(General.Map.Config.DecorateGames)) return;

			SndInfoParser parser = new SndInfoParser();
			foreach(DataReader dr in containers)
			{
				currentreader = dr;
				IEnumerable<TextResourceData> streams = dr.GetTextLumpData(ScriptType.SNDINFO, false, false);

				foreach(TextResourceData data in streams)
				{
					parser.Parse(data, true);

					if(parser.HasError) parser.LogError();
				}
			}

			scriptresources[parser.ScriptType] = new HashSet<ScriptResource>(parser.ScriptResources.Values);
			currentreader = null;

			parser.FinishSetup();
			if(parser.AmbientSounds.Count > 0)
			{
				Dictionary<int, EnumItem> configenums = new Dictionary<int, EnumItem>();
				if(General.Map.Config.Enums.ContainsKey("ambient_sounds"))
				{
					foreach(EnumItem item in General.Map.Config.Enums["ambient_sounds"])
						configenums.Add(item.GetIntValue(), item);
				}
				if(configenums.ContainsKey(0)) configenums.Remove(0);

				foreach(KeyValuePair<int, AmbientSoundInfo> group in parser.AmbientSounds)
				{
					configenums[group.Key] = new EnumItem(group.Key.ToString(), group.Value.SoundDescription);
				}

				EnumList newenums = new EnumList();
				newenums.AddRange(configenums.Values);
				newenums.Sort();
				newenums.Insert(0, new EnumItem("0", "None"));
				General.Map.Config.Enums["ambient_sounds"] = newenums;

				foreach(ThingTypeInfo info in thingtypes.Values)
				{
					foreach(ArgumentInfo ai in info.Args)
						if(ai.Enum.Name == "ambient_sounds") ai.Enum = newenums;
				}

				foreach(LinedefActionInfo info in General.Map.Config.LinedefActions.Values)
				{
					foreach(ArgumentInfo ai in info.Args)
						if(ai.Enum.Name == "ambient_sounds") ai.Enum = newenums;
				}

				for(int i = 14001; i < 14065; i++)
				{
					int ambsoundindex = i - 14000;

					if(parser.AmbientSounds.ContainsKey(ambsoundindex)) 
						thingtypes[i].AmbientSound = parser.AmbientSounds[ambsoundindex];

					if(configenums.ContainsKey(ambsoundindex) && thingtypes.ContainsKey(i) && !string.IsNullOrEmpty(thingtypes[i].ClassName) && thingtypes[i].ClassName.StartsWith("$AmbientSound"))
						thingtypes[i].Title += " (" + configenums[ambsoundindex] + ")";
				}
			}

			ambientsounds = parser.AmbientSounds;
		}

		private void LoadSndSeq()
		{
			if(string.IsNullOrEmpty(General.Map.Config.DecorateGames)) return;

			SndSeqParser parser = new SndSeqParser();
			foreach(DataReader dr in containers) 
			{
				currentreader = dr;
				IEnumerable<TextResourceData> streams = dr.GetTextLumpData(ScriptType.SNDSEQ, false, false);

				foreach(TextResourceData data in streams)
				{
					parser.Parse(data, true);

					if(parser.HasError) parser.LogError();
				}
			}

			scriptresources[parser.ScriptType] = new HashSet<ScriptResource>(parser.ScriptResources.Values);
			currentreader = null;
			soundsequences = parser.GetSoundSequences();
		}

		private void LoadAnimdefs()
		{
			if(string.IsNullOrEmpty(General.Map.Config.DecorateGames)) return;

			AnimdefsParser parser = new AnimdefsParser();
			foreach(DataReader dr in containers)
			{
				currentreader = dr;
				IEnumerable<TextResourceData> streams = dr.GetTextLumpData(ScriptType.ANIMDEFS, false, false);

				foreach(TextResourceData data in streams)
				{
					parser.Parse(data, true);

					if(parser.HasError) parser.LogError();

					foreach(var g in parser.CameraTextures)
					{
						CameraTextureData camtexdata = g.Value;

						if(!camtexdata.FitTexture)
						{
							long longname = Lump.MakeLongName(camtexdata.Name);

							if(textures.ContainsKey(longname))
							{
								camtexdata.ScaleX = (float)textures[longname].Width / camtexdata.Width;
								camtexdata.ScaleY = (float)textures[longname].Height / camtexdata.Height;
							}
							else if(flats.ContainsKey(longname))
							{
								camtexdata.ScaleX = (float)flats[longname].Width / camtexdata.Width;
								camtexdata.ScaleY = (float)flats[longname].Height / camtexdata.Height;
							}
						}

						CameraTextureImage camteximage = new CameraTextureImage(camtexdata);

						texturenames.Add(camteximage.Name);
						flatnames.Add(camteximage.Name);

						textures[camteximage.LongName] = camteximage;
						flats[camteximage.LongName] = camteximage;

                        currentreader.TextureSet.AddFlat(camteximage);
						currentreader.TextureSet.AddTexture(camteximage);
					}
				}
			}

			scriptresources[parser.ScriptType] = new HashSet<ScriptResource>(parser.ScriptResources.Values);
			currentreader = null;
		}

		private void LoadTerrain()
		{
			if(string.IsNullOrEmpty(General.Map.Config.DecorateGames)) return;

			TerrainParser parser = new TerrainParser();
			foreach(DataReader dr in containers)
			{
				currentreader = dr;
				IEnumerable<TextResourceData> streams = dr.GetTextLumpData(ScriptType.TERRAIN, false, false);

				foreach(TextResourceData data in streams)
				{
					parser.Parse(data, true);

					if(parser.HasError) parser.LogError();
				}
			}

			scriptresources[parser.ScriptType] = new HashSet<ScriptResource>(parser.ScriptResources.Values);
			currentreader = null;

			List<string> names = new List<string>(parser.TerrainNames);
			names.Sort();

			terrainnames = names.ToArray();
		}

		private void LoadX11R6RGB()
		{
			X11R6RGBParser parser = new X11R6RGBParser();

			foreach(DataReader dr in containers)
			{
				currentreader = dr;
				IEnumerable<TextResourceData> streams = dr.GetTextLumpData(ScriptType.X11R6RGB, true, false);

				foreach(TextResourceData data in streams)
				{
					parser.Parse(data, true);

					if(parser.HasError) parser.LogError();
				}
			}

			scriptresources[parser.ScriptType] = new HashSet<ScriptResource>(parser.ScriptResources.Values);
			currentreader = null;

			knowncolors = parser.KnownColors;
		}

		private void LoadCvarInfo()
		{
			CvarInfoParser parser = new CvarInfoParser();

			foreach(DataReader dr in containers)
			{
				currentreader = dr;
				IEnumerable<TextResourceData> streams = dr.GetTextLumpData(ScriptType.CVARINFO, false, false);

				foreach(TextResourceData data in streams)
				{
					parser.Parse(data, true);

					if(parser.HasError) parser.LogError();
				}
			}

			scriptresources[parser.ScriptType] = new HashSet<ScriptResource>(parser.ScriptResources.Values);
			currentreader = null;

			cvars = parser.Cvars;
		}

		private void LoadLockDefs()
		{
			LockDefsParser parser = new LockDefsParser();

			foreach(DataReader dr in containers)
			{
				currentreader = dr;
				IEnumerable<TextResourceData> streams = dr.GetTextLumpData(ScriptType.LOCKDEFS, false, false);

				foreach(TextResourceData data in streams)
				{
					parser.Parse(data, true);

					if(parser.HasError) parser.LogError();
				}
			}

			scriptresources[parser.ScriptType] = new HashSet<ScriptResource>(parser.ScriptResources.Values);
			currentreader = null;

			EnumList keys = parser.GetLockDefs();
			lockableactions = new Dictionary<int, int>();
			if(keys.Count > 0)
			{
				keys.Sort((a, b) => a.Title.CompareTo(b.Title));
				keys.Insert(0, new EnumItem("0", "None"));
				General.Map.Config.Enums["keys"] = keys;
				
				foreach(ThingTypeInfo info in thingtypes.Values)
				{
					foreach(ArgumentInfo ai in info.Args)
						if(ai.Enum.Name == "keys") ai.Enum = General.Map.Config.Enums["keys"];
				}

				foreach(LinedefActionInfo info in General.Map.Config.LinedefActions.Values)
				{
					for(int i = 0; i < info.Args.Length; i++)
					{
						if(info.Args[i].Enum.Name == "keys")
						{
							info.Args[i].Enum = General.Map.Config.Enums["keys"];
							lockableactions[info.Index] = i;
						}
					}
				}

				lockcolors = parser.MapColors;
			}
			else
			{
				lockcolors = new Dictionary<int, PixelColor>();
			}
		}

		/// <summary>
		/// Load DECALDEF decal definitions
		/// </summary>
		private void LoadDecalDefs()
		{
			if (string.IsNullOrEmpty(General.Map.Config.DecorateGames)) return;

			DecalDefsParser parser = new DecalDefsParser();

			foreach(DataReader dr in containers)
			{
				currentreader = dr;
				IEnumerable<TextResourceData> streams = dr.GetTextLumpData(ScriptType.DECALDEF, false, false);

				foreach(TextResourceData data in streams)
				{
					parser.Parse(data, true);

					if (parser.HasError) parser.LogError();
				}
			}

			currentreader = null;

			if(parser.Decals.Count > 0)
			{
				Dictionary<int, EnumItem> configenums = new Dictionary<int, EnumItem>();
				if (General.Map.Config.Enums.ContainsKey("decals"))
				{
					foreach (EnumItem item in General.Map.Config.Enums["decals"])
						configenums.Add(item.GetIntValue(), item);
				}
				if (configenums.ContainsKey(0)) configenums.Remove(0);

				foreach (KeyValuePair<int, DecalInfo> group in parser.GetDecalDefsById())
				{
					configenums[group.Key] = new EnumItem(group.Key.ToString(), group.Value.Description);
				}

				EnumList newenums = new EnumList();
				newenums.AddRange(configenums.Values);
				newenums.Sort();
				newenums.Insert(0, new EnumItem("0", "None"));
				General.Map.Config.Enums["decals"] = newenums;

				foreach (ThingTypeInfo info in thingtypes.Values)
				{
					foreach (ArgumentInfo ai in info.Args)
						if (ai.Enum.Name == "decals") ai.Enum = newenums;
				}
			}
		}

		private void LoadExtraTextLumps()
		{
			Dictionary<ScriptType, bool> extralumptypes = new Dictionary<ScriptType, bool>
			{
				{ ScriptType.MENUDEF, true },
				{ ScriptType.SBARINFO, true },
				{ ScriptType.GAMEINFO, true },
				{ ScriptType.KEYCONF, true },
				{ ScriptType.FONTDEFS, true },
			};

			foreach(KeyValuePair<ScriptType, bool> group in extralumptypes)
			{
				HashSet<ScriptResource> resources = new HashSet<ScriptResource>();
				foreach(DataReader dr in containers)
				{
					currentreader = dr;
					IEnumerable<TextResourceData> streams = dr.GetTextLumpData(group.Key, group.Value, false);

					foreach(TextResourceData data in streams) resources.Add(new ScriptResource(data, group.Key));
				}

				if(resources.Count > 0) scriptresources[group.Key] = resources;
			}
		}

		internal TextResourceData GetTextResourceData(string name) 
		{
			try
			{
				if (Path.IsPathRooted(name))
				{
					if (File.Exists(name))
					{
						DataLocation location = new DataLocation { location = name, type = DataLocation.RESOURCE_DIRECTORY };
						return new TextResourceData(File.OpenRead(name), location, name);
					}

					return null;
				}
			}
			catch (ArgumentException)
			{
				return null;
			}

			for(int i = containers.Count - 1; i >= 0; i--)
			{
				if(containers[i].FileExists(name))
					return new TextResourceData(containers[i], containers[i].LoadFile(name), name, true);
			}

			return null;
		}

#endregion

#region ================== Tools

		public bool FindFirstIWAD(out DataLocation result)
		{
			foreach(DataReader dr in containers)
			{
				if(dr is WADReader)
				{
					WADReader wr = dr as WADReader;
					if(wr.IsIWAD)
					{
						result = wr.Location;
						return true;
					}
				}
				else if(dr is PK3Reader)
				{
					PK3Reader pk3r = dr as PK3Reader;
					if(pk3r.GetIWadInfos().Count == 1)
					{
						result = pk3r.Location;
						return true;
					}
				}
			}

			result = new DataLocation();
			return false;
		}

		public void UpdateUsedTextures()
		{
			if(General.Map == null || General.Map.Map == null) return;
			if(usedtexturemap == General.Map.Map && usedtexturechangeversion == General.Map.ChangeVersion) return;

			Stopwatch watch = Stopwatch.StartNew();
			HashSet<long> texturehashes = new HashSet<long>();
			HashSet<long> flathashes = new HashSet<long>();

			foreach(Sidedef sd in General.Map.Map.Sidedefs)
			{
				AddUsedImageName(texturehashes, sd.LongHighTexture, texturenamesshorttofull);
				AddUsedImageName(texturehashes, sd.LongMiddleTexture, texturenamesshorttofull);
				AddUsedImageName(texturehashes, sd.LongLowTexture, texturenamesshorttofull);
			}

			foreach(Sector s in General.Map.Map.Sectors)
			{
				AddUsedImageName(flathashes, s.LongFloorTexture, flatnamesshorttofull);
				AddUsedImageName(flathashes, s.LongCeilTexture, flatnamesshorttofull);
			}

			HashSet<ImageData> newtextures = new HashSet<ImageData>();
			HashSet<ImageData> newflats = new HashSet<ImageData>();
			CollectUsedImages(texturehashes, textures, newtextures);
			CollectUsedImages(flathashes, flats, newflats);

			if(General.Map.Config.MixTexturesFlats)
			{
				CollectUsedImages(flathashes, textures, newtextures);
				CollectUsedImages(texturehashes, flats, newflats);
			}

			foreach(ImageData image in usedtextureimages)
				if(!newtextures.Contains(image) && !image.LoadFailed) image.UsedInMap = false;
			foreach(ImageData image in usedflatimages)
				if(!newflats.Contains(image) && !image.LoadFailed) image.UsedInMap = false;
			foreach(ImageData image in newtextures)
			{
				if(usedtextureimages.Contains(image) || image.LoadFailed) continue;
				image.UsedInMap = true;
				QueueLoadImage(image, true);
			}
			foreach(ImageData image in newflats)
			{
				if(usedflatimages.Contains(image) || image.LoadFailed) continue;
				image.UsedInMap = true;
				QueueLoadImage(image, true);
			}

			usedtextureimages = newtextures;
			usedflatimages = newflats;
			usedtexturemap = General.Map.Map;
			usedtexturechangeversion = General.Map.ChangeVersion;
			General.MainWindow.UpdateStatus();

			if(watch.ElapsedMilliseconds >= 10)
				General.WriteLogLine("Used texture refresh: " + watch.ElapsedMilliseconds + " ms; "
					+ newtextures.Count + " wall images, " + newflats.Count + " flat images");
		}

		private static void AddUsedImageName(HashSet<long> names, long name, Dictionary<long, long> shorttofull)
		{
			if(name == MapSet.EmptyLongName) return;
			names.Add(name);
			long fullname;
			if(shorttofull.TryGetValue(name, out fullname)) names.Add(fullname);
		}

		private static void CollectUsedImages(HashSet<long> names, Dictionary<long, ImageData> images,
			HashSet<ImageData> result)
		{
			foreach(long name in names)
			{
				ImageData image;
				if(images.TryGetValue(name, out image)) result.Add(image);
			}
		}

#endregion

#region ================== mxd. Skybox Making

        internal void SetupSkybox()
		{
			skybox?.Dispose(); skybox = null;

			string skytex = string.Empty;
			if(!string.IsNullOrEmpty(mapinfo.Sky1))
			{
				skytex = mapinfo.Sky1;
			}
			else if(!mapinfo.IsDefined)
			{
				if(General.Map.Config.DefaultSkyTextures.ContainsKey(General.Map.Options.CurrentName))
					skytex = General.Map.Config.DefaultSkyTextures[General.Map.Options.CurrentName];
				else
					skytex = General.GetByIndex(General.Map.Config.DefaultSkyTextures, 0).Value;
			}
			
			if(!string.IsNullOrEmpty(skytex))
			{
				if(skyboxes.ContainsKey(skytex))
				{
					skybox = (skyboxes[skytex].Textures.Count == 6 ? MakeSkyBox6(skyboxes[skytex]) : MakeSkyBox3(skyboxes[skytex]));
				}
				else
				{
					Bitmap sky1 = GetTextureBitmap(skytex, out Vector2D scale);
					if (sky1 != null)
					{
						if(mapinfo.DoubleSky)
						{
							Bitmap sky2 = GetTextureBitmap(mapinfo.Sky2);
							if(sky2 != null)
							{
								if (sky2.Width != sky1.Width || sky2.Height != sky1.Height)
								{
									Bitmap resizedsky2 = ResizeImage(sky2, sky1.Width, sky1.Height);
									sky2.Dispose();
									sky2 = resizedsky2;
								}

								using(Graphics g = Graphics.FromImage(sky2))
									g.DrawImageUnscaled(sky1, 0, 0);

								sky1 = sky2;
							}
						}

						skybox = MakeClassicSkyBox(sky1, scale);
					}
				}
			}

			if(skybox == null)
			{
				if(string.IsNullOrEmpty(skytex))
					General.ErrorLogger.Add(ErrorType.Warning, "Skybox creation failed: Sky1 property is missing from the MAPINFO map definition");
				else
					General.ErrorLogger.Add(ErrorType.Warning, "Skybox creation failed: unable to load texture \"" + skytex + "\"");
				
				ImageData tex = LoadInternalTexture("MissingSky3D.png");
                Bitmap bmp = tex.GetSkyboxBitmap();
                Bitmap sky;
                lock (bmp)
                {
                    sky = new Bitmap(bmp);
                }
				sky.RotateFlip(RotateFlipType.RotateNoneFlipX);
				skybox = MakeClassicSkyBox(sky);
				tex.Dispose();
			}
		}

		private static CubeTexture MakeClassicSkyBox(Bitmap img) { return MakeClassicSkyBox(img, new Vector2D(1.0f, 1.0f)); }
		private static unsafe CubeTexture MakeClassicSkyBox(Bitmap img, Vector2D scale)
		{
			const int cubemaptexsize = 1024;
			const double logicalcolumnsperturn = 1024.0;
			const double verticalfocaltexels = 160.0;
			double scalex = (scale.x > 0.0 && !double.IsNaN(scale.x) ? scale.x : 1.0);
			double scaley = (scale.y > 0.0 && !double.IsNaN(scale.y) ? scale.y : 1.0);
			double logicalwidth = Math.Max(1.0, img.Width * scalex);
			double logicalheight = Math.Max(1.0, img.Height * scaley);
			bool repeatvertical = logicalheight <= 128.0;
			using(Bitmap source = new Bitmap(img.Width, img.Height, PixelFormat.Format32bppArgb))
			{
				using(Graphics graphics = Graphics.FromImage(source))
				{
					graphics.CompositingMode = CompositingMode.SourceCopy;
					graphics.DrawImageUnscaled(img, 0, 0);
				}

				BitmapData sourcedata = source.LockBits(new Rectangle(0, 0, source.Width, source.Height),
					ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
				try
				{
					CubeTexture cubemap = new CubeTexture(General.Map.Graphics, cubemaptexsize);
					int sourcewidth = source.Width;
					int sourceheight = source.Height;
					for(int faceindex = 0; faceindex < 6; faceindex++)
					{
						CubeMapFace face = (CubeMapFace)faceindex;
						using(Bitmap faceimage = new Bitmap(cubemaptexsize, cubemaptexsize, PixelFormat.Format32bppArgb))
						{
							BitmapData facedata = faceimage.LockBits(new Rectangle(0, 0, cubemaptexsize, cubemaptexsize),
								ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
							try
							{
								Action<int> renderrow = y =>
								{
									double tc = ((y + 0.5) * 2.0 / cubemaptexsize) - 1.0;
									uint* destination = (uint*)((byte*)facedata.Scan0 + y * facedata.Stride);
									for(int x = 0; x < cubemaptexsize; x++)
									{
										double sc = ((x + 0.5) * 2.0 / cubemaptexsize) - 1.0;
										double cubex, cubey, cubez;
										GetCubeMapSampleDirection(face, sc, tc, out cubex, out cubey, out cubez);

										double worldx = cubex;
										double worldy = -cubey;
										double angle = Math.Atan2(worldy, worldx);
										double logicalx = -angle * logicalcolumnsperturn / (Math.PI * 2.0);
										logicalx %= logicalwidth;
										if(logicalx < 0.0) logicalx += logicalwidth;
										int sourcex = General.Clamp((int)(logicalx / scalex), 0, sourcewidth - 1);

										double horizontal = Math.Sqrt(worldx * worldx + worldy * worldy);
										double logicaly = (horizontal > 0.0000001
											? logicalheight * 0.5 - verticalfocaltexels * cubez / horizontal
											: (cubez >= 0.0 ? 0.0 : logicalheight - 1.0));
										if(repeatvertical)
										{
											logicaly %= logicalheight;
											if(logicaly < 0.0) logicaly += logicalheight;
										}
										else
										{
											logicaly = Math.Max(0.0, Math.Min(logicalheight - 0.000001, logicaly));
										}
										int sourcey = General.Clamp((int)(logicaly / scaley), 0, sourceheight - 1);
										uint* sourcerow = (uint*)((byte*)sourcedata.Scan0 + sourcey * sourcedata.Stride);
										destination[x] = sourcerow[sourcex];
									}
								};

								try
								{
									Parallel.For(0, cubemaptexsize, renderrow);
								}
								catch(AggregateException e)
								{
									General.WriteLogLine("Parallel classic-sky projection failed; using the serial fallback. "
										+ e.GetBaseException().Message);
									for(int y = 0; y < cubemaptexsize; y++) renderrow(y);
								}
							}
							finally
							{
								faceimage.UnlockBits(facedata);
							}

							DrawCubemapFace(cubemap, face, faceimage);
						}
					}
					return cubemap;
				}
				finally
				{
					source.UnlockBits(sourcedata);
				}
			}
		}

		private static void GetCubeMapSampleDirection(CubeMapFace face, double sc, double tc,
			out double x, out double y, out double z)
		{
			switch(face)
			{
				case CubeMapFace.PositiveX: x = 1.0; y = -tc; z = -sc; break;
				case CubeMapFace.NegativeX: x = -1.0; y = -tc; z = sc; break;
				case CubeMapFace.PositiveY: x = sc; y = 1.0; z = tc; break;
				case CubeMapFace.NegativeY: x = sc; y = -1.0; z = -tc; break;
				case CubeMapFace.PositiveZ: x = sc; y = -tc; z = 1.0; break;
				case CubeMapFace.NegativeZ: x = -sc; y = -tc; z = -1.0; break;
				default: x = 1.0; y = 0.0; z = 0.0; break;
			}
		}

		private CubeTexture MakeSkyBox6(SkyboxInfo info)
		{
			Bitmap[] sides = new Bitmap[6];
			int targetsize = 0;
			for(int i = 0; i < info.Textures.Count; i++)
			{
				sides[i] = GetTextureBitmap(info.Textures[i]);
				if(sides[i] != null)
				{
					targetsize = Math.Max(targetsize, Math.Max(sides[i].Width, sides[i].Height));
				}
				else
				{
					General.ErrorLogger.Add(ErrorType.Error, "Unable to create \"" + info.Name + "\" skybox: unable to find \"" + info.Textures[i] + "\" texture");
					return null;
				}
			}

			if(targetsize == 0)
			{
				General.ErrorLogger.Add(ErrorType.Error, "Unable to create \"" + info.Name + "\" skybox: invalid texture size");
				return null;
			}

			targetsize = Math.Min(General.NextPowerOf2(targetsize), MAX_SKYTEXTURE_SIZE);

			for(int i = 0; i < sides.Length; i++)
			{
				if(sides[i].Width != targetsize || sides[i].Height != targetsize)
					sides[i] = ResizeImage(sides[i], targetsize, targetsize);
			}

			return MakeSkyBox(sides, targetsize, info.FlipTop);
		}

		private CubeTexture MakeSkyBox3(SkyboxInfo info)
		{
			Bitmap[] sides = new Bitmap[6];
			int targetsize = 0;

			Bitmap sideimg = GetTextureBitmap(info.Textures[0]);
			if(sideimg != null)
			{
				targetsize = Math.Max(sideimg.Width / 4, sideimg.Height);

				if(targetsize == 0)
				{
					General.ErrorLogger.Add(ErrorType.Error, "Unable to create \"" + info.Name + "\" skybox: invalid texture size");
					return null;
				}

				targetsize = Math.Min(General.NextPowerOf2(targetsize), MAX_SKYTEXTURE_SIZE);

				if(sideimg.Width != targetsize * 4 || sideimg.Height != targetsize)
				{
					sideimg = ResizeImage(sideimg, targetsize * 4, targetsize);
				}

				for(int i = 0; i < 4; i++)
				{
					Bitmap img = new Bitmap(targetsize, targetsize);
					using(Graphics g = Graphics.FromImage(img))
					{
						g.DrawImage(sideimg, 0, 0, new Rectangle(targetsize * i, 0, targetsize, targetsize), GraphicsUnit.Pixel);
					}

					sides[i] = img;
				}
			}

			if(sides[0] == null || sides[1] == null || sides[2] == null || sides[3] == null)
			{
				General.ErrorLogger.Add(ErrorType.Error, "Unable to create \"" + info.Name + "\" skybox: unable to find \"" + info.Textures[0] + "\" texture");
				return null;
			}

			Bitmap topimg = GetTextureBitmap(info.Textures[1]);
			if(topimg != null)
			{
				if(topimg.Width != targetsize || topimg.Height != targetsize)
					topimg = ResizeImage(topimg, targetsize, targetsize);

				sides[4] = topimg;
			}
			else
			{
				General.ErrorLogger.Add(ErrorType.Error, "Unable to create \"" + info.Name + "\" skybox: unable to find \"" + info.Textures[1] + "\" texture");
				return null;
			}

			Bitmap bottomimg = GetTextureBitmap(info.Textures[2]);
			if(bottomimg != null)
			{
				if(bottomimg.Width != targetsize || bottomimg.Height != targetsize)
					bottomimg = ResizeImage(bottomimg, targetsize, targetsize);

				sides[5] = bottomimg;
			}
			else
			{
				General.ErrorLogger.Add(ErrorType.Error, "Unable to create \"" + info.Name + "\" skybox: unable to find \"" + info.Textures[2] + "\" texture");
				return null;
			}

			return MakeSkyBox(sides, targetsize, info.FlipTop);
		}

		private static CubeTexture MakeSkyBox(Bitmap[] sides, int targetsize, bool fliptop)
		{
			CubeTexture cubemap = new CubeTexture(General.Map.Graphics, targetsize);

			sides[3].RotateFlip(RotateFlipType.Rotate90FlipNone);
			DrawCubemapFace(cubemap, CubeMapFace.NegativeX, sides[3]);

			DrawCubemapFace(cubemap, CubeMapFace.NegativeY, sides[0]);

			sides[1].RotateFlip(RotateFlipType.Rotate270FlipNone);
			DrawCubemapFace(cubemap, CubeMapFace.PositiveX, sides[1]);

			sides[2].RotateFlip(RotateFlipType.Rotate180FlipNone);
			DrawCubemapFace(cubemap, CubeMapFace.PositiveY, sides[2]);

			if(!fliptop) sides[4].RotateFlip(RotateFlipType.Rotate180FlipX);
			DrawCubemapFace(cubemap, CubeMapFace.PositiveZ, sides[4]);

			sides[5].RotateFlip(RotateFlipType.Rotate180FlipNone);
			DrawCubemapFace(cubemap, CubeMapFace.NegativeZ, sides[5]);

			return cubemap;
		}

		private static void DrawCubemapFace(CubeTexture texture, CubeMapFace face, Bitmap image)
		{
            General.Map.Graphics.SetPixels(texture, face, image);
		}

		private static Bitmap ResizeImage(Image image, int width, int height)
		{
			var destrect = new Rectangle(0, 0, width, height);
			var destimage = new Bitmap(width, height);

			destimage.SetResolution(image.HorizontalResolution, image.VerticalResolution);

			using(var graphics = Graphics.FromImage(destimage))
			{
				graphics.CompositingMode = CompositingMode.SourceCopy;
				graphics.CompositingQuality = CompositingQuality.HighQuality;
				graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
				graphics.SmoothingMode = SmoothingMode.HighQuality;
				graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

				using(var wrapmode = new ImageAttributes())
				{
					wrapmode.SetWrapMode(WrapMode.TileFlipXY);
					graphics.DrawImage(image, destrect, 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, wrapmode);
				}
			}

			return destimage;
		}

#endregion
	}
}
