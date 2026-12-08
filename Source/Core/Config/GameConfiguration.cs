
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
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using CodeImp.DoomBuilder.Dehacked;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.Data;

#endregion

namespace CodeImp.DoomBuilder.Config
{
	public struct CompatibilityOptions
	{
		public bool FixNegativePatchOffsets;
		public bool FixMaskedPatchOffsets;

		public CompatibilityOptions(Configuration cfg)
		{
			FixNegativePatchOffsets = cfg.ReadSetting("compatibility.fixnegativepatchoffsets", false);
			FixMaskedPatchOffsets = cfg.ReadSetting("compatibility.fixmaskedpatchoffsets", false);
		}
	}

	public enum SkewStyle
	{
		None,
		GZDoom,
		EternityEngine
	}

	public class GameConfiguration
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		private readonly Configuration cfg;
		
		private readonly string configname;
		private readonly string enginename;
		private readonly float defaulttexturescale;
		private readonly float defaultflatscale;
		private readonly string defaultwalltexture;
		private readonly string defaultfloortexture;
		private readonly string defaultceilingtexture;
		private readonly bool scaledtextureoffsets;
		private readonly bool scaledflatoffsets;
		private readonly string defaultsavecompiler;
		private readonly string defaulttestcompiler;
		private readonly string formatinterface;
		private readonly string defaultlinedefactivation;
		private readonly string singlesidedflag;
		private readonly string doublesidedflag;
		private readonly string impassableflag;
		private readonly string upperunpeggedflag;
		private readonly string lowerunpeggedflag;
		private readonly string pegmidtextureflag;
		private readonly string slopeskewflag;
		private readonly string nomidtextureskewflag;
		private readonly bool mixtexturesflats;
		private readonly bool generalizedactions;
		private readonly bool generalizedeffects;
		private readonly int start3dmodethingtype;
		private readonly int linedefactivationsfilter;
		private readonly string testparameters;
		private readonly bool testshortpaths;
		private readonly bool testlinuxpaths;
		private readonly string makedoortrack;
		private readonly string makedoordoor;
		private readonly string makedoorceil;
		private readonly int makedooraction;
		private readonly int makedooractivate;
		private readonly int[] makedoorargs;
		private readonly Dictionary<string, bool> makedoorflags;
		private readonly bool linetagindicatesectors;
		private readonly string decorategames;
		private string skyflatname;
		private readonly Dictionary<string, string> defaultskytextures;
		private readonly int maxtexturenamelength;
		private readonly bool longtexturenames;
		private readonly int leftboundary;
		private readonly int rightboundary;
		private readonly int topboundary;
		private readonly int bottomboundary;
		private readonly int safeboundary;
		private readonly bool doomlightlevels;
		private readonly bool doomthingrotationangles;
		private readonly string actionspecialhelp;
		private readonly string thingclasshelp;
		private readonly bool sidedefcompressionignoresaction;
		private readonly bool localsidedeftextureoffsets;
		private readonly bool effect3dfloorsupport;
		private readonly bool planeequationsupport;
		private readonly bool vertexheightsupport;
		private readonly bool distinctfloorandceilingbrightness;
		private readonly bool distinctwallbrightness;
		private readonly bool distinctsidedefpartbrightness;
		private readonly bool sectormultitag;
		private readonly bool sidedeftextureskewing;
		private readonly int maxcolormapalpha;
		private readonly int numbrightnesslevels;
		private readonly bool soundsupport;
		private readonly bool automapsupport;
		private readonly bool dynamiclightsupport;
		private readonly bool modelrendersupport;

		private readonly List<SkillInfo> skills;

		private readonly Dictionary<string, MapLumpInfo> maplumps;

		private readonly bool doommapformat;
		private readonly bool hexenmapformat;
		private readonly bool universalmapformat;

		private readonly StaticLimits staticlimits;

		private readonly int visplaneviewheightdefault;
		private readonly Dictionary<string, string> visplaneviewheights;

		private readonly IDictionary textureranges;
		private readonly IDictionary hiresranges;
		private readonly IDictionary flatranges;
		private readonly IDictionary patchranges;
		private readonly IDictionary spriteranges;
		private readonly IDictionary colormapranges;
		private readonly IDictionary voxelranges;
		
		private readonly List<string> defaultthingflags;
		private readonly Dictionary<string, string> thingflags;
		private readonly List<ThingCategory> thingcategories;
		private readonly Dictionary<int, ThingTypeInfo> things;
		private readonly List<FlagTranslation> thingflagstranslation;
		private readonly Dictionary<string, ThingFlagsCompareGroup> thingflagscompare;
		private readonly Dictionary<string, string> thingrenderstyles;
		
		private readonly Dictionary<string, string> linedefflags;
		private readonly List<string> sortedlinedefflags;
		private readonly Dictionary<int, LinedefActionInfo> linedefactions;
		private readonly List<LinedefActionInfo> sortedlinedefactions;
		private readonly List<LinedefActionCategory> actioncategories;
		private readonly List<LinedefActivateInfo> linedefactivates;
		private readonly List<GeneralizedCategory> genactioncategories;
		private readonly List<FlagTranslation> linedefflagstranslation;
		private readonly Dictionary<string, string> linedefrenderstyles;

		private readonly Dictionary<string, string> sidedefflags;
		
		private readonly Dictionary<string, string> sectorflags;
		private readonly Dictionary<string, string> sectorflagscategories;
		private readonly Dictionary<string, string> ceilportalflags;
		private readonly Dictionary<string, string> floorportalflags;
		private readonly Dictionary<int, SectorEffectInfo> sectoreffects;
		private readonly List<SectorEffectInfo> sortedsectoreffects;
		private readonly List<GeneralizedOption> geneffectoptions;
		private readonly StepsList brightnesslevels;
		private readonly Dictionary<string, string> sectorrenderstyles;
		private readonly Dictionary<string, string> sectorportalrenderstyles;

		private readonly List<UniversalFieldInfo> linedeffields;
		private readonly List<UniversalFieldInfo> sectorfields;
		private readonly List<UniversalFieldInfo> sidedeffields;
		private readonly List<UniversalFieldInfo> thingfields;
		private readonly List<UniversalFieldInfo> vertexfields;
		
		private readonly Dictionary<string, EnumList> enums;

		private HashSet<string> damagetypes;

		private HashSet<string> internalsoundnames;

		private HashSet<string> triggerertypes;

		private HashSet<string> ignoreddirectories;
		private HashSet<string> ignoredextensions;

		private List<RequiredArchive> requiredarchives;
		
		private readonly List<DefinedTextureSet> texturesets;
		private readonly List<ThingsFilter> thingfilters;

		private readonly string basegame;

        private readonly bool buggymodeldefpitch;

		CompatibilityOptions compatibility;

		private DehackedData dehackeddata;

		private SkewStyle skewstyle;

        #endregion

        #region ================== Properties

