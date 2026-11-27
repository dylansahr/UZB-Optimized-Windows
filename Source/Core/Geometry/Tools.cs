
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
using System.Windows.Forms;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Types;
using CodeImp.DoomBuilder.VisualModes;

#endregion

namespace CodeImp.DoomBuilder.Geometry
{
	/// <summary>
	/// Tools to work with geometry.
	/// </summary>
	public static class Tools
	{
		#region ================== Structures

		private struct SidedefSettings
		{
			public string newtexhigh;
			public string newtexmid;
			public string newtexlow;
		}

		public struct SidedefFillJob
		{
			public Sidedef sidedef;

			public bool forward;
		}

		#endregion
		
		#region ================== Constants

		private const float MINIMUM_INTERSECTION_DISTANCE = 0.25f;
		
		#endregion

		#region ================== Polygons and Triangles

		public static bool PointInPolygon(ICollection<Vector2D> polygon, Vector2D point)
		{
			Vector2D v1 = General.GetByIndex(polygon, polygon.Count - 1);
			uint c = 0;

			foreach(Vector2D v2 in polygon)
			{
				double miny = Math.Min(v1.y, v2.y);
				double maxy = Math.Max(v1.y, v2.y);
				double maxx = Math.Max(v1.x, v2.x);

				if((point.y > miny) && (point.y <= maxy))
				{
					if(point.x <= maxx)
					{
						if(v1.y != v2.y)
						{
							double xint = (point.y - v1.y) * (v2.x - v1.x) / (v2.y - v1.y) + v1.x;
							if((v1.x == v2.x) || (point.x <= xint)) c++;
						}
					}
				}

				v1 = v2;
			}

			return (c & 0x00000001UL) != 0;
		}
		
		#endregion
		
		#region ================== Pathfinding

		/// <summary>
		/// This finds a potential sector at the given coordinates,
		/// or returns null when a sector is not possible there.
		/// </summary>
		public static List<LinedefSide> FindPotentialSectorAt(Vector2D pos)
		{
			Linedef l = General.Map.Map.NearestLinedef(pos);
			return FindPotentialSectorAt(l, (l.SideOfLine(pos) <= 0));
		}

		/// <summary>
		/// This finds a potential sector starting at the given line and side,
		/// or returns null when sector is not possible.
		/// </summary>
		public static List<LinedefSide> FindPotentialSectorAt(Linedef line, bool front)
		{
			return FindPotentialSectorAt(line, front, null, null);
		}

		public static List<LinedefSide> FindPotentialSectorAt(Linedef line, bool front,
			IReadOnlyDictionary<Vertex, Vertex> coincidentcorners, Dictionary<Vertex, Vertex> cornersToJoin)
		{
			cornersToJoin?.Clear();
			if(line == null || (coincidentcorners != null && line.Start.Position == line.End.Position)) return null;
			List<LinedefSide> alllines = new List<LinedefSide>();
			
			EarClipPolygon p = FindOuterLines(line, front, alllines, coincidentcorners, cornersToJoin);
			if(p != null)
			{
				FindInnerLines(p, alllines, coincidentcorners, cornersToJoin);
				return alllines;
			}

			return null;
		}

		private static void FindInnerLines(EarClipPolygon p, List<LinedefSide> alllines,
			IReadOnlyDictionary<Vertex, Vertex> coincidentcorners, Dictionary<Vertex, Vertex> cornersToJoin)
		{
			bool findmore;
			double foundangle = 0f;
			RectangleF bbox = p.CreateBBox();
			
			do
			{
				findmore = false;

				Vertex foundv = null;
				foreach(Vertex v in General.Map.Map.Vertices)
				{
					if(v.Position.x < bbox.Left || v.Position.x > bbox.Right || v.Position.y < bbox.Top || v.Position.y > bbox.Bottom)
						continue;

					if((foundv == null) || (v.Position.x >= foundv.Position.x)) 
					{
						if(p.Intersect(v.Position)) 
						{
							if(v.Linedefs.Count > 0)
							{
								bool vvalid = true;
								Vertex other = null;
								coincidentcorners?.TryGetValue(v, out other);
								foreach(LinedefSide ls in alllines) 
								{
									if(ls.Line.Start == v || ls.Line.End == v || ls.Line.Start == other || ls.Line.End == other)
									{
										vvalid = false;
										break;
									}
								}

								if(vvalid) foundv = v;
							}
						}
					}
				}

				if(foundv != null)
				{
					const double targetangle = Angle2D.PIHALF;
					Linedef foundline = null;
					foreach(Linedef l in foundv.Linedefs)
					{
						if(coincidentcorners != null && l.Start.Position == l.End.Position) continue;
						double lineangle = l.Angle;
						if(l.End == foundv) lineangle += Angle2D.PI;

						double deltaangle = Angle2D.Difference(targetangle, lineangle);
						if((foundline == null) || (deltaangle < foundangle))
						{
							foundline = l;
							foundangle = deltaangle;
						}
					}


					Vector2D testpos = new Vector2D(100.0f, 0.0f);
					if(foundline == null) break;
					bool foundlinefront = (foundline.SideOfLine(foundv.Position + testpos) < 0.0f);

					List<LinedefSide> innerlines = FindClosestPath(foundline, foundlinefront, foundline, foundlinefront, true, coincidentcorners);
					if(innerlines != null)
					{
						EarClipPolygon innerpoly = MakeSectorPolygon(innerlines, coincidentcorners != null);

						Vector2D foundsidepoint = foundline.GetSidePoint(foundlinefront);
						RectangleF innerbbox = innerpoly.CreateBBox();
						bool outsidebbox = (foundsidepoint.x < innerbbox.Left || foundsidepoint.x > innerbbox.Right || foundsidepoint.y < innerbbox.Top || foundsidepoint.y > innerbbox.Bottom);

						if(outsidebbox || !innerpoly.Intersect(foundsidepoint))
						{
							alllines.AddRange(innerlines);
							if(cornersToJoin != null) CollectOpenCorners(innerlines, coincidentcorners, cornersToJoin);
							p.InsertChild(innerpoly);
							findmore = true;
						}
					}
				}
			}
			while(findmore);
		}

		private static EarClipPolygon FindOuterLines(Linedef line, bool front, List<LinedefSide> alllines,
			IReadOnlyDictionary<Vertex, Vertex> coincidentcorners, Dictionary<Vertex, Vertex> cornersToJoin)
		{
			Linedef scanline = line;
			bool scanfront = front;
			Vector2D sidepoint = line.GetSidePoint(front);

			do
			{
				List<LinedefSide> pathlines = FindClosestPath(scanline, scanfront, scanline, scanfront, true, coincidentcorners);
				if(pathlines != null)
				{
					EarClipPolygon poly = MakeSectorPolygon(pathlines, coincidentcorners != null);

					RectangleF bbox = poly.CreateBBox();
					bool outsidebbox = (sidepoint.x < bbox.Left || sidepoint.x > bbox.Right || sidepoint.y < bbox.Top || sidepoint.y > bbox.Bottom);

					if(!outsidebbox && poly.Intersect(sidepoint))
					{
						alllines.AddRange(pathlines);
						if(cornersToJoin != null) CollectOpenCorners(pathlines, coincidentcorners, cornersToJoin);
						return poly;
					}
					else
					{
						Vertex foundv = null;
						foreach(LinedefSide ls in pathlines)
						{
							if((foundv == null) || (ls.Line.Start.Position.x > foundv.Position.x))
								foundv = ls.Line.Start;
							
							if((foundv == null) || (ls.Line.End.Position.x > foundv.Position.x))
								foundv = ls.Line.End;
						}

						if(foundv == null) throw new Exception("FAIL!");
						

						Line2D testline = new Line2D(foundv.Position, new Vector2D(General.Map.Config.RightBoundary, foundv.Position.y));
						scanline = null;
						double foundu = double.MaxValue;

						double px = foundv.Position.x;
						double py = foundv.Position.y;
						double scanlinefoundvdistance = double.MaxValue;

						foreach(Linedef ld in General.Map.Map.Linedefs)
						{
							if((ld.Start.Position.x > px) || (ld.End.Position.x > px)) 
							{
								if((ld.Start.Position.y >= py && ld.End.Position.y <= py) 
									|| (ld.Start.Position.y <= py && ld.End.Position.y >= py))
								{
									double thisu;
									ld.Line.GetIntersection(testline, out thisu);
									if(!double.IsNaN(thisu) && (thisu > 0.00001f))
									{
										if(thisu < foundu)
										{
											scanline = ld;
											foundu = thisu;
											scanlinefoundvdistance = scanline.DistanceTo(foundv.Position, true);
										}
										else if(scanline != null && Math.Round(thisu, 4) == Math.Round(foundu, 4))
										{
											double ldanglerel, scanlineanglerel;
											if(GetRelativeAngle(ld, foundv.Position, out ldanglerel) 
												&& GetRelativeAngle(scanline, foundv.Position, out scanlineanglerel)
												&& (ldanglerel < scanlineanglerel))
											{
												if (ld.DistanceTo(foundv.Position, true) < scanlinefoundvdistance)
												{
													scanline = ld;
													scanlinefoundvdistance = scanline.DistanceTo(foundv.Position, true);
												}
											}
										}
									}
								}
							}
						}

						if(scanline != null)
						{
							scanfront = (scanline.SideOfLine(foundv.Position) < 0.0);
						}
						else
						{
							return null;
						}
					}
				}
				else
				{
					return null;
				}
			}
			while(true);
		}

