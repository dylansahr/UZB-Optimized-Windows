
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
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Geometry;

#endregion

namespace CodeImp.DoomBuilder.Editing
{
	public enum ThingsFilterDisplayMode
	{
		ALWAYS,
		CLASSIC_MODES_ONLY,
		VISUAL_MODES_ONLY
	}
	
	public class ThingsFilter
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		protected string name;

		protected bool invert;

		protected ThingsFilterDisplayMode displaymode;
		
		protected string categoryname;

		protected int thingtype;
		protected int thingangle;
		protected int thingzheight;
		
		protected List<string> requiredfields;
		protected List<string> forbiddenfields;
		
		protected int thingaction;
		protected int[] thingargs;
		protected int thingtag;
		
		protected UniFields customfields;
		
		protected List<Thing> visiblethings;
		protected List<Thing> hiddenthings;
		protected Dictionary<Thing, bool> thingsvisiblestate;
		private long visibilityversion;
		
		protected bool isdisposed;

		#endregion

		#region ================== Properties

		public string Name { get { return name; } internal set { name = value; } }
		public string CategoryName { get { return categoryname; } internal set { categoryname = value; } }
		public bool Invert { get { return invert; } internal set { invert = value; } }
		public ThingsFilterDisplayMode DisplayMode { get { return displaymode; } internal set { displaymode = value; } }
		internal int ThingType { get { return thingtype; } set { thingtype = value; } }
		internal int ThingAngle { get { return thingangle; } set { thingangle = value; } }
		internal int ThingZHeight { get { return thingzheight; } set { thingzheight = value; } }
		internal int ThingAction { get { return thingaction; } set { thingaction = value; } }
		internal int[] ThingArgs { get { return thingargs; } set { Array.Copy(value, thingargs, thingargs.Length); } }
		internal int ThingTag { get { return thingtag; } set { thingtag = value; } }
		internal UniFields ThingCustomFields { get { return customfields; } set { customfields = new UniFields(value); } }
		internal ICollection<string> RequiredFields { get { return requiredfields; } }
		internal ICollection<string> ForbiddenFields { get { return forbiddenfields; } }
		public ICollection<Thing> VisibleThings { get { return visiblethings; } }
		public ICollection<Thing> HiddenThings { get { return hiddenthings; } }
		public long VisibilityVersion { get { return visibilityversion; } }
		internal bool IsDisposed { get { return isdisposed; } }
		public const string DEFAULT_NAME = "Unnamed filter";
		
		#endregion
		
		#region ================== Constructor / Disposer
		
		internal ThingsFilter(ThingsFilter f)
		{
			name = f.name;
			categoryname = f.categoryname;
			invert = f.invert;
			displaymode = f.displaymode;
			thingtype = f.thingtype;
			thingzheight = f.thingzheight;
			thingangle = f.thingangle;
			thingaction = f.thingaction;
			thingargs = new int[Thing.NUM_ARGS];
			Array.Copy(f.thingargs, thingargs, thingargs.Length);
			thingtag = f.thingtag;
			customfields = new UniFields(f.customfields);
			requiredfields = new List<string>(f.requiredfields);
			forbiddenfields = new List<string>(f.forbiddenfields);
			
			AdjustForMapFormat();
			
			GC.SuppressFinalize(this);
		}
		
		internal ThingsFilter(Configuration cfg, string path)
		{
			requiredfields = new List<string>();
			forbiddenfields = new List<string>();
			thingargs = new int[Thing.NUM_ARGS];
			customfields = new UniFields();
			
			name = cfg.ReadSetting(path + ".name", DEFAULT_NAME);
			categoryname = cfg.ReadSetting(path + ".category", "");
			invert = cfg.ReadSetting(path + ".invert", false);
			displaymode = (ThingsFilterDisplayMode)cfg.ReadSetting(path + ".displaymode", 0);
			thingtype = cfg.ReadSetting(path + ".type", -1);
			thingangle = cfg.ReadSetting(path + ".angle", -1);
			thingzheight = cfg.ReadSetting(path + ".zheight", int.MinValue);
			thingaction = cfg.ReadSetting(path + ".action", -1);
			for(int i = 0; i < thingargs.Length; i++)
				thingargs[i] = cfg.ReadSetting(path + ".arg" + i.ToString(CultureInfo.InvariantCulture), -1);
			thingtag = cfg.ReadSetting(path + ".tag", -1);
			
			IDictionary fields = cfg.ReadSetting(path + ".fields", new Hashtable());
			foreach(DictionaryEntry de in fields)
			{
				if((bool)de.Value)
					requiredfields.Add(de.Key.ToString());
				else
					forbiddenfields.Add(de.Key.ToString());
			}
			
			IDictionary fieldvalues = cfg.ReadSetting(path + ".customfieldvalues", new Hashtable());
			foreach(DictionaryEntry fv in fieldvalues)
			{
				int ft = cfg.ReadSetting(path + ".customfieldtypes." + fv.Key, 0);
				customfields.Add(fv.Key.ToString(), new UniValue(ft, fv.Value));
			}
			
			AdjustForMapFormat();
			
			GC.SuppressFinalize(this);
		}

