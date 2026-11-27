#region ================== Namespaces

using System.Collections.Generic;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Map;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	[ErrorChecker("Check unused things", true, 50)]
	public class CheckUnusedThings : ErrorChecker
	{
		#region ================== Constants

		private const int PROGRESS_STEP = 10;

		#endregion

		#region ================== Constructor / Destructor

		public CheckUnusedThings()	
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
				HashSet<string> activeflags = new HashSet<string>();
				foreach(KeyValuePair<string, bool> group in t.GetFlags())
				{
					if(group.Value) activeflags.Add(group.Key);
				}

				List<string> warnings = ThingFlagsCompare.CheckFlags(activeflags);
				if(warnings.Count > 0)
				{
					SubmitResult(new ResultUnusedThing(t, string.Join(" ", warnings.ToArray())));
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