		private static bool GetRelativeAngle(Linedef l, Vector2D pos, out double result)
		{
			if(l.Start.Position.y == pos.y)
			{
				result = Angle2D.GetAngle(pos, l.Start.Position, l.End.Position);
				return true;
			}

			if(l.End.Position.y == pos.y)
			{
				result = Angle2D.GetAngle(pos, l.End.Position, l.Start.Position);
				return true;
			}

			result = float.MaxValue;
			return false;
		}

		/// <summary>
		/// This finds the closest path from the beginning of a line to the end of the line.
		/// When turnatends is true, the algorithm will continue at the other side of the
		/// line when a dead end has been reached. Returns null when no path could be found.
		/// </summary>
		public static List<LinedefSide> FindClosestPath(Linedef startline, bool startfront, bool turnatends)
		{
			return FindClosestPath(startline, startfront, startline, startfront, turnatends);
		}
		
		/// <summary>
		/// This finds the closest path from the beginning of a line to the end of the line.
		/// When turnatends is true, the algorithm will continue at the other side of the
		/// line when a dead end has been reached. Returns null when no path could be found.
		/// </summary>
		public static List<LinedefSide> FindClosestPath(Linedef startline, bool startfront, Linedef endline, bool endfront, bool turnatends)
		{
			return FindClosestPath(startline, startfront, endline, endfront, turnatends, null);
		}

		private static List<LinedefSide> FindClosestPath(Linedef startline, bool startfront, Linedef endline, bool endfront,
			bool turnatends, IReadOnlyDictionary<Vertex, Vertex> coincidentcorners)
		{
			List<LinedefSide> path = new List<LinedefSide>();
			Dictionary<Linedef, int> tracecount = new Dictionary<Linedef, int>();
			Linedef nextline = startline;
			bool nextfront = startfront;

			do
			{
				path.Add(new LinedefSide(nextline, nextfront));

				Vertex v = nextfront ? nextline.End : nextline.Start;

				List<Linedef> lines = new List<Linedef>(v.Linedefs);
				Linedef connector = null;
				Vertex other = null;
				if(coincidentcorners != null && coincidentcorners.TryGetValue(v, out other))
				{
					connector = lines.Find(l => l.Start == other || l.End == other);
					if(connector != null) lines.Remove(connector);
					foreach(Linedef l in other.Linedefs)
						if(l != connector) lines.Add(l);
				}
				LinedefAngleSorter sorter = new LinedefAngleSorter(nextline, nextfront, v, other != null);
				lines.Sort(sorter);

				if(lines.Count == 1)
				{
					if(turnatends && (!tracecount.ContainsKey(nextline) || (tracecount[nextline] < 3)))
					{
						nextfront = !nextfront;
					}
					else
					{
						path = null;
					}
				}
				else
				{
					Linedef prevline = nextline;
					nextline = (lines[0] == nextline ? lines[1] : lines[0]);

					int curcount = (!tracecount.ContainsKey(nextline) ? 0 : tracecount[nextline]);

					if(curcount > 0 && !nextline.Marked && nextline != startline && nextline != endline)
					{
						foreach(Linedef l in lines)
						{
							if(l != nextline && l != prevline && (!tracecount.ContainsKey(l) || tracecount[l] < curcount))
							{
								nextline = l;
								break;
							}
						}
					}

					if(!tracecount.ContainsKey(nextline) || (tracecount[nextline] < 3))
					{
						if(other != null)
						{
							nextfront = nextline.Start == v || nextline.Start == other;
							if(connector != null && (nextfront ? nextline.Start : nextline.End) == other)
								path.Add(new LinedefSide(connector, connector.Start == v));
						}
						else if(prevline.Start == nextline.Start || prevline.End == nextline.End)
							nextfront = !nextfront;
					}
					else
					{
						path = null;
					}
				}

				if(!tracecount.ContainsKey(nextline)) tracecount.Add(nextline, 1); else tracecount[nextline]++;
			}
			while((path != null) && ((nextline != endline) || (nextfront != endfront)));

			if((path != null) && ((startline != endline) || (startfront != endfront)))
				path.Add(new LinedefSide(endline, endfront));
			
			return path;
		}

		#endregion
		
		#region ================== Sector Making

		private static EarClipPolygon MakeSectorPolygon(List<LinedefSide> path, bool useTracedSides)
		{
			if(!useTracedSides) return new LinedefTracePath(path).MakePolygon(true);

			EarClipPolygon polygon = new EarClipPolygon();
			foreach(LinedefSide edge in path)
			{
				Linedef line = edge.Line;
				if(line.Start.Position == line.End.Position) continue;
				polygon.AddLast(edge.Front
					? new EarClipVertex(line.Start.Position, line.Front)
					: new EarClipVertex(line.End.Position, line.Back));
			}
			return polygon;
		}

		private static void CollectOpenCorners(List<LinedefSide> path, IReadOnlyDictionary<Vertex, Vertex> coincidentcorners,
			Dictionary<Vertex, Vertex> cornersToJoin)
		{
			LinedefSide previous = path[path.Count - 1];
			foreach(LinedefSide edge in path)
			{
				Vertex end = previous.Front ? previous.Line.End : previous.Line.Start;
				Vertex start = edge.Front ? edge.Line.Start : edge.Line.End;
				if(end != start && coincidentcorners.TryGetValue(end, out Vertex other) && other == start)
				{
					if(end.Index < start.Index) cornersToJoin[start] = end;
					else cornersToJoin[end] = start;
				}
				previous = edge;
			}
		}

		public static Sector MakeSector(List<LinedefSide> alllines, List<Linedef> nearbylines, bool useOverrides)
		{
			if(alllines == null || alllines.Count == 0) return null;
			foreach(LinedefSide side in alllines)
				if(side.Line == null || side.Line.IsDisposed || side.Line.Start == null || side.Line.End == null) return null;

			Sector sourcesector = null;
			SidedefSettings sourceside = new SidedefSettings();
			bool foundsidedefaults = false;

			if(General.Map.Map.Sectors.Count >= General.Map.FormatInterface.MaxSectors)
				return null;

			Sector newsector = General.Map.Map.CreateSector();
			if(newsector == null) return null;
			
			foreach(LinedefSide ls in alllines)
			{
				if(ls.Front)
				{
					if(ls.Line.Front != null)
					{
						if(sourcesector == null) sourcesector = ls.Line.Front.Sector;
						TakeSidedefSettings(ref sourceside, ls.Line.Front);
						foundsidedefaults = true;
						break;
					}
				}
				else
				{
					if(ls.Line.Back != null)
					{
						if(sourcesector == null) sourcesector = ls.Line.Back.Sector;
						TakeSidedefSettings(ref sourceside, ls.Line.Back);
						foundsidedefaults = true;
						break;
					}
				}
			}
			
			foreach(LinedefSide ls in alllines)
			{
				if(ls.Front)
				{
					if(ls.Line.Back != null)
					{
						if(sourcesector == null) sourcesector = ls.Line.Back.Sector;
						TakeSidedefSettings(ref sourceside, ls.Line.Back);
						foundsidedefaults = true;
						break;
					}
				}
				else
				{
					if(ls.Line.Front != null)
					{
						if(sourcesector == null) sourcesector = ls.Line.Front.Sector;
						TakeSidedefSettings(ref sourceside, ls.Line.Front);
						foundsidedefaults = true;
						break;
					}
				}
			}
			
			Sector nearestsector = null;
			if( (nearbylines != null) && (alllines.Count > 0) && (!foundsidedefaults || (sourcesector == null)) )
			{
				Vector2D testpoint = alllines[0].Line.GetSidePoint(alllines[0].Front);
				Linedef nearest = MapSet.NearestLinedef(nearbylines, testpoint);
				if(nearest != null)
				{
					double side = nearest.SideOfLine(testpoint);
					Sidedef defaultside = (side < 0.0f ? nearest.Front : nearest.Back);

					if(defaultside != null)
					{
						if(sourcesector == null) sourcesector = defaultside.Sector;
						TakeSidedefSettings(ref sourceside, defaultside);
					}
					else
					{
						defaultside = (side < 0.0f ? nearest.Back : nearest.Front);
						if(defaultside != null)
						{
							TakeSidedefSettings(ref sourceside, defaultside);
							nearestsector = defaultside.Sector;
						}
					}
				}
			}
			
			TakeSidedefDefaults(ref sourceside);
			
			if(sourcesector != null)
			{
				sourcesector.CopyPropertiesTo(newsector);
			}
			else if(nearestsector != null)
			{
				newsector.SetFloorTexture(nearestsector.FloorTexture);
				newsector.SetCeilTexture(nearestsector.CeilTexture);
				newsector.FloorHeight = nearestsector.FloorHeight;
				newsector.CeilHeight = nearestsector.CeilHeight;
				newsector.Brightness = nearestsector.Brightness;
			}
			else
			{
				newsector.SetFloorTexture(General.Map.Options.DefaultFloorTexture);
				newsector.SetCeilTexture(General.Map.Options.DefaultCeilingTexture);
				newsector.FloorHeight = General.Settings.DefaultFloorHeight;
				newsector.CeilHeight = General.Settings.DefaultCeilingHeight;
				newsector.Brightness = General.Settings.DefaultBrightness;
			}

			if(useOverrides) 
			{
				if(General.Map.Options.OverrideCeilingTexture) newsector.SetCeilTexture(General.Map.Options.DefaultCeilingTexture);
				if(General.Map.Options.OverrideFloorTexture) newsector.SetFloorTexture(General.Map.Options.DefaultFloorTexture);
				if(General.Map.Options.OverrideCeilingHeight) newsector.CeilHeight = General.Map.Options.CustomCeilingHeight;
				if(General.Map.Options.OverrideFloorHeight) newsector.FloorHeight = General.Map.Options.CustomFloorHeight;
				if(General.Map.Options.OverrideBrightness) newsector.Brightness = General.Map.Options.CustomBrightness;
			}
			else if(newsector.CeilHeight < newsector.FloorHeight)
			{
				 newsector.CeilHeight = newsector.FloorHeight;
			}

			foreach(LinedefSide ls in alllines)
			{
				bool wassinglesided = (ls.Line.Back == null) || (ls.Line.Front == null);
				
				if(ls.Front)
				{
					if(ls.Line.Front == null) General.Map.Map.CreateSidedef(ls.Line, true, newsector);
					if(ls.Line.Front == null) return null;
					if(ls.Line.Front.Sector != newsector) ls.Line.Front.SetSector(newsector);
					ApplyDefaultsToSidedef(ls.Line.Front, sourceside);
				}
				else
				{
					if(ls.Line.Back == null) General.Map.Map.CreateSidedef(ls.Line, false, newsector);
					if(ls.Line.Back == null) return null;
					if(ls.Line.Back.Sector != newsector) ls.Line.Back.SetSector(newsector);
					ApplyDefaultsToSidedef(ls.Line.Back, sourceside);
				}

				if(ls.Line.Front != null)ls.Line.Front.RemoveUnneededTextures(wassinglesided, false, wassinglesided);
				if(ls.Line.Back != null) ls.Line.Back.RemoveUnneededTextures(wassinglesided, false, wassinglesided);

				if( (wassinglesided && ((ls.Line.Front != null) && (ls.Line.Back != null))) ||
					(!wassinglesided && ((ls.Line.Front == null) || (ls.Line.Back == null))))
					ls.Line.ApplySidedFlags();
			}

			return newsector;
		}


