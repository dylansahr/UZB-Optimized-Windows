#region ================== Namespaces

using System.Collections.Generic;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal class BaseFindSector : FindReplaceType
	{
		#region ================== Methods

		public override void ObjectSelected(FindReplaceObject[] selection) 
		{
			if(selection.Length == 1) 
			{
				ZoomToSelection(selection);
				General.Interface.ShowSectorInfo(selection[0].Sector);
			} 
			else 
			{
				General.Interface.HideInfo();
			}

			General.Map.Map.ClearAllSelected();
			foreach(FindReplaceObject obj in selection) obj.Sector.Selected = true;
		}

		public override void PlotSelection(IRenderer2D renderer, FindReplaceObject[] selection) 
		{
			foreach(FindReplaceObject o in selection) 
			{
				foreach(Sidedef sd in o.Sector.Sidedefs)
					renderer.PlotLinedef(sd.Line, General.Colors.Selection);
			}
		}

		public override void RenderOverlaySelection(IRenderer2D renderer, FindReplaceObject[] selection) 
		{
			if(!General.Settings.UseHighlight) return;

			int color = General.Colors.Selection.WithAlpha(64).ToInt();
			foreach(FindReplaceObject o in selection)
				renderer.RenderHighlight(o.Sector.FlatVertices, color);
		}

		public override void EditObjects(FindReplaceObject[] selection) 
		{
			HashSet<Sector> sectors = new HashSet<Sector>();
			foreach(FindReplaceObject o in selection) 
				if(!sectors.Contains(o.Sector)) sectors.Add(o.Sector);
			General.Interface.ShowEditSectors(sectors);
		}

		#endregion
	}
}
