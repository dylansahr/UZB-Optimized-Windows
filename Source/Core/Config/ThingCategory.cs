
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
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.ZDoom;

#endregion

namespace CodeImp.DoomBuilder.Config
{
	public class ThingCategory
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		private List<ThingTypeInfo> things;
		
		private readonly string name;
		private readonly string title;
		private readonly bool sorted;
		private readonly List<ThingCategory> children;

		private readonly string sprite;
		private readonly int color;
		private readonly float alpha;
		private readonly string renderstyle;
		private readonly int arrow;
		private readonly float radius;
		private readonly float height;
		private readonly int hangs;
		private readonly int blocking;
		private readonly int errorcheck;
		private readonly bool fixedsize;
		private readonly bool fixedrotation;
		private readonly bool absolutez;
		private readonly float spritescale;

		private readonly bool centerHitbox;

		private bool isdisposed;

		private bool isinvalid;

        private bool optional;
		
		#endregion

		#region ================== Properties

		public string Name { get { return name; } }
		public string Title { get { return title; } }
		public string Sprite { get { return sprite; } }
		public bool Sorted { get { return sorted; } }
		public List<ThingCategory> Children { get { return children; } }
		public int Color { get { return color; } }
		public float Alpha { get { return alpha; } }
		public string RenderStyle { get { return renderstyle; } }
		public int Arrow { get { return arrow; } }
		public float Radius { get { return radius; } }
		public float Height { get { return height; } }
		public int Hangs { get { return hangs; } }
		public int Blocking { get { return blocking; } }
		public int ErrorCheck { get { return errorcheck; } }
		public bool FixedSize { get { return fixedsize; } }
		public bool FixedRotation { get { return fixedrotation; } }
		public bool IsDisposed { get { return isdisposed; } }
		public bool IsValid { get { return !isinvalid; } }
		public bool AbsoluteZ { get { return absolutez; } }
		public float SpriteScale { get { return spritescale; } }
		public bool CenterHitbox { get { return centerHitbox; } }
		public List<ThingTypeInfo> Things { get { return things; } }
        public bool Optional { get { return optional; } }

		#endregion

		#region ================== Constructor / Disposer
		
		internal ThingCategory(ThingCategory parent, string name, string title, DecorateCategoryInfo catinfo)
		{
			this.name = name;
			this.title = title;
			this.things = new List<ThingTypeInfo>();
			this.children = new List<ThingCategory>();
			
			if(parent != null)
			{
				this.sprite = parent.sprite;
				this.sorted = parent.sorted;
				this.color = parent.color;
				this.alpha = parent.alpha;
				this.renderstyle = parent.renderstyle;
				this.arrow = parent.arrow;
				this.radius = parent.radius;
				this.height = parent.height;
				this.hangs = parent.hangs;
				this.blocking = parent.blocking;
				this.errorcheck = parent.errorcheck;
				this.fixedsize = parent.fixedsize;
				this.fixedrotation = parent.fixedrotation;
				this.absolutez = parent.absolutez;
				this.spritescale = parent.spritescale;
				this.centerHitbox = parent.centerHitbox;
				this.optional = parent.optional;
			}
			else
			{
				this.sprite = "";
				this.sorted = true;
				this.color = 18;
				this.alpha = 1f;
				this.renderstyle = "normal";
				this.arrow = 1;
				this.radius = 10;
				this.height = 20;
				this.hangs = 0;
				this.blocking = 0;
				this.errorcheck = 1;
				this.fixedsize = false;
				this.fixedrotation = false;
				this.absolutez = false;
				this.spritescale = 1.0f;
				this.centerHitbox = false;
				this.optional = false;
			}

			if(catinfo != null && catinfo.Properties.Count > 0)
			{
				this.sprite = catinfo.GetPropertyValueString("$sprite", 0, this.sprite);
				this.sorted = (catinfo.GetPropertyValueInt("$sort", 0, (this.sorted ? 1 : 0)) != 0);
				this.color = catinfo.GetPropertyValueInt("$color", 0, this.color);
				this.arrow = catinfo.GetPropertyValueInt("$arrow", 0, this.arrow);
				this.errorcheck = catinfo.GetPropertyValueInt("$error", 0, this.errorcheck);
				this.fixedsize = catinfo.GetPropertyValueBool("$fixedsize", 0, this.fixedsize);
				this.fixedrotation = catinfo.GetPropertyValueBool("$fixedrotation", 0, this.fixedrotation);
				this.absolutez = catinfo.GetPropertyValueBool("$absolutez", 0, this.absolutez);
			}
			
			GC.SuppressFinalize(this);
		}
		