		public static Sector JoinSector(List<LinedefSide> alllines, Sidedef original)
		{
			SidedefSettings sourceside = new SidedefSettings();
			
			TakeSidedefSettings(ref sourceside, original);

			TakeSidedefDefaults(ref sourceside);

			foreach(LinedefSide ls in alllines)
			{
				if(ls.Front)
				{
					if(ls.Line.Front == null)
					{
						Sidedef sd = General.Map.Map.CreateSidedef(ls.Line, true, original.Sector);
						if(sd == null) return null;
						ApplyDefaultsToSidedef(ls.Line.Front, sourceside);
						ls.Line.ApplySidedFlags();
						
						if(ls.Line.Back != null) ls.Line.Back.RemoveUnneededTextures(true, true, true);
					}
					else if(!original.Sector.IsDisposed)
					{
						ls.Line.Front.SetSector(original.Sector);
					}
				}
				else
				{
					if(ls.Line.Back == null)
					{
						Sidedef sd = General.Map.Map.CreateSidedef(ls.Line, false, original.Sector);
						if(sd == null) return null;
						ApplyDefaultsToSidedef(ls.Line.Back, sourceside);
						ls.Line.ApplySidedFlags();

						if(ls.Line.Front != null) ls.Line.Front.RemoveUnneededTextures(true, true, true);
					}
					else if(!original.Sector.IsDisposed)
					{
						ls.Line.Back.SetSector(original.Sector);
					}
				}
			}

			return original.Sector;
		}

		public static void MergeInvalidSectors(Dictionary<Sector, Vector2D> toMerge) 
		{
			foreach(KeyValuePair<Sector, Vector2D> group in toMerge) 
			{
				if(!group.Key.IsDisposed && group.Key.Sidedefs.Count > 0 && group.Key.Sidedefs.Count < 3) 
				{
					group.Key.Dispose();

					List<LinedefSide> sides = Tools.FindPotentialSectorAt(group.Value);

					if(sides != null) 
					{
						General.Map.Map.ClearAllMarks(true);
						foreach(LinedefSide ls in sides) ls.Line.Marked = false;
						List<Linedef> oldlines = General.Map.Map.GetMarkedLinedefs(true);

						Sector s = Tools.MakeSector(sides, oldlines, false);

						if(s != null) 
						{
							foreach(Sidedef sd in s.Sidedefs) 
							{
								if((sd.Line.Front == null) && (sd.Line.Back != null)) 
								{
									sd.Line.FlipVertices();
									sd.Line.FlipSidedefs();
								}
							}

							General.Map.Data.UpdateUsedTextures();
						}
					}
				}
			}
		}

		private static void TakeSidedefDefaults(ref SidedefSettings settings)
		{
			if(settings.newtexhigh == null) settings.newtexhigh = General.Map.Options.DefaultTopTexture;
			if(settings.newtexmid == null) settings.newtexmid = General.Map.Options.DefaultWallTexture;
			if(settings.newtexlow == null) settings.newtexlow = General.Map.Options.DefaultBottomTexture;
		}

		private static void TakeSidedefSettings(ref SidedefSettings settings, Sidedef side)
		{
			if((side.LongHighTexture != MapSet.EmptyLongName) && (settings.newtexhigh == null))
				settings.newtexhigh = side.HighTexture;
			if((side.LongMiddleTexture != MapSet.EmptyLongName) && (settings.newtexmid == null))
				settings.newtexmid = side.MiddleTexture;
			if((side.LongLowTexture != MapSet.EmptyLongName) && (settings.newtexlow == null))
				settings.newtexlow = side.LowTexture;
		}
		
		private static void ApplyDefaultsToSidedef(Sidedef sd, SidedefSettings defaults)
		{
			if(sd == null || sd.IsDisposed) return;

			if(sd.HighRequired() && sd.LongHighTexture == MapSet.EmptyLongName) sd.SetTextureHigh(defaults.newtexhigh);
			if(sd.MiddleRequired() && sd.LongMiddleTexture == MapSet.EmptyLongName) sd.SetTextureMid(defaults.newtexmid);
			if(sd.LowRequired() && sd.LongLowTexture == MapSet.EmptyLongName) sd.SetTextureLow(defaults.newtexlow);
		}

		private static void ApplyOverridesToSidedef(Sidedef sd)
		{
			if(sd == null || sd.IsDisposed) return;

			if(sd.HighRequired() && General.Map.Options.OverrideTopTexture) sd.SetTextureHigh(General.Map.Options.DefaultTopTexture);
			if(sd.MiddleRequired() && General.Map.Options.OverrideMiddleTexture) sd.SetTextureMid(General.Map.Options.DefaultWallTexture);
			if(sd.LowRequired() && General.Map.Options.OverrideBottomTexture) sd.SetTextureLow(General.Map.Options.DefaultBottomTexture);
		}
		
		#endregion
		
		#region ================== Sector Labels
		
		public static List<LabelPositionInfo> FindLabelPositions(Sector s)
		{
			List<LabelPositionInfo> positions = new List<LabelPositionInfo>(2);
			int islandoffset = 0;
			
			Triangulation triangles = s.Triangles;
			if(triangles != null)
			{
				for(int i = 0; i < triangles.IslandVertices.Count; i++)
				{
					Dictionary<Sidedef, Linedef> sides = new Dictionary<Sidedef, Linedef>(triangles.IslandVertices[i] >> 1);
					List<Vector2D> candidatepositions = new List<Vector2D>(triangles.IslandVertices[i] >> 1);
					double founddistance = double.MinValue;
					Vector2D foundposition = new Vector2D();
					double minx = double.MaxValue;
					double miny = double.MaxValue;
					double maxx = double.MinValue;
					double maxy = double.MinValue;
					
					for(int t = 0; t < triangles.IslandVertices[i]; t += 3)
					{
						int triangleoffset = islandoffset + t;
						Vector2D v1 = triangles.Vertices[triangleoffset + 2];
						Sidedef sd = triangles.Sidedefs[triangleoffset + 2];
						for(int v = 0; v < 3; v++)
						{
							Vector2D v2 = triangles.Vertices[triangleoffset + v];
							
							if(sd == null)
							{
								candidatepositions.Add(v1 + (v2 - v1) * 0.5f);
							}
							else
							{
								sides[sd] = sd.Line;
							}
							
							minx = Math.Min(minx, v1.x);
							miny = Math.Min(miny, v1.y);
							maxx = Math.Max(maxx, v1.x);
							maxy = Math.Max(maxy, v1.y);
							
							sd = triangles.Sidedefs[triangleoffset + v];
							v1 = v2;
						}
					}

					if(candidatepositions.Count > 0)
					{
						foreach(Vector2D candidatepos in candidatepositions)
						{
							double smallestdist = int.MaxValue;
							foreach(KeyValuePair<Sidedef, Linedef> sd in sides)
							{
								double distance = sd.Value.DistanceToSq(candidatepos, true);
								smallestdist = Math.Min(smallestdist, distance);
							}
							
							if(smallestdist > founddistance)
							{
								foundposition = candidatepos;
								founddistance = smallestdist;
							}
						}
						
						positions.Add(new LabelPositionInfo(foundposition, Math.Sqrt(founddistance)));
					}
					else
					{
						
						if(triangles.IslandVertices[i] == 3)
						{
							Vector2D v = (triangles.Vertices[islandoffset] + triangles.Vertices[islandoffset + 1] + triangles.Vertices[islandoffset + 2]) / 3.0f;
							double d = Line2D.GetDistanceToLineSq(triangles.Vertices[islandoffset], triangles.Vertices[islandoffset + 1], v, false);
							d = Math.Min(d, Line2D.GetDistanceToLineSq(triangles.Vertices[islandoffset + 1], triangles.Vertices[islandoffset + 2], v, false));
							d = Math.Min(d, Line2D.GetDistanceToLineSq(triangles.Vertices[islandoffset + 2], triangles.Vertices[islandoffset], v, false));
							positions.Add(new LabelPositionInfo(v, Math.Sqrt(d)));
						}
						else
						{
							double d = Math.Min((maxx - minx) * 0.5f, (maxy - miny) * 0.5f);
							positions.Add(new LabelPositionInfo(new Vector2D(minx + (maxx - minx) * 0.5f, miny + (maxy - miny) * 0.5f), d));
						}
					}
					
					islandoffset += triangles.IslandVertices[i];
				}
			}
			else
			{
				General.Fail("No triangulation exists for sector " + s + " Triangulation is required to create label positions for a sector.");
			}
			
			return positions;
		}
		
