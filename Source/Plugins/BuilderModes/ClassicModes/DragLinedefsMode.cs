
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
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Editing;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{

	[EditMode(DisplayName = "Linedefs",
			  AllowCopyPaste = false,
			  Volatile = true)]
	
	public sealed class DragLinedefsMode : DragGeometryMode
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		private ICollection<Linedef> draglines;
		private ICollection<Linedef> unmovinglines;

		#endregion

		#region ================== Properties
		
		#endregion

		#region ================== Constructor / Disposer

		public DragLinedefsMode(Vector2D dragstartmappos, ICollection<Linedef> lines)
		{
			General.Map.Map.ClearAllMarks(false);

			draglines = new List<Linedef>(lines.Count);
			foreach(Linedef ld in lines)
			{
				ld.Marked = true;
				draglines.Add(ld);
			}

			ICollection<Vertex> verts = General.Map.Map.GetVerticesFromLinesMarks(true);
			foreach (Vertex v in verts) v.Marked = true;

			unmovinglines = General.Map.Map.GetSelectedLinedefs(false);

			base.StartDrag(dragstartmappos);
			undodescription = (draglines.Count == 1 ? "Drag linedef" : "Drag " + draglines.Count + " linedefs");
			
			GC.SuppressFinalize(this);
		}

		public override void Dispose()
		{
			if(!isdisposed)
			{

				base.Dispose();
			}
		}

		#endregion

		#region ================== Methods
		
		public override void OnRedrawDisplay()
		{
			renderer.RedrawSurface();

			UpdateRedraw();

			if(CheckViewChanged())
			{
				if(renderer.StartThings(true))
				{
					renderer.RenderThingSet(General.Map.Map.Things, General.Settings.ActiveThingsAlpha);
					renderer.RenderSRB2Extras();
					renderer.Finish();
				}
			}

			renderer.Present();
		}

		protected override void UpdateRedraw()
		{
			if(renderer.StartPlotter(true))
			{
				renderer.PlotLinedefSet(unmovinglines);

				foreach (Linedef ld in draglines)
				{
					if (ld.Selected)
						renderer.PlotLinedef(ld, General.Colors.Selection);
					else
						renderer.PlotLinedef(ld, General.Colors.Highlight);
				}

				renderer.PlotVerticesSet(General.Map.Map.Vertices);

				renderer.PlotVertex(dragitem, ColorCollection.HIGHLIGHT);

				renderer.Finish();
			}

			if(renderer.StartThings(true)) 
			{
				renderer.RenderThingSet(General.Map.ThingsFilter.HiddenThings, General.Settings.HiddenThingsAlpha);
				renderer.RenderThingSet(unselectedthings, General.Settings.ActiveThingsAlpha);
				renderer.RenderThingSet(selectedthings, General.Settings.ActiveThingsAlpha);
				renderer.RenderSRB2Extras();
				renderer.Finish();
			}

			if(renderer.StartOverlay(true))
			{
				renderer.RenderText(labels);
				renderer.Finish();
			}
		}
		
		#endregion
	}
}
