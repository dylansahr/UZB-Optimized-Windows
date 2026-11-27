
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

#endregion

namespace CodeImp.DoomBuilder.Geometry
{
	[Serializable]
	public sealed class EarClipPolygon : LinkedList<EarClipVertex>
	{
		#region ================== Variables

		private List<EarClipPolygon> children;
		private bool inner;

		#endregion

		#region ================== Properties

		public List<EarClipPolygon> Children { get { return children; } }
		public bool Inner { get { return inner; } set { inner = value; } }

		#endregion

		#region ================== Constructors

		internal EarClipPolygon()
		{
			children = new List<EarClipPolygon>();
		}

		internal EarClipPolygon(EarClipPolygon p, EarClipVertex add) : base(p)
		{
			base.AddLast(add);
			children = new List<EarClipPolygon>();
		}

		#endregion
		
		#region ================== Methods

		public void Add(EarClipPolygon p)
		{
			foreach(EarClipVertex v in p) base.AddLast(v);
		}

		public double CalculateArea()
		{
			double area = 0;
            LinkedListNode<EarClipVertex> v = First;
            do
            {

                EarClipVertex v1 = v.Value;
                EarClipVertex v2 = (v.Next != null) ? v.Next.Value : First.Value;

                area += (v2.Position.x + v1.Position.x) * (v2.Position.y - v1.Position.y);

                v = v.Next;

            }
            while (v != null);
			return Math.Abs(area * 0.5f);
		}
		
		public RectangleF CreateBBox()
		{
			double left = float.MaxValue;
			double right = float.MinValue;
			double top = float.MaxValue;
			double bottom = float.MinValue;
			foreach(EarClipVertex v in this)
			{
				if(v.Position.x < left) left = v.Position.x;
				if(v.Position.x > right) right = v.Position.x;
				if(v.Position.y < top) top = v.Position.y;
				if(v.Position.y > bottom) bottom = v.Position.y;
			}
			return new RectangleF((float)left, (float)top, (float)(right - left), (float)(bottom - top));
		}
		
		public bool Intersect(Vector2D p)
		{
			Vector2D v1 = base.Last.Value.Position;
			LinkedListNode<EarClipVertex> n = base.First;
			uint c = 0;
			Vector2D v2;
			
			while(n != null)
			{
				v2 = n.Value.Position;

				if(v1.y != v2.y
				  && p.y >  (v1.y < v2.y ? v1.y : v2.y)
				  && p.y <= (v1.y > v2.y ? v1.y : v2.y)
				  && (p.x < (v1.x < v2.x ? v1.x : v2.x) || (p.x <= (v1.x > v2.x ? v1.x : v2.x)
						&& (v1.x == v2.x || p.x <= ((p.y - v1.y) * (v2.x - v1.x) / (v2.y - v1.y) + v1.x))))) 
					c++;

				v1 = v2;
				n = n.Next;
			}

			if(c % 2 != 0)
			{
				foreach(EarClipPolygon child in children)
				{
					if(child.Intersect(p)) return false;
				}

				return true;
			}

			return false;
		}
		
		public bool InsertChild(EarClipPolygon p)
		{
			if(p.Count == 0) return false;
			
			foreach(EarClipPolygon child in children)
			{
				if(child.InsertChild(p)) return true;
			}

			if(this.Intersect(p.First.Value.Position))
			{
				p.Inner = !inner;
				children.Add(p);
				return true;
			}

			return false;
		}
		
		#endregion
	}
}
