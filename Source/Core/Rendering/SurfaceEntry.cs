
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

using System.Drawing;

#endregion

namespace CodeImp.DoomBuilder.Rendering
{
	internal class SurfaceEntry
	{
		public int numvertices;
		public int bufferindex;
		
		public RectangleF bbox;
		
		public int vertexoffset;
		
		public FlatVertex[] floorvertices;
		public FlatVertex[] ceilvertices;
		
		public long floortexture;
		public long ceiltexture;

		public bool hidden;

        public double desaturation;
		
		internal SurfaceEntry(int numvertices, int bufferindex, int vertexoffset)
		{
			this.numvertices = numvertices;
			this.bufferindex = bufferindex;
			this.vertexoffset = vertexoffset;
		}

		internal SurfaceEntry(SurfaceEntry oldentry)
		{
			this.numvertices = oldentry.numvertices;
			this.bufferindex = oldentry.bufferindex;
			this.vertexoffset = oldentry.vertexoffset;
		}

		public void UpdateBBox()
		{
			float left = float.MaxValue;
			float right = float.MinValue;
			float top = float.MaxValue;
			float bottom = float.MinValue;
			
			for(int i = 0; i < floorvertices.Length; i++)
			{
				if(floorvertices[i].x < left) left = floorvertices[i].x;
				if(floorvertices[i].x > right) right = floorvertices[i].x;
				if(floorvertices[i].y < top) top = floorvertices[i].y;
				if(floorvertices[i].y > bottom) bottom = floorvertices[i].y;
			}

			bbox = new RectangleF(left, top, right - left, bottom - top);
		}
	}
}
