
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
using System.Drawing;
using System.Globalization;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Dehacked;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.ZDoom;
using CodeImp.DoomBuilder.GZBuilder;

#endregion

namespace CodeImp.DoomBuilder.Config
{
	public struct SpriteFrameInfo
	{
		public string Sprite;
		public long SpriteLongName;
		public bool Mirror;
	}
	
	public class ThingTypeInfo : INumberedTitle, IComparable<ThingTypeInfo>
	{
		#region ================== Constants

		public const int THING_BLOCKING_NONE = 0;
		public const int THING_BLOCKING_FULL = 1;
		public const int THING_BLOCKING_HEIGHT = 2;
		public const int THING_ERROR_NONE = 0;
		public const int THING_ERROR_INSIDE = 1;
		public const int THING_ERROR_INSIDE_STUCK = 2;
		private const float THING_FIXED_SIZE = 14f;
		
		#endregion

		#region ================== Variables

		private readonly int index;
		private string title;
		private string sprite;
		private SpriteFrameInfo[] spriteframe;
		private ActorStructure actor;
		private string classname;
		private string lightname;
		private int color;
		private double alpha;
		private byte alphabyte;
		private string renderstyle;
		private bool bright;
		private bool arrow;
		private float radius;
		private float renderradius;
		private float height;
		private double distancechecksq;
		private bool hangs;
		private int blocking;
		private int errorcheck;
		private readonly bool fixedsize;
		private bool fixedrotation;
		private readonly ThingCategory category;
		private readonly ArgumentInfo[] args;
		private readonly ArgumentInfo[] stringargs;
		private readonly bool isknown;
		private readonly bool absolutez;
		private bool xybillboard;
		private SizeF spritescale;
		private float actionscale = 1.0f;
		private readonly bool locksprite;
		private bool obsolete;
		private string obsoletemessage;
		private Dictionary<string, Dictionary<string, string>> flagsrename;
		private int thinglink;
		private List<string> adduniversalfields;

		private ThingRenderMode rendermode;
		private bool rollsprite;
		private bool rollcenter;

		private bool centerhitbox;

		private AmbientSoundInfo ambientsound;

        private GZGeneral.LightData dynamiclighttype = null;

        private bool optional;
		
		#endregion

		#region ================== Properties

		public int Index { get { return index; } }
		public string Title { get { return title; } internal set { title = value; } }
		public string Sprite { get { return sprite; } }
		public SpriteFrameInfo[] SpriteFrame { get { return spriteframe; } }
		public ActorStructure Actor { get { return actor; } }
		public int Color { get { return color; } }
		public double Alpha { get { return alpha; } }
		public byte AlphaByte { get { return alphabyte; } }
		public string RenderStyle { get { return renderstyle; } }
		public bool Bright { get { return bright; } }
		public bool Arrow { get { return arrow; } }
		public float Radius { get { return radius; } }
		public float RenderRadius { get { return renderradius; } }
		public float Height { get { return height; } }
		public double DistanceCheckSq { get { return distancechecksq; } }
		public bool Hangs { get { return hangs; } }
		public int Blocking { get { return blocking; } }
		public int ErrorCheck { get { return errorcheck; } }
		public bool FixedSize { get { return fixedsize; } }
		public bool FixedRotation { get { return fixedrotation; } }
		public ThingCategory Category { get { return category; } }
		public ArgumentInfo[] Args { get { return args; } }
		public ArgumentInfo[] StringArgs { get { return stringargs; } }
		public bool IsKnown { get { return isknown; } }
		public bool IsNull { get { return (index == 0); } }
		public bool IsObsolete { get { return obsolete; } }
		public string ObsoleteMessage { get { return obsoletemessage; } }
		public bool AbsoluteZ { get { return absolutez; } }
		public bool XYBillboard { get { return xybillboard; } }
		public SizeF SpriteScale { get { return spritescale; } }
		public float ActionScale { get { return actionscale; } }
		public string ClassName { get { return classname; } }
		public string LightName { get { return lightname; } }
		public Dictionary<string, string> FlagsRename { get { return flagsrename.ContainsKey(General.Map.Config.FormatInterface) ? flagsrename[General.Map.Config.FormatInterface] : null ; } }

		public ThingRenderMode RenderMode { get { return rendermode; } }
		public bool RollSprite { get { return rollsprite; } }
		public bool RollCenter { get { return rollcenter; } }

		public int ThingLink { get { return thinglink; } }

		public bool CenterHitbox { get { return centerhitbox; } }

