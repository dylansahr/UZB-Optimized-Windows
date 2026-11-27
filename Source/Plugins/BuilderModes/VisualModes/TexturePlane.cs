#region === Copyright (c) 2010 Pascal van der Heiden ===

using CodeImp.DoomBuilder.Geometry;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal struct TexturePlane
	{
		public Vector3D vlt;
		public Vector3D vrt;
		public Vector3D vrb;

		public Vector2D tlt;
		public Vector2D trt;
		public Vector2D trb;
		
		public static TexturePlane FromWall(Vector3D left, Vector3D right, Vector2D leftUV, Vector2D rightUV, double verticalScale)
		{
			return new TexturePlane
			{
				vlt = left,
				vrt = right,
				vrb = new Vector3D(right.x, right.y, right.z - 1.0),
				tlt = leftUV,
				trt = rightUV,
				trb = new Vector2D(rightUV.x, rightUV.y + verticalScale)
			};
		}

		public Vector2D GetTextureCoordsAt(Vector3D p)
		{
			Vector3D v31 = vrb - vlt;
			Vector3D v21 = vrt - vlt;
			Vector3D vp1 = p - vlt;

			double d00 = Vector3D.DotProduct(v31, v31);
			double d01 = Vector3D.DotProduct(v31, v21);
			double d02 = Vector3D.DotProduct(v31, vp1);
			double d11 = Vector3D.DotProduct(v21, v21);
			double d12 = Vector3D.DotProduct(v21, vp1);

			double invd = 1.0f / (d00 * d11 - d01 * d01);
			double u = (d11 * d02 - d01 * d12) * invd;
			double v = (d00 * d12 - d01 * d02) * invd;

			Vector2D t21 = trt - tlt;
			Vector2D t31 = trb - tlt;

			return tlt + t31 * u + t21 * v;
		}
	}
}
