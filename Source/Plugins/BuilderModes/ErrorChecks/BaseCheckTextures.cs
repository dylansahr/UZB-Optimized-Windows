#region ================== Copyright (c) 2007 Pascal vd Heiden

/*
 * Copyright (c) 2007 Pascal vd Heiden, www.codeimp.com
 * Copyright (c) 2019 Boris Iwanski
 * This program is released under GNU General Public License
 * 
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 * 
 */

#endregion

#region ================== Namespaces

using CodeImp.DoomBuilder.Map;
using System.Collections.Generic;
using System;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	public abstract class BaseCheckTextures : ErrorChecker
	{
		#region ================== Constants

		private const int PROGRESS_STEP = 1000;

		#endregion

		#region ================== Variables

		private SRB2TextureUsage srb2textures;
		protected Dictionary<int, Flags3DFloor> sector3dfloors;
		protected ActionFloorLowerToLowestTextures floorlowertolowest;
		protected ActionFloorRaiseToNextHigherTextures floorraisetonexthigher;
		protected ActionFloorRaiseToHighestTextures floorraisetohighest;

		#endregion

		#region ================== Constructor / Destructor

		public BaseCheckTextures()
		{
			SetTotalProgress(General.Map.Map.Sidedefs.Count / PROGRESS_STEP);

			sector3dfloors = new Dictionary<int, Flags3DFloor>();
			floorlowertolowest = new ActionFloorLowerToLowestTextures();
			floorraisetonexthigher = new ActionFloorRaiseToNextHigherTextures();
			floorraisetohighest = new ActionFloorRaiseToHighestTextures();
		}

		#endregion

		#region ================== Enum

		[Flags]
		protected enum Flags3DFloor
		{
			UseUpper = 1,
			UseLower = 2,
			RenderInside = 4
		}

		#endregion

		#region ================== Methods

		protected void BuildTextureUsage(bool checkMissing)
		{
			if(string.Equals(General.Map.Config.EngineName, "srb2", StringComparison.OrdinalIgnoreCase))
				srb2textures = new SRB2TextureUsage(General.Map.Map, checkMissing);
			else
				Build3DFloorCache();
		}

		protected bool RequiresUpperTexture(Sidedef side, bool preserve)
		{
			return srb2textures != null ? srb2textures.RequiresWallTexture(side, false, preserve) : side.HighRequired(preserve);
		}

		protected bool RequiresLowerTexture(Sidedef side, bool preserve)
		{
			return srb2textures != null ? srb2textures.RequiresWallTexture(side, true, preserve) : side.LowRequired(preserve);
		}

		protected bool RequiresMiddleTexture(Sidedef side)
		{
			return side.MiddleRequiredForWarning() || (srb2textures != null && srb2textures.MissingFOFMiddle(side));
		}

		protected bool IsUnusedMiddleTexture(Sidedef side)
		{
			return srb2textures != null && srb2textures.IsUnusedMiddleTexture(side);
		}

		protected void Build3DFloorCache()
		{
			if (General.Map.Config.GetLinedefActionInfo(160).Id != "Sector_Set3dFloor")
			{
				return;
			}

			foreach (Linedef ld in General.Map.Map.Linedefs)
			{
				if (ld.Action >= 100 && ld.Action < 300)
				{
					if ((ld.Args[1] & 4) == 4)
					{
						if (!sector3dfloors.ContainsKey(ld.Args[0]))
							sector3dfloors.Add(ld.Args[0], Flags3DFloor.RenderInside);
					}

					if ((ld.Args[2] & 16) == 16)
					{
						if (!sector3dfloors.ContainsKey(ld.Args[0]))
							sector3dfloors.Add(ld.Args[0], Flags3DFloor.UseUpper);
						else
							sector3dfloors[ld.Args[0]] |= Flags3DFloor.UseUpper;
					}

					if ((ld.Args[2] & 32) == 32)
					{
						if (!sector3dfloors.ContainsKey(ld.Args[0]))
							sector3dfloors.Add(ld.Args[0], Flags3DFloor.UseLower);
						else
							sector3dfloors[ld.Args[0]] |= Flags3DFloor.UseLower;
					}
				}
			}
		}

		#endregion
	}
}
