using System.Collections.Generic;
using CodeImp.DoomBuilder.Map;

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal class VertexData
	{
		#region ================== Variables

		private BaseVisualMode mode;

		private Vertex vertex;

		private Dictionary<Sector, bool> updatesectors;

		#endregion

		#region ================== Properties

		public Vertex Vertex { get { return vertex; } }
		public BaseVisualMode Mode { get { return mode; } }
		public Dictionary<Sector, bool> UpdateAlso { get { return updatesectors; } }
		
		#endregion
		
		#region ================== Constructor / Destructor
		
		public VertexData(BaseVisualMode mode, Vertex v)
		{
			this.mode = mode;
			this.vertex = v;
			this.updatesectors = new Dictionary<Sector, bool>(2);
		}
		
		#endregion
		
		#region ================== Public Methods
		
		public void AddUpdateSector(Sector s, bool includeneighbours)
		{
			bool previous;
			updatesectors[s] = includeneighbours || (updatesectors.TryGetValue(s, out previous) && previous);
		}
		
		#endregion
	}
}