		#endregion

		#region ================== Drawing

		public static bool DrawLines(IList<DrawnVertex> points) 
		{
			return DrawLines(points, false, false);
		}
		
		/// <summary>
		/// This draws lines with the given points. Note that this tool removes any existing geometry
		/// marks and marks the new lines and vertices when done. Also marks the sectors that were added.
		/// Returns false when the drawing failed.
		/// </summary>
		public static bool DrawLines(IList<DrawnVertex> points, bool useOverrides, bool autoAlignTextureOffsets)
		{
			List<Vertex> newverts = new List<Vertex>();
			List<Vertex> intersectverts = new List<Vertex>();
			List<Linedef> newlines = new List<Linedef>();
			List<Linedef> alllines = new List<Linedef>(General.Map.Map.Linedefs);
			List<Sidedef> insidesides = new List<Sidedef>();
			List<Vertex> mergeverts = new List<Vertex>();
			List<Vertex> nonmergeverts = new List<Vertex>(General.Map.Map.Vertices);
			MapSet map = General.Map.Map;

			General.Map.Map.ClearAllMarks(false);
			
			if(points.Count > 0)
			{

				Vertex v1 = map.CreateVertex(points[0].pos);
				if(v1 == null) return false;
				v1.Marked = true;

				newverts.Add(v1);
				if(points[0].stitch) mergeverts.Add(v1); else nonmergeverts.Add(v1);

				for(int i = 1; i < points.Count; i++)
				{
					Vertex v2 = map.CreateVertex(points[i].pos);
					if(v2 == null) return false;
					v2.Marked = true;

					newverts.Add(v2);
					if(points[i].stitch) mergeverts.Add(v2); else nonmergeverts.Add(v2);

					Linedef ld = map.CreateLinedef(v1, v2);
					if(ld == null) return false;
					ld.Marked = true;
					ld.ApplySidedFlags();
					ld.UpdateCache();
					newlines.Add(ld);

					if(points[i - 1].stitchline && points[i].stitchline)
					{
						List<double> intersections = new List<double>();
						Line2D measureline = ld.Line;
						HashSet<Linedef> processed = new HashSet<Linedef>();

						foreach(Sector s in map.Sectors) 
						{
							if((MapSet.GetCSFieldBits(measureline.v1, s.BBox) & MapSet.GetCSFieldBits(measureline.v2, s.BBox)) == 0) 
							{
								foreach(Sidedef side in s.Sidedefs) 
								{
									if(processed.Contains(side.Line)) continue;
									if(side.Line == ld) continue;

									double u;
									if(side.Line.Line.GetIntersection(measureline, out u)) 
									{
										if(double.IsNaN(u) || (u <= 0.0f) || (u >= 1.0f)) continue;


										bool valid = (side.Line.Line.GetDistanceToLineSq(measureline.v1, true) > MINIMUM_INTERSECTION_DISTANCE ||
													  side.Line.Line.GetDistanceToLineSq(measureline.v2, true) > MINIMUM_INTERSECTION_DISTANCE);
										
										valid = (valid && (measureline.GetDistanceToLineSq(side.Line.Line.v1, true) > MINIMUM_INTERSECTION_DISTANCE ||
														   measureline.GetDistanceToLineSq(side.Line.Line.v2, true) > MINIMUM_INTERSECTION_DISTANCE));

										if(valid) intersections.Add(u);
									}

									processed.Add(side.Line);
								}
							}
						}

						intersections.Sort();

						Linedef splitline = ld;
						foreach(double u in intersections)
						{
							Vector2D splitpoint = measureline.GetCoordinatesAt(u);

							Vertex splitvertex = map.CreateVertex(splitpoint);
							if(splitvertex == null) return false;
							splitvertex.Marked = true;
							newverts.Add(splitvertex);
							mergeverts.Add(splitvertex);
							intersectverts.Add(splitvertex);
							
							splitline = splitline.Split(splitvertex);
							if(splitline == null) return false;
							splitline.ApplySidedFlags();
							newlines.Add(splitline);
						}
					}

					v1 = v2;
				}

				map.BeginAddRemove();
				MapSet.JoinVertices(mergeverts, MapSet.STITCH_DISTANCE);
				map.EndAddRemove();

				List<Linedef> oldlines = alllines;

				if (General.Settings.MergeGeometryMode != MergeGeometryMode.CLASSIC)
				{
					RectangleF editarea = MapSet.CreateArea(newlines);
					editarea = MapSet.IncreaseArea(editarea, mergeverts);
					editarea.Inflate(1.0f, 1.0f);
					oldlines = new List<Linedef>(MapSet.FilterByArea(alllines, ref editarea));
					nonmergeverts = new List<Vertex>(MapSet.FilterByArea(nonmergeverts, ref editarea));
				}


				bool splittingonly = false;
				bool drawingclosed = false;
				if(newlines.Count > 0)
				{
					Linedef firstline = newlines[0];
					Linedef lastline = newlines[newlines.Count - 1];
					drawingclosed = (firstline.Start == lastline.End);
					if(!drawingclosed)
					{
						foreach(Linedef ld in newlines)
						{
							Vector2D ldcp = ld.GetCenterPoint();
							Linedef nld = MapSet.NearestLinedef(oldlines, ldcp);
							if(nld != null)
							{
								double ldside = nld.SideOfLine(ldcp);
								if(ldside < 0.0f)
								{
									if(nld.Front != null)
									{
										splittingonly = true;
										break;
									}
								}
								else if(ldside > 0.0f)
								{
									if(nld.Back != null)
									{
										splittingonly = true;
										break;
									}
								}
							}
						}

						if(!splittingonly)
						{
							if(points[0].stitch && points[points.Count - 1].stitch)
							{
								List<LinedefSide> startpoints = new List<LinedefSide>();
								List<LinedefSide> endpoints = new List<LinedefSide>();

								Linedef l1 = MapSet.NearestLinedefRange(oldlines, firstline.Start.Position, MapSet.STITCH_DISTANCE);
								Vertex vv1 = null;
								if(l1 != null)
								{
									startpoints.Add(new LinedefSide(l1, true));
									startpoints.Add(new LinedefSide(l1, false));
								}
								else
								{
									vv1 = MapSet.NearestVertexSquareRange(nonmergeverts, firstline.Start.Position, MapSet.STITCH_DISTANCE);
									if((vv1 != null) && (vv1.Linedefs.Count > 0))
									{
										List<Linedef> lines = new List<Linedef>(vv1.Linedefs);
										lines.Sort(new LinedefAngleSorter(firstline, true, firstline.Start));
										startpoints.Add(new LinedefSide(lines[0], true));
										startpoints.Add(new LinedefSide(lines[0], false));
										lines.Sort(new LinedefAngleSorter(firstline, false, firstline.Start));
										startpoints.Add(new LinedefSide(lines[0], true));
										startpoints.Add(new LinedefSide(lines[0], false));
									}
								}

								Linedef l2 = MapSet.NearestLinedefRange(oldlines, lastline.End.Position, MapSet.STITCH_DISTANCE);
								Vertex vv2 = null;
								if(l2 != null)
								{
									endpoints.Add(new LinedefSide(l2, true));
									endpoints.Add(new LinedefSide(l2, false));
								}
								else
								{
									vv2 = MapSet.NearestVertexSquareRange(nonmergeverts, lastline.End.Position, MapSet.STITCH_DISTANCE);
									if((vv2 != null) && (vv2.Linedefs.Count > 0))
									{
										List<Linedef> lines = new List<Linedef>(vv2.Linedefs);
										lines.Sort(new LinedefAngleSorter(firstline, true, lastline.End));
										endpoints.Add(new LinedefSide(lines[0], true));
										endpoints.Add(new LinedefSide(lines[0], false));
										lines.Sort(new LinedefAngleSorter(firstline, false, lastline.End));
										endpoints.Add(new LinedefSide(lines[0], true));
										endpoints.Add(new LinedefSide(lines[0], false));
									}
								}

								if((startpoints.Count > 0) && (endpoints.Count > 0))
								{
									List<LinedefSide> shortestpath = null;

									if((l1 == l2) && (l1 != null))
									{
										shortestpath = new List<LinedefSide>();
										shortestpath.Add(new LinedefSide(l1, true));
									}
									else if((l1 != null) && (vv2 != null) && ((l1.Start == vv2) || (l1.End == vv2)))
									{
										shortestpath = new List<LinedefSide>();
										shortestpath.Add(new LinedefSide(l1, true));
									}
									else if((l2 != null) && (vv1 != null) && ((l2.Start == vv1) || (l2.End == vv1)))
									{
										shortestpath = new List<LinedefSide>();
										shortestpath.Add(new LinedefSide(l2, true));
									}
									else
									{
										foreach(LinedefSide startp in startpoints)
										{
											foreach(LinedefSide endp in endpoints)
											{
												List<LinedefSide> p = Tools.FindClosestPath(startp.Line, startp.Front, endp.Line, endp.Front, true);
												if((p != null) && ((shortestpath == null) || (p.Count < shortestpath.Count))) shortestpath = p;
												p = Tools.FindClosestPath(endp.Line, endp.Front, startp.Line, startp.Front, true);
												if((p != null) && ((shortestpath == null) || (p.Count < shortestpath.Count))) shortestpath = p;
											}
										}
									}

									if(shortestpath != null)
									{
										bool pathforward = false;
										foreach(LinedefSide startp in startpoints)
										{
											if(shortestpath[0].Line == startp.Line)
											{
												pathforward = true;
												break;
											}
										}

										
										v1 = (pathforward ? firstline.Start : lastline.End);

										for(int i = 1; i < shortestpath.Count; i++)
										{
											Vector2D v2pos = shortestpath[i].Front ? shortestpath[i].Line.Start.Position : shortestpath[i].Line.End.Position;

											Vertex v2 = map.CreateVertex(v2pos);
											if(v2 == null) return false;
											v2.Marked = true;
											mergeverts.Add(v2);

											Linedef ld = map.CreateLinedef(v1, v2);
											if(ld == null) return false;
											ld.Marked = true;
											ld.ApplySidedFlags();
											ld.UpdateCache();
											newlines.Add(ld);

											v1 = v2;
										}

										Linedef lld;
										if(pathforward)
											lld = map.CreateLinedef(v1, lastline.End);
										else
											lld = map.CreateLinedef(v1, firstline.Start);

										if(lld == null) return false;
										
										lld.Marked = true;
										lld.ApplySidedFlags();
										lld.UpdateCache();
										newlines.Add(lld);

										drawingclosed = true;

										MapSet.JoinVertices(mergeverts, MapSet.STITCH_DISTANCE);
									}
								}
							}
						}
					}
				}

				map.Update(true, false);
				map.BeginAddRemove();
				MapSet.SplitLinesByVertices(newlines, intersectverts, MapSet.STITCH_DISTANCE, null);
				MapSet.SplitLinesByVertices(newlines, mergeverts, MapSet.STITCH_DISTANCE, null);
				map.EndAddRemove();
				

				map.Update(true, false);
				foreach(Linedef ld in newlines)
				{
					List<LinedefSide> pathlines = Tools.FindClosestPath(ld, true, true);
					if(pathlines != null)
					{
						LinedefTracePath tracepath = new LinedefTracePath(pathlines);
						EarClipPolygon pathpoly = tracepath.MakePolygon(true);
						
						if((pathpoly.CalculateArea() > 0.001f) && !pathpoly.Intersect(ld.GetSidePoint(true)))
						{

							pathlines = Tools.FindClosestPath(ld, false, true);
							if(pathlines != null)
							{
								tracepath = new LinedefTracePath(pathlines);
								pathpoly = tracepath.MakePolygon(true);

								ld.FrontInterior = (pathpoly.CalculateArea() < 0.001f) || pathpoly.Intersect(ld.GetSidePoint(true));
							}
							else
							{
								ld.FrontInterior = true;
							}
						}
						else
						{
							ld.FrontInterior = true;
						}
					}
					else
					{
						ld.FrontInterior = true;
					}
				}


				map.ClearMarkedVertices(false);
				foreach(Vertex v in mergeverts) v.Marked = true;

				if (!map.StitchGeometry())
					return false;
				map.Update(true, false);

				newlines = map.GetMarkedLinedefs(true);
				
				List<Linedef> prevoldlines = oldlines;
				oldlines = new List<Linedef>(prevoldlines.Count);
				foreach(Linedef ld in prevoldlines)
					if(!ld.IsDisposed) oldlines.Add(ld);
				

				bool sidescreated = false;
				bool[] frontsdone = new bool[newlines.Count];
				bool[] backsdone = new bool[newlines.Count];
				for(int i = 0; i < newlines.Count; i++)
				{
					Linedef ld = newlines[i];

					if((ld.FrontInterior && !frontsdone[i]) || (!ld.FrontInterior && !backsdone[i]))
					{
						List<LinedefSide> sectorlines = Tools.FindPotentialSectorAt(ld, ld.FrontInterior);
						if(sectorlines != null)
						{
							sidescreated = true;

							bool istruenewsector = true;
							foreach(LinedefSide ls in sectorlines)
							{
								if((ls.Front && (ls.Line.Front != null)) ||
								   (!ls.Front && (ls.Line.Back != null)))
								{
									istruenewsector = false;
									break;
								}
							}

							if(!istruenewsector || !splittingonly)
							{
								Sector newsector = Tools.MakeSector(sectorlines, alllines, (useOverrides && drawingclosed && newlines.Count > 2));
								if(newsector == null) return false;

								if(istruenewsector) newsector.Marked = true;

								foreach(Sidedef sd in newsector.Sidedefs)
								{
									insidesides.Add(sd);

									int lineindex = newlines.IndexOf(sd.Line);
									if(lineindex > -1)
									{
										if(sd.IsFront)
											frontsdone[lineindex] = true;
										else
											backsdone[lineindex] = true;
									}
								}
							}
						}
					}

					if((ld.FrontInterior && !backsdone[i]) || (!ld.FrontInterior && !frontsdone[i]))
					{
						List<LinedefSide> sectorlines = Tools.FindPotentialSectorAt(ld, !ld.FrontInterior);
						if(sectorlines != null)
						{
							Sidedef joinsidedef = null;
							foreach(LinedefSide ls in sectorlines)
							{
								if(ls.Front && (ls.Line.Front != null))
								{
									joinsidedef = ls.Line.Front;
									break;
								}
								if(!ls.Front && (ls.Line.Back != null))
								{
									joinsidedef = ls.Line.Back;
									break;
								}
							}

							if(joinsidedef != null)
							{
								sidescreated = true;

								List<LinedefSide> newsectorlines = new List<LinedefSide>(sectorlines.Count);
								foreach(LinedefSide sd in sectorlines)
								{
									int lineindex = newlines.IndexOf(sd.Line);
									if(lineindex > -1)
									{
										newsectorlines.Add(sd);
										
										if(sd.Front)
											frontsdone[lineindex] = true;
										else
											backsdone[lineindex] = true;
									}
								}
								
								if(Tools.JoinSector(newsectorlines, joinsidedef) == null)
									return false;
							}
						}
					}
				}


				MapSet.FlipBackwardLinedefs(newlines);

				if(sidescreated)
				{
					for(int i = newlines.Count - 1; i >= 0; i--)
					{
						if((newlines[i].Front != null) || (newlines[i].Back != null)) continue; 
						newlines[i].Dispose();
					}

					if(useOverrides) 
					{
						if(insidesides.Count > 0) 
						{
							foreach(Sidedef side in insidesides) ApplyOverridesToSidedef(side);
						} 
						else 
						{
							foreach(Linedef l in newlines) 
							{
								if(l.IsDisposed) continue;
								if(!newverts.Contains(l.Start) || !newverts.Contains(l.End)) continue;
								ApplyOverridesToSidedef(l.Front);
								if(l.Back != null) ApplyOverridesToSidedef(l.Back);
							}
						}
					}

					if(autoAlignTextureOffsets && newlines.Count > 1 && !splittingonly) 
					{
						List<List<Linedef>> strips = new List<List<Linedef>>();
						strips.Add(new List<Linedef> { newlines[0] });

						for(int i = 1; i < newlines.Count; i++) 
						{
							if(newlines[i].Back != null
								&& (((!newlines[i].Front.LowRequired() && !newlines[i].Front.HighRequired()) || !insidesides.Contains(newlines[i].Front))
								&& ((!newlines[i].Back.LowRequired() && !newlines[i].Back.HighRequired()) || !insidesides.Contains(newlines[i].Back))))
								continue;

							bool added = false;
							foreach(List<Linedef> strip in strips) 
							{
								if(newlines[i].Start == strip[0].Start || newlines[i].End == strip[0].Start) 
								{
									strip.Insert(0, newlines[i]);
									added = true;
									break;
								}

								if(newlines[i].Start == strip[strip.Count - 1].End || newlines[i].End == strip[strip.Count - 1].End) 
								{
									strip.Add(newlines[i]);
									added = true;
									break;
								}
							}

							if(!added) strips.Add(new List<Linedef> { newlines[i] });
						}

						foreach(List<Linedef> strip in strips) 
						{
							if(strip.Count < 2) continue;
							AutoAlignLinedefStrip(strip);
						}
					}
				}

				General.Map.Map.ClearMarkedLinedefs(false);
				General.Map.Map.ClearMarkedVertices(false);
				foreach(Vertex v in newverts) v.Marked = true;
				foreach(Linedef l in newlines) l.Marked = true;
			}

			return true;
		}

