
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
using System.Collections.ObjectModel;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Map;
using System.Drawing;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	[FindReplace("Sector Flat (Any)", BrowseButton = true)]
	internal class FindSectorFlat : BaseFindSector
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		#endregion

		#region ================== Properties

		public override Image BrowseImage { get { return Properties.Resources.List_Images; } }
		public override string UsageHint { get { return "Supported wildcards:" + Environment.NewLine
					+ "* - zero or more characters" + Environment.NewLine
					+ "? - one character"; } }
		
		#endregion

		#region ================== Constructor / Destructor

		#endregion

		#region ================== Methods

		public override string Browse(string initialvalue)
		{
			return General.Interface.BrowseFlat(BuilderPlug.Me.FindReplaceForm, initialvalue);
		}


		public override FindReplaceObject[] Find(string value, bool withinselection, bool replace, string replacewith, bool keepselection)
		{
			List<FindReplaceObject> objs = new List<FindReplaceObject>();

			if(replace && (string.IsNullOrEmpty(replacewith) || replacewith.Length > General.Map.Config.MaxTextureNameLength)) 
			{
				MessageBox.Show("Invalid replace value for this search type!", "Find and Replace", MessageBoxButtons.OK, MessageBoxIcon.Error);
				return objs.ToArray();
			}
			
			bool isregex = (value.IndexOf('*') != -1 || value.IndexOf('?') != -1);
			MatchingTextureSet set = new MatchingTextureSet(new Collection<string> { value.Trim() });

			ICollection<Sector> list = withinselection ? General.Map.Map.GetSelectedSectors(true) : General.Map.Map.Sectors;

			foreach(Sector s in list)
			{
				if(set.IsMatch(s.CeilTexture)) 
				{
					if(replace) s.SetCeilTexture(replacewith);
					objs.Add(new FindReplaceObject(s, "Sector " + s.Index + " (ceiling)" + (isregex ? " - " + s.CeilTexture : null)));
				}

				if(set.IsMatch(s.FloorTexture)) 
				{
					if(replace) s.SetFloorTexture(replacewith);
					objs.Add(new FindReplaceObject(s, "Sector " + s.Index + " (floor)" + (isregex ? " - " + s.FloorTexture : null)));
				}
			}
			
			if(replace) 
			{
				General.Map.Data.UpdateUsedTextures();
				General.Map.Map.Update();
				General.Map.IsChanged = true;
			}
			
			return objs.ToArray();
		}

		#endregion
	}
}
