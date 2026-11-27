
#region ================== Namespaces

using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Map;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
    public class ActionFloorRaiseToHighestTextures : BaseActionTextures
    {
        #region ================== Methods

        protected override bool InspectsAction(LinedefActionInfo info)
        {
            return info.ErrorCheckerExemptions.FloorRaiseToHighest;
        }

        protected override bool HasAdjustedSector(Sidedef side)
        {
            int highestheight = side.Sector.FloorHeight;

            foreach (Sidedef s in side.Sector.Sidedefs)
            {
                if (s.Other != null && s.Other.Sector != side.Sector && s.Other.Sector.FloorHeight > highestheight)
                {
                    highestheight = s.Other.Sector.FloorHeight;
                }
            }

            return side.Other.Sector.FloorHeight < highestheight;
        }

        #endregion
    }
}