		private static void AutoAlignLinedefStrip(List<Linedef> strip) 
		{
			if(strip.Count < 2) return;

			double totalLength = 0f;
			foreach(Linedef l in strip) totalLength += l.Length;

			if(General.Map.UDMF && General.Map.Config.UseLocalSidedefTextureOffsets)
				AutoAlignTexturesOnSidesUdmf(strip, totalLength, (strip[0].End != strip[1].Start));
			else
				AutoAlignTexturesOnSides(strip, totalLength, (strip[0].End != strip[1].Start));	
		}

		private static void AutoAlignTexturesOnSides(List<Linedef> lines, double totalLength, bool reversed) 
		{
			double curLength = 0f;
			
			foreach(Linedef l in lines) 
			{
				if(l.Front != null) 
				{
					ImageData texture = null;

					if(l.Front.MiddleRequired() && l.Front.LongMiddleTexture != MapSet.EmptyLongName && General.Map.Data.GetTextureExists(l.Front.LongMiddleTexture))
						texture = General.Map.Data.GetTextureImage(l.Front.LongMiddleTexture);
					else if(l.Front.HighRequired() && l.Front.LongHighTexture != MapSet.EmptyLongName && General.Map.Data.GetTextureExists(l.Front.LongHighTexture))
						texture = General.Map.Data.GetTextureImage(l.Front.LongHighTexture);
					else if(l.Front.LowRequired() && l.Front.LongLowTexture != MapSet.EmptyLongName && General.Map.Data.GetTextureExists(l.Front.LongLowTexture))
						texture = General.Map.Data.GetTextureImage(l.Front.LongLowTexture);

					if(texture != null && texture.IsImageLoaded)
						l.Front.OffsetX = (int)Math.Round((reversed ? totalLength - curLength - l.Length : curLength)) % texture.Width;
				}

				if(l.Back != null) 
				{
					ImageData texture = null;

					if(l.Back.MiddleRequired() && l.Back.LongMiddleTexture != MapSet.EmptyLongName && General.Map.Data.GetTextureExists(l.Back.LongMiddleTexture))
						texture = General.Map.Data.GetTextureImage(l.Back.LongMiddleTexture);
					else if(l.Back.HighRequired() && l.Back.LongHighTexture != MapSet.EmptyLongName && General.Map.Data.GetTextureExists(l.Back.LongHighTexture))
						texture = General.Map.Data.GetTextureImage(l.Back.LongHighTexture);
					else if(l.Back.LowRequired() && l.Back.LongLowTexture != MapSet.EmptyLongName && General.Map.Data.GetTextureExists(l.Back.LongLowTexture))
						texture = General.Map.Data.GetTextureImage(l.Back.LongLowTexture);

					if(texture != null && texture.IsImageLoaded)
						l.Back.OffsetX = (int)Math.Round((reversed ? totalLength - curLength - l.Length : curLength)) % texture.Width;
				}

				curLength += l.Length;
			}
		}

