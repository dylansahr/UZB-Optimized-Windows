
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
using System.Collections.Specialized;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Plugins;

#endregion

namespace CodeImp.DoomBuilder.Map
{
	public sealed class MapOptions
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		private readonly Configuration mapconfig;
		
		private string configfile;
		
		private string currentname;
		private string fullcurrentname;
		private string previousname;
		
		private bool strictpatches;
		
		private DataLocationList resources;

		private Dictionary<string, ScriptDocumentSettings> scriptsettings;

		private string scriptcompiler;

		private string defaultfloortexture;
		private string defaultceiltexture;
		private string defaulttoptexture;
		private string defaultwalltexture;
		private string defaultbottomtexture;
		private int custombrightness;
		private int customfloorheight;
		private int customceilheight;

		private bool overridefloortexture;
		private bool overrideceiltexture;
		private bool overridetoptexture;
		private bool overridemiddletexture;
		private bool overridebottomtexture;
		private bool overridefloorheight;
		private bool overrideceilheight;
		private bool overridebrightness;

		private bool uselongtexturenames;

		private readonly Vector2D viewposition;
		private readonly float viewscale;

		private ExternalCommandSettings reloadresourceprecommand;
		private ExternalCommandSettings reloadresourcepostcommand;
		private ExternalCommandSettings testprecommand;
		private ExternalCommandSettings testpostcommand;
		
		#endregion

		#region ================== Properties

		internal string ConfigFile { get { return configfile; } set { configfile = value; } }
		internal string PackageEntry { get; set; }
		internal DataLocationList Resources { get { return resources; } }
		internal bool StrictPatches { get { return strictpatches; } set { strictpatches = value; } }
		internal Dictionary<string, ScriptDocumentSettings> ScriptDocumentSettings { get { return scriptsettings; } }
		internal string ScriptCompiler { get { return scriptcompiler; } set { scriptcompiler = value; } }
		internal string PreviousName { get { return previousname; } set { previousname = value; } }
		internal string CurrentName
		{
			get { return currentname; }

			set
			{
				if(currentname != value)
				{
					if(string.IsNullOrEmpty(previousname)) previousname = currentname;
					currentname = value;
				}
			}
		}
		internal string FullCurrentName { get { return fullcurrentname; } set { fullcurrentname = value; } }
		internal bool LevelNameChanged { get { return (!string.IsNullOrEmpty(previousname) && previousname != currentname); } }

		public string LevelName { get { return currentname; } }
		public Dictionary<int, string> TagLabels { get { return tagLabels; } internal set { tagLabels = value; } }
		private Dictionary<int, string> tagLabels;

		public string DefaultTopTexture { get { return defaulttoptexture; } set { defaulttoptexture = value; } }
		public string DefaultWallTexture { get { return defaultwalltexture; } set { defaultwalltexture = value; } }
		public string DefaultBottomTexture { get { return defaultbottomtexture; } set { defaultbottomtexture = value; } }
		public string DefaultFloorTexture { get { return defaultfloortexture; } set { defaultfloortexture = value; } }
		public string DefaultCeilingTexture { get { return defaultceiltexture; } set { defaultceiltexture = value; } }
		public int CustomBrightness { get { return custombrightness; } set { custombrightness = value; } }
		public int CustomFloorHeight { get { return customfloorheight; } set { customfloorheight = value; } }
		public int CustomCeilingHeight { get { return customceilheight; } set { customceilheight = value; } }

		public bool OverrideFloorTexture { get { return overridefloortexture; } set { overridefloortexture = value; } }
		public bool OverrideCeilingTexture { get { return overrideceiltexture; } set { overrideceiltexture = value; } }
		public bool OverrideTopTexture { get { return overridetoptexture; } set { overridetoptexture = value; } }
		public bool OverrideMiddleTexture { get { return overridemiddletexture; } set { overridemiddletexture = value; } }
		public bool OverrideBottomTexture { get { return overridebottomtexture; } set { overridebottomtexture = value; } }
		public bool OverrideFloorHeight { get { return overridefloorheight; } set { overridefloorheight = value; } }
		public bool OverrideCeilingHeight { get { return overrideceilheight; } set { overrideceilheight = value; } }
		public bool OverrideBrightness { get { return overridebrightness; } set { overridebrightness = value; } }

		public bool UseLongTextureNames { get { return uselongtexturenames; } set { uselongtexturenames = value; } }

