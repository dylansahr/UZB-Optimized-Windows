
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
using System.Windows.Forms;
using System.Linq;
using CodeImp.DoomBuilder.Windows;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Types;
using CodeImp.DoomBuilder.Geometry;
using System.Drawing;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.Actions;

#endregion

namespace CodeImp.DoomBuilder.ThreeDFloorMode
{
	enum SlopeDrawingMode { Floor, Ceiling, FloorAndCeiling };

	[EditMode(DisplayName = "Draw Slopes Mode",
			  SwitchAction = "drawslopesmode",
			  ButtonImage = "DrawSlopeModeIcon.png",
			  ButtonOrder = int.MinValue + 501,
			  ButtonGroup = "000_editing",
			  AllowCopyPaste = false,
			  SupportedMapFormats = new[] { "UniversalMapSetIO" },
			  RequiredMapFeatures = new[] { "PlaneEquationSupport" },
			  Volatile = true,
			  UseByDefault = false,
			  Optional = true,
			  IsDeprecated = true,
			  DeprecationMessage = "Please use the visual sloping functionality instead.")]
	public class DrawSlopesMode : ClassicMode
	{
		#region ================== Constants

		private const float LINE_THICKNESS = 0.8f;

		#endregion

		#region ================== Variables

		private List<DrawnVertex> points;

		private float lastoffsetx;
		private float lastoffsety;
		private float lastscale;

		private bool snaptogrid;
		private bool snaptonearest;

		private FlatVertex[] overlayGeometry;
		private List<TextLabel> labels;

		private static SlopeDrawingMode slopedrawingmode = SlopeDrawingMode.Floor;

		#endregion

		#region ================== Properties

		public override string EditModeButtonName { get { return General.Editing.PreviousStableMode.Name; } }

		#endregion

		#region ================== Constructor / Disposer

		public DrawSlopesMode()
		{
			points = new List<DrawnVertex>();


			GC.SuppressFinalize(this);
		}

		public override void Dispose()
		{
			if (!isdisposed)
			{
				if (labels != null)
					foreach (TextLabel l in labels)
						l.Dispose();

				base.Dispose();
			}
		}

		#endregion

		#region ================== Methods

		protected bool CheckViewChanged()
		{
			bool viewchanged = false;

			if (renderer.OffsetX != lastoffsetx) viewchanged = true;
			if (renderer.OffsetY != lastoffsety) viewchanged = true;
			if (renderer.Scale != lastscale) viewchanged = true;

			lastoffsetx = renderer.OffsetX;
			lastoffsety = renderer.OffsetY;
			lastscale = renderer.Scale;

			return viewchanged;
		}


		private void SetupLabels()
		{
			labels = new List<TextLabel>();
			PixelColor white = new PixelColor(255, 255, 255, 255);

			foreach (SlopeVertexGroup svg in BuilderPlug.Me.SlopeVertexGroups)
			{
				for (int i = 0; i < svg.Vertices.Count; i++)
				{
					if (BuilderPlug.Me.SlopeVertexLabelDisplayOption == LabelDisplayOption.Always || General.Interface.AltState == true)
					{
						SlopeVertex sv = svg.Vertices[i];
						double scale = 1 / renderer.Scale;
						double x = sv.Pos.x;
						double y = sv.Pos.y - 14 * scale;
						string value = String.Format("Z: {0}", sv.Z);
						bool showlabel = true;

						foreach (TextLabel l in labels)
						{
							if (l.Location.x == x && l.Location.y == y) {
								if (l.Text == value) {
									showlabel = false;
								} else {
									y -= l.TextSize.Height * scale;
								}
							}
						}

						if (showlabel)
						{
							TextLabel label = new TextLabel();
							label.TransformCoords = true;
							label.Location = new Vector2D(x, y);
							label.AlignX = TextAlignmentX.Center;
							label.AlignY = TextAlignmentY.Middle;
							label.BackColor = General.Colors.Background.WithAlpha(128);
							label.Text = value;
							label.Color = white;

							labels.Add(label);
						}
					}
				}
			}
		}

