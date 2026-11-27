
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
using System.Drawing;

#endregion

namespace CodeImp.DoomBuilder.Rendering
{
	internal class FlatQuad
	{
		#region ================== Variables

		private FlatVertex[] vertices;
		private PrimitiveType type;
		private int numvertices;
		
		#endregion

		#region ================== Properties

		public FlatVertex[] Vertices { get { return vertices; } }
		public PrimitiveType Type { get { return type; } }
		
		#endregion

		#region ================== Constructors

		public FlatQuad(PrimitiveType type, float left, float top, float right, float bottom)
		{
			Initialize(type);
			
			switch(type)
			{
				case PrimitiveType.TriangleList:
					SetTriangleListCoordinates(left, top, right, bottom, 0f, 0f, 1f, 1f);
					break;
				case PrimitiveType.TriangleStrip:
					SetTriangleStripCoordinates(left, top, right, bottom, 0f, 0f, 1f, 1f);
					break;
			}
			
			GC.SuppressFinalize(this);
		}

		public FlatQuad(PrimitiveType type, float left, float top, float right, float bottom, float twidth, float theight)
		{
			Initialize(type);

			float twd = 1f / twidth;
			float thd = 1f / theight;
			
			switch(type)
			{
				case PrimitiveType.TriangleList:
					SetTriangleListCoordinates(left, top, right, bottom, twd, thd, 1f - twd, 1f - thd);
					break;
				case PrimitiveType.TriangleStrip:
					SetTriangleStripCoordinates(left, top, right, bottom, twd, thd, 1f - twd, 1f - thd);
					break;
			}
			
			GC.SuppressFinalize(this);
		}

		public FlatQuad(PrimitiveType type, RectangleF pos, float tl, float tt, float tr, float tb)
		{
			Initialize(type);

			switch(type)
			{
				case PrimitiveType.TriangleList:
					SetTriangleListCoordinates(pos.Left, pos.Top, pos.Right, pos.Bottom, tl, tt, tr, tb);
					break;
				case PrimitiveType.TriangleStrip:
					SetTriangleStripCoordinates(pos.Left, pos.Top, pos.Right, pos.Bottom, tl, tt, tr, tb);
					break;
			}

			GC.SuppressFinalize(this);
		}

		public FlatQuad(PrimitiveType type, float left, float top, float right, float bottom, float tl, float tt, float tr, float tb)
		{
			Initialize(type);
			
			switch(type)
			{
				case PrimitiveType.TriangleList:
					SetTriangleListCoordinates(left, top, right, bottom, tl, tt, tr, tb);
					break;
				case PrimitiveType.TriangleStrip:
					SetTriangleStripCoordinates(left, top, right, bottom, tl, tt, tr, tb);
					break;
			}

			GC.SuppressFinalize(this);
		}

		#endregion

		#region ================== Methods

		public void SetColors(int color)
		{
			for(int i = 0; i < numvertices; i++)
				vertices[i].c = color;
		}

		public void SetColors(int clt, int crt, int clb, int crb)
		{
			switch(type)
			{
				case PrimitiveType.TriangleList:
					vertices[0].c = clt;
					vertices[1].c = crt;
					vertices[2].c = clb;
					vertices[3].c = clb;
					vertices[4].c = crt;
					vertices[5].c = crb;
					break;
				case PrimitiveType.TriangleStrip:
					vertices[0].c = clt;
					vertices[1].c = crt;
					vertices[2].c = clb;
					vertices[3].c = crb;
					break;
			}
		}

		private void SetTriangleListCoordinates(float vl, float vt, float vr, float vb,
												float tl, float tt, float tr, float tb)
		{
			vertices[0].x = vl;
			vertices[0].y = vt;
			vertices[1].x = vr;
			vertices[1].y = vt;
			vertices[2].x = vl;
			vertices[2].y = vb;
			vertices[3].x = vl;
			vertices[3].y = vb;
			vertices[4].x = vr;
			vertices[4].y = vt;
			vertices[5].x = vr;
			vertices[5].y = vb;
			
			vertices[0].u = tl;
			vertices[0].v = tt;
			vertices[1].u = tr;
			vertices[1].v = tt;
			vertices[2].u = tl;
			vertices[2].v = tb;
			vertices[3].u = tl;
			vertices[3].v = tb;
			vertices[4].u = tr;
			vertices[4].v = tt;
			vertices[5].u = tr;
			vertices[5].v = tb;
		}

		private void SetTriangleStripCoordinates(float vl, float vt, float vr, float vb,
												 float tl, float tt, float tr, float tb)
		{
			vertices[0].x = vl;
			vertices[0].y = vt;
			vertices[1].x = vr;
			vertices[1].y = vt;
			vertices[2].x = vl;
			vertices[2].y = vb;
			vertices[3].x = vr;
			vertices[3].y = vb;

			vertices[0].u = tl;
			vertices[0].v = tt;
			vertices[1].u = tr;
			vertices[1].v = tt;
			vertices[2].u = tl;
			vertices[2].v = tb;
			vertices[3].u = tr;
			vertices[3].v = tb;
		}
		
		private void Initialize(PrimitiveType type)
		{
			this.type = type;

			switch(type)
			{
				case PrimitiveType.TriangleList: numvertices = 6; break;
				case PrimitiveType.TriangleStrip: numvertices = 4; break;
				default: throw new NotSupportedException("Unsupported PrimitiveType");
			}
			
			vertices = new FlatVertex[numvertices];

			for(int i = 0; i < numvertices; i++)
			{
				vertices[i].c = -1;
			}
		}

		#endregion
		
		#region ================== Rendering

		public void Render(RenderDevice device)
		{
			device.Draw(type, 0, 2, vertices);
		}
		
		#endregion
	}
}