        public string Name { get { return configname; } }
		public string EngineName { get { return enginename; } }
		public string DefaultSaveCompiler { get { return defaultsavecompiler; } }
		public string DefaultTestCompiler { get { return defaulttestcompiler; } }
		public float DefaultTextureScale { get { return defaulttexturescale; } }
		public float DefaultFlatScale { get { return defaultflatscale; } }
		public string DefaultWallTexture { get { return defaultwalltexture; } }
		public string DefaultFloorTexture { get { return defaultfloortexture; } }
		public string DefaultCeilingTexture { get { return defaultceilingtexture; } }
		public bool ScaledTextureOffsets { get { return scaledtextureoffsets; } }
		public bool ScaledFlatOffsets { get { return scaledflatoffsets; } }
		public string FormatInterface { get { return formatinterface; } }
		public string DefaultLinedefActivationFlag { get { return defaultlinedefactivation; } }
		public string SingleSidedFlag { get { return singlesidedflag; } }
		public string DoubleSidedFlag { get { return doublesidedflag; } }
		public string ImpassableFlag { get { return impassableflag; } }
		public string UpperUnpeggedFlag { get { return upperunpeggedflag; } }
		public string LowerUnpeggedFlag { get { return lowerunpeggedflag; } }
		public string PegMidtextureFlag { get { return pegmidtextureflag; } }
		public string SlopeSkewFlag { get { return slopeskewflag; } }
		public string NoMidtextureSkewFlag { get { return nomidtextureskewflag; } }
		public bool MixTexturesFlats { get { return mixtexturesflats; } }
		public bool GeneralizedActions { get { return generalizedactions; } }
		public bool GeneralizedEffects { get { return generalizedeffects; } }
		public int Start3DModeThingType { get { return start3dmodethingtype; } }
		public int LinedefActivationsFilter { get { return linedefactivationsfilter; } }
		public string TestParameters { get { return testparameters; } }
		internal bool SupportsSeparateTestGameFolder { get; }
		internal bool AutoLoadsSRB2Resources { get; }
		public bool TestShortPaths { get { return testshortpaths; } }
		public bool TestLinuxPaths { get; internal set; }
		public string MakeDoorTrack { get { return makedoortrack; } }
		public string MakeDoorDoor { get { return makedoordoor; } }
		public string MakeDoorCeiling { get { return makedoorceil; } }
		public int MakeDoorAction { get { return makedooraction; } }
		public int MakeDoorActivate { get { return makedooractivate; } }
		public Dictionary<string, bool> MakeDoorFlags { get { return makedoorflags; } }
		public int[] MakeDoorArgs { get { return makedoorargs; } }
		public bool LineTagIndicatesSectors { get { return linetagindicatesectors ; } }
		public string DecorateGames { get { return decorategames; } }
		public string SkyFlatName { get { return skyflatname; } internal set { skyflatname = value; } }
		public Dictionary<string, string> DefaultSkyTextures { get { return defaultskytextures; } }
		public int MaxTextureNameLength { get { return maxtexturenamelength; } }
		public bool UseLongTextureNames { get { return longtexturenames; } }
		public int LeftBoundary { get { return leftboundary; } }
		public int RightBoundary { get { return rightboundary; } }
		public int TopBoundary { get { return topboundary; } }
		public int BottomBoundary { get { return bottomboundary; } }
		public int SafeBoundary { get { return safeboundary; } }
		public bool DoomLightLevels { get { return doomlightlevels; } }
		public bool DoomThingRotationAngles { get { return doomthingrotationangles; } }
		public string ActionSpecialHelp { get { return actionspecialhelp; } }
		public string ThingClassHelp { get { return thingclasshelp; } }
		internal bool SidedefCompressionIgnoresAction { get { return sidedefcompressionignoresaction; } }

		public List<SkillInfo> Skills { get { return skills; } }
		
		public Dictionary<string, MapLumpInfo> MapLumps { get { return maplumps; } }

		public bool UDMF { get { return universalmapformat; } }
		public bool HEXEN { get { return hexenmapformat; } }
		public bool DOOM { get { return doommapformat; } }

		public StaticLimits StaticLimits { get { return staticlimits; } }

		public int VisplaneViewHeightDefault { get { return visplaneviewheightdefault; } }
		public Dictionary<string, string> VisplaneViewHeights { get { return visplaneviewheights; } }

		public bool UseLocalSidedefTextureOffsets { get { return localsidedeftextureoffsets; } }
		public bool Effect3DFloorSupport { get { return effect3dfloorsupport; } }
		public bool PlaneEquationSupport { get { return planeequationsupport; } }
		public bool VertexHeightSupport { get { return vertexheightsupport; } }
		public bool DistinctFloorAndCeilingBrightness { get { return distinctfloorandceilingbrightness; } }
		public bool DistinctWallBrightness { get { return distinctwallbrightness; } }
		public bool DistinctSidedefPartBrightness { get { return distinctsidedefpartbrightness; } }
		public bool SectorMultiTag { get { return sectormultitag; } }
		public bool SidedefTextureSkewing { get { return sidedeftextureskewing; } }
		public int MaxColormapAlpha { get { return maxcolormapalpha; } }
		public int NumBrightnessLevels { get { return numbrightnesslevels; } }
		public bool SoundSupport { get { return soundsupport; } }
		public bool AutomapSupport { get { return automapsupport; } }
		public bool DynamicLightSupport { get { return dynamiclightsupport; } }
		public bool ModelRenderSupport { get { return modelrendersupport; } }

		public IDictionary TextureRanges { get { return textureranges; } }
		public IDictionary HiResRanges { get { return hiresranges; } }
		public IDictionary FlatRanges { get { return flatranges; } }
		public IDictionary PatchRanges { get { return patchranges; } }
		public IDictionary SpriteRanges { get { return spriteranges; } }
		public IDictionary ColormapRanges { get { return colormapranges; } }
		public IDictionary VoxelRanges { get { return voxelranges; } }

		public ICollection<string> DefaultThingFlags { get { return defaultthingflags; } }
		public IDictionary<string, string> ThingFlags { get { return thingflags; } }
		public List<FlagTranslation> ThingFlagsTranslation { get { return thingflagstranslation; } }
		public Dictionary<string, ThingFlagsCompareGroup> ThingFlagsCompare { get { return thingflagscompare; } }
		public Dictionary<string, string> ThingRenderStyles { get { return thingrenderstyles; } }
		public IReadOnlyDictionary<int, ThingTypeInfo> ThingTypes { get { return things; } }
		
		public IDictionary<string, string> LinedefFlags { get { return linedefflags; } }
		public List<string> SortedLinedefFlags { get { return sortedlinedefflags; } }
		public IDictionary<int, LinedefActionInfo> LinedefActions { get { return linedefactions; } }
		public List<LinedefActionInfo> SortedLinedefActions { get { return sortedlinedefactions; } }
		public List<LinedefActionCategory> ActionCategories { get { return actioncategories; } }
		public List<LinedefActivateInfo> LinedefActivates { get { return linedefactivates; } }
		public List<GeneralizedCategory> GenActionCategories { get { return genactioncategories; } }
		public List<FlagTranslation> LinedefFlagsTranslation { get { return linedefflagstranslation; } }
		public Dictionary<string, string> LinedefRenderStyles { get { return linedefrenderstyles; } }

		public IDictionary<string, string> SidedefFlags { get { return sidedefflags; } }