		public AmbientSoundInfo AmbientSound { get { return ambientsound; } internal set { ambientsound = value; } }

        public GZGeneral.LightData DynamicLightType { get { return dynamiclighttype; } set { if (dynamiclighttype == null) dynamiclighttype = value; } }
        
        public bool Optional {  get { return optional; } }

        #endregion

        #region ================== Constructor / Disposer

        internal ThingTypeInfo(int index)
		{
			this.index = index;
			this.category = null;
			this.actor = null;
			this.title = "<" + index.ToString(CultureInfo.InvariantCulture) + ">";
			this.sprite = DataManager.INTERNAL_PREFIX + "unknownthing";
			this.classname = string.Empty;
			this.color = 0;
			this.alpha = 1f;
			this.alphabyte = 255;
			this.renderstyle = "normal";
			this.bright = false;
			this.arrow = true;
			this.radius = 10f;
			this.renderradius = 10f;
			this.height = 20f;
			this.distancechecksq = double.MaxValue;
			this.hangs = false;
			this.blocking = 0;
			this.errorcheck = 0;
			this.spritescale = new SizeF(1.0f, 1.0f);
			this.fixedsize = false;
			this.fixedrotation = false;
			this.spriteframe = new[] { new SpriteFrameInfo { Sprite = sprite, SpriteLongName = Lump.MakeLongName(sprite, true) } };
			this.args = new ArgumentInfo[Thing.NUM_ARGS];
			this.stringargs = new ArgumentInfo[Thing.NUM_STRING_ARGS];
			this.isknown = false;
			this.absolutez = false;
			this.xybillboard = false;
			this.locksprite = false;
			this.flagsrename = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
			this.thinglink = 0;
            this.optional = false;
			this.adduniversalfields = new List<string>();
			this.centerhitbox = false;
			
			GC.SuppressFinalize(this);
		}

		internal ThingTypeInfo(ThingCategory cat, int index, Configuration cfg, IDictionary<string, EnumList> enums)
		{
			string key = index.ToString(CultureInfo.InvariantCulture);
			
			this.index = index;
			this.category = cat;
			this.args = new ArgumentInfo[Thing.NUM_ARGS];
			this.stringargs = new ArgumentInfo[Thing.NUM_STRING_ARGS];
			this.isknown = true;
			this.actor = null;
			this.bright = false;
			this.distancechecksq = double.MaxValue;
		
			this.title = cfg.ReadSetting("thingtypes." + cat.Name + "." + key + ".title", "<" + key + ">");
			this.sprite = cfg.ReadSetting("thingtypes." + cat.Name + "." + key + ".sprite", cat.Sprite);
			this.color = cfg.ReadSetting("thingtypes." + cat.Name + "." + key + ".color", cat.Color);
			this.alpha = General.Clamp(cfg.ReadSetting("thingtypes." + cat.Name + "." + key + ".alpha", cat.Alpha), 0f, 1f);
			this.alphabyte = (byte)(this.alpha * 255);
			this.renderstyle = cfg.ReadSetting("thingtypes." + cat.Name + "." + key + ".renderstyle", cat.RenderStyle).ToLower();
			this.arrow = (cfg.ReadSetting("thingtypes." + cat.Name + "." + key + ".arrow", cat.Arrow) != 0);
			this.radius = cfg.ReadSetting("thingtypes." + cat.Name + "." + key + ".width", cat.Radius);
			this.height = cfg.ReadSetting("thingtypes." + cat.Name + "." + key + ".height", cat.Height);
			this.hangs = (cfg.ReadSetting("thingtypes." + cat.Name + "." + key + ".hangs", cat.Hangs) != 0);
			this.blocking = cfg.ReadSetting("thingtypes." + cat.Name + "." + key + ".blocking", cat.Blocking);
			this.errorcheck = cfg.ReadSetting("thingtypes." + cat.Name + "." + key + ".error", cat.ErrorCheck);
			this.fixedsize = cfg.ReadSetting("thingtypes." + cat.Name + "." + key + ".fixedsize", cat.FixedSize);
			this.fixedrotation = cfg.ReadSetting("thingtypes." + cat.Name + "." + key + ".fixedrotation", cat.FixedRotation);
			this.absolutez = cfg.ReadSetting("thingtypes." + cat.Name + "." + key + ".absolutez", cat.AbsoluteZ);
			float sscale = cfg.ReadSetting("thingtypes." + cat.Name + "." + key + ".spritescale", cat.SpriteScale);
			this.spritescale = new SizeF(sscale, sscale);
			this.locksprite = cfg.ReadSetting("thingtypes." + cat.Name + "." + key + ".locksprite", false);
			this.classname = cfg.ReadSetting("thingtypes." + cat.Name + "." + key + ".class", String.Empty);
			this.thinglink = cfg.ReadSetting("thingtypes." + cat.Name + "." + key + ".thinglink", 0);
			this.centerhitbox = (cfg.ReadSetting("thingtypes." + cat.Name + "." + key + ".centerhitbox", cat.CenterHitbox));

			adduniversalfields = new List<string>();
			IDictionary adduniversalfieldsdic = cfg.ReadSetting("thingtypes." + cat.Name + "." + key + ".adduniversalfields", new Hashtable());
			foreach(DictionaryEntry de in adduniversalfieldsdic)
			{
				string addname = de.Key.ToString().ToLowerInvariant();
				if (!adduniversalfields.Contains(addname))
					adduniversalfields.Add(addname);
			}

			this.flagsrename = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
			IDictionary maindic = cfg.ReadSetting("thingtypes." + cat.Name + "." + key + ".flagsrename", new Hashtable());
			foreach(DictionaryEntry de in maindic)
			{
				string ioname = de.Key.ToString().ToLowerInvariant();
				switch(ioname)
				{
					case "doommapsetio":
					case "hexenmapsetio":
					case "universalmapsetio":
						IDictionary flagdic = de.Value as IDictionary;
						if(flagdic == null) continue;
						flagsrename.Add(ioname, new Dictionary<string, string>());
						foreach(DictionaryEntry fe in flagdic)
							flagsrename[ioname].Add(fe.Key.ToString(), fe.Value.ToString());
						break;

					default: throw new NotImplementedException("Unsupported MapSetIO");
				}
			}
			
			for(int i = 0; i < this.args.Length; i++)
				this.args[i] = new ArgumentInfo(cfg, "thingtypes." + cat.Name + "." + key, i, false, enums);
			for (int i = 0; i < this.stringargs.Length; i++)
				this.stringargs[i] = new ArgumentInfo(cfg, "thingtypes." + cat.Name + "." + key, i, true, enums);

			if(this.fixedsize) this.radius = THING_FIXED_SIZE;
			if(this.hangs && this.absolutez) this.hangs = false;

			this.spriteframe = new[] { new SpriteFrameInfo { Sprite = sprite, SpriteLongName = Lump.MakeLongName(sprite, true) } };

            this.optional = cfg.ReadSetting("thingtypes." + cat.Name + "." + key + ".optional", cat.Optional);

            this.dynamiclighttype = GZGeneral.GetLightDataByNum(index);

            GC.SuppressFinalize(this);
		}

