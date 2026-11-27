using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;
using System.Threading;

namespace CodeImp.DoomBuilder.BuilderModes.ErrorChecks
{
	[ErrorChecker("Check map size", true, 50)]
	public class CheckMapSize : ErrorChecker
	{
		private const int PROGRESS_STEP = 1000;

		public override bool SkipCheck { get { return General.Map.Config.SafeBoundary <= 0; } }

		public CheckMapSize() 
		{
			SetTotalProgress(General.Map.Map.Vertices.Count / PROGRESS_STEP);
		}

		public override void Run() 
		{
			int progress = 0;
			int stepprogress = 0;

			double minx = int.MaxValue;
			double maxx = int.MinValue;
			double miny = int.MaxValue;
			double maxy = int.MinValue;

			foreach(Vertex v in General.Map.Map.Vertices) 
			{
				if(v.Position.x < minx) minx = v.Position.x;
				if(v.Position.x > maxx) maxx = v.Position.x;
				if(v.Position.y < miny) miny = v.Position.y;
				if(v.Position.y > maxy) maxy = v.Position.y;

				try { Thread.Sleep(0); } catch(ThreadInterruptedException) { return; }

				if((++progress / PROGRESS_STEP) > stepprogress) 
				{
					stepprogress = (progress / PROGRESS_STEP);
					AddProgress(1);
				}
			}

			if(maxx - minx > General.Map.Config.SafeBoundary || maxy - miny > General.Map.Config.SafeBoundary)
			{
				SubmitResult(new ResultMapTooBig(new Vector2D(minx, miny), new Vector2D(maxx, maxy)));
			}
		}
	}
}