		public Vector2D ViewPosition { get { return viewposition; } }
		public float ViewScale { get { return viewscale; } }

		public ExternalCommandSettings ReloadResourcePreCommand { get { return reloadresourceprecommand; } internal set { reloadresourceprecommand = value; } }
		public ExternalCommandSettings ReloadResourcePostCommand { get { return reloadresourcepostcommand; } internal set { reloadresourcepostcommand = value; } }
		public ExternalCommandSettings TestPreCommand { get { return testprecommand; } internal set { testprecommand = value; } }
		public ExternalCommandSettings TestPostCommand { get { return testpostcommand; } internal set { testpostcommand = value; } }

		#endregion

		#region ================== Constructor / Disposer

		internal MapOptions()
		{
			this.previousname = "";
			this.currentname = "";
			this.configfile = "";
			this.strictpatches = false;
			this.resources = new DataLocationList();
			this.mapconfig = new Configuration(true);
			this.scriptsettings = new Dictionary<string, ScriptDocumentSettings>(StringComparer.OrdinalIgnoreCase);
			this.scriptcompiler = "";
			this.tagLabels = new Dictionary<int, string>();
			this.viewposition = new Vector2D(float.NaN, float.NaN);
			this.viewscale = float.NaN;

			reloadresourceprecommand = new ExternalCommandSettings();
			reloadresourcepostcommand = new ExternalCommandSettings();
			testprecommand = new ExternalCommandSettings();
			testpostcommand = new ExternalCommandSettings();

			this.custombrightness = 196;
			this.customceilheight = 128;
		}

		internal MapOptions(Configuration cfg, string mapname, bool longtexturenamessupported)
		{
			this.previousname = "";
			this.currentname = mapname;
			this.strictpatches = General.Int2Bool(cfg.ReadSetting("strictpatches", 0));
			this.configfile = cfg.ReadSetting("gameconfig", "");
			this.resources = new DataLocationList();
			this.mapconfig = new Configuration(true);
			this.scriptsettings = new Dictionary<string, ScriptDocumentSettings>(StringComparer.OrdinalIgnoreCase);
			
			this.mapconfig.Root = cfg.ReadSetting("maps." + mapname, new Hashtable());

			fullcurrentname = this.mapconfig.ReadSetting("fullname", string.Empty);

			this.tagLabels = new Dictionary<int, string>();
			ListDictionary tagLabelsData = (ListDictionary)this.mapconfig.ReadSetting("taglabels", new ListDictionary());

			foreach(DictionaryEntry tagLabelsEntry in tagLabelsData) 
			{
				int tag = 0;
				string label = string.Empty;

				foreach(DictionaryEntry entry in (ListDictionary)tagLabelsEntry.Value) 
				{
					switch((string)entry.Key)
					{
						case "tag": tag = (int)entry.Value; break;
						case "label": label = (string)entry.Value; break;
					}
				}

				if(tag != 0 && !string.IsNullOrEmpty(label))
					tagLabels.Add(tag, label);
			}

			scriptcompiler = this.mapconfig.ReadSetting("scriptcompiler", string.Empty);

			defaultfloortexture = this.mapconfig.ReadSetting("defaultfloortexture", string.Empty);
			defaultceiltexture = this.mapconfig.ReadSetting("defaultceiltexture", string.Empty);
			defaulttoptexture = this.mapconfig.ReadSetting("defaulttoptexture", string.Empty);
			defaultwalltexture = this.mapconfig.ReadSetting("defaultwalltexture", string.Empty);
			defaultbottomtexture = this.mapconfig.ReadSetting("defaultbottomtexture", string.Empty);
			custombrightness = General.Clamp(this.mapconfig.ReadSetting("custombrightness", 196), 0, 255);
			customfloorheight = this.mapconfig.ReadSetting("customfloorheight", 0);
			customceilheight = this.mapconfig.ReadSetting("customceilheight", 128);

			overridefloortexture = this.mapconfig.ReadSetting("overridefloortexture", false);
			overrideceiltexture = this.mapconfig.ReadSetting("overrideceiltexture", false);
			overridetoptexture = this.mapconfig.ReadSetting("overridetoptexture", false);
			overridemiddletexture = this.mapconfig.ReadSetting("overridemiddletexture", false);
			overridebottomtexture = this.mapconfig.ReadSetting("overridebottomtexture", false);
			overridefloorheight = this.mapconfig.ReadSetting("overridefloorheight", false);
			overrideceilheight = this.mapconfig.ReadSetting("overrideceilheight", false);
			overridebrightness = this.mapconfig.ReadSetting("overridebrightness", false);

			uselongtexturenames = longtexturenamessupported && this.mapconfig.ReadSetting("uselongtexturenames", false);

			reloadresourceprecommand = new ExternalCommandSettings(mapconfig, "reloadresourceprecommand");
			reloadresourcepostcommand= new ExternalCommandSettings(mapconfig, "reloadresourcepostcommand");
			testprecommand = new ExternalCommandSettings(mapconfig, "testprecommand");
			testpostcommand = new ExternalCommandSettings(mapconfig, "testpostcommand");

			float vpx = this.mapconfig.ReadSetting("viewpositionx", float.NaN);
			float vpy = this.mapconfig.ReadSetting("viewpositiony", float.NaN);
			if(!float.IsNaN(vpx) && !float.IsNaN(vpy)) viewposition = new Vector2D(vpx, vpy);
			viewscale = this.mapconfig.ReadSetting("viewscale", float.NaN);

			IDictionary reslist = this.mapconfig.ReadSetting("resources", new Hashtable());
			foreach(DictionaryEntry mp in reslist)
			{
				IDictionary resinfo = mp.Value as IDictionary;
				if(resinfo != null)
				{
					DataLocation res = new DataLocation();

					if (resinfo.Contains("type") && (resinfo["type"] is int)) res.type = (int)resinfo["type"];
					if (resinfo.Contains("location") && (resinfo["location"] is string)) res.location = (string)resinfo["location"];
					if (resinfo.Contains("textures") && (resinfo["textures"] is bool)) res.option1 = (bool)resinfo["textures"];
					if (resinfo.Contains("flats") && (resinfo["flats"] is bool)) res.option2 = (bool)resinfo["flats"];
					if (resinfo.Contains("notfortesting") && (resinfo["notfortesting"] is int)) res.notfortesting = Convert.ToBoolean(resinfo["notfortesting"]);

					AddResource(res);
				}
			}

			IDictionary sflist = this.mapconfig.ReadSetting("scriptdocuments", new Hashtable());
			foreach(DictionaryEntry mp in sflist)
			{
				IDictionary scfinfo = mp.Value as IDictionary;
				if(scfinfo != null)
				{
					ScriptDocumentSettings settings = ReadScriptDocumentSettings(scfinfo);
					if(!string.IsNullOrEmpty(settings.Filename)) scriptsettings[settings.Filename] = settings;
				}
			}
		}
		