		public ThingTypeInfo(ThingCategory cat, int index, string title)
		{
			this.index = index;
			this.category = cat;
			this.title = title;
			this.actor = null;
			this.classname = string.Empty;
			this.isknown = true;
			this.bright = false;
			this.distancechecksq = double.MaxValue;
			this.args = new ArgumentInfo[Thing.NUM_ARGS];
			this.stringargs = new ArgumentInfo[Thing.NUM_STRING_ARGS];
			for (int i = 0; i < this.args.Length; i++) this.args[i] = new ArgumentInfo(i, false);
			for (int i = 0; i < this.stringargs.Length; i++) this.stringargs[i] = new ArgumentInfo(i, true);

			this.sprite = cat.Sprite;
			this.color = cat.Color;
			this.arrow = (cat.Arrow != 0);
			this.alpha = cat.Alpha;
			this.alphabyte = (byte)(this.alpha * 255);
			this.renderstyle = cat.RenderStyle;
			this.radius = cat.Radius;
			this.height = cat.Height;
			this.hangs = (cat.Hangs != 0);
			this.blocking = cat.Blocking;
			this.errorcheck = cat.ErrorCheck;
			this.fixedsize = cat.FixedSize;
			this.fixedrotation = cat.FixedRotation;
			this.absolutez = cat.AbsoluteZ;
			this.spritescale = new SizeF(cat.SpriteScale, cat.SpriteScale);
			this.locksprite = false;
			this.flagsrename = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
			this.adduniversalfields = new List<string>();

			this.centerhitbox = cat.CenterHitbox;

			if(this.fixedsize) this.radius = THING_FIXED_SIZE;
			if(this.hangs && this.absolutez) this.hangs = false;

			this.spriteframe = new[] { new SpriteFrameInfo { Sprite = sprite, SpriteLongName = Lump.MakeLongName(sprite, true) } };

            this.optional = false;

            GC.SuppressFinalize(this);
		}

