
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

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	[ErrorChecker("Check overlapping lines", true, 500)]
	public class CheckOverlappingLines : ErrorChecker
	{
		#region ================== Constants

		private const int PROGRESS_STEP = 100;

		#endregion

		#region ================== Constructor / Destructor

		public CheckOverlappingLines()
		{
			SetTotalProgress(General.Map.Map.Linedefs.Count / PROGRESS_STEP);
		}
		
		#endregion
		
		#region ================== Methods
		
		public override void Run()
		{
			HashSet<Linedef> donelines = new HashSet<Linedef>();
			HashSet<Linedef> blocklines = new HashSet<Linedef>();
			BlockMap<BlockEntry> blockmap = AnalysisBlockMap;
			int decimals = General.Map.FormatInterface.VertexDecimals;
			int progress = 0;
			int stepprogress = 0;

			foreach(Linedef l in General.Map.Map.Linedefs)
			{
				if(!donelines.Contains(l))
				{
					List<BlockEntry> blocks = blockmap.GetLineBlocks(l.Start.Position, l.End.Position);
					blocklines.Clear();
					Line2D source = l.Line;
					foreach(BlockEntry b in blocks)
					{
						foreach(Linedef d in b.Lines)
						{
							if(!object.ReferenceEquals(l, d) && blocklines.Add(d))
							{
								double lu, du;

								Line2D tl = source;
								Line2D td = d.Line;

								if (decimals > 0 &&
										tl.v1.x % 1 != 0.0 && tl.v1.y % 1 != 0.0 && tl.v2.x % 1 != 0.0 && tl.v2.y % 1 != 0.0 &&
										td.v1.x % 1 != 0.0 && td.v1.y % 1 != 0.0 && td.v2.x % 1 != 0.0 && td.v2.y % 1 != 0.0)
								{
									Vector2D offset = new Vector2D(
										(int)ClosestToZero(tl.v1.x, tl.v2.x, td.v1.x, td.v2.x),
										(int)ClosestToZero(tl.v1.y, tl.v2.y, td.v1.y, td.v2.y)
									);

									tl = new Line2D(
										new Vector2D(Math.Round(tl.v1.x - offset.x, decimals), Math.Round(tl.v1.y - offset.y, decimals)),
										new Vector2D(Math.Round(tl.v2.x - offset.x, decimals), Math.Round(tl.v2.y - offset.y, decimals))
									);

									td = new Line2D(
										new Vector2D(Math.Round(td.v1.x - offset.x, decimals), Math.Round(td.v1.y - offset.y, decimals)),
										new Vector2D(Math.Round(td.v2.x - offset.x, decimals), Math.Round(td.v2.y - offset.y, decimals))
									);
								}
								
								if((l.Start.Position == d.Start.Position && l.End.Position == d.End.Position)
									|| (l.Start.Position == d.End.Position && l.End.Position == d.Start.Position)) 
								{
									SubmitResult(new ResultLineOverlapping(l, d));
									donelines.Add(d);
								} 
								else if(tl.GetIntersection(td, out du, out lu)) 
								{
									if(decimals > 0)
									{
										lu = Math.Round(lu, decimals);
										du = Math.Round(du, decimals);
									}

									if ((lu > 0.0) && (lu < 1.0) && (du > 0.0) && (du < 1.0))
									{
										Sector samesector = null;
										if (l.Front != null) samesector = l.Front.Sector;
										else if (l.Back != null) samesector = l.Back.Sector;
										else if (d.Front != null) samesector = d.Front.Sector;
										else if (d.Back != null) samesector = d.Back.Sector;

										if ((l.Front == null) || (l.Front.Sector != samesector)) samesector = null;
										else if ((l.Back == null) || (l.Back.Sector != samesector)) samesector = null;
										else if ((d.Front == null) || (d.Front.Sector != samesector)) samesector = null;
										else if ((d.Back == null) || (d.Back.Sector != samesector)) samesector = null;

										if (samesector == null)
										{
											SubmitResult(new ResultLineOverlapping(l, d));
											donelines.Add(d);
										}
									}
								}
								
							}
						}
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

		private static double ClosestToZero(double a, double b, double c, double d)
		{
			double result = a;
			if(Math.Abs(b) < Math.Abs(result)) result = b;
			if(Math.Abs(c) < Math.Abs(result)) result = c;
			if(Math.Abs(d) < Math.Abs(result)) result = d;
			return result;
		}
		
		#endregion
	}
}
