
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
using System.Collections.ObjectModel;
using CodeImp.DoomBuilder.IO;

#endregion

namespace CodeImp.DoomBuilder.Geometry
{
	/// <summary>
	/// Responsible for creating sector polygons.
	/// Performs triangulation of sectors by using ear clipping.
	/// </summary>
	public sealed class Triangulation
	{
		#region ================== Delegates

		#if DEBUG
		
		public delegate void ShowPolygon(LinkedList<EarClipVertex> p);
		public delegate void ShowEarClip(EarClipVertex[] found, LinkedList<EarClipVertex> remaining);
		public delegate void ShowRemaining(LinkedList<EarClipVertex> remaining);
		
		public ShowPolygon OnShowPolygon;
		public ShowEarClip OnShowEarClip;
		public ShowRemaining OnShowRemaining;
		
		#endif

		#endregion

		#region ================== Constants

		#endregion

		#region ================== Variables

		private ReadOnlyCollection<int> islandvertices;
		
		private ReadOnlyCollection<Vector2D> vertices;

		private ReadOnlyCollection<Sidedef> sidedefs;
		
		private int[] sidedefindices;
		
		#endregion
		
		#region ================== Properties
		
		public ReadOnlyCollection<int> IslandVertices { get { return islandvertices; } }
		public ReadOnlyCollection<Vector2D> Vertices { get { return vertices; } }
		public ReadOnlyCollection<Sidedef> Sidedefs { get { return sidedefs; } }
		
		#endregion
		
		#region ================== Constructor / Disposer

		public static Triangulation Create(Sector sector)
		{
			Triangulation t = new Triangulation();
			t.Triangulate(sector);
			return t;
		}

		public Triangulation()
		{
			islandvertices = Array.AsReadOnly(new int[0]);
			vertices = Array.AsReadOnly(new Vector2D[0]);
			sidedefs = Array.AsReadOnly(new Sidedef[0]);
		}

		public void Triangulate(Sector s)
		{
			List<int> islandslist = new List<int>();
			List<Vector2D> verticeslist = new List<Vector2D>();
			List<Sidedef> sidedefslist = new List<Sidedef>();

			GC.SuppressFinalize(this);
			

			List<EarClipPolygon> polys = DoTrace(s);
			
			DoCutting(polys);
			
			foreach(EarClipPolygon p in polys)
				islandslist.Add(DoEarClip(p, verticeslist, sidedefslist));

			islandvertices = Array.AsReadOnly(islandslist.ToArray());
			vertices = Array.AsReadOnly(verticeslist.ToArray());
			sidedefs = Array.AsReadOnly(sidedefslist.ToArray());
		}

		#endregion
		
		#region ================== Serialization
		
		internal void ReadWrite(IReadWriteStream s)
		{
			if(s.IsWriting)
			{
				s.wInt(islandvertices.Count);
				for(int i = 0; i < islandvertices.Count; i++) s.wInt(islandvertices[i]);
				
				s.wInt(vertices.Count);
				for(int i = 0; i < vertices.Count; i++) s.wVector2D(vertices[i]);
				
				s.wInt(sidedefs.Count);
				for(int i = 0; i < sidedefs.Count; i++)
				{
					if(sidedefs[i] != null)
						s.wInt(sidedefs[i].SerializedIndex);
					else
						s.wInt(-1);
				}
			}
			else
			{
				int c;
				
				s.rInt(out c);
				int[] islandverticeslist = new int[c];
				for(int i = 0; i < c; i++) s.rInt(out islandverticeslist[i]);
				islandvertices = Array.AsReadOnly(islandverticeslist);
				
				s.rInt(out c);
				Vector2D[] verticeslist = new Vector2D[c];
				for(int i = 0; i < c; i++) s.rVector2D(out verticeslist[i]);
				vertices = Array.AsReadOnly(verticeslist);
				
				s.rInt(out c);
				sidedefindices = new int[c];
				for(int i = 0; i < c; i++) s.rInt(out sidedefindices[i]);
			}
		}
		