		internal ThingTypeInfo(ThingCategory cat, ActorStructure actor)
		{
			this.index = actor.DoomEdNum;
			this.category = cat;
			this.title = "";
			this.actor = actor;
			this.classname = actor.ClassName;
			this.isknown = true;
			this.bright = false;
			this.distancechecksq = double.MaxValue;
			this.args = new ArgumentInfo[Thing.NUM_ARGS];
			this.stringargs = new ArgumentInfo[Thing.NUM_STRING_ARGS];
			for (int i = 0; i < this.args.Length; i++) this.args[i] = new ArgumentInfo(i, false);
			for (int i = 0; i < this.stringargs.Length; i++) this.stringargs[i] = new ArgumentInfo(i, true);

			this.sprite = cat.Sprite;
			this.color = cat.Color;
			this.alpha = cat.Alpha;
			this.alphabyte = (byte)(this.alpha * 255);
			this.renderstyle = cat.RenderStyle;
			this.arrow = (cat.Arrow != 0);
			this.radius = cat.Radius;
			this.height = cat.Height;
			this.hangs = (cat.Hangs != 0);
			this.blocking = cat.Blocking;
			this.errorcheck = cat.ErrorCheck;
			this.fixedsize = cat.FixedSize;
			this.fixedrotation = cat.FixedRotation;
			this.absolutez = cat.AbsoluteZ;
			this.spritescale = new SizeF(cat.SpriteScale, cat.SpriteScale);
			this.flagsrename = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
			this.adduniversalfields = new List<string>();
			this.centerhitbox = cat.CenterHitbox;

			if(this.hangs && this.absolutez) this.hangs = false;
			
			ModifyByDecorateActor(actor);

			this.spriteframe = new[] { new SpriteFrameInfo { Sprite = sprite, SpriteLongName = Lump.MakeLongName(sprite, true) } };

            this.optional = false;

            GC.SuppressFinalize(this);
		}

		internal ThingTypeInfo(ThingCategory cat, ActorStructure actor, int index)
		{
			this.index = index;
			this.category = cat;
			this.title = "";
			this.actor = actor;
			this.classname = actor.ClassName;
			this.isknown = true;
			this.bright = false;
			this.distancechecksq = double.MaxValue;
			this.args = new ArgumentInfo[Thing.NUM_ARGS];
			this.stringargs = new ArgumentInfo[Thing.NUM_STRING_ARGS];
			for (int i = 0; i < this.args.Length; i++) this.args[i] = new ArgumentInfo(i, false);
			for (int i = 0; i < this.stringargs.Length; i++) this.stringargs[i] = new ArgumentInfo(i, true);

			this.sprite = cat.Sprite;
			this.spriteframe = new[] { new SpriteFrameInfo { Sprite = sprite, SpriteLongName = Lump.MakeLongName(sprite, true), } };
			this.color = cat.Color;
			this.alpha = cat.Alpha;
			this.alphabyte = (byte)(this.alpha * 255);
			this.renderstyle = cat.RenderStyle;
			this.arrow = (cat.Arrow != 0);
			this.radius = cat.Radius;
			this.height = cat.Height;
			this.hangs = (cat.Hangs != 0);
			this.blocking = cat.Blocking;
			this.errorcheck = cat.ErrorCheck;
			this.fixedsize = cat.FixedSize;
			this.fixedrotation = cat.FixedRotation;
			this.absolutez = cat.AbsoluteZ;
			this.spritescale = new SizeF(cat.SpriteScale, cat.SpriteScale);
			this.flagsrename = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
			this.adduniversalfields = new List<string>();
			this.centerhitbox = cat.CenterHitbox;

			if(this.hangs && this.absolutez) this.hangs = false;

			ModifyByDecorateActor(actor);

			this.spriteframe = new[] { new SpriteFrameInfo { Sprite = sprite, SpriteLongName = Lump.MakeLongName(sprite, true) } };

            this.optional = false;

            GC.SuppressFinalize(this);
		}

