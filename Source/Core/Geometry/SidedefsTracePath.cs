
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
	public sealed class SidedefsTracePath : List<Sidedef>
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		#endregion

		#region ================== Properties

		#endregion

		#region ================== Constructor / Disposer

		public SidedefsTracePath()
		{
		}

		public SidedefsTracePath(SidedefsTracePath p, Sidedef add) : base(p)
		{
			base.Add(add);
		}

		#endregion

		#region ================== Methods

		public bool CheckIsClosed()
		{
			if(base.Count > 1)
			{
				return (base[0].Line.Start == base[base.Count - 1].Line.Start) ||
					   (base[0].Line.Start == base[base.Count - 1].Line.End) ||
					   (base[0].Line.End == base[base.Count - 1].Line.Start) ||
					   (base[0].Line.End == base[base.Count - 1].Line.End);
			}
			else
			{
				return false;
			}
		}
		
		public EarClipPolygon MakePolygon()
		{
			EarClipPolygon p = new EarClipPolygon();
			
			if(base.Count > 0)
			{
				for(int i = 0; i < base.Count; i++)
				{
					if(base[i].IsFront)
						p.AddLast(new EarClipVertex(base[i].Line.End.Position, base[i]));
					else
						p.AddLast(new EarClipVertex(base[i].Line.Start.Position, base[i]));
				}
			}
			
			return p;
		}

		#endregion
	}
}
