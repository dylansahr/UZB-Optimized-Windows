
#region ================== Copyright (c) 2009 Boris Iwanski

/*
 * Copyright (c) 2009 Boris Iwanski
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

using System.Collections.Generic;
using CodeImp.DoomBuilder.Map;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	[ErrorChecker("Check invalid sectors", true, 300)]
	public class CheckClosedSectors : ErrorChecker
	{
		#region ================== Constants

		private const int PROGRESS_STEP = 40;

		#endregion

		#region ================== Constructor / Destructor

		public CheckClosedSectors()
		{
			SetTotalProgress(General.Map.Map.Sectors.Count / PROGRESS_STEP);
		}
		
		#endregion
		
		#region ================== Methods
		
		public override void Run()
		{
			int progress = 0;
			int stepprogress = 0;
			

			foreach(Sector s in General.Map.Map.Sectors)
			{
				List<Vertex> foundholes = new List<Vertex>();
				Dictionary<Vertex, int> vertices = new Dictionary<Vertex, int>();

				foreach(Sidedef sd in s.Sidedefs)
				{
					if(!vertices.ContainsKey(sd.Line.Start))
					{
						vertices.Add(sd.Line.Start, 0);
					}

					if(!vertices.ContainsKey(sd.Line.End))
					{
						vertices.Add(sd.Line.End, 0);
					}

					if(sd.IsFront) 
					{
						vertices[sd.Line.Start] |= 1;
						vertices[sd.Line.End] |= 2;
					}
					else
					{
						vertices[sd.Line.End] |= 1;
						vertices[sd.Line.Start] |= 2;
					}
				}

				foreach(KeyValuePair<Vertex, int> kvp in vertices)
				{
					if(kvp.Value != 3)
					{
						if(!foundholes.Contains(kvp.Key))
						{
							foundholes.Add(kvp.Key);
						}

						foreach(Linedef cl in kvp.Key.Linedefs)
						{
							if(!((cl.Front != null && cl.Front.Sector == s) || (cl.Back != null && cl.Back.Sector == s)))
							{
								if(vertices.ContainsKey(cl.Start) && vertices[cl.Start] == 3 && !foundholes.Contains(cl.Start))
								{
									foundholes.Add(cl.Start);
								}

								if(vertices.ContainsKey(cl.End) && vertices[cl.End] == 3 && !foundholes.Contains(cl.End))
								{
									foundholes.Add(cl.End);
								}
							}
						}
					}
				}

				if(foundholes.Count > 0)
				{
					SubmitResult(new ResultSectorUnclosed(s, foundholes));
				}
				else if(s.Sidedefs.Count < 3 || s.BBox.IsEmpty)
				{
					SubmitResult(new ResultSectorInvalid(s));
				}
				else
				{
					HashSet<Linedef> lines = new HashSet<Linedef>();
					foreach(Sidedef side in s.Sidedefs)
						if(side.Line != null && !lines.Contains(side.Line)) lines.Add(side.Line);

					if(lines.Count < 3) SubmitResult(new ResultSectorInvalid(s));
				}

				if(YieldForCancellation()) return;

				if((++progress / PROGRESS_STEP) > stepprogress)
				{
					stepprogress = (progress / PROGRESS_STEP);
					AddProgress(1);
				}
			}
		}
		
		#endregion
	}
}