		internal ThingTypeInfo(int index, ThingTypeInfo other) 
		{
			this.index = index;
			this.category = other.category;
			this.title = other.title;
			this.actor = other.actor;
			this.classname = other.classname;
			this.isknown = true;
			this.args = new ArgumentInfo[Thing.NUM_ARGS];
			this.stringargs = new ArgumentInfo[Thing.NUM_STRING_ARGS];
			for (int i = 0; i < this.args.Length; i++)
				this.args[i] = other.args[i];
			for (int i = 0; i < this.stringargs.Length; i++)
				this.stringargs[i] = other.stringargs[i];

			this.sprite = other.sprite;
			this.spriteframe = new SpriteFrameInfo[other.spriteframe.Length];
			other.spriteframe.CopyTo(this.spriteframe, 0);
			this.color = other.color;
			this.alpha = other.alpha;
			this.alphabyte = other.alphabyte;
			this.renderstyle = other.renderstyle;
			this.bright = other.bright;
			this.arrow = other.arrow;
			this.radius = other.radius;
			this.height = other.height;
			this.distancechecksq = other.distancechecksq;
			this.hangs = other.hangs;
			this.blocking = other.blocking;
			this.errorcheck = other.errorcheck;
			this.fixedsize = other.fixedsize;
			this.fixedrotation = other.fixedrotation;
			this.absolutez = other.absolutez;
			this.xybillboard = other.xybillboard;
			this.spritescale = new SizeF(other.spritescale.Width, other.spritescale.Height);
			this.actionscale = other.actionscale;
			this.flagsrename = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
			this.adduniversalfields = new List<string>(other.adduniversalfields);
			this.centerhitbox = other.centerhitbox;

			this.rendermode = other.rendermode;
			this.rollsprite = other.rollsprite;
			this.rollcenter = other.rollcenter;

			this.dynamiclighttype = other.dynamiclighttype;

            this.optional = other.optional;

            GC.SuppressFinalize(this);
		}

		internal ThingTypeInfo(ThingCategory cat, DehackedThing thing) : this(cat, thing.DoomEdNum, thing.Name)
		{
			category = cat;
			bright = thing.Bright;

			ModifyByDehackedThing(thing);
		}

		internal ThingTypeInfo(ThingCategory cat, ActorStructure actor, ThingTypeInfo other) : this(actor.DoomEdNum, other)
		{
			category = cat;

			ModifyByDecorateActor(actor);
		}

		#endregion

		#region ================== Methods
		