		private void Update()
		{
			PixelColor stitchcolor = General.Colors.Highlight;
			PixelColor losecolor = General.Colors.Selection;
			PixelColor color;

			snaptogrid = General.Interface.ShiftState ^ General.Interface.SnapToGrid;
			snaptonearest = General.Interface.CtrlState ^ General.Interface.AutoMerge;

			DrawnVertex lastp = new DrawnVertex();
			DrawnVertex curp = GetCurrentPosition();
			float vsize = ((float)renderer.VertexSize + 1.0f) / renderer.Scale;
			float vsizeborder = ((float)renderer.VertexSize + 3.0f) / renderer.Scale;

			SetupLabels();

			if (renderer.StartOverlay(true))
			{
				float size = 9 / renderer.Scale;

				if (BuilderPlug.Me.UseHighlight)
				{
					renderer.RenderHighlight(overlayGeometry, General.Colors.Selection.WithAlpha(64).ToInt());
				}

				List<SlopeVertex> vertices = new List<SlopeVertex>();

				foreach (SlopeVertexGroup svg in BuilderPlug.Me.SlopeVertexGroups)
				{
					for (int i = 0; i < svg.Vertices.Count; i++)
					{
						vertices.Add(svg.Vertices[i]);

						if (i < svg.Vertices.Count - 1)
							renderer.RenderLine(svg.Vertices[0].Pos, svg.Vertices[i + 1].Pos, 1, new PixelColor(255, 255, 255, 255), true);
					}
				}

				foreach (SlopeVertex sv in vertices.OrderBy(o => o.Selected))
				{
					PixelColor c = General.Colors.Indication;
					Vector3D v = sv.Pos;

					renderer.RenderRectangleFilled(new RectangleF((float)(v.x - size / 2), (float)(v.y - size / 2), size, size), General.Colors.Background, true);
					renderer.RenderRectangle(new RectangleF((float)(v.x - size / 2), (float)(v.y - size / 2), size, size), 2, c, true);
				}


				if (points.Count > 0)
				{
					lastp = points[0];
					for (int i = 1; i < points.Count; i++)
					{
						if (lastp.stitchline && points[i].stitchline) color = stitchcolor;
						else color = losecolor;

						renderer.RenderLine(points[0].pos, points[i].pos, LINE_THICKNESS, color, true);
						lastp = points[i];
					}

					if (lastp.stitchline && snaptonearest) color = stitchcolor;
					else color = losecolor;

					renderer.RenderLine(points[0].pos, curp.pos, LINE_THICKNESS, color, true);

					for (int i = 0; i < points.Count; i++)
					{
						if (points[i].stitch) color = stitchcolor;
						else color = losecolor;

						renderer.RenderRectangleFilled(new RectangleF((float)(points[i].pos.x - size / 2), (float)(points[i].pos.y - size / 2), size, size), General.Colors.Background, true);
						renderer.RenderRectangle(new RectangleF((float)(points[i].pos.x - size / 2), (float)(points[i].pos.y - size / 2), size, size), 2, General.Colors.Indication, true);
					}
				}

				foreach (TextLabel l in labels)
					renderer.RenderText(l);

				if (snaptonearest) color = stitchcolor;
				else color = losecolor;


				renderer.RenderRectangleFilled(new RectangleF((float)(curp.pos.x - size / 2), (float)(curp.pos.y - size / 2), size, size), General.Colors.Background, true);
				renderer.RenderRectangle(new RectangleF((float)(curp.pos.x - size / 2), (float)(curp.pos.y - size / 2), size, size), 2, General.Colors.Indication, true);

				renderer.Finish();
			}

			renderer.Present();
		}

