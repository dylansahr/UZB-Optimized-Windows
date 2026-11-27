using CodeImp.DoomBuilder.Map;

namespace CodeImp.DoomBuilder.BuilderModes
{
	[ErrorChecker("Check very short linedefs", false, 10)]
	public class CheckShortLinedefs : ErrorChecker
	{
		private const int PROGRESS_STEP = 1000;

		public override bool SkipCheck { get { return !General.Map.UDMF; } }
		
		public CheckShortLinedefs() 
		{
			SetTotalProgress(General.Map.Map.Linedefs.Count / PROGRESS_STEP);
		}

		public override void Run() 
		{
			int progress = 0;
			int stepprogress = 0;

			foreach(Linedef l in General.Map.Map.Linedefs) 
			{
				if(l.Length < 1.0f) SubmitResult(new ResultShortLinedef(l));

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