		internal void ModifyByDecorateActor(ActorStructure actor) { ModifyByDecorateActor(actor, false); }
		internal void ModifyByDecorateActor(ActorStructure actor, bool replacetitle)
		{
			this.actor = actor;
			this.classname = actor.ClassName;
			
			if(actor.HasPropertyWithValue("$title"))
				title = actor.GetPropertyAllValues("$title");
			else if(actor.HasPropertyWithValue("tag")) 
			{
				string tag = actor.GetPropertyAllValues("tag");
				if(!tag.StartsWith("\"$")) title = tag;
			}

			if(string.IsNullOrEmpty(title) || replacetitle) title = actor.ClassName;
				
			if(actor.HasPropertyWithValue("$color")) 
			{
				int ci = actor.GetPropertyValueInt("$color", 0);
				color = (ci == 0 || ci > 19 ? 18 : ci) ;
			}

			for(int i = 0; i < args.Length; i++)
			{
                ArgumentInfo arg = actor.GetArgumentInfo(i);
                if (arg != null)
                    args[i] = arg;
			}

			for (int i = 0; i < stringargs.Length; i++)
			{
				ArgumentInfo arg = actor.GetStringArgumentInfo(i);
				if (arg != null)
					stringargs[i] = arg;
			}

			if (actor.HasProperty("$angled"))
			{
				this.arrow = true;
				this.fixedrotation = false;
			}
			else if (actor.HasProperty("$notangled"))
			{
				this.arrow = false;
				this.fixedrotation = true;
			}

			if(actor.HasPropertyWithValue("$obsolete"))
			{
				obsoletemessage = actor.GetPropertyValueString("$obsolete", 0, true);
				obsolete = true;
				color = 4;
			}

			title = ZDTextParser.StripQuotes(title);
			
			StateStructure.FrameInfo info = actor.FindSuitableSprite();
			if(!locksprite && info != null)
				sprite = info.Sprite;
			else if(string.IsNullOrEmpty(sprite))
				sprite = DataManager.INTERNAL_PREFIX + "unknownthing";

			lightname = (info != null ? info.LightName : string.Empty);

			this.spriteframe = new[] { new SpriteFrameInfo { Sprite = sprite, SpriteLongName = Lump.MakeLongName(sprite, true) } };
			
			if(actor.HasPropertyWithValue("xscale"))
				this.spritescale.Width = actor.GetPropertyValueFloat("xscale", 0);
			
			if(actor.HasPropertyWithValue("yscale"))
				this.spritescale.Height = actor.GetPropertyValueFloat("yscale", 0);

			if(actor.HasPropertyWithValue("$actionscale"))
				this.actionscale = actor.GetPropertyValueFloat("$actionscale", 0);
			
			if(actor.HasPropertyWithValue("radius")) radius = actor.GetPropertyValueFloat("radius", 0);
			if(actor.HasPropertyWithValue("height")) height = actor.GetPropertyValueFloat("height", 0);
			if (actor.HasPropertyWithValue("renderradius")) renderradius = actor.GetPropertyValueFloat("renderradius", 0);
			if (renderradius == 0)
				renderradius = radius;

			if (actor.HasPropertyWithValue("distancecheck"))
			{
				string cvarname = actor.GetPropertyValueString("distancecheck", 0);
				if (General.Map.Data.CVars.AllNames.Contains(cvarname))
				{
					if (!General.Map.Data.CVars.Integers.ContainsKey(cvarname))
					{
						General.ErrorLogger.Add(ErrorType.Error, "Error in actor \"" + title + "\":" + index + ". DistanceCheck property references cvar \"" + cvarname + "\" which has to be of type int, but is not");
						distancechecksq = double.MaxValue;
					}
					else
					{
						distancechecksq = Math.Pow(General.Map.Data.CVars.Integers[cvarname], 2);
					}
				}
				else
				{
					General.ErrorLogger.Add(ErrorType.Error, "Error in actor \"" + title + "\":" + index + ". DistanceCheck property references undefined cvar \"" + cvarname + "\"");
				}
			}

			if (actor.HasPropertyWithValue("renderstyle") && !actor.HasProperty("$ignorerenderstyle"))
				renderstyle = actor.GetPropertyValueString("renderstyle", 0, true).ToLower();

			if(actor.HasPropertyWithValue("alpha"))
			{
				this.alpha = General.Clamp(actor.GetPropertyValueFloat("alpha", 0), 0f, 1f);
				this.alphabyte = (byte)(this.alpha * 255);
			}
			else if(actor.HasProperty("defaultalpha"))
			{
				this.alpha = (General.Map.Config.BaseGame == GameType.HERETIC ? 0.4f : 0.6f);
				this.alphabyte = (byte)(this.alpha * 255);
			}

			this.bright = (info != null && info.Bright) || actor.GetFlagValue("bright", false);
			
			if(this.fixedsize) this.radius = THING_FIXED_SIZE;
			if(this.spritescale.Width == 0.0f) this.spritescale.Width = 1.0f;
			if(this.spritescale.Height == 0.0f) this.spritescale.Height = 1.0f;
			
			hangs = actor.GetFlagValue("spawnceiling", hangs);
			int blockvalue = (blocking > 0) ? blocking : 2;
			blocking = actor.GetFlagValue("solid", (blocking != 0)) ? blockvalue : 0;
			xybillboard = actor.GetFlagValue("forcexybillboard", false);

			if(actor.GetFlagValue("wallsprite", false)) rendermode = ThingRenderMode.WALLSPRITE;
			if(actor.GetFlagValue("flatsprite", false))
			{
				if(rendermode == ThingRenderMode.WALLSPRITE)
					General.ErrorLogger.Add(ErrorType.Error, "Error in actor \"" + title + "\":" + index + ". WALLSPRITE and FLATSPRITE flags can not be combined");
				else
					rendermode = ThingRenderMode.FLATSPRITE;
			}
			rollsprite = actor.GetFlagValue("rollsprite", (rendermode == ThingRenderMode.WALLSPRITE || rendermode == ThingRenderMode.FLATSPRITE));
			if(rollsprite) rollcenter = actor.GetFlagValue("rollcenter", false);

			if(blocking > THING_BLOCKING_NONE) errorcheck = THING_ERROR_INSIDE_STUCK;

            dynamiclighttype = GZGeneral.GetGZLightTypeByClass(actor);
        }

		/// <summary>
		/// Modifies the thing type info by the given Dehacked thing.
		/// </summary>
		/// <param name="thing">The Dehacked thing to modify the thing type info by</param>
		internal void ModifyByDehackedThing(DehackedThing thing)
		{
			if(string.IsNullOrEmpty(thing.Sprite))
				sprite = DataManager.INTERNAL_PREFIX + "unknownthing";
			else
				sprite = thing.Sprite;

			title = thing.Name;
			if (thing.Height != 0) height = thing.Height;
			if (thing.Width != 0) radius = thing.Width;
			blocking = thing.Bits.Contains("solid") ? 1 : 0;
			hangs = thing.Bits.Contains("spawnceiling");

			if (thing.Props.ContainsKey("$editor angled"))
				arrow = thing.Angled == ThingAngled.YES;

			if (thing.Color >= 0 && thing.Color <= 19)
				color = thing.Color;

			spriteframe = new[] { new SpriteFrameInfo { Sprite = sprite, SpriteLongName = Lump.MakeLongName(sprite, true) } };
		}

