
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
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Types;
using CodeImp.DoomBuilder.VisualModes;
using CodeImp.DoomBuilder.Data;
using System.Windows.Forms;


#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal class VisualMiddle3D : BaseVisualGeometrySidedef
	{
		#region ================== Constants

		#endregion
		
		#region ================== Variables

		protected Effect3DFloor extrafloor;
		protected TexturePlane? srb2textureplane;

		#endregion

		#region ================== Properties

		public Effect3DFloor ExtraFloor { get { return extrafloor; } }
		public override MapElement3D AsMapElement3D
		{
			get
			{
				Linedef controlline = GetControlLinedef();
				return (controlline != null && Sidedef != null && !Sidedef.IsDisposed)
					? new ThreeDFloorSide3D(controlline, Sidedef) : null;
			}
		}

		#endregion

		#region ================== Constructor / Setup

		public VisualMiddle3D(BaseVisualMode mode, VisualSector vs, Sidedef s) : base(mode, vs, s)
		{
			geometrytype = VisualGeometryType.WALL_MIDDLE_3D;
			partname = "mid";
			
			GC.SuppressFinalize(this);
		}
		
		public override bool Setup() { return this.Setup(this.extrafloor); }
		public bool Setup(Effect3DFloor extrafloor)
		{
			setuponloadedtexture = 0;
			srb2textureplane = null;
			this.extrafloor = extrafloor;
			Sidedef sourceside;
			if(extrafloor == null || !extrafloor.RenderSides)
			{
				base.SetVertices(null);
				return false;
			}

			if(!TryGetControlSide(out sourceside) || Sidedef == null || Sidedef.IsDisposed
				|| Sidedef.Line == null || Sidedef.Line.IsDisposed || Sidedef.Other == null)
			{
				base.SetVertices(null);
				return false;
			}

			Vector2D vl, vr;

			bool useuppertexture = (sourceside.Line.Args[2] & (int)Effect3DFloor.Flags.UseUpperTexture) == (int)Effect3DFloor.Flags.UseUpperTexture;
			bool uselowertexture = (sourceside.Line.Args[2] & (int)Effect3DFloor.Flags.UseLowerTexture) == (int)Effect3DFloor.Flags.UseLowerTexture;

			int lightvalue;
			bool lightabsolute;
			GetLightValue(out lightvalue, out lightabsolute);

			Vector2D tscale = new Vector2D(sourceside.Fields.GetValue("scalex_mid", 1.0), sourceside.Fields.GetValue("scaley_mid", 1.0));
			Vector2D sourceOffset = ReadTextureOffset(sourceside, "offsetx_mid", "offsety_mid");
			Vector2D targetOffset = ReadTextureOffset(Sidedef, "offsetx_mid", "offsety_mid");
		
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
			
			long texturelong = 0;
			if(useuppertexture) 
			{
				if(Sidedef.LongHighTexture != MapSet.EmptyLongName)
					texturelong = Sidedef.LongHighTexture;
			} 
			else if(uselowertexture) 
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
			
			Vector2D tof = ScaleTextureOffset(new Vector2D(Sidedef.OffsetX + targetOffset.x, sourceside.OffsetY) + sourceOffset, tscale);

			TexturePlane tp;
			if(UsesSRB2TextureMapping)
			{
				tp = BuildSRB2TexturePlane(sourceside, vl, vr, tsz, tof);
				srb2textureplane = tp;
			}
			else tp = BuildTexturePlane(sourceside, vl, vr, tsz, tof);

			SectorData sdo = mode.GetSectorData(Sidedef.Other.Sector);

			double flo = sdo.Floor.plane.GetZ(vl);
			double fro = sdo.Floor.plane.GetZ(vr);
			double clo = sdo.Ceiling.plane.GetZ(vl);
			double cro = sdo.Ceiling.plane.GetZ(vr);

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
				
				int lightlevel = lightabsolute ? lightvalue : sd.Ceiling.brightnessbelow + lightvalue;
				
				PixelColor wallbrightness = PixelColor.FromInt(mode.CalculateBrightness(lightlevel, Sidedef));
				PixelColor wallcolor = PixelColor.Modulate(sd.Ceiling.colorbelow, wallbrightness);
				fogfactor = CalculateFogFactor(lightlevel);
				poly.color = wallcolor.WithAlpha(255).ToInt();

				CropPoly(ref poly, extrafloor.Floor.plane, false);
				CropPoly(ref poly, extrafloor.Ceiling.plane, false);

				List<WallPolygon> polygons = new List<WallPolygon> { poly };
				bool translucent = (extrafloor.RenderAdditive || extrafloor.Alpha < 255);
				foreach(Effect3DFloor ef in sd.ExtraFloors)
				{
					if(ef.Floor == null || ef.Ceiling == null) ef.Update();
					if(!ef.RenderSides && !ef.RenderPlanes) continue;

					bool othertranslucent = (ef.RenderAdditive || ef.Alpha < 255);
					bool sameeffect = object.ReferenceEquals(extrafloor.Linedef, ef.Linedef);
					bool samewatervolume = extrafloor.IsWater && ef.IsWater;
					bool joinedvolume = AreJoinedAcrossBoundary(extrafloor, ef, vl, vr);
					if(ef.Splat && !sameeffect && !joinedvolume) continue;
					if(translucent && othertranslucent
						&& !sameeffect && !samewatervolume && !joinedvolume
						&& !(extrafloor.MergeTranslucentSides && ef.MergeTranslucentSides)) continue;
					if(translucent && !othertranslucent && !ef.ClipSidedefs) continue;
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
						if (extrafloor.Sloped3dFloor) this.RenderPass = RenderPass.Mask;
						else if (extrafloor.RenderAdditive) this.RenderPass = RenderPass.Additive;
						else if(extrafloor.Alpha < 255 || (!extrafloor.Splat && Texture.IsTranslucent)) this.RenderPass = RenderPass.Alpha;
						else this.RenderPass = RenderPass.Mask;

						if(extrafloor.Alpha < 255)
						{
							byte alpha = (byte)General.Clamp(extrafloor.Alpha, 0, 255);
							if(alpha < 255)
							{
								for(int i = 0; i < verts.Count; i++)
								{
									WorldVertex v = verts[i];
									v.c = PixelColor.FromInt(v.c).WithAlpha(alpha).ToInt();
									verts[i] = v;
								}
							}
						}

						base.SetVertices(verts);
						return true;
					}
				}
			}
			
			base.SetVertices(null);
			return false;
		}
		
		#endregion
		
		#region ================== Methods

		private static bool AreJoinedAcrossBoundary(Effect3DFloor first, Effect3DFloor second,
			Vector2D left, Vector2D right)
		{
			if(first == null || second == null || first.Floor == null || first.Ceiling == null
				|| second.Floor == null || second.Ceiling == null || first.Linedef == null
				|| second.Linedef == null || first.Linedef.IsDisposed || second.Linedef.IsDisposed
				|| first.Linedef.Front == null || second.Linedef.Front == null) return false;

			if(first.Linedef.Action != second.Linedef.Action
				|| !object.ReferenceEquals(first.Linedef.Front.Sector, second.Linedef.Front.Sector)
				|| first.Alpha != second.Alpha || first.RenderAdditive != second.RenderAdditive
				|| first.RenderInside != second.RenderInside) return false;

			for(int i = 1; i < first.Linedef.Args.Length && i < second.Linedef.Args.Length; i++)
				if(first.Linedef.Args[i] != second.Linedef.Args[i]) return false;

			const double epsilon = 0.01;
			return Math.Abs(first.Floor.plane.GetZ(left) - second.Floor.plane.GetZ(left)) <= epsilon
				&& Math.Abs(first.Floor.plane.GetZ(right) - second.Floor.plane.GetZ(right)) <= epsilon
				&& Math.Abs(first.Ceiling.plane.GetZ(left) - second.Ceiling.plane.GetZ(left)) <= epsilon
				&& Math.Abs(first.Ceiling.plane.GetZ(right) - second.Ceiling.plane.GetZ(right)) <= epsilon;
		}

		protected TexturePlane BuildSRB2TexturePlane(Sidedef sourceside, Vector2D left, Vector2D right, Vector2D size, Vector2D offset)
		{
			Linedef control = extrafloor.Linedef;
			bool pegBottom = GetSRB2PeggingLine(sourceside).IsFlagSet(General.Map.Config.LowerUnpeggedFlag);

			double leftZ, rightZ;
			if(sourceside.Line.IsFlagSet(General.Map.Config.SlopeSkewFlag))
			{
				Plane slope = (pegBottom ? extrafloor.Ceiling : extrafloor.Floor).plane;
				leftZ = slope.GetZ(left);
				rightZ = slope.GetZ(right);
			}
			else
			{
				Sector model = control.Front.Sector;
				leftZ = rightZ = pegBottom ? model.FloorHeight : model.CeilHeight;
			}

			return TexturePlane.FromWall(new Vector3D(left.x, left.y, leftZ), new Vector3D(right.x, right.y, rightZ),
				offset / size, (offset + new Vector2D(Sidedef.Line.Length, 0.0)) / size, 1.0 / size.y);
		}

		private Linedef GetSRB2PeggingLine(Sidedef sourceside)
		{
			return SRB2FOFOffsets.UsesTransferLine(extrafloor.Linedef) ? sourceside.Line : Sidedef.Line;
		}

		internal override Linedef GetLowerUnpeggedLinedef()
		{
			if(!UsesSRB2TextureMapping) return base.GetLowerUnpeggedLinedef();
			if(SRB2FOFOffsets.UsesTransferLine(extrafloor?.Linedef)) return GetTransferTextureSide()?.Line;
			return TryGetControlSide(out _) ? Sidedef.Line : null;
		}

		internal override Sidedef GetLinedefEditSide(bool editFofTexture)
		{
			if(editFofTexture && UsesSRB2TextureMapping && SRB2FOFOffsets.UsesTransferLine(extrafloor?.Linedef))
				return GetTransferTextureSide();
			return base.GetLinedefEditSide(editFofTexture);
		}

		private Sidedef GetTransferTextureSide()
		{
			return SRB2FOFOffsets.EditableTransferSide(Sidedef, extrafloor.Linedef, extrafloor.TargetSector);
		}

		private TexturePlane BuildTexturePlane(Sidedef sourceside, Vector2D vl, Vector2D vr, Vector2D tsz, Vector2D tof)
		{
			double sourcetopheight = extrafloor.VavoomType ? sourceside.Sector.FloorHeight : sourceside.Sector.CeilHeight;
			double sourcebottomheight = extrafloor.VavoomType ? sourceside.Sector.CeilHeight : sourceside.Sector.FloorHeight;

			Vector3D vlt, vlb, vrt, vrb;
			Vector2D tlt, tlb, trt, trb;
			bool lowerunpegged = sourceside.Line.IsFlagSet(General.Map.Config.LowerUnpeggedFlag);
			bool slopeskew = sourceside.Line.IsFlagSet(General.Map.Config.SlopeSkewFlag);

			double topheight = slopeskew ? extrafloor.Ceiling.plane.GetZ(vl) : sourcetopheight;
			double bottomheight = slopeskew ? extrafloor.Floor.plane.GetZ(vl) : sourcebottomheight;
			double topheight2 = slopeskew ? extrafloor.Ceiling.plane.GetZ(vr) : sourcetopheight;
			double bottomheight2 = slopeskew ? extrafloor.Floor.plane.GetZ(vr) : sourcebottomheight;

			tlt.x = tlb.x = 0;
			trt.x = trb.x = Sidedef.Line.Length;
			tlt.y = !(lowerunpegged ^ slopeskew) ? 0 : -(topheight - bottomheight);
			trt.y = !(lowerunpegged ^ slopeskew) ? 0 : -(topheight2 - bottomheight2);
			tlb.y = !(!lowerunpegged ^ slopeskew) ? 0 : (topheight - bottomheight);
			trb.y = !(!lowerunpegged ^ slopeskew) ? 0 : (topheight2 - bottomheight2);

			tlt += tof;
			tlb += tof;
			trb += tof;
			trt += tof;

			tlt /= tsz;
			tlb /= tsz;
			trb /= tsz;
			trt /= tsz;

			vlt = new Vector3D(vl.x, vl.y, topheight);
			vlb = new Vector3D(vl.x, vl.y, bottomheight);
			vrb = new Vector3D(vr.x, vr.y, bottomheight2);
			vrt = new Vector3D(vr.x, vr.y, topheight2);

			TexturePlane tp = new TexturePlane();
			tp.tlt = lowerunpegged ? tlb : tlt;
			tp.trb = trb;
			tp.trt = trt;
			tp.vlt = lowerunpegged ? vlb : vlt;
			tp.vrb = vrb;
			tp.vrt = vrt;
			return tp;
		}

		internal bool TryGetControlSide(out Sidedef sourceside)
		{
			sourceside = null;
			if(extrafloor == null || extrafloor.Linedef == null || extrafloor.Linedef.IsDisposed)
				return false;

			sourceside = SRB2FOFOffsets.Source(Sidedef, extrafloor.Linedef, extrafloor.TargetSector);
			return sourceside != null && !sourceside.IsDisposed && sourceside.Sector != null
				&& !sourceside.Sector.IsDisposed;
		}

		internal Linedef GetSlopeSkewLinedef()
		{
			if(UsesSRB2TextureMapping && SRB2FOFOffsets.UsesTransferLine(extrafloor?.Linedef))
				return GetTransferTextureSide()?.Line;
			return TryGetControlSide(out Sidedef sourceside) ? sourceside.Line : null;
		}

		public override bool PickFastReject(Vector3D from, Vector3D to, Vector3D dir) 
		{
			Sidedef sourceside;
			if(!TryGetControlSide(out sourceside)) return false;

			if(extrafloor.VavoomType)
				return (pickintersect.z >= top.GetZ(pickintersect)) && (pickintersect.z <= bottom.GetZ(pickintersect));
			return base.PickFastReject(from, to, dir);
		}

		public override bool PickAccurate(Vector3D from, Vector3D to, Vector3D dir, ref double u_ray)
		{
			Sidedef sourceside;
			if(!TryGetControlSide(out sourceside)) return false;
			if(!BuilderPlug.Me.AlphaBasedTextureHighlighting || !Texture.IsImageLoaded || (!Texture.IsTranslucent && !Texture.IsMasked)) return base.PickAccurate(from, to, dir, ref u_ray);

			if(srb2textureplane.HasValue)
			{
				Vector2D uv = srb2textureplane.Value.GetTextureCoordsAt(pickintersect);
				int width = Texture.GetAlphaTestWidth();
				int height = Texture.GetAlphaTestHeight();
				int x = (int)Math.Floor(uv.x * width) % width;
				int y = (int)Math.Floor(uv.y * height) % height;
				return Texture.AlphaTestPixel(x < 0 ? x + width : x, y < 0 ? y + height : y)
					&& base.PickAccurate(from, to, dir, ref u_ray);
			}

			double u;
			new Line2D(from, to).GetIntersection(Sidedef.Line.Line, out u);
			if(Sidedef != Sidedef.Line.Front) u = 1.0f - u;

            int imageWidth = Texture.GetAlphaTestWidth();
            int imageHeight = Texture.GetAlphaTestHeight();

            Vector2D imgscale = new Vector2D((float)Texture.Width / imageWidth, (float)Texture.Height / imageHeight);
            Vector2D texscale = (Texture is HiResImage) ? imgscale * Texture.Scale : Texture.Scale;

			double texoffsetx = Sidedef.OffsetX + UniFields.GetFloat(Sidedef.Fields, "offsetx_mid")
				+ UniFields.GetFloat(sourceside.Fields, "offsetx_mid");
            int ox = (int)Math.Floor((u * Sidedef.Line.Length * UniFields.GetFloat(sourceside.Fields, "scalex_mid", 1.0f) / texscale.x + (texoffsetx / imgscale.x)) % imageWidth);

			double texoffsety = sourceside.OffsetY + UniFields.GetFloat(sourceside.Fields, "offsety_mid");
            int oy = (int)Math.Ceiling(((pickintersect.z - sourceside.Sector.CeilHeight) * UniFields.GetFloat(sourceside.Fields, "scaley_mid", 1.0f) / texscale.y - (texoffsety / imgscale.y)) % imageHeight);

            if (ox < 0) ox += imageWidth;
            if (oy < 0) oy += imageHeight;

            Point pixelpos = new Point(General.Clamp(ox, 0, imageWidth - 1), General.Clamp(imageHeight - oy, 0, imageHeight - 1));
            return (Texture.AlphaTestPixel(pixelpos.X, pixelpos.Y) && base.PickAccurate(@from, to, dir, ref u_ray));
		}

		public override string GetTextureName()
		{
			Sidedef sourceside;
			if(!TryGetControlSide(out sourceside)) return "-";

			if((extrafloor.Linedef.Args[2] & (int)Effect3DFloor.Flags.UseUpperTexture) != 0)
				return Sidedef.HighTexture;
			if((extrafloor.Linedef.Args[2] & (int)Effect3DFloor.Flags.UseLowerTexture) != 0)
				return Sidedef.LowTexture;
			return sourceside.MiddleTexture;
		}

		protected override void SetTexture(string texturename)
		{
			Sidedef sourceside;
			if(!TryGetControlSide(out sourceside)) return;

			if((extrafloor.Linedef.Args[2] & (int)Effect3DFloor.Flags.UseUpperTexture) != 0)
				Sidedef.SetTextureHigh(texturename);
			else if((extrafloor.Linedef.Args[2] & (int)Effect3DFloor.Flags.UseLowerTexture) != 0)
				Sidedef.SetTextureLow(texturename);
			else
				sourceside.SetTextureMid(texturename);

			mode.RequestUsedTexturesUpdate();

			mode.UpdateAlignedSidedefs(new[] { Sidedef, sourceside }, true);
		}

		internal Sidedef GetHorizontalOffsetSide(Sidedef source)
		{
			return mode.CanUseLocalFofOffsetX(Sidedef) ? Sidedef : source;
		}

		protected override void SetTextureOffsetX(int x)
		{
			if(!TryGetControlSide(out Sidedef sourceside)) return;
			Sidedef horizontalSide = GetHorizontalOffsetSide(sourceside);
			horizontalSide.Fields.BeforeFieldsChange();
			UniFields.SetFloat(horizontalSide.Fields, "offsetx_mid", x);
		}

		protected override void SetTextureOffsetY(int y)
		{
			Sidedef sourceside;
			if(!TryGetControlSide(out sourceside)) return;

			sourceside.Fields.BeforeFieldsChange();
			sourceside.Fields["offsety_mid"] = new UniValue(UniversalType.Float, (double)y);
		}

		protected override void MoveTextureOffset(int offsetx, int offsety)
		{
			Sidedef sourceside;
			if(Sidedef == null || Sidedef.IsDisposed || !TryGetControlSide(out sourceside)) return;
			Sidedef horizontalSide = GetHorizontalOffsetSide(sourceside);
			bool worldpanning = Texture.WorldPanning || General.Map.Data.MapInfo.ForceWorldPanning;
			bool loaded = Texture.IsImageLoaded;

			if(offsetx != 0)
			{
				double old = horizontalSide.Fields.GetValue("offsetx_mid", 0.0);
				double scale = sourceside.Fields.GetValue("scalex_mid", 1.0);
				double width = loaded ? (worldpanning ? Texture.ScaledWidth / scale : Texture.Width) : 0.0;
				double offset = horizontalSide == sourceside && width != 0.0
					? GetNewTexutreOffset(old, offsetx, width) : Math.Round(old + offsetx);
				horizontalSide.Fields.BeforeFieldsChange();
				UniFields.SetFloat(horizontalSide.Fields, "offsetx_mid", offset);
			}
			if(offsety != 0)
			{
				double old = sourceside.Fields.GetValue("offsety_mid", 0.0);
				double scale = sourceside.Fields.GetValue("scaley_mid", 1.0);
				double height = loaded ? (worldpanning ? Texture.ScaledHeight / scale : Texture.Height) : 0.0;
				if(offsetx == 0 || horizontalSide != sourceside) sourceside.Fields.BeforeFieldsChange();
				UniFields.SetFloat(sourceside.Fields, "offsety_mid", height != 0.0
					? GetNewTexutreOffset(old, offsety, height) : Math.Round(old + offsety));
			}
		}

		protected override Point GetTextureOffset()
		{
			Sidedef sourceside;
			if(Sidedef == null || Sidedef.IsDisposed || !TryGetControlSide(out sourceside))
				return Point.Empty;

			double oldx = GetHorizontalOffsetSide(sourceside).Fields.GetValue("offsetx_mid", 0.0);
			double oldy = sourceside.Fields.GetValue("offsety_mid", 0.0);
			return new Point((int)oldx, (int)oldy);
		}

		public override Linedef GetControlLinedef()
		{
			Sidedef sourceside;
			return TryGetControlSide(out sourceside) ? extrafloor.Linedef : null;
		}

		public override void OnSelectBegin()
		{
			Sidedef sourceside;
			if(!TryGetControlSide(out sourceside)) return;
			base.OnSelectBegin();
		}

		public override void OnSelectEnd()
		{
			Sidedef sourceside;
			if(!TryGetControlSide(out sourceside))
			{
				mode.UnlockTarget();
				return;
			}

			base.OnSelectEnd();
		}

		public override void OnTextureFit(FitTextureOptions options) 
		{
			Sidedef sourceside;
			if(!TryGetControlSide(out sourceside)) return;
			if(!General.Map.UDMF) return;
			if(string.IsNullOrEmpty(sourceside.MiddleTexture) || sourceside.MiddleTexture == "-" || !Texture.IsImageLoaded) return;
			FitTexture(options);

			mode.GetVisualSector(sourceside.Sector).UpdateSectorGeometry(false);
		}

		public override void OnChangeScale(int incrementX, int incrementY)
		{
			if(!General.Map.UDMF || Texture == null || !Texture.IsImageLoaded) return;
			Sidedef target;
			if(!TryGetControlSide(out target)) return;

			if((General.Map.UndoRedo.NextUndo == null) || (General.Map.UndoRedo.NextUndo.TicketID != undoticket))
				undoticket = mode.CreateUndo("Change wall scale");

			double scaleX = target.Fields.GetValue("scalex_mid", 1.0);
			double scaleY = target.Fields.GetValue("scaley_mid", 1.0);

			target.Fields.BeforeFieldsChange();

			if(incrementX != 0) UniFields.SetFloat(target.Fields, "scalex_mid", BuilderModesTools.AdjustTextureScale(scaleX, incrementX), 1.0);
			if(incrementY != 0) UniFields.SetFloat(target.Fields, "scaley_mid", BuilderModesTools.AdjustTextureScale(scaleY, incrementY), 1.0);

			scaleX = target.Fields.GetValue("scalex_mid", 1.0);
			scaleY = target.Fields.GetValue("scaley_mid", 1.0);

			mode.GetVisualSector(target.Sector).UpdateSectorGeometry(false);

			mode.SetActionResult("Wall scale changed to " + scaleX.ToString("F04", CultureInfo.InvariantCulture) + ", " + scaleY.ToString("F04", CultureInfo.InvariantCulture) + " (" + (int)Math.Round(Texture.Width / scaleX) + " x " + (int)Math.Round(Texture.Height / scaleY) + ").");
		}

		protected override void ResetTextureScale()
		{
			Sidedef target;
			if(!TryGetControlSide(out target)) return;
			target.Fields.BeforeFieldsChange();
			if(target.Fields.ContainsKey("scalex_mid")) target.Fields.Remove("scalex_mid");
			if(target.Fields.ContainsKey("scaley_mid")) target.Fields.Remove("scaley_mid");
		}

		public override void OnResetTextureOffset()
		{
			Sidedef sourceside;
			if(!TryGetControlSide(out sourceside)) return;
			mode.CreateUndo("Reset FOF texture offsets");
			mode.SetActionResult("FOF offsets reset. Target midtexture unchanged.");

			sourceside.OffsetY = 0;

			SetTextureOffsetX(0);
			SetTextureOffsetY(0);

			VisualSidedefParts parts = Sector.GetSidedefParts(Sidedef);
			parts.SetupAllParts();

			mode.GetVisualSector(sourceside.Sector).UpdateSectorGeometry(false);
		}

		public override void OnResetLocalTextureOffset()
		{
			Sidedef sourceside;
			if(!TryGetControlSide(out sourceside)) return;
			if(!General.Map.UDMF || !General.Map.Config.UseLocalSidedefTextureOffsets)
			{
				OnResetTextureOffset();
				return;
			}

			base.OnResetLocalTextureOffset();

			mode.GetVisualSector(sourceside.Sector).UpdateSectorGeometry(false);
		}

		public override bool OnChangeTextureOffset(int horizontal, int vertical, bool doSurfaceAngleCorrection)
		{
			Sidedef sourceside;
			if(!TryGetControlSide(out sourceside) || (horizontal == 0 && vertical == 0)) return false;
			base.OnChangeTextureOffset(horizontal, vertical, doSurfaceAngleCorrection);

			if(General.Map.UDMF && General.Map.Config.UseLocalSidedefTextureOffsets)
			{
				bool localX = horizontal != 0 && GetHorizontalOffsetSide(sourceside) == Sidedef;
				if(vertical != 0 || !localX)
					mode.UpdateAlignedSidedefs(new[] { sourceside }, true);
				mode.SetActionResult(localX && vertical == 0 ? "Changed FOF X on this sidedef."
					: "Changed FOF control offsets. Faces using the same control share its offsets.");
			}
			else
				mode.GetVisualSector(sourceside.Sector).UpdateSectorGeometry(false);

			return true;
		}

		#endregion
	}
}
