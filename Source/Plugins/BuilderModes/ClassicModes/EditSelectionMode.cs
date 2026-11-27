	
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
using System.Linq;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Actions;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Controls;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Types;
using CodeImp.DoomBuilder.Windows;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	[EditMode(DisplayName = "Edit Selection Mode",
			  SwitchAction = "editselectionmode",
			  ButtonImage = "Selection3.png",
			  ButtonOrder = 1,
			  ButtonGroup = "002_modify",
			  Volatile = true,
			  UseByDefault = true,
			  Optional = false)]

	public class EditSelectionMode : BaseClassicMode
	{
		#region ================== Enums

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
			SizeN,
			SizeS,
			SizeE,
			SizeW,
			RotateLT,
			RotateRT,
			RotateRB,
			RotateLB
		}

		internal enum HeightAdjustMode
		{
			NONE,
			ADJUST_FLOORS,
			ADJUST_CEILINGS,
			ADJUST_BOTH,
		}

		#endregion

		#region ================== Structs (mxd)

		private struct SectorTextureInfo
		{
			public readonly SurfaceTextureInfo Floor;
			public readonly SurfaceTextureInfo Ceiling;
			public readonly Vertex FirstVertex;
			public readonly Vector2D PreviousFirstVertexPosition;

			public SectorTextureInfo(Sector s)
			{
				FirstVertex = s.Sidedefs.First<Sidedef>().Line.Start;
                PreviousFirstVertexPosition = FirstVertex.Position;
                Floor.Offset = new Vector2D(UniFields.GetFloat(s.Fields, "xpanningfloor", 0.0), UniFields.GetFloat(s.Fields, "ypanningfloor", 0.0));
				Ceiling.Offset = new Vector2D(UniFields.GetFloat(s.Fields, "xpanningceiling", 0.0), UniFields.GetFloat(s.Fields, "ypanningceiling", 0.0));
				Floor.Scale = new Vector2D(UniFields.GetFloat(s.Fields, "xscalefloor", 1.0), -UniFields.GetFloat(s.Fields, "yscalefloor", 1.0));
				Ceiling.Scale = new Vector2D(UniFields.GetFloat(s.Fields, "xscaleceiling", 1.0), -UniFields.GetFloat(s.Fields, "yscaleceiling", 1.0));
				Floor.Rotation = Angle2D.DegToRad(UniFields.GetFloat(s.Fields, "rotationfloor", 0.0));
				Ceiling.Rotation = Angle2D.DegToRad(UniFields.GetFloat(s.Fields, "rotationceiling", 0.0));

				Floor.TextureSize = GetTextureSize(s.LongFloorTexture);
				Ceiling.TextureSize = GetTextureSize(s.LongCeilTexture);

				Floor.Part = "floor";
				Ceiling.Part = "ceiling";

            }

			private static Size GetTextureSize(long hash)
			{
				ImageData texture = General.Map.Data.GetFlatImage(hash);
				if((texture == null) || (texture == General.Map.Data.WhiteTexture) ||
				   (texture.Width <= 0) || (texture.Height <= 0) || !texture.IsImageLoaded) 
				{
					return new Size();
				}

				return new Size((int)Math.Round(texture.ScaledWidth), (int)Math.Round(texture.ScaledHeight));
			}
		}

		private struct SurfaceTextureInfo
		{
			public Vector2D Offset;
			public Vector2D Scale;
			public Size TextureSize;
			public double Rotation;
			public string Part;
		}

		#endregion

		#region ================== Constants

		private const float GRIP_SIZE = 9.0f;
		private const float ZERO_SIZE_ADDITION = 20.0f;
		private const byte RECTANGLE_ALPHA = 60;
		private const byte EXTENSION_LINE_ALPHA = 150;
		private readonly Cursor[] RESIZE_CURSORS = { Cursors.SizeNS, Cursors.SizeNWSE, Cursors.SizeWE, Cursors.SizeNESW };
		
		#endregion

		#region ================== Variables

		private bool modealreadyswitching;
		private bool clearselection;
		private bool pasting;
		private bool autodrag;
		private PasteOptions pasteoptions;
		private HeightAdjustMode heightadjustmode;
		
		private EditSelectionPanel panel;
		private Docker docker;
		
		private MapElement highlighted;
		private Vector2D highlightedpos;

		private ICollection<Vertex> selectedvertices;
		private ICollection<Thing> selectedthings;
		private Dictionary<Sector, SectorTextureInfo> selectedsectors;
		private List<int> fixedrotationthingtypes;
		private ICollection<Linedef> selectedlines;
		private List<Vector2D> vertexpos;
		private List<Vector2D> thingpos;
		private List<double> thingangle;
		private ICollection<Vertex> unselectedvertices;
		private ICollection<Linedef> unselectedlines;
		private ICollection<Linedef> unstablelines;

		private double rotation;
		private Vector2D offset;
		private Vector2D size;
		private Vector2D scale = new Vector2D(1.0f, 1.0f);
		private Vector2D baseoffset;
		private Vector2D basesize;
		private bool linesflipped;
		private bool usepreciseposition;

		private static bool pinfloortextures;
		private static bool pinceilingtextures;
		private Vector2D selectioncenter;
		private Vector2D selectionbasecenter;
		private Vector2D referencepoint;
		
		private ModifyMode mode;
		private Vector2D dragoffset;
		private Vector2D resizefilter;
		private Vector2D resizevector;
		private Vector2D edgevector;
		private Line2D resizeaxis;
		private int stickcorner;
		private double rotategripangle;
		private bool autopanning;
		
		private Vector2D[] originalcorners;
		private Vector2D[] corners;
		private FlatVertex[] cornerverts;
		private RectangleF[] resizegrips;
		private RectangleF[] rotategrips;
		private Line2D extensionline;

		private bool snaptogrid;
		private bool snaptonearest;

		private bool updateslopes;
		
		#endregion

		#region ================== Properties

		public override object HighlightedObject { get { return highlighted; } }
		
		public bool Pasting { get { return pasting; } set { pasting = value; } }
		public PasteOptions PasteOptions { get { return pasteoptions; } set { pasteoptions = value.Copy(); } }
		
		public bool UpdateSlopes { get { return updateslopes; } set { updateslopes = value; } }

		internal bool UsePrecisePosition { get { return usepreciseposition; } set { usepreciseposition = value; } }

		internal bool PinFloorTextures { get { return pinfloortextures; } set { pinfloortextures = value; UpdateAllChanges(); } }
		internal bool PinCeilingTextures { get { return pinceilingtextures; } set { pinceilingtextures = value; UpdateAllChanges(); } }

		internal HeightAdjustMode SectorHeightAdjustMode { get { return heightadjustmode; } set { heightadjustmode = value; } }

		#endregion

		#region ================== Constructor / Disposer

		public EditSelectionMode()
		{
			mode = ModifyMode.None;
			updateslopes = true;
		}

		public EditSelectionMode(bool pasting)
		{
			this.pasting = pasting;
			this.mode = ModifyMode.None;
			this.updateslopes = true;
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
		
		
		public void SetAbsPosX(double posx)
		{
			offset.x = posx;
			UpdateAllChanges();
		}
		
		public void SetAbsPosY(double posy)
		{
			offset.y = posy;
			UpdateAllChanges();
		}
		
		public void SetRelPosX(double posx)
		{
			offset.x = posx + baseoffset.x;
			UpdateAllChanges();
		}
		
		public void SetRelPosY(double posy)
		{
			offset.y = posy + baseoffset.y;
			UpdateAllChanges();
		}
		
		public void SetAbsSizeX(double sizex)
		{
			size.x = sizex;
			UpdateAllChanges();
		}
		
		public void SetAbsSizeY(double sizey)
		{
			size.y = sizey;
			UpdateAllChanges();
		}
		
		public void SetRelSizeX(double sizex)
		{
			size.x = basesize.x * (sizex / 100.0f);
			UpdateAllChanges();
		}
		
		public void SetRelSizeY(double sizey)
		{
			size.y = basesize.y * (sizey / 100.0f);
			UpdateAllChanges();
		}

		public void SetAbsRotation(double absrot)
		{
			rotation = absrot;
			UpdateAllChanges();
		}
		
		private void UpdateAllChanges()
		{
			UpdateGeometry();
			UpdateRectangleComponents();
			if(General.Map.UDMF) UpdateTextureTransform();
			General.Map.Map.Update();
			General.Interface.RedrawDisplay();
		}
		
		private void Highlight(MapElement h)
		{
			if(highlighted != null && !highlighted.IsDisposed)
			{
				if(highlighted is Vertex)
				{
					if(renderer.StartPlotter(false))
					{
						renderer.PlotVertex((Vertex)highlighted, renderer.DetermineVertexColor((Vertex)highlighted));
						renderer.Finish();
					}
				}
				else
				{
					if(renderer.StartThings(false))
					{
						renderer.RenderThing((Thing)highlighted, renderer.DetermineThingColor((Thing)highlighted), General.Settings.ActiveThingsAlpha);
						renderer.Finish();
					}
				}
			}
			
			highlighted = h;

			if(highlighted != null && !highlighted.IsDisposed)
			{
				if(highlighted is Vertex)
				{
					if(renderer.StartPlotter(false))
					{
						renderer.PlotVertex((Vertex)highlighted, ColorCollection.HIGHLIGHT);
						renderer.Finish();
					}
				}
				else
				{
					if(renderer.StartThings(false))
					{
						renderer.RenderThing((Thing)highlighted, General.Colors.Highlight, General.Settings.ActiveThingsAlpha);
						renderer.Finish();
					}
				}
			}

			renderer.Present();
		}
		
		private void Update()
		{
			if (!mouseinside) return;

			if(mode == ModifyMode.None)
			{
				Grip mousegrip = (autodrag ? Grip.Main : CheckMouseGrip());
				switch(mousegrip)
				{
					case Grip.Main:
						
						Vertex v = MapSet.NearestVertex(selectedvertices, mousemappos);
						
						Thing t = MapSet.NearestThing(selectedthings, mousemappos);
						
						if((v != null) && (t != null))
						{
							if(v.DistanceToSq(mousemappos) < t.DistanceToSq(mousemappos))
							{
								if(v != highlighted) Highlight(v);
							}
							else
							{
								if(t != highlighted) Highlight(t);
							}
						}
						else if(v != null)
						{
							if(v != highlighted) Highlight(v);
						}
						else
						{
							if(t != highlighted) Highlight(t);
						}
						
						General.Interface.SetCursor(Cursors.Hand);
						break;

					case Grip.RotateLB:
					case Grip.RotateLT:
					case Grip.RotateRB:
					case Grip.RotateRT:
						Highlight(null);
						General.Interface.SetCursor(Cursors.Cross);
						break;

					case Grip.SizeE:
					case Grip.SizeS:
					case Grip.SizeW:
					case Grip.SizeN:
						double resizeangle = rotation;
						if((mousegrip == Grip.SizeE) || (mousegrip == Grip.SizeW)) resizeangle += Angle2D.PIHALF;
						resizeangle = Angle2D.Normalized(resizeangle);
						if(resizeangle > Angle2D.PI) resizeangle -= Angle2D.PI;
						resizeangle = Math.Abs(resizeangle + Angle2D.PI / 8.000001f);
						int cursorindex = (int)Math.Floor((resizeangle / Angle2D.PI) * 4.0f) % 4;
						General.Interface.SetCursor(RESIZE_CURSORS[cursorindex]);
						Highlight(null);
						break;

					default:
						Highlight(null);
						General.Interface.SetCursor(Cursors.Default);
						break;
				}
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
						offset = mousemappos - dragoffset;
						
						Vector2D transformedpos = TransformedPoint(highlightedpos);
						
						if(snaptonearest && (highlighted != null))
						{
							double vrange = BuilderPlug.Me.StitchRange / renderer.Scale;

							Vertex nv = MapSet.NearestVertexSquareRange(unselectedvertices, transformedpos, vrange);
							if(nv != null)
							{
								offset += nv.Position - transformedpos;
								dosnaptogrid = false;
							}
							else
							{
								Linedef nl = MapSet.NearestLinedefRange(unselectedlines, transformedpos, BuilderPlug.Me.StitchRange / renderer.Scale);
								if(nl != null)
								{
									if(dosnaptogrid)
									{
										List<Vector2D> coords = nl.GetGridIntersections(General.Map.Grid.GridRotate, General.Map.Grid.GridOriginX, General.Map.Grid.GridOriginY);

										double found_distance = double.MaxValue;
										Vector2D found_pos = new Vector2D(double.NaN, double.NaN);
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
											offset += found_pos - transformedpos;
										}
									}
									else
									{
										offset += nl.NearestOnLine(transformedpos) - transformedpos;
									}
								}
							}
						}

						if(dosnaptogrid && (highlighted != null))
						{
							offset += General.Map.Grid.SnappedToGrid(transformedpos) - transformedpos;
						}

						UpdateGeometry();
						UpdateRectangleComponents();
						General.Interface.RedrawDisplay();
						break;

					case ModifyMode.Resizing:
						if(snaptonearest)
						{
							float vrange = BuilderPlug.Me.StitchRange / renderer.Scale;
							
							Vertex nv = MapSet.NearestVertexSquareRange(unselectedvertices, snappedmappos, vrange);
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
						
						Vector2D oldcorner = corners[stickcorner];

						double newscale = resizeaxis.GetNearestOnLine(snappedmappos);


						Vector2D newsize = (basesize * resizefilter) * newscale + size * (1.0f - resizefilter);

						if (newsize.x == 0.0 || newsize.y == 0.0)
							break;

						size = newsize;

						newscale = 1f / newscale;
						if(double.IsInfinity(newscale) || double.IsNaN(newscale)) newscale = 99999f;
						scale = (newscale * resizefilter) + scale * (1.0f - resizefilter);
						if(double.IsInfinity(scale.x) || double.IsNaN(scale.x)) scale.x = 99999f;
						if(double.IsInfinity(scale.y) || double.IsNaN(scale.y)) scale.y = 99999f;
						
						Vector2D newcorner = TransformedPoint(originalcorners[stickcorner]);
						offset -= newcorner - oldcorner;
						
						Vector2D sizefiltered = (size * resizefilter);
						double sizelength = sizefiltered.x + sizefiltered.y;
						Line2D edgeline = new Line2D(resizeaxis.v1 + resizevector * sizelength, resizeaxis.v1 + resizevector * sizelength - edgevector);
						double nearestonedge = edgeline.GetNearestOnLine(snappedmappos);
						if(nearestonedge > 0.5f)
							extensionline = new Line2D(edgeline.v1, snappedmappos);
						else
							extensionline = new Line2D(edgeline.v2, snappedmappos);
						
						UpdateGeometry();
						UpdateRectangleComponents();
						General.Interface.RedrawDisplay();
						break;

					case ModifyMode.Rotating:
						Vector2D center = offset + size * 0.5f;
						Vector2D delta = snappedmappos - center;
						rotation = delta.GetAngle() - rotategripangle;
						
						if(dosnaptogrid)
						{
							double founddistance = double.MaxValue;
							double foundrotation = rotation;
							Vector3D rotvec = Vector2D.FromAngle(rotation);
							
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
							
							rotation = foundrotation;
						}
						
						UpdateGeometry();
						UpdateRectangleComponents();
						General.Interface.RedrawDisplay();
						break;
				}
			}
		}
		
		private Grip CheckMouseGrip()
		{
			if(PointInRectF(resizegrips[0], mousemappos)) return Grip.SizeN;
			if(PointInRectF(resizegrips[2], mousemappos)) return Grip.SizeS;
			if(PointInRectF(resizegrips[1], mousemappos)) return Grip.SizeE;
			if(PointInRectF(resizegrips[3], mousemappos)) return Grip.SizeW;
			if(PointInRectF(rotategrips[0], mousemappos)) return Grip.RotateLT;
			if(PointInRectF(rotategrips[1], mousemappos)) return Grip.RotateRT;
			if(PointInRectF(rotategrips[2], mousemappos)) return Grip.RotateRB;
			if(PointInRectF(rotategrips[3], mousemappos)) return Grip.RotateLB;
			if(Tools.PointInPolygon(corners, mousemappos)) return Grip.Main;
			return Grip.None;
		}
		
		private Vector2D TransformedPoint(Vector2D p)
		{
			p = (p - baseoffset) * (size / basesize) + baseoffset;
			
			Vector2D center = baseoffset + size * 0.5f;
			Vector2D po = p - center;
			p = po.GetRotated(rotation);
			p += center;
			
			p += offset - baseoffset;
			
			return p;
		}

		private Vector2D TransformedPointNoScale(Vector2D p)
		{
			Vector2D center = baseoffset + size * 0.5f;
			Vector2D po = p - center;
			p = po.GetRotated(rotation);
			p += center;

			p += offset - baseoffset;

			return p;
		}
		
		private Vector2D TransformedPointNoRotate(Vector2D p)
		{
			p = (p - baseoffset) * (size / basesize) + baseoffset;
			
			p += offset - baseoffset;
			
			return p;
		}

		private Vector2D TransformedPointNoRotateNoScale(Vector2D p)
		{
			p += offset - baseoffset;

			return p;
		}
		
		private static bool PointInRectF(RectangleF rect, Vector2D point)
		{
			return !(point.x < rect.Left || point.x > rect.Right || point.y < rect.Top || point.y > rect.Bottom);
		}
		
		private void UpdatePanel()
		{
			Vector2D relsize = (size / basesize) * 100.0f;
			if(panel != null)
				panel.ShowCurrentValues(offset, offset - baseoffset, size, relsize, rotation);
		}

		private void UpdateGeometry()
		{
			double[] newthingangle = thingangle.ToArray();
			int index;

			if(size.x < 0.0f)
			{
				for(index = 0; index < newthingangle.Length; index++)
				{
					if((newthingangle[index] >= 0f) && (newthingangle[index] < Angle2D.PIHALF))
						newthingangle[index] = newthingangle[index] - (newthingangle[index] * 2);
					else if((newthingangle[index] >= Angle2D.PIHALF) && (newthingangle[index] <= Angle2D.PI))
						newthingangle[index] = newthingangle[index] + (Angle2D.PI - newthingangle[index]) * 2;
					else if((newthingangle[index] >= Angle2D.PI) && (newthingangle[index] <= Angle2D.PI + Angle2D.PIHALF))
						newthingangle[index] = newthingangle[index] - (newthingangle[index] - Angle2D.PI) * 2;
					else
						newthingangle[index] = newthingangle[index] + (Angle2D.PI2 - newthingangle[index]) * 2;
				}
			}

			if(size.y < 0.0f)
			{
				for(index = 0; index < newthingangle.Length; index++)
				{
					if((newthingangle[index] >= 0f) && (newthingangle[index] < Angle2D.PIHALF))
						newthingangle[index] = newthingangle[index] + (Angle2D.PI - newthingangle[index] * 2);
					else if((newthingangle[index] >= Angle2D.PIHALF) && (newthingangle[index] <= Angle2D.PI))
						newthingangle[index] = newthingangle[index] - (newthingangle[index] - Angle2D.PIHALF) * 2;
					else if((newthingangle[index] >= Angle2D.PI) && (newthingangle[index] <= Angle2D.PI + Angle2D.PIHALF))
						newthingangle[index] = newthingangle[index] + (Angle2D.PI - (newthingangle[index] - Angle2D.PI) * 2);
					else
						newthingangle[index] = newthingangle[index] - (newthingangle[index] - (Angle2D.PI + Angle2D.PIHALF)) * 2;
				}
			}

			bool norotate = Math.Abs(rotation) < 0.0001f;
			bool noscale = Math.Abs(size.x - basesize.x) + Math.Abs(size.y - basesize.y) < 0.0001f;
			if(norotate && noscale)
			{
				index = 0;
				foreach(Vertex v in selectedvertices)
				{
					v.Move(TransformedPointNoRotateNoScale(vertexpos[index++]));
				}
				index = 0;
				foreach(Thing t in selectedthings)
				{
					t.Move(TransformedPointNoRotateNoScale(thingpos[index++]));
				}
			}
			else if(norotate)
			{
				index = 0;
				foreach(Vertex v in selectedvertices)
				{
					v.Move(TransformedPointNoRotate(vertexpos[index++]));
				}
				index = 0;
				foreach(Thing t in selectedthings)
				{
					t.Move(TransformedPointNoRotate(thingpos[index++]));
				}
			}
			else if(noscale)
			{
				index = 0;
				foreach(Vertex v in selectedvertices)
				{
					v.Move(TransformedPointNoScale(vertexpos[index++]));
				}
				index = 0;
				foreach(Thing t in selectedthings)
				{
					newthingangle[index] = Angle2D.Normalized(newthingangle[index] + rotation);
					t.Move(TransformedPointNoScale(thingpos[index++]));
				}
			}
			else
			{
				index = 0;
				foreach(Vertex v in selectedvertices)
				{
					v.Move(TransformedPoint(vertexpos[index++]));
				}
				index = 0;
				foreach(Thing t in selectedthings)
				{
					newthingangle[index] = Angle2D.Normalized(newthingangle[index] + rotation);
					t.Move(TransformedPoint(thingpos[index++]));
				}
			}

			bool shouldbeflipped = (size.x < 0.0f) ^ (size.y < 0.0f);
			if(shouldbeflipped != linesflipped) FlipLinedefs();

			index = 0;
			foreach(Thing t in selectedthings)
			{
				if(!fixedrotationthingtypes.Contains(t.Type))
				{
					int newangle = Angle2D.RealToDoom(Angle2D.Normalized(newthingangle[index]));
					if(General.Map.Config.DoomThingRotationAngles) newangle = newangle / 45 * 45;
					t.Rotate(newangle);
				}
				
				index++;
			}
			
			UpdatePanel();
			General.Map.Map.Update(true, false);
		}

		private void UpdateTextureTransform() 
		{
			foreach(KeyValuePair<Sector, SectorTextureInfo> group in selectedsectors) 
			{
				Sector eachSector = group.Key;
				SectorTextureInfo eachSectorTexInfo = group.Value;
				Vector2D newFirstVertexPosition = new Vector2D( Math.Round(eachSectorTexInfo.FirstVertex.Position.x, General.Map.FormatInterface.VertexDecimals),
																Math.Round(eachSectorTexInfo.FirstVertex.Position.y, General.Map.FormatInterface.VertexDecimals) );

                eachSector.Fields.BeforeFieldsChange();

                UpdateTextureTransform(eachSector.Fields, eachSectorTexInfo.Ceiling, newFirstVertexPosition, eachSectorTexInfo.PreviousFirstVertexPosition);
				UpdateTextureTransform(eachSector.Fields, eachSectorTexInfo.Floor, newFirstVertexPosition, eachSectorTexInfo.PreviousFirstVertexPosition);

                eachSector.UpdateNeeded = true;
                eachSector.UpdateCache();
			}

			General.Map.IsChanged = true;
		}

		private void UpdateTextureTransform(UniFields fields, SurfaceTextureInfo si, Vector2D newReferencePosition, Vector2D previousReferencePosition)
		{
			if ((si.Part == "floor" && pinfloortextures) || (si.Part == "ceiling" && pinceilingtextures))
			{
                if (si.Scale.x != 0 && si.Scale.y != 0)
                {
                    double selectionRotationRad = Angle2D.PI2 - rotation;
					double newSurfaceRotationRad = selectionRotationRad + si.Rotation;

                    Vector2D textureSize = new Vector2D ((double)si.TextureSize.Width / si.Scale.x,
						                                 (double)si.TextureSize.Height / -si.Scale.y);

					double previousSurfaceRotationRad = Angle2D.PI2 - si.Rotation;

                    double newSurfaceRotationDegrees = General.ClampAngle(Math.Round(Angle2D.RadToDeg(newSurfaceRotationRad), General.Map.FormatInterface.VertexDecimals));
					fields["rotation" + si.Part] = new UniValue(UniversalType.Float, newSurfaceRotationDegrees);

					Vector2D globalOffsetForNewReferencePoint = ConvertToOffsetCoordinates(newReferencePosition);
					Vector2D surfaceOffsetForNewReferencePoint = GetClampedOffsetVector(globalOffsetForNewReferencePoint.GetRotated(-newSurfaceRotationRad), textureSize);

                    Vector2D rotatedPreviousReferencePosition = GetClampedOffsetVector(previousReferencePosition.GetRotated(-previousSurfaceRotationRad), textureSize);
                    Vector2D previousSurfaceOffset = ConvertToOffsetCoordinates(GetClampedOffsetVector(si.Offset, textureSize));
                    Vector2D localSurfaceAdjustment = rotatedPreviousReferencePosition - previousSurfaceOffset;

					Vector2D adjustedSurfaceOffset = GetClampedOffsetVector(surfaceOffsetForNewReferencePoint - ConvertToOffsetCoordinates(localSurfaceAdjustment), textureSize);

					fields["xpanning" + si.Part] = new UniValue(UniversalType.Float, adjustedSurfaceOffset.x);
					fields["ypanning" + si.Part] = new UniValue(UniversalType.Float, adjustedSurfaceOffset.y);
				}
			}
			else
			{
				fields["xpanning" + si.Part] = new UniValue(UniversalType.Float, si.Offset.x);
				fields["ypanning" + si.Part] = new UniValue(UniversalType.Float, si.Offset.y);
				fields["rotation" + si.Part] = new UniValue(UniversalType.AngleDegreesFloat, Angle2D.RadToDeg(si.Rotation));
			}
		}

		private Vector2D ConvertToOffsetCoordinates(Vector2D v)
		{
			return new Vector2D(-v.x, v.y);
		}

		private Vector2D GetClampedOffsetVector(Vector2D v, Vector2D textureSize)
		{
			Vector2D roundedV = new Vector2D(
				Math.Round(v.x, General.Map.FormatInterface.VertexDecimals),
				Math.Round(v.y, General.Map.FormatInterface.VertexDecimals));
			Vector2D roundedTextureSize = new Vector2D(
				Math.Round(textureSize.x, General.Map.FormatInterface.VertexDecimals),
				Math.Round(textureSize.y, General.Map.FormatInterface.VertexDecimals));

			return new Vector2D(roundedV.x % roundedTextureSize.x,
								roundedV.y % roundedTextureSize.y);

		}

		private void RestoreTextureTransform() 
		{
			foreach(KeyValuePair<Sector, SectorTextureInfo> group in selectedsectors)
			{
				group.Key.Fields.BeforeFieldsChange();

				RestoreTextureTransform(group.Key.Fields, group.Value.Ceiling);
				RestoreTextureTransform(group.Key.Fields, group.Value.Floor);

				group.Key.UpdateNeeded = true;
				group.Key.UpdateCache();
			}
		}

		private static void RestoreTextureTransform(UniFields fields, SurfaceTextureInfo si)
		{
			fields["rotation" + si.Part] = new UniValue(UniversalType.AngleDegreesFloat, Angle2D.RadToDeg(si.Rotation));
			fields["xscale" + si.Part]   = new UniValue(UniversalType.Float, si.Scale.x);
			fields["yscale" + si.Part]   = new UniValue(UniversalType.Float, -si.Scale.y);
			fields["xpanning" + si.Part] = new UniValue(UniversalType.Float, si.Offset.x);
			fields["ypanning" + si.Part] = new UniValue(UniversalType.Float, si.Offset.y);
		}
		
		private void UpdateRectangleComponents()
		{
			float gripsize = GRIP_SIZE / renderer.Scale;
			PixelColor rectcolor = General.Colors.Highlight.WithAlpha(RECTANGLE_ALPHA);

			originalcorners = new Vector2D[4];
			originalcorners[0] = new Vector2D(baseoffset.x, baseoffset.y);
			originalcorners[1] = new Vector2D(baseoffset.x + basesize.x, baseoffset.y);
			originalcorners[2] = new Vector2D(baseoffset.x + basesize.x, baseoffset.y + basesize.y);
			originalcorners[3] = new Vector2D(baseoffset.x, baseoffset.y + basesize.y);

			corners = new Vector2D[4];
			for(int i = 0; i < 4; i++)
				corners[i] = TransformedPoint(originalcorners[i]);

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
			
			Vector2D middle01 = corners[0] + (corners[1] - corners[0]) * 0.5f;
			Vector2D middle12 = corners[1] + (corners[2] - corners[1]) * 0.5f;
			Vector2D middle23 = corners[2] + (corners[3] - corners[2]) * 0.5f;
			Vector2D middle30 = corners[3] + (corners[0] - corners[3]) * 0.5f;
			
			resizegrips = new RectangleF[4];
			resizegrips[0] = new RectangleF((float)(middle01.x - gripsize * 0.5f),
											(float)(middle01.y - gripsize * 0.5f),
											gripsize, gripsize);
			resizegrips[1] = new RectangleF((float)(middle12.x - gripsize * 0.5f),
											(float)(middle12.y - gripsize * 0.5f),
											gripsize, gripsize);
			resizegrips[2] = new RectangleF((float)(middle23.x - gripsize * 0.5f),
											(float)(middle23.y - gripsize * 0.5f),
											gripsize, gripsize);
			resizegrips[3] = new RectangleF((float)(middle30.x - gripsize * 0.5f),
											(float)(middle30.y - gripsize * 0.5f),
											gripsize, gripsize);

			rotategrips = new RectangleF[4];
			rotategrips[0] = new RectangleF((float)(corners[0].x - gripsize * 0.5f),
											(float)(corners[0].y - gripsize * 0.5f),
											gripsize, gripsize);
			rotategrips[1] = new RectangleF((float)(corners[1].x - gripsize * 0.5f),
											(float)(corners[1].y - gripsize * 0.5f),
											gripsize, gripsize);
			rotategrips[2] = new RectangleF((float)(corners[2].x - gripsize * 0.5f),
											(float)(corners[2].y - gripsize * 0.5f),
											gripsize, gripsize);
			rotategrips[3] = new RectangleF((float)(corners[3].x - gripsize * 0.5f),
											(float)(corners[3].y - gripsize * 0.5f),
											gripsize, gripsize);

			selectioncenter = new Vector2D(offset.x + size.x * 0.5f, offset.y + size.y * 0.5f);
		}
		
		private void FlipLinedefs()
		{
			bool flipsides = false;
			HashSet<Linedef> selectedlineshash = new HashSet<Linedef>(selectedlines);
			foreach(Vertex v in selectedvertices)
			{
				foreach(Linedef l in v.Linedefs)
				{
					if(!selectedlineshash.Contains(l))
					{
						flipsides = true;
						break;
					}
				}
			}

			foreach(Linedef ld in selectedlines)
			{
				ld.FlipVertices();
				if(flipsides) ld.FlipSidedefs();
			}
			
			linesflipped = !linesflipped;
		}

		




		private Vector2D GetTransformedVector(Vector2D v)
		{
			bool norotate = Math.Abs(rotation) < 0.0001f;
			bool noscale = Math.Abs(size.x - basesize.x) + Math.Abs(size.y - basesize.y) < 0.0001f;

			if (norotate && noscale)
			{
				return new Vector2D(TransformedPointNoRotateNoScale(v));
			}
			else if (norotate)
			{
				return new Vector2D(TransformedPointNoRotate(v));
			}
			else if (noscale)
			{
				return new Vector2D(TransformedPointNoScale(v));
			}
			else
			{
				return new Vector2D(TransformedPoint(v));
			}
		}

		#endregion

		#region ================== Sector height adjust methods (mxd)

		private static Point GetOutsideHeights(HashSet<Sector> sectors)
		{
			Sector target = null;
			Point result = new Point { X = int.MinValue, Y = int.MinValue };
			foreach(Sector s in sectors)
			{
				foreach(Sidedef side in s.Sidedefs)
				{
					if(side.Other == null || side.Other.Sector == null || sectors.Contains(side.Other.Sector)) continue;
					if(target == null)
					{
						target = side.Other.Sector;
						result.X = target.FloorHeight;
						result.Y = target.CeilHeight;
					}
					else if(target != side.Other.Sector)
					{
						if(target.FloorHeight != side.Other.Sector.FloorHeight)
							result.X = int.MinValue;
						if(target.CeilHeight != side.Other.Sector.CeilHeight)
							result.Y = int.MinValue;
						
						if(result.X == int.MinValue && result.Y == int.MinValue)
							return result;
					}
				}
			}

			return result;
		}

		private static void AdjustSectorsHeight(HashSet<Sector> toadjust, HeightAdjustMode adjustmode, int oldfloorheight, int oldceilheight)
		{
			if(adjustmode == HeightAdjustMode.NONE || oldfloorheight == int.MinValue || oldceilheight == int.MinValue) return;
			Point outsideheights = GetOutsideHeights(toadjust);
			if(outsideheights.X == int.MinValue && outsideheights.Y == int.MinValue) return;

			int floorheightdiff = (outsideheights.X == int.MinValue ? int.MinValue : outsideheights.X - oldfloorheight);
			int ceilheightdiff = (outsideheights.Y == int.MinValue ? int.MinValue : outsideheights.Y - oldceilheight);

			switch(adjustmode)
			{
				case HeightAdjustMode.ADJUST_FLOORS:
					if(floorheightdiff != int.MinValue)
					{
						foreach(Sector s in toadjust) AdjustSectorHeight(s, floorheightdiff, int.MinValue);
					}
					break;

				case HeightAdjustMode.ADJUST_CEILINGS:
					if(ceilheightdiff != int.MinValue)
					{
						foreach(Sector s in toadjust) AdjustSectorHeight(s, int.MinValue, ceilheightdiff);
					}
					break;

				case HeightAdjustMode.ADJUST_BOTH:
					foreach(Sector s in toadjust) AdjustSectorHeight(s, floorheightdiff, ceilheightdiff);
					break;

				default:
					throw new NotImplementedException("Unknown HeightAdjustMode: " + adjustmode);
			}
		}

		private static void AdjustSectorHeight(Sector s, int flooroffset, int ceiloffset)
		{
			if(flooroffset != int.MinValue)
			{
				s.FloorHeight += flooroffset;

				if(General.Map.UDMF)
				{
					if(s.FloorSlope.GetLengthSq() > 0 && !double.IsNaN(s.FloorSlopeOffset / s.FloorSlope.z))
					{
						s.FloorSlopeOffset -= flooroffset * Math.Sin(s.FloorSlope.GetAngleZ());
					}
					else if(s.Sidedefs.Count == 3)
					{
						HashSet<Vertex> verts = new HashSet<Vertex>();
						foreach(Sidedef side in s.Sidedefs)
						{
							verts.Add(side.Line.Start);
							verts.Add(side.Line.End);
						}

						foreach(Vertex v in verts)
						{
							if(!double.IsNaN(v.ZFloor)) v.ZFloor += flooroffset;
						}
					}
				}
			}

			if(ceiloffset != int.MinValue)
			{
				s.CeilHeight += ceiloffset;

				if(General.Map.UDMF)
				{
					if(s.CeilSlope.GetLengthSq() > 0 && !double.IsNaN(s.CeilSlopeOffset / s.CeilSlope.z))
					{
						s.CeilSlopeOffset -= ceiloffset * Math.Sin(s.CeilSlope.GetAngleZ());
					}
					else if(s.Sidedefs.Count == 3)
					{
						HashSet<Vertex> verts = new HashSet<Vertex>();
						foreach(Sidedef side in s.Sidedefs)
						{
							verts.Add(side.Line.Start);
							verts.Add(side.Line.End);
						}

						foreach(Vertex v in verts)
						{
							if(!double.IsNaN(v.ZCeiling)) v.ZCeiling += ceiloffset;
						}
					}
				}
			}
		}

		#endregion

		#region ================== Events

		public override void OnHelp()
		{
			General.ShowHelp("e_editselection.html");
		}

		public override void OnEngage()
		{
			base.OnEngage();
			
			autodrag = (pasting && mouseinside && BuilderPlug.Me.AutoDragOnPaste);
			snaptonearest = General.Interface.AutoMerge;
			selectedsectors = new Dictionary<Sector, SectorTextureInfo>();

			General.Interface.BeginToolbarUpdate();
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.FlipSelectionH);
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.FlipSelectionV);
			General.Interface.EndToolbarUpdate();

			usepreciseposition = General.Settings.ReadPluginSetting("editselectionmode.usepreciseposition", true);
			heightadjustmode = (HeightAdjustMode)General.Settings.ReadPluginSetting("editselectionmode.heightadjustmode", (int)HeightAdjustMode.NONE);
			pinfloortextures = General.Settings.ReadPluginSetting("editselectionmode.pinfloortextures", false);
			pinceilingtextures = General.Settings.ReadPluginSetting("editselectionmode.pinceilingtextures", false);

			panel = new EditSelectionPanel(this);
			docker = new Docker("editselection", "Edit Selection", panel);
			General.Interface.AddDocker(docker, true);
			General.Interface.SelectDocker(docker);
			
			General.Map.UndoRedo.IgnorePropChanges = true;
			
			General.Map.Map.ClearAllMarks(false);
			General.Map.Map.MarkSelectedVertices(true, true);
			General.Map.Map.MarkSelectedThings(true, true);
			General.Map.Map.MarkSelectedLinedefs(true, true);
			General.Map.Map.MarkSelectedSectors(true, true);
			ICollection<Vertex> verts = General.Map.Map.GetVerticesFromLinesMarks(true);
			foreach(Vertex v in verts) v.Marked = true;
			ICollection<Sector> sectors = General.Map.Map.GetSelectedSectors(true);

			foreach(Sector s in sectors)
			{
				foreach(Sidedef sd in s.Sidedefs)
				{
					sd.Line.Marked = true;
					sd.Line.Start.Marked = true;
					sd.Line.End.Marked = true;
				}
			}
			selectedvertices = General.Map.Map.GetMarkedVertices(true);
			selectedthings = General.Map.Map.GetMarkedThings(true);
			unselectedvertices = General.Map.Map.GetMarkedVertices(false);
			
			foreach(Vertex v in selectedvertices) v.Selected = true;
			ICollection<Linedef> markedlines = General.Map.Map.LinedefsFromMarkedVertices(false, true, false);
			foreach(Linedef l in markedlines) l.Selected = true;
			selectedlines = General.Map.Map.LinedefsFromMarkedVertices(false, true, false);
			unselectedlines = General.Map.Map.LinedefsFromMarkedVertices(true, false, false);
			unstablelines = (pasting ? new List<Linedef>() : General.Map.Map.LinedefsFromMarkedVertices(false, false, true));

			if (General.Map.UDMF)
			{
				foreach (Sector s in General.Map.Map.GetSectorsFromLinedefs(selectedlines))
				{
					if (!s.Fields.ContainsKey(MapSet.VIRTUAL_SECTOR_FIELD))
					{
						selectedsectors.Add(s, new SectorTextureInfo(s)); 

					}
				}
			}
			
			vertexpos = new List<Vector2D>(selectedvertices.Count);
			thingpos = new List<Vector2D>(selectedthings.Count);
			thingangle = new List<double>(selectedthings.Count);
			fixedrotationthingtypes = new List<int>();

			if((selectedvertices.Count > 0) || (selectedthings.Count > 0))
			{
				offset.x = float.MaxValue;
				offset.y = float.MaxValue;
				Vector2D right;
				right.x = float.MinValue;
				right.y = float.MinValue;

				if(selectedvertices.Count > 0)
					referencepoint = selectedvertices.First().Position;

				foreach (Vertex v in selectedvertices)
				{
					if(v.Position.x < offset.x) offset.x = v.Position.x;
					if(v.Position.y < offset.y) offset.y = v.Position.y;
					if(v.Position.x > right.x) right.x = v.Position.x;
					if(v.Position.y > right.y) right.y = v.Position.y;
					
					vertexpos.Add(v.Position);
				}

				foreach(Thing t in selectedthings)
				{
					if((t.Position.x - t.Size) < offset.x) offset.x = t.Position.x - t.Size;
					if((t.Position.y - t.Size) < offset.y) offset.y = t.Position.y - t.Size;
					if((t.Position.x + t.Size) > right.x) right.x = t.Position.x + t.Size;
					if((t.Position.y + t.Size) > right.y) right.y = t.Position.y + t.Size;

					if(!fixedrotationthingtypes.Contains(t.Type))
					{
						ThingTypeInfo tti = General.Map.Data.GetThingInfoEx(t.Type);
						if(tti != null && tti.FixedRotation) fixedrotationthingtypes.Add(t.Type);
					}

					thingpos.Add(t.Position);
					thingangle.Add(t.Angle);
				}

				size = right - offset;
				
				if(Math.Abs(size.x) < 1.0f)
				{
					size.x += ZERO_SIZE_ADDITION;
					offset.x -= ZERO_SIZE_ADDITION / 2;
				}
				
				if(Math.Abs(size.y) < 1.0f)
				{
					size.y += ZERO_SIZE_ADDITION;
					offset.y -= ZERO_SIZE_ADDITION / 2;
				}
				
				basesize = size;
				baseoffset = offset;
				selectionbasecenter = new Vector2D(offset.x + size.x * 0.5f, offset.y + size.y * 0.5f);
				
				if(pasting)
				{
					if(mouseinside)
					{
						offset = mousemappos - size / 2;
					}
					else
					{
						Vector2D viewmappos = new Vector2D(renderer.OffsetX, renderer.OffsetY);
						offset = viewmappos - size / 2;
					}

					if(General.Interface.SnapToGrid)
						offset = General.Map.Grid.SnappedToGrid(offset); 

					UpdateGeometry();
					General.Map.Data.UpdateUsedTextures();

					if(!autodrag) General.Map.Map.Update();
				}
				
				if(selectedthings.Count > 0)
					renderer.SetPresentation(Presentation.Things);
				else
					renderer.SetPresentation(Presentation.Standard);
				
				panel.ShowOriginalValues(baseoffset, basesize);
				panel.SetTextureTransformSettings(General.Map.UDMF);
				panel.SetHeightAdjustMode(heightadjustmode, sectors.Count > 0);
				UpdateRectangleComponents();
				UpdatePanel();
				Update();
				
				if(autodrag)
				{
					OnSelectBegin();
					autodrag = false;
				}
			}
			else
			{
				General.Interface.MessageBeep(MessageBeepType.Default);
				General.Interface.DisplayStatus(StatusType.Info, "A selection is required for this action.");
				
				General.Editing.CancelMode();
			}
		}

		public override void OnCancel()
		{
			if (cancelled)
				return;

			base.OnCancel();

			if(pasting)
			{
				General.Map.UndoRedo.IgnorePropChanges = false;
				
				General.Map.Map.BeginAddRemove();

				foreach(Vertex v in selectedvertices) v.Dispose();
				foreach(Thing t in selectedthings) t.Dispose();

				General.Map.Map.EndAddRemove();
				
				if(General.Map.UndoRedo.NextUndo != null)
					General.Map.UndoRedo.WithdrawUndo();
			}
			else
			{
				int index = 0;
				foreach(Vertex v in selectedvertices)
					v.Move(vertexpos[index++]);

				index = 0;
				foreach(Thing t in selectedthings)
				{
					t.Rotate(thingangle[index]);
					t.Move(thingpos[index++]);
				}

				if(General.Map.UDMF) RestoreTextureTransform();
				
				General.Map.UndoRedo.IgnorePropChanges = false;
			}
			
			General.Map.Map.Update(true, true);
			
			General.Editing.ChangeMode(General.Editing.PreviousStableMode.Name);
		}

		public override void OnAccept()
		{
			base.OnAccept();

			if((selectedthings.Count > 0) || (selectedvertices.Count > 0))
			{
				Vector2D tl = new Vector2D(General.Map.Config.RightBoundary, General.Map.Config.BottomBoundary);
				Vector2D br = new Vector2D(General.Map.Config.LeftBoundary, General.Map.Config.RightBoundary);

				foreach(Vertex v in selectedvertices)
				{
					if(v.Position.x < tl.x) tl.x = (int)v.Position.x;
					if(v.Position.x > br.x) br.x = (int)v.Position.x;
					if(v.Position.y > tl.y) tl.y = (int)v.Position.y;
					if(v.Position.y < br.y) br.y = (int)v.Position.y;
				}

				foreach(Thing t in selectedthings)
				{
					if(t.Position.x < tl.x) tl.x = (int)t.Position.x;
					if(t.Position.x > br.x) br.x = (int)t.Position.x;
					if(t.Position.y > tl.y) tl.y = (int)t.Position.y;
					if(t.Position.y < br.y) br.y = (int)t.Position.y;
				}

				if(tl.x < General.Map.Config.LeftBoundary || br.x > General.Map.Config.RightBoundary ||
					tl.y > General.Map.Config.TopBoundary || br.y < General.Map.Config.BottomBoundary)
				{
					General.Interface.DisplayStatus(StatusType.Warning, "Error: selection out of map boundaries.");

					if(modealreadyswitching)
					{
						int index = 0;
						foreach(Vertex v in selectedvertices)
							v.Move(vertexpos[index++]);

						index = 0;
						foreach(Thing t in selectedthings)
						{
							t.Rotate(thingangle[index]);
							t.Move(thingpos[index++]);
						}

						if(General.Map.UDMF) RestoreTextureTransform();

						General.Map.UndoRedo.IgnorePropChanges = false;
						General.Map.Map.Update(true, true);
					}

					return;
				}

				Cursor.Current = Cursors.AppStarting;

				if(!pasting)
				{
					if(linesflipped) FlipLinedefs();
					int index = 0;
					foreach(Vertex v in selectedvertices)
						v.Move(vertexpos[index++]);

					index = 0;
					foreach(Thing t in selectedthings)
					{
						t.Rotate(thingangle[index]);
						t.Move(thingpos[index++]);
					}

					if(General.Map.UDMF) RestoreTextureTransform();

					General.Map.Map.Update(true, true);
					
					General.Map.UndoRedo.CreateUndo("Edit selection");
				}

				General.Map.UndoRedo.IgnorePropChanges = false;

				General.Map.Map.ClearAllMarks(false);
				General.Map.Map.MarkAllSelectedGeometry(true, true, true, true, false);
				
				if (General.Map.UDMF)
				{
					Dictionary<Sector, List<Sector>> controlsectors = new Dictionary<Sector, List<Sector>>();

					List<Sector> updatedcsfloors = new List<Sector>();
					List<Sector> updatedcsceilings = new List<Sector>();

					if (updateslopes)
					{
						foreach (Linedef ld in General.Map.Map.Linedefs)
						{
							if (ld.Action < 100 || ld.Action >= 300)
								continue;

							if (ld.Args[0] == 0)
								continue;

							if (ld.Front == null)
								continue;

							Sector cs = ld.Front.Sector;

							if ((cs.FloorSlope.GetLengthSq() <= 0 || double.IsNaN(cs.FloorSlopeOffset / cs.FloorSlope.z)) && (cs.CeilSlope.GetLengthSq() <= 0 || double.IsNaN(cs.CeilSlopeOffset / cs.CeilSlope.z)))
								continue;

							foreach (Sector s in selectedsectors.Keys)
							{
								if (!s.Tags.Contains(ld.Args[0]))
									continue;

								if (!controlsectors.ContainsKey(s))
									controlsectors.Add(s, new List<Sector>());

								controlsectors[s].Add(cs);
							}
						}
					}

					foreach (Sector s in selectedsectors.Keys)
					{
						s.UpdateBBox();

						if (s.FloorSlope.GetLengthSq() > 0 && !double.IsNaN(s.FloorSlopeOffset / s.FloorSlope.z))
						{
							Vector3D normal = s.FloorSlope;
							if (size.x < 0.0f) normal.x *= -1;
							if (size.y < 0.0f) normal.y *= -1;

							normal.x /= size.x / basesize.x;
							normal.y /= size.y / basesize.y;

							double angle = normal.GetAngleXY() + rotation + Angle2D.PIHALF;

							Vector2D originalcenter = new Vector2D(s.BBox.X + s.BBox.Width / 2, s.BBox.Y + s.BBox.Height / 2);
							Vector3D newcenter = GetTransformedVector(originalcenter);
							newcenter.z = new Plane(s.FloorSlope, s.FloorSlopeOffset).GetZ(originalcenter);

							Plane p = new Plane(newcenter, angle, -normal.GetAngleZ(), true);
							s.FloorSlope = p.Normal;
							s.FloorSlopeOffset = p.Offset;
						}

						if (updateslopes && controlsectors.ContainsKey(s))
						{
							foreach (Sector cs in controlsectors[s])
							{
								if (updatedcsfloors.Contains(cs))
									continue;

								if (cs.FloorSlope.GetLengthSq() <= 0 || double.IsNaN(cs.FloorSlopeOffset / cs.FloorSlope.z))
									continue;

								Vector3D normal = cs.FloorSlope;
								if (size.x < 0.0f) normal.x *= -1;
								if (size.y < 0.0f) normal.y *= -1;

								normal.x /= size.x / basesize.x;
								normal.y /= size.y / basesize.y;

								double angle = normal.GetAngleXY() + rotation + Angle2D.PIHALF;

								Vector2D originalcenter = new Vector2D(s.BBox.X + s.BBox.Width / 2, s.BBox.Y + s.BBox.Height / 2);
								Vector3D newcenter = GetTransformedVector(originalcenter);
								newcenter.z = new Plane(cs.FloorSlope, cs.FloorSlopeOffset).GetZ(originalcenter);

								Plane p = new Plane(newcenter, angle, -normal.GetAngleZ(), true);
								cs.FloorSlope = p.Normal;
								cs.FloorSlopeOffset = p.Offset;

								updatedcsfloors.Add(cs);
							}
						}

						if (s.CeilSlope.GetLengthSq() > 0 && !double.IsNaN(s.CeilSlopeOffset / s.CeilSlope.z))
						{
							Vector3D normal = s.CeilSlope;
							if (size.x < 0.0f) normal.x *= -1;
							if (size.y < 0.0f) normal.y *= -1;

							normal.x /= size.x / basesize.x;
							normal.y /= size.y / basesize.y;

							double angle = normal.GetAngleXY() + rotation + Angle2D.PIHALF;

							Vector2D originalcenter = new Vector2D(s.BBox.X + s.BBox.Width / 2, s.BBox.Y + s.BBox.Height / 2);
							Vector3D newcenter = GetTransformedVector(originalcenter);
							newcenter.z = new Plane(s.CeilSlope, s.CeilSlopeOffset).GetZ(originalcenter);

							Plane p = new Plane(newcenter, angle, -normal.GetAngleZ(), false);
							s.CeilSlope = p.Normal;
							s.CeilSlopeOffset = p.Offset;
						}

						if (updateslopes && controlsectors.ContainsKey(s))
						{
							foreach (Sector cs in controlsectors[s])
							{
								if (updatedcsceilings.Contains(cs))
									continue;
								
								if (cs.CeilSlope.GetLengthSq() <= 0 || double.IsNaN(cs.CeilSlopeOffset / cs.CeilSlope.z))
									continue;

								Vector3D normal = cs.CeilSlope;
								if (size.x < 0.0f) normal.x *= -1;
								if (size.y < 0.0f) normal.y *= -1;

								normal.x /= size.x / basesize.x;
								normal.y /= size.y / basesize.y;

								double angle = normal.GetAngleXY() + rotation + Angle2D.PIHALF;

								Vector2D originalcenter = new Vector2D(s.BBox.X + s.BBox.Width / 2, s.BBox.Y + s.BBox.Height / 2);
								Vector3D newcenter = GetTransformedVector(originalcenter);
								newcenter.z = new Plane(cs.CeilSlope, cs.CeilSlopeOffset).GetZ(originalcenter);

								Plane p = new Plane(newcenter, angle, -normal.GetAngleZ(), false);
								cs.CeilSlope = p.Normal;
								cs.CeilSlopeOffset = p.Offset;

								updatedcsceilings.Add(cs);
							}
						}
					}
				}

				UpdateGeometry();

				if (General.Map.UDMF) UpdateTextureTransform();
				
				General.Map.Map.Update(true, true);
				
				int oldoutsidefloorheight = int.MinValue;
				int oldoutsideceilingheight = int.MinValue;

				if(pasting)
				{
					Sector parent = null;
					Sector vsector = null;
					General.Settings.FindDefaultDrawSettings();

					HashSet<Sidedef> newsides = new HashSet<Sidedef>(General.Map.Map.GetMarkedSidedefs(true));
					HashSet<Linedef> oldlines = new HashSet<Linedef>(General.Map.Map.GetMarkedLinedefs(false));

					RectangleF editarea = MapSet.CreateArea(oldlines);


					BlockMap<BlockEntry> blockmap = new BlockMap<BlockEntry>(editarea);
					blockmap.AddLinedefsSet(oldlines);

					foreach(Sidedef s in newsides) 
					{
						if(s.Marked && s.Sector.Fields.ContainsKey(MapSet.VirtualSectorField))
						{
							bool joined = false;
							
							vsector = s.Sector;
							
							{
								Vector2D testpoint = s.Line.GetSidePoint(!s.IsFront);
								Linedef nl = MapSet.NearestLinedef(blockmap, testpoint);
								if(nl != null) 
								{
									Sidedef joinsidedef = (nl.SideOfLine(testpoint) <= 0 ? nl.Front : nl.Back);

									if(joinsidedef != null)
									{
										s.SetSector(joinsidedef.Sector);
										s.Marked = false;
										joined = true;

										if(parent == null) parent = joinsidedef.Sector;
									}
								}
							}
							
							if(!joined)
							{
								Linedef l = s.Line;

								s.Dispose();

								if((l.Front == null) && (l.Back != null))
								{
									l.FlipVertices();
									l.FlipSidedefs();
								}

								l.ApplySidedFlags();
							}
						}
					}
					
					if((vsector != null) && (parent != null))
					{
						oldoutsidefloorheight = vsector.FloorHeight;
						oldoutsideceilingheight = vsector.CeilHeight;
					}
					
					General.Map.Map.RemoveVirtualSectors();
				}
				else
				{
					if(unstablelines.Count == 0 && heightadjustmode != HeightAdjustMode.NONE)
					{
						HashSet<Sector> affectedsectors = new HashSet<Sector>(General.Map.Map.GetSelectedSectors(true));
						
						Point outsideheights = GetOutsideHeights(affectedsectors);
						oldoutsidefloorheight = outsideheights.X;
						oldoutsideceilingheight = outsideheights.Y;
					}
				}

				General.Map.Map.ClearMarkedSidedefs(false);

				General.Map.Map.SnapAllToAccuracy(General.Map.UDMF && usepreciseposition);

				General.Map.Map.StitchGeometry(General.Settings.MergeGeometryMode);

				General.Map.Map.SnapAllToAccuracy(General.Map.UDMF && usepreciseposition);

				HashSet<Linedef> newlines = new HashSet<Linedef>(General.Map.Map.GetMarkedLinedefs(true));

				HashSet<Linedef> changedlines = new HashSet<Linedef>(selectedlines);
				changedlines.UnionWith(newlines);

				if(changedlines.Count > 0 && heightadjustmode != HeightAdjustMode.NONE 
					&& oldoutsidefloorheight != int.MinValue && oldoutsideceilingheight != int.MinValue)
				{
					HashSet<Sector> draggedsectors = new HashSet<Sector>(General.Map.Map.GetMarkedSectors(true));
					foreach(Sector ss in selectedsectors.Keys) if(!ss.IsDisposed) draggedsectors.Add(ss);

					AdjustSectorsHeight(draggedsectors, heightadjustmode, oldoutsidefloorheight, oldoutsideceilingheight);
				}
				
				General.Map.Data.UpdateUsedTextures();
				General.Map.Map.Update();
				General.Map.ThingsFilter.Update();
				
				General.Map.Map.ClearAllSelected();
				if(!clearselection)
				{
					foreach(Vertex v in selectedvertices) if(!v.IsDisposed) v.Selected = true;
					foreach(Linedef l in selectedlines) { if(!l.IsDisposed) { l.Start.Selected = true; l.End.Selected = true; } }
					foreach(Thing t in selectedthings) if(!t.IsDisposed) t.Selected = true;
				}
				General.Map.Map.SelectionType = SelectionType.Vertices | SelectionType.Things;
				
				selectedvertices = new List<Vertex>();
				selectedthings = new List<Thing>();
				selectedlines = new List<Linedef>();
				Cursor.Current = Cursors.Default;
				General.Map.IsChanged = true;
			}
			
			if(!modealreadyswitching)
			{
				General.Editing.ChangeMode(General.Editing.PreviousStableMode.Name);
			}
		}
		
		public override void OnDisengage()
		{
			base.OnDisengage();

			General.Interface.BeginToolbarUpdate();
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.FlipSelectionH);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.FlipSelectionV);
			General.Interface.EndToolbarUpdate();

			General.Settings.WritePluginSetting("editselectionmode.usepreciseposition", usepreciseposition);
			General.Settings.WritePluginSetting("editselectionmode.heightadjustmode", (int)heightadjustmode);
			General.Settings.WritePluginSetting("editselectionmode.pinfloortextures", pinfloortextures);
			General.Settings.WritePluginSetting("editselectionmode.pinceilingtextures", pinceilingtextures);

			General.Interface.RemoveDocker(docker);
			panel.Dispose();
			panel = null;
			
			if(!cancelled)
			{
				modealreadyswitching = true;
				General.Editing.AcceptMode();
			}

			General.Map.ThingsFilter.Update();
			General.Interface.RedrawDisplay();
			
			General.Interface.HideInfo();
			General.Interface.SetCursor(Cursors.Default);
		}

		public override void OnRedrawDisplay()
		{
			UpdateRectangleComponents();

			renderer.RedrawSurface();

			if(renderer.StartPlotter(true))
			{
				renderer.PlotLinedefSet(General.Map.Map.Linedefs);
				renderer.PlotVerticesSet(General.Map.Map.Vertices);
				if(highlighted is Vertex) renderer.PlotVertex((Vertex)highlighted, ColorCollection.HIGHLIGHT);
				renderer.Finish();
			}

			if(renderer.StartThings(true))
			{
				renderer.RenderThingSet(General.Map.ThingsFilter.HiddenThings, General.Settings.HiddenThingsAlpha);
				renderer.RenderThingSet(General.Map.ThingsFilter.VisibleThings, General.Settings.ActiveThingsAlpha);
				renderer.RenderSRB2Extras();
				if (highlighted is Thing) renderer.RenderThing((Thing)highlighted, General.Colors.Highlight, General.Settings.ActiveThingsAlpha);
				renderer.Finish();
			}

			if(renderer.StartOverlay(true))
			{
				PixelColor rectcolor = General.Colors.Highlight.WithAlpha(RECTANGLE_ALPHA);
				renderer.RenderGeometry(cornerverts, null, true);
				renderer.RenderLine(corners[0], corners[1], 4, rectcolor, true);
				renderer.RenderLine(corners[1], corners[2], 4, rectcolor, true);
				renderer.RenderLine(corners[2], corners[3], 4, rectcolor, true);
				renderer.RenderLine(corners[3], corners[0], 4, rectcolor, true);
				
				if(extensionline.GetLengthSq() > 0.0f)
					renderer.RenderLine(extensionline.v1, extensionline.v2, 1, General.Colors.Indication.WithAlpha(EXTENSION_LINE_ALPHA), true);
				
				for(int i = 0; i < 4; i++)
				{
					renderer.RenderRectangleFilled(resizegrips[i], General.Colors.Background, true);
					renderer.RenderRectangle(resizegrips[i], 2, General.Colors.Highlight, true);
					renderer.RenderRectangleFilled(rotategrips[i], General.Colors.Background, true);
					renderer.RenderRectangle(rotategrips[i], 2, General.Colors.Indication, true);
				}

				renderer.Finish();
			}

			renderer.Present();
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

			Vector2D center = offset + size * 0.5f;
			Vector2D delta;

			Grip mousegrip = (autodrag ? Grip.Main : CheckMouseGrip());
			switch(mousegrip)
			{
				case Grip.Main:
					
					if(highlighted is Vertex)
					{
						int index = 0;
						foreach(Vertex v in selectedvertices)
						{
							if(v == highlighted)
							{
								highlightedpos = vertexpos[index];
								break;
							}
							index++;
						}
					}
					else if(highlighted is Thing)
					{
						int index = 0;
						foreach(Thing t in selectedthings)
						{
							if(t == highlighted)
							{
								highlightedpos = thingpos[index];
								break;
							}
							index++;
						}
					}
					
					dragoffset = mousemappos - offset;
					mode = ModifyMode.Dragging;

					EnableAutoPanning();
					autopanning = true;
					break;

				case Grip.SizeN:

					resizevector = corners[1] - corners[2];
					resizevector = resizevector.GetNormal() * Math.Sign(size.y);
					
					edgevector = corners[1] - corners[0];
					
					resizeaxis = new Line2D(corners[2], corners[2] + resizevector * basesize.y);

					resizefilter = new Vector2D(0.0f, 1.0f);

					stickcorner = 2;

					Highlight(null);
					mode = ModifyMode.Resizing;

					EnableAutoPanning();
					autopanning = true;
					break;

				case Grip.SizeE:
					resizevector = corners[1] - corners[0];
					resizevector = resizevector.GetNormal() * Math.Sign(size.x);
					edgevector = corners[1] - corners[2];
					resizeaxis = new Line2D(corners[0], corners[0] + resizevector * basesize.x);
					resizefilter = new Vector2D(1.0f, 0.0f);
					stickcorner = 0;
					Highlight(null);
					mode = ModifyMode.Resizing;

					EnableAutoPanning();
					autopanning = true;
					break;

				case Grip.SizeS:
					resizevector = corners[2] - corners[1];
					resizevector = resizevector.GetNormal() * Math.Sign(size.y);
					edgevector = corners[2] - corners[3];
					resizeaxis = new Line2D(corners[1], corners[1] + resizevector * basesize.y);
					resizefilter = new Vector2D(0.0f, 1.0f);
					stickcorner = 0;
					Highlight(null);
					mode = ModifyMode.Resizing;

					EnableAutoPanning();
					autopanning = true;
					break;

				case Grip.SizeW:
					resizevector = corners[0] - corners[1];
					resizevector = resizevector.GetNormal() * Math.Sign(size.x);
					edgevector = corners[0] - corners[3];
					resizeaxis = new Line2D(corners[1], corners[1] + resizevector * basesize.x);
					resizefilter = new Vector2D(1.0f, 0.0f);
					stickcorner = 1;
					Highlight(null);
					mode = ModifyMode.Resizing;

					EnableAutoPanning();
					autopanning = true;
					break;

				case Grip.RotateLB:
					delta = corners[3] - center;
					rotategripangle = delta.GetAngle() - rotation;
					Highlight(null);
					mode = ModifyMode.Rotating;

					EnableAutoPanning();
					autopanning = true;
					break;

				case Grip.RotateLT:
					delta = corners[0] - center;
					rotategripangle = delta.GetAngle() - rotation;
					Highlight(null);
					mode = ModifyMode.Rotating;

					EnableAutoPanning();
					autopanning = true;
					break;

				case Grip.RotateRB:
					delta = corners[2] - center;
					rotategripangle = delta.GetAngle() - rotation;
					Highlight(null);
					mode = ModifyMode.Rotating;

					EnableAutoPanning();
					autopanning = true;
					break;

				case Grip.RotateRT:
					delta = corners[1] - center;
					rotategripangle = delta.GetAngle() - rotation;
					Highlight(null);
					mode = ModifyMode.Rotating;

					EnableAutoPanning();
					autopanning = true;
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

			if(General.Map.UDMF) UpdateTextureTransform();
			
			General.Map.Map.Update();
			General.Interface.RedrawDisplay();
		}

		public override void OnKeyUp(KeyEventArgs e)
		{
			base.OnKeyUp(e);
			if((snaptogrid != (General.Interface.ShiftState ^ General.Interface.SnapToGrid)) ||
			   (snaptonearest != (General.Interface.CtrlState ^ General.Interface.AutoMerge))) Update();
		}

		public override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if((snaptogrid != (General.Interface.ShiftState ^ General.Interface.SnapToGrid)) ||
			   (snaptonearest != (General.Interface.CtrlState ^ General.Interface.AutoMerge))) Update();
		}

		
		
		#endregion

		#region ================== Actions

		[BeginAction("clearselection", BaseAction = true)]
		public void ClearSelection()
		{
			clearselection = true;
			General.Editing.AcceptMode();

			General.Interface.DisplayStatus(StatusType.Selection, string.Empty);
		}

		[BeginAction("flipselectionv")]
		public void FlipVertically()
		{
			offset.y += size.y;
			size.y = -size.y;
			
			UpdateGeometry();
			UpdateRectangleComponents();
			General.Map.Map.Update();
			General.Interface.RedrawDisplay();
		}

		[BeginAction("flipselectionh")]
		public void FlipHorizontally()
		{
			offset.x += size.x;
			size.x = -size.x;

			UpdateGeometry();
			UpdateRectangleComponents();
			General.Map.Map.Update();
			General.Interface.RedrawDisplay();
		}

		[BeginAction("moveselectionup")]
		public void MoveSelectionUp()
		{
			offset.y += General.Map.Grid.GridSize;

			UpdateGeometry();
			UpdateRectangleComponents();
			General.Map.Map.Update();
			General.Interface.RedrawDisplay();
		}

		[BeginAction("moveselectiondown")]
		public void MoveSelectionDown()
		{
			offset.y -= General.Map.Grid.GridSize;

			UpdateGeometry();
			UpdateRectangleComponents();
			General.Map.Map.Update();
			General.Interface.RedrawDisplay();
		}

		[BeginAction("moveselectionleft")]
		public void MoveSelectionLeft()
		{
			offset.x -= General.Map.Grid.GridSize;

			UpdateGeometry();
			UpdateRectangleComponents();
			General.Map.Map.Update();
			General.Interface.RedrawDisplay();
		}

		[BeginAction("moveselectionright")]
		public void MoveSelectionRight()
		{
			offset.x += General.Map.Grid.GridSize;

			UpdateGeometry();
			UpdateRectangleComponents();
			General.Map.Map.Update();
			General.Interface.RedrawDisplay();
		}

		[BeginAction("rotateclockwise")]
		public void RotateCW()
		{
			rotation += Angle2D.DegToRad(5);

			UpdateGeometry();
			UpdateRectangleComponents();
			General.Map.Map.Update();
			General.Interface.RedrawDisplay();
		}

		[BeginAction("rotatecounterclockwise")]
		public void RotateCCW()
		{
			rotation -= Angle2D.DegToRad(5);

			UpdateGeometry();
			UpdateRectangleComponents();
			General.Map.Map.Update();
			General.Interface.RedrawDisplay();
		}

		#endregion
	}
}
