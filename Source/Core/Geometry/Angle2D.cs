	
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

#endregion

namespace CodeImp.DoomBuilder.Geometry
{
	public struct Angle2D
	{
		#region ================== Constants

		public const double PI = Math.PI;
		public const double PIHALF = Math.PI * 0.5;
		public const double PI2 = Math.PI * 2;
		public const double PIDEG = 57.295779513082320876798154814105;
		public const double SQRT2 = 1.4142135623730950488016887242097;
		
		#endregion

		#region ================== Methods

		public static double DoomToReal(int doomangle)
		{
			return Math.Round(Normalized(DegToRad((doomangle + 90))), 4);
		}

		public static int RealToDoom(double realangle)
		{
			return (int)Math.Round(RadToDeg(Normalized(realangle - PIHALF)));
		}

		public static double DegToRad(double deg)
		{
			return deg / PIDEG;
		}

		public static double RadToDeg(double rad)
		{
			return rad * PIDEG;
		}

		public static double Normalized(double a)
		{
			while(a < 0f) a += PI2;
			while(a >= PI2) a -= PI2;
			return a;
		}

		public static double Difference(double a, double b)
		{
			double d = Normalized(a) - Normalized(b);

			if(d < 0f) d += PI2;
			if(d > PI) d = PI2 - d;

			return d;
		}

		public static double GetAngle(Vector2D p1, Vector2D p2, Vector2D p3)
		{
			Vector2D ab = new Vector2D(p2.x - p1.x, p2.y - p1.y);
			Vector2D cb = new Vector2D(p2.x - p3.x, p2.y - p3.y);

			double dot = (ab.x * cb.x + ab.y * cb.y);

			double abSqr = ab.x * ab.x + ab.y * ab.y;
			double cbSqr = cb.x * cb.x + cb.y * cb.y;

			double cosSqr = dot * dot / abSqr / cbSqr;

			double cos2 = 2.0f * cosSqr - 1.0f;

			double alpha2 =
				(cos2 <= -1) ? PI :
				(cos2 >= 1) ? 0.0 :
				Math.Acos(cos2);

			double rs = alpha2 * 0.5;


			if(dot < 0) rs = PI - rs;

			double det = (ab.x * cb.y - ab.y * cb.x);
			if(det < 0) rs = (2.0 * PI) - rs;

			return rs;
		}
		
		#endregion
	}
}
