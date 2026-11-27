using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Map;

namespace CodeImp.DoomBuilder.BuilderModes.ErrorChecks
{
	[ErrorChecker("Check unknown actions/effects", true, 50)]
	public class CheckUnknownActions : ErrorChecker
	{
		private const int PROGRESS_STEP = 1000;

		public CheckUnknownActions()
		{
			int count = General.Map.Map.Sectors.Count + General.Map.Map.Linedefs.Count;
			if(General.Map.FormatInterface.HasThingAction) count += General.Map.Map.Things.Count;
			
			SetTotalProgress(count / PROGRESS_STEP);
		}

		public override void Run()
		{
			int progress = 0;
			int stepprogress = 0;

			foreach(Linedef l in General.Map.Map.Linedefs)
			{
				if(l.Action != 0 && !General.Map.Config.LinedefActions.ContainsKey(l.Action)
				   && !GameConfiguration.IsGeneralized(l.Action))
				{
					SubmitResult(new ResultUnknownLinedefAction(l));
				}

				if(YieldForCancellation()) return;

				if((++progress / PROGRESS_STEP) > stepprogress)
				{
					stepprogress = (progress / PROGRESS_STEP);
					AddProgress(1);
				}
			}

			foreach(Sector s in General.Map.Map.Sectors)
			{
				if(s.Effect != 0 && !General.Map.Config.SectorEffects.ContainsKey(s.Effect)
				   && !GameConfiguration.IsGeneralizedSectorEffect(s.Effect))
				{
					SubmitResult(new ResultUnknownSectorEffect(s));
				}

				if(YieldForCancellation()) return;

				if((++progress / PROGRESS_STEP) > stepprogress)
				{
					stepprogress = (progress / PROGRESS_STEP);
					AddProgress(1);
				}
			}

			if(!General.Map.FormatInterface.HasThingAction) return;
			foreach(Thing t in General.Map.Map.Things)
			{
				if(t.Action != 0 && !General.Map.Config.LinedefActions.ContainsKey(t.Action) 
				   && !GameConfiguration.IsGeneralized(t.Action))
				{
					SubmitResult(new ResultUnknownThingAction(t));
				}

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