		internal ThingsFilter()
		{
			requiredfields = new List<string>();
			forbiddenfields = new List<string>();
			customfields = new UniFields();
			categoryname = "";
			thingtype = -1;
			thingangle = -1;
			thingzheight = int.MinValue;
			thingaction = -1;
			thingargs = new int[Thing.NUM_ARGS];
			for(int i = 0 ; i < thingargs.Length; i++) thingargs[i] = -1;
			thingtag = -1;
			name = DEFAULT_NAME;
			
			GC.SuppressFinalize(this);
		}

		internal virtual void Dispose()
		{
			if(!isdisposed)
			{
				visiblethings = null;
				hiddenthings = null;
				thingsvisiblestate = null;
				
				isdisposed = true;
			}
		}

		#endregion

		#region ================== Methods
		
		private void AdjustForMapFormat()
		{
			if((General.Map != null) && (General.Map.FormatInterface != null))
			{
				if(!General.Map.FormatInterface.HasThingHeight) thingzheight = int.MinValue;
				if(!General.Map.FormatInterface.HasThingAction) thingaction = -1;
				if(!General.Map.FormatInterface.HasThingTag) thingtag = -1;
				if(!General.Map.FormatInterface.HasActionArgs)
				{
					for(int i = 0; i < thingargs.Length; i++) thingargs[i] = -1;
				}
				if(!General.Map.FormatInterface.HasCustomFields) customfields.Clear();
			}
		}

		public void Validate() 
		{
			AdjustForMapFormat();

			if(General.Map.Config != null && General.Map.Config.ThingFlags != null)
			{
				List<String> unknownfields = new List<string>();
				foreach(String s in forbiddenfields)
				{
					if(!General.Map.Config.ThingFlags.ContainsKey(s)) unknownfields.Add(s);
				}

				if(unknownfields.Count > 0)
				{
					foreach(String s in unknownfields) forbiddenfields.Remove(s);
				}

				unknownfields.Clear();
				foreach(String s in requiredfields)
				{
					if(!General.Map.Config.ThingFlags.ContainsKey(s)) unknownfields.Add(s);
				}

				if(unknownfields.Count > 0)
				{
					foreach(String s in unknownfields) requiredfields.Remove(s);
				}
			}

			if(!IsValid())
				General.ErrorLogger.Add(ErrorType.Warning, "Things filter \"" + name + "\" has invalid properties. Configure the things filter to fix this!");
		}

		public bool IsValid()
		{
			return (!string.IsNullOrEmpty(categoryname) 
				|| thingtype > 0 
				|| thingangle != -1
				|| thingzheight != int.MinValue 
				|| thingaction != -1 
				|| thingtag != -1
				|| requiredfields.Count > 0 
				|| forbiddenfields.Count > 0 
				|| customfields.Count > 0);
		}
		
		/// <summary>
		/// This checks if a thing is visible. Throws an exception when the specified Thing does not exist in the map (filter not updated?).
		/// </summary>
		public bool IsThingVisible(Thing t)
		{
			return (!t.IsDisposed && thingsvisiblestate[t]);
		}

