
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
	public sealed class EarClipVertex
	{
		#region ================== Variables
		
		private Vector2D pos;
		
		private Sidedef sidedef;
		
		private LinkedListNode<EarClipVertex> vertslink;
		private LinkedListNode<EarClipVertex> reflexlink;
		private LinkedListNode<EarClipVertex> eartiplink;
		
		#endregion

		#region ================== Properties

		public Vector2D Position { get { return pos; } }
		internal LinkedListNode<EarClipVertex> MainListNode { get { return vertslink; } }
		public bool IsReflex { get { return (reflexlink != null); } }
		public bool IsEarTip { get { return (eartiplink != null); } }
		internal Sidedef Sidedef { get { return sidedef; } set { sidedef = value; } }
		
		#endregion

		#region ================== Constructor / Disposer

		internal EarClipVertex(EarClipVertex v)
		{
			this.pos = v.pos;
			this.sidedef = v.sidedef;

			GC.SuppressFinalize(this);
		}

		internal EarClipVertex(EarClipVertex v, Sidedef sidedef)
		{
			this.pos = v.pos;
			this.sidedef = sidedef;
			
			GC.SuppressFinalize(this);
		}

		internal EarClipVertex(Vector2D v, Sidedef sidedef)
		{
			this.pos = v;
			this.sidedef = sidedef;
			
			GC.SuppressFinalize(this);
		}

		internal void Dispose()
		{
			reflexlink = null;
			eartiplink = null;
			vertslink = null;
			sidedef = null;
		}
		
		#endregion

		#region ================== Methods

		internal void SetVertsLink(LinkedListNode<EarClipVertex> link)
		{
			this.vertslink = link;
		}
		
		internal void Remove()
		{
			vertslink.List.Remove(vertslink);
			if(reflexlink != null) reflexlink.List.Remove(reflexlink);
			if(eartiplink != null) eartiplink.List.Remove(eartiplink);
			reflexlink = null;
			eartiplink = null;
			vertslink = null;
		}

		public void AddReflex(LinkedList<EarClipVertex> reflexes)
		{
			#if DEBUG
			if(vertslink == null) throw new Exception();
			#endif
			if(reflexlink == null) reflexlink = reflexes.AddLast(this);
		}

		internal void RemoveReflex()
		{
			if(reflexlink != null) reflexlink.List.Remove(reflexlink);
			reflexlink = null;
		}

		internal void AddEarTip(LinkedList<EarClipVertex> eartips)
		{
			#if DEBUG
			if(vertslink == null) throw new Exception();
			#endif
			if(eartiplink == null) eartiplink = eartips.AddLast(this);
		}

		internal void RemoveEarTip()
		{
			if(eartiplink != null) eartiplink.List.Remove(eartiplink);
			eartiplink = null;
		}
		
		#endregion
	}
}