		#endregion

		#region ================== Methods

		private static string GetPluginPathPrefix(Assembly asm)
		{
			Plugin p = General.Plugins.FindPluginByAssembly(asm);
			return "plugins." + p.Name.ToLowerInvariant() + ".";
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		public string ReadPluginSetting(string setting, string defaultsetting) { return mapconfig.ReadSetting(GetPluginPathPrefix(Assembly.GetCallingAssembly()) + setting, defaultsetting); }
		[MethodImpl(MethodImplOptions.NoInlining)]
		public int ReadPluginSetting(string setting, int defaultsetting) { return mapconfig.ReadSetting(GetPluginPathPrefix(Assembly.GetCallingAssembly()) + setting, defaultsetting); }
		[MethodImpl(MethodImplOptions.NoInlining)]
		public float ReadPluginSetting(string setting, float defaultsetting) { return mapconfig.ReadSetting(GetPluginPathPrefix(Assembly.GetCallingAssembly()) + setting, defaultsetting); }
		[MethodImpl(MethodImplOptions.NoInlining)]
		public double ReadPluginSetting(string setting, double defaultsetting) { return mapconfig.ReadSetting(GetPluginPathPrefix(Assembly.GetCallingAssembly()) + setting, defaultsetting); }
		[MethodImpl(MethodImplOptions.NoInlining)]
		public short ReadPluginSetting(string setting, short defaultsetting) { return mapconfig.ReadSetting(GetPluginPathPrefix(Assembly.GetCallingAssembly()) + setting, defaultsetting); }
		[MethodImpl(MethodImplOptions.NoInlining)]
		public long ReadPluginSetting(string setting, long defaultsetting) { return mapconfig.ReadSetting(GetPluginPathPrefix(Assembly.GetCallingAssembly()) + setting, defaultsetting); }
		[MethodImpl(MethodImplOptions.NoInlining)]
		public bool ReadPluginSetting(string setting, bool defaultsetting) { return mapconfig.ReadSetting(GetPluginPathPrefix(Assembly.GetCallingAssembly()) + setting, defaultsetting); }
		[MethodImpl(MethodImplOptions.NoInlining)]
		public byte ReadPluginSetting(string setting, byte defaultsetting) { return mapconfig.ReadSetting(GetPluginPathPrefix(Assembly.GetCallingAssembly()) + setting, defaultsetting); }
		[MethodImpl(MethodImplOptions.NoInlining)]
		public IDictionary ReadPluginSetting(string setting, IDictionary defaultsetting) { return mapconfig.ReadSetting(GetPluginPathPrefix(Assembly.GetCallingAssembly()) + setting, defaultsetting); }

		public string ReadPluginSetting(string pluginname, string setting, string defaultsetting) { return mapconfig.ReadSetting(pluginname.ToLowerInvariant() + "." + setting, defaultsetting); }
		public int ReadPluginSetting(string pluginname, string setting, int defaultsetting) { return mapconfig.ReadSetting(pluginname.ToLowerInvariant() + "." + setting, defaultsetting); }
		public float ReadPluginSetting(string pluginname, string setting, float defaultsetting) { return mapconfig.ReadSetting(pluginname.ToLowerInvariant() + "." + setting, defaultsetting); }
		public double ReadPluginSetting(string pluginname, string setting, double defaultsetting) { return mapconfig.ReadSetting(pluginname.ToLowerInvariant() + "." + setting, defaultsetting); }
		public short ReadPluginSetting(string pluginname, string setting, short defaultsetting) { return mapconfig.ReadSetting(pluginname.ToLowerInvariant() + "." + setting, defaultsetting); }
		public long ReadPluginSetting(string pluginname, string setting, long defaultsetting) { return mapconfig.ReadSetting(pluginname.ToLowerInvariant() + "." + setting, defaultsetting); }
		public bool ReadPluginSetting(string pluginname, string setting, bool defaultsetting) { return mapconfig.ReadSetting(pluginname.ToLowerInvariant() + "." + setting, defaultsetting); }
		public byte ReadPluginSetting(string pluginname, string setting, byte defaultsetting) { return mapconfig.ReadSetting(pluginname.ToLowerInvariant() + "." + setting, defaultsetting); }
		public IDictionary ReadPluginSetting(string pluginname, string setting, IDictionary defaultsetting) { return mapconfig.ReadSetting(pluginname.ToLowerInvariant() + "." + setting, defaultsetting); }

		[MethodImpl(MethodImplOptions.NoInlining)]
		public bool WritePluginSetting(string setting, object settingvalue) { return mapconfig.WriteSetting(GetPluginPathPrefix(Assembly.GetCallingAssembly()) + setting, settingvalue); }

		[MethodImpl(MethodImplOptions.NoInlining)]
		public bool DeletePluginSetting(string setting) { return mapconfig.DeleteSetting(GetPluginPathPrefix(Assembly.GetCallingAssembly()) + setting); }
		
		internal void WriteConfiguration(string settingsfile)
		{
			Configuration wadcfg;

			mapconfig.WriteSetting("fullname", fullcurrentname);
			
			resources.WriteToConfig(mapconfig, "resources");

			General.Map.Map.WriteSelectionGroups(mapconfig);
			General.Map.Map.WriteGroups3D(mapconfig);

			if(tagLabels.Count > 0) 
			{
				ListDictionary tagLabelsData = new ListDictionary();
				int counter = 1;

				foreach(KeyValuePair<int, string> group in tagLabels)
				{
					ListDictionary data = new ListDictionary();
					data.Add("tag", group.Key);
					data.Add("label", group.Value);
					tagLabelsData.Add("taglabel"+counter, data);
					counter++;
				}

				mapconfig.WriteSetting("taglabels", tagLabelsData);
			}

			mapconfig.WriteSetting("defaultfloortexture", defaultfloortexture);
			mapconfig.WriteSetting("defaultceiltexture", defaultceiltexture);
			mapconfig.WriteSetting("defaulttoptexture", defaulttoptexture);
			mapconfig.WriteSetting("defaultwalltexture", defaultwalltexture);
			mapconfig.WriteSetting("defaultbottomtexture", defaultbottomtexture);
			mapconfig.WriteSetting("custombrightness", custombrightness);
			mapconfig.WriteSetting("customfloorheight", customfloorheight);
			mapconfig.WriteSetting("customceilheight", customceilheight);

			mapconfig.WriteSetting("overridefloortexture", overridefloortexture);
			mapconfig.WriteSetting("overrideceiltexture", overrideceiltexture);
			mapconfig.WriteSetting("overridetoptexture", overridetoptexture);
			mapconfig.WriteSetting("overridemiddletexture", overridemiddletexture);
			mapconfig.WriteSetting("overridebottomtexture", overridebottomtexture);
			mapconfig.WriteSetting("overridefloorheight", overridefloorheight);
			mapconfig.WriteSetting("overrideceilheight", overrideceilheight);
			mapconfig.WriteSetting("overridebrightness", overridebrightness);

			mapconfig.WriteSetting("uselongtexturenames", uselongtexturenames);

			mapconfig.WriteSetting("viewpositionx", General.Map.Renderer2D.OffsetX);
			mapconfig.WriteSetting("viewpositiony", General.Map.Renderer2D.OffsetY);
			mapconfig.WriteSetting("viewscale", General.Map.Renderer2D.Scale);

			if(!string.IsNullOrEmpty(scriptcompiler))
				mapconfig.WriteSetting("scriptcompiler", scriptcompiler);

			General.Map.Grid.WriteToConfig(mapconfig, "grid");

			int sdcounter = 0;
			mapconfig.DeleteSetting("scriptdocuments");
			foreach(ScriptDocumentSettings settings in scriptsettings.Values)
				WriteScriptDocumentSettings(mapconfig, "scriptdocuments.document" + (sdcounter++), settings);

			reloadresourceprecommand.WriteSettings(mapconfig, "reloadresourceprecommand");
			reloadresourcepostcommand.WriteSettings(mapconfig, "reloadresourcepostcommand");
			testprecommand.WriteSettings(mapconfig, "testprecommand");
			testpostcommand.WriteSettings(mapconfig, "testpostcommand");

			if (File.Exists(settingsfile))
				wadcfg = new Configuration(settingsfile, true);
			else
				wadcfg = new Configuration(true);
			
			wadcfg.WriteSetting("type", "Doom Builder Map Settings Configuration");
			wadcfg.WriteSetting("gameconfig", configfile);
			wadcfg.WriteSetting("strictpatches", General.Bool2Int(strictpatches));
			
			wadcfg.WriteSetting("maps." + currentname, mapconfig.Root);

			wadcfg.SaveConfiguration(settingsfile);
		}

		private static ScriptDocumentSettings ReadScriptDocumentSettings(IDictionary scfinfo)
		{
			ScriptDocumentSettings settings = new ScriptDocumentSettings { FoldLevels = new Dictionary<int, HashSet<int>>() };

			if(scfinfo.Contains("filename") && (scfinfo["filename"] is string)) settings.Filename = (string)scfinfo["filename"];
			if(scfinfo.Contains("hash"))
			{
				if(scfinfo["hash"] is int) settings.Hash = (int)scfinfo["hash"];
				else if(scfinfo["hash"] is long) settings.Hash = (long)scfinfo["hash"];
			}
			if(scfinfo.Contains("resource") && (scfinfo["resource"] is string)) settings.ResourceLocation = (string)scfinfo["resource"];
			if(scfinfo.Contains("tabtype") && (scfinfo["tabtype"] is int)) settings.TabType = (ScriptDocumentTabType)scfinfo["tabtype"];
			if(scfinfo.Contains("scripttype") && (scfinfo["scripttype"] is int)) settings.ScriptType = (ScriptType)scfinfo["scripttype"];
			if(scfinfo.Contains("caretposition") && (scfinfo["caretposition"] is int)) settings.CaretPosition = (int)scfinfo["caretposition"];
			if(scfinfo.Contains("firstvisibleline") && (scfinfo["firstvisibleline"] is int)) settings.FirstVisibleLine = (int)scfinfo["firstvisibleline"];
			if(scfinfo.Contains("activetab") && (scfinfo["activetab"] is bool)) settings.IsActiveTab = (bool)scfinfo["activetab"];
			if(scfinfo.Contains("foldlevels") && (scfinfo["foldlevels"] is string))
			{
				string foldstr = (string)scfinfo["foldlevels"];

				if(!string.IsNullOrEmpty(foldstr))
				{
					string[] foldlevels = foldstr.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
					foreach(string foldlevel in foldlevels)
					{
						string[] parts = foldlevel.Split(new[] { ':' }, StringSplitOptions.RemoveEmptyEntries);
						if(parts.Length != 2) continue;

						int fold;
						if(!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out fold)) continue;
						if(settings.FoldLevels.ContainsKey(fold)) continue;

						string[] linenumbersstr = parts[1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
						if(linenumbersstr.Length == 0) continue;

						HashSet<int> linenumbers = new HashSet<int>();
						foreach(string linenumber in linenumbersstr)
						{
							int linenum;
							if(int.TryParse(linenumber, NumberStyles.Integer, CultureInfo.InvariantCulture, out linenum))
								linenumbers.Add(linenum);
						}

						if(linenumbers.Count != linenumbersstr.Length) continue;

						settings.FoldLevels.Add(fold, new HashSet<int>(linenumbers));
					}
				}
			}

			return settings;
		}

		private static void WriteScriptDocumentSettings(Configuration mapconfig, string prefix, ScriptDocumentSettings settings)
		{
			ListDictionary data = new ListDictionary();
			data.Add("filename", settings.Filename);
			data.Add("hash", settings.Hash);
			data.Add("resource", settings.ResourceLocation);
			data.Add("tabtype", (int)settings.TabType);
			data.Add("scripttype", (int)settings.ScriptType);
			if(settings.CaretPosition > 0) data.Add("caretposition", settings.CaretPosition);
			if(settings.FirstVisibleLine > 0) data.Add("firstvisibleline", settings.FirstVisibleLine);
			if(settings.IsActiveTab) data.Add("activetab", true);

			List<string> foldlevels = new List<string>();
			foreach(KeyValuePair<int, HashSet<int>> group in settings.FoldLevels)
			{
				List<string> linenums = new List<string>(group.Value.Count);
				foreach(int i in group.Value) linenums.Add(i.ToString());
				foldlevels.Add(group.Key + ":" + string.Join(",", linenums.ToArray()));
			}

			if(foldlevels.Count > 0) data.Add("foldlevels", string.Join(";", foldlevels.ToArray()));

			mapconfig.WriteSetting(prefix, data);
		}
		
		internal int AddResource(DataLocation res)
		{
			res.location = Path.GetFullPath(res.location);
			
			for(int i = 0; i < resources.Count; i++)
			{
				if(Path.GetFullPath(resources[i].location) == res.location)
				{
					resources[i] = res;
					return i;
				}
			}

			resources.Add(res);
			return resources.Count - 1;
		}

		/// <summary>
		/// This returns the resource locations as configured.
		/// </summary>
		public DataLocationList GetResources()
		{
			return new DataLocationList(resources);
		}

		internal void ClearResources()
		{
			resources.Clear();
		}
		
		internal void RemoveResource(int index)
		{
			resources.RemoveAt(index);
		}
		
		internal void CopyResources(DataLocationList fromlist)
		{
			resources.Clear();
			resources.AddRange(fromlist);
		}

		internal void ApplyGridSettings()
		{
			General.Map.Grid.ReadFromConfig(mapconfig, "grid");
		}

		internal void ReadSelectionGroups() 
		{
			General.Map.Map.ReadSelectionGroups(mapconfig);
		}
		
		internal void ReadGroups3D()
		{
			General.Map.Map.ReadGroups3D(mapconfig);
		}

		public override string ToString()
		{
			return currentname;
		}
		
		internal int GetUniversalFieldType(string elementname, string fieldname, int defaulttype)
		{
			int type = General.Map.Config.ReadSetting("universalfields." + elementname + "." + fieldname + ".type", -1);
			if(type == -1)
			{
				type = mapconfig.ReadSetting("fieldtypes." + elementname + "." + fieldname, defaulttype);
			}

			return type;
		}

		internal void SetUniversalFieldType(string elementname, string fieldname, int type)
		{
			if(General.Map.Config.ReadSetting("universalfields." + elementname + "." + fieldname + ".type", -1) == -1)
			{
				mapconfig.WriteSetting("fieldtypes." + elementname + "." + fieldname, type);
			}
		}
		
		internal void ForgetUniversalFieldTypes()
		{
			mapconfig.DeleteSetting("fieldtypes");
		}
		
		#endregion
	}
}
