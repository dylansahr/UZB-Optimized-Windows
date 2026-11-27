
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

#endregion

namespace CodeImp.DoomBuilder.Rendering
{
	internal class SurfaceUpdate
	{
		public readonly int numvertices;

		public FlatVertex[] floorvertices;
		public FlatVertex[] ceilvertices;
		
		public long floortexture;
		public long ceiltexture;

		public bool hidden;

		public double desaturation;
		
		internal SurfaceUpdate(int numvertices, bool updatefloor, bool updateceiling)
		{
			this.numvertices = numvertices;
			this.floortexture = 0;
			this.ceiltexture = 0;
			
			this.floorvertices = (updatefloor ? new FlatVertex[numvertices] : null);
			this.ceilvertices = (updateceiling ? new FlatVertex[numvertices] : null);

			this.hidden = false;
            this.desaturation = 0f;
		}
	}
}