		internal void PostDeserialize(MapSet map)
		{
			List<Sidedef> sides = new List<Sidedef>(sidedefindices.Length);
			for(int i = 0; i < sidedefindices.Length; i++)
			{
				if(sidedefindices[i] >= 0)
					sides.Add(map.SidedefIndices[sidedefindices[i]]);
				else
					sides.Add(null);
			}
			
			sidedefindices = null;
			
			sidedefs = Array.AsReadOnly(sides.ToArray());
		}
		
		
		#endregion
		
		#region ================== Tracing

		private static List<EarClipPolygon> DoTrace(Sector s)
		{
			Dictionary<Sidedef, bool> todosides = new Dictionary<Sidedef, bool>(s.Sidedefs.Count);
			Dictionary<Vertex, Vertex> ignores = new Dictionary<Vertex,Vertex>();
			List<EarClipPolygon> root = new List<EarClipPolygon>();

			foreach(Sidedef sd in s.Sidedefs) todosides.Add(sd, false);
			
			RemoveDoubleSidedefReferences(todosides, s.Sidedefs);

			while(todosides.Count > 0)
			{
				foreach(Sidedef sd in s.Sidedefs) if(todosides.ContainsKey(sd)) todosides[sd] = false;
				
				Vertex start = FindRightMostVertex(todosides, ignores);

				if(start == null) break;
				
				SidedefsTracePath path = DoTracePath(new SidedefsTracePath(), start, null, s, todosides);

				if(path == null)
				{
					ignores.Add(start, start);
				}
				else
				{
					foreach(Sidedef sd in path) todosides.Remove(sd);

					EarClipPolygon newpoly = path.MakePolygon();
					
					foreach(EarClipPolygon p in root)
					{
						if(p.InsertChild(newpoly))
						{
							newpoly = null;
							break;
						}
					}

					if(newpoly != null)
					{
						newpoly.Inner = false;
						root.Add(newpoly);
					}
				}
			}

			return root;
		}

		private static SidedefsTracePath DoTracePath(SidedefsTracePath history, Vertex fromhere, Vertex findme, Sector sector, Dictionary<Sidedef, bool> sides)
		{
			if(fromhere == findme) return history;

			if(findme == null) findme = fromhere;

			List<Sidedef> allsides = new List<Sidedef>(fromhere.Linedefs.Count * 2);
			foreach(Linedef l in fromhere.Linedefs)
			{
				if(l.Start == fromhere)
				{
					if((l.Front != null) && (l.Front.Sector == sector))
					{
						if(sides.ContainsKey(l.Front) && !sides[l.Front]) allsides.Add(l.Front);
					}
				}
				else
				{
					if((l.Back != null) && (l.Back.Sector == sector))
					{
						if(sides.ContainsKey(l.Back) && !sides[l.Back]) allsides.Add(l.Back);
					}
				}
			}

			if(history.Count > 0)
			{
				SidedefAngleSorter sorter = new SidedefAngleSorter(history[history.Count - 1], fromhere);
				allsides.Sort(sorter);
			}
			
			foreach(Sidedef s in allsides)
			{
				sides[s] = true;
				SidedefsTracePath nextpath = new SidedefsTracePath(history, s);
				Vertex nextvertex = (s.Line.Start == fromhere ? s.Line.End : s.Line.Start);
				
				SidedefsTracePath result = DoTracePath(nextpath, nextvertex, findme, sector, sides);
				if(result != null) return result;
			}

			return null;
		}

		private static void RemoveDoubleSidedefReferences(Dictionary<Sidedef, bool> todosides, ICollection<Sidedef> sides)
		{
			foreach(Sidedef sd in sides)
			{
				if(sd.Other != null)
				{
					if(sd.Sector == sd.Other.Sector)
					{
						todosides.Remove(sd);
					}
				}
			}
		}

