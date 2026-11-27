#region === Copyright (c) 2010 Pascal van der Heiden ===

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal abstract class SectorEffect
	{
		protected readonly SectorData data;
		
		protected SectorEffect(SectorData data)
		{
			this.data = data;
		}

		public abstract void Update();
	}
}