		public IDictionary<string, string> SectorFlags { get { return sectorflags; } }
		public IDictionary<string, string> SectorFlagsCategories { get { return sectorflagscategories; } }
		public IDictionary<string, string> CeilingPortalFlags { get { return ceilportalflags; } }
		public IDictionary<string, string> FloorPortalFlags { get { return floorportalflags; } }
		public IDictionary<int, SectorEffectInfo> SectorEffects { get { return sectoreffects; } }
		public List<SectorEffectInfo> SortedSectorEffects { get { return sortedsectoreffects; } }
		public List<GeneralizedOption> GenEffectOptions { get { return geneffectoptions; } }
		public StepsList BrightnessLevels { get { return brightnesslevels; } }
		public Dictionary<string, string> SectorRenderStyles { get { return sectorrenderstyles; } }
		public Dictionary<string, string> SectorPortalRenderStyles { get { return sectorportalrenderstyles; } }

		public List<UniversalFieldInfo> LinedefFields { get { return linedeffields; } }
		public List<UniversalFieldInfo> SectorFields { get { return sectorfields; } }
		public List<UniversalFieldInfo> SidedefFields { get { return sidedeffields; } }
		public List<UniversalFieldInfo> ThingFields { get { return thingfields; } }
		public List<UniversalFieldInfo> VertexFields { get { return vertexfields; } }

		public IDictionary<string, EnumList> Enums { get { return enums; } }

		internal IEnumerable<string> DamageTypes { get { return damagetypes; } }

		internal HashSet<string> InternalSoundNames { get { return internalsoundnames; } }

		internal IEnumerable<string> TriggererTypes { get { return triggerertypes; } }

		internal HashSet<string> IgnoredFileExtensions { get { return ignoredextensions; } }
		internal HashSet<string> IgnoredDirectoryNames { get { return ignoreddirectories; } }

		internal List<RequiredArchive> RequiredArchives { get { return requiredarchives; } }

		internal List<DefinedTextureSet> TextureSets { get { return texturesets; } }
		public List<ThingsFilter> ThingsFilters { get { return thingfilters; } }

		public string BaseGame { get { return basegame; } }

        public bool BuggyModelDefPitch { get { return buggymodeldefpitch; } }

		public CompatibilityOptions Compatibility { get { return compatibility; } }

		public DehackedData DehackedData { get { return dehackeddata; } }

		public SkewStyle SkewStyle { get { return skewstyle; } }
		
		#endregion

		#region ================== Constructor / Disposer

