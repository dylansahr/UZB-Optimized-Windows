using CodeImp.DoomBuilder.Map;

namespace CodeImp.DoomBuilder.BuilderModes 
{
	[ErrorChecker("Check unknown things", true, 50)]
	public class CheckUnknownThings : ErrorChecker 
	{
		
		private const int PROGRESS_STEP = 1000;

		public CheckUnknownThings()	
		{
			SetTotalProgress(General.Map.Map.Things.Count / PROGRESS_STEP);
		}

		public override void Run() 
		{
			int progress = 0;
			int stepprogress = 0;

			foreach(Thing t in General.Map.Map.Things) 
			{
				if(General.Map.Data.GetThingInfoEx(t.Type) == null) SubmitResult(new ResultUnknownThing(t));

				if(YieldForCancellation()) return;

				if((++progress / PROGRESS_STEP) > stepprogress) 
				{
					stepprogress = (progress / PROGRESS_STEP);
					AddProgress(1);
				}
			}
		}
	}
}
