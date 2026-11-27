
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
	public struct Vector2D
	{
		#region ================== Constants

		private const double TINY_VALUE = 0.0000000001f;

		#endregion

		#region ================== Variables

		public double x;
		public double y;
		
		#endregion
		
		#region ================== Constructors

		public Vector2D(double x, double y)
		{
			this.x = x;
			this.y = y;
		}

		public Vector2D(Vector3D v)
		{
			this.x = v.x;
			this.y = v.y;
		}
		
		#endregion

		#region ================== Statics

		public static implicit operator Vector3D(Vector2D a)
		{
			return new Vector3D(a);
		}

		public static Vector2D operator +(Vector2D a, Vector2D b)
		{
			return new Vector2D(a.x + b.x, a.y + b.y);
		}

		public static Vector2D operator +(double a, Vector2D b)
		{
			return new Vector2D(a + b.x, a + b.y);
		}

		public static Vector2D operator +(Vector2D a, double b)
		{
			return new Vector2D(a.x + b, a.y + b);
		}

		public static Vector2D operator -(Vector2D a, Vector2D b)
		{
			return new Vector2D(a.x - b.x, a.y - b.y);
		}

		public static Vector2D operator -(Vector2D a, double b)
		{
			return new Vector2D(a.x - b, a.y - b);
		}

		public static Vector2D operator -(double a, Vector2D b)
		{
			return new Vector2D(a - b.x, a - b.y);
		}

		public static Vector2D operator -(Vector2D a)
		{
			return new Vector2D(-a.x, -a.y);
		}

		public static Vector2D operator *(double s, Vector2D a)
		{
			return new Vector2D(a.x * s, a.y * s);
		}

		public static Vector2D operator *(Vector2D a, double s)
		{
			return new Vector2D(a.x * s, a.y * s);
		}

		public static Vector2D operator *(Vector2D a, Vector2D b)
		{
			return new Vector2D(a.x * b.x, a.y * b.y);
		}

		public static Vector2D operator /(double s, Vector2D a)
		{
			return new Vector2D(a.x / s, a.y / s);
		}

		public static Vector2D operator /(Vector2D a, double s)
		{
			return new Vector2D(a.x / s, a.y / s);
		}

		public static Vector2D operator /(Vector2D a, Vector2D b)
		{
			return new Vector2D(a.x / b.x, a.y / b.y);
		}

		public static double DotProduct(Vector2D a, Vector2D b)
		{
			return a.x * b.x + a.y * b.y;
		}

		public static Vector2D CrossProduct(Vector2D a, Vector2D b)
		{
			Vector2D result = new Vector2D();

			result.x = a.y * b.x;
			result.y = a.x * b.y;
			return result;
		}
		
		public static bool operator ==(Vector2D a, Vector2D b)
		{
			return (a.x == b.x) && (a.y == b.y);
		}

		public static bool operator !=(Vector2D a, Vector2D b)
		{
			return (a.x != b.x) || (a.y != b.y);
		}
		
		public static Vector2D Reflect(Vector2D v, Vector2D m)
		{
			double dp = Vector2D.DotProduct(m, v);

			Vector2D mv = new Vector2D();
			mv.x = v.x - (2f * m.x * dp);
			mv.y = v.y - (2f * m.y * dp);

			return mv;
		}

		public static Vector2D Reversed(Vector2D v)
		{
			return new Vector2D(-v.x, -v.y);
		}

		public static Vector2D FromAngle(double angle)
		{
			return new Vector2D(Math.Sin(angle), -Math.Cos(angle));
		}

		public static Vector2D FromAngle(double angle, double length)
		{
			return FromAngle(angle) * length;
		}

		public static double GetAngle(Vector2D a, Vector2D b)
		{
			return -Math.Atan2(-(a.y - b.y), (a.x - b.x)) + Angle2D.PIHALF;
		}

		public static double DistanceSq(Vector2D a, Vector2D b)
		{
			Vector2D d = a - b;
			return d.GetLengthSq();
		}

		public static double Distance(Vector2D a, Vector2D b)
		{
			Vector2D d = a - b;
			return d.GetLength();
		}

		public static double ManhattanDistance(Vector2D a, Vector2D b)
		{
			Vector2D d = a - b;
			return Math.Abs(d.x) + Math.Abs(d.y);
		}
		
		#endregion

		#region ================== Methods

		public Vector2D GetPerpendicular()
		{
			return new Vector2D(-y, x);
		}
		
		public Vector2D GetSign()
		{
			return new Vector2D(Math.Sign(x), Math.Sign(y));
		}
		
		public double GetAngle()
		{
			double angle = -Math.Atan2(-y, x) + Angle2D.PIHALF;
			if(angle < 0f) angle += Angle2D.PI2;
			return angle;
		}

		public double GetLength()
		{
			return Math.Sqrt(x * x + y * y);
		}

		public double GetLengthSq()
		{
			return x * x + y * y;
		}

		public double GetManhattanLength()
		{
			return Math.Abs(x) + Math.Abs(y);
		}

		public Vector2D GetNormal()
		{
			double lensq = this.GetLengthSq();
			if(lensq > TINY_VALUE)
			{
				double mul = 1f / Math.Sqrt(lensq);
				return new Vector2D(x * mul, y * mul);
			}
			else
			{
				return new Vector2D(0f, 0f);
			}
		}

		public Vector2D GetScaled(double s)
		{
			return new Vector2D(x * s, y * s);
		}

		public Vector2D GetFixedLength(double l)
		{
			return this.GetNormal().GetScaled(l);
		}
		
		public override string ToString()
		{
			return x + ", " + y;
		}

		public Vector2D GetTransformed(double offsetx, double offsety, double scalex, double scaley)
		{
			return new Vector2D((x + offsetx) * scalex, (y + offsety) * scaley);
		}

		public Vector2D GetInvTransformed(double invoffsetx, double invoffsety, double invscalex, double invscaley)
		{
			return new Vector2D((x * invscalex) + invoffsetx, (y * invscaley) + invoffsety);
		}
		
		public Vector2D GetRotated(double theta)
		{
			double cos = Math.Cos(theta);
			double sin = Math.Sin(theta);
			double rx = cos * x - sin * y;
			double ry = sin * x + cos * y;
			return new Vector2D(rx, ry);
		}

		public bool IsFinite()
		{
			return !double.IsNaN(x) && !double.IsNaN(y) && !double.IsInfinity(x) && !double.IsInfinity(y);
		}

		public override int GetHashCode() 
		{
			return base.GetHashCode();
		}

		public override bool Equals(object obj) 
		{
			if(!(obj is Vector2D)) return false;

			Vector2D other = (Vector2D)obj;

			if(x != other.x) return false;
			if(y != other.y) return false;
			return true;
		}

		#endregion
	}
}