		private static void AutoAlignTexturesOnSidesUdmf(List<Linedef> lines, double totalLength, bool reversed) 
		{
			double curLength = 0f;

			foreach(Linedef l in lines) 
			{
				if(l.Front != null) 
				{
					if(l.Front.MiddleRequired() && l.Front.LongMiddleTexture != MapSet.EmptyLongName && General.Map.Data.GetTextureExists(l.Front.LongMiddleTexture)) 
					{
						ImageData texture = General.Map.Data.GetTextureImage(l.Front.LongMiddleTexture);
						double offset = (int)Math.Round((reversed ? totalLength - curLength - l.Length : curLength));
						if(texture.IsImageLoaded) offset %= texture.Width;
						if(offset > 0) UniFields.SetFloat(l.Front.Fields, "offsetx_mid", offset);
					}

					if(l.Front.HighRequired() && l.Front.LongHighTexture != MapSet.EmptyLongName && General.Map.Data.GetTextureExists(l.Front.LongHighTexture)) 
					{
						ImageData texture = General.Map.Data.GetTextureImage(l.Front.LongHighTexture);
						double offset = (int)Math.Round((reversed ? totalLength - curLength - l.Length : curLength));
						if(texture.IsImageLoaded) offset %= texture.Width;
						if(offset > 0) UniFields.SetFloat(l.Front.Fields, "offsetx_top", offset);
					}

					if(l.Front.LowRequired() && l.Front.LongLowTexture != MapSet.EmptyLongName && General.Map.Data.GetTextureExists(l.Front.LongLowTexture)) 
					{
						ImageData texture = General.Map.Data.GetTextureImage(l.Front.LongLowTexture);
						double offset = (int)Math.Round((reversed ? totalLength - curLength - l.Length : curLength));
						if(texture.IsImageLoaded) offset %= texture.Width;
						if(offset > 0) UniFields.SetFloat(l.Front.Fields, "offsetx_bottom", offset);
					}
				}

				if(l.Back != null) 
				{
					if(l.Back.MiddleRequired() && l.Back.LongMiddleTexture != MapSet.EmptyLongName && General.Map.Data.GetTextureExists(l.Back.LongMiddleTexture)) 
					{
						ImageData texture = General.Map.Data.GetTextureImage(l.Back.LongMiddleTexture);
						double offset = (int)Math.Round((reversed ? totalLength - curLength - l.Length : curLength));
						if(texture.IsImageLoaded) offset %= texture.Width;
						if(offset > 0) UniFields.SetFloat(l.Back.Fields, "offsetx_mid", offset);
					}

					if(l.Back.HighRequired() && l.Back.LongHighTexture != MapSet.EmptyLongName && General.Map.Data.GetTextureExists(l.Back.LongHighTexture)) 
					{
						ImageData texture = General.Map.Data.GetTextureImage(l.Back.LongHighTexture);
						double offset = (int)Math.Round((reversed ? totalLength - curLength - l.Length : curLength));
						if(texture.IsImageLoaded) offset %= texture.Width;
						if(offset > 0) UniFields.SetFloat(l.Back.Fields, "offsetx_top", offset);
					}

					if(l.Back.LowRequired() && l.Back.LongLowTexture != MapSet.EmptyLongName && General.Map.Data.GetTextureExists(l.Back.LongLowTexture)) 
					{
						ImageData texture = General.Map.Data.GetTextureImage(l.Back.LongLowTexture);
						double offset = (int)Math.Round((reversed ? totalLength - curLength - l.Length : curLength));
						if(texture.IsImageLoaded) offset %= texture.Width;
						if(offset > 0) UniFields.SetFloat(l.Back.Fields, "offsetx_bottom", offset);
					}
				}

				curLength += l.Length;
			}
		}
		
		#endregion

		#region ================== Flat Floodfill

		public static void FloodfillFlats(Sector start, bool fillceilings, HashSet<long> originalflats, string fillflat, bool resetsectormarks)
		{
			Stack<Sector> todo = new Stack<Sector>(50);

			if(resetsectormarks) General.Map.Map.ClearMarkedSectors(false);
			
			if((originalflats.Contains(start.LongFloorTexture) && !fillceilings) ||
			   (originalflats.Contains(start.LongCeilTexture) && fillceilings))
			{
				todo.Push(start);
			}

			while(todo.Count > 0)
			{
				Sector s = todo.Pop();
				
				if(fillceilings) s.SetCeilTexture(fillflat);
				else s.SetFloorTexture(fillflat);
				s.Marked = true;
				
				foreach(Sidedef sd in s.Sidedefs)
				{
					if((sd.Other != null) && !sd.Other.Sector.Marked)
					{
						Sector os = sd.Other.Sector;
						
						if((originalflats.Contains(os.LongFloorTexture) && !fillceilings) ||
						   (originalflats.Contains(os.LongCeilTexture) && fillceilings))
						{
							todo.Push(os);
						}
					}
				}
			}
		}

		#endregion

		#region ================== Texture Floodfill

		public static void FloodfillTextures(Sidedef start, HashSet<long> originaltextures, string filltexture, bool resetsidemarks)
		{
			Stack<SidedefFillJob> todo = new Stack<SidedefFillJob>(50);

			if(resetsidemarks) General.Map.Map.ClearMarkedSidedefs(false);
			
			if(SidedefTextureMatch(start, originaltextures))
			{
				SidedefFillJob first = new SidedefFillJob();
				first.sidedef = start;
				first.forward = true;
				todo.Push(first);
			}
			
			while(todo.Count > 0)
			{
				SidedefFillJob j = todo.Pop();

				if(j.sidedef.HighRequired() && originaltextures.Contains(j.sidedef.LongHighTexture)) j.sidedef.SetTextureHigh(filltexture);
				if((j.sidedef.LongMiddleTexture != MapSet.EmptyLongName || j.sidedef.MiddleRequired()) &&
				   originaltextures.Contains(j.sidedef.LongMiddleTexture)) j.sidedef.SetTextureMid(filltexture);
				if(j.sidedef.LowRequired() && originaltextures.Contains(j.sidedef.LongLowTexture)) j.sidedef.SetTextureLow(filltexture);
				
				j.sidedef.Marked = true;
				
				if(j.forward)
				{
					Vertex v = j.sidedef.IsFront ? j.sidedef.Line.End : j.sidedef.Line.Start;
					AddSidedefsForFloodfill(todo, v, true, originaltextures);

					v = j.sidedef.IsFront ? j.sidedef.Line.Start : j.sidedef.Line.End;
					AddSidedefsForFloodfill(todo, v, false, originaltextures);
				}
				else
				{
					Vertex v = j.sidedef.IsFront ? j.sidedef.Line.Start : j.sidedef.Line.End;
					AddSidedefsForFloodfill(todo, v, false, originaltextures);

					v = j.sidedef.IsFront ? j.sidedef.Line.End : j.sidedef.Line.Start;
					AddSidedefsForFloodfill(todo, v, true, originaltextures);
				}
			}
		}

		private static void AddSidedefsForFloodfill(Stack<SidedefFillJob> stack, Vertex v, bool forward, HashSet<long> texturelongnames)
		{
			foreach(Linedef ld in v.Linedefs)
			{
				Sidedef side1 = forward ? ld.Front : ld.Back;
				Sidedef side2 = forward ? ld.Back : ld.Front;

                if ((side1 != null && side1.Marked) ||
                    (side2 != null && side2.Marked)) continue;

				if((ld.Start == v) && (side1 != null) && !side1.Marked)
				{
					if(SidedefTextureMatch(side1, texturelongnames))
					{
						SidedefFillJob nj = new SidedefFillJob();
						nj.forward = forward;
						nj.sidedef = side1;
						stack.Push(nj);
					}
				}
				else if((ld.End == v) && (side2 != null) && !side2.Marked)
				{
					if(SidedefTextureMatch(side2, texturelongnames))
					{
						SidedefFillJob nj = new SidedefFillJob();
						nj.forward = forward;
						nj.sidedef = side2;
						stack.Push(nj);
					}
				}
			}
		}