		/// <summary>
		/// Changes the sprite of the thing by Dehacked sprite replacements.
		/// </summary>
		/// <param name="texts">Dehacked sprite replacements</param>
		internal void ModifyBySpriteReplacement(Dictionary<string, string> texts)
		{
			if (sprite.Length >= 4)
			{
				string basesprite = sprite.Substring(0, 4);
				string animation = sprite.Substring(4);

				if (texts.ContainsKey(basesprite))
				{
					sprite = texts[basesprite] + animation;
				}
			}

			for (int i=0; i < spriteframe.Length; i++)
			{
				SpriteFrameInfo sfi = spriteframe[i];

				if (sfi.Sprite.Length < 4)
					continue;

				string basesprite = sfi.Sprite.Substring(0, 4);
				string animation = sfi.Sprite.Substring(4);

				if (texts.ContainsKey(basesprite))
				{
					string newsprite = texts[basesprite] + animation;
					spriteframe[i] = new SpriteFrameInfo { Sprite = newsprite, SpriteLongName = Lump.MakeLongName(newsprite, true) };
				}
			}
		}

        internal bool SetupSpriteFrame(Dictionary<string, List<string>> spriteframes, Dictionary<string, List<string>> voxelframes)
		{
			if(string.IsNullOrEmpty(sprite) || sprite.StartsWith(DataManager.INTERNAL_PREFIX) 
				|| (sprite.Length != 5 && sprite.Length != 6 && sprite.Length != 8)) return false;

			string sourcename = sprite.Substring(0, 4);
			char   sourceframe = sprite[4];

			List<string> voxelnames;
			if(voxelframes.TryGetValue(sourcename, out voxelnames))
			{
				string newsprite = string.Empty;
				string framename = sourcename + sourceframe;

				foreach(string v in voxelnames)
				{
					if(v.Length == 6 && v[4] == sourceframe && WADReader.IsValidSpriteName(v))
					{
						newsprite = v;
						break;
					}
				}

				if(voxelnames.Contains(framename)) newsprite = framename;

				if(voxelnames.Contains(sourcename)) newsprite = sourcename;

				if(!string.IsNullOrEmpty(newsprite))
				{
					sprite = newsprite;

					spriteframe = new[] { new SpriteFrameInfo { Sprite = sprite, SpriteLongName = Lump.MakeLongName(sprite, true) } };

					return true;
				}
			}

			List<string> spritenames;
			if(!spriteframes.TryGetValue(sourcename, out spritenames)) return false;
			string sourcesprite = string.Empty;

			foreach(string s in spritenames)
			{
				if(s[4] == sourceframe || (s.Length == 8 && s[6] == sourceframe))
				{
					sourcesprite = s;
					break;
				}
			}

			if(string.IsNullOrEmpty(sourcesprite)) return false;

			string anglestr = sourcesprite.Substring(5, 1);
			int sourceangle;
			if(!int.TryParse(anglestr, NumberStyles.Integer, CultureInfo.InvariantCulture, out sourceangle))
			{
				General.ErrorLogger.Add(ErrorType.Error, "Error in actor \"" + title + "\":" + index + ". Unable to get sprite angle from sprite \"" + sourcesprite + "\"");
				return false;
			}

			if(sourceangle < 0 || sourceangle > 8)
			{
				General.ErrorLogger.Add(ErrorType.Error, "Error in actor \"" + title + "\":" + index + ", sprite \"" + sourcesprite + "\". Sprite angle must be in [0..8] range");
				return false;
			}

			if(sourceangle == 0)
			{
				if(sprite.Length < 6)
				{
					sprite = sourcesprite;

					spriteframe = new[] { new SpriteFrameInfo { Sprite = sprite, SpriteLongName = Lump.MakeLongName(sprite, true), 
																Mirror = (sprite.Length == 8 && sprite[6] == sourceframe) } };
				}
				
				return false;
			}
			
			string[] frames = new string[8];
			bool[] mirror = new bool[8];
			int processedcount = 0;

			foreach(string s in spritenames)
			{
				char targetframe = s[4];
				if(targetframe == sourceframe)
				{
					int targetangle;
					anglestr = s.Substring(5, 1);
					if(!int.TryParse(anglestr, NumberStyles.Integer, CultureInfo.InvariantCulture, out targetangle))
					{
						General.ErrorLogger.Add(ErrorType.Error, "Error in actor \"" + title + "\":" + index + ". Unable to get sprite angle from sprite \"" + s + "\"");
						return false;
					}

					if(targetangle == 0)
					{
						General.ErrorLogger.Add(ErrorType.Warning, "Warning: actor \"" + title + "\":" + index + ", sprite \"" + sourcename + "\", frame " + targetframe + " has both rotated and non-rotated versions");
						continue;
					}

					if(targetangle < 1 || targetangle > 8)
					{
						General.ErrorLogger.Add(ErrorType.Error, "Error in actor \"" + title + "\":" + index + ", sprite \"" + s + "\". Expected sprite angle in [1..8] range");
						return false;
					}

					if(!string.IsNullOrEmpty(frames[targetangle - 1]))
					{
						General.ErrorLogger.Add(ErrorType.Warning, "Warning in actor \"" + title + "\":" + index 
							+ ". Sprite \"" + sourcename + "\", frame " + targetframe + ", angle " + targetangle 
							+ " is double-defined in sprites \"" + frames[targetangle - 1] + "\" and \"" + s + "\"");
					}
					else
					{
						frames[targetangle - 1] = s;
						processedcount++;
					}
				}

				if(s.Length == 6) continue;

				targetframe = s[6];
				if(targetframe == sourceframe)
				{
					int targetangle;
					anglestr = s.Substring(7, 1);
					if(!int.TryParse(anglestr, NumberStyles.Integer, CultureInfo.InvariantCulture, out targetangle))
					{
						General.ErrorLogger.Add(ErrorType.Error, "Error in actor \"" + title + "\":" + index + ". Unable to get sprite angle from sprite \"" + s + "\"");
						return false;
					}

					if(targetangle == 0)
					{
						General.ErrorLogger.Add(ErrorType.Warning, "Warning: actor \"" + title + "\":" + index + ", sprite \"" + sourcename + "\", frame " + targetframe + " has both rotated and non-rotated versions");
						continue;
					}

					if(targetangle < 1 || targetangle > 8)
					{
						General.ErrorLogger.Add(ErrorType.Error, "Error in actor \"" + title + "\":" + index + ", sprite \"" + s + "\". Expected sprite angle in [1..8] range");
						return false;
					}

					if(!string.IsNullOrEmpty(frames[targetangle - 1]))
					{
						General.ErrorLogger.Add(ErrorType.Warning, "Warning in actor \"" + title + "\":" + index
							+ ". Sprite \"" + sourcename + "\", frame " + targetframe + ", angle " + targetangle
							+ " is double-defined in sprites \"" + frames[targetangle - 1] + "\" and \"" + s + "\"");
					}
					else
					{
						frames[targetangle - 1] = s;
						mirror[targetangle - 1] = true;
						processedcount++;
					}
				}

				if(processedcount == 8) break;
			}

			if(processedcount != 8)
			{
				List<string> missingangles = new List<string>();
				for(int i = 0; i < frames.Length; i++)
				{
					if(string.IsNullOrEmpty(frames[i]))
						missingangles.Add((i + 1).ToString());
				}

				string ma = string.Join(", ", missingangles.ToArray());
				if(missingangles.Count > 2)
				{
					int pos = ma.LastIndexOf(",", StringComparison.Ordinal);
					if(pos != -1) ma = ma.Remove(pos, 1).Insert(pos, " and");
				}

				General.ErrorLogger.Add(ErrorType.Error, "Error in actor \"" + title + "\":" + index + ". Sprite rotations " + ma + " for sprite " + sourcename + ", frame " + sourceframe + " are missing");
				return false;
			}

			spriteframe = new SpriteFrameInfo[frames.Length];
			for(int i = 0; i < frames.Length; i++)
			{
				spriteframe[i] = new SpriteFrameInfo { Sprite = frames[i], SpriteLongName = Lump.MakeLongName(frames[i]), Mirror = mirror[i] };
			}

			sprite = spriteframe[1].Sprite;

			return false;
		}

		public int CompareTo(ThingTypeInfo other)
		{
			return string.Compare(this.title, other.title, true);
		}
		
		public override string ToString()
		{
			return title + " (" + index + ")";
		}

		public bool HasAddUniversalField(string fieldname)
		{
			return adduniversalfields != null && adduniversalfields.Contains(fieldname);
		}
		
		#endregion
	}
}
