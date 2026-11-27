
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
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Config;
using System.Threading;
using System.Drawing;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	[ErrorChecker("Check stuck things", true, 1000)]
	public class CheckStuckThings : ErrorChecker
	{
		#region ================== Constants

		private const int PROGRESS_STEP = 10;
		private const float ALLOWED_STUCK_DISTANCE = 6.0f;

		#endregion

		#region ================== Constructor / Destructor

		public CheckStuckThings()
		{
			SetTotalProgress(General.Map.Map.Things.Count / PROGRESS_STEP);
		}
		
		#endregion
		
		#region ================== Methods
		
		public override void Run()
		{
			BlockMap<BlockEntry> blockmap = AnalysisBlockMap;
			int progress = 0;
			int stepprogress = 0;
			float maxradius = 0;
			HashSet<ulong> processedthingpairs = new HashSet<ulong>();

			foreach(ThingTypeInfo tti in General.Map.Data.ThingTypes)
			{
				if(tti.Radius > maxradius) maxradius = tti.Radius;
			}

			foreach(Thing t in General.Map.Map.Things)
			{
				ThingTypeInfo info = General.Map.Data.GetThingInfo(t.Type);
				bool stuck = false;

				if( (info.ErrorCheck == ThingTypeInfo.THING_ERROR_INSIDE_STUCK) &&
					(info.Blocking > ThingTypeInfo.THING_BLOCKING_NONE))
				{
					float blockingsize = t.Size - ALLOWED_STUCK_DISTANCE;
					Vector2D lt = new Vector2D(t.Position.x - blockingsize, t.Position.y - blockingsize);
					Vector2D rb = new Vector2D(t.Position.x + blockingsize, t.Position.y + blockingsize);
					Vector2D bmlt = new Vector2D(t.Position.x - maxradius, t.Position.y - maxradius);
					Vector2D bmrb = new Vector2D(t.Position.x + maxradius, t.Position.y + maxradius);

					List<BlockEntry> blocks = blockmap.GetSquareRange(new RectangleF((float)bmlt.x, (float)bmlt.y, (float)(bmrb.x - bmlt.x), (float)(bmrb.y - bmlt.y)));
					HashSet<Linedef> doneblocklines = new HashSet<Linedef>();

					foreach(BlockEntry b in blocks)
					{
						foreach(Linedef l in b.Lines)
						{
							if(((l.Back == null) || l.IsFlagSet(General.Map.Config.ImpassableFlag)) && !doneblocklines.Contains(l))
							{
								if(PointInRect(lt, rb, l.Start.Position) || PointInRect(lt, rb, l.End.Position))
								{
									stuck = true;
									SubmitResult(new ResultStuckThingInLine(t, l));
								}
								else if(Line2D.GetIntersection(l.Start.Position, l.End.Position, lt.x, lt.y, rb.x, lt.y) ||
										Line2D.GetIntersection(l.Start.Position, l.End.Position, rb.x, lt.y, rb.x, rb.y) ||
										Line2D.GetIntersection(l.Start.Position, l.End.Position, rb.x, rb.y, lt.x, rb.y) ||
										Line2D.GetIntersection(l.Start.Position, l.End.Position, lt.x, rb.y, lt.x, lt.y))
								{
									stuck = true;
									SubmitResult(new ResultStuckThingInLine(t, l));
								}
								
								doneblocklines.Add(l);
							}
						}

						if(info.Blocking != ThingTypeInfo.THING_BLOCKING_NONE) 
						{
							foreach(Thing ot in b.Things)
							{
								if(t.Index == ot.Index) continue;

								if(General.Map.Data.GetThingInfo(ot.Type).Blocking == ThingTypeInfo.THING_BLOCKING_NONE) continue;

								uint first = (uint)Math.Min(t.Index, ot.Index);
								uint second = (uint)Math.Max(t.Index, ot.Index);
								ulong pairkey = ((ulong)first << 32) | second;
								if(!processedthingpairs.Add(pairkey)) continue;

								if(ThingsOverlap(t, ot) && FlagsOverlap(t, ot))
								{
									stuck = true;
									SubmitResult(new ResultStuckThingInThing(t, ot));
								}

							}
						}
					}
				}

				if(!stuck && info.ErrorCheck >= ThingTypeInfo.THING_ERROR_INSIDE) 
				{
					Linedef line = FindNearestLinedef(blockmap, t.Position);
					bool outside = line == null || (line.SideOfLine(t.Position) <= 0 ? line.Front == null : line.Back == null);

					if(outside) 
					{
						SubmitResult(new ResultThingOutside(t));
					}
				}
				
				if((progress & 63) == 0 && YieldForCancellation()) return;

				if((++progress / PROGRESS_STEP) > stepprogress)
				{
					stepprogress = (progress / PROGRESS_STEP);
					AddProgress(1);
				}
			}
		}
		
		private static Linedef FindNearestLinedef(BlockMap<BlockEntry> blockmap, Vector2D position)
		{
			double radius = blockmap.BlockSize * 2.0;
			double bestdistance = radius * radius;
			Linedef nearest = null;
			foreach(BlockEntry block in blockmap.GetSquareRange(position.x - radius, position.y - radius, radius * 2, radius * 2))
			{
				foreach(Linedef line in block.Lines)
				{
					double distance = line.SafeDistanceToSq(position, true);
					if(distance < bestdistance || (distance == bestdistance && nearest != null && line.Index < nearest.Index))
					{
						bestdistance = distance;
						nearest = line;
					}
				}
			}

			return nearest ?? General.Map.Map.NearestLinedef(position);
		}

		private static bool PointInRect(Vector2D lt, Vector2D rb, Vector2D p)
		{
			return (p.x >= lt.x) && (p.x <= rb.x) && (p.y <= lt.y) && (p.y >= rb.y);
		}

		private static bool ThingsOverlap(Thing t1, Thing t2)
		{
			Vector3D p1 = t1.Position;
			Vector3D p2 = t2.Position;
			ThingTypeInfo t1info = General.Map.Data.GetThingInfo(t1.Type);
			ThingTypeInfo t2info = General.Map.Data.GetThingInfo(t2.Type);
	
			if(		p1.x + t1.Size - ALLOWED_STUCK_DISTANCE < p2.x - t2.Size + ALLOWED_STUCK_DISTANCE ||
					p1.x - t1.Size + ALLOWED_STUCK_DISTANCE > p2.x + t2.Size - ALLOWED_STUCK_DISTANCE ||
					p1.y - t1.Size + ALLOWED_STUCK_DISTANCE > p2.y + t2.Size - ALLOWED_STUCK_DISTANCE ||
					p1.y + t1.Size - ALLOWED_STUCK_DISTANCE < p2.y - t2.Size + ALLOWED_STUCK_DISTANCE)
				return false;

			if(t1info.Blocking == ThingTypeInfo.THING_BLOCKING_FULL || t2info.Blocking == ThingTypeInfo.THING_BLOCKING_FULL)
				return true;

			if(p1.z > p2.z + t2info.Height || p1.z + t1info.Height < p2.z)
				return false;

			return true;
		}
		
		private static bool FlagsOverlap(Thing t1, Thing t2) 
		{
			if(General.Map.Config.ThingFlagsCompare.Count < 1) return true;
			Dictionary<string, ThingFlagsCompareResult> results = new Dictionary<string, ThingFlagsCompareResult>(General.Map.Config.ThingFlagsCompare.Count);

			foreach(ThingFlagsCompareGroup group in General.Map.Config.ThingFlagsCompare.Values)
				results[group.Name] = group.Compare(t1, t2);

			foreach(ThingFlagsCompareResult result in results.Values)
			{
				if(result.Result == 1)
				{
					foreach(string requiredgroup in result.RequiredGroups)
					{
						if(results[requiredgroup].Result != 1)
						{
							result.Result = 0;
							break;
						}
					}

					if(result.Result == 1)
					{
						foreach(string ignoredgroup in result.IgnoredGroups)
							results[ignoredgroup].Result = 0;
					}
				}
			}

			int overlappinggroupscount = 0;
			int totalgroupscount = results.Values.Count;
			foreach(ThingFlagsCompareResult result in results.Values)
			{
				switch(result.Result)
				{
					case  1: overlappinggroupscount++; break;
					case  0: totalgroupscount--; break;
					case -1: return false;
					default: throw new NotImplementedException("Unknown thing flags comparison result");
				}
			}

			return (totalgroupscount > 0 && overlappinggroupscount == totalgroupscount);
		}
		
		#endregion
	}
}
