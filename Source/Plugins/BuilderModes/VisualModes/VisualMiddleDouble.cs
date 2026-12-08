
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
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Types;
using CodeImp.DoomBuilder.VisualModes;
using CodeImp.DoomBuilder.Data;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal sealed class VisualMiddleDouble : BaseVisualGeometrySidedef
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		private bool repeatmidtex;
		private int repetitions;
		private Plane topclipplane;
		private Plane bottomclipplane;
		
		#endregion

		#region ================== Properties

		private bool RepeatIndefinitely { get { return repeatmidtex && repetitions == 1; } }
		public override MapElement3D AsMapElement3D { get => new Middle3D(Sidedef); }

		#endregion

		#region ================== Constructor / Setup

		public VisualMiddleDouble(BaseVisualMode mode, VisualSector vs, Sidedef s) : base(mode, vs, s)
		{
			geometrytype = VisualGeometryType.WALL_MIDDLE;
			partname = "mid";
			
			this.RenderPass = RenderPass.Mask;
			
			GC.SuppressFinalize(this);
		}
		
		public override bool Setup()
		{
			setuponloadedtexture = 0;
			if(Sidedef == null || Sidedef.IsDisposed || Sidedef.Line == null
				|| Sidedef.Other == null || Sidedef.Other.IsDisposed || Sidedef.Other.Sector == null)
			{
				base.SetVertices(null);
				return false;
			}

			if(Sidedef.LongMiddleTexture == MapSet.EmptyLongName)
			{
				base.SetVertices(null);
				return false;
			}
			
			Vector2D vl, vr;

			int lightvalue;
			bool lightabsolute;
			GetLightValue(out lightvalue, out lightabsolute);
			
			Vector2D tscale = new Vector2D(Sidedef.Fields.GetValue("scalex_mid", 1.0),
										   Sidedef.Fields.GetValue("scaley_mid", 1.0));
			Vector2D toffset = ReadTextureOffset(Sidedef, "offsetx_mid", "offsety_mid");
			
			if(Sidedef.IsFront) 
			{
				vl = new Vector2D(Sidedef.Line.Start.Position.x, Sidedef.Line.Start.Position.y);
				vr = new Vector2D(Sidedef.Line.End.Position.x, Sidedef.Line.End.Position.y);
			} 
			else 
			{
				vl = new Vector2D(Sidedef.Line.End.Position.x, Sidedef.Line.End.Position.y);
				vr = new Vector2D(Sidedef.Line.Start.Position.x, Sidedef.Line.Start.Position.y);
			}

			SectorData sd = mode.GetSectorData(Sidedef.Sector);
			SectorData osd = mode.GetSectorData(Sidedef.Other.Sector);
			if(!osd.Updated) osd.Update();

			if(Sidedef.LongMiddleTexture != MapSet.EmptyLongName) 
			{
				base.Texture = General.Map.Data.GetTextureImage(Sidedef.LongMiddleTexture);
				if(base.Texture == null || base.Texture is UnknownImage) 
				{
					base.Texture = General.Map.Data.UnknownTexture3D;
					setuponloadedtexture = Sidedef.LongMiddleTexture;
				} 
				else if(!base.Texture.IsImageLoaded) 
				{
					setuponloadedtexture = Sidedef.LongMiddleTexture;
                }
			} 
			else 
			{
				base.Texture = General.Map.Data.MissingTexture3D;
				setuponloadedtexture = 0;
			}

			Vector2D tsz = new Vector2D(base.Texture.ScaledWidth / tscale.x, base.Texture.ScaledHeight / tscale.y);
			Vector2D tof = ScaleTextureOffset(new Vector2D(Sidedef.OffsetX, Sidedef.OffsetY) + toffset, new Vector2D(tscale.x, Math.Abs(tscale.y)));

			double geotop = Math.Min(Sidedef.Sector.CeilHeight, Sidedef.Other.Sector.CeilHeight);
			double geobottom = Math.Max(Sidedef.Sector.FloorHeight, Sidedef.Other.Sector.FloorHeight);
			double geoplanetop = Math.Min(sd.Ceiling.plane.GetZ(vl), osd.Ceiling.plane.GetZ(vl));
			double geoplanebottom = Math.Max(sd.Floor.plane.GetZ(vl), osd.Floor.plane.GetZ(vl));
			double geoplanetopright = Math.Min(sd.Ceiling.plane.GetZ(vr), osd.Ceiling.plane.GetZ(vr));
			double geoplanebottomright = Math.Max(sd.Floor.plane.GetZ(vr), osd.Floor.plane.GetZ(vr));
			bool pegmidtexture = Sidedef.Line.IsFlagSet(General.Map.Config.PegMidtextureFlag);
			bool nomidtextureskew = Sidedef.Line.IsFlagSet(General.Map.Config.NoMidtextureSkewFlag);

			double textop = nomidtextureskew ? geotop : geoplanetop;
			double texbottom = nomidtextureskew ? geobottom : geoplanebottom;

			if (General.Map.UDMF)
			{
				repeatmidtex = Sidedef.IsFlagSet("wrapmidtex") || Sidedef.Line.IsFlagSet("wrapmidtex");
				repetitions = repeatmidtex ? Sidedef.Fields.GetValue("repeatcnt", 0) + 1 : 1;
			}
			else if (General.Map.HEXEN)
			{
				repeatmidtex = Sidedef.Line.Action == 121 && (Sidedef.Line.Args[1] & 16) == 16;
				repetitions = 1;
			}
			else
			{
				repeatmidtex = false;
				repetitions = 1;
			}

			bool textureloaded = base.Texture != null && base.Texture.IsImageLoaded;
			if(!textureloaded)
			{
				textop = geoplanetop;
				texbottom = geoplanebottom;
			}
			else if (!RepeatIndefinitely)
			{
				if (Sidedef.Line.IsFlagSet(General.Map.Config.PegMidtextureFlag))
					textop = texbottom + tof.y + repetitions * Math.Abs(tsz.y);
				else
					textop += tof.y;

				texbottom = textop - repetitions * Math.Abs(tsz.y);
			}
			else
			{
				if (Sidedef.Line.IsFlagSet(General.Map.Config.PegMidtextureFlag))
				{
					texbottom += tof.y;
				}
				else
				{
					textop += tof.y;
				}
			}

			double h = Math.Min(textop, geoplanetop);
			double l = Math.Max(texbottom, geoplanebottom);
			double texturevpeg;

			if (pegmidtexture)
				texturevpeg = repetitions * Math.Abs(tsz.y) - h + texbottom;
			else
				texturevpeg = textop - h;

			double midtextureslant;

			if (nomidtextureskew)
				midtextureslant = 0;
			else if (pegmidtexture)
				midtextureslant = geoplanebottomright - geoplanebottom;
			else
				midtextureslant = geoplanetopright - geoplanetop;

			double newtextop = textop + midtextureslant;
			double newtexbottom = texbottom + midtextureslant;

			double highcut = nomidtextureskew ? geotop : geoplanetopright;
			double rh = Math.Min(highcut, newtextop);

			double newtexturevpeg;

			if (pegmidtexture)
				newtexturevpeg = repetitions * Math.Abs(tsz.y) - rh + newtexbottom;
			else
				newtexturevpeg = newtextop - rh;

			double leftV = pegmidtexture ? texturevpeg + h - l : texturevpeg;
			TexturePlane tp = TexturePlane.FromWall(
				new Vector3D(vl.x, vl.y, pegmidtexture ? l : h),
				new Vector3D(vr.x, vr.y, rh),
				new Vector2D(tof.x, leftV) / tsz,
				new Vector2D(tof.x + Sidedef.Line.Length, newtexturevpeg) / tsz,
				1.0 / tsz.y);

			top = sd.Ceiling.plane;
			bottom = sd.Floor.plane;

			WallPolygon poly = new WallPolygon();
			poly.Add(new Vector3D(vl.x, vl.y, sd.Floor.plane.GetZ(vl)));
			poly.Add(new Vector3D(vl.x, vl.y, sd.Ceiling.plane.GetZ(vl)));
			poly.Add(new Vector3D(vr.x, vr.y, sd.Ceiling.plane.GetZ(vr)));
			poly.Add(new Vector3D(vr.x, vr.y, sd.Floor.plane.GetZ(vr)));

			int lightlevel = lightabsolute ? lightvalue : sd.Ceiling.brightnessbelow + lightvalue;

			PixelColor wallbrightness = PixelColor.FromInt(mode.CalculateBrightness(lightlevel, Sidedef));
			PixelColor wallcolor = PixelColor.Modulate(sd.Ceiling.colorbelow, wallbrightness);
			fogfactor = CalculateFogFactor(lightlevel);
			poly.color = wallcolor.WithAlpha(255).ToInt();

			CropPoly(ref poly, osd.Ceiling.plane, true);
			CropPoly(ref poly, osd.Floor.plane, true);



			if (!nomidtextureskew)
			{
				bottomclipplane = CreateEndpointPlane(vl, vr, texbottom, newtexbottom, true);
				topclipplane = CreateEndpointPlane(vl, vr, textop, newtextop, false);
			}
			else
			{
				topclipplane = new Plane(new Vector3D(0, 0, -1), textop);
				bottomclipplane = new Plane(new Vector3D(0, 0, 1), -texbottom);
			}

			CropPoly(ref poly, topclipplane, true);
			CropPoly(ref poly, bottomclipplane, true);

			List<WallPolygon> polygons = new List<WallPolygon> { poly };

				top = osd.Ceiling.plane;
				bottom = osd.Floor.plane;

				List<WorldVertex> verts = CreatePolygonVertices(polygons, tp, sd, lightvalue, lightabsolute);
				if(verts.Count > 2) 
				{
					byte alpha = SetLinedefRenderstyle(true);
					if(alpha < 255) 
					{
						for(int i = 0; i < verts.Count; i++) 
						{
							WorldVertex v = verts[i];
							v.c = PixelColor.FromInt(v.c).WithAlpha(alpha).ToInt();
							verts[i] = v;
						}
					}

					base.SetVertices(verts);

					UpdateSkew();

					return true;
				}
			
			base.SetVertices(null);
			return false;
		}
		
		#endregion

		#region ================== Methods

		public override bool PickFastReject(Vector3D from, Vector3D to, Vector3D dir)
		{
				if((pickintersect.z < bottomclipplane.GetZ(pickintersect)) ||
				   (pickintersect.z > topclipplane.GetZ(pickintersect)))
				   return false;
			
			return base.PickFastReject(from, to, dir);
		}

		public override bool PickAccurate(Vector3D from, Vector3D to, Vector3D dir, ref double u_ray) 
		{
			if(!BuilderPlug.Me.AlphaBasedTextureHighlighting || !Texture.IsImageLoaded || (!Texture.IsTranslucent && !Texture.IsMasked)) return base.PickAccurate(from, to, dir, ref u_ray);

			double u;
			new Line2D(from, to).GetIntersection(Sidedef.Line.Line, out u);
			if(Sidedef != Sidedef.Line.Front) u = 1.0f - u;

            int imageWidth = Texture.GetAlphaTestWidth();
            int imageHeight = Texture.GetAlphaTestHeight();

            Vector2D imgscale = new Vector2D((double)Texture.Width / imageWidth, (double)Texture.Height / imageHeight);
            Vector2D texscale = (Texture is HiResImage) ? imgscale * Texture.Scale : Texture.Scale;

            int ox = (int)Math.Floor((u * Sidedef.Line.Length * UniFields.GetFloat(Sidedef.Fields, "scalex_mid", 1.0f) / texscale.x
                + ((Sidedef.OffsetX + UniFields.GetFloat(Sidedef.Fields, "offsetx_mid")) / imgscale.x))
                % imageWidth);

            int oy;
				double zoffset = bottomclipplane.GetZ(pickintersect);
                oy = (int)Math.Ceiling(((pickintersect.z - zoffset) * UniFields.GetFloat(Sidedef.Fields, "scaley_mid", 1.0f) / texscale.y) % imageHeight);

            if (ox < 0) ox += imageWidth;
            if (oy < 0) oy += imageHeight;

            Point pixelpos = new Point(General.Clamp(ox, 0, imageWidth - 1), General.Clamp(imageHeight - oy, 0, imageHeight - 1));
            return (Texture.AlphaTestPixel(pixelpos.X, pixelpos.Y) && base.PickAccurate(from, to, dir, ref u_ray));
		}
		
		public override string GetTextureName()
		{
			return this.Sidedef.MiddleTexture;
		}

		protected override void SetTexture(string texturename)
		{
			this.Sidedef.SetTextureMid(texturename);
			mode.RequestUsedTexturesUpdate();
			mode.UpdateAlignedSidedefs(new[] { Sidedef }, true);
		}

		protected override void SetTextureOffsetX(int x)
		{
			Sidedef.Fields.BeforeFieldsChange();
			Sidedef.Fields["offsetx_mid"] = new UniValue(UniversalType.Float, (double)x);
		}

		protected override void SetTextureOffsetY(int y)
		{
			Sidedef.Fields.BeforeFieldsChange();
			Sidedef.Fields["offsety_mid"] = new UniValue(UniversalType.Float, (double)y);
		}

		protected override void MoveTextureOffset(int offsetx, int offsety)
		{
			Sidedef.Fields.BeforeFieldsChange();
			bool worldpanning = this.Texture.WorldPanning || General.Map.Data.MapInfo.ForceWorldPanning;
			double oldx = Sidedef.Fields.GetValue("offsetx_mid", 0.0);
			double oldy = Sidedef.Fields.GetValue("offsety_mid", 0.0);
			double scalex = Sidedef.Fields.GetValue("scalex_mid", 1.0);
			double scaley = Sidedef.Fields.GetValue("scaley_mid", 1.0);
			bool textureloaded = (Texture != null && Texture.IsImageLoaded);
			double width = textureloaded ? (worldpanning ? this.Texture.ScaledWidth / scalex : this.Texture.Width) : -1;
			double height = textureloaded ? (worldpanning ? this.Texture.ScaledHeight / scaley : this.Texture.Height) : -1;

			Sidedef.Fields["offsetx_mid"] = new UniValue(UniversalType.Float, GetNewTexutreOffset(oldx, offsetx, width));

			bool dontClamp = true;
			Sidedef.Fields["offsety_mid"] = new UniValue(UniversalType.Float, GetNewTexutreOffset(oldy, offsety, dontClamp ? double.MaxValue : Texture.Height));
		}

		protected override Point GetTextureOffset()
		{
			double oldx = Sidedef.Fields.GetValue("offsetx_mid", 0.0);
			double oldy = Sidedef.Fields.GetValue("offsety_mid", 0.0);
			return new Point((int)oldx, (int)oldy);
		}

		protected override void ResetTextureScale() 
		{
			Sidedef.Fields.BeforeFieldsChange();
			if(Sidedef.Fields.ContainsKey("scalex_mid")) Sidedef.Fields.Remove("scalex_mid");
			if(Sidedef.Fields.ContainsKey("scaley_mid")) Sidedef.Fields.Remove("scaley_mid");
		}

		public override void OnTextureFit(FitTextureOptions options) 
		{
			if(!General.Map.UDMF) return;
			if(string.IsNullOrEmpty(Sidedef.MiddleTexture) || Sidedef.MiddleTexture == "-" || !Texture.IsImageLoaded) return;
			FitTexture(options);
			Setup();
		}

		private static Plane CreateEndpointPlane(Vector2D left, Vector2D right,
			double leftheight, double rightheight, bool up)
		{
			Line2D line = new Line2D(left, right);
			Vector2D third = line.GetPerpendicular() * 10.0 + left;
			return new Plane(new Vector3D(left, leftheight),
				new Vector3D(right, rightheight), new Vector3D(third, leftheight), up);
		}

		


		public void UpdateSkew()
		{
			skew = new Vector2f(0.0f);

			if (!General.Map.Config.SidedefTextureSkewing)
				return;

			if (General.Map.Config.SkewStyle == Config.SkewStyle.GZDoom)
			{
				int skewtype = Sidedef.Fields.GetValue("skew_middle", 0);

				if (skewtype > 0 && skewtype <= 4 && Texture != null)
				{
					Plane plane;
					Vector2D start = Sidedef.IsFront ? Sidedef.Line.Start.Position : Sidedef.Line.End.Position;
					Vector2D end = Sidedef.IsFront ? Sidedef.Line.End.Position : Sidedef.Line.Start.Position;

					if (skewtype == 1)
						plane = Sector.GetSectorData().Floor.plane;
					else if (skewtype == 2)
						plane = Sector.GetSectorData().Ceiling.plane;
					else if (skewtype == 3)
						plane = mode.GetSectorData(Sidedef.Other.Sector).Floor.plane;
					else
						plane = mode.GetSectorData(Sidedef.Other.Sector).Ceiling.plane;

					double leftz = plane.GetZ(start);
					double rightz = plane.GetZ(end);

					skew = new Vector2f(
						Vertices.Min(v => v.u),
						(float)((rightz - leftz) / Sidedef.Line.Length * ((double)Texture.Width / Texture.Height) * Sidedef.Fields.GetValue("scaley_mid", 1.0) / Sidedef.Fields.GetValue("scalex_mid", 1.0))
						);
				}
			}
			else if (General.Map.Config.SkewStyle == Config.SkewStyle.EternityEngine)
			{
				string skewtype = Sidedef.Fields.GetValue("skew_middle_type", "none");

				if ((skewtype == "front_floor" || skewtype == "front_ceiling" || skewtype == "back_floor" || skewtype == "back_ceiling") && Texture != null)
				{
					double leftz, rightz;

					if (skewtype == "front_floor")
					{
						if (Sidedef.IsFront)
						{
							Plane plane = Sector.GetSectorData().Floor.plane;
							leftz = plane.GetZ(Sidedef.Line.Start.Position);
							rightz = plane.GetZ(Sidedef.Line.End.Position);
						}
						else
						{
							Plane plane = mode.GetSectorData(Sidedef.Other.Sector).Floor.plane;
							leftz = plane.GetZ(Sidedef.Line.End.Position);
							rightz = plane.GetZ(Sidedef.Line.Start.Position);
						}
					}
					else if (skewtype == "front_ceiling")
					{
						if (Sidedef.IsFront)
						{
							Plane plane = Sector.GetSectorData().Ceiling.plane;
							leftz = plane.GetZ(Sidedef.Line.Start.Position);
							rightz = plane.GetZ(Sidedef.Line.End.Position);
						}
						else
						{
							Plane plane = mode.GetSectorData(Sidedef.Other.Sector).Ceiling.plane;
							leftz = plane.GetZ(Sidedef.Line.End.Position);
							rightz = plane.GetZ(Sidedef.Line.Start.Position);
						}
					}
					else if (skewtype == "back_floor")
					{
						if (Sidedef.IsFront)
						{
							Plane plane = mode.GetSectorData(Sidedef.Other.Sector).Floor.plane;
							leftz = plane.GetZ(Sidedef.Line.Start.Position);
							rightz = plane.GetZ(Sidedef.Line.End.Position);
						}
						else
						{
							Plane plane = Sector.GetSectorData().Floor.plane;
							leftz = plane.GetZ(Sidedef.Line.End.Position);
							rightz = plane.GetZ(Sidedef.Line.Start.Position);
						}
					}
					else
					{
						if (Sidedef.IsFront)
						{
							Plane plane = mode.GetSectorData(Sidedef.Other.Sector).Ceiling.plane;
							leftz = plane.GetZ(Sidedef.Line.Start.Position);
							rightz = plane.GetZ(Sidedef.Line.End.Position);
						}
						else
						{
							Plane plane = Sector.GetSectorData().Ceiling.plane;
							leftz = plane.GetZ(Sidedef.Line.End.Position);
							rightz = plane.GetZ(Sidedef.Line.Start.Position);
						}
					}

					skew = new Vector2f(
						Vertices.Min(v => v.u),
						(float)((rightz - leftz) / Sidedef.Line.Length * ((double)Texture.Width / Texture.Height))
						);
				}
			}
		}

		







		private (Plane, Plane) CreateSkewClipPlanes(double textop, double texbottom, SectorData sd, SectorData osd)
		{
			if (General.Map.Config.SkewStyle == Config.SkewStyle.GZDoom)
			{
				int skewtype = Sidedef.Fields.GetValue("skew_middle", 0);

				if(skewtype > 0 && skewtype <= 4)
				{
					double diff;
					Line2D line;

					if (skewtype == 1)
						(diff, line) = GetZDiff(true, Sidedef.IsFront);
					else if(skewtype == 2)
						(diff, line) = GetZDiff(false, Sidedef.IsFront);
					else if(skewtype == 3)
						(diff, line) = GetZDiff(true, !Sidedef.IsFront);
					else
						(diff, line) = GetZDiff(false, !Sidedef.IsFront);

					Vector2D v3 = line.GetPerpendicular() * 10 + line.v1;

					Plane topplane = new Plane(
						new Vector3D(line.v1, textop),
						new Vector3D(line.v2, textop + diff),
						new Vector3D(v3, textop),
						false);

					Plane bottomplane = new Plane(
						new Vector3D(line.v1, texbottom),
						new Vector3D(line.v2, texbottom + diff),
						new Vector3D(v3, textop),
						true);

					return (topplane, bottomplane);
				}
				else
				{
					return (
						new Plane(new Vector3D(0, 0, -1), textop),
						new Plane(new Vector3D(0, 0, 1), -texbottom)
					);
				}
			}
			else if (General.Map.Config.SkewStyle == Config.SkewStyle.EternityEngine)
			{
				string skewtype = Sidedef.Fields.GetValue("skew_middle_type", "none");
				if ((skewtype == "front_floor" || skewtype == "front_ceiling" || skewtype == "back_floor" || skewtype == "back_ceiling") && Texture != null)
				{
					double diff;
					Line2D line;

					if (skewtype == "front_ceiling")
						(diff, line) = GetZDiff(false, true);
					else if (skewtype == "back_ceiling")
						(diff, line) = GetZDiff(false, false);
					else if (skewtype == "front_floor")
						(diff, line) = GetZDiff(true, true);
					else
						(diff, line) = GetZDiff(true, false);

					Vector2D v3 = line.GetPerpendicular() * 10 + line.v1;

					Plane topplane = new Plane(
						new Vector3D(line.v1, textop),
						new Vector3D(line.v2, textop + diff),
						new Vector3D(v3, textop),
						false);

					Plane bottomplane = new Plane(
						new Vector3D(line.v1, texbottom),
						new Vector3D(line.v2, texbottom + diff),
						new Vector3D(v3, textop),
						true);

					return (topplane, bottomplane);

				}
				else
				{
					return (
						new Plane(new Vector3D(0, 0, -1), textop),
						new Plane(new Vector3D(0, 0, 1), -texbottom)
					);
				}
			}
			else
			{
				return (
					new Plane(new Vector3D(0, 0, -1), textop),
					new Plane(new Vector3D(0, 0, 1), -texbottom)
				);
			}

			(double, Line2D) GetZDiff(bool floor, bool front)
			{
				double leftz, rightz;
				Vector2D ls, le;

				if (Sidedef.IsFront)
				{
					ls = Sidedef.Line.Start.Position;
					le = Sidedef.Line.End.Position;

					if (floor)
					{
						if (front)
						{
							leftz = sd.Floor.plane.GetZ(Sidedef.Line.Start.Position);
							rightz = sd.Floor.plane.GetZ(Sidedef.Line.End.Position);
						}
						else
						{
							leftz = osd.Floor.plane.GetZ(Sidedef.Line.Start.Position);
							rightz = osd.Floor.plane.GetZ(Sidedef.Line.End.Position);
						}
					}
					else
					{
						if (front)
						{
							leftz = sd.Ceiling.plane.GetZ(Sidedef.Line.Start.Position);
							rightz = sd.Ceiling.plane.GetZ(Sidedef.Line.End.Position);
						}
						else
						{
							leftz = osd.Ceiling.plane.GetZ(Sidedef.Line.Start.Position);
							rightz = osd.Ceiling.plane.GetZ(Sidedef.Line.End.Position);
						}
					}
				}
				else
				{
					ls = Sidedef.Line.End.Position;
					le = Sidedef.Line.Start.Position;

					if (floor)
					{
						if (front)
						{
							leftz = osd.Floor.plane.GetZ(Sidedef.Line.End.Position);
							rightz = osd.Floor.plane.GetZ(Sidedef.Line.Start.Position);
						}
						else
						{
							leftz = sd.Floor.plane.GetZ(Sidedef.Line.End.Position);
							rightz = sd.Floor.plane.GetZ(Sidedef.Line.Start.Position);
						}
					}
					else
					{
						if (front)
						{
							leftz = osd.Ceiling.plane.GetZ(Sidedef.Line.End.Position);
							rightz = osd.Ceiling.plane.GetZ(Sidedef.Line.Start.Position);
						}
						else
						{
							leftz = sd.Ceiling.plane.GetZ(Sidedef.Line.End.Position);
							rightz = sd.Ceiling.plane.GetZ(Sidedef.Line.Start.Position);
						}
					}
				}

				return (rightz - leftz, new Line2D(ls, le));
			}
		}

		#endregion
	}
}
