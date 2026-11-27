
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
using System.Linq;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Editing;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	[EditMode(DisplayName = "Make Sectors Mode",
			  SwitchAction = "makesectormode",
			  ButtonImage = "NewSector2.png",
			  ButtonOrder = int.MinValue + 302,
			  ButtonGroup = "000_editing",
			  UseByDefault = true)]

	public class MakeSectorMode : BaseClassicMode
	{
		#region ================== Constants

		private const float FLASH_DURATION = 300.0f;

		#endregion

		#region ================== Variables

		private LinedefSide editside;
		private LinedefSide nearestside;
		private List<LinedefSide> allsides;
		private long traceversion = -1;
		private Dictionary<Vertex, Vertex> coincidentcorners;
		private readonly Dictionary<Vertex, Vertex> cornersToJoin = new Dictionary<Vertex, Vertex>();
		private List<Linedef> alllines;
		
		private FlatVertex[] flashpolygon;
		private float flashintensity;
		private long flashstarttime;
		
		new private bool editpressed;

		private Dictionary<Sector, Sector> associates;

		#endregion

		#region ================== Properties

		#endregion

		#region ================== Constructor / Disposer

		public MakeSectorMode()
		{
		}

		public override void Dispose()
		{
			if(!isdisposed)
			{
				nearestside = null;
				allsides = null;
				
				base.Dispose();
			}
		}

		#endregion

		#region ================== Methods

		private void DrawGeometry()
		{
			associates = new Dictionary<Sector, Sector>();
			
			if(renderer.StartPlotter(true))
			{
				renderer.PlotLinedefSet(General.Map.Map.Linedefs);
				
				if(allsides != null)
				{
					foreach(LinedefSide sd in allsides)
					{
						if(sd.Front)
						{
							if(sd.Line.Front != null)
							{
								if(!associates.ContainsKey(sd.Line.Front.Sector))
								{
									renderer.PlotSector(sd.Line.Front.Sector, General.Colors.Indication);
									associates[sd.Line.Front.Sector] = sd.Line.Front.Sector;
								}
							}
						}
						else
						{
							if(sd.Line.Back != null)
							{
								if(!associates.ContainsKey(sd.Line.Back.Sector))
								{
									renderer.PlotSector(sd.Line.Back.Sector, General.Colors.Indication);
									associates[sd.Line.Back.Sector] = sd.Line.Back.Sector;
								}
							}
						}
					}
				}
				
				if(alllines != null)
				{
					foreach(Linedef l in alllines) renderer.PlotLinedef(l, General.Colors.Highlight);
				}

				renderer.PlotVerticesSet(General.Map.Map.Vertices);
				renderer.Finish();
			}
		}

		private void DrawOverlay()
		{
			if(renderer.StartOverlay(true))
			{
				if((flashpolygon != null) && (flashintensity > 0.0f))
				{
					renderer.RenderGeometry(flashpolygon, null, true);
				} 
				else if(General.Settings.UseHighlight)
				{
					int color = General.Colors.Indication.WithAlpha(64).ToInt();
					foreach(Sector s in associates.Keys)
					{
						renderer.RenderHighlight(s.FlatVertices, color);
					}
				}

				renderer.Finish();
			}
		}

		private void Highlight(bool buttonspressed, bool redraw = true)
		{
			long currentversion = General.Map.ChangeVersion;
			if(traceversion != currentversion)
			{
				ClearSectorTrace();
				traceversion = currentversion;
			}

			if(mouseinside)
			{
				Linedef nl = General.Map.Map.NearestLinedef(mousemappos);
				if(nl != null)
				{
					bool front = (nl.SideOfLine(mousemappos) <= 0.0f);
					LinedefSide newnearest = new LinedefSide(nl, front);
					if(newnearest != nearestside)
					{
						if(!buttonspressed || (editside == newnearest))
						{
							nearestside = newnearest;
							if(coincidentcorners == null) coincidentcorners = FindCoincidentCorners();
							allsides = Tools.FindPotentialSectorAt(nl, front, coincidentcorners, cornersToJoin);
							if(allsides != null)
							{
								alllines = new List<Linedef>(allsides.Count);
								foreach(LinedefSide sd in allsides) alllines.Add(sd.Line);
							}
							else
							{
								alllines = null;
							}
						}
						else
						{
							nearestside = null;
							allsides = null;
							alllines = null;
						}

						if(redraw)
						{
							DrawGeometry();
							DrawOverlay();
							renderer.Present();
						}
					}
				}
			}
			else
			{
				nearestside = null;
				allsides = null;
				alllines = null;

				if(redraw)
				{
					DrawGeometry();
					renderer.Present();
				}
			}
		}

		private void ClearSectorTrace()
		{
			editside = null;
			nearestside = null;
			allsides = null;
			alllines = null;
			traceversion = -1;
			coincidentcorners = null;
			cornersToJoin.Clear();
		}

		private static Dictionary<Vertex, Vertex> FindCoincidentCorners()
		{
			Dictionary<Vertex, Vertex> corners = new Dictionary<Vertex, Vertex>();
			var positions = General.Map.Map.Vertices.Where(v => v.Linedefs.Count > 0)
				.GroupBy(v => (v.Position.x, v.Position.y));

			foreach(var matches in positions)
			{
				if(matches.Count() != 2) continue;
				Vertex a = matches.First();
				Vertex b = matches.Last();
				if(a.Fields.Count != 0 || b.Fields.Count != 0 || !a.ZFloor.Equals(b.ZFloor)
					|| !a.ZCeiling.Equals(b.ZCeiling)) continue;

				int aEdges = a.Linedefs.Count(l => l.Start.Position != l.End.Position);
				int bEdges = b.Linedefs.Count(l => l.Start.Position != l.End.Position);
				int connectors = a.Linedefs.Count - aEdges;
				if(aEdges == 0 || bEdges == 0 || (aEdges != 1 && bEdges != 1) || connectors > 1
					|| b.Linedefs.Count - bEdges != connectors) continue;
				if(connectors == 1 && !a.Linedefs.Any(l => l.Start == b || l.End == b)) continue;

				corners.Add(a, b);
				corners.Add(b, a);
			}
			return corners;
		}

		private Sector MakeSector()
		{
			General.Interface.SetCursor(Cursors.WaitCursor);
			General.Settings.FindDefaultDrawSettings();
			General.Map.UndoRedo.CreateUndo("Make Sector");
			
			General.Map.Map.ClearAllMarks(true);
			foreach(LinedefSide ls in allsides) ls.Line.Marked = false;
			List<Linedef> oldlines = General.Map.Map.GetMarkedLinedefs(true);
			
			Sector s = Tools.MakeSector(allsides, oldlines, false);
			if(s != null)
			{
				foreach(KeyValuePair<Vertex, Vertex> corner in cornersToJoin)
					corner.Key.Join(corner.Value);
				ClearSectorTrace();

				foreach(Sidedef sd in s.Sidedefs)
				{
					if((sd.Line.Front == null) && (sd.Line.Back != null))
					{
						sd.Line.FlipVertices();
						sd.Line.FlipSidedefs();
					}
				}

				General.Map.Data.UpdateUsedTextures();
				General.Interface.SetCursor(Cursors.Default);
				return s;
			}
			else
			{
				General.Map.UndoRedo.WithdrawUndo();
				return null;
			}
		}
		
		#endregion
		
		#region ================== Events

		public override void OnHelp()
		{
			General.ShowHelp("e_makesectors.html");
		}

		public override void OnMapSetChangeBegin()
		{
			ClearSectorTrace();
			base.OnMapSetChangeBegin();
		}

		public override void OnScriptRunEnd()
		{
			ClearSectorTrace();
			base.OnScriptRunEnd();
		}

		public override void OnCancel()
		{
			base.OnCancel();
			
			General.Editing.ChangeMode(new SectorsMode());
		}

		public override void OnEngage()
		{
			base.OnEngage();

			CustomPresentation p = new CustomPresentation();
			p.AddLayer(new PresentLayer(RendererLayer.Background, BlendingMode.Mask, General.Settings.BackgroundAlpha));
			p.AddLayer(new PresentLayer(RendererLayer.Surface, BlendingMode.Mask));
			p.AddLayer(new PresentLayer(RendererLayer.Grid, BlendingMode.Mask));
			p.AddLayer(new PresentLayer(RendererLayer.Overlay, BlendingMode.Alpha, 1f, true));
			p.AddLayer(new PresentLayer(RendererLayer.Things, BlendingMode.Alpha, General.Settings.InactiveThingsAlpha, false));
			p.AddLayer(new PresentLayer(RendererLayer.Geometry, BlendingMode.Alpha, 1f, true));
			renderer.SetPresentation(p);
			General.Map.Map.SelectionType = SelectionType.All;
		}

		public override void OnDisengage()
		{
			base.OnDisengage();

			if(General.Editing.NewMode is VerticesMode || General.Editing.NewMode is LinedefsMode)
			{
				General.Map.Map.ClearSelectedSectors();
			}

			General.Interface.HideInfo();

			General.Interface.DisableProcessing();
		}

		public override void OnRedrawDisplay()
		{
			if(traceversion != General.Map.ChangeVersion) Highlight(false, false);
			renderer.RedrawSurface();
			
			DrawGeometry();

			if(renderer.StartThings(true))
			{
				renderer.RenderThingSet(General.Map.ThingsFilter.HiddenThings, General.Settings.HiddenThingsAlpha);
				renderer.RenderThingSet(General.Map.ThingsFilter.VisibleThings, General.Settings.ActiveThingsAlpha);
				renderer.RenderSRB2Extras();
				renderer.Finish();
			}

			DrawOverlay();
			renderer.Present();
		}

		protected override void OnSelectBegin()
		{
			Highlight(false);
			selectpressed = true;
			editside = nearestside;
			base.OnEditBegin();
		}
		
		protected override void OnSelectEnd()
		{
			if(selectpressed && (editside == nearestside) && (nearestside != null))
			{
				if(allsides != null)
				{
					Sector s = MakeSector();
					if(s != null)
					{
						General.Map.IsChanged = true;
						General.Map.Map.Update();
						General.Interface.RedrawDisplay();
						flashpolygon = new FlatVertex[s.FlatVertices.Length];
						s.FlatVertices.CopyTo(flashpolygon, 0);
						flashintensity = 1.0f;
						flashstarttime = Clock.CurrentTime;
						General.Interface.EnableProcessing();
					}
					
					DrawGeometry();
					DrawOverlay();
					renderer.Present();
				}
			}

			base.OnSelectEnd();
		}
		
		protected override void OnEditBegin()
		{
			Highlight(false);
			editpressed = true;
			editside = nearestside;
			base.OnEditBegin();
		}

		protected override void OnEditEnd()
		{
			if(editpressed && !EditReleaseInterrupted && (editside == nearestside) && (nearestside != null))
			{
				if(allsides != null)
				{
					Sector s = MakeSector();
					if(s != null)
					{
						General.Map.Map.Update();

						List<Sector> secs = new List<Sector>(); secs.Add(s);
						if(General.Interface.ShowEditSectors(secs) == DialogResult.OK)
						{
							General.Map.IsChanged = true;
							General.Map.Map.Update();
							flashpolygon = new FlatVertex[s.FlatVertices.Length];
							s.FlatVertices.CopyTo(flashpolygon, 0);
							flashintensity = 1.0f;
							flashstarttime = Clock.CurrentTime;
							General.Interface.EnableProcessing();
						}
						else
						{
							General.Map.UndoRedo.WithdrawUndo();
						}
					}
					
					DrawGeometry();
					DrawOverlay();
					renderer.Present();
				}
			}
			
			editpressed = false;
			base.OnEditEnd();
		}

		public override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if(panning) return;

			Highlight(e.Button != MouseButtons.None);
		}

		public override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);

			Highlight(false);
		}
		
		public override void OnUndoEnd()
		{
			ClearSectorTrace();
			base.OnUndoEnd();
		}

		public override void OnRedoEnd()
		{
			ClearSectorTrace();
			base.OnRedoEnd();
		}

		public override void OnProcess(long deltatime)
		{
			base.OnProcess(deltatime);

			if(flashpolygon != null)
			{
				flashintensity = 1f - ((Clock.CurrentTime - flashstarttime) / FLASH_DURATION);
				if(flashintensity > 0.0f)
				{
					PixelColor pc = new PixelColor((byte)(flashintensity * 255.0f), 255, 255, 255);
					int intcolor = pc.ToInt();
					for(int i = 0; i < flashpolygon.Length; i++) flashpolygon[i].c = intcolor;
				}
				else
				{
					flashpolygon = null;
					flashintensity = 0.0f;
					General.Interface.DisableProcessing();
				}

				DrawOverlay();
				renderer.Present();
			}
		}
		
		#endregion
	}
}