		private static Vertex FindRightMostVertex(Dictionary<Sidedef, bool> sides, Dictionary<Vertex, Vertex> ignores)
		{
			Vertex found = null;
			
			foreach(Sidedef sd in sides.Keys)
			{
				if((found == null) && !ignores.ContainsKey(sd.Line.Start)) found = sd.Line.Start;
				if((found == null) && !ignores.ContainsKey(sd.Line.End)) found = sd.Line.End;
				
				if(found != null)
				{
					if((sd.Line.Start.Position.x > found.Position.x) && !ignores.ContainsKey(sd.Line.Start)) found = sd.Line.Start;
					if((sd.Line.End.Position.x > found.Position.x) && !ignores.ContainsKey(sd.Line.End)) found = sd.Line.End;
				}
			}
			
			return found;
		}
		
		#endregion

		#region ================== Cutting

		private void DoCutting(List<EarClipPolygon> polys)
		{
			Queue<EarClipPolygon> todo = new Queue<EarClipPolygon>(polys);
			
			while(todo.Count > 0)
			{
				EarClipPolygon p = todo.Dequeue();

				if(p.Children.Count > 0)
				{
					foreach(EarClipPolygon c in p.Children)
					{
						polys.AddRange(c.Children);
						foreach(EarClipPolygon sc in c.Children) todo.Enqueue(sc);

						c.Children.Clear();
					}

					MergeInnerPolys(p);
				}
			}
		}

		private static void MergeInnerPolys(EarClipPolygon p)
		{
			LinkedList<EarClipPolygon> todo = new LinkedList<EarClipPolygon>(p.Children);

			while(todo.Count > 0)
			{
				LinkedListNode<EarClipPolygon> found = null;
				LinkedListNode<EarClipVertex> foundstart = null;
				LinkedListNode<EarClipPolygon> ip = todo.First;
				while(ip != null)
				{
					LinkedListNode<EarClipVertex> start = FindRightMostVertex(ip.Value);
					if((foundstart == null) || (start.Value.Position.x > foundstart.Value.Position.x))
					{
						found = ip;
						foundstart = start;
					}
					
					ip = ip.Next;
				}
				
				todo.Remove(found);

				SplitOuterWithInner(foundstart, p);
			}
			
			p.Children.Clear();
		}

		private static LinkedListNode<EarClipVertex> FindRightMostVertex(EarClipPolygon p)
		{
			LinkedListNode<EarClipVertex> found = p.First;
			LinkedListNode<EarClipVertex> v = found.Next;
			
			while(v != null)
			{
				if(v.Value.Position.x > found.Value.Position.x) found = v;
				v = v.Next;
			}

			return found;
		}
		
