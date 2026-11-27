#region === Copyright (c) 2010 Pascal van der Heiden ===

using CodeImp.DoomBuilder.Geometry;

#endregion

namespace CodeImp.DoomBuilder.Plugins.NodesViewer
{
	public struct Split
	{
		public Vector2D pos;
		public Vector2D delta;

		public Split(Vector2D pos, Vector2D delta)
		{
			this.pos = pos;
			this.delta = delta;
		}
	}
}
