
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
using CodeImp.DoomBuilder.Map;

#endregion

namespace CodeImp.DoomBuilder.Geometry
{
	public sealed class LinedefAngleSorter : IComparer<Linedef>
	{
		private readonly Linedef baseline;
		private readonly bool front;
		private readonly Vertex basevertex;
		private readonly bool coincidentendpoints;

		public LinedefAngleSorter(Linedef baseline, bool front, Vertex fromvertex)
			: this(baseline, front, fromvertex, false) { }

		internal LinedefAngleSorter(Linedef baseline, bool front, Vertex fromvertex, bool coincidentendpoints)
		{
			this.coincidentendpoints = coincidentendpoints;
			this.baseline = baseline;
			this.basevertex = fromvertex;
			
			if(baseline.End == basevertex) this.front = !front; else this.front = front;

			GC.SuppressFinalize(this);
		}

		private bool IsBaseVertex(Vertex vertex)
		{
			return vertex == basevertex || (coincidentendpoints && vertex.Position == basevertex.Position);
		}

		private double CalculateRelativeAngle(Linedef a, Linedef b)
		{
			double ana = a.Angle; if(IsBaseVertex(a.End)) ana += Angle2D.PI;
			double anb = b.Angle; if(IsBaseVertex(b.End)) anb += Angle2D.PI;

			double n = Angle2D.Difference(ana, anb);
			
			Vector2D va = (IsBaseVertex(a.Start) ? a.End.Position : a.Start.Position);
			Vector2D vb = (IsBaseVertex(b.Start) ? b.End.Position : b.Start.Position);

			double s = Line2D.GetSideOfLine(va, vb, basevertex.Position);
			if(((s < 0) && front) || ((s > 0) && !front)) n = Angle2D.PI2 - n;
			
			return n;
		}
		
		public int Compare(Linedef x, Linedef y)
		{
			double ax = CalculateRelativeAngle(baseline, x);
			double ay = CalculateRelativeAngle(baseline, y);
			
			return Math.Sign(ay - ax);
		}
	}
}
