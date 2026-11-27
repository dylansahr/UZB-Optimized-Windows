#region === Copyright (c) 2010 Pascal van der Heiden ===

using System;
using System.Collections.Generic;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal class SectorLevelComparer : IComparer<SectorLevel>
	{
		public Vector2D center;
		
		public SectorLevelComparer(Sector s)
		{
			this.center = new Vector2D(s.BBox.Left + s.BBox.Width / 2, s.BBox.Top + s.BBox.Height / 2);
		}

		public int Compare(SectorLevel x, SectorLevel y)
		{
			if(x == y) return 0;

			double diff = Math.Round(x.plane.GetZ(center) - y.plane.GetZ(center), 3);
			if(diff == 0)
			{
				bool xislight = (x.type == SectorLevelType.Light || x.type == SectorLevelType.Glow);
				bool yislight = (y.type == SectorLevelType.Light || y.type == SectorLevelType.Glow);

				if(!xislight && ! yislight && x.lighttype == LightLevelType.UNKNOWN && y.lighttype == LightLevelType.UNKNOWN)
				{
					if(x.extrafloor != null && y.extrafloor != null)
					{
						if(x.type == SectorLevelType.Floor) return (y.type == SectorLevelType.Ceiling ? 1 : 0);
						return (y.type == SectorLevelType.Floor ? -1 : 0);
					}

					if(x.extrafloor == null && y.extrafloor == null)
					{
						if(x.type == SectorLevelType.Floor) return (y.type == SectorLevelType.Ceiling ? -1 : 0);
						return (y.type == SectorLevelType.Floor ? 1 : 0);
					}

					return ((x.extrafloor != null && x.disablelighting) || (y.extrafloor != null && !y.disablelighting) ? -1 : 1);
				}
				
				if(!xislight) return (yislight ? -1 : 0);
				if(!yislight) return 1;

				if(x.lighttype == y.lighttype) return 0;
				if(x.lighttype == LightLevelType.TYPE1_BOTTOM) return 1;
				return -1;
			}

			return Math.Sign(diff);
		}
	}
}