		private void updateOverlaySurfaces()
		{
			ICollection<Sector> orderedselection = General.Map.Map.GetSelectedSectors(true);
			List<FlatVertex> vertsList = new List<FlatVertex>();

			foreach (Sector s in orderedselection) vertsList.AddRange(s.FlatVertices);
			overlayGeometry = vertsList.ToArray();
		}

		public static DrawnVertex GetCurrentPosition(Vector2D mousemappos, bool snaptonearest, bool snaptogrid, IRenderer2D renderer, List<DrawnVertex> points)
		{
			DrawnVertex p = new DrawnVertex();
			Vector2D vm = mousemappos;
			float vrange = BuilderPlug.Me.StitchRange / renderer.Scale;

			if (snaptonearest)
			{
				foreach (DrawnVertex v in points)
				{
					if (Vector2D.DistanceSq(mousemappos, v.pos) < (vrange * vrange))
					{
						p.pos = v.pos;
						p.stitch = true;
						p.stitchline = true;
						return p;
					}
				}

				Vertex nv = General.Map.Map.NearestVertexSquareRange(mousemappos, vrange);
				if (nv != null)
				{
					p.pos = nv.Position;
					p.stitch = true;
					p.stitchline = true;
					return p;
				}

				Linedef nl = General.Map.Map.NearestLinedefRange(mousemappos, BuilderPlug.Me.StitchRange / renderer.Scale);
				if (nl != null)
				{
					if (snaptogrid)
					{
						List<Vector2D> coords = nl.GetGridIntersections();

						bool found = false;
						double found_distance = float.MaxValue;
						Vector2D found_coord = new Vector2D();
						foreach (Vector2D v in coords)
						{
							Vector2D delta = mousemappos - v;
							if (delta.GetLengthSq() < found_distance)
							{
								found_distance = delta.GetLengthSq();
								found_coord = v;
								found = true;
							}
						}

						if (found)
						{
							p.pos = found_coord;
							p.stitch = true;
							p.stitchline = true;
							return p;
						}
					}
					else
					{
						p.pos = nl.NearestOnLine(mousemappos);
						p.stitch = true;
						p.stitchline = true;
						return p;
					}
				}
			}
			else
			{
				if (points.Count > 0)
				{
					if (Vector2D.DistanceSq(mousemappos, points[0].pos) < (vrange * vrange))
					{
						p.pos = points[0].pos;
						p.stitch = true;
						p.stitchline = false;
						return p;
					}
				}
			}

			if (points.Count > 0 &&
				(mousemappos.x < General.Map.Config.LeftBoundary || mousemappos.x > General.Map.Config.RightBoundary ||
				mousemappos.y > General.Map.Config.TopBoundary || mousemappos.y < General.Map.Config.BottomBoundary))
			{
				Line2D dline = new Line2D(mousemappos, points[points.Count - 1].pos);
				bool foundintersection = false;
				double u = 0.0f;
				List<Line2D> blines = new List<Line2D>();

				blines.Add(new Line2D(General.Map.Config.LeftBoundary, General.Map.Config.BottomBoundary, General.Map.Config.LeftBoundary, General.Map.Config.TopBoundary));
				blines.Add(new Line2D(General.Map.Config.LeftBoundary, General.Map.Config.TopBoundary, General.Map.Config.RightBoundary, General.Map.Config.TopBoundary));
				blines.Add(new Line2D(General.Map.Config.RightBoundary, General.Map.Config.TopBoundary, General.Map.Config.RightBoundary, General.Map.Config.BottomBoundary));
				blines.Add(new Line2D(General.Map.Config.RightBoundary, General.Map.Config.BottomBoundary, General.Map.Config.LeftBoundary, General.Map.Config.BottomBoundary));

				for (int i = 0; i < blines.Count; i++)
				{
					if (!foundintersection)
					{
						if (blines[i].GetSideOfLine(points[points.Count - 1].pos) != 0.0f)
						{
							foundintersection = blines[i].GetIntersection(dline, out u);
						}
					}
				}

				if (!foundintersection)
					vm = points[points.Count - 1].pos;
				else
					vm = dline.GetCoordinatesAt(u);

			}


			if (snaptogrid)
			{
				p.pos = General.Map.Grid.SnappedToGrid(vm);

				if (p.pos.x > General.Map.Config.RightBoundary) p.pos.x = General.Map.Config.RightBoundary;
				if (p.pos.y < General.Map.Config.BottomBoundary) p.pos.y = General.Map.Config.BottomBoundary;
				p.stitch = snaptonearest;
				p.stitchline = snaptonearest;
				return p;
			}
			else
			{
				p.pos = vm;
				p.stitch = snaptonearest;
				p.stitchline = snaptonearest;
				return p;
			}
		}

