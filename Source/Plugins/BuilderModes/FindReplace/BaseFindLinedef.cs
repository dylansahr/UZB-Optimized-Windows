#region ================== Namespaces

using System.Collections.Generic;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal class BaseFindLinedef : FindReplaceType
	{
		#region ================== Methods

		public override void ObjectSelected(FindReplaceObject[] selection) 
		{
			if(selection.Length == 1) 
			{
				ZoomToSelection(selection);
				General.Interface.ShowLinedefInfo(selection[0].Linedef);
			} 
			else 
			{
				General.Interface.HideInfo();
			}

			General.Map.Map.ClearAllSelected();
			foreach(FindReplaceObject obj in selection) obj.Linedef.Selected = true;
		}

		public override void PlotSelection(IRenderer2D renderer, FindReplaceObject[] selection) 
		{
			foreach(FindReplaceObject o in selection) 
				renderer.PlotLinedef(o.Linedef, General.Colors.Selection);
		}

		public override void EditObjects(FindReplaceObject[] selection) 
		{
			HashSet<Linedef> linedefs = new HashSet<Linedef>();
			foreach(FindReplaceObject o in selection)
				if(!linedefs.Contains(o.Linedef)) linedefs.Add(o.Linedef);
			General.Interface.ShowEditLinedefs(linedefs);
		}

		#endregion
	}
}