		private static void SplitOuterWithInner(LinkedListNode<EarClipVertex> start, EarClipPolygon p)
		{
			LinkedListNode<EarClipVertex> insertbefore = null;
			double foundu = double.MaxValue;
			Vector2D foundpos = new Vector2D();

			LinkedListNode<EarClipVertex> pr = FindRightMostVertex(p);
			double startx = start.Value.Position.x;
			double endx = pr.Value.Position.x + 10.0f;
			Line2D starttoright = new Line2D(start.Value.Position, new Vector2D(endx, start.Value.Position.y));

			double bonus = starttoright.GetNearestOnLine(new Vector2D(start.Value.Position.x + 0.1f, start.Value.Position.y));
			
			LinkedListNode<EarClipVertex> v1 = p.Last;
			LinkedListNode<EarClipVertex> v2 = p.First;
			while(v2 != null)
			{
				if((v1.Value.Position.x > startx || v2.Value.Position.x > startx) &&
				   (v1.Value.Position.x < endx || v2.Value.Position.x < endx))
				{
					Line2D pl = new Line2D(v1.Value.Position, v2.Value.Position);
					double u, ul;
					pl.GetIntersection(starttoright, out u, out ul);
					if(double.IsNaN(u))
					{
						if(v1.Value.Position.y == start.Value.Position.y)
						{
							
							u = starttoright.GetNearestOnLine(v1.Value.Position);
							ul = starttoright.GetNearestOnLine(v2.Value.Position);
							
							if(u < 0.0f) u = double.MaxValue;
							if(ul < 0.0f) ul = double.MaxValue;

							double insert_u = Math.Min(u, ul);
							Vector2D inserpos = starttoright.GetCoordinatesAt(insert_u);
							
							if(v1.Value.Position.x > v2.Value.Position.x)
							{
								
								LinkedListNode<EarClipVertex> v3 = v2.Next ?? v2.List.First;
								if(v3.Value.Position.y < v2.Value.Position.y)
									insert_u -= bonus;
								
								if(insert_u <= foundu)
								{
									insertbefore = v2.Next ?? v2.List.First;
									foundu = insert_u;
									foundpos = inserpos;
								}
							}
							else
							{
								
								LinkedListNode<EarClipVertex> v3 = v1.Previous ?? v1.List.Last;
								if(v3.Value.Position.y > v1.Value.Position.y)
									insert_u -= bonus;
								
								if(insert_u <= foundu)
								{
									insertbefore = v2;
									foundu = insert_u;
									foundpos = inserpos;
								}
							}
						}
					}
					else if((ul >= 0.0f) && (ul <= 1.0f) && (u > 0.0f) && (u <= foundu))
					{
						insertbefore = v2;
						foundu = u;
						foundpos = starttoright.GetCoordinatesAt(u);
					}
				}
				
				v1 = v2;
				v2 = v2.Next;
			}
			
			if(insertbefore != null)
			{
				Sidedef sd = (insertbefore.Previous == null) ? insertbefore.List.Last.Value.Sidedef : insertbefore.Previous.Value.Sidedef;
				
				EarClipVertex split = new EarClipVertex(foundpos, null);
				
				p.AddBefore(insertbefore, new EarClipVertex(split, sd));
				
				v1 = start;
				do
				{
					p.AddBefore(insertbefore, new EarClipVertex(v1.Value));
					v1 = (v1.Next ?? v1.List.First);
				} while(v1 != start);
				
				p.AddBefore(insertbefore, new EarClipVertex(start.Value, sd));
				if(split.Position != insertbefore.Value.Position)
					p.AddBefore(insertbefore, new EarClipVertex(split, sd));
			}
		}

		#endregion

		#region ================== Ear Clipping

		private int DoEarClip(EarClipPolygon poly, List<Vector2D> verticeslist, List<Sidedef> sidedefslist)
		{
			LinkedList<EarClipVertex> verts = new LinkedList<EarClipVertex>();
			List<EarClipVertex> convexes = new List<EarClipVertex>(poly.Count);
			LinkedList<EarClipVertex> reflexes = new LinkedList<EarClipVertex>();
			LinkedList<EarClipVertex> eartips = new LinkedList<EarClipVertex>();
			LinkedListNode<EarClipVertex> n2;
			EarClipVertex[] t;
			int countvertices = 0;

			foreach(EarClipVertex vec in poly)
				vec.SetVertsLink(verts.AddLast(vec));

			LinkedListNode<EarClipVertex> n1 = verts.First;
			do
			{
				n2 = n1.Next ?? verts.First;
				Vector2D d = n1.Value.Position - n2.Value.Position;
				while((Math.Abs(d.x) < 0.00001f) && (Math.Abs(d.y) < 0.00001f))
				{
					n2.Value.Remove();
					n2 = n1.Next ?? verts.First;
					if(n2 != null) d = n1.Value.Position - n2.Value.Position; else break;
				}

				n1 = n2;
			}
			while(n1 != verts.First);
			
			n1 = verts.First;
			while(n1 != null)
			{
				n2 = n1.Next;
				
				t = GetTriangle(n1.Value);
				
				Line2D a = new Line2D(t[0].Position, t[1].Position);
				Line2D b = new Line2D(t[1].Position, t[2].Position);
				if(Math.Abs(Angle2D.Difference(a.GetAngle(), b.GetAngle())) < 0.00001f)
				{
					n1.Value.Remove();
				}
				
				n1 = n2;
			}

			foreach(EarClipVertex vv in verts)
			{
				if(IsReflex(GetTriangle(vv))) vv.AddReflex(reflexes); else convexes.Add(vv);
			}

			foreach(EarClipVertex cv in convexes)
			{
				t = GetTriangle(cv);
				if(CheckValidEar(t, reflexes)) cv.AddEarTip(eartips);
			}

			#if DEBUG
			if(OnShowPolygon != null) OnShowPolygon(verts);
			#endif
			
			while((eartips.Count > 0) && (verts.Count > 2))
			{
				EarClipVertex v = eartips.First.Value;
				t = GetTriangle(v);

				if(TriangleHasArea(t))
				{
					AddTriangleToList(t, verticeslist, sidedefslist, (verts.Count == 3));
					countvertices += 3;
				}
				
				v.Remove();
				EarClipVertex v1 = t[0];
				EarClipVertex v2 = t[2];

				#if DEBUG
				if(TriangleHasArea(t))
				{
					if(OnShowEarClip != null) OnShowEarClip(t, verts);
				}
				#endif
				
				EarClipVertex[] t1 = GetTriangle(v1);
				if( IsReflex(t1))
				{
					if(!v1.IsReflex) v1.AddReflex(reflexes);
					v1.RemoveEarTip();
				}
				else
				{
					v1.RemoveReflex();
				}
				
				EarClipVertex[] t2 = GetTriangle(v2);
				if( IsReflex(t2))
				{
					if(!v2.IsReflex) v2.AddReflex(reflexes);
					v2.RemoveEarTip();
				}
				else
				{
					v2.RemoveReflex();
				}
				
				if(!v1.IsReflex && ( CheckValidEar(t1, reflexes))) v1.AddEarTip(eartips); else v1.RemoveEarTip();
				if(!v2.IsReflex && ( CheckValidEar(t2, reflexes))) v2.AddEarTip(eartips); else v2.RemoveEarTip();
			}

			#if DEBUG
			if(OnShowRemaining != null) OnShowRemaining(verts);
			#endif
			
			foreach(EarClipVertex ecv in verts) ecv.Dispose();

			return countvertices;
		}

