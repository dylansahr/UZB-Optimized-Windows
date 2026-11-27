#region ================== Namespaces

using System;
using System.Collections.Generic;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.VisualModes;
using CodeImp.DoomBuilder.Data;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal sealed class VisualMiddleBack : VisualMiddle3D
	{
		#region ================== Constructor / Setup

		public VisualMiddleBack(BaseVisualMode mode, VisualSector vs, Sidedef s) : base(mode, vs, s) { }

		public override bool Setup() { return this.Setup(this.extrafloor); }
		public new bool Setup(Effect3DFloor extrafloor)
		{
			setuponloadedtexture = 0;
			srb2textureplane = null;
			this.extrafloor = extrafloor;
			Sidedef sourceside;
			if(extrafloor == null || !extrafloor.RenderSides || !TryGetControlSide(out sourceside))
			{
				base.SetVertices(null);
				return false;
			}

			Vector2D vl, vr;

			int lightvalue;
			bool lightabsolute;
			GetLightValue(out lightvalue, out lightabsolute);

			Vector2D tscale = new Vector2D(sourceside.Fields.GetValue("scalex_mid", 1.0),
										   sourceside.Fields.GetValue("scaley_mid", 1.0));
            Vector2D tscaleAbs = new Vector2D(Math.Abs(tscale.x), Math.Abs(tscale.y));
			Vector2D toffset1 = ReadTextureOffset(Sidedef, "offsetx_mid", "offsety_mid");
			Vector2D toffset2 = ReadTextureOffset(sourceside, "offsetx_mid", "offsety_mid");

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

			SectorData sd = mode.GetSectorData(Sidedef.Other.Sector);

			long texturelong = 0;
			if((sourceside.Line.Args[2] & (int)Effect3DFloor.Flags.UseUpperTexture) != 0)
			{
				if(Sidedef.LongHighTexture != MapSet.EmptyLongName)
					texturelong = Sidedef.LongHighTexture;
			}
			else if((sourceside.Line.Args[2] & (int)Effect3DFloor.Flags.UseLowerTexture) != 0)
			{
				if(Sidedef.LongLowTexture != MapSet.EmptyLongName)
					texturelong = Sidedef.LongLowTexture;
			}
			else if(sourceside.LongMiddleTexture != MapSet.EmptyLongName)
			{
				texturelong = sourceside.LongMiddleTexture;
			}

			if(texturelong != 0)
			{
				base.Texture = General.Map.Data.GetTextureImage(texturelong);
				if(base.Texture == null || base.Texture is UnknownImage)
				{
					base.Texture = General.Map.Data.UnknownTexture3D;
					setuponloadedtexture = texturelong;
				}
				else if(!base.Texture.IsImageLoaded)
				{
					setuponloadedtexture = texturelong;
				}
			}
			else
			{
				base.Texture = General.Map.Data.MissingTexture3D;
				setuponloadedtexture = 0;
			}

			Vector2D tsz = new Vector2D(base.Texture.ScaledWidth / tscale.x, base.Texture.ScaledHeight / tscale.y);
			Vector2D tof = new Vector2D(Sidedef.OffsetX, 0.0f) + new Vector2D(0.0f, sourceside.OffsetY);
			tof = tof + toffset1 + toffset2;
			TexturePlane tp;
			if(UsesSRB2TextureMapping)
			{
				tof = ScaleTextureOffset(new Vector2D(tof.x, sourceside.OffsetY + toffset2.y), tscale);
				tp = BuildSRB2TexturePlane(sourceside, vl, vr, tsz, tof);
				srb2textureplane = tp;
			}
			else
			{
				tof = tof / tscaleAbs;
				if(General.Map.Config.ScaledTextureOffsets && !base.Texture.WorldPanning)
					tof = tof * base.Texture.Scale;
				tp = BuildInsideTexturePlane(sourceside, vl, vr, tsz, tof);
			}


			double flo = Sector.Floor.Level.plane.GetZ(vl);
			double fro = Sector.Floor.Level.plane.GetZ(vr);
			double clo = Sector.Ceiling.Level.plane.GetZ(vl);
			double cro = Sector.Ceiling.Level.plane.GetZ(vr);

			double fle = sd.Floor.plane.GetZ(vl);
			double fre = sd.Floor.plane.GetZ(vr);
			double cle = sd.Ceiling.plane.GetZ(vl);
			double cre = sd.Ceiling.plane.GetZ(vr);

			double fl = flo > fle ? flo : fle;
			double fr = fro > fre ? fro : fre;
			double cl = clo < cle ? clo : cle;
			double cr = cro < cre ? cro : cre;

			if(((cl - fl) > 0.01f) || ((cr - fr) > 0.01f))
			{
				top = extrafloor.Floor.plane;
				bottom = extrafloor.Ceiling.plane;

				WallPolygon poly = new WallPolygon();
				poly.Add(new Vector3D(vl.x, vl.y, fl));
				poly.Add(new Vector3D(vl.x, vl.y, cl));
				poly.Add(new Vector3D(vr.x, vr.y, cr));
				poly.Add(new Vector3D(vr.x, vr.y, fr));

				int lightlevel;
				PixelColor levelcolor;
				if(((sourceside.Line.Args[2] & (int)Effect3DFloor.Flags.DisableLighting) != 0))
				{
					lightlevel = lightabsolute ? lightvalue : sd.Ceiling.brightnessbelow + lightvalue;
					levelcolor = sd.Ceiling.colorbelow;
				}
				else
				{
					lightlevel = lightabsolute ? lightvalue : sourceside.Sector.Brightness + lightvalue;
					levelcolor = extrafloor.Floor.colorbelow;
				}

				PixelColor wallbrightness = PixelColor.FromInt(mode.CalculateBrightness(lightlevel, Sidedef));
				int wallcolor = PixelColor.Modulate(levelcolor, wallbrightness).WithAlpha((byte)extrafloor.Alpha).ToInt();
				fogfactor = CalculateFogFactor(lightlevel);

				CropPoly(ref poly, bottom, false);
				CropPoly(ref poly, top, false);

				List<WallPolygon> polygons = new List<WallPolygon> { poly };
				foreach(Effect3DFloor ef in sd.ExtraFloors)
				{
					if(ef.Floor == null || ef.Ceiling == null) ef.Update();
					if(!ef.RenderSides && !ef.RenderPlanes) continue;
					if(ef.Splat && ef.Linedef != extrafloor.Linedef) continue;

					if(ef.ClipSidedefs == extrafloor.ClipSidedefs || ef.ClipSidedefs)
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

				if(polygons.Count > 0)
				{
					List<WorldVertex> verts = CreatePolygonVertices(polygons, tp, sd, lightvalue, lightabsolute);
					if(verts.Count > 2)
					{
						if(extrafloor.Sloped3dFloor) this.RenderPass = RenderPass.Mask;
						else if(extrafloor.RenderAdditive) this.RenderPass = RenderPass.Additive;
						else if(extrafloor.Alpha < 255) this.RenderPass = RenderPass.Alpha;
						else this.RenderPass = RenderPass.Mask;

						for(int i = 0; i < verts.Count; i++)
						{
							WorldVertex v = verts[i];
							v.c = wallcolor;
							verts[i] = v;
						}

						base.SetVertices(verts);
						return true;
					}
				}
			}

			base.SetVertices(null);
			return false;
		}

		private TexturePlane BuildInsideTexturePlane(Sidedef sourceside, Vector2D vl, Vector2D vr, Vector2D tsz, Vector2D tof)
		{
			double sourcetopheight = extrafloor.VavoomType ? sourceside.Sector.FloorHeight : sourceside.Sector.CeilHeight;
			double sourcebottomheight = extrafloor.VavoomType ? sourceside.Sector.CeilHeight : sourceside.Sector.FloorHeight;

			TexturePlane tp = new TexturePlane();
			double floorbias = (sourcetopheight == sourcebottomheight) ? 1.0 : 0.0;

			tp.trb.x = tp.tlt.x + Math.Round(Sidedef.Line.Length);
			tp.trb.y = tp.tlt.y + (sourcetopheight - sourcebottomheight) + floorbias;

			tp.tlt += tof;
			tp.trb += tof;

			tp.tlt /= tsz;
			tp.trb /= tsz;

			tp.vlt = new Vector3D(vl.x, vl.y, sourcetopheight);
			tp.vrb = new Vector3D(vr.x, vr.y, sourcebottomheight + floorbias);

			tp.trt = new Vector2D(tp.trb.x, tp.tlt.y);
			tp.vrt = new Vector3D(tp.vrb.x, tp.vrb.y, tp.vlt.z);
			return tp;
		}

		#endregion
	}
}
