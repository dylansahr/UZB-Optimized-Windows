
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
using System.Drawing;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Actions;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Types;
using CodeImp.DoomBuilder.Windows;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	public abstract class FlatAlignMode : BaseClassicMode
	{
		#region ================== Enums and Structs

		private enum ModifyMode
		{
			None,
			Dragging,
			Resizing,
			Rotating
		}

		private enum Grip
		{
			None,
			Main,
			SizeV,
			SizeH,
			RotateRT,
			RotateLB
		}

		protected struct SectorInfo
		{
			public double rotation;
			public Vector2D scale;
			public Vector2D offset;
		}

		#endregion

		#region ================== Constants

		private const float GRIP_SIZE = 9.0f;
		private readonly Cursor[] RESIZE_CURSORS = { Cursors.SizeNS, Cursors.SizeNWSE, Cursors.SizeWE, Cursors.SizeNESW };
		private const byte RECTANGLE_ALPHA = 60;
		private const byte EXTENSION_LINE_ALPHA = 150;
		
		#endregion

		#region ================== Variables

		private ICollection<Sector> selection;
		private Sector editsector;
		protected IList<SectorInfo> sectorinfo;
		private ImageData texture;
		private ModifyMode mode;
		private bool autopanning;
		private bool modealreadyswitching;
		
		private double rotation;
		private Vector2D scale = new Vector2D(1.0f, 1.0f);
		private Vector2D offset;

		private readonly Vector2D[] corners = new Vector2D[4];
		private FlatVertex[] cornerverts = new FlatVertex[6];
		private readonly Vector2D[] extends = new Vector2D[2];
		private readonly RectangleF[] resizegrips = new RectangleF[2];
		private readonly RectangleF[] rotategrips = new RectangleF[2];
		private Line2D extensionline;
		
		private RectangleF alignrect;
		private Vector2D alignoffset;
		private bool showalignoffset;
		private Vector2D dragoffset;
		private Vector2D resizevector;
		private Vector2D resizefilter;
		private Line2D resizeaxis;
		private double rotationoffset;
		private Vector2D rotationcenter;

		private ViewMode prevviewmode;

		private bool snaptogrid;
		private bool snaptonearest;
		
		#endregion

		#region ================== Properties

		protected abstract string XScaleName { get; }
		protected abstract string YScaleName { get; }
		protected abstract string XOffsetName { get; }
		protected abstract string YOffsetName { get; }
		protected abstract string RotationName { get; }
		protected abstract string UndoDescription { get; }

		#endregion

		#region ================== Methods

		protected abstract ImageData GetTexture(Sector editsector);

		private static bool PointInRectF(RectangleF rect, Vector2D point)
		{
			return (point.x >= rect.Left) && (point.x <= rect.Right) && (point.y >= rect.Top) && (point.y <= rect.Bottom);
		}

		private Vector2D TexToWorld(Vector2D p)
		{
			return TexToWorld(p, sectorinfo[0]);
		}
		
		protected Vector2D TexToWorld(Vector2D p, SectorInfo s)
		{
			p /= scale * s.scale;
			Vector2D soffset = s.offset.GetRotated(rotation);
			p -= soffset;
			p = p.GetRotated(-(rotation + s.rotation));
			p -= offset;
			return p;
		}

		private Vector2D WorldToTex(Vector2D p)
		{
			return WorldToTex(p, sectorinfo[0]);
		}
		
		protected Vector2D WorldToTex(Vector2D p, SectorInfo s)
		{
			p += offset;
			p = p.GetRotated(rotation + s.rotation);
			p += s.offset;
			p *= scale * s.scale;
			return p;
		}

		private void UpdateSectors()
		{
			int index = 0;
			foreach(Sector s in selection)
			{
				SectorInfo si = sectorinfo[index];
				s.Fields.BeforeFieldsChange();
				Vector2D toffset = offset.GetRotated((rotation + si.rotation));
				Vector2D soffset = si.offset.GetRotated(rotation);
				s.Fields[RotationName] = new UniValue(UniversalType.AngleDegreesFloat, Angle2D.RadToDeg(si.rotation + rotation));
				s.Fields[XScaleName] = new UniValue(UniversalType.Float, si.scale.x * scale.x);
				s.Fields[YScaleName] = new UniValue(UniversalType.Float, si.scale.y * scale.y);
				s.Fields[XOffsetName] = new UniValue(UniversalType.Float, soffset.x + toffset.x);
				s.Fields[YOffsetName] = new UniValue(UniversalType.Float, -(soffset.y + toffset.y));
				s.UpdateNeeded = true;
				s.UpdateCache();
				index++;
			}
		}

		private void RestoreSectors()
		{
			int index = 0;
			foreach(Sector s in selection)
			{
				SectorInfo si = sectorinfo[index];
				s.Fields.BeforeFieldsChange();
				s.Fields[RotationName] = new UniValue(UniversalType.AngleDegreesFloat, Angle2D.RadToDeg(si.rotation));
				s.Fields[XScaleName] = new UniValue(UniversalType.Float, si.scale.x);
				s.Fields[YScaleName] = new UniValue(UniversalType.Float, si.scale.y);
				s.Fields[XOffsetName] = new UniValue(UniversalType.Float, si.offset.x);
				s.Fields[YOffsetName] = new UniValue(UniversalType.Float, -si.offset.y);
				s.UpdateNeeded = true;
				s.UpdateCache();
				index++;
			}
		}
		
		private void Update()
		{
			if(mode == ModifyMode.None)
			{
				Vector2D prevdragoffset = alignoffset;
				alignoffset = new Vector2D(double.MinValue, double.MinValue);
				showalignoffset = false;
				
				Grip mousegrip = CheckMouseGrip();
				switch(mousegrip)
				{
					case Grip.Main:
						int closestcorner = -1;
						double cornerdist = double.MaxValue;
						for(int i = 0; i < 4; i++)
						{
							Vector2D delta = corners[i] - mousemappos;
							double d = delta.GetLengthSq();
							if(d < cornerdist)
							{
								closestcorner = i;
								cornerdist = d;
							}
						}
						switch(closestcorner)
						{
							case 0: alignoffset = new Vector2D(0f, 0f); break;
							case 1: alignoffset = new Vector2D(texture.ScaledWidth, 0f); break;
							case 2: alignoffset = new Vector2D(texture.ScaledWidth, -texture.ScaledHeight); break;
							case 3: alignoffset = new Vector2D(0f, -texture.ScaledHeight); break;
						}
						showalignoffset = true;
						General.Interface.SetCursor(Cursors.Hand);
						break;

					case Grip.RotateLB:
					case Grip.RotateRT:
						alignoffset = new Vector2D(0f, 0f);
						showalignoffset = true;
						General.Interface.SetCursor(Cursors.Cross);
						break;

					case Grip.SizeH:
					case Grip.SizeV:
						alignoffset = new Vector2D(0f, 0f);
						showalignoffset = true;
						double resizeangle = -(rotation + sectorinfo[0].rotation);
						if(mousegrip == Grip.SizeH) resizeangle += Angle2D.PIHALF;
						resizeangle = Angle2D.Normalized(resizeangle);
						if(resizeangle > Angle2D.PI) resizeangle -= Angle2D.PI;
						resizeangle = Math.Abs(resizeangle + Angle2D.PI / 8.000001f);
						int cursorindex = (int)Math.Floor((resizeangle / Angle2D.PI) * 4.0f) % 4;
						General.Interface.SetCursor(RESIZE_CURSORS[cursorindex]);
						break;

					default:
						General.Interface.SetCursor(Cursors.Default);
						break;
				}

				if(prevdragoffset != alignoffset)
					General.Interface.RedrawDisplay();
			}
			else
			{
				Vector2D snappedmappos = mousemappos;
				bool dosnaptogrid = snaptogrid;
				
				snaptogrid = General.Interface.ShiftState ^ General.Interface.SnapToGrid;
				snaptonearest = General.Interface.CtrlState ^ General.Interface.AutoMerge;

				General.Interface.SetCursor(Cursors.Cross);
				
				switch(mode)
				{
					case ModifyMode.Dragging:
						
						offset = -mousemappos - dragoffset;
						Vector2D transformedpos = TexToWorld(alignoffset);

						if(snaptonearest)
						{
							float vrange = BuilderPlug.Me.StitchRange / renderer.Scale;

							Vertex nv = MapSet.NearestVertexSquareRange(General.Map.Map.Vertices, transformedpos, vrange);
							if(nv != null)
							{
								offset -= nv.Position - transformedpos;
								dosnaptogrid = false;
							}
							else
							{
								Linedef nl = MapSet.NearestLinedefRange(General.Map.Map.Linedefs, transformedpos, vrange);
								if(nl != null)
								{
									if(dosnaptogrid)
									{
										List<Vector2D> coords = nl.GetGridIntersections(General.Map.Grid.GridRotate, General.Map.Grid.GridOriginX, General.Map.Grid.GridOriginY);

										double found_distance = double.MaxValue;
										Vector2D found_pos = new Vector2D(float.NaN, float.NaN);
										foreach(Vector2D v in coords)
										{
											Vector2D dist = transformedpos - v;
											if(dist.GetLengthSq() < found_distance)
											{
												found_distance = dist.GetLengthSq();
												found_pos = v;

												dosnaptogrid = false;
											}
										}

										if(!double.IsNaN(found_pos.x))
										{
											offset -= found_pos - transformedpos;
										}
									}
									else
									{
										offset -= nl.NearestOnLine(transformedpos) - transformedpos;
									}
								}
							}
						}

						if(dosnaptogrid)
						{
							offset -= General.Map.Grid.SnappedToGrid(transformedpos) - transformedpos;
						}
						
						break;

					case ModifyMode.Resizing:
						
						if(snaptonearest)
						{
							float vrange = BuilderPlug.Me.StitchRange / renderer.Scale;

							Vertex nv = MapSet.NearestVertexSquareRange(General.Map.Map.Vertices, snappedmappos, vrange);
							if(nv != null)
							{
								snappedmappos = nv.Position;
								dosnaptogrid = false;
							}
						}

						if(dosnaptogrid)
						{
							snappedmappos = General.Map.Grid.SnappedToGrid(snappedmappos);
						}

						double newscale = 1f / resizeaxis.GetNearestOnLine(snappedmappos);
						if(double.IsInfinity(newscale) || double.IsNaN(newscale)) newscale = 99999f;
						scale = (newscale * resizefilter) + scale * (1.0f - resizefilter);
						if(double.IsInfinity(scale.x) || double.IsNaN(scale.x)) scale.x = 99999f;
						if(double.IsInfinity(scale.y) || double.IsNaN(scale.y)) scale.y = 99999f;

						UpdateRectangleComponents();
						Line2D edgeline;
						if(resizefilter.x > resizefilter.y)
							edgeline = new Line2D(corners[1], corners[2]);
						else
							edgeline = new Line2D(corners[3], corners[2]);
						double nearestonedge = edgeline.GetNearestOnLine(snappedmappos);
						if(nearestonedge > 0.5f)
							extensionline = new Line2D(edgeline.v1, snappedmappos);
						else
							extensionline = new Line2D(edgeline.v2, snappedmappos);

						break;

					case ModifyMode.Rotating:

						extensionline = new Line2D();
						if(snaptonearest)
						{
							float vrange = BuilderPlug.Me.StitchRange / renderer.Scale;

							Vertex nv = MapSet.NearestVertexSquareRange(General.Map.Map.Vertices, snappedmappos, vrange);
							if(nv != null)
							{
								snappedmappos = nv.Position;
								dosnaptogrid = false;

								extensionline = new Line2D(corners[0], snappedmappos);
							}
						}

						Vector2D delta = snappedmappos - rotationcenter;
						double deltaangle = -delta.GetAngle();
						
						if(dosnaptogrid)
						{
							double founddistance = double.MaxValue;
							double foundrotation = rotation;
							Vector3D rotvec = Vector2D.FromAngle(deltaangle + rotationoffset);

							for(int i = 0; i < 24; i++)
							{
								double angle = i * Angle2D.PI * 0.08333333333f;
								Vector2D gridvec = Vector2D.FromAngle(angle);

								double dist = 2.0f - Vector2D.DotProduct(gridvec, rotvec);
								if(dist < founddistance)
								{
									foundrotation = angle;
									founddistance = dist;
								}
							}

							rotation = foundrotation - sectorinfo[0].rotation;
						}
						else
						{
							rotation = deltaangle + rotationoffset - sectorinfo[0].rotation;
						}
						break;
				}
				
				UpdateSectors();
				General.Interface.RedrawDisplay();
			}
		}
		
		private void UpdateRectangleComponents()
		{
			float gripsize = GRIP_SIZE / renderer.Scale;
			PixelColor rectcolor = General.Colors.Highlight.WithAlpha(RECTANGLE_ALPHA);

			corners[0] = TexToWorld(new Vector2D(0f, 0f));
			corners[1] = TexToWorld(new Vector2D(texture.ScaledWidth, 0f));
			corners[2] = TexToWorld(new Vector2D(texture.ScaledWidth, -texture.ScaledHeight));
			corners[3] = TexToWorld(new Vector2D(0f, -texture.ScaledHeight));

			cornerverts = new FlatVertex[6];
			for(int i = 0; i < 6; i++)
			{
				cornerverts[i] = new FlatVertex();
				cornerverts[i].z = 1.0f;
				cornerverts[i].c = rectcolor.ToInt();
			}
			cornerverts[0].x = (float)corners[0].x;
			cornerverts[0].y = (float)corners[0].y;
			cornerverts[1].x = (float)corners[1].x;
			cornerverts[1].y = (float)corners[1].y;
			cornerverts[2].x = (float)corners[2].x;
			cornerverts[2].y = (float)corners[2].y;
			cornerverts[3].x = (float)corners[0].x;
			cornerverts[3].y = (float)corners[0].y;
			cornerverts[4].x = (float)corners[2].x;
			cornerverts[4].y = (float)corners[2].y;
			cornerverts[5].x = (float)corners[3].x;
			cornerverts[5].y = (float)corners[3].y;

			extends[0] = TexToWorld(new Vector2D(texture.ScaledWidth + (20f * Math.Sign(scale.x * sectorinfo[0].scale.x)) / renderer.Scale * (scale.x * sectorinfo[0].scale.x), 0f));
			extends[1] = TexToWorld(new Vector2D(0f, -texture.ScaledHeight + (-20f * Math.Sign(scale.y * sectorinfo[0].scale.y))  / renderer.Scale * (scale.y * sectorinfo[0].scale.y)));

			Vector2D middle12 = corners[1] + (corners[2] - corners[1]) * 0.5f;
			Vector2D middle23 = corners[2] + (corners[3] - corners[2]) * 0.5f;
			
			resizegrips[0] = new RectangleF((float)(middle12.x - gripsize * 0.5f),
											(float)(middle12.y - gripsize * 0.5f),
											gripsize, gripsize);
			resizegrips[1] = new RectangleF((float)(middle23.x - gripsize * 0.5f),
											(float)(middle23.y - gripsize * 0.5f),
											gripsize, gripsize);

			rotategrips[0] = new RectangleF((float)(extends[0].x - gripsize * 0.5f),
											(float)(extends[0].y - gripsize * 0.5f),
											gripsize, gripsize);
			rotategrips[1] = new RectangleF((float)(extends[1].x - gripsize * 0.5f),
											(float)(extends[1].y - gripsize * 0.5f),
											gripsize, gripsize);

			if(showalignoffset)
			{
				Vector2D worldalignoffset = TexToWorld(alignoffset);
				alignrect = new RectangleF((float)(worldalignoffset.x - gripsize * 0.5f),
										   (float)(worldalignoffset.y - gripsize * 0.5f),
										   gripsize, gripsize);
			}
		}

		private Grip CheckMouseGrip()
		{
			if(PointInRectF(resizegrips[0], mousemappos)) return Grip.SizeH;
			if(PointInRectF(resizegrips[1], mousemappos)) return Grip.SizeV;
			if(PointInRectF(rotategrips[0], mousemappos)) return Grip.RotateRT;
			if(PointInRectF(rotategrips[1], mousemappos)) return Grip.RotateLB;
			if(Tools.PointInPolygon(corners, mousemappos)) return Grip.Main;
			return Grip.None;
		}
		
		#endregion

		#region ================== Events

		public override void OnEngage()
		{
			prevviewmode = General.Map.Renderer2D.ViewMode;
			base.OnEngage();

			General.Map.UndoRedo.IgnorePropChanges = true;

			renderer.SetPresentation(Presentation.Standard);

			General.Map.Map.ConvertSelection(SelectionType.Sectors);
			General.Map.Map.SelectionType = SelectionType.Sectors;
			if(General.Map.Map.SelectedSectorsCount == 0)
			{
				Linedef l = General.Map.Map.NearestLinedef(mousemappos);
				if(l != null)
				{
					Sector selectsector = null;
					
					double side = l.SideOfLine(mousemappos);
					if((side > 0) && (l.Back != null))
						selectsector = l.Back.Sector;
					else if((side <= 0) && (l.Front != null))
						selectsector = l.Front.Sector;

					if(selectsector != null)
					{
						selectsector.Selected = true;
						foreach(Sidedef sd in selectsector.Sidedefs)
							sd.Line.Selected = true;
					}
				}
			}
			
			selection = General.Map.Map.GetSelectedSectors(true);
			if(selection.Count == 0)
			{
				General.Interface.MessageBeep(MessageBeepType.Default);
				General.Interface.DisplayStatus(StatusType.Action, "A selected sector is required for this action.");
				General.Editing.CancelMode();
				return;
			}
			editsector = General.GetByIndex(selection, 0);

			texture = GetTexture(editsector);
			if((texture == null) || (texture == General.Map.Data.WhiteTexture) ||
			   (texture.Width <= 0) || (texture.Height <= 0) || !texture.IsImageLoaded)
			{
				General.Interface.MessageBeep(MessageBeepType.Default);
				General.Interface.DisplayStatus(StatusType.Action, "The selected sector must have a loaded texture to align.");
				General.Editing.CancelMode();
				return;
			}
			
			sectorinfo = new List<SectorInfo>(selection.Count);
			foreach(Sector s in selection)
			{
				SectorInfo si;
				si.rotation = Angle2D.DegToRad(s.Fields.GetValue(RotationName, 0.0));
				si.scale.x = s.Fields.GetValue(XScaleName, 1.0);
				si.scale.y = s.Fields.GetValue(YScaleName, 1.0);
				si.offset.x = s.Fields.GetValue(XOffsetName, 0.0);
				si.offset.y = -s.Fields.GetValue(YOffsetName, 0.0);
				sectorinfo.Add(si);
			}

			Vector2D fp;
			fp.x = (editsector.BBox.Left + editsector.BBox.Right) / 2;
			fp.y = (editsector.BBox.Top + editsector.BBox.Bottom) / 2;

			fp = WorldToTex(fp);
			
			fp.x = Math.Floor(fp.x / texture.ScaledWidth) * texture.ScaledWidth;
			fp.y = Math.Ceiling(fp.y / texture.ScaledHeight) * texture.ScaledHeight;

			SectorInfo si0 = sectorinfo[0];
			si0.offset -= fp / si0.scale;
			sectorinfo[0] = si0;

			UpdateRectangleComponents();
			UpdateSectors();
		}

		public override void OnDisengage()
		{
			switch(prevviewmode) 
			{
				case ViewMode.Normal: General.Actions.InvokeAction("builder_viewmodenormal"); break;
				case ViewMode.FloorTextures: General.Actions.InvokeAction("builder_viewmodefloors"); break;
				case ViewMode.CeilingTextures: General.Actions.InvokeAction("builder_viewmodeceilings"); break;
				case ViewMode.Brightness: General.Actions.InvokeAction("builder_viewmodebrightness"); break;
			}
			
			base.OnDisengage();

			if(!cancelled)
			{
				modealreadyswitching = true;
				General.Editing.AcceptMode();
			}
			
			General.Interface.SetCursor(Cursors.Default);
			General.Interface.HideInfo();
			General.Interface.RedrawDisplay();
		}

		public override void OnAccept()
		{
			base.OnAccept();

			if(!modealreadyswitching)
			{
				modealreadyswitching = true;
				
				RestoreSectors();
				General.Map.Map.Update();

				General.Map.UndoRedo.CreateUndo(UndoDescription);

				General.Map.UndoRedo.IgnorePropChanges = false;

				UpdateSectors();
				General.Map.Map.Update();

				if(selection.Count == 1)
					General.Map.Map.ClearAllSelected();

				General.Map.IsChanged = true;
				selection = null;
				sectorinfo = null;
				
				General.Editing.ChangeMode(General.Editing.PreviousStableMode.Name);
			}
		}

		public override void OnCancel()
		{
			base.OnCancel();
			modealreadyswitching = true;
			
			RestoreSectors();
			General.Map.Map.Update();

			General.Map.UndoRedo.IgnorePropChanges = false;

			General.Editing.ChangeMode(General.Editing.PreviousStableMode.Name);
		}

		public override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if(panning) return;
			Update();
		}

		public override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);

			General.Interface.SetCursor(Cursors.Default);
		}


		protected override void OnEditBegin()
		{
			base.OnEditBegin();
			OnSelectBegin();
		}

		protected override void OnEditEnd()
		{
			base.OnEditEnd();
			OnSelectEnd();
		}

		protected override void OnSelectBegin()
		{
			base.OnSelectBegin();
			if(mode != ModifyMode.None) return;

			switch(CheckMouseGrip())
			{
				case Grip.Main:
					dragoffset = -mousemappos - offset;
					mode = ModifyMode.Dragging;
					EnableAutoPanning();
					autopanning = true;
					break;

				case Grip.SizeH:
					resizevector = corners[1] - corners[0];
					resizevector = resizevector.GetNormal() * Math.Sign(scale.x);

					resizeaxis = new Line2D(corners[0], corners[0] + resizevector * texture.ScaledWidth / Math.Abs(sectorinfo[0].scale.x));

					resizefilter = new Vector2D(1.0f, 0.0f);
					
					mode = ModifyMode.Resizing;
					break;

				case Grip.SizeV:
					resizevector = corners[2] - corners[1];
					resizevector = resizevector.GetNormal() * Math.Sign(scale.y);
					resizeaxis = new Line2D(corners[1], corners[1] + resizevector * texture.ScaledHeight / Math.Abs(sectorinfo[0].scale.y));
					resizefilter = new Vector2D(0.0f, 1.0f);
					mode = ModifyMode.Resizing;
					break;

				case Grip.RotateRT:
					rotationoffset = Angle2D.PIHALF;
					if(Math.Sign(scale.x * sectorinfo[0].scale.x) < 0)
						rotationoffset += Angle2D.PI;
					rotationcenter = corners[0];
					mode = ModifyMode.Rotating;
					break;

				case Grip.RotateLB:
					rotationoffset = 0f;
					if(Math.Sign(scale.y * sectorinfo[0].scale.y) < 0)
						rotationoffset += Angle2D.PI;
					rotationcenter = corners[0];
					mode = ModifyMode.Rotating;
					break;
					
				default:
					General.Editing.AcceptMode();
					break;
			}
		}

		protected override void OnSelectEnd()
		{
			base.OnSelectEnd();

			extensionline = new Line2D();

			if(autopanning)
			{
				DisableAutoPanning();
				autopanning = false;
			}

			mode = ModifyMode.None;

			General.Map.Map.Update();
			General.Interface.RedrawDisplay();
		}

		public override void OnRedrawDisplay()
		{
			if(sectorinfo != null) UpdateRectangleComponents();
			renderer.RedrawSurface();

			if(renderer.StartPlotter(true))
			{
				renderer.PlotLinedefSet(General.Map.Map.Linedefs);
				renderer.PlotVerticesSet(General.Map.Map.Vertices);
				renderer.Finish();
			}

			if(renderer.StartThings(true))
			{
				renderer.RenderThingSet(General.Map.ThingsFilter.HiddenThings, General.Settings.HiddenThingsAlpha);
				renderer.RenderThingSet(General.Map.ThingsFilter.VisibleThings, General.Settings.ActiveThingsAlpha);
				renderer.RenderSRB2Extras();
				renderer.Finish();
			}

			if(sectorinfo != null)
			{
				if(renderer.StartOverlay(true))
				{
					PixelColor rectcolor = General.Colors.Highlight.WithAlpha(RECTANGLE_ALPHA);
					renderer.RenderGeometry(cornerverts, null, true);
					if(extensionline.GetLengthSq() > 0.0f)
						renderer.RenderLine(extensionline.v1, extensionline.v2, 1, General.Colors.Indication.WithAlpha(EXTENSION_LINE_ALPHA), true);
					renderer.RenderLine(corners[0], corners[1], 4, rectcolor, true);
					renderer.RenderLine(corners[1], corners[2], 4, rectcolor, true);
					renderer.RenderLine(corners[2], corners[3], 4, rectcolor, true);
					renderer.RenderLine(corners[3], corners[0], 4, rectcolor, true);

					renderer.RenderLine(corners[0], extends[0], 1f, General.Colors.Highlight, true);
					renderer.RenderLine(corners[0], extends[1], 1f, General.Colors.Highlight, true);
					renderer.RenderLine(corners[1], corners[2], 0.5f, General.Colors.Highlight, true);
					renderer.RenderLine(corners[2], corners[3], 0.5f, General.Colors.Highlight, true);

					renderer.RenderRectangleFilled(rotategrips[0], General.Colors.Background, true);
					renderer.RenderRectangleFilled(rotategrips[1], General.Colors.Background, true);
					renderer.RenderRectangle(rotategrips[0], 2f, General.Colors.Indication, true);
					renderer.RenderRectangle(rotategrips[1], 2f, General.Colors.Indication, true);
					renderer.RenderRectangleFilled(resizegrips[0], General.Colors.Background, true);
					renderer.RenderRectangleFilled(resizegrips[1], General.Colors.Background, true);
					renderer.RenderRectangle(resizegrips[0], 2f, General.Colors.Highlight, true);
					renderer.RenderRectangle(resizegrips[1], 2f, General.Colors.Highlight, true);

					if(showalignoffset)
						renderer.RenderRectangleFilled(alignrect, General.Colors.Selection, true);

					renderer.Finish();
				}
			}
			
			renderer.Present();
		}

		#endregion

		#region ================== Actions

		[BeginAction("clearselection", BaseAction = true)]
		public void ClearSelection()
		{
			General.Editing.AcceptMode();
			General.Map.Map.ClearAllSelected();
			General.Interface.RedrawDisplay();
		}

		[BeginAction("flipselectionv")]
		public void FlipVertically()
		{
			scale.y = -scale.y;

			UpdateSectors();
			General.Interface.RedrawDisplay();
		}
		
		[BeginAction("flipselectionh")]
		public void FlipHorizontally()
		{
			scale.x = -scale.x;

			UpdateSectors();
			General.Interface.RedrawDisplay();
		}

		[BeginAction("moveselectionup")]
		public void MoveSelectionUp()
		{
			offset.y -= General.Map.Grid.GridSize;

			UpdateSectors();
			General.Interface.RedrawDisplay();
		}

		[BeginAction("moveselectiondown")]
		public void MoveSelectionDown()
		{
			offset.y += General.Map.Grid.GridSize;

			UpdateSectors();
			General.Interface.RedrawDisplay();
		}

		[BeginAction("moveselectionleft")]
		public void MoveSelectionLeft()
		{
			offset.x += General.Map.Grid.GridSize;

			UpdateSectors();
			General.Interface.RedrawDisplay();
		}

		[BeginAction("moveselectionright")]
		public void MoveSelectionRight()
		{
			offset.x -= General.Map.Grid.GridSize;

			UpdateSectors();
			General.Interface.RedrawDisplay();
		}

		[BeginAction("rotateclockwise")]
		public void RotateCW()
		{
			rotation += Angle2D.DegToRad(5);

			UpdateSectors();
			General.Interface.RedrawDisplay();
		}
		
		[BeginAction("rotatecounterclockwise")]
		public void RotateCCW()
		{
			rotation -= Angle2D.DegToRad(5);

			UpdateSectors();
			General.Interface.RedrawDisplay();
		}

		#endregion
	}
}