		internal ThingCategory(Configuration cfg, ThingCategory parent, string name, IDictionary<string, EnumList> enums)
		{
			this.name = name;
			this.things = new List<ThingTypeInfo>();
			this.children = new List<ThingCategory>();
			
			this.title = cfg.ReadSetting("thingtypes." + name + ".title", name);

			if(this.title == name)
			{
				string[] props = new[] { "sprite", "sort", "color", "alpha", "renderstyle", "arrow", "width", 
					"height", "hangs", "blocking", "error", "fixedsize", "fixedrotation", "absolutez", "spritescale" };

				isinvalid = true;
				foreach(string prop in props)
				{
					if(cfg.SettingExists("thingtypes." + name + "." + prop))
					{
						isinvalid = false;
						break;
					}
				}

				if(isinvalid) return;
			}

			if(parent != null)
			{
				this.sprite = cfg.ReadSetting("thingtypes." + name + ".sprite", parent.sprite);
				this.sorted = (cfg.ReadSetting("thingtypes." + name + ".sort", (parent.sorted ? 1 : 0)) != 0);
				this.color = cfg.ReadSetting("thingtypes." + name + ".color", parent.color);
				this.alpha = cfg.ReadSetting("thingtypes." + name + ".alpha", parent.alpha);
				this.renderstyle = cfg.ReadSetting("thingtypes." + name + ".renderstyle", parent.renderstyle).ToLower();
				this.arrow = cfg.ReadSetting("thingtypes." + name + ".arrow", parent.arrow);
				this.radius = cfg.ReadSetting("thingtypes." + name + ".width", parent.radius);
				this.height = cfg.ReadSetting("thingtypes." + name + ".height", parent.height);
				this.hangs = cfg.ReadSetting("thingtypes." + name + ".hangs", parent.hangs);
				this.blocking = cfg.ReadSetting("thingtypes." + name + ".blocking", parent.blocking);
				this.errorcheck = cfg.ReadSetting("thingtypes." + name + ".error", parent.errorcheck);
				this.fixedsize = cfg.ReadSetting("thingtypes." + name + ".fixedsize", parent.fixedsize);
				this.fixedrotation = cfg.ReadSetting("thingtypes." + name + ".fixedrotation", parent.fixedrotation);
				this.absolutez = cfg.ReadSetting("thingtypes." + name + ".absolutez", parent.absolutez);
				this.spritescale = cfg.ReadSetting("thingtypes." + name + ".spritescale", parent.spritescale);
				this.centerHitbox = cfg.ReadSetting("thingtypes." + name + ".centerHitbox", parent.centerHitbox);
				this.optional = cfg.ReadSetting("thingtypes." + name + ".optional", parent.optional);
            }
			else
			{
				this.sprite = cfg.ReadSetting("thingtypes." + name + ".sprite", "");
				this.sorted = (cfg.ReadSetting("thingtypes." + name + ".sort", 0) != 0);
				this.color = cfg.ReadSetting("thingtypes." + name + ".color", 0);
				this.alpha = General.Clamp(cfg.ReadSetting("thingtypes." + name + ".alpha", 1f), 0f, 1f);
				this.renderstyle = cfg.ReadSetting("thingtypes." + name + ".renderstyle", "normal").ToLower();
				this.arrow = cfg.ReadSetting("thingtypes." + name + ".arrow", 0);
				this.radius = cfg.ReadSetting("thingtypes." + name + ".width", 10);
				this.height = cfg.ReadSetting("thingtypes." + name + ".height", 20);
				this.hangs = cfg.ReadSetting("thingtypes." + name + ".hangs", 0);
				this.blocking = cfg.ReadSetting("thingtypes." + name + ".blocking", 0);
				this.errorcheck = cfg.ReadSetting("thingtypes." + name + ".error", 1);
				this.fixedsize = cfg.ReadSetting("thingtypes." + name + ".fixedsize", false);
				this.fixedrotation = cfg.ReadSetting("thingtypes." + name + ".fixedrotation", false);
				this.absolutez = cfg.ReadSetting("thingtypes." + name + ".absolutez", false);
				this.spritescale = cfg.ReadSetting("thingtypes." + name + ".spritescale", 1.0f);
				this.centerHitbox = cfg.ReadSetting("thingtypes." + name + ".centerHitbox", false);
				this.optional = cfg.ReadSetting("thingtypes." + name + ".optional", false);
            }
			
			if(this.radius < 4f) this.radius = 8f;
			
			IDictionary dic = cfg.ReadSetting("thingtypes." + name, new Hashtable());
			Dictionary<string, ThingCategory> cats = new Dictionary<string, ThingCategory>(StringComparer.Ordinal);
			foreach(DictionaryEntry de in dic)
			{
				int index;
				if(int.TryParse(de.Key.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out index))
				{
					if(de.Value is IDictionary)
					{
						things.Add(new ThingTypeInfo(this, index, cfg, enums));
					}
					else if(de.Value is string)
					{
						things.Add(new ThingTypeInfo(this, index, de.Value.ToString()));
					}
				}
				else if(de.Value is IDictionary)
				{
					ThingCategory child = new ThingCategory(cfg, this, name + "." + de.Key, enums);
					if(child.IsValid && child.things.Count > 0)
					{
						if(cats.ContainsKey(child.title.ToLowerInvariant()))
							General.ErrorLogger.Add(ErrorType.Warning, "Thing Category \"" + child.title + "\" is double defined in " + this.title);
						cats[child.title.ToLowerInvariant()] = child;
					}
				}
			}

			foreach(ThingCategory tc in cats.Values) children.Add(tc);

			GC.SuppressFinalize(this);
		}

		internal void Dispose()
		{
			if(!isdisposed)
			{
				things = null;

				foreach(ThingCategory tc in children) tc.Dispose();

				isdisposed = true;
			}
		}
		
		#endregion

		#region ================== Methods

		internal void SortIfNeeded()
		{
			if(sorted) things.Sort();

			foreach(ThingCategory tc in children) tc.SortIfNeeded();
		}
		
		internal void AddThing(ThingTypeInfo t)
		{
			things.Add(t);
		}

		internal void RemoveThing(ThingTypeInfo t) 
		{
			if(things.Contains(t)) things.Remove(t);
		}

		public override string ToString()
		{
			return title;
		}
		
		#endregion
	}
}

