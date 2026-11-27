using CodeImp.DoomBuilder.Map;

namespace CodeImp.DoomBuilder.BuilderModes
{
	[ErrorChecker("Check unconnected vertices", true, 50)]
	public class CheckStrayVertices : ErrorChecker
	{
		private const int PROGRESS_STEP = 1000;

		public CheckStrayVertices() 
		{
			SetTotalProgress(General.Map.Map.Vertices.Count / PROGRESS_STEP);
		}

		public override void Run() 
		{
			int progress = 0;
			int stepprogress = 0;

			foreach(Vertex v in General.Map.Map.Vertices) 
			{
				if(v.Linedefs == null || v.Linedefs.Count == 0) SubmitResult(new ResultStrayVertex(v));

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