		#endregion

		#region ================== Texture Alignment
		

		public static bool SidedefTextureMatch(Sidedef sd, HashSet<long> texturelongnames)
		{
			return (texturelongnames.Contains(sd.LongHighTexture) && sd.HighRequired()) ||
				   (texturelongnames.Contains(sd.LongLowTexture) && sd.LowRequired()) ||
				   (texturelongnames.Contains(sd.LongMiddleTexture) && (sd.MiddleRequired() || sd.LongMiddleTexture != MapSet.EmptyLongName));
		}

		public static double GetSidedefOffsetY(Sidedef side, VisualGeometryType part, double offset, double scaleY, bool fromNormalized)
		{
			switch(part)
			{
				case VisualGeometryType.WALL_UPPER:
					return GetSidedefTopOffsetY(side, offset, scaleY, fromNormalized);
				
				case VisualGeometryType.WALL_MIDDLE:
				case VisualGeometryType.WALL_MIDDLE_3D:
					return GetSidedefMiddleOffsetY(side, offset, scaleY, fromNormalized);

				case VisualGeometryType.WALL_LOWER:
					return GetSidedefBottomOffsetY(side, offset, scaleY, fromNormalized);

				default:
					throw new NotSupportedException("Tools.GetSidedefOffsetY: \"" + part + "\" geometry type is not supported!");
			}
		}

		public static double GetSidedefTopOffsetY(Sidedef side, double offset, double scaleY, bool fromNormalized) 
		{
			if(side.Line.IsFlagSet(General.Map.Config.UpperUnpeggedFlag) || side.Other == null || side.Other.Sector == null)
				return offset;

			scaleY = Math.Abs(scaleY);

			double surfaceHeight = side.GetHighHeight() * scaleY;
			return Math.Round((fromNormalized ? offset + surfaceHeight : offset - surfaceHeight), General.Map.FormatInterface.VertexDecimals);
		}

		public static double GetSidedefMiddleOffsetY(Sidedef side, double offset, double scaleY, bool fromNormalized) 
		{
			if(side.Sector == null) return offset;

			scaleY = Math.Abs(scaleY);

			double surfaceHeight;
			if(side.Other != null && side.Other.Sector != null)
			{
				if(side.Line.IsFlagSet(General.Map.Config.PegMidtextureFlag))
				{
					surfaceHeight = (side.Sector.CeilHeight - Math.Max(side.Sector.FloorHeight, side.Other.Sector.FloorHeight)) * scaleY;
				} 
				else 
				{
					surfaceHeight = Math.Abs(side.Sector.CeilHeight - side.Other.Sector.CeilHeight) * scaleY;
				}
			}
			else
			{
				if(side.Line.IsFlagSet(General.Map.Config.PegMidtextureFlag))
				{
					surfaceHeight = (Math.Abs(side.Sector.CeilHeight - side.Sector.FloorHeight)) * scaleY;
				}
				else
				{
					return offset;
				}
			}

			return Math.Round((fromNormalized ? offset + surfaceHeight : offset - surfaceHeight), General.Map.FormatInterface.VertexDecimals);
		}

		public static double GetSidedefBottomOffsetY(Sidedef side, double offset, double scaleY, bool fromNormalized) 
		{
			double surfaceHeight;

			scaleY = Math.Abs(scaleY);

			if (side.Line.IsFlagSet(General.Map.Config.LowerUnpeggedFlag)) 
			{
				if(side.Other == null || side.Other.Sector == null || !side.Sector.HasSkyCeiling ||
					!side.Other.Sector.HasSkyCeiling)
					return offset;

				surfaceHeight = (side.Sector.CeilHeight - side.Other.Sector.CeilHeight) * scaleY;
			} 
			else 
			{
				surfaceHeight = (side.Sector.CeilHeight - side.Other.Sector.FloorHeight) * scaleY;
			}

			return Math.Round((fromNormalized ? offset + surfaceHeight : offset - surfaceHeight), General.Map.FormatInterface.VertexDecimals);
		}
		
		#endregion
		
		#region ================== Tags and Actions
		
		/// <summary>
		/// This removes all tags on the marked geometry.
		/// </summary>
		public static void RemoveMarkedTags()
		{
			General.Map.Map.ForAllTags<object>(RemoveTagHandler, true, null);
		}
		
		private static void RemoveTagHandler(MapElement element, bool actionargument, UniversalType type, ref int value, object obj)
		{
			value = 0;
		}
		
		/// <summary>
		/// This renumbers all tags on the marked geometry.
		/// </summary>
		public static void RenumberMarkedTags()
		{
			Dictionary<int, int> tagsmap = new Dictionary<int, int>();
			
			General.Map.Map.ForAllTags(CollectTagNumbersHandler, true, tagsmap);
			
			List<int> newtags = General.Map.Map.GetMultipleNewTags(tagsmap.Count, false);
			
			int index = 0;
			List<int> oldkeys = new List<int>(tagsmap.Keys);
			foreach(int ot in oldkeys) tagsmap[ot] = newtags[index++];
			
			General.Map.Map.ForAllTags(RenumberTagsHandler, true, tagsmap);
		}
		
		private static void CollectTagNumbersHandler(MapElement element, bool actionargument, UniversalType type, ref int value, Dictionary<int, int> tagsmap)
		{
			if(value != 0)
				tagsmap[value] = value;
		}

		private static void RenumberTagsHandler(MapElement element, bool actionargument, UniversalType type, ref int value, Dictionary<int, int> tagsmap)
		{
			if(value != 0)
				value = tagsmap[value];
		}
		
		/// <summary>
		/// This removes all actions on the marked geometry.
		/// </summary>
		public static void RemoveMarkedActions()
		{
			foreach(Thing t in General.Map.Map.Things)
			{
				if(t.Marked)
				{
					t.Action = 0;
					for(int i = 0; i < t.Args.Length; i++) t.Args[i] = 0;
				}
			}
			
			foreach(Linedef l in General.Map.Map.Linedefs)
			{
				if(l.Marked)
				{
					l.Action = 0;
					for(int i = 0; i < l.Args.Length; i++) l.Args[i] = 0;
				}
			}
		}
		
		#endregion

		#region ================== Things (mxd)

		public static bool TryAlignThingToLine(Thing t, Linedef l) 
		{
			if(l.Back == null) 
			{
				if(CanAlignThingTo(t, l.Front.Sector))
				{
					AlignThingToLine(t, l, true);
					return true;
				}
				return false;
			}

			if(l.Front == null ) 
			{
				if(CanAlignThingTo(t, l.Back.Sector)) 
				{
					AlignThingToLine(t, l, false);
					return true;
				}
				return false;
			}

			double side = l.SideOfLine(t.Position);

			if(side == 0) 
			{ 
				t.Rotate(General.ClampAngle(180 + l.AngleDeg));
				return true;
			}

			if(side < 0) 
			{ 
				if((l.Front.LongMiddleTexture != MapSet.EmptyLongName && CanAlignThingTo(t, l.Front.Sector)) 
					|| CanAlignThingTo(t, l.Front.Sector, l.Back.Sector)) 
				{
					AlignThingToLine(t, l, true);
					return true;
				}

				return false;
			}

			if((l.Back.LongMiddleTexture != MapSet.EmptyLongName && CanAlignThingTo(t, l.Back.Sector)) 
				|| CanAlignThingTo(t, l.Back.Sector, l.Front.Sector)) 
			{
				AlignThingToLine(t, l, false);
				return true;
			}

			return false;
		}

		private static bool CanAlignThingTo(Thing t, Sector front, Sector back) 
		{
			ThingTypeInfo ti = General.Map.Data.GetThingInfo(t.Type);
			int absz = GetThingAbsoluteZ(t, ti);
			int height = ti.Height == 0 ? 1 : (int)ti.Height;
			Rectangle thing =  new Rectangle(0, t.IsFlipped ? absz - height : absz, 1, height);

			if(front.FloorHeight < back.FloorHeight) 
			{
				Rectangle lower = new Rectangle(0, front.FloorHeight, 1, back.FloorHeight - front.FloorHeight);
				if(thing.IntersectsWith(lower)) return true;
			}

			if(front.CeilHeight > back.CeilHeight) 
			{
				Rectangle upper = new Rectangle(0, back.CeilHeight, 1, front.CeilHeight - back.CeilHeight);
				if(thing.IntersectsWith(upper)) return true;
			}

			return false;
		}

		private static bool CanAlignThingTo(Thing t, Sector sector) 
		{
			ThingTypeInfo ti = General.Map.Data.GetThingInfo(t.Type);
			int absz = GetThingAbsoluteZ(t, ti);
			Rectangle thing = new Rectangle(0, absz, 1, ti.Height == 0 ? 1 : (int)ti.Height);

			Rectangle middle = new Rectangle(0, sector.FloorHeight, 1, sector.CeilHeight - sector.FloorHeight);
			return thing.IntersectsWith(middle);
		}