		private static bool CheckValidEar(EarClipVertex[] t, LinkedList<EarClipVertex> reflexes)
		{
			Vector2D pos0 = t[0].Position;
			Vector2D pos1 = t[1].Position;
			Vector2D pos2 = t[2].Position;
			Vector2D vpos;
			LinkedListNode<EarClipVertex> p;
			
			foreach(EarClipVertex rv in reflexes)
			{
				if((rv.Position != pos0) && (rv.Position != pos1) && (rv.Position != pos2))
				{


					if(TriangleHasArea(t))
					{
						pos0 = t[0].Position;
						pos1 = t[1].Position;
						pos2 = t[2].Position;
						p = rv.MainListNode;
						vpos = p.Value.Position;

						if( vpos.x < Math.Min(pos0.x, Math.Min(pos1.x, pos2.x)) ||
							vpos.x > Math.Max(pos0.x, Math.Max(pos1.x, pos2.x)) ||
							vpos.y < Math.Min(pos0.y, Math.Min(pos1.y, pos2.y)) ||
							vpos.y > Math.Max(pos0.y, Math.Max(pos1.y, pos2.y))) continue;

						double lineside01 = Line2D.GetSideOfLine(pos0, pos1, vpos);
						double lineside12 = Line2D.GetSideOfLine(pos1, pos2, vpos);
						double lineside20 = Line2D.GetSideOfLine(pos2, pos0, vpos);
						double u_on_line = 0.5f;

						if(lineside01 == 0.0f)
							u_on_line = Line2D.GetNearestOnLine(pos0, pos1, vpos);
						else if(lineside12 == 0.0f)
							u_on_line = Line2D.GetNearestOnLine(pos1, pos2, vpos);
						else if(lineside20 == 0.0f)
							u_on_line = Line2D.GetNearestOnLine(pos2, pos0, vpos);

						if(lineside01 == 0.0f || lineside12 == 0.0f || lineside20 == 0.0f)
						{
							if(u_on_line < 0.0f || u_on_line > 1.0f) continue;

							LinkedListNode<EarClipVertex> p1 = p.Previous ?? p.List.Last;
							if(LineInsideTriangle(t, vpos, p1.Value.Position)) return false;

							LinkedListNode<EarClipVertex> p2 = p.Next ?? p.List.First;
							if(LineInsideTriangle(t, vpos, p2.Value.Position)) return false;

							continue;
						}

						if(lineside01 < 0.0f && lineside12 < 0.0f && lineside20 < 0.0f) return false;
					}
				}
			}

			return true;
		}
		
