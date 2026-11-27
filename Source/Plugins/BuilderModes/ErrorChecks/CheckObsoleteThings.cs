#region ================== Namespaces

using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Map;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	[ErrorChecker("Check obsolete things", true, 50)]
	public class CheckObsoleteThings : ErrorChecker
	{
		#region ================== Constants

		private const int PROGRESS_STEP = 10;

		#endregion

		#region ================== Properties

		public override bool SkipCheck { get { return string.IsNullOrEmpty(General.Map.Config.DecorateGames); } }

		#endregion

		#region ================== Constructor / Destructor

		public CheckObsoleteThings()	
		{
			SetTotalProgress(General.Map.Map.Things.Count / PROGRESS_STEP);
		}

		#endregion

		#region ================== Methods

		public override void Run() 
		{
			int progress = 0;
			int stepprogress = 0;

			foreach(Thing t in General.Map.Map.Things) 
			{
				ThingTypeInfo info = General.Map.Data.GetThingInfoEx(t.Type);
				if(info != null && info.IsObsolete)
				{
					SubmitResult(new ResultObsoleteThing(t, info.ObsoleteMessage));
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