		private DrawnVertex GetCurrentPosition()
		{
			return GetCurrentPosition(mousemappos, snaptonearest, snaptogrid, renderer, points);
		}

		public bool DrawPointAt(DrawnVertex p)
		{
			return DrawPointAt(p.pos, p.stitch, p.stitchline);
		}

		public bool DrawPointAt(Vector2D pos, bool stitch, bool stitchline)
		{
			if (pos.x < General.Map.Config.LeftBoundary || pos.x > General.Map.Config.RightBoundary ||
				pos.y > General.Map.Config.TopBoundary || pos.y < General.Map.Config.BottomBoundary)
				return false;

			DrawnVertex newpoint = new DrawnVertex();
			newpoint.pos = pos;
			newpoint.stitch = stitch;
			newpoint.stitchline = stitchline;
			points.Add(newpoint);
			updateOverlaySurfaces();
			Update();

			if (points.Count == 3)
				FinishDraw();

			return true;
		}

		private bool IsControlSector(Sector s)
		{
			foreach (Sidedef sd in s.Sidedefs)
			{
				if (sd.Line.Action >= 100 && sd.Line.Action < 300)
					return true;
			}
			return false;
		}

		#endregion

		#region ================== Events

		public override void OnHelp()
		{
			General.ShowHelp("gzdb/features/classic_modes/mode_slopes.html");
		}

		public override void OnEngage()
		{
			base.OnEngage();

			if (BuilderPlug.Me.SlopeDataSector == null || BuilderPlug.Me.SlopeDataSector.IsDisposed)
			{
				General.Map.UndoRedo.CreateUndo("Set up slope data sector");

				SlopeDataSectorDialog sdsd = new SlopeDataSectorDialog();
				DialogResult dr = sdsd.ShowDialog();

				if (dr == DialogResult.Cancel)
				{
					General.Map.UndoRedo.WithdrawUndo();
					General.Editing.CancelMode();
					return;
				}

				if (dr == DialogResult.OK)
				{
					BuilderPlug.Me.SlopeDataSector = General.Map.Map.GetMarkedSectors(true)[0];
					BuilderPlug.Me.StoreSlopeVertexGroupsInSector();
				}
			}
			else
			{
				BuilderPlug.Me.LoadSlopeVertexGroupsFromSector();
			}

			EnableAutoPanning();
			renderer.SetPresentation(Presentation.Standard);

			General.Map.Map.ConvertSelection(SelectionType.Sectors);

			General.Interface.AddButton(BuilderPlug.Me.MenusForm.FloorSlope);
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.CeilingSlope);
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.FloorAndCeilingSlope);

			BuilderPlug.Me.MenusForm.FloorSlope.Checked = false;
			BuilderPlug.Me.MenusForm.CeilingSlope.Checked = false;
			BuilderPlug.Me.MenusForm.FloorAndCeilingSlope.Checked = false;

			if (slopedrawingmode == SlopeDrawingMode.Floor)
				BuilderPlug.Me.MenusForm.FloorSlope.Checked = true;
			else if (slopedrawingmode == SlopeDrawingMode.Ceiling)
				BuilderPlug.Me.MenusForm.CeilingSlope.Checked = true;
			else
				BuilderPlug.Me.MenusForm.FloorAndCeilingSlope.Checked = true;

