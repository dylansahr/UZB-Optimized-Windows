#region ================== Namespaces

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Drawing;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Map;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	[FindReplace("Sidedef Texture (Upper)", BrowseButton = true)]
	internal class FindSidedefUpperTexture : BaseFindSidedef
	{
		#region ================== Properties

		public override Image BrowseImage { get { return Properties.Resources.List; } }
		public override string UsageHint { get { return "Supported wildcards:" + Environment.NewLine
					+ "* - zero or more characters" + Environment.NewLine
					+ "? - one character"; } }

		#endregion

		#region ================== Methods

		public override string Browse(string initialvalue)
		{
			return General.Interface.BrowseTexture(BuilderPlug.Me.FindReplaceForm, initialvalue);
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

			ICollection<Sidedef> sidelist = withinselection ? General.Map.Map.GetSidedefsFromSelectedLinedefs(true) : General.Map.Map.Sidedefs;

			foreach(Sidedef sd in sidelist) 
			{
				if(set.IsMatch(sd.HighTexture) && (value != "-" || sd.HighRequired())) 
				{
					if(replace) sd.SetTextureHigh(replacewith);
					objs.Add(new FindReplaceObject(sd, "Sidedef " + sd.Index + " (" + (sd.IsFront ? "front" : "back") + ", high)" + (isregex ? " - " + sd.HighTexture : null)));
				}
			}
			
			if(replace) General.Map.Data.UpdateUsedTextures();
			
			return objs.ToArray();
		}

		#endregion
	}
}
