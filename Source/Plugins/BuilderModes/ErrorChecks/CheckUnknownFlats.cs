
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

using CodeImp.DoomBuilder.Map;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	[ErrorChecker("Check unknown flats", true, 40)]
	public class CheckUnknownFlats : ErrorChecker
	{
		#region ================== Constants
		
		private const int PROGRESS_STEP = 1000;
		
		#endregion
		
		#region ================== Constructor / Destructor
		
		public CheckUnknownFlats()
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
				if(s.LongFloorTexture != MapSet.EmptyLongName && !General.Map.Data.GetFlatExists(s.FloorTexture))
					SubmitResult(new ResultUnknownFlat(s, false));

				if(s.LongCeilTexture != MapSet.EmptyLongName && !General.Map.Data.GetFlatExists(s.CeilTexture))
					SubmitResult(new ResultUnknownFlat(s, true));
				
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