		private static void AlignThingToLine(Thing t, Linedef l, bool front) 
		{
			Vector2D pos = l.NearestOnLine(t.Position);
			Sector initialSector = t.Sector;

			if(front)
				t.Move(new Vector2D(pos.x - Math.Cos(l.Angle), pos.y - Math.Sin(l.Angle)));
			else
				t.Move(new Vector2D(pos.x + Math.Cos(l.Angle), pos.y + Math.Sin(l.Angle)));

			t.SnapToAccuracy();
			t.DetermineSector();
			t.Rotate(General.ClampAngle(front ? 180 + l.AngleDeg : l.AngleDeg));

			if(initialSector != t.Sector && General.Map.FormatInterface.HasThingHeight) 
			{
				ThingTypeInfo ti = General.Map.Data.GetThingInfo(t.Type);
				if(ti.AbsoluteZ || t.AbsoluteZ) return;

				if(t.IsFlipped && initialSector.CeilHeight != t.Sector.CeilHeight) 
				{
					t.Move(t.Position.x, t.Position.y, t.Position.z - (initialSector.CeilHeight - t.Sector.CeilHeight));
					return;
				}

				if(initialSector.FloorHeight != t.Sector.FloorHeight)
					t.Move(t.Position.x, t.Position.y, t.Position.z + (initialSector.FloorHeight - t.Sector.FloorHeight));
			}
		}

		public static int GetThingAbsoluteZ(Thing t, ThingTypeInfo ti)
		{
			if(ti.AbsoluteZ || t.AbsoluteZ) return (int)t.Position.z;

			if(t.Sector != null) 
			{
				if(t.IsFlipped) return (int)(t.Sector.CeilHeight - t.Position.z - ti.Height);
				
				return (int)(t.Sector.FloorHeight + t.Position.z);
			}
			return (int)t.Position.z;
		}

		#endregion

		#region ================== Sectors (mxd)

		public static void SplitOuterSectors(IEnumerable<Linedef> drawnlines)
		{
			Dictionary<Sector, HashSet<Sidedef>> sectorsidesref = new Dictionary<Sector, HashSet<Sidedef>>();
			HashSet<Sidedef> drawnsides = new HashSet<Sidedef>();

			foreach(Linedef l in drawnlines)
			{
				if(l.Front != null && (l.Front.Sector != null && !SectorWasInvalid(l.Front.Sector)))
				{
					if(l.Front.Sector.Triangles.IslandVertices.Count > 1)
					{
						if(!sectorsidesref.ContainsKey(l.Front.Sector)) sectorsidesref[l.Front.Sector] = new HashSet<Sidedef>();
						sectorsidesref[l.Front.Sector].Add(l.Front);
					}
					drawnsides.Add(l.Front);
				}

				if(l.Back != null && (l.Back.Sector != null && !SectorWasInvalid(l.Back.Sector)))
				{
					if(l.Back.Sector.Triangles.IslandVertices.Count > 1)
					{
						if(!sectorsidesref.ContainsKey(l.Back.Sector)) sectorsidesref[l.Back.Sector] = new HashSet<Sidedef>();
						sectorsidesref[l.Back.Sector].Add(l.Back);
					}
					drawnsides.Add(l.Back);
				}
			}

			foreach(KeyValuePair<Sector, HashSet<Sidedef>> group in sectorsidesref)
			{
				if(group.Key.Sidedefs.Count == group.Value.Count)
				{
					group.Key.Marked = true;
					continue;
				}

				foreach(Sidedef side in group.Value)
				{
					if(side.Sector != group.Key) continue;

					List<LinedefSide> linedefsides = FindPotentialSectorAt(side.Line, side.IsFront);

					if(linedefsides != null && linedefsides.Count > 0 && linedefsides.Count < group.Key.Sidedefs.Count)
					{
						HashSet<Sidedef> newsectorsides = new HashSet<Sidedef>();
						foreach(LinedefSide ls in linedefsides)
						{
							Sidedef s = (ls.Front ? ls.Line.Front : ls.Line.Back);
							if(s != null) newsectorsides.Add(s);
						}

						foreach(Sidedef s in group.Key.Sidedefs)
						{
							if(newsectorsides.Contains(s)) continue;
							if(drawnsides.Contains(s))
							{
								Sector newsector = MakeSector(linedefsides, null, false);
								if(newsector != null)
								{
									newsector.UpdateCache();
									group.Key.UpdateCache();
								}

								SectorWasInvalid(group.Key);

								break;
							}
						}
					}
				}
			}
		}

		private static bool SectorWasInvalid(Sector s)
		{
			if(s.Sidedefs == null || s.Sidedefs.Count < 3 || s.FlatVertices.Length < 3)
			{
				HashSet<Linedef> changedlines = new HashSet<Linedef>();
				if(s.Sidedefs != null)
				{
					foreach(Sidedef side in s.Sidedefs) changedlines.Add(side.Line);
				}

				s.Dispose();

				foreach(Linedef l in changedlines)
				{
					l.ApplySidedFlags();
					if(l.Front == null)
					{
						l.FlipVertices();
						l.FlipSidedefs();
					}
				}

				return true;
			}

			return false;
		}

		#endregion

		#region ================== Linedefs (mxd)

		/// <summary>Flips sector linedefs so they all face either inward or outward.</summary>
		public static void FlipSectorLinedefs(ICollection<Sector> sectors, bool selectedlinesonly) 
		{
			HashSet<Linedef> processed = new HashSet<Linedef>();
			
			foreach(Sector s in sectors) 
			{
				List<Linedef> frontlines = new List<Linedef>();
				List<Linedef> backlines = new List<Linedef>();
				int unselectedfrontlines = 0;
				int unselectedbacklines = 0;

				foreach(Sidedef side in s.Sidedefs) 
				{
					if(processed.Contains(side.Line)) continue;
					if(selectedlinesonly && !side.Line.Selected)
					{
						if(side == side.Line.Front) unselectedfrontlines++;
						else unselectedbacklines++;
						continue;
					}
					
					if(side == side.Line.Front) 
						frontlines.Add(side.Line);
					else
						backlines.Add(side.Line);

					processed.Add(side.Line);
				}

				if(frontlines.Count == 0 || (frontlines.Count + unselectedfrontlines > backlines.Count + unselectedbacklines && backlines.Count > 0)) 
				{
					foreach(Linedef l in backlines) 
					{
						l.FlipVertices();
						l.FlipSidedefs();
					}
				} 
				else 
				{
					foreach(Linedef l in frontlines) 
					{
						if(l.Back != null)
						{
							l.FlipVertices();
							l.FlipSidedefs();
						}
					}
				}
			}
		}

		#endregion

		#region ================== Sidedefs (mxd)

		/// <summary>Updates the 'lightfog' UDMF flag to display sidedef brightness on fogged walls. Returns 1 if flag was added, -1 if it was removed, 0 if flag wasn't changed</summary>
		public static int UpdateLightFogFlag(Sidedef side) 
		{
			if(side.Sector == null) return 0;
			if(!side.Fields.ContainsKey("light")) 
			{
				if(side.IsFlagSet("lightfog")) 
				{
					side.SetFlag("lightfog", false);
					return -1;
				}
				return 0;
			}

			if(General.Map.Data.MapInfo.HasFadeColor ||
			   (General.Map.Data.MapInfo.HasOutsideFogColor && side.Sector.HasSkyCeiling) ||
			   side.Sector.Fields.ContainsKey("fadecolor")) 
			{
				if(!side.IsFlagSet("lightfog")) 
				{
					side.SetFlag("lightfog", true);
					return 1;
				}
			} 
			else 
			{
				if(side.IsFlagSet("lightfog")) 
				{
					side.SetFlag("lightfog", false);
					return -1;
				}
			}

			return 0;
		}

		#endregion

		#region ================== Misc Exported Functions

		/// <summary>
		/// This performs a Hermite spline interpolation and returns the result position.
		/// Where u (0 - 1) is the wanted position on the curve between p1 (using tangent t1) and p2 (using tangent t2).
		/// </summary>
		public static Vector2D HermiteSpline(Vector2D p1, Vector2D t1, Vector2D p2, Vector2D t2, float u)
		{
			return RenderDevice.V2D(Vector2f.Hermite(RenderDevice.V2(p1), RenderDevice.V2(t1), RenderDevice.V2(p2), RenderDevice.V2(t2), u));
		}

		/// <summary>
		/// This performs a Hermite spline interpolation and returns the result position.
		/// Where u (0 - 1) is the wanted position on the curve between p1 (using tangent t1) and p2 (using tangent t2).
		/// </summary>
		public static Vector3D HermiteSpline(Vector3D p1, Vector3D t1, Vector3D p2, Vector3D t2, float u)
		{
			return RenderDevice.V3D(Vector3f.Hermite(RenderDevice.V3(p1), RenderDevice.V3(t1), RenderDevice.V3(p2), RenderDevice.V3(t2), u));
		}

		public static int GetDropDownWidth(ComboBox cb) 
		{
			string longest = null;
			foreach(var obj in cb.Items)
			{
				string text = (obj != null ? obj.ToString() : string.Empty);
				if(longest == null || text.Length > longest.Length) longest = text;
			}

			if(string.IsNullOrEmpty(longest)) return 1;
			return TextRenderer.MeasureText(longest, cb.Font).Width + 12;
		}

		public static PixelColor GetSectorFadeColor(Sector s)
		{
			if(s.Fields.ContainsKey("fadecolor")) return PixelColor.FromInt(s.Fields.GetValue("fadecolor", 0));
			if(General.Map.Data.MapInfo.HasOutsideFogColor && s.HasSkyCeiling)
				return PixelColor.FromColor(General.Map.Data.MapInfo.OutsideFogColor.ToColor());

			return PixelColor.FromColor(General.Map.Data.MapInfo.HasFadeColor ? General.Map.Data.MapInfo.FadeColor.ToColor() : Color.Black);
		}

		#endregion
	}
}
