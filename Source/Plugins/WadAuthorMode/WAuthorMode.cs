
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
using System.Text;
using System.Windows.Forms;
using System.IO;
using System.Reflection;
using CodeImp.DoomBuilder.Windows;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.Actions;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes.Editing
{
	[EditMode(DisplayName = "WadAuthor Mode",
			  SwitchAction = "wadauthormode",
			  ButtonImage = "WAuthor.png",
			  ButtonOrder = int.MinValue + 400,
			  ButtonGroup = "000_editing",
			  UseByDefault = true,
			  SafeStartMode = true)]
	
	public class WadAuthorMode : ClassicMode
	{
		#region ================== Constants

		protected const float LINEDEF_HIGHLIGHT_RANGE = 10f;
		protected const float VERTEX_HIGHLIGHT_RANGE = 8f;
		protected const float THING_HIGHLIGHT_RANGE = 2f;

		#endregion

		#region ================== Variables
		
		protected WAuthorTools tools;
		
		protected object highlighted;

		#endregion

		#region ================== Properties

		#endregion

		#region ================== Constructor / Disposer

		public WadAuthorMode()
		{
			tools = new WAuthorTools();

			GC.SuppressFinalize(this);
		}

		public override void Dispose()
		{
			if(!isdisposed)
			{
				tools.Dispose();
				
				base.Dispose();
			}
		}

		#endregion

		#region ================== Methods

		public override void OnCancel()
		{
			base.OnCancel();

			General.Editing.ChangeMode(new WadAuthorMode());
		}

		public override void OnEngage()
		{
			base.OnEngage();

			renderer.SetPresentation(Presentation.Things);
			
			General.Map.Map.ConvertSelection(SelectionType.Sectors, SelectionType.Linedefs);
		}

		public override void OnDisengage()
		{
			base.OnDisengage();

			General.Map.Map.ClearAllSelected();

			General.Interface.HideInfo();
		}

		public override void OnRedrawDisplay()
		{
			renderer.RedrawSurface();
			
			if(renderer.StartPlotter(true))
			{
				renderer.PlotLinedefSet(General.Map.Map.Linedefs);
				renderer.PlotVerticesSet(General.Map.Map.Vertices);
				if((highlighted != null) && !(highlighted is Thing)) DrawHighlight(true);
				renderer.Finish();
			}
			
			if(renderer.StartThings(true))
			{
				renderer.RenderThingSet(General.Map.Map.Things, 1.0f);
				if((highlighted != null) && (highlighted is Thing)) DrawHighlight(true);
				renderer.Finish();
			}

			renderer.Present();
		}

		protected void DrawHighlight(bool highlightcolor)
		{
			if(highlightcolor)
			{
				if(highlighted is Vertex)
				{
					if((highlighted as Vertex).IsDisposed) return;
					renderer.PlotVertex(highlighted as Vertex, ColorCollection.HIGHLIGHT);
				}
				else if(highlighted is Linedef)
				{
					if((highlighted as Linedef).IsDisposed) return;
					renderer.PlotLinedef((highlighted as Linedef), General.Colors.Highlight);
					renderer.PlotVertex((highlighted as Linedef).Start, renderer.DetermineVertexColor((highlighted as Linedef).Start));
					renderer.PlotVertex((highlighted as Linedef).End, renderer.DetermineVertexColor((highlighted as Linedef).End));
				}
				else if(highlighted is Sector)
				{
					if((highlighted as Sector).IsDisposed) return;
					renderer.PlotSector((highlighted as Sector), General.Colors.Highlight);
				}
				else if(highlighted is Thing)
				{
					if((highlighted as Thing).IsDisposed) return;
					renderer.RenderThing((highlighted as Thing), General.Colors.Highlight, 1.0f);
				}
			}
			else
			{
				if(highlighted is Vertex)
				{
					if((highlighted as Vertex).IsDisposed) return;
					renderer.PlotVertex(highlighted as Vertex, renderer.DetermineVertexColor(highlighted as Vertex));
				}
				else if(highlighted is Linedef)
				{
					if((highlighted as Linedef).IsDisposed) return;
					renderer.PlotLinedef((highlighted as Linedef), renderer.DetermineLinedefColor((highlighted as Linedef)));
					renderer.PlotVertex((highlighted as Linedef).Start, renderer.DetermineVertexColor((highlighted as Linedef).Start));
					renderer.PlotVertex((highlighted as Linedef).End, renderer.DetermineVertexColor((highlighted as Linedef).End));
				}
				else if(highlighted is Sector)
				{
					if((highlighted as Sector).IsDisposed) return;
					renderer.PlotSector((highlighted as Sector));
				}
				else if(highlighted is Thing)
				{
					if((highlighted as Thing).IsDisposed) return;
					renderer.RenderThing((highlighted as Thing), renderer.DetermineThingColor((highlighted as Thing)), 1.0f);
				}
			}
		}
		
		protected void Highlight(object h)
		{
			bool renderresult;
			
			if(highlighted != h)
			{
				if(highlighted != null)
				{
					if(highlighted is Thing)
						renderresult = renderer.StartThings(false);
					else
						renderresult = renderer.StartPlotter(false);
						
					if(renderresult)
					{
						DrawHighlight(false);
						renderer.Finish();
					}
				}
				
				highlighted = h;

				if(highlighted != null)
				{
					if(highlighted is Thing)
						renderresult = renderer.StartThings(false);
					else
						renderresult = renderer.StartPlotter(false);

					if(renderresult)
					{
						DrawHighlight(true);
						renderer.Finish();
					}
				}

				General.Interface.HideInfo();
				
				if(highlighted != null)
				{
					if(highlighted is Vertex)
						General.Interface.ShowVertexInfo(highlighted as Vertex);
					else if(highlighted is Linedef)
						General.Interface.ShowLinedefInfo(highlighted as Linedef);
					else if(highlighted is Sector)
						General.Interface.ShowSectorInfo(highlighted as Sector);
					else if(highlighted is Thing)
						General.Interface.ShowThingInfo(highlighted as Thing);
				}

				renderer.Present();
			}
		}

		public override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);

			if(e.Button == MouseButtons.None)
			{
				Vertex v = General.Map.Map.NearestVertexSquareRange(mousemappos, VERTEX_HIGHLIGHT_RANGE / renderer.Scale);
				Thing t = General.Map.Map.NearestThingSquareRange(mousemappos, THING_HIGHLIGHT_RANGE / renderer.Scale);
				Linedef l = General.Map.Map.NearestLinedef(mousemappos);
				Sector s;
				
				float side = l.SideOfLine(mousemappos);
				if(side > 0)
				{
					if(l.Back != null) s = l.Back.Sector;
					else s = null;
				}
				else
				{
					if(l.Front != null) s = l.Front.Sector;
					else s = null;
				}

				if((v != null) && (t != null))
				{
					float vd = v.DistanceToSq(mousemappos);
					float td = t.DistanceToSq(mousemappos);
					if(vd < td) Highlight(v); else Highlight(t);
				}
				else if(v != null)
				{
					Highlight(v);
				}
				else if(t != null)
				{
					Highlight(t);
				}
				else
				{
					float ld = l.DistanceTo(mousemappos, true);
					if(ld < (LINEDEF_HIGHLIGHT_RANGE / renderer.Scale))
					{
						Highlight(l);
					}
					else if(s != null)
					{
						Highlight(s);
					}
					else
					{
						Highlight(null);
					}
				}
			}
		}
		
		public override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);

			Highlight(null);
		}

		protected override void OnDragStart(MouseEventArgs e)
		{
			base.OnDragStart(e);
		}

		protected override void OnEditEnd()
		{
			base.OnEditEnd();
			
			tools.LinedefPopup.Show(Cursor.Position);
		}
		
		#endregion
	}
}