		private static EarClipVertex[] GetTriangle(EarClipVertex v)
		{
			return new []
			{
				(v.MainListNode.Previous == null) ? v.MainListNode.List.Last.Value : v.MainListNode.Previous.Value,
				v,
				(v.MainListNode.Next == null) ? v.MainListNode.List.First.Value : v.MainListNode.Next.Value
			};
		}
		
		private static bool IsReflex(EarClipVertex[] t)
		{
			return (Line2D.GetSideOfLine(t[0].Position, t[2].Position, t[1].Position) < 0.0f);
		}
		
		private static bool LineInsideTriangle(EarClipVertex[] t, Vector2D p1, Vector2D p2)
		{
			double s01 = Line2D.GetSideOfLine(t[0].Position, t[1].Position, p2);
			double s12 = Line2D.GetSideOfLine(t[1].Position, t[2].Position, p2);
			double s20 = Line2D.GetSideOfLine(t[2].Position, t[0].Position, p2);
			double p2_on_edge = 2.0f;
			double p1_on_same_edge = 2.0f;
			
			if((s01 < 0.0f) && (s12 < 0.0f) && (s20 < 0.0f))
			{
				return true;
			}

			if(s01 == 0.0f)
			{
				p2_on_edge = Line2D.GetNearestOnLine(t[0].Position, t[1].Position, p2);
				p1_on_same_edge = Line2D.GetSideOfLine(t[0].Position, t[1].Position, p1);
			}
			else if(s12 == 0.0f)
			{
				p2_on_edge = Line2D.GetNearestOnLine(t[1].Position, t[2].Position, p2);
				p1_on_same_edge = Line2D.GetSideOfLine(t[1].Position, t[2].Position, p1);
			}
			else if(s20 == 0.0f)
			{
				p2_on_edge = Line2D.GetNearestOnLine(t[2].Position, t[0].Position, p2);
				p1_on_same_edge = Line2D.GetSideOfLine(t[2].Position, t[0].Position, p1);
			}

			if((p2_on_edge >= 0.0f) && (p2_on_edge <= 1.0f))
			{
				if(p1_on_same_edge == 0.0f)
					return false;
			}
			
			Line2D p = new Line2D(p1, p2);
			Line2D t01 = new Line2D(t[0].Position, t[1].Position);
			Line2D t12 = new Line2D(t[1].Position, t[2].Position);
			Line2D t20 = new Line2D(t[2].Position, t[0].Position);
			double pu, pt;
			
			if(t01.GetIntersection(p, out pu, out pt)) return true;
			if(t12.GetIntersection(p, out pu, out pt)) return true;
			if(t20.GetIntersection(p, out pu, out pt)) return true;
			
			return false;
		}
		
		private static bool TriangleHasArea(EarClipVertex[] t)
		{
			Vector2D tp0 = t[0].Position;
			Vector2D tp1 = t[1].Position;
			Vector2D tp2 = t[2].Position;

			return ((tp0.x * (tp1.y - tp2.y) +
					 tp1.x * (tp2.y - tp0.y) +
					 tp2.x * (tp0.y - tp1.y)) != 0.0f);
		}
		
		private static void AddTriangleToList(EarClipVertex[] triangle, List<Vector2D> verticeslist, List<Sidedef> sidedefslist, bool last)
		{
			EarClipVertex v0 = triangle[0];
			EarClipVertex v1 = triangle[1];
			EarClipVertex v2 = triangle[2];
			
			verticeslist.Add(v0.Position);
			sidedefslist.Add(v0.Sidedef);
			verticeslist.Add(v1.Position);
			sidedefslist.Add(v1.Sidedef);
			verticeslist.Add(v2.Position);
			sidedefslist.Add(!last ? null : v2.Sidedef);

			v0.Sidedef = null;
		}
		
		#endregion
	}
}
