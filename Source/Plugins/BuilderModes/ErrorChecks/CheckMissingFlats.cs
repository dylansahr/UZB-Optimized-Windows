#region ================== Namespaces

using CodeImp.DoomBuilder.Map;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	[ErrorChecker("Check missing flats", true, 40)]
	public class CheckMissingFlats : ErrorChecker
	{
		#region ================== Constants

		private const int PROGRESS_STEP = 1000;

		#endregion

		#region ================== Constructor / Destructor

		public CheckMissingFlats() 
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
				if(s.LongFloorTexture == MapSet.EmptyLongName) SubmitResult(new ResultMissingFlat(s, false));

				if(s.LongCeilTexture == MapSet.EmptyLongName) SubmitResult(new ResultMissingFlat(s, true));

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
