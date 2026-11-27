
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

using System.Collections.Generic;
using CodeImp.DoomBuilder.Map;

#endregion

namespace CodeImp.DoomBuilder.Geometry
{
	public sealed class LinedefTracePath : List<Linedef>
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		#endregion

		#region ================== Properties

		#endregion

		#region ================== Constructor / Disposer

		public LinedefTracePath()
		{
		}

		public LinedefTracePath(IEnumerable<Linedef> lines) : base(lines)
		{
		}

		public LinedefTracePath(ICollection<LinedefSide> lines) : base(lines.Count)
		{
			foreach(LinedefSide ls in lines) base.Add(ls.Line);
		}

		public LinedefTracePath(LinedefTracePath p, Linedef add) : base(p)
		{
			base.Add(add);
		}

		#endregion

		#region ================== Methods

		public bool CheckIsClosed()
		{
			if(base.Count > 1)
			{
				return (base[0].Start == base[base.Count - 1].Start) ||
					   (base[0].Start == base[base.Count - 1].End) ||
					   (base[0].End == base[base.Count - 1].Start) ||
					   (base[0].End == base[base.Count - 1].End);
			}
			else
			{
				return false;
			}
		}
		
		public EarClipPolygon MakePolygon(bool startfront)
		{
			EarClipPolygon p = new EarClipPolygon();
			bool forward = startfront;
			
			if(base.Count > 0)
			{
				if(forward)
					p.AddLast(new EarClipVertex(base[0].Start.Position, base[0].Front));
				else
					p.AddLast(new EarClipVertex(base[0].End.Position, base[0].Back));
				
				for(int i = 1; i < base.Count; i++)
				{
					if((base[i - 1].Start == base[i].Start) ||
					   (base[i - 1].End == base[i].End))
						forward = !forward;

					if(forward)
						p.AddLast(new EarClipVertex(base[i].Start.Position, base[i].Front));
					else
						p.AddLast(new EarClipVertex(base[i].End.Position, base[i].Back));
				}
			}
			
			return p;
		}

		#endregion
	}
}
