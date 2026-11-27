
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
using System.Threading;
using System.Drawing;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes.Editing
{
	#if DEBUG
	
	[EditMode(DisplayName = "Triangulator Mode",
			  SwitchAction = "triangulatormode",
			  ButtonImage = "TriangulatorMode.png",
			  ButtonOrder = int.MaxValue)]

	public class TriangulatorMode : ClassicMode
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		private Sector highlighted;
		
		private ICollection<LabelPositionInfo> labelpos;

		#endregion

		#region ================== Properties

		#endregion

		#region ================== Constructor / Disposer

		public TriangulatorMode()
		{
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

		public override void OnCancel()
		{
			base.OnCancel();

			General.Editing.ChangeMode(new SectorsMode());
		}

		public override void OnEngage()
		{
			base.OnEngage();
		}

		public override void OnDisengage()
		{
			base.OnDisengage();

			if(General.Editing.NewMode is VerticesMode)
			{

				General.Map.Map.ClearSelectedSectors();
			}
			else if(General.Editing.NewMode is LinedefsMode)
			{

				General.Map.Map.ClearSelectedSectors();
			}

			General.Interface.HideInfo();
		}

		public unsafe override void OnRedrawDisplay()
		{
			if(renderer.StartPlotter(true))
			{
				renderer.PlotLinedefSet(General.Map.Map.Linedefs);
				renderer.PlotVerticesSet(General.Map.Map.Vertices);
				if((highlighted != null) && !highlighted.IsDisposed)
					renderer.PlotSector(highlighted, General.Colors.Highlight);
				renderer.Finish();
			}
			
			
			if(renderer.StartThings(true))
			{
				renderer.Finish();
			}

			renderer.RedrawSurface();
			
			renderer.Present();
		}

		protected void Highlight(Sector s)
		{
			if(renderer.StartPlotter(false))
			{
				if((highlighted != null) && !highlighted.IsDisposed)
					renderer.PlotSector(highlighted);

				highlighted = s;
				
				if((highlighted != null) && !highlighted.IsDisposed)
					renderer.PlotSector(highlighted, General.Colors.Highlight);
				
				renderer.Finish();
			}
			
			
			renderer.Present();
			
			if((highlighted != null) && !highlighted.IsDisposed)
				General.Interface.ShowSectorInfo(highlighted);
			else
				General.Interface.HideInfo();
		}

		public override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);

			Linedef l = General.Map.Map.NearestLinedef(mousemappos);

			float side = l.SideOfLine(mousemappos);
			if(side > 0)
			{
				if(l.Back != null)
				{
					if(l.Back.Sector != highlighted) Highlight(l.Back.Sector);
				}
				else
				{
					if(highlighted != null) Highlight(null);
				}
			}
			else
			{
				if(l.Front != null)
				{
					if(l.Front.Sector != highlighted) Highlight(l.Front.Sector);
				}
				else
				{
					if(highlighted != null) Highlight(null);
				}
			}
		}

		public override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);

			Highlight(null);
		}

		public override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			bool front, back;

			if(General.Actions.CheckActionActive(null, "classicedit"))
			{
				if((highlighted != null) && !highlighted.IsDisposed)
				{
					foreach(Sidedef sd in highlighted.Sidedefs)
					{
						if(sd.Line.Front != null) front = sd.Line.Front.Sector.Selected; else front = false;
						if(sd.Line.Back != null) back = sd.Line.Back.Sector.Selected; else back = false;
						sd.Line.Selected = front | back;
					}
					
					if(renderer.StartPlotter(false))
					{
						renderer.PlotSector(highlighted);
						renderer.Finish();
						renderer.Present();
					}
				}
			}
		}

		public override void OnMouseUp(MouseEventArgs e)
		{
			ICollection<Sector> selected;
			PixelColor c;
			
			base.OnMouseUp(e);
			
			if((highlighted != null) && !highlighted.IsDisposed)
			{
				Sector s = highlighted;
				
				Highlight(null);
				
				Triangulation t = new Triangulation();
				t.OnShowPolygon = ShowPolygon;
				t.OnShowEarClip = ShowEarClip;
				t.Triangulate(s);
				
				if(renderer.StartPlotter(true))
				{
					renderer.PlotLinedefSet(General.Map.Map.Linedefs);
					renderer.PlotVerticesSet(General.Map.Map.Vertices);
					
					for(int i = 0; i < t.Vertices.Count; i += 3)
					{
						if(t.Sidedefs[i + 0] == null) renderer.PlotLine(t.Vertices[i + 0], t.Vertices[i + 1], PixelColor.FromColor(Color.DeepSkyBlue));
						if(t.Sidedefs[i + 1] == null) renderer.PlotLine(t.Vertices[i + 1], t.Vertices[i + 2], PixelColor.FromColor(Color.DeepSkyBlue));
						if(t.Sidedefs[i + 2] == null) renderer.PlotLine(t.Vertices[i + 2], t.Vertices[i + 0], PixelColor.FromColor(Color.DeepSkyBlue));
					}
					
					for(int i = 0; i < t.Vertices.Count; i += 3)
					{
						if(t.Sidedefs[i + 0] != null) renderer.PlotLine(t.Vertices[i + 0], t.Vertices[i + 1], PixelColor.FromColor(Color.Red));
						if(t.Sidedefs[i + 1] != null) renderer.PlotLine(t.Vertices[i + 1], t.Vertices[i + 2], PixelColor.FromColor(Color.Red));
						if(t.Sidedefs[i + 2] != null) renderer.PlotLine(t.Vertices[i + 2], t.Vertices[i + 0], PixelColor.FromColor(Color.Red));
					}
					
					renderer.Finish();
					renderer.Present();
					Thread.Sleep(200);
				}
			}
		}

		private void ShowPoint(Vector2D v, int c)
		{
			for(int a = 0; a < 6; a++)
			{
				OnRedrawDisplay();
				Thread.Sleep(20);
				Application.DoEvents();
				
				if(renderer.StartPlotter(true))
				{
					renderer.PlotLinedefSet(General.Map.Map.Linedefs);
					renderer.PlotVerticesSet(General.Map.Map.Vertices);

					renderer.PlotVertexAt(v, c);

					renderer.Finish();
					renderer.Present();
				}

				Thread.Sleep(60);
			}
		}

		private void ShowLine(Vector2D v1, Vector2D v2, PixelColor c)
		{
			for(int a = 0; a < 3; a++)
			{
				OnRedrawDisplay();
				Thread.Sleep(20);
				Application.DoEvents();
				
				if(renderer.StartPlotter(true))
				{
					renderer.PlotLinedefSet(General.Map.Map.Linedefs);
					renderer.PlotVerticesSet(General.Map.Map.Vertices);

					renderer.PlotLine(v1, v2, c);

					renderer.Finish();
					renderer.Present();
				}

				Thread.Sleep(50);
				Application.DoEvents();
			}
		}

		private void ShowPolygon(LinkedList<EarClipVertex> p)
		{
			LinkedListNode<EarClipVertex> v = p.First;
			LinkedListNode<EarClipVertex> v2 = p.Last;
			
			while(v != null)
			{
				for(int a = 0; a < 1; a++)
				{

					if(renderer.StartPlotter(true))
					{
						renderer.PlotLinedefSet(General.Map.Map.Linedefs);
						renderer.PlotVerticesSet(General.Map.Map.Vertices);

						renderer.PlotLine(v.Value.Position, v2.Value.Position, PixelColor.FromColor(Color.White));

						renderer.Finish();
						renderer.Present();
					}
					
					
					if(renderer.StartPlotter(true))
					{
						renderer.PlotLinedefSet(General.Map.Map.Linedefs);
						renderer.PlotVerticesSet(General.Map.Map.Vertices);
						
						renderer.PlotLine(v.Value.Position, v2.Value.Position, PixelColor.FromColor(Color.Red));
						
						renderer.Finish();
						renderer.Present();
					}

					Application.DoEvents();
				}
				
				v2 = v;
				v = v.Next;
			}
		}

		private void ShowRemaining(LinkedList<EarClipVertex> remains)
		{
			LinkedListNode<EarClipVertex> v;

			for(int a = 0; a < 100; a++)
			{
				OnRedrawDisplay();
				Thread.Sleep(10);
				Application.DoEvents();
				
				if(renderer.StartPlotter(true))
				{
					renderer.PlotLinedefSet(General.Map.Map.Linedefs);
					renderer.PlotVerticesSet(General.Map.Map.Vertices);

					v = remains.First;
					while(v != null)
					{
						if(v.Next != null) renderer.PlotLine(v.Value.Position, v.Next.Value.Position, PixelColor.FromColor(Color.Yellow));
						v = v.Next;
					}

					renderer.PlotLine(remains.Last.Value.Position, remains.First.Value.Position, PixelColor.FromColor(Color.Yellow));

					renderer.Finish();
					renderer.Present();
				}

				Thread.Sleep(60);
			}
		}

		private void ShowEarClip(EarClipVertex[] found, LinkedList<EarClipVertex> remains)
		{
			EarClipVertex prev, first;
			
			for(int a = 0; a < 2; a++)
			{
				if(renderer.StartPlotter(true))
				{
					renderer.PlotLinedefSet(General.Map.Map.Linedefs);
					renderer.PlotVerticesSet(General.Map.Map.Vertices);

					prev = null; first = null;
					foreach(EarClipVertex v in remains)
					{
						if(prev != null) renderer.PlotLine(v.Position, prev.Position, PixelColor.FromColor(Color.Yellow));
						if(prev == null) first = v;
						prev = v;
						
						if(v.IsReflex)
							renderer.PlotVertexAt(v.Position, ColorCollection.SELECTION);
						else
							renderer.PlotVertexAt(v.Position, ColorCollection.VERTICES);
					}
					if(first != null) renderer.PlotLine(first.Position, prev.Position, PixelColor.FromColor(Color.Yellow));

					if(found != null)
					{
						renderer.PlotLine(found[0].Position, found[1].Position, PixelColor.FromColor(Color.BlueViolet));
						renderer.PlotLine(found[1].Position, found[2].Position, PixelColor.FromColor(Color.BlueViolet));
						renderer.PlotLine(found[2].Position, found[0].Position, PixelColor.FromColor(Color.BlueViolet));
						renderer.PlotVertexAt(found[1].Position, ColorCollection.INDICATION);
					}
					
					renderer.Finish();
					renderer.Present();
				}
				Thread.Sleep(10);
				Application.DoEvents();

				if(renderer.StartPlotter(true))
				{
					renderer.PlotLinedefSet(General.Map.Map.Linedefs);
					renderer.PlotVerticesSet(General.Map.Map.Vertices);

					prev = null; first = null;
					foreach(EarClipVertex v in remains)
					{
						if(prev != null) renderer.PlotLine(v.Position, prev.Position, PixelColor.FromColor(Color.Yellow));
						if(prev == null) first = v;
						prev = v;

						if(v.IsReflex)
							renderer.PlotVertexAt(v.Position, ColorCollection.SELECTION);
						else
							renderer.PlotVertexAt(v.Position, ColorCollection.VERTICES);
					}
					if(first != null) renderer.PlotLine(first.Position, prev.Position, PixelColor.FromColor(Color.Yellow));

					renderer.Finish();
					renderer.Present();
				}
			}
		}
		
		#endregion
	}

	#endif
}
