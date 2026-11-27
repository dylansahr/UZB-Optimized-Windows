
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
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.IO;

#endregion

namespace CodeImp.DoomBuilder.Map
{
	public sealed class Vertex : SelectableElement
	{
		#region ================== Constants
		
		public const int BUFFERVERTICES = 1;
		public const int RENDERPRIMITIVES = 1;
		
		#endregion

		#region ================== Variables

		private MapSet map;
		
		private LinkedListNode<Vertex> selecteditem;

		private Vector2D pos;

		private double zfloor;
		private double zceiling;

		private LinkedList<Linedef> linedefs;
		
		private Vertex clone;
		private int serializedindex;
		
		#endregion

		#region ================== Properties

		public MapSet Map { get { return map; } }
		public ICollection<Linedef> Linedefs { get { return linedefs; } }
		public Vector2D Position { get { return pos; } }
		internal Vertex Clone { get { return clone; } set { clone = value; } }
		internal int SerializedIndex { get { return serializedindex; } set { serializedindex = value; } }
		public double ZCeiling {
			get { return zceiling; }
			set {
				if(zceiling != value) 
				{
					BeforeFieldsChange();
					zceiling = value;
				}
			}
		}
		public double ZFloor {
			get { return zfloor; }
			set {
				if(zfloor != value) 
				{
					BeforeFieldsChange();
					zfloor = value;
				}
			}
		}

		#endregion

		#region ================== Constructor / Disposer

		internal Vertex(MapSet map, int listindex, Vector2D pos)
		{
            if (double.IsNaN(pos.x) ||
				double.IsNaN(pos.y))
            {
                throw new Exception("Tried to create a vertex at coordinates NaN,NaN");
            }

            this.elementtype = MapElementType.VERTEX;
			this.map = map;
			this.linedefs = new LinkedList<Linedef>();
			this.listindex = listindex;
			this.pos = pos;
			this.zceiling = float.NaN;
			this.zfloor = float.NaN;
			
			if(map == General.Map.Map)
				General.Map.UndoRedo.RecAddVertex(this);
			
			GC.SuppressFinalize(this);
		}

		public override void Dispose()
		{
			if(!isdisposed)
			{
				isdisposed = true;

				if(map.AutoRemove)
				{
					foreach(Linedef ld in linedefs) ld.Dispose();
				}
				else
				{
					foreach(Linedef ld in linedefs) ld.DetachVertexP(this);
				}
				
				if(map == General.Map.Map)
					General.Map.UndoRedo.RecRemVertex(this);
				
				map.RemoveVertex(listindex);

				linedefs = null;
				map = null;

				isdisposed = false;

				base.Dispose();
			}
		}

		#endregion

		#region ================== Management

		protected override void BeforePropsChange()
		{
			if(map == General.Map.Map)
				General.Map.UndoRedo.RecPrpVertex(this);
		}

		internal LinkedListNode<Linedef> AttachLinedefP(Linedef l)
		{
			return linedefs.AddLast(l);
		}

		internal void DetachLinedefP(LinkedListNode<Linedef> l)
		{
			if(!isdisposed)
			{
				linedefs.Remove(l);

				if((linedefs.Count == 0) && map.AutoRemove)
				{
					this.Dispose();
				}
			}
		}

		new internal void ReadWrite(IReadWriteStream s)
		{
			if(!s.IsWriting) BeforePropsChange();
			
			base.ReadWrite(s);
			
			s.rwVector2D(ref pos);
			s.rwDouble(ref zceiling);
			s.rwDouble(ref zfloor);
			
			if(s.IsWriting)
			{
				foreach(Linedef l in linedefs) l.NeedUpdate();
			}
		}

		protected override void DoSelect()
		{
			base.DoSelect();
			selecteditem = map.SelectedVertices.AddLast(this);
		}

		protected override void DoUnselect()
		{
			base.DoUnselect();
			if(selecteditem.List != null) selecteditem.List.Remove(selecteditem);
			selecteditem = null;
		}

		#endregion
		
		#region ================== Methods

		public void CopyPropertiesTo(Vertex v)
		{
			v.BeforePropsChange();
			
			v.pos = pos;
			v.zceiling = zceiling;
			v.zfloor = zfloor;
			base.CopyPropertiesTo(v);
		}
		
		public double DistanceToSq(Vector2D p)
		{
			return (p.x - pos.x) * (p.x - pos.x) + (p.y - pos.y) * (p.y - pos.y);
		}
		
		public double DistanceTo(Vector2D p)
		{
			return Vector2D.Distance(p, pos);
		}

		public Linedef NearestLinedef(Vector2D pos) { return MapSet.NearestLinedef(linedefs, pos); }

		public void Move(Vector2D newpos)
		{
			if(newpos != pos)
			{
				BeforePropsChange();
				
				pos = newpos;

				#if DEBUG
				if(double.IsNaN(pos.x) || double.IsNaN(pos.y) ||
				   double.IsInfinity(pos.x) || double.IsInfinity(pos.y))
				{
					General.Fail("Invalid vertex position! The given vertex coordinates cannot be NaN or Infinite.");
				}
				#endif

				foreach(Linedef l in linedefs) l.NeedUpdate();
				General.Map.IsChanged = true;
			}
		}

		public void SnapToAccuracy()
		{
			SnapToAccuracy(!General.Settings.SnapToInteger);
		}

		public void SnapToAccuracy(bool usepreciseposition)
		{
			Vector2D newpos = new Vector2D(Math.Round(pos.x, (usepreciseposition ? General.Map.FormatInterface.VertexDecimals : 0)),
										   Math.Round(pos.y, (usepreciseposition ? General.Map.FormatInterface.VertexDecimals : 0)));
			this.Move(newpos);
		}

		public void SnapToGrid()
		{
			this.Move(General.Map.Grid.SnappedToGrid(pos));
		}
		
		public void Join(Vertex other)
		{
			if (double.IsNaN(other.ZCeiling)) other.ZCeiling = zceiling;
			if (double.IsNaN(other.ZFloor)) other.ZFloor = zfloor;

			if(this.Selected) other.Selected = true;
			if(this.marked) other.marked = true;

			if(linedefs.Count > 0)
			{
				while(linedefs != null)
				{
					if(linedefs.First.Value.Start == this)
						linedefs.First.Value.SetStartVertex(other);
					else
						linedefs.First.Value.SetEndVertex(other);
				}
			}
			else
			{
				this.Dispose();
			}

			General.Map.IsChanged = true;
		}

		/// <summary>
		/// Changes the thing's index to a new index.
		/// </summary>
		/// <param name="newindex">The new index to set</param>
		public void ChangeIndex(int newindex)
		{
			General.Map.UndoRedo.RecIndexVertex(Index, newindex);
			map?.ChangeVertexIndex(Index, newindex);
		}

		public override string ToString()
		{
#if DEBUG
			return "Vertex " + Index + " (" + pos + (marked ? "; marked" : "") + ")";
#else
			return "Vertex (" + pos + ")";
#endif
		}

		#endregion
	}
}
