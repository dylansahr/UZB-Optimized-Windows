#region === Copyright (c) 2010 Pascal van der Heiden ===

using System.Collections.Generic;
using CodeImp.DoomBuilder.Geometry;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal class WallPolygon : List<Vector3D>
	{
		public int color;
		
		public WallPolygon() { }
		public WallPolygon(int capacity) : base(capacity) { }
		
		public void CopyProperties(WallPolygon target)
		{
			target.color = this.color;
		}
	}
}
