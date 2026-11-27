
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
using System.Globalization;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Map;

#endregion

namespace CodeImp.DoomBuilder.Config
{
	public struct ErrorCheckerExemptions
	{
		public bool IgnoreUpperTexture;
		public bool IgnoreMiddleTexture;
		public bool IgnoreLowerTexture;
		public bool RequiresUpperTexture;
		public bool FloorLowerToLowest;
		public bool FloorRaiseToNextHigher;
		public bool FloorRaiseToHighest;
	}

	public class LinedefActionInfo : INumberedTitle, IComparable<LinedefActionInfo>
	{
		#region ================== Constants

		#endregion

		#region ================== Constants



		#endregion

		#region ================== Variables

		private readonly int index;
		private readonly string prefix;
		private readonly string category;
		private readonly string name;
		private readonly string title;
		private readonly string id;
		private readonly ArgumentInfo[] args;
		private readonly ArgumentInfo[] stringargs;
		private readonly bool isgeneralized;
		private readonly bool isknown;
		private readonly bool requiresactivation;
		private readonly bool linetolinetag;
		private readonly bool linetolinesameaction;
		private readonly ErrorCheckerExemptions errorcheckerexemptions;
		private readonly bool isextrafloor;
		
		#endregion

		#region ================== Properties

		public int Index { get { return index; } }
		public string Prefix { get { return prefix; } }
		public string Category { get { return category; } }
		public string Name { get { return name; } }
		public string Title { get { return title; } }
		public string Id { get { return id; } }
		public bool IsGeneralized { get { return isgeneralized; } }
		public bool IsKnown { get { return isknown; } }
		public bool IsNull { get { return (index == 0); } }
		public bool RequiresActivation { get { return requiresactivation; } }
		public ArgumentInfo[] Args { get { return args; } }
		public ArgumentInfo[] StringArgs { get { return stringargs; } }
		public bool LineToLineTag { get { return linetolinetag; } }
		public bool LineToLineSameAction { get { return linetolinesameaction; } }
		public ErrorCheckerExemptions ErrorCheckerExemptions { get { return errorcheckerexemptions; } }
		public bool IsExtraFloor { get { return isextrafloor; } }

		#endregion

		#region ================== Constructor / Disposer

		internal LinedefActionInfo(int index, Configuration cfg, string categoryname, IDictionary<string, EnumList> enums)
		{
			string actionsetting = "linedeftypes." + categoryname + "." + index.ToString(CultureInfo.InvariantCulture);
			
			this.index = index;
			this.category = categoryname;
			this.args = new ArgumentInfo[Linedef.NUM_ARGS];
			this.stringargs = new ArgumentInfo[Linedef.NUM_STRING_ARGS];
			this.isgeneralized = false;
			this.isknown = true;
			this.errorcheckerexemptions = new ErrorCheckerExemptions();
			
			this.name = cfg.ReadSetting(actionsetting + ".title", "Unnamed");
			this.id = cfg.ReadSetting(actionsetting + ".id", string.Empty);
			this.prefix = cfg.ReadSetting(actionsetting + ".prefix", "");
			this.requiresactivation = cfg.ReadSetting(actionsetting + ".requiresactivation", true);
			this.title = this.prefix + " " + this.name;
			this.title = this.title.Trim();

			this.linetolinetag = cfg.ReadSetting(actionsetting + ".linetolinetag", false);
			this.linetolinesameaction = cfg.ReadSetting(actionsetting + ".linetolinesameaction", false);

			this.errorcheckerexemptions.IgnoreUpperTexture = cfg.ReadSetting(actionsetting + ".errorchecker.ignoreuppertexture", false);
			this.errorcheckerexemptions.IgnoreMiddleTexture = cfg.ReadSetting(actionsetting + ".errorchecker.ignoremiddletexture", false);
			this.errorcheckerexemptions.IgnoreLowerTexture = cfg.ReadSetting(actionsetting + ".errorchecker.ignorelowertexture", false);
			this.errorcheckerexemptions.RequiresUpperTexture = cfg.ReadSetting(actionsetting + ".errorchecker.requiresuppertexture", false);
			this.errorcheckerexemptions.FloorLowerToLowest = cfg.ReadSetting(actionsetting + ".errorchecker.floorlowertolowest", false);
			this.errorcheckerexemptions.FloorRaiseToNextHigher = cfg.ReadSetting(actionsetting + ".errorchecker.floorraisetonexthigher", false);
			this.errorcheckerexemptions.FloorRaiseToHighest = cfg.ReadSetting(actionsetting + ".errorchecker.floorraisetohighest", false);

			isextrafloor = (id == "Sector_Set3dFloor" || id.StartsWith("srb2_fof"));

			for (int i = 0; i < this.args.Length; i++)
				this.args[i] = new ArgumentInfo(cfg, actionsetting, i, false, enums);
			for (int i = 0; i < this.stringargs.Length; i++)
				this.stringargs[i] = new ArgumentInfo(cfg, actionsetting, i, true, enums);

			GC.SuppressFinalize(this);
		}
		
		internal LinedefActionInfo(int index, string title, bool isknown, bool isgeneralized)
		{
			this.index = index;
			this.isgeneralized = isgeneralized;
			this.isknown = isknown;
			this.requiresactivation = true;
			this.title = title;
			this.args = new ArgumentInfo[Linedef.NUM_ARGS];
			this.stringargs = new ArgumentInfo[Linedef.NUM_STRING_ARGS];
			for (int i = 0; i < this.args.Length; i++)
				this.args[i] = new ArgumentInfo(i, false);
			for (int i = 0; i < this.stringargs.Length; i++)
				this.stringargs[i] = new ArgumentInfo(i, true);
		}

		#endregion

		#region ================== Methods

		public override string ToString()
		{
			return index + " - " + title;
		}

		public int CompareTo(LinedefActionInfo other)
		{
			if(this.index < other.index) return -1;
			else if(this.index > other.index) return 1;
			else return 0;
		}

		#endregion
	}
}
