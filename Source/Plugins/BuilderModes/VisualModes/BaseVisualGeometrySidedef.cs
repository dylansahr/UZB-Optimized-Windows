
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
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.VisualModes;
using CodeImp.DoomBuilder.Windows;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal abstract class BaseVisualGeometrySidedef : VisualGeometry, IVisualEventReceiver
	{
		#region ================== Constants
		
		private const float DRAG_ANGLE_TOLERANCE = 0.06f;
		
		#endregion

		#region ================== Variables

		protected readonly BaseVisualMode mode;

		protected Plane top;
		protected Plane bottom;
		private long pendingloadedtexture;
		protected long setuponloadedtexture
		{
			get { return pendingloadedtexture; }
			set
			{
				pendingloadedtexture = value;
				if(value != 0) mode.TrackPendingTexture(this);
			}
		}
		internal bool TextureLoadPending { get { return pendingloadedtexture != 0; } }

        private double dragstartanglexy;
		private double dragstartanglez;
		private Vector3D dragorigin;
		private Vector3D deltaxy;
		private Vector3D deltaz;
		private int startoffsetx;
		private int startoffsety;
		protected bool uvdragging;
		private int prevoffsetx;
		private int prevoffsety;
		private static HashSet<BaseVisualSector> updatelist;
		private static HashSet<Sidedef> updatesides;
		private static int updatestructuresignature;

		protected int undoticket;
		
		#endregion
		
		#region ================== Properties
		
		public bool IsDraggingUV { get { return uvdragging; } }
		new public BaseVisualSector Sector { get { return (BaseVisualSector)base.Sector; } }
		public abstract MapElement3D AsMapElement3D { get; }
		protected bool UsesSRB2TextureMapping => string.Equals(General.Map.Config.EngineName, "srb2", StringComparison.OrdinalIgnoreCase);
		
		#endregion
		
		#region ================== Constructor / Destructor
		
		protected BaseVisualGeometrySidedef(BaseVisualMode mode, VisualSector vs, Sidedef sd) : base(vs, sd)
		{
			this.mode = mode;
			this.deltaz = new Vector3D(0.0f, 0.0f, 1.0f);
			this.deltaxy = (sd.Line.End.Position - sd.Line.Start.Position) * sd.Line.LengthInv;
			if(!sd.IsFront) this.deltaxy = -this.deltaxy;
		}
		
		#endregion

		#region ================== Methods

		protected Vector2D ReadTextureOffset(Sidedef side, string xfield, string yfield)
		{
			double x = side.Fields.GetValue(xfield, 0.0);
			double y = side.Fields.GetValue(yfield, 0.0);
			return UsesSRB2TextureMapping ? new Vector2D(Math.Truncate(x), Math.Truncate(y)) : new Vector2D(x, y);
		}

		protected Vector2D ScaleTextureOffset(Vector2D offset, Vector2D scale)
		{
			if(UsesSRB2TextureMapping) return offset / scale * Texture.Scale;
			if(!General.Map.Config.ScaledTextureOffsets || Texture.WorldPanning || General.Map.Data.MapInfo.ForceWorldPanning)
				return offset;
			var absoluteScale = new Vector2D(Math.Abs(scale.x), Math.Abs(scale.y));
			offset = offset / absoluteScale * Texture.Scale;
			if(Texture is HiResImage) offset *= absoluteScale;
			return new Vector2D(Math.Ceiling(offset.x), Math.Ceiling(offset.y));
		}

		public override void PerformAutoSelection()
		{
			if(selected || Triangles <= 0 || !mode.UseSelectionFromClassicMode || !Sidedef.Line.Selected) return;

			dragstartanglexy = mode.PickingDir.GetAngleXY();
			dragstartanglez = mode.PickingDir.GetAngleZ();
			dragorigin = pickintersect;

			Point texoffset = GetTextureOffset();
			startoffsetx = texoffset.X;
			startoffsety = texoffset.Y;
			prevoffsetx = texoffset.X;
			prevoffsety = texoffset.Y;

			selected = true;
			mode.AddSelectedObject(this);
		}

		protected byte SetLinedefRenderstyle(bool solidasmask)
		{
			byte alpha;
			bool canhavealpha = (this is VisualMiddleDouble || this is VisualMiddle3D || this is VisualMiddleBack);

			if(Sidedef.Line.Action == 208)
			{
				alpha = (byte)General.Clamp(Sidedef.Line.Args[1], 0, 255);

				if(canhavealpha && Sidedef.Line.Args[2] == 1)
					this.RenderPass = RenderPass.Additive;
				else if(canhavealpha && (alpha < 255 || Texture.IsTranslucent))
					this.RenderPass = RenderPass.Alpha;
				else if(solidasmask)
					this.RenderPass = RenderPass.Mask;
				else
					this.RenderPass = RenderPass.Solid;
			}
			else
			{
				alpha = (byte)(Sidedef.Line.Fields.GetValue("alpha", 1.0) * 255.0);
				if(alpha == 255 && Sidedef.Line.IsFlagSet("transparent")) alpha = 64;

				if(canhavealpha && Sidedef.Line.Fields.GetValue("renderstyle", "translucent") == "add")
					this.RenderPass = RenderPass.Additive;
				else if(canhavealpha && (alpha < 255 || Texture.IsTranslucent))
					this.RenderPass = RenderPass.Alpha;
				else if(solidasmask)
					this.RenderPass = RenderPass.Mask;
				else
					this.RenderPass = RenderPass.Solid;
			}
			
			return alpha;
		}

		public override bool PickFastReject(Vector3D from, Vector3D to, Vector3D dir)
		{
			return (pickintersect.z >= bottom.GetZ(pickintersect)) && (pickintersect.z <= top.GetZ(pickintersect));
		}
		
		
		public override bool PickAccurate(Vector3D from, Vector3D to, Vector3D dir, ref double u_ray)
		{
			u_ray = pickrayu;
			return true;
		}
		
		

		protected List<WorldVertex> CreatePolygonVertices(List<WallPolygon> poly, TexturePlane tp, SectorData sd, int lightvalue, bool lightabsolute)
		{
			List<WallPolygon> polygons = poly;
			List<WorldVertex> verts = new List<WorldVertex>();

			if(sd.LightLevels.Count > 2)
			{
				polygons = new List<WallPolygon>(poly);
				SectorLevel prevlight = null;

				for(int i = sd.LightLevels.Count - 1; i >= 0; i--)
				{
					SectorLevel l = sd.LightLevels[i];

					if(prevlight != null
					   && prevlight.type == SectorLevelType.Light && l.type == SectorLevelType.Light
					   && (prevlight.lighttype == LightLevelType.TYPE1 && l.lighttype != LightLevelType.TYPE1_BOTTOM)) continue;

					if((l != sd.Floor) && (l != sd.Ceiling) && (l.type != SectorLevelType.Floor || l.splitsides  ))
					{
						int num = polygons.Count;
						Plane plane = (l.type == SectorLevelType.Floor ? l.plane.GetInverted() : l.plane);

						for(int pi = 0; pi < num; pi++)
						{
							WallPolygon p = polygons[pi];
							WallPolygon np = SplitPoly(ref p, plane, false);
							if(np.Count > 0)
							{
								if(l.type == SectorLevelType.Glow)
								{
									np.color = p.color;
								}
								else
								{
									int lightlevel;

									if(l.type != SectorLevelType.Light && (l.disablelighting || l.extrafloor == null))
										lightlevel = (lightabsolute ? lightvalue : l.brightnessbelow + lightvalue);
									else
										lightlevel = l.brightnessbelow;

									PixelColor wallbrightness = PixelColor.FromInt(mode.CalculateBrightness(lightlevel, Sidedef));
									np.color = PixelColor.Modulate(l.colorbelow, wallbrightness).WithAlpha(255).ToInt();
								}

								if(p.Count == 0)
								{
									polygons[pi] = np;
								}
								else
								{
									polygons[pi] = p;
									polygons.Add(np);
								}
							}
							else
							{
								polygons[pi] = p;
							}
						}
					}

					if(l.type == SectorLevelType.Light) prevlight = l;
				}
			}

			bool wallTint = (sd.ColorWallTop.ToInt() & 0xFFFFFF) != 0xFFFFFF
				|| (sd.ColorWallBottom.ToInt() & 0xFFFFFF) != 0xFFFFFF;
			bool colorEffects = wallTint || sd.CeilingGlow != null || sd.FloorGlow != null;
			foreach(WallPolygon p in polygons)
			{
				if(p.Count < 3) continue;

				WorldVertex first = CreateWallVertex(p[0], p.color, tp, sd, colorEffects, wallTint);
				WorldVertex previous = CreateWallVertex(p[1], p.color, tp, sd, colorEffects, wallTint);
				for(int k = 2; k < p.Count; k++)
				{
					WorldVertex current = CreateWallVertex(p[k], p.color, tp, sd, colorEffects, wallTint);
					verts.Add(first);
					verts.Add(previous);
					verts.Add(current);
					previous = current;
				}
			}
			return verts;
		}

		private static WorldVertex CreateWallVertex(Vector3D point, int color, TexturePlane tp, SectorData data,
			bool colorEffects, bool wallTint)
		{
			WorldVertex vertex = new WorldVertex(point, color, tp.GetTextureCoordsAt(point));
			return colorEffects ? InterpolateVertexColor(vertex, data, wallTint) : vertex;
		}

		private static WorldVertex InterpolateVertexColor(WorldVertex v, SectorData data, bool wallTint)
		{
			if(data.CeilingGlow != null)
			{
				double cgz = data.CeilingGlowPlane.GetZ(v.x, v.y);

				if(v.z > cgz)
				{
					double cz = data.Ceiling.plane.GetZ(v.x, v.y);
					double delta = 1.0f - (((v.z - cgz) / (cz - cgz)) * 0.9f);
					PixelColor vertexcolor = PixelColor.FromInt(v.c);
					PixelColor glowcolor = PixelColor.Add(vertexcolor, data.CeilingGlow.Color);
					v.c = InterpolationTools.InterpolateColor(glowcolor, vertexcolor, delta).WithAlpha(255).ToInt();
				}
			}

			if(data.FloorGlow != null)
			{
				double fgz = data.FloorGlowPlane.GetZ(v.x, v.y);

				if(v.z < fgz)
				{
					double fz = data.Floor.plane.GetZ(v.x, v.y);
					double delta = 1.0f - (((v.z - fz) / (fgz - fz)) * 0.9f);
					PixelColor vertexcolor = PixelColor.FromInt(v.c);
					PixelColor glowcolor = PixelColor.Add(vertexcolor, data.FloorGlow.Color);
					v.c = InterpolationTools.InterpolateColor(vertexcolor, glowcolor, delta).WithAlpha(255).ToInt();
				}
			}

			if(wallTint)
			{
				double floorZ = data.Floor.plane.GetZ(v.x, v.y);
				double height = data.Ceiling.plane.GetZ(v.x, v.y) - floorZ;
				double position = Math.Abs(height) <= 0.0001 ? 0.5 : General.Clamp((v.z - floorZ) / height, 0.0, 1.0);
				double delta = 1.0 - position * 0.9f;
				PixelColor vertexcolor = PixelColor.FromInt(v.c);
				PixelColor topcolor = PixelColor.Modulate(vertexcolor, data.ColorWallTop);
				PixelColor bottomcolor = PixelColor.Modulate(vertexcolor, data.ColorWallBottom);
				v.c = InterpolationTools.InterpolateColor(topcolor, bottomcolor, delta).WithAlpha(255).ToInt();
			}

			return v;
		}
		
		protected static WallPolygon SplitPoly(ref WallPolygon poly, Plane p, bool keepfront)
		{
			const double NEAR_ZERO = 0.01f;
			WallPolygon front = new WallPolygon(poly.Count);
			WallPolygon back = new WallPolygon(poly.Count);
			poly.CopyProperties(front);
			poly.CopyProperties(back);
			
			if(poly.Count > 0)
			{
				Vector3D v1 = poly[poly.Count - 1];
				double side1 = p.Distance(v1);
				for(int i = 0; i < poly.Count; i++)
				{
					Vector3D v2 = poly[i];
					double side2 = p.Distance(v2);
					
					if(side2 > NEAR_ZERO)
					{
						if(side1 < -NEAR_ZERO)
						{
							double u = 0.0f;
							p.GetIntersection(v1, v2, ref u);
							Vector3D v3 = v1 + (v2 - v1) * u;
							front.Add(v3);
							back.Add(v3);
						}
						
						front.Add(v2);
					}
					else if(side2 < -NEAR_ZERO)
					{
						if(side1 > NEAR_ZERO)
						{
							double u = 0.0f;
							p.GetIntersection(v1, v2, ref u);
							Vector3D v3 = v1 + (v2 - v1) * u;
							front.Add(v3);
							back.Add(v3);
						}
						
						back.Add(v2);
					}
					else
					{
						front.Add(v2);
						back.Add(v2);
					}
					
					v1 = v2;
					side1 = side2;
				}
			}
			
			if(keepfront)
			{
				poly = front;
				return back;
			}
			else
			{
				poly = back;
				return front;
			}
		}
		
		
		protected static void CropPoly(ref WallPolygon poly, Plane p, bool keepfront)
		{
			const double NEAR_ZERO = 0.01f;
			double sideswitch = keepfront ? 1 : -1;
			WallPolygon newp = new WallPolygon(poly.Count);
			poly.CopyProperties(newp);
			
			if(poly.Count > 0)
			{
				Vector3D v1 = poly[poly.Count - 1];
				double side1 = p.Distance(v1) * sideswitch;
				for(int i = 0; i < poly.Count; i++)
				{
					Vector3D v2 = poly[i];
					double side2 = p.Distance(v2) * sideswitch;
					
					if(side2 > NEAR_ZERO)
					{
						if(side1 < -NEAR_ZERO)
						{
							double u = 0.0f;
							p.GetIntersection(v1, v2, ref u);
							Vector3D v3 = v1 + (v2 - v1) * u;
							newp.Add(v3);
						}
						
						newp.Add(v2);
					}
					else if(side2 < -NEAR_ZERO)
					{
						if(side1 > NEAR_ZERO)
						{
							double u = 0.0f;
							p.GetIntersection(v1, v2, ref u);
							Vector3D v3 = v1 + (v2 - v1) * u;
							newp.Add(v3);
						}
					}
					else
					{
						newp.Add(v2);
					}
					
					v1 = v2;
					side1 = side2;
				}
			}
			
			poly = newp;
		}

		protected void ClipExtraFloors(List<WallPolygon> polygons, List<Effect3DFloor> extrafloors, bool clipalways)
		{
			foreach(Effect3DFloor ef in extrafloors)
			{
				if(ef.ClipSidedefs || clipalways)
				{
					int num = polygons.Count;
					for(int pi = 0; pi < num; pi++)
					{
						WallPolygon p = polygons[pi];
						WallPolygon np = SplitPoly(ref p, ef.Ceiling.plane, true);

						if(np.Count > 0)
						{
							SplitPoly(ref np, ef.Floor.plane, true);

							if(p.Count == 0)
							{
								polygons[pi] = np;
							}
							else
							{
								polygons[pi] = p;
								polygons.Add(np);
							}
						}
						else
						{
							polygons[pi] = p;
						}
					}
				}
			}
		}

		protected void GetLightValue(out int lightvalue, out bool lightabsolute)
		{
			string partstr = string.Empty, partstrabs = string.Empty;

			if (General.Map.Config.DistinctSidedefPartBrightness)
			{
				switch (geometrytype)
				{
					case VisualGeometryType.WALL_UPPER:
						partstr = "light_top";
						partstrabs = "lightabsolute_top";
						break;
					case VisualGeometryType.WALL_LOWER:
						partstr = "light_bottom";
						partstrabs = "lightabsolute_bottom";
						break;
					case VisualGeometryType.WALL_MIDDLE:
					case VisualGeometryType.WALL_MIDDLE_3D:
						partstr = "light_mid";
						partstrabs = "lightabsolute_mid";
						break;
				}
			}

			bool lightglobalabsolute = Sidedef.Fields.GetValue("lightabsolute", false);
			bool lightpartabsolute = General.Map.Config.DistinctSidedefPartBrightness ? Sidedef.Fields.GetValue(partstrabs, false) : false;
			lightabsolute = lightglobalabsolute || lightpartabsolute;
			bool affectedbyfog = General.Map.Data.MapInfo.HasFadeColor || (Sector.Sector.HasSkyCeiling && General.Map.Data.MapInfo.HasOutsideFogColor) || Sector.Sector.Fields.ContainsKey("fadecolor");
			bool ignorelight = affectedbyfog && !Sidedef.IsFlagSet("lightfog") && !lightabsolute;
			lightvalue = ignorelight ? 0 : Sidedef.Fields.GetValue("light", 0);

			if(ignorelight)
			{
				lightvalue = 0;
			}
			else
			{
				if(lightpartabsolute)
					lightvalue = Sidedef.Fields.GetValue(partstr, 0);
				else
					lightvalue = Sidedef.Fields.GetValue("light", 0) + (General.Map.Config.DistinctSidedefPartBrightness ? Sidedef.Fields.GetValue(partstr, 0) : 0);
			}

			if(ignorelight) lightabsolute = false;
		}

		protected static double GetNewTexutreOffset(double oldValue, double offset, double textureSize)
		{
			return GetRoundedTextureOffset(oldValue, offset, 1.0, textureSize);
		}

		protected static double GetRoundedTextureOffset(double oldValue, double offset, double scale, double textureSize) 
		{
			if(offset == 0 || offset % textureSize == 0) return oldValue;
			double scaledOffset = offset * Math.Abs(scale);
			double result = Math.Round(oldValue + scaledOffset);
			if(textureSize > 0) result %= textureSize;
			if(result == oldValue) result += (scaledOffset < 0 ? -1 : 1);
			return result;
		}

        public void SelectNeighbours(bool select, bool matchtexture, bool matchheight, bool stopatselected)
        {
            SelectNeighbours(select, matchtexture, matchheight, true, true, stopatselected);
        }

		private void SelectNeighbours(bool select, bool matchtexture, bool matchheight, bool clearlinedefs, bool forward, bool stopatselected)
		{
			if(Sidedef.Sector == null || Triangles < 1 || (!matchtexture && !matchheight)) return;

			Rectangle rect = BuilderModesTools.GetSidedefPartSize(this);
			if(rect.Height == 0) return;

			if(select && !selected) 
			{
				selected = true;
				mode.AddSelectedObject(this);
			} 
			else if(!select && selected) 
			{
				selected = false;
				mode.RemoveSelectedObject(this);
			}

			if (clearlinedefs)
			{
				General.Map.Map.ClearMarkedLinedefs(false);
				General.Map.Map.ClearMarkedSidedefs(false);
			}

			SelectMatchingPartsOnSameSidedef(rect, select, matchtexture, matchheight, stopatselected);

            Sidedef.Line.Marked = true;

            Vertex v;

            if (forward)
            {
                v = Sidedef.IsFront ? Sidedef.Line.End : Sidedef.Line.Start;
                SelectNeighbourLines(v.Linedefs, v, rect, select, matchtexture, matchheight, true, stopatselected);
                v = Sidedef.IsFront ? Sidedef.Line.Start : Sidedef.Line.End;
                SelectNeighbourLines(v.Linedefs, v, rect, select, matchtexture, matchheight, false, stopatselected);
            }
            else
            {
                v = Sidedef.IsFront ? Sidedef.Line.Start : Sidedef.Line.End;
                SelectNeighbourLines(v.Linedefs, v, rect, select, matchtexture, matchheight, false, stopatselected);
                v = Sidedef.IsFront ? Sidedef.Line.End : Sidedef.Line.Start;
                SelectNeighbourLines(v.Linedefs, v, rect, select, matchtexture, matchheight, true, stopatselected);
            }
		}

		private void SelectMatchingPartsOnSameSidedef(Rectangle sourcerect, bool select,
			bool matchtexture, bool matchheight, bool stopatselected)
		{
			BaseVisualSector sector = mode.GetBaseVisualSector(Sidedef.Sector);
			if(sector == null) return;

			sector.PrepareSidedefGeometry(Sidedef);
			VisualSidedefParts parts = sector.GetSidedefParts(Sidedef);
			SelectMatchingPartOnSameSidedef(parts.lower, sourcerect, select, matchtexture, matchheight, stopatselected);
			SelectMatchingPartOnSameSidedef(parts.middlesingle, sourcerect, select, matchtexture, matchheight, stopatselected);
			SelectMatchingPartOnSameSidedef(parts.middledouble, sourcerect, select, matchtexture, matchheight, stopatselected);
			SelectMatchingPartOnSameSidedef(parts.upper, sourcerect, select, matchtexture, matchheight, stopatselected);

			if(parts.middle3d != null)
				foreach(VisualMiddle3D part in parts.middle3d)
					SelectMatchingPartOnSameSidedef(part, sourcerect, select, matchtexture, matchheight, stopatselected);

			if(parts.middleback != null)
				foreach(VisualMiddleBack part in parts.middleback)
					SelectMatchingPartOnSameSidedef(part, sourcerect, select, matchtexture, matchheight, stopatselected);
		}

		private void SelectMatchingPartOnSameSidedef(BaseVisualGeometrySidedef visualside,
			Rectangle sourcerect, bool select, bool matchtexture, bool matchheight, bool stopatselected)
		{
			if(visualside == null || ReferenceEquals(visualside, this) || visualside.Triangles < 1) return;
			if(visualside.Selected == select) return;

			Rectangle targetrect = BuilderModesTools.GetSidedefPartSize(visualside);
			if(targetrect.Width == 0 || targetrect.Height == 0) return;
			if(matchtexture && (visualside.Texture == null || Texture == null
				|| visualside.Texture.LongName != Texture.LongName)) return;
			if(matchheight && (sourcerect.Height != targetrect.Height || sourcerect.Y != targetrect.Y)) return;

			visualside.Selected = select;
			if(select) mode.AddSelectedObject(visualside);
			else mode.RemoveSelectedObject(visualside);
		}

		private void SelectNeighbourLines(IEnumerable<Linedef> lines, Vertex v, Rectangle sourcerect, bool select, bool matchtexture, bool matchheight, bool forward, bool stopatselected)
		{
			foreach(Linedef line in lines)
			{
                Sidedef next = null;
                Sidedef side1 = forward ? line.Front : line.Back;
                Sidedef side2 = forward ? line.Back : line.Front;

                if (line.Start == v)
                    next = side1;
                else if (line.End == v)
                    next = side2;

                if (next == null || next.Sector == null)
                    continue;

                SelectNeighbourSideParts(next, sourcerect, select, matchtexture, matchheight, forward, stopatselected);
			}
		}

		private void SelectNeighbourSideParts(Sidedef side, Rectangle sourcerect, bool select, bool matchtexture, bool matchheight, bool forward, bool stopatselected)
		{
            if (side.Line.Marked)
                return;

			BaseVisualSector s = mode.GetBaseVisualSector(side.Sector);
			if(s != null)
			{
				s.PrepareSidedefGeometry(side);
				VisualSidedefParts parts = s.GetSidedefParts(side);
				SelectNeighbourSidePart(parts.lower, sourcerect, select, matchtexture, matchheight, forward, stopatselected);
				SelectNeighbourSidePart(parts.middlesingle, sourcerect, select, matchtexture, matchheight, forward, stopatselected);
				SelectNeighbourSidePart(parts.middledouble, sourcerect, select, matchtexture, matchheight, forward, stopatselected);
				SelectNeighbourSidePart(parts.upper, sourcerect, select, matchtexture, matchheight, forward, stopatselected);

				if(parts.middle3d != null)
				{
					foreach(VisualMiddle3D middle3D in parts.middle3d)
						SelectNeighbourSidePart(middle3D, sourcerect, select, matchtexture, matchheight, forward, stopatselected);
				}

				if(parts.middleback != null)
				{
					foreach(VisualMiddleBack middleBack in parts.middleback)
						SelectNeighbourSidePart(middleBack, sourcerect, select, matchtexture, matchheight, forward, stopatselected);
				}
			}
		}

		private void SelectNeighbourSidePart(BaseVisualGeometrySidedef visualside, Rectangle sourcerect, bool select, bool matchtexture, bool matchheight, bool forward, bool stopatselected)
		{
			if (visualside != null && visualside.Triangles > 0 && (!stopatselected || (visualside.Selected != select)))
			{
				Rectangle r = BuilderModesTools.GetSidedefPartSize(visualside);
				if(r.Width == 0 || r.Height == 0) return;
				if(matchtexture && !r.IntersectsWith(sourcerect)) return;
				if((!matchtexture || (visualside.Texture != null && Texture != null
					&& visualside.Texture.LongName == Texture.LongName)) &&
				   (!matchheight || (sourcerect.Height == r.Height && sourcerect.Y == r.Y)))
				{
					visualside.SelectNeighbours(select, matchtexture, matchheight, false, forward, stopatselected);
				}
			}
		}

		protected void FitTexture(FitTextureOptions options)
		{
			if(Texture == null || !Texture.IsImageLoaded || Texture.Width <= 0 || Texture.Height <= 0) return;
			if(Sidedef == null || Sidedef.Line == null || Sidedef.Sector == null || Sector == null || Sector.Sector == null) return;

			double roundedlinelength = Math.Round(Sidedef.Line.Length);
			bool fitwidth = options.FitWidth && roundedlinelength > 0.0
				&& (!options.FitAcrossSurfaces || options.GlobalBounds.Width > 0);
			bool fitheight = options.FitHeight && options.Bounds.Height > 0
				&& (!options.FitAcrossSurfaces || options.GlobalBounds.Height > 0);
			if(!fitwidth && !fitheight) return;

			Linedef controlline = GetControlLinedef();
			if(controlline == null) return;
			Sidedef controlside = (controlline != Sidedef.Line ? controlline.Front : Sidedef);
			if(controlside == null) return;

			string s;
			if(fitwidth && fitheight) s = "width and height";
			else if(fitwidth) s = "width";
			else s = "height";

			mode.CreateUndo("Fit texture (" + s + ")", UndoGroup.TextureOffsetChange, Sector.Sector.FixedIndex);
			Sidedef.Fields.BeforeFieldsChange();
			if(controlside != Sidedef) controlside.Fields.BeforeFieldsChange();

			if(fitwidth) 
			{
				double scalex, offsetx;
				double linelength = roundedlinelength;
				double patternwidth = (options.AutoWidth && options.PatternWidth > 0) ? options.PatternWidth : Texture.Width;
				double horizontalrepeat = options.HorizontalRepeat;

				if (options.FitAcrossSurfaces)
				{
					if (options.AutoWidth)
					{
						horizontalrepeat = Math.Round((double)options.GlobalBounds.Width / patternwidth);

						if (horizontalrepeat == 0)
							horizontalrepeat = 1.0f;

						if (options.PatternWidth > 0)
							horizontalrepeat /= Texture.Width / patternwidth;
					}

					scalex = Texture.ScaledWidth / (linelength * (options.GlobalBounds.Width / linelength)) * horizontalrepeat;
					offsetx = Math.Round((options.Bounds.X * scalex - Sidedef.OffsetX - options.ControlSideOffsetX), General.Map.FormatInterface.VertexDecimals);
					if(Texture.IsImageLoaded) offsetx %= Texture.Width;
				} 
				else 
				{
					if (options.AutoWidth)
					{
						horizontalrepeat = Math.Round(linelength / patternwidth);

						if (horizontalrepeat == 0)
							horizontalrepeat = 1.0f;

						if (options.PatternWidth > 0)
							horizontalrepeat /= Texture.Width / patternwidth;
					}


					scalex = Texture.ScaledWidth / linelength * horizontalrepeat;
					offsetx = -Sidedef.OffsetX - options.ControlSideOffsetX;
				}

				UniFields.SetFloat(controlside.Fields, "scalex_" + partname, Math.Round(scalex, General.Map.FormatInterface.VertexDecimals), 1.0);
				UniFields.SetFloat(Sidedef.Fields, "offsetx_" + partname, offsetx, 0.0);
			} 
			else 
			{
				UniFields.SetFloat(controlside.Fields, "scalex_" + partname, options.InitialScaleX, 1.0);
				UniFields.SetFloat(Sidedef.Fields, "offsetx_" + partname, options.InitialOffsetX, 0.0);
			}

			if(fitheight) 
			{
				if(Sidedef.Sector != null) 
				{
					double scaley, offsety;
					double patternheight = (options.AutoHeight && options.PatternHeight > 0) ? options.PatternHeight : Texture.Height;
					double verticalrepeat = options.VerticalRepeat;

					if (options.FitAcrossSurfaces) 
					{
						if (options.AutoHeight)
						{
							verticalrepeat = Math.Round((float)options.GlobalBounds.Height / patternheight);

							if (verticalrepeat == 0)
								verticalrepeat = 1.0f;

							if (options.PatternHeight > 0)
								verticalrepeat /= Texture.Height / patternheight;
						}

						scaley = Texture.ScaledHeight / (options.Bounds.Height * ((double)options.GlobalBounds.Height / options.Bounds.Height)) * verticalrepeat;

						if(this is VisualLower)
						{ 
							offsety = GetLowerOffsetY(scaley);
						}
						else if(this is VisualMiddleDouble)
						{
							if(Sidedef.Line.IsFlagSet(General.Map.Config.PegMidtextureFlag))
								offsety = (options.Bounds.Y - Sidedef.GetHighHeight() - Sidedef.GetLowHeight()) * scaley - Sidedef.OffsetY;
							else
								offsety = options.Bounds.Y * scaley - Sidedef.OffsetY;
						}
						else
						{
							offsety = Tools.GetSidedefOffsetY(Sidedef, geometrytype, options.Bounds.Y * scaley - Sidedef.OffsetY - options.ControlSideOffsetY, scaley, true);
							if(Texture.IsImageLoaded) offsety %= Texture.Height;
						}
					} 
					else 
					{
						if (options.AutoHeight)
						{
							verticalrepeat = Math.Round((double)options.Bounds.Height / patternheight);

							if (verticalrepeat == 0)
								verticalrepeat = 1.0;

							if (options.PatternHeight > 0)
								verticalrepeat /= Texture.Height / patternheight;
						}

						scaley = Texture.ScaledHeight / options.Bounds.Height * verticalrepeat;

						if(this is VisualLower)
						{
							offsety = GetLowerOffsetY(scaley);
						} 
						else
						{
							offsety = Tools.GetSidedefOffsetY(Sidedef, geometrytype, -Sidedef.OffsetY - options.ControlSideOffsetY, scaley, true);
							if(Texture.IsImageLoaded) offsety %= Texture.Height;
						}
					}

					UniFields.SetFloat(controlside.Fields, "scaley_" + partname, (float)Math.Round(scaley, General.Map.FormatInterface.VertexDecimals), 1.0);
					UniFields.SetFloat(Sidedef.Fields, "offsety_" + partname, (float)Math.Round(offsety, General.Map.FormatInterface.VertexDecimals), 0.0);
				}
			} 
			else 
			{
				UniFields.SetFloat(controlside.Fields, "scaley_" + partname, options.InitialScaleY, 1.0);
				UniFields.SetFloat(Sidedef.Fields, "offsety_" + partname, options.InitialOffsetY, 0.0);
			}
		}

		private double GetLowerOffsetY(double scaley) 
		{
			double offsety;
			if(Sidedef.Line.IsFlagSet(General.Map.Config.LowerUnpeggedFlag))
				offsety = (-Sidedef.OffsetY - Sidedef.GetMiddleHeight() - Sidedef.GetHighHeight()) * scaley;
			else
				offsety = -Sidedef.OffsetY * scaley;

			if(Texture.IsImageLoaded) offsety %= Texture.Height;
			return offsety;
		}
		
		#endregion

		#region ================== Events
		
		public virtual void OnEditBegin() { }
		protected virtual void SetTexture(string texturename) { }
		public abstract bool Setup();
		protected abstract void SetTextureOffsetX(int x);
		protected abstract void SetTextureOffsetY(int y);
		protected virtual void ResetTextureScale() { }
		protected abstract void MoveTextureOffset(int offsetx, int offsety);
		protected abstract Point GetTextureOffset();
		public virtual void OnTextureFit(FitTextureOptions options) { }
		public virtual void OnPaintSelectEnd() { }

		public virtual void OnInsert()
		{
			if(!Sidedef.MiddleRequired() && (string.IsNullOrEmpty(Sidedef.MiddleTexture) || (Sidedef.MiddleTexture == "-")))
			{
				mode.CreateUndo("Create middle texture");
				mode.SetActionResult("Created middle texture.");
				General.Settings.FindDefaultDrawSettings();
				Sidedef.SetTextureMid(General.Map.Options.DefaultWallTexture);

				Sector.Changed = true;
				
				if(string.IsNullOrEmpty(Sidedef.Other.MiddleTexture) || (Sidedef.Other.MiddleTexture == "-"))
				{
					Sidedef.Other.SetTextureMid(General.Map.Options.DefaultWallTexture);

					VisualSector othersector = mode.GetVisualSector(Sidedef.Other.Sector);
					if(othersector is BaseVisualSector) ((BaseVisualSector)othersector).Changed = true;
				}
			}
		}

		public virtual void OnDelete()
		{
			mode.CreateUndo("Delete texture");
			mode.SetActionResult("Deleted a texture.");
			SetTexture("-");
		}
		
		public virtual void OnProcess(long deltatime)
		{
			if(!TextureLoadPending) return;
			ImageData image = General.Map.Data.GetTextureImage(setuponloadedtexture);
			if(image == null || image is UnknownImage)
			{
				setuponloadedtexture = 0;
				return;
			}
			if(!image.IsImageLoaded) return;

			setuponloadedtexture = 0;
			mode.RefreshLoadedTextureGeometry(this, Setup());
		}
		
		public virtual void OnChangeTargetHeight(int amount)
		{
			switch(BuilderPlug.Me.ChangeHeightBySidedef)
			{
				case 1:
					if(!this.Sector.Ceiling.Changed) this.Sector.Ceiling.OnChangeTargetHeight(amount);
					break;

				case 2:
					if(!this.Sector.Floor.Changed) this.Sector.Floor.OnChangeTargetHeight(amount);
					break;

				case 3:
					if(!this.Sector.Floor.Changed) this.Sector.Floor.OnChangeTargetHeight(amount);
					if(!this.Sector.Ceiling.Changed) this.Sector.Ceiling.OnChangeTargetHeight(amount);
					break;

				case 4:
					OnChangeTextureOffset(0, -amount, true);
					break;
			}
		}
		
		public virtual void OnResetTextureOffset()
		{
			mode.CreateUndo("Reset texture offsets");
			mode.SetActionResult("Texture offsets reset.");

			Sidedef.OffsetX = 0;
			Sidedef.OffsetY = 0;

			SetTextureOffsetX(0);
			SetTextureOffsetY(0);

			QueueTextureRefresh();
		}

		public virtual void OnResetLocalTextureOffset() 
		{
			if(!General.Map.UDMF) 
			{
				OnResetTextureOffset();
				return;
			}

			mode.CreateUndo("Reset local texture offsets, scale and brightness");
			mode.SetActionResult("Local texture offsets, scale and brightness reset.");

			SetTextureOffsetX(0);
			SetTextureOffsetY(0);

			ResetTextureScale();

			if(Sidedef.Fields.ContainsKey("light"))
			{
				Sidedef.Fields.Remove("light");
			}
			if(Sidedef.Fields.ContainsKey("lightabsolute"))
			{
				Sidedef.Fields.Remove("lightabsolute");
			}
			QueueTextureRefresh();
		}

		private void QueueTextureRefresh()
		{
			Linedef controlline = GetControlLinedef();
			Sidedef controlside = (controlline != null ? controlline.Front : null);
			if(controlside != null && controlside != Sidedef)
				mode.UpdateAlignedSidedefs(new[] { Sidedef, controlside });
			else
				mode.UpdateAlignedSidedefs(new[] { Sidedef });
		}
		
		public virtual void OnToggleUpperUnpegged()
		{
			if(this.Sidedef.Line.IsFlagSet(General.Map.Config.UpperUnpeggedFlag))
			{
				mode.ApplyUpperUnpegged(false);
			}
			else
			{
				mode.ApplyUpperUnpegged(true);
			}
		}

		internal virtual Linedef GetLowerUnpeggedLinedef() { return Sidedef.Line; }

		public virtual void OnToggleLowerUnpegged()
		{
			Linedef line = GetLowerUnpeggedLinedef();
			if(line != null && !line.IsDisposed)
				mode.ApplyLowerUnpegged(!line.IsFlagSet(General.Map.Config.LowerUnpeggedFlag));
			else if(this is VisualMiddle3D)
				mode.SetActionResult("No matching FOF control side.");
		}

		public virtual void OnTogglePegMidtexture()
		{
			mode.ApplyLineFlag("midpeg", "Peg Midtexture");
		}

		public virtual void OnToggleSlopeSkew()
		{
			switch (this.GeometryType)
			{
				case VisualGeometryType.WALL_LOWER:
				case VisualGeometryType.WALL_UPPER:
				case VisualGeometryType.WALL_MIDDLE_3D:
					mode.ApplyLineFlag("skewtd", "Slope Skew");
					break;

				case VisualGeometryType.WALL_MIDDLE:
					mode.ApplyLineFlag("noskew", "No Midtexture Skew",
						"Normal midtextures use the neighboring real sector slope; this flag cannot attach them to an FOF surface.");
					break;
			}
		}

		public virtual void ApplyUpperUnpegged(bool set)
		{
			if(Sidedef.Line.IsFlagSet(General.Map.Config.UpperUnpeggedFlag) == set) return;
			if(!set)
			{
				mode.CreateUndo("Remove upper-unpegged setting");
				this.Sidedef.Line.SetFlag(General.Map.Config.UpperUnpeggedFlag, false);
			}
			else
			{
				mode.CreateUndo("Set upper-unpegged setting");
				this.Sidedef.Line.SetFlag(General.Map.Config.UpperUnpeggedFlag, true);
			}

			mode.SetActionResult(BaseVisualMode.UnpeggedStatus(true, set));

			VisualSidedefParts parts = Sector.GetSidedefParts(Sidedef);
			parts.SetupAllParts();
			
			if(Sidedef.Other != null)
			{
				BaseVisualSector othersector = (BaseVisualSector)mode.GetVisualSector(Sidedef.Other.Sector);
				parts = othersector.GetSidedefParts(Sidedef.Other);
				parts.SetupAllParts();
			}
		}
		
		public virtual void ApplyLowerUnpegged(bool set)
		{
			Linedef line = GetLowerUnpeggedLinedef();
			string flag = General.Map.Config.LowerUnpeggedFlag;
			if(line == null || line.IsDisposed || line.IsFlagSet(flag) == set) return;

			mode.CreateUndo(set ? "Set lower-unpegged setting" : "Remove lower-unpegged setting");
			mode.SetActionResult(BaseVisualMode.UnpeggedStatus(false, set));
			line.SetFlag(flag, set);
		}

		public virtual void ApplyLineFlag(string flag, string name)
		{
			bool middle3d = this.GeometryType == VisualGeometryType.WALL_MIDDLE_3D;
			Linedef line = middle3d ? this.GetControlLinedef() : this.Sidedef.Line;

			if (line.IsFlagSet(flag))
			{
				mode.CreateUndo("Remove " + name + " flag");
				mode.SetActionResult("Removed " + name + " flag.");
				line.SetFlag(flag, false);
			}
			else
			{
				mode.CreateUndo("Set " + name + " flag");
				mode.SetActionResult("Set " + name + " flag.");
				line.SetFlag(flag, true);
			}

			VisualSidedefParts parts = Sector.GetSidedefParts(Sidedef);
			parts.SetupAllParts();

			if (Sidedef.Other != null)
			{
				BaseVisualSector othersector = (BaseVisualSector)mode.GetVisualSector(Sidedef.Other.Sector);
				parts = othersector.GetSidedefParts(Sidedef.Other);
				parts.SetupAllParts();
			}

			SectorData sd = mode.GetSectorDataEx(Sector.Sector);
			if (sd != null) sd.Reset(true);
		}


		public virtual void OnTextureFloodfill()
		{
			if(BuilderPlug.Me.CopiedTexture != null)
			{
				string oldtexture = GetTextureName();
				string newtexture = BuilderPlug.Me.CopiedTexture;
				if(newtexture != oldtexture)
				{
					mode.CreateUndo("Flood-fill textures with " + newtexture);
					mode.SetActionResult("Flood-filled textures with " + newtexture + ".");
					
					mode.Renderer.SetCrosshairBusy(true);
					General.Interface.RedrawDisplay();

					ImageData newtextureimage = General.Map.Data.GetTextureImage(newtexture);
					if(newtextureimage != null)
					{
						if(mode.IsSingleSelection)
						{
							General.Map.Map.ClearMarkedSidedefs(false);
						}
						else
						{
							General.Map.Map.ClearMarkedSidedefs(true);
							List<Sidedef> sides = mode.GetSelectedSidedefs();
                            foreach (Sidedef sd in sides)
                            {
                                sd.Marked = false;
                                if (sd.Other != null)
                                    sd.Other.Marked = false;
                            }
						}

						HashSet<long> texturehashes = new HashSet<long> { Texture.LongName };
						switch(this.GeometryType)
						{
							case VisualGeometryType.WALL_LOWER:
								texturehashes.Add(Sidedef.LongLowTexture);
								break;

							case VisualGeometryType.WALL_MIDDLE:
							case VisualGeometryType.WALL_MIDDLE_3D:
								texturehashes.Add(Sidedef.LongMiddleTexture);
								break;

							case VisualGeometryType.WALL_UPPER:
								texturehashes.Add(Sidedef.LongHighTexture);
								break;
						}
						
						BuilderModesTools.FloodfillTextures(mode, Sidedef, texturehashes, newtexture, false);

						List<Sidedef> changes = General.Map.Map.GetMarkedSidedefs(true);
						foreach(Sidedef sd in changes)
						{
							if(mode.VisualSectorExists(sd.Sector))
							{
								BaseVisualSector vs = (BaseVisualSector)mode.GetVisualSector(sd.Sector);
								VisualSidedefParts parts = vs.GetSidedefParts(sd);
								parts.SetupAllParts();
							}
						}

						General.Map.Data.UpdateUsedTextures();
						mode.Renderer.SetCrosshairBusy(false);
						mode.ShowTargetInfo();
					}
				}
			}
		}
		
		public virtual void OnTextureAlign(bool alignx, bool aligny)
		{
			string rest;
			if(alignx && aligny) rest = "(X and Y)";
			else if(alignx)	rest = "(X)";
			else rest = "(Y)";

			
			if(!base.Texture.IsImageLoaded) base.Texture.LoadImageNow();
			
			if(mode.IsSingleSelection)
			{
				General.Map.Map.ClearMarkedSidedefs(false);
			}
			else
			{
				General.Map.Map.ClearMarkedSidedefs(true);
				List<Sidedef> sides = mode.GetSelectedSidedefs();
                foreach (Sidedef sd in sides)
                {
                    sd.Marked = false;
                    if (sd.Other != null)
                        sd.Other.Marked = false;
                }
			}
			
			HashSet<Sidedef> changes = mode.AutoAlignTextures(this, base.Texture, alignx, aligny, false, true);
			mode.SetActionResult(changes.Count > 0 ? "Auto-aligned textures " + rest + "." : "No texture offsets changed " + rest + ".");
			mode.UpdateAlignedSidedefs(changes, true);
		}
		
		public virtual void OnSelectTexture()
		{
			if(General.Interface.IsActiveWindow)
			{
				string oldtexture = GetTextureName();
				string newtexture = General.Interface.BrowseTexture(General.Interface, oldtexture);
				if(newtexture != oldtexture)
				{
					mode.ApplySelectTexture(newtexture, false);
				}
			}
		}

		public virtual void ApplyTexture(string texture)
		{
			mode.CreateUndo("Change texture " + texture);
			SetTexture(texture);
			
			SectorData sd = mode.GetSectorDataEx(Sector.Sector);
			if(sd != null) sd.Reset(true);
		}
		
		public virtual void OnPasteTexture()
		{
			if(BuilderPlug.Me.CopiedTexture != null)
			{
				mode.CreateUndo("Paste texture \"" + BuilderPlug.Me.CopiedTexture + "\"");
				mode.SetActionResult("Pasted texture \"" + BuilderPlug.Me.CopiedTexture + "\".");
				SetTexture(BuilderPlug.Me.CopiedTexture);

				SectorData sd = mode.GetSectorDataEx(Sector.Sector);
				if(sd != null) sd.Reset(true);
			}
		}
		
		public virtual void OnPasteTextureOffsets()
		{
			mode.CreateUndo("Paste texture offsets");
			if(General.Map.UDMF && General.Map.Config.UseLocalSidedefTextureOffsets) 
			{
				SetTextureOffsetX(BuilderPlug.Me.CopiedOffsets.X);
				SetTextureOffsetY(BuilderPlug.Me.CopiedOffsets.Y);

				this.Setup();
			} 
			else 
			{
				Sidedef.OffsetX = BuilderPlug.Me.CopiedOffsets.X;
				Sidedef.OffsetY = BuilderPlug.Me.CopiedOffsets.Y;

				VisualSidedefParts parts = Sector.GetSidedefParts(Sidedef);
				parts.SetupAllParts();
			}

			SectorData sd = mode.GetSectorDataEx(Sector.Sector);
			if(sd != null) sd.Reset(true);

			mode.SetActionResult("Pasted texture offsets " + BuilderPlug.Me.CopiedOffsets.X + ", " + BuilderPlug.Me.CopiedOffsets.Y + ".");
		}
		
		public virtual void OnCopyTexture()
		{
			string texturename = ((General.Map.Options.UseLongTextureNames && Texture != null && Texture.UsedInMap
				&& Path.GetFileNameWithoutExtension(Texture.Name).Length > DataManager.CLASIC_IMAGE_NAME_LENGTH) 
				? Texture.Name : GetTextureName());

			BuilderPlug.Me.CopiedTexture = texturename;
			if(General.Map.Config.MixTexturesFlats) BuilderPlug.Me.CopiedFlat = texturename;
			mode.SetActionResult("Copied texture \"" + texturename + "\".");
		}
		
		public virtual void OnCopyTextureOffsets()
		{
			BuilderPlug.Me.CopiedOffsets = (General.Map.UDMF && General.Map.Config.UseLocalSidedefTextureOffsets) ? GetTextureOffset() : new Point(Sidedef.OffsetX, Sidedef.OffsetY);
			mode.SetActionResult("Copied texture offsets " + BuilderPlug.Me.CopiedOffsets.X + ", " + BuilderPlug.Me.CopiedOffsets.Y + ".");
		}

		public virtual void OnCopyProperties()
		{
			BuilderPlug.Me.CopiedLinedefProps = new LinedefProperties(Sidedef.Line);
			BuilderPlug.Me.CopiedSidedefProps = new SidedefProperties(Sidedef);
			mode.SetActionResult("Copied linedef and sidedef properties.");
		}

		public virtual void OnPasteProperties(bool usecopysettings)
		{
			if(BuilderPlug.Me.CopiedLinedefProps != null)
			{
				bool pastesideprops = (BuilderPlug.Me.CopiedSidedefProps != null);
				string pastetarget = (pastesideprops ? "linedef and sidedef" : "linedef");
				mode.CreateUndo("Paste " + pastetarget + " properties");
				mode.SetActionResult("Pasted " + pastetarget + " properties.");
				BuilderPlug.Me.CopiedLinedefProps.Apply(new List<Linedef> { Sidedef.Line }, usecopysettings, false);
				if(pastesideprops) BuilderPlug.Me.CopiedSidedefProps.Apply(new List<Sidedef> { Sidedef }, usecopysettings);
				
				BaseVisualSector front = (BaseVisualSector)mode.GetVisualSector(Sidedef.Sector);
				if(front != null) front.Changed = true;
				if(Sidedef.Other != null)
				{
					BaseVisualSector back = (BaseVisualSector)mode.GetVisualSector(Sidedef.Other.Sector);
					if(back != null) back.Changed = true;
				}
				mode.ShowTargetInfo();
			}
		}
		
		public virtual string GetTextureName() { return ""; }
		
		public virtual void OnSelectBegin()
		{
			mode.LockTarget();
			dragstartanglexy = mode.PickingDir.GetAngleXY();
			dragstartanglez = mode.PickingDir.GetAngleZ();
			dragorigin = pickintersect;

			Point texoffset = GetTextureOffset();
			startoffsetx = texoffset.X;
			startoffsety = texoffset.Y;
			prevoffsetx = texoffset.X;
			prevoffsety = texoffset.Y;
		}
		
		public virtual void OnSelectEnd()
		{
			mode.UnlockTarget();
			
			if(uvdragging)
			{
				uvdragging = false;
			}
			else
			{
				if(this.selected)
				{
					this.selected = false;
					mode.RemoveSelectedObject(this);
				}
				else
				{
					this.selected = true;
					mode.AddSelectedObject(this);
				}
			}
		}
		
		internal virtual Sidedef GetLinedefEditSide(bool editFofTexture)
		{
			Linedef line = GetControlLinedef();
			return line == Sidedef.Line ? Sidedef : line?.Front;
		}

		public virtual void OnEditEnd()
		{
			if(General.Interface.IsActiveWindow)
			{
				bool editFofTexture = General.Interface.ShiftState;
				var surfaces = mode.GetSelectedObjects(false, true, false, false, false).Cast<BaseVisualGeometrySidedef>().ToList();
				SRB2WallPegging? pegging = surfaces.Count == 1 ? mode.GetWallPegging(surfaces[0]) : null;
				Sidedef target = GetLinedefEditSide(editFofTexture);
				List<Linedef> linedefs = mode.GetSelectedLinedefs(editFofTexture);
				if(linedefs.Count == 0)
				{
					mode.SetActionResult("No matching FOF texture control. Right-click opens the FOF properties.");
					return;
				}
				updatelist = new HashSet<BaseVisualSector>();
				updatesides = new HashSet<Sidedef>();
				foreach(Linedef l in linedefs)
				{
					if(l.Front != null) updatesides.Add(l.Front);
					if(l.Back != null) updatesides.Add(l.Back);
					if(l.Front != null && mode.VisualSectorExists(l.Front.Sector))
						updatelist.Add((BaseVisualSector)mode.GetVisualSector(l.Front.Sector));
					if(l.Back != null && mode.VisualSectorExists(l.Back.Sector))
						updatelist.Add((BaseVisualSector)mode.GetVisualSector(l.Back.Sector));
				}
				string lowerPeggingHint = null;
				foreach(BaseVisualGeometrySidedef visualside in surfaces)
				{
					updatesides.Add(visualside.Sidedef);
					updatelist.Add(visualside.Sector);

					if(!string.Equals(General.Map.Config.EngineName, "srb2", StringComparison.OrdinalIgnoreCase)) continue;
					bool isFof = visualside is VisualMiddle3D;
					Linedef pegLine = visualside.GetLowerUnpeggedLinedef();
					if(pegLine == null) continue;
					if(pegLine.Front != null) updatesides.Add(pegLine.Front);
					if(pegLine.Back != null) updatesides.Add(pegLine.Back);
					if(isFof && !pegging.HasValue
						&& pegLine != visualside.GetLinedefEditSide(editFofTexture)?.Line)
						lowerPeggingHint = "Use the Lower Unpegged shortcut while aiming at an individual FOF side.";
				}
				updatestructuresignature = GetLinedefStructureSignature(linedefs);
				long editVersion = General.Map.ChangeVersion;

				bool selectfront = target == null || target.IsFront;

				DialogResult result = DialogResult.Cancel;
				try
				{
					General.Interface.OnEditFormValuesChanged += Interface_OnEditFormValuesChanged;
					mode.StartRealtimeInterfaceUpdate(SelectionType.Linedefs);
					result = General.Interface.ShowEditLinedefs(linedefs, selectfront, !selectfront, lowerPeggingHint, pegging);
				}
				finally
				{
					mode.StopRealtimeInterfaceUpdate(SelectionType.Linedefs);
					General.Interface.OnEditFormValuesChanged -= Interface_OnEditFormValuesChanged;
					mode.ClearFOFRenderPreview();
				}

				try
				{
					if(result != DialogResult.OK && editVersion == General.Map.ChangeVersion) return;
					if(result == DialogResult.OK && GetLinedefStructureSignature(linedefs) != updatestructuresignature)
					{
						mode.RebuildElementData();
						foreach(BaseVisualSector vs in updatelist) vs.UpdateSectorGeometry(false);
					}
					else
					{
						mode.UpdateAlignedSidedefs(updatesides, true, false);
					}
				}
				finally
				{
					updatelist.Clear();
					updatelist = null;
					updatesides.Clear();
					updatesides = null;
				}
			}
		}

		private void Interface_OnEditFormValuesChanged(object sender, EventArgs e)
		{
			if(updatesides == null || e is FOFRenderPreviewEventArgs) return;
			ILinedefEditForm linedefform = sender as ILinedefEditForm;
			if(linedefform != null && (linedefform.InvisibleFOFPreviewAlphaChanged
				|| (sender is Form form && form.DialogResult == DialogResult.OK))) return;
			mode.UpdateAlignedSidedefsRealtime(updatesides);
		}

		private static int GetLinedefStructureSignature(IEnumerable<Linedef> linedefs)
		{
			bool srb2udmf = General.Map.UDMF
				&& string.Equals(General.Map.Config.EngineName, "srb2", StringComparison.OrdinalIgnoreCase);
			unchecked
			{
				int signature = 17;
				foreach(Linedef line in linedefs)
				{
					int linehash = line.Index;
					linehash = linehash * 31 + line.Action;
					linehash = linehash * 31 + line.Activate;
					linehash = linehash * 31 + (line.Front != null ? line.Front.Index : -1);
					linehash = linehash * 31 + (line.Back != null ? line.Back.Index : -1);
					linehash = linehash * 31 + (line.Front?.Sector?.Index ?? -1);
					linehash = linehash * 31 + (line.Back?.Sector?.Index ?? -1);

					foreach(int arg in line.Args) linehash = linehash * 31 + arg;
					foreach(int tag in line.Tags) linehash = linehash * 31 + tag;
					foreach(KeyValuePair<string, bool> flag in line.GetFlags())
					{
						if(!flag.Value) continue;
						if(srb2udmf && (flag.Key == General.Map.Config.UpperUnpeggedFlag
							|| flag.Key == General.Map.Config.LowerUnpeggedFlag)) continue;
						linehash ^= flag.Key.GetHashCode() * 397;
					}
					foreach(KeyValuePair<string, UniValue> field in line.Fields)
					{
						int valuehash = (field.Value.Value != null ? field.Value.Value.GetHashCode() : 0);
						linehash ^= (field.Key.GetHashCode() * 397) ^ (field.Value.Type * 31) ^ valuehash;
					}

					signature = signature * 31 + linehash;
				}
				return signature;
			}
		}
		
		public virtual void OnMouseMove(MouseEventArgs e)
		{
			if(uvdragging)
			{
				UpdateDragUV();
			}
			else if (mode.PaintSelectPressed)
			{
				if (mode.PaintSelectType == this.GetType().BaseType && mode.Highlighted != this)
				{
					if (General.Interface.ShiftState ^ BuilderPlug.Me.AdditivePaintSelect)
					{
						if (!selected)
						{
							selected = true;
							mode.AddSelectedObject(this);
						}
					}
					else if (General.Interface.CtrlState)
					{
						if (selected)
						{
							selected = false;
							mode.RemoveSelectedObject(this);
						}
					}
					else
					{
						if (selected)
							mode.RemoveSelectedObject(this);
						else
							mode.AddSelectedObject(this);

						selected = !selected;
					}
				}

				return;
			}
			else
			{
				if(General.Actions.CheckActionActive(General.ThisAssembly, "visualselect"))
				{
					double deltaxy = mode.PickingDir.GetAngleXY() - dragstartanglexy;
					double deltaz = mode.PickingDir.GetAngleZ() - dragstartanglez;
					if((Math.Abs(deltaxy) + Math.Abs(deltaz)) > DRAG_ANGLE_TOLERANCE)
					{
						mode.PreAction(UndoGroup.TextureOffsetChange);
						mode.CreateUndo("Change texture offsets");

						uvdragging = true;
						mode.Renderer.ShowSelection = false;
						mode.Renderer.ShowHighlight = false;
						UpdateDragUV();
					}
				}
			}
		}
		
		protected virtual void UpdateDragUV()
		{
			double u_ray;
			
			Line2D ray = new Line2D(General.Map.VisualCamera.Position, General.Map.VisualCamera.Position + mode.PickingDir);
			Sidedef.Line.Line.GetIntersection(ray, out u_ray);
			Vector3D intersect = General.Map.VisualCamera.Position + mode.PickingDir * u_ray;
			
			Vector3D dragdelta = intersect - dragorigin;
			Vector3D dragdeltaxy = dragdelta * deltaxy;
			Vector3D dragdeltaz = dragdelta * deltaz;
			double offsetx = dragdeltaxy.GetLength();
			double offsety = dragdeltaz.GetLength();
			if((Math.Sign(dragdeltaxy.x) < 0) || (Math.Sign(dragdeltaxy.y) < 0) || (Math.Sign(dragdeltaxy.z) < 0)) offsetx = -offsetx;
			if((Math.Sign(dragdeltaz.x) < 0) || (Math.Sign(dragdeltaz.y) < 0) || (Math.Sign(dragdeltaz.z) < 0)) offsety = -offsety;
			
			if(General.Interface.CtrlState && General.Interface.ShiftState) 
			{ 
				int newoffsetx = startoffsetx - (int)Math.Round(offsetx);
				int newoffsety = startoffsety + (int)Math.Round(offsety);
				int dx = prevoffsetx - newoffsetx;
				int dy = prevoffsety - newoffsety;

				if(Math.Abs(dx) >= General.Map.Grid.GridSize) 
				{
					dx = General.Map.Grid.GridSize * Math.Sign(dx);
					prevoffsetx = newoffsetx;
				} 
				else 
				{
					dx = 0;
				}

				if(Math.Abs(dy) >= General.Map.Grid.GridSize) 
				{
					dy = General.Map.Grid.GridSize * Math.Sign(dy);
					prevoffsety = newoffsety;
				} 
				else 
				{
					dy = 0;
				}

				if(dx != 0 || dy != 0) mode.ApplyTextureOffsetChange(dx, dy);
			} 
			else 
			{ 
				int newoffsetx = (General.Interface.CtrlState ? startoffsetx : startoffsetx - (int)Math.Round(offsetx));
				int newoffsety = (General.Interface.ShiftState ? startoffsety : startoffsety + (int)Math.Round(offsety));
				mode.ApplyTextureOffsetChange(prevoffsetx - newoffsetx, prevoffsety - newoffsety);
				prevoffsetx = newoffsetx;
				prevoffsety = newoffsety;
			}
			
			mode.ShowTargetInfo();
		}
		
		public virtual void OnChangeTargetBrightness(bool up, bool local)
		{
			if(General.Map.UDMF && (General.Map.Config.DistinctWallBrightness || General.Map.Config.DistinctSidedefPartBrightness) && local)
			{
				string fieldname = "light";
				string fieldabsolutename = "lightabsolute";

				if(General.Map.Config.DistinctSidedefPartBrightness)
				{
					fieldname += "_" + partname;
					fieldabsolutename += "_" + partname;
				}

				int light = Sidedef.Fields.GetValue(fieldname, 0);
				bool absolute = Sidedef.Fields.GetValue(fieldabsolutename, false);
				int newlight;

				if(up)
					newlight = General.Map.Config.BrightnessLevels.GetNextHigher(light, absolute);
				else
					newlight = General.Map.Config.BrightnessLevels.GetNextLower(light, absolute);

				if(newlight == light) return;

				mode.CreateUndo("Change wall brightness", UndoGroup.SurfaceBrightnessChange, Sector.Sector.FixedIndex);
				Sidedef.Fields.BeforeFieldsChange();

				UniFields.SetInteger(Sidedef.Fields, fieldname, newlight, (absolute ? int.MinValue : 0));
				Tools.UpdateLightFogFlag(Sidedef);
				mode.SetActionResult("Changed wall brightness to " + newlight + ".");

                VisualSidedefParts parts = Sector.GetSidedefParts(Sidedef);
                parts.SetupAllParts();
			}
			else if(!Sector.Changed)
			{
				mode.CreateUndo("Change sector brightness", UndoGroup.SectorBrightnessChange, Sector.Sector.FixedIndex);

				if(up)
					Sector.Sector.Brightness = General.Map.Config.BrightnessLevels.GetNextHigher(Sector.Sector.Brightness);
				else
					Sector.Sector.Brightness = General.Map.Config.BrightnessLevels.GetNextLower(Sector.Sector.Brightness);
				
				mode.SetActionResult("Changed sector brightness to " + Sector.Sector.Brightness + ".");

				Sector.Sector.UpdateCache();
				
				Sector.UpdateSectorGeometry(false);
			}
		}

		public virtual bool OnChangeTextureOffset(int horizontal, int vertical, bool doSurfaceAngleCorrection)
		{
			if((General.Map.UndoRedo.NextUndo == null) || (General.Map.UndoRedo.NextUndo.TicketID != undoticket))
				undoticket = mode.CreateUndo("Change texture offsets");

			if(General.Map.UDMF && General.Map.Config.UseLocalSidedefTextureOffsets)
			{
				MoveTextureOffset(-horizontal, -vertical);
				Point p = GetTextureOffset();
				mode.SetActionResult("Changed texture offsets to " + p.X + ", " + p.Y + ".");

				mode.UpdateAlignedSidedefs(new[] { Sidedef }, true);
				return true;
			}
			else
			{
				bool textureloaded = (Texture != null && Texture.IsImageLoaded);
				Sidedef.OffsetX = (Sidedef.OffsetX - horizontal);
				if(textureloaded) Sidedef.OffsetX %= Texture.Width;
				Sidedef.OffsetY = (Sidedef.OffsetY - vertical);
				if(geometrytype != VisualGeometryType.WALL_MIDDLE && textureloaded) Sidedef.OffsetY %= Texture.Height;

				mode.SetActionResult("Changed texture offsets to " + Sidedef.OffsetX + ", " + Sidedef.OffsetY + ".");

				VisualSidedefParts parts = Sector.GetSidedefParts(Sidedef);
				parts.SetupAllParts();
			}

			SectorData sd = mode.GetSectorDataEx(Sector.Sector);
			if(sd != null) sd.Reset(true);

			return true;
		}

		public virtual void OnChangeScale(int incrementX, int incrementY) 
		{
			if(!General.Map.UDMF || Texture == null || !Texture.IsImageLoaded) return;

			if((General.Map.UndoRedo.NextUndo == null) || (General.Map.UndoRedo.NextUndo.TicketID != undoticket))
				undoticket = mode.CreateUndo("Change wall scale");

			string keyX;
			string keyY;

			switch(GeometryType) 
			{
				case VisualGeometryType.WALL_UPPER:
					keyX = "scalex_top";
					keyY = "scaley_top";
					break;

				case VisualGeometryType.WALL_MIDDLE:
					keyX = "scalex_mid";
					keyY = "scaley_mid";
					break;

				case VisualGeometryType.WALL_LOWER:
					keyX = "scalex_bottom";
					keyY = "scaley_bottom";
					break;

				default:
					throw new Exception("OnChangeTextureScale(): Got unknown GeometryType: " + GeometryType);
			}

			double scaleX = Sidedef.Fields.GetValue(keyX, 1.0);
			double scaleY = Sidedef.Fields.GetValue(keyY, 1.0);

			Sidedef.Fields.BeforeFieldsChange();

			if(incrementX != 0) UniFields.SetFloat(Sidedef.Fields, keyX, BuilderModesTools.AdjustTextureScale(scaleX, incrementX), 1.0);
			if(incrementY != 0) UniFields.SetFloat(Sidedef.Fields, keyY, BuilderModesTools.AdjustTextureScale(scaleY, incrementY), 1.0);

			Setup();

			SectorData sd = mode.GetSectorDataEx(Sector.Sector);
			if(sd != null) sd.Reset(true);

			scaleX = Sidedef.Fields.GetValue(keyX, 1.0);
			scaleY = Sidedef.Fields.GetValue(keyY, 1.0);

			mode.SetActionResult("Wall scale changed to " + scaleX.ToString("F04", CultureInfo.InvariantCulture) + ", " + scaleY.ToString("F04", CultureInfo.InvariantCulture) + " (" + (int)Math.Round(Texture.Width / scaleX) + " x " + (int)Math.Round(Texture.Height / scaleY) + ").");
		}

		public virtual void OnPaintSelectBegin()
		{
			mode.PaintSelectType = this.GetType().BaseType;

			if (General.Interface.ShiftState ^ BuilderPlug.Me.AdditivePaintSelect)
			{
				if (!selected)
				{
					selected = true;
					mode.AddSelectedObject(this);
				}
			}
			else if (General.Interface.CtrlState)
			{
				if (selected)
				{
					selected = false;
					mode.RemoveSelectedObject(this);
				}
			}
			else
			{
				if (selected)
					mode.RemoveSelectedObject(this);
				else
					mode.AddSelectedObject(this);

				selected = !selected;
			}
		}

		#endregion
	}
}