		internal void WriteSettings(Configuration cfg, string path)
		{
			cfg.WriteSetting(path + ".name", name);
			cfg.WriteSetting(path + ".category", categoryname);
			cfg.WriteSetting(path + ".invert", invert);
			cfg.WriteSetting(path + ".displaymode", (int)displaymode);
			cfg.WriteSetting(path + ".type", thingtype);
			cfg.WriteSetting(path + ".angle", thingangle);
			cfg.WriteSetting(path + ".zheight", thingzheight);
			cfg.WriteSetting(path + ".action", thingaction);
			for(int i = 0; i < thingargs.Length; i++)
				cfg.WriteSetting(path + ".arg" + i.ToString(CultureInfo.InvariantCulture), thingargs[i]);
			cfg.WriteSetting(path + ".tag", thingtag);
			
			foreach(string s in requiredfields)
				cfg.WriteSetting(path + ".fields." + s, true);
			
			foreach(string s in forbiddenfields)
				cfg.WriteSetting(path + ".fields." + s, false);
			
			foreach(KeyValuePair<string, UniValue> u in customfields)
			{
				cfg.WriteSetting(path + ".customfieldtypes." + u.Key, u.Value.Type);
				cfg.WriteSetting(path + ".customfieldvalues." + u.Key, u.Value.Value);
			}
		}
		
		internal virtual void Activate()
		{
			Update();
		}
		
		internal virtual void Deactivate()
		{
			visiblethings = null;
			hiddenthings = null;
			thingsvisiblestate = null;
		}
		
		/// <summary>
		/// This updates the list of things.
		/// </summary>
		public virtual void Update()
		{
			AdjustForMapFormat();
			Dictionary<Thing, bool> previousstate = thingsvisiblestate;
			
			visiblethings = new List<Thing>(General.Map.Map.Things.Count);
			hiddenthings = new List<Thing>(General.Map.Map.Things.Count);
			thingsvisiblestate = new Dictionary<Thing, bool>(General.Map.Map.Things.Count);
			foreach(Thing t in General.Map.Map.Things)
			{
				bool qualifies = true;

				ThingTypeInfo ti = General.Map.Data.GetThingInfo(t.Type);
				
				qualifies &= (thingtype == -1) || (t.Type == thingtype);
				qualifies &= (thingangle == -1) || (Angle2D.RealToDoom(t.Angle) == thingangle);
				qualifies &= (thingzheight == int.MinValue) || ((int)(t.Position.z) == thingzheight);
				qualifies &= (thingaction == -1) || (t.Action == thingaction);
				qualifies &= (thingtag == -1) || (t.Tag == thingtag);
				for(int i = 0; i < thingargs.Length; i++)
					qualifies &= (thingargs[i] == -1) || (t.Args[i] == thingargs[i]);
				
				if(qualifies)
				{
					if(ti.Category == null)
						qualifies = (categoryname.Length == 0);
					else
						qualifies = ((ti.Category.Name == categoryname) || (categoryname.Length == 0));
				}
				
				if(qualifies)
				{
					foreach(string s in requiredfields)
					{
						if(t.Flags.ContainsKey(s))
						{
							if(t.Flags[s] == false)
							{
								qualifies = false;
								break;
							}
						}
						else
						{
							qualifies = false;
							break;
						}
					}
				}

				if(qualifies)
				{
					foreach(string s in forbiddenfields)
					{
						if(t.Flags.ContainsKey(s))
						{
							if(t.Flags[s])
							{
								qualifies = false;
								break;
							}
						}
					}
				}
				
				if(qualifies)
				{
					foreach(KeyValuePair<string, UniValue> kv in customfields)
					{
						if(t.Fields.ContainsKey(kv.Key))
						{
							if(!((t.Fields[kv.Key].Type == kv.Value.Type) && (t.Fields[kv.Key].Value.Equals(kv.Value.Value))))
							{
								qualifies = false;
								break;
							}
						}
						else
						{
							qualifies = false;
							break;
						}
					}
				}

				qualifies ^= invert;
				
				if(qualifies || displaymode == ThingsFilterDisplayMode.VISUAL_MODES_ONLY) visiblethings.Add(t); else hiddenthings.Add(t);
				thingsvisiblestate.Add(t, qualifies || (displaymode == ThingsFilterDisplayMode.CLASSIC_MODES_ONLY));
			}
			UpdateVisibilityVersion(previousstate);
		}

		protected void UpdateVisibilityVersion(Dictionary<Thing, bool> previousstate)
		{
			if(previousstate != null && previousstate.Count == thingsvisiblestate.Count)
			{
				bool changed = false;
				foreach(KeyValuePair<Thing, bool> state in thingsvisiblestate)
				{
					bool previous;
					if(!previousstate.TryGetValue(state.Key, out previous) || previous != state.Value)
					{
						changed = true;
						break;
					}
				}
				if(!changed) return;
			}
			visibilityversion++;
		}

		public override string ToString()
		{
			return name;
		}
		
		#endregion
	}
}
