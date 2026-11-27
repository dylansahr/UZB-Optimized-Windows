#region ================== Namespaces

using System;
using System.Collections.Generic;
using System.Drawing;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.VisualModes;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal sealed class VisualFogBoundary : BaseVisualGeometrySidedef
	{
		#region ================== Variables

		#endregion

		#region ================== Properties

		public override MapElement3D AsMapElement3D { get => null; }

		#endregion
		
		#region ================== Constructor / Setup

		public VisualFogBoundary(BaseVisualMode mode, VisualSector vs, Sidedef s) : base(mode, vs, s)
		{
			geometrytype = VisualGeometryType.FOG_BOUNDARY;
			
			this.RenderPass = RenderPass.Additive;
			
			GC.SuppressFinalize(this);
		}
		
		public override bool Setup()
		{
			if(Sidedef == null || Sidedef.IsDisposed || Sidedef.Line == null
				|| Sidedef.Other == null || Sidedef.Other.IsDisposed || Sidedef.Other.Sector == null)
			{
				base.SetVertices(null);
				return false;
			}

			if(!IsFogBoundary()) return false;

			int lightvalue;
			bool lightabsolute;
			GetLightValue(out lightvalue, out lightabsolute);

			Vector2D vl, vr;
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

			base.Texture = General.Map.Data.BlackTexture;

			TexturePlane tp = new TexturePlane();
			float floorbias = (Sidedef.Sector.CeilHeight == Sidedef.Sector.FloorHeight) ? 1.0f : 0.0f;
			float zoffset = Sidedef.Sector.CeilHeight - Sidedef.Other.Sector.CeilHeight;

			if(zoffset > 0) tp.tlt.y -= zoffset;
			tp.trb.x = tp.tlt.x + Sidedef.Line.Length;
			tp.trb.y = tp.tlt.y + (Sidedef.Sector.CeilHeight - (Sidedef.Sector.FloorHeight + floorbias));

			tp.vlt = new Vector3D(vl.x, vl.y, Sidedef.Sector.CeilHeight);
			tp.vrb = new Vector3D(vr.x, vr.y, Sidedef.Sector.FloorHeight + floorbias);

			tp.trt = new Vector2D(tp.trb.x, tp.tlt.y);
			tp.vrt = new Vector3D(tp.vrb.x, tp.vrb.y, tp.vlt.z);

			top = sd.Ceiling.plane;
			bottom = sd.Floor.plane;

			WallPolygon poly = new WallPolygon();
			poly.Add(new Vector3D(vl.x, vl.y, sd.Floor.plane.GetZ(vl)));
			poly.Add(new Vector3D(vl.x, vl.y, sd.Ceiling.plane.GetZ(vl)));
			poly.Add(new Vector3D(vr.x, vr.y, sd.Ceiling.plane.GetZ(vr)));
			poly.Add(new Vector3D(vr.x, vr.y, sd.Floor.plane.GetZ(vr)));

			int lightlevel = sd.Ceiling.brightnessbelow + lightvalue;

			fogfactor = CalculateFogFactor(lightlevel);
			poly.color = PixelColor.INT_WHITE;

			CropPoly(ref poly, osd.Ceiling.plane, true);
			CropPoly(ref poly, osd.Floor.plane, true);

			List<WallPolygon> polygons = new List<WallPolygon> { poly };

			top = osd.Ceiling.plane;
			bottom = osd.Floor.plane;

			List<WorldVertex> verts = CreatePolygonVertices(polygons, tp, sd, lightvalue, lightabsolute);
			if(verts.Count > 2)
			{
				base.SetVertices(verts);
				return true;
			}

			base.SetVertices(null);
			return false;
		}

		#endregion

		#region ================== Methods

		private bool IsFogBoundary()
		{
			if(Sidedef.Sector.Index == Sidedef.Other.Sector.Index) return false;
			if(Sidedef.Sector.HasSkyCeiling && Sidedef.Other.Sector.HasSkyCeiling) return false;
			return (Sidedef.Sector.FogMode > SectorFogMode.CLASSIC && Sidedef.Other.Sector.FogMode <= SectorFogMode.CLASSIC);
		}

		public override bool PickFastReject(Vector3D from, Vector3D to, Vector3D dir) { return false; }

		public override bool PickAccurate(Vector3D from, Vector3D to, Vector3D dir, ref double u_ray) { return false; }

		protected override void SetTextureOffsetX(int x) { }
		protected override void SetTextureOffsetY(int y) { }
		protected override void MoveTextureOffset(int offsetx, int offsety) { }
		protected override Point GetTextureOffset() { return Point.Empty; }

		#endregion
	}
}
