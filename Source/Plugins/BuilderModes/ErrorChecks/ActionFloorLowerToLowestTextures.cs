
#region ================== Namespaces

using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Map;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	public class ActionFloorLowerToLowestTextures : BaseActionTextures
	{
		#region ================== Methods

		protected override bool InspectsAction(LinedefActionInfo info)
		{
			return info.ErrorCheckerExemptions.FloorLowerToLowest;
		}

		protected override bool HasAdjustedSector(Sidedef side)
		{
			int lowestheight = side.Sector.FloorHeight;

			foreach (Sidedef s in side.Sector.Sidedefs)
			{
				if (s.Other != null && s.Other.Sector != side.Sector && s.Other.Sector.FloorHeight < lowestheight)
				{
					lowestheight = s.Other.Sector.FloorHeight;
				}
			}

			return side.Other.Sector.FloorHeight > lowestheight;
		}

		#endregion
	}
}
