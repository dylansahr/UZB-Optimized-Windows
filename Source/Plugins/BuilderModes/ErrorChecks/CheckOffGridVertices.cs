using CodeImp.DoomBuilder.Map;

namespace CodeImp.DoomBuilder.BuilderModes
{
    [ErrorChecker("Check off-grid vertices", true, 50)]
    public class CheckOffGridVertices : ErrorChecker
    {
        private const int PROGRESS_STEP = 1000;

        public CheckOffGridVertices()
        {
            SetTotalProgress(General.Map.Map.Vertices.Count / PROGRESS_STEP);
        }

        public override void Run()
        {
            int progress = 0;
            int stepprogress = 0;

            foreach (Vertex v in General.Map.Map.Vertices)
            {
                if (v.Position.x != (int)v.Position.x || v.Position.y != (int)v.Position.y)
                {
                    SubmitResult(new ResultOffGridVertex(v));
                }

                if(YieldForCancellation()) return;

                if ((++progress / PROGRESS_STEP) > stepprogress)
                {
                    stepprogress = (progress / PROGRESS_STEP);
                    AddProgress(1);
                }
            }
        }
    }
}
