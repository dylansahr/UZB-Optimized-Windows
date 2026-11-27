#region === Copyright (c) 2010 Pascal van der Heiden ===

using System.Collections.Generic;
using CodeImp.DoomBuilder.Map;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal class ThingData
	{
		#region ================== Variables
		
		private BaseVisualMode mode;
		
		private Thing thing;
		
		private Dictionary<Sector, bool> updatesectors;
		
		#endregion
		
		#region ================== Properties
		
		public Thing Thing { get { return thing; } }
		public BaseVisualMode Mode { get { return mode; } }
		public Dictionary<Sector, bool> UpdateAlso { get { return updatesectors; } }
		
		#endregion
		
		#region ================== Constructor / Destructor
		
		public ThingData(BaseVisualMode mode, Thing t)
		{
			this.mode = mode;
			this.thing = t;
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