			SetupLabels();
			updateOverlaySurfaces();
			Update();

			General.Interface.SetCursor(Cursors.Cross);
		}

		public override void OnDisengage()
		{
			base.OnDisengage();

			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.FloorSlope);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.CeilingSlope);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.FloorAndCeilingSlope);

			DisableAutoPanning();
		}

		public override void OnCancel()
		{
			base.OnCancel();

			General.Editing.ChangeMode(General.Editing.PreviousStableMode.Name);
		}

		public override void OnAccept()
		{
			Cursor.Current = Cursors.AppStarting;

			General.Settings.FindDefaultDrawSettings();

			if (points.Count > 1)
			{
				General.Map.UndoRedo.CreateUndo("Draw slope");

				List<SlopeVertex> sv_floor = new List<SlopeVertex>();
				List<SlopeVertex> sv_ceiling = new List<SlopeVertex>();

				List<Sector> selected = (List<Sector>)General.Map.Map.GetSelectedSectors(true);
				if (selected.Count == 1 && IsControlSector(selected[0]))
				{
					float zf = selected[0].FloorHeight;
					float zc = selected[0].CeilHeight;
					for (int i = 0; i < points.Count; i++)
					{
						sv_floor.Add(new SlopeVertex(points[i].pos, zf));
						sv_ceiling.Add(new SlopeVertex(points[i].pos, zc));
					}
				} else {
					for (int i = 0; i < points.Count; i++)
					{
						float zf = 0;
						float zc = 0;
						Sector s = General.Map.Map.GetSectorByCoordinates(points[i].pos);

						if (s != null)
						{
							foreach (Sidedef sd in s.Sidedefs)
							{
								if (sd.Line.Line.GetSideOfLine(points[i].pos) == 0)
								{
									if (sd.Line.Back != null && !selected.Contains(sd.Line.Back.Sector))
									{
										zf = sd.Line.Back.Sector.FloorHeight;
										zc = sd.Line.Back.Sector.CeilHeight;
									}
									else
									{
										zf = sd.Line.Front.Sector.FloorHeight;
										zc = sd.Line.Front.Sector.CeilHeight;
									}
								}
							}
						}

						sv_floor.Add(new SlopeVertex(points[i].pos, zf));
						sv_ceiling.Add(new SlopeVertex(points[i].pos, zc));
					}
				}

				if (slopedrawingmode == SlopeDrawingMode.Floor || slopedrawingmode == SlopeDrawingMode.FloorAndCeiling)
				{
					int id = -1;
					SlopeVertexGroup svg = BuilderPlug.Me.AddSlopeVertexGroup(sv_floor, out id);

					svg.Sectors.Clear();

					foreach (Sector s in selected)
					{
						s.Fields.BeforeFieldsChange();

						if (s.Fields.ContainsKey("user_floorplane_id"))
							s.Fields.Remove("user_floorplane_id");

						s.Fields.Add("user_floorplane_id", new UniValue(UniversalType.Integer, id));


						svg.AddSector(s, PlaneType.Floor);
					}
				}

				if (slopedrawingmode == SlopeDrawingMode.Ceiling || slopedrawingmode == SlopeDrawingMode.FloorAndCeiling)
				{
					int id = -1;
					SlopeVertexGroup svg = BuilderPlug.Me.AddSlopeVertexGroup(sv_ceiling, out id);

					svg.Sectors.Clear();

					foreach (Sector s in selected)
					{
						s.Fields.BeforeFieldsChange();

						if (s.Fields.ContainsKey("user_ceilingplane_id"))
							s.Fields.Remove("user_ceilingplane_id");

						s.Fields.Add("user_ceilingplane_id", new UniValue(UniversalType.Integer, id));

						svg.AddSector(s, PlaneType.Ceiling);
					}
				}

				BuilderPlug.Me.StoreSlopeVertexGroupsInSector();


				General.Map.Map.ClearAllSelected();

				General.Map.Map.Update();

				General.Map.IsChanged = true;
			}

			Cursor.Current = Cursors.Default;

			General.Editing.ChangeMode(General.Editing.PreviousStableMode.Name);
		}

		public override void OnRedrawDisplay()
		{
			renderer.RedrawSurface();

			if (renderer.StartPlotter(true))
			{
				renderer.PlotLinedefSet(General.Map.Map.Linedefs);
				renderer.PlotVerticesSet(General.Map.Map.Vertices);
				renderer.Finish();
			}

			if (renderer.StartThings(true))
			{
				renderer.RenderThingSet(General.Map.Map.Things, 1.0f);
				renderer.RenderSRB2Extras();
				renderer.Finish();
			}

			updateOverlaySurfaces();
			Update();
		}

		public override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			updateOverlaySurfaces();
			Update();
		}

		public override void OnKeyUp(KeyEventArgs e)
		{
			base.OnKeyUp(e);
			if ((snaptogrid != (General.Interface.ShiftState ^ General.Interface.SnapToGrid)) ||
			   (snaptonearest != (General.Interface.CtrlState ^ General.Interface.AutoMerge))) Update();
		}

		public override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if ((snaptogrid != (General.Interface.ShiftState ^ General.Interface.SnapToGrid)) ||
			   (snaptonearest != (General.Interface.CtrlState ^ General.Interface.AutoMerge))) Update();
		}

		#endregion

		#region ================== Actions

		[BeginAction("drawfloorslope")]
		public void DrawFloorSlope()
		{
			slopedrawingmode = SlopeDrawingMode.Floor;

			BuilderPlug.Me.MenusForm.CeilingSlope.Checked = false;
			BuilderPlug.Me.MenusForm.FloorSlope.Checked = true;
			BuilderPlug.Me.MenusForm.FloorAndCeilingSlope.Checked = false;

			General.Interface.DisplayStatus(StatusType.Info, "Applying drawn slope to floor");
		}

		[BeginAction("drawceilingslope")]
		public void DrawCeilingSlope()
		{
			slopedrawingmode = SlopeDrawingMode.Ceiling;

			BuilderPlug.Me.MenusForm.CeilingSlope.Checked = true;
			BuilderPlug.Me.MenusForm.FloorSlope.Checked = false;
			BuilderPlug.Me.MenusForm.FloorAndCeilingSlope.Checked = false;

			General.Interface.DisplayStatus(StatusType.Info, "Applying drawn slope to ceiling");
		}

		[BeginAction("drawfloorandceilingslope")]
		public void DrawFloorAndCeilingSlope()
		{
			slopedrawingmode = SlopeDrawingMode.FloorAndCeiling;

			BuilderPlug.Me.MenusForm.CeilingSlope.Checked = false;
			BuilderPlug.Me.MenusForm.FloorSlope.Checked = false;
			BuilderPlug.Me.MenusForm.FloorAndCeilingSlope.Checked = true;

			General.Interface.DisplayStatus(StatusType.Info, "Applying drawn slope to floor and ceiling");
		}

		[BeginAction("drawslopepoint")]
		public void DrawPoint()
		{
			if (General.Interface.MouseInDisplay)
			{
				DrawnVertex newpoint = GetCurrentPosition();

				if (!DrawPointAt(newpoint)) General.Interface.DisplayStatus(StatusType.Warning, "Failed to draw point: outside of map boundaries.");
			}
		}

		public void RemovePoint()
		{
			if (points.Count > 0) points.RemoveAt(points.Count - 1);

			updateOverlaySurfaces();
			Update();
		}

		[BeginAction("finishslopedraw")]
		public void FinishDraw()
		{
			General.Editing.AcceptMode();
		}

		#endregion
	}
}