		internal GameConfiguration(Configuration cfg)
		{
			this.cfg = cfg;
			this.thingflags = new Dictionary<string, string>(StringComparer.Ordinal);
			this.defaultthingflags = new List<string>();
			this.thingcategories = new List<ThingCategory>();
			this.things = new Dictionary<int, ThingTypeInfo>();
			this.linedefflags = new Dictionary<string, string>(StringComparer.Ordinal);
			this.sortedlinedefflags = new List<string>();
			this.linedefactions = new Dictionary<int, LinedefActionInfo>();
			this.actioncategories = new List<LinedefActionCategory>();
			this.sortedlinedefactions = new List<LinedefActionInfo>();
			this.linedefactivates = new List<LinedefActivateInfo>();
			this.sidedefflags = new Dictionary<string, string>(StringComparer.Ordinal);
			this.genactioncategories = new List<GeneralizedCategory>();
			this.sectorflags = new Dictionary<string, string>(StringComparer.Ordinal);
			this.sectorflagscategories = new Dictionary<string, string>(StringComparer.Ordinal);
			this.ceilportalflags = new Dictionary<string, string>(StringComparer.Ordinal);
			this.floorportalflags = new Dictionary<string, string>(StringComparer.Ordinal);
			this.sectoreffects = new Dictionary<int, SectorEffectInfo>();
			this.sortedsectoreffects = new List<SectorEffectInfo>();
			this.geneffectoptions = new List<GeneralizedOption>();
			this.enums = new Dictionary<string, EnumList>(StringComparer.Ordinal);
			this.skills = new List<SkillInfo>();
			this.texturesets = new List<DefinedTextureSet>();
			this.makedoorargs = new int[Linedef.NUM_ARGS];
			this.maplumps = new Dictionary<string, MapLumpInfo>(StringComparer.Ordinal);
			this.thingflagstranslation = new List<FlagTranslation>();
			this.linedefflagstranslation = new List<FlagTranslation>();
			this.thingfilters = new List<ThingsFilter>();
			this.thingflagscompare = new Dictionary<string, ThingFlagsCompareGroup>();
			this.brightnesslevels = new StepsList();
			this.makedoorflags = new Dictionary<string, bool>(StringComparer.Ordinal);
			this.linedefrenderstyles = new Dictionary<string, string>(StringComparer.Ordinal);
			this.sectorrenderstyles = new Dictionary<string, string>(StringComparer.Ordinal);
			this.sectorportalrenderstyles = new Dictionary<string, string>(StringComparer.Ordinal);
			this.thingrenderstyles = new Dictionary<string, string>(StringComparer.Ordinal);
			this.defaultskytextures = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			
			configname = cfg.ReadSetting("game", "<unnamed game>");

			basegame = cfg.ReadSetting("basegame", string.Empty).ToLowerInvariant();
			if(!GameType.GameTypes.Contains(basegame))
			{
				if(!string.IsNullOrEmpty(basegame))
					General.ErrorLogger.Add(ErrorType.Error, "Unknown basegame value specified in current Game Configuration: \"" + basegame + "\"");
				basegame = GameType.UNKNOWN;
			}

			enginename = cfg.ReadSetting("engine", "");
			if(Environment.OSVersion.Platform == PlatformID.Unix)
			{	
				defaultsavecompiler = cfg.ReadSetting("defaultsavecompiler_linux", "");
				defaulttestcompiler = cfg.ReadSetting("defaulttestcompiler_linux", "");
			}
			else
			{
				defaultsavecompiler = cfg.ReadSetting("defaultsavecompiler", "");
				defaulttestcompiler = cfg.ReadSetting("defaulttestcompiler", "");
			}
			defaulttexturescale = cfg.ReadSetting("defaulttexturescale", 1f);
			defaultflatscale = cfg.ReadSetting("defaultflatscale", 1f);
			defaultwalltexture = cfg.ReadSetting("defaultwalltexture", "STARTAN");
			defaultfloortexture = cfg.ReadSetting("defaultfloortexture", "FLOOR0_1");
			defaultceilingtexture = cfg.ReadSetting("defaultceilingtexture", "CEIL1_1");
			scaledtextureoffsets = cfg.ReadSetting("scaledtextureoffsets", true);
			scaledflatoffsets = cfg.ReadSetting("scaledflatoffsets", true);
			formatinterface = cfg.ReadSetting("formatinterface", "");
			mixtexturesflats = cfg.ReadSetting("mixtexturesflats", false);
			generalizedactions = cfg.ReadSetting("generalizedlinedefs", false);
			generalizedeffects = cfg.ReadSetting("generalizedsectors", false);
			start3dmodethingtype = cfg.ReadSetting("start3dmode", 0);
			linedefactivationsfilter = cfg.ReadSetting("linedefactivationsfilter", 0);
			testparameters = cfg.ReadSetting("testparameters", "");
			SupportsSeparateTestGameFolder = Path.DirectorySeparatorChar == '\\' && cfg.ReadSetting("testseparategamefolder", false);
			AutoLoadsSRB2Resources = cfg.ReadSetting("autoloadsrb2resources", false);
			testshortpaths = cfg.ReadSetting("testshortpaths", false);
			testlinuxpaths = cfg.ReadSetting("testlinuxpaths", false);
			makedoortrack = cfg.ReadSetting("makedoortrack", "-");
			makedoordoor = cfg.ReadSetting("makedoordoor", "-");
			makedoorceil = cfg.ReadSetting("makedoorceil", "-");
			makedooraction = cfg.ReadSetting("makedooraction", 0);
			makedooractivate = cfg.ReadSetting("makedooractivate", 0);
			linetagindicatesectors = cfg.ReadSetting("linetagindicatesectors", false);
			decorategames = cfg.ReadSetting("decorategames", "");
			skyflatname = cfg.ReadSetting("skyflatname", "F_SKY1");
			leftboundary = cfg.ReadSetting("leftboundary", -32768);
			rightboundary = cfg.ReadSetting("rightboundary", 32767);
			topboundary = cfg.ReadSetting("topboundary", 32767);
			bottomboundary = cfg.ReadSetting("bottomboundary", -32768);
			safeboundary = cfg.ReadSetting("safeboundary", 32767);
			doomlightlevels = cfg.ReadSetting("doomlightlevels", true);
			doomthingrotationangles = cfg.ReadSetting("doomthingrotationangles", false);
			actionspecialhelp = cfg.ReadSetting("actionspecialhelp", string.Empty);
			thingclasshelp = cfg.ReadSetting("thingclasshelp", string.Empty);
			sidedefcompressionignoresaction = cfg.ReadSetting("sidedefcompressionignoresaction", false);
			defaultlinedefactivation = cfg.ReadSetting("defaultlinedefactivation", "");
			localsidedeftextureoffsets = (cfg.ReadSetting("localsidedeftextureoffsets", false));
			effect3dfloorsupport = cfg.ReadSetting("effect3dfloorsupport", false);
			planeequationsupport = cfg.ReadSetting("planeequationsupport", false);
			vertexheightsupport = cfg.ReadSetting("vertexheightsupport", false);
			sidedeftextureskewing = cfg.ReadSetting("sidedeftextureskewing", false);
			distinctfloorandceilingbrightness = cfg.ReadSetting("distinctfloorandceilingbrightness", false);
			distinctwallbrightness = cfg.ReadSetting("distinctwallbrightness", false);
			distinctsidedefpartbrightness = cfg.ReadSetting("distinctsidedefpartbrightness", false);
			sectormultitag = cfg.ReadSetting("sectormultitag", false);
			for (int i = 0; i < Linedef.NUM_ARGS; i++) makedoorargs[i] = cfg.ReadSetting("makedoorarg" + i.ToString(CultureInfo.InvariantCulture), 0);
			maxcolormapalpha = cfg.ReadSetting("maxcolormapalpha", 25);
			numbrightnesslevels = cfg.ReadSetting("numbrightnesslevels", 32);
			for (int i = 0; i < makedoorargs.Length; i++) makedoorargs[i] = cfg.ReadSetting("makedoorarg" + i.ToString(CultureInfo.InvariantCulture), 0);
			soundsupport = cfg.ReadSetting("soundsupport", true);
			automapsupport = cfg.ReadSetting("automapsupport", true);
			dynamiclightsupport = cfg.ReadSetting("dynamiclightsupport", false);
			modelrendersupport = cfg.ReadSetting("modelrendersupport", false);

			universalmapformat = (formatinterface == "UniversalMapSetIO");
			hexenmapformat = (formatinterface == "HexenMapSetIO");
			doommapformat = (formatinterface == "DoomMapSetIO");

			staticlimits = new StaticLimits(cfg);

			visplaneviewheightdefault = cfg.ReadSetting("visplaneexplorer.viewheightdefault", 41);
			visplaneviewheights = new Dictionary<string, string>(StringComparer.Ordinal);
			LoadStringDictionary(visplaneviewheights, "visplaneexplorer.viewheights");

			longtexturenames = cfg.ReadSetting("longtexturenames", false);
			maxtexturenamelength = (longtexturenames ? short.MaxValue : DataManager.CLASIC_IMAGE_NAME_LENGTH);

            buggymodeldefpitch = cfg.ReadSetting("buggymodeldefpitch", false);

			object obj = cfg.ReadSettingObject("singlesidedflag", 0);
			if(obj is int) singlesidedflag = ((int)obj).ToString(CultureInfo.InvariantCulture); else singlesidedflag = obj.ToString();
			obj = cfg.ReadSettingObject("doublesidedflag", 0);
			if(obj is int) doublesidedflag = ((int)obj).ToString(CultureInfo.InvariantCulture); else doublesidedflag = obj.ToString();
			obj = cfg.ReadSettingObject("impassableflag", 0);
			if(obj is int) impassableflag = ((int)obj).ToString(CultureInfo.InvariantCulture); else impassableflag = obj.ToString();
			obj = cfg.ReadSettingObject("upperunpeggedflag", 0);
			if(obj is int) upperunpeggedflag = ((int)obj).ToString(CultureInfo.InvariantCulture); else upperunpeggedflag = obj.ToString();
			obj = cfg.ReadSettingObject("lowerunpeggedflag", 0);
			if(obj is int) lowerunpeggedflag = ((int)obj).ToString(CultureInfo.InvariantCulture); else lowerunpeggedflag = obj.ToString();
			obj = cfg.ReadSettingObject("pegmidtextureflag", 0);
			if (obj is int)
				pegmidtextureflag = ((int)obj == 0) ? lowerunpeggedflag : ((int)obj).ToString(CultureInfo.InvariantCulture);
			else
				pegmidtextureflag = obj.ToString();
			obj = cfg.ReadSettingObject("slopeskewflag", 0);
			if (obj is int) slopeskewflag = ((int)obj).ToString(CultureInfo.InvariantCulture); else slopeskewflag = obj.ToString();
			obj = cfg.ReadSettingObject("nomidtextureskewflag", 0);
			if (obj is int) nomidtextureskewflag = ((int)obj).ToString(CultureInfo.InvariantCulture); else nomidtextureskewflag = obj.ToString();

			textureranges = cfg.ReadSetting("textures", new Hashtable());
			hiresranges = cfg.ReadSetting("hires", new Hashtable());
			flatranges = cfg.ReadSetting("flats", new Hashtable());
			patchranges = cfg.ReadSetting("patches", new Hashtable());
			spriteranges = cfg.ReadSetting("sprites", new Hashtable());
			colormapranges = cfg.ReadSetting("colormaps", new Hashtable());
			voxelranges = cfg.ReadSetting("voxels", new Hashtable());
			
			LoadMapLumps();
			
			LoadSkills();

			LoadEnums();

			char[] splitter = {' '};
			damagetypes = new HashSet<string>(cfg.ReadSetting("damagetypes", "None").Split(splitter, StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
			internalsoundnames = new HashSet<string>(cfg.ReadSetting("internalsoundnames", string.Empty).Split(splitter, StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
			triggerertypes = new HashSet<string>(cfg.ReadSetting("triggerertypes", string.Empty).Split(splitter, StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);

			ignoreddirectories = new HashSet<string>(cfg.ReadSetting("ignoreddirectories", string.Empty).Split(splitter, StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
			ignoredextensions = new HashSet<string>(cfg.ReadSetting("ignoredextensions", string.Empty).Split(splitter, StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);

			IDictionary requiredArchives = cfg.ReadSetting("requiredarchives", new Hashtable());
			requiredarchives = new List<RequiredArchive>();
			foreach (DictionaryEntry cde in requiredArchives)
            {
				string filename = cfg.ReadSetting("requiredarchives." + cde.Key + ".filename", "gzdoom.pk3");
				bool exclude = cfg.ReadSetting("requiredarchives." + cde.Key + ".need_exclude", true);
				IDictionary entries = cfg.ReadSetting("requiredarchives." + cde.Key, new Hashtable());
				List<RequiredArchiveEntry> reqEntries = new List<RequiredArchiveEntry>();
				foreach (DictionaryEntry cde2 in entries)
                {
					if ((string)cde2.Key == "filename") continue;
					string lumpname = cfg.ReadSetting("requiredarchives." + cde.Key + "." + cde2.Key + ".lump", (string)null);
					string classname = cfg.ReadSetting("requiredarchives." + cde.Key + "." + cde2.Key + ".class", (string)null);
					reqEntries.Add(new RequiredArchiveEntry(classname, lumpname));
                }
				requiredarchives.Add(new RequiredArchive((string)cde.Key, filename, exclude, reqEntries));
            }

			LoadThingFlags();
			LoadDefaultThingFlags();
			LoadThingCategories();
			LoadStringDictionary(thingrenderstyles, "thingrenderstyles");
			
			LoadLinedefFlags();
			LoadLinedefActions();
			LoadLinedefActivations();
			LoadLinedefGeneralizedActions();
			LoadStringDictionary(linedefrenderstyles, "linedefrenderstyles");

			LoadStringDictionary(sidedefflags, "sidedefflags");

			LoadStringDictionary(sectorflags, "sectorflags");
			LoadStringDictionary(sectorflagscategories, "sectorflagscategories");
			foreach (string key in sectorflags.Keys)
			{
				if (!sectorflagscategories.Keys.Contains(key))
					sectorflagscategories.Add(key, "regular");
			}

			LoadStringDictionary(ceilportalflags, "ceilingportalflags");
			LoadStringDictionary(floorportalflags, "floorportalflags");
			LoadBrightnessLevels();
			LoadSectorEffects();
			LoadSectorGeneralizedEffects();
			LoadStringDictionary(sectorrenderstyles, "sectorrenderstyles");
			LoadStringDictionary(sectorportalrenderstyles, "sectorportalrenderstyles");
			
			linedeffields = LoadUniversalFields("linedef");
			sectorfields = LoadUniversalFields("sector");
			sidedeffields = LoadUniversalFields("sidedef");
			thingfields = LoadUniversalFields("thing");
			vertexfields = LoadUniversalFields("vertex");

			LoadTextureSets();
			LoadThingFilters();

			LoadDefaultSkies();

			LoadMakeDoorFlags();

			compatibility = new CompatibilityOptions(cfg);

			dehackeddata = new DehackedData(cfg, "dehacked");

			skewstyle = SkewStyle.None;
			if (sidedeftextureskewing)
			{
				if (sidedeffields.Any(lf => lf.Name == "skew_top" || lf.Name == "skew_middle" || lf.Name == "skew_bottom"))
					skewstyle = SkewStyle.GZDoom;
				else if (sidedeffields.Any(lf => lf.Name == "skew_top_type" || lf.Name == "skew_middle_type" || lf.Name == "skew_bottom_type"))
					skewstyle = SkewStyle.EternityEngine;
			}
		}

		~GameConfiguration()
		{
			foreach(ThingCategory tc in thingcategories) tc.Dispose();
			foreach(LinedefActionCategory ac in actioncategories) ac.Dispose();
			foreach(ThingsFilter tf in thingfilters) tf.Dispose();
			foreach(GeneralizedCategory gc in genactioncategories) gc.Dispose();
		}
		
		#endregion

		#region ================== Loading
		
		private void LoadMapLumps() 
		{
			IDictionary dic = cfg.ReadSetting("maplumpnames", new Hashtable());
			foreach(DictionaryEntry de in dic)
			{
				MapLumpInfo lumpinfo = new MapLumpInfo(de.Key.ToString(), cfg);
				maplumps.Add(de.Key.ToString(), lumpinfo);
			}
		}
		
		private void LoadEnums() 
		{
			IDictionary dic = cfg.ReadSetting("enums", new Hashtable());
			foreach(DictionaryEntry de in dic)
			{
				EnumList list = new EnumList(de.Key.ToString(), cfg);
				enums.Add(de.Key.ToString(), list);
			}
		}
		
		private List<UniversalFieldInfo> LoadUniversalFields(string elementname)
		{
			List<UniversalFieldInfo> list = new List<UniversalFieldInfo>();

			IDictionary dic = cfg.ReadSetting("universalfields." + elementname, new Hashtable());
			foreach(DictionaryEntry de in dic)
			{
#if !DEBUG
				try
				{
#endif
					UniversalFieldInfo uf = new UniversalFieldInfo(elementname, de.Key.ToString(), this.Name, cfg, enums);
					list.Add(uf);
#if !DEBUG
				}
				catch(Exception)
				{
					General.ErrorLogger.Add(ErrorType.Warning, "Unable to read universal field definition \"universalfields." + elementname + "." + de.Key + "\" from game configuration \"" + this.Name + "\"");
				}
#endif
			}

			return list;
		}
		
		private void LoadThingCategories()
		{
			IDictionary dic = cfg.ReadSetting("thingtypes", new Hashtable());
			foreach(DictionaryEntry de in dic)
			{
				if(de.Value is IDictionary)
				{
					ThingCategory thingcat = new ThingCategory(cfg, null, de.Key.ToString(), enums);

					if(thingcat.IsValid)
					{
						AddThingsFromCategory(thingcat);

						thingcategories.Add(thingcat);
					}
				}
			}
		}

		private void AddThingsFromCategory(ThingCategory thingcat) 
		{
			if(!thingcat.IsValid) return;
			
			foreach(ThingTypeInfo t in thingcat.Things) 
			{
				if(!things.ContainsKey(t.Index)) 
					things.Add(t.Index, t);
				else
					General.ErrorLogger.Add(ErrorType.Warning, "Thing number " + t.Index + " is defined more than once (as \"" + things[t.Index].Title + "\" and \"" + t.Title + "\") in the \"" + this.Name + "\" game configuration");
			}

			foreach(ThingCategory c in thingcat.Children) AddThingsFromCategory(c);
		}
		
		private void LoadLinedefFlags()
		{
			LoadStringDictionary(linedefflags, "linedefflags");
			
			IDictionary dic = cfg.ReadSetting("linedefflagstranslation", new Hashtable());
			foreach(DictionaryEntry de in dic)
				linedefflagstranslation.Add(new FlagTranslation(de));
			
			MapSetIO io = MapSetIO.Create(formatinterface);
			if(io.HasNumericLinedefFlags)
			{
				List<int> sortlist = new List<int>(linedefflags.Count);
				foreach(KeyValuePair<string, string> f in linedefflags)
				{
					int num;
					if(int.TryParse(f.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out num)) sortlist.Add(num);
				}
				
				sortlist.Sort();
				
				foreach(int i in sortlist)
					sortedlinedefflags.Add(i.ToString(CultureInfo.InvariantCulture));
			}
			
			linedefflagstranslation.Sort();
		}

		private void LoadLinedefActions()
		{
			Dictionary<string, LinedefActionCategory> cats = new Dictionary<string, LinedefActionCategory>(StringComparer.Ordinal);

			IDictionary dic = cfg.ReadSetting("linedeftypes", new Hashtable());
			foreach(DictionaryEntry cde in dic)
			{
				if(cde.Value is IDictionary)
				{
					string cattitle = cfg.ReadSetting("linedeftypes." + cde.Key + ".title", "");

					LinedefActionCategory ac;
					if(cats.ContainsKey(cde.Key.ToString()))
						ac = cats[cde.Key.ToString()];
					else
					{
						ac = new LinedefActionCategory(cde.Key.ToString(), cattitle);
						cats.Add(cde.Key.ToString(), ac);
					}

					IDictionary catdic = cfg.ReadSetting("linedeftypes." + cde.Key, new Hashtable());
					foreach(DictionaryEntry de in catdic)
					{
						int actionnumber;
						if(int.TryParse(de.Key.ToString(),
							NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite,
							CultureInfo.InvariantCulture, out actionnumber))
						{
							if(de.Value is IDictionary)
							{
								if(linedefactions.ContainsKey(actionnumber))
								{
									General.ErrorLogger.Add(ErrorType.Error, "Structure \"linedeftypes\" contains duplicate action definition for action " + actionnumber 
										+ " in the \"" + this.Name + "\" game configuration. If you want to override the existing action definition, make sure to put it in the same category (\"" 
										+ linedefactions[actionnumber].Category + "\").");
								}
								else
								{
									LinedefActionInfo ai = new LinedefActionInfo(actionnumber, cfg, cde.Key.ToString(), enums);
									
									sortedlinedefactions.Add(ai);
									linedefactions.Add(actionnumber, ai);
									ac.Add(ai);
								}
							}
							else
							{
								if(de.Value != null)
									General.ErrorLogger.Add(ErrorType.Warning, "Structure \"linedeftypes\" contains invalid types in the \"" + this.Name + "\" game configuration. All types must be expanded structures.");
							}
						}
					}
				}
			}

			sortedlinedefactions.Sort();
			
			actioncategories.Clear();
			actioncategories.AddRange(cats.Values);

			actioncategories.Sort();
		}

		private void LoadLinedefActivations()
		{
			IDictionary dic = cfg.ReadSetting("linedefactivations", new Hashtable());
			foreach(DictionaryEntry de in dic)
			{
				if (de.Value is ICollection)
				{
					string name = cfg.ReadSetting("linedefactivations." + de.Key.ToString() + ".name", de.Key.ToString());
					bool istrigger = cfg.ReadSetting("linedefactivations." + de.Key.ToString() + ".istrigger", true);
					linedefactivates.Add(new LinedefActivateInfo(de.Key.ToString(), name, istrigger));
				}
				else
				{
					linedefactivates.Add(new LinedefActivateInfo(de.Key.ToString(), de.Value.ToString(), true));
				}
			}

			MapSetIO io = MapSetIO.Create(formatinterface);
			if(io.HasNumericLinedefActivations)
			{
				linedefactivates.Sort();
			}
		}

		private void LoadLinedefGeneralizedActions()
		{
			IDictionary dic = cfg.ReadSetting("gen_linedeftypes", new Hashtable());
			foreach(DictionaryEntry de in dic)
			{
				if(de.Value is IDictionary)
				{
					genactioncategories.Add(new GeneralizedCategory("gen_linedeftypes", de.Key.ToString(), cfg));
				}
				else
				{
					General.ErrorLogger.Add(ErrorType.Warning, "Structure \"gen_linedeftypes\" contains invalid entries in the \"" + this.Name + "\" game configuration");
				}
			}
		}

		private void LoadSectorEffects()
		{
			IDictionary dic = cfg.ReadSetting("sectortypes", new Hashtable());
			foreach(DictionaryEntry de in dic)
			{
				int actionnumber;
				if(int.TryParse(de.Key.ToString(),
					NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite,
					CultureInfo.InvariantCulture, out actionnumber))
				{
					SectorEffectInfo si = new SectorEffectInfo(actionnumber, de.Value.ToString(), true, false);
					
					sortedsectoreffects.Add(si);
					sectoreffects.Add(actionnumber, si);
				}
				else
				{
					General.ErrorLogger.Add(ErrorType.Warning, "Structure \"sectortypes\" contains invalid keys in the \"" + this.Name + "\" game configuration");
				}
			}

			sortedsectoreffects.Sort();
		}

		private void LoadBrightnessLevels()
		{
			IDictionary dic = cfg.ReadSetting("sectorbrightness", new Hashtable());
			foreach(DictionaryEntry de in dic)
			{
				int level;
				if(int.TryParse(de.Key.ToString(),
					NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite,
					CultureInfo.InvariantCulture, out level))
				{
					brightnesslevels.Add(level);
				}
				else
				{
					General.ErrorLogger.Add(ErrorType.Warning, "Structure \"sectorbrightness\" contains invalid keys in the \"" + this.Name + "\" game configuration");
				}
			}

			brightnesslevels.Sort();
		}

		private void LoadSectorGeneralizedEffects()
		{
			IDictionary dic = cfg.ReadSetting("gen_sectortypes", new Hashtable());
			foreach(DictionaryEntry de in dic)
			{
				IDictionary value = de.Value as IDictionary;
				if(value != null)
				{
					geneffectoptions.Add(new GeneralizedOption("gen_sectortypes", "", de.Key.ToString(), value));
				}
				else
				{
					General.ErrorLogger.Add(ErrorType.Warning, "Structure \"gen_sectortypes\" contains invalid entries in the \"" + this.Name + "\" game configuration");
				}
			}
		}

		private void LoadThingFlags()
		{
			LoadStringDictionary(thingflags, "thingflags");
			
			IDictionary dic = cfg.ReadSetting("thingflagstranslation", new Hashtable());
			foreach(DictionaryEntry de in dic)
				thingflagstranslation.Add(new FlagTranslation(de));
				
			HashSet<string> flagscache = new HashSet<string>();
			dic = cfg.ReadSetting("thingflagscompare", new Hashtable());
			foreach(DictionaryEntry de in dic)
			{
				string group = de.Key.ToString();
				thingflagscompare[group] = new ThingFlagsCompareGroup(cfg, group);
				foreach(string s in thingflagscompare[group].Flags.Keys)
				{
					if(flagscache.Contains(s))
						General.ErrorLogger.Add(ErrorType.Warning, "ThingFlagsCompare flag \"" + s + "\" is double defined in the \"" + group + "\" group of the \"" + this.Name + "\" game configuration");
					else
						flagscache.Add(s);
				}
			}

			foreach(KeyValuePair<string, ThingFlagsCompareGroup> group in thingflagscompare)
			{
				foreach(ThingFlagsCompare flag in group.Value.Flags.Values)
				{
					foreach(string s in flag.RequiredGroups)
					{
						if(!thingflagscompare.ContainsKey(s))
						{
							General.ErrorLogger.Add(ErrorType.Warning, "ThingFlagsCompare group \"" + s + "\" required by flag \"" + flag.Flag + "\" does not exist in the \"" + this.Name + "\" game configuration");
							flag.RequiredGroups.Remove(s);
						}
					}

					foreach(string s in flag.IgnoredGroups)
					{
						if(!thingflagscompare.ContainsKey(s))
						{
							General.ErrorLogger.Add(ErrorType.Warning, "ThingFlagsCompare group \"" + s + "\", ignored by flag \"" + flag.Flag + "\" does not exist in the \"" + this.Name + "\" game configuration");
							flag.IgnoredGroups.Remove(s);
						}
					}

					if(!string.IsNullOrEmpty(flag.RequiredFlag) && !flagscache.Contains(flag.RequiredFlag)) 
					{
						General.ErrorLogger.Add(ErrorType.Warning, "ThingFlagsCompare flag \"" + flag.RequiredFlag + "\", required by flag \"" + flag.Flag + "\" does not exist in the \"" + this.Name + "\" game configuration");
						flag.RequiredFlag = string.Empty;
					}
				}
			}

			thingflagstranslation.Sort();
		}

		private void LoadDefaultThingFlags()
		{
			IDictionary dic = cfg.ReadSetting("defaultthingflags", new Hashtable());
			foreach(DictionaryEntry de in dic)
			{
				if(thingflags.ContainsKey(de.Key.ToString()))
				{
					defaultthingflags.Add(de.Key.ToString());
				}
				else
				{
					General.ErrorLogger.Add(ErrorType.Warning, "Structure \"defaultthingflags\" contains unknown thing flags in the \"" + this.Name + "\" game configuration");
				}
			}
		}

		private void LoadSkills()
		{
			IDictionary dic = cfg.ReadSetting("skills", new Hashtable());
			foreach(DictionaryEntry de in dic)
			{
				int num;
				if(int.TryParse(de.Key.ToString(), out num))
				{
					skills.Add(new SkillInfo(num, de.Value.ToString()));
				}
				else
				{
					General.ErrorLogger.Add(ErrorType.Warning, "Structure \"skills\" contains invalid skill numbers in the \"" + this.Name + "\" game configuration");
				}
			}
		}
		
		private void LoadTextureSets() 
		{
			IDictionary dic = cfg.ReadSetting("texturesets", new Hashtable());
			foreach(DictionaryEntry de in dic)
			{
				DefinedTextureSet s = new DefinedTextureSet(cfg, "texturesets." + de.Key);
				texturesets.Add(s);
			}
		}
		
		private void LoadThingFilters()
		{
			IDictionary dic = cfg.ReadSetting("thingsfilters", new Hashtable());
			foreach(DictionaryEntry de in dic)
			{
				ThingsFilter f = new ThingsFilter(cfg, "thingsfilters." + de.Key);
				thingfilters.Add(f);
			}
		}

		private void LoadMakeDoorFlags()
		{
			IDictionary dic = cfg.ReadSetting("makedoorflags", new Hashtable());
			foreach(DictionaryEntry de in dic)
			{
				if(de.Key.ToString()[0] == '-')
				{
					makedoorflags[de.Key.ToString().TrimStart('-')] = false;
				}
				else
				{
					makedoorflags[de.Key.ToString()] = true;
				}
			}
		}

		private void LoadDefaultSkies()
		{
			IDictionary dic = cfg.ReadSetting("defaultskytextures", new Hashtable());
			char[] separator = new []{ ',' };
			foreach(DictionaryEntry de in dic)
			{
				string skytex = de.Key.ToString();
				if(defaultskytextures.ContainsKey(skytex))
				{
					General.ErrorLogger.Add(ErrorType.Warning, "Sky texture \"" + skytex + "\" is double defined in the \"" + this.Name + "\" game configuration");
					continue;
				}

				string[] maps = de.Value.ToString().Split(separator, StringSplitOptions.RemoveEmptyEntries);
				if(maps.Length == 0)
				{
					General.ErrorLogger.Add(ErrorType.Warning, "Sky texture \"" + skytex + "\" has no map names defined in the \"" + this.Name + "\" game configuration");
					continue;
				}

				foreach(string map in maps)
				{
					if(defaultskytextures.ContainsKey(map))
					{
						General.ErrorLogger.Add(ErrorType.Warning, "Map \"" + map + "\" is double defined in the \"DefaultSkyTextures\" block of \"" + this.Name + "\" game configuration");
						continue;
					}

					defaultskytextures[map] = skytex;
				}
			}
		}

		private void LoadStringDictionary(Dictionary<string, string> target, string settingname) 
		{
			IDictionary dic = cfg.ReadSetting(settingname, new Hashtable());
			foreach(DictionaryEntry de in dic)
				target.Add(de.Key.ToString(), de.Value.ToString());
		}
		
		#endregion

		#region ================== Methods

		public string ReadSetting(string setting, string defaultsetting) { return cfg.ReadSetting(setting, defaultsetting); }
		public int ReadSetting(string setting, int defaultsetting) { return cfg.ReadSetting(setting, defaultsetting); }
		public float ReadSetting(string setting, float defaultsetting) { return cfg.ReadSetting(setting, defaultsetting); }
		public double ReadSetting(string setting, double defaultsetting) { return cfg.ReadSetting(setting, defaultsetting); }
		public short ReadSetting(string setting, short defaultsetting) { return cfg.ReadSetting(setting, defaultsetting); }
		public long ReadSetting(string setting, long defaultsetting) { return cfg.ReadSetting(setting, defaultsetting); }
		public bool ReadSetting(string setting, bool defaultsetting) { return cfg.ReadSetting(setting, defaultsetting); }
		public byte ReadSetting(string setting, byte defaultsetting) { return cfg.ReadSetting(setting, defaultsetting); }
		public IDictionary ReadSetting(string setting, IDictionary defaultsetting) { return cfg.ReadSetting(setting, defaultsetting); }
		
		internal List<ThingCategory> GetThingCategories()
		{
			return new List<ThingCategory>(thingcategories);
		}
		
		internal Dictionary<int, ThingTypeInfo> GetThingTypes()
		{
			return new Dictionary<int, ThingTypeInfo>(things);
		}
		
		public static bool IsGeneralized(int action) { return IsGeneralized(action, General.Map.Config.GenActionCategories); }
		public static bool IsGeneralized(int action, IEnumerable<GeneralizedCategory> categories)
		{
			if(action > 0)
			{
				foreach(GeneralizedCategory ac in categories)
				{
					if((action >= ac.Offset) && (action < (ac.Offset + ac.Length))) return true;
				}
			}

			return false;
		}

		public GeneralizedCategory GetGeneralizedActionCategory(int action)
		{
			if(action > 0)
			{
				foreach(GeneralizedCategory ac in genactioncategories)
				{
					if((action >= ac.Offset) && (action < (ac.Offset + ac.Length))) return ac;
				}
			}

			return null;
		}

		public static bool IsGeneralizedSectorEffect(int effect) { return IsGeneralizedSectorEffect(effect, General.Map.Config.GenEffectOptions); }
		public static bool IsGeneralizedSectorEffect(int effect, List<GeneralizedOption> options) 
		{
			if(effect == 0) return false;

			int cureffect = effect;
			for(int i = options.Count - 1; i > -1; i--)
			{
				for(int j = options[i].Bits.Count - 1; j > -1; j--)
				{
					GeneralizedBit bit = options[i].Bits[j];
					if(bit.Index > cureffect) continue;
					if(bit.Index > 0 && (cureffect & bit.Index) == bit.Index) return true;
					cureffect -= bit.Index;
				}
			}

			return false;
		}

		public SectorEffectData GetSectorEffectData(int effect) { return GetSectorEffectData(effect, General.Map.Config.GenEffectOptions); }
		public SectorEffectData GetSectorEffectData(int effect, List<GeneralizedOption> options)
		{
			SectorEffectData result = new SectorEffectData();
			if(effect > 0)
			{
				int cureffect = effect;

				if(General.Map.Config.GeneralizedEffects)
				{
					for(int i = options.Count - 1; i > -1; i--)
					{
						for(int j = options[i].Bits.Count - 1; j > -1; j--)
						{
							GeneralizedBit bit = options[i].Bits[j];
							if(bit.Index > 0 && (cureffect & bit.Index) == bit.Index)
							{
								cureffect -= bit.Index;
								result.GeneralizedBits.Add(bit.Index);
							}
						}
					}
				}

				if(cureffect > 0) result.Effect = cureffect;
			}

			return result;
		}

		public string GetGeneralizedSectorEffectName(int effect) 
		{
			if(effect == 0) return "None";
			string title = "Unknown generalized effect";
			int matches = 0;

			int nongeneralizedeffect = effect;

			for(int i = geneffectoptions.Count - 1; i > -1; i--)
			{
				for(int j = geneffectoptions[i].Bits.Count - 1; j > -1; j--)
				{
					GeneralizedBit bit = geneffectoptions[i].Bits[j];
					if(bit.Index > 0 && (effect & bit.Index) == bit.Index)
					{
						title = geneffectoptions[i].Name + ": " + bit.Title;
						nongeneralizedeffect -= bit.Index;
						matches++;
						break;
					}
				}
			}

			string gentitle = (matches > 1 ? "Generalized (" + matches + " effects)" : title);
			
			if(nongeneralizedeffect <= 0) return gentitle;

			if(General.Map.Config.SectorEffects.ContainsKey(nongeneralizedeffect))
				return General.Map.Config.SectorEffects[nongeneralizedeffect].Title + " + " + gentitle;

			if(matches > 0) return "Unknown effect + " + gentitle;
			return "Unknown effect";
		}
		
		public bool IsEditModeSpecified(string classname)
		{
			return cfg.SettingExists("editingmodes." + classname.ToString(CultureInfo.InvariantCulture));
		}
		
		public LinedefActionInfo GetLinedefActionInfo(int action)
		{
			if(action == 0) return new LinedefActionInfo(0, "None", true, false);
			
			if(linedefactions.ContainsKey(action)) return linedefactions[action];

			if(IsGeneralized(action, genactioncategories))
				return new LinedefActionInfo(action, "Generalized (" + GetGeneralizedActionCategory(action) + ")", true, true);

			return new LinedefActionInfo(action, "Unknown", false, false);
		}

		public SectorEffectInfo GetSectorEffectInfo(int effect)
		{
			if(effect == 0) return new SectorEffectInfo(0, "None", true, false);
			
			if(sectoreffects.ContainsKey(effect)) return sectoreffects[effect];
	
			if(IsGeneralizedSectorEffect(effect, geneffectoptions))
				return new SectorEffectInfo(effect, GetGeneralizedSectorEffectName(effect), true, true);

			return new SectorEffectInfo(effect, "Unknown", false, false);
		}

		/// <summary>
		/// Checks if there a script lumps defined in the configuration
		/// </summary>
		/// <returns>true if there are script lumps defined, false if not</returns>
		public bool HasScriptLumps()
		{
			return maplumps.Values.Count(o => o.ScriptBuild || o.Script != null) > 0;
		}

		/// <summary>
		/// Checks if this game configuration supports the requested map feature(s)
		/// </summary>
		/// <param name="features">Array of strings of property names of the GameConfiguration class</param>
		/// <returns></returns>
		public bool SupportsMapFeatures(string[] features, [CallerMemberName] string callername = "")
		{
			bool supported = true;

			foreach (string rmf in features)
			{
				PropertyInfo pi = GetType().GetProperty(rmf);

				if (pi == null)
				{
					General.ErrorLogger.Add(ErrorType.Error, "Check for supported map features (" + string.Join(", ", features) + ") was requested my " + callername + ", but property \"" + rmf + "\" does not exist.");
					return false;
				}

				object value = pi.GetValue(this);

				if (value is bool && (bool)value == false)
				{
					supported = false;
					break;
				}
			}

			return supported;
		}

		/// <summary>
		/// Checks if a MapElement type has a UDMF field or flag defined.
		/// </summary>
		/// <typeparam name="T">Type inherited from MapElement</typeparam>
		/// <param name="name">Name of the UDMF field or flag</param>
		/// <returns>true if the field or flag exists, false if it doesn't</returns>
		public bool HasUniversalFieldOrFlag<T>(string name) where T : MapElement
		{
			Type type = typeof(T);
			List<UniversalFieldInfo> ufi;
			Dictionary<string, string> flags;

			if (type == typeof(Thing))
			{
				ufi = thingfields;
				flags = thingflags;
			}
			else if (type == typeof(Linedef))
			{
				ufi = linedeffields;
				flags = linedefflags;
			}
			else if (type == typeof(Sidedef))
			{
				ufi = sidedeffields;
				flags = sidedefflags;
			}
			else if (type == typeof(Sector))
			{
				ufi = sectorfields;
				flags = sectorflags;
			}
			else if (type == typeof(Vertex))
			{
				ufi = vertexfields;
				flags = new Dictionary<string, string>();
			}
			else
				throw new NotSupportedException("Unsupported MapElement type: " + type.Name);

			if (ufi.Where(f => f.Name == name).FirstOrDefault() != null)
				return true;

			if (flags.ContainsKey(name))
				return true;

			return false;
		}
	
		#endregion
	}
}
