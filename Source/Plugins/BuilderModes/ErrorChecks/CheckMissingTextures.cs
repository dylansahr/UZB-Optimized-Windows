
#region ================== Copyright (c) 2007 Pascal vd Heiden

/*
 * Copyright (c) 2007 Pascal vd Heiden, www.codeimp.com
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
using System.Threading;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	[ErrorChecker("Check missing textures", true, 80)]
	public class CheckMissingTextures : BaseCheckTextures
	{
		#region ================== Constants

		private const int PROGRESS_STEP = 1000;

		#endregion

		#region ================== Constructor / Destructor

		public CheckMissingTextures() : base()
		{
		}

		#endregion

		#region ================== Methods

		public override void Run()
		{
			int progress = 0;
			int stepprogress = 0;

			BuildTextureUsage(true);

			foreach(Sidedef sd in General.Map.Map.Sidedefs)
			{
				if (sd.LongHighTexture == MapSet.EmptyLongName) {
					if (RequiresUpperTexture(sd, false) || sd.Line.HasSkyTransfer())
					{
						SubmitResult(new ResultMissingTexture(sd, SidedefPart.Upper));
					}
					else if (sd.Other != null)
					{
						if (sd.Sector.Tags.Count > 0)
						{
							foreach (int tag in sd.Sector.Tags)
							{
								if (sector3dfloors.ContainsKey(tag) && sector3dfloors[tag].HasFlag(Flags3DFloor.UseUpper) && sector3dfloors[tag].HasFlag(Flags3DFloor.RenderInside))
								{
									SubmitResult(new ResultMissingTexture(sd, SidedefPart.Upper));
									break;
								}
							}
						}

						if (sd.Other.Sector.Tags.Count > 0)
						{
							foreach (int tag in sd.Other.Sector.Tags)
							{
								if (sector3dfloors.ContainsKey(tag) && sector3dfloors[tag].HasFlag(Flags3DFloor.UseUpper))
								{
									SubmitResult(new ResultMissingTexture(sd, SidedefPart.Upper));
									break;
								}
							}
						}
					}
				}

				if(sd.MiddleTexture == "-" && RequiresMiddleTexture(sd))
				{
					SubmitResult(new ResultMissingTexture(sd, SidedefPart.Middle));
				}

				if(sd.LongLowTexture == MapSet.EmptyLongName)
				{
					if (RequiresLowerTexture(sd, false))
					{
						SubmitResult(new ResultMissingTexture(sd, SidedefPart.Lower));
					}
					else if (sd.Other != null)
					{
						if (sd.Sector.Tags.Count > 0)
						{
							foreach (int tag in sd.Sector.Tags)
							{
								if (sector3dfloors.ContainsKey(tag) && sector3dfloors[tag].HasFlag(Flags3DFloor.UseLower) && sector3dfloors[tag].HasFlag(Flags3DFloor.RenderInside))
								{
									SubmitResult(new ResultMissingTexture(sd, SidedefPart.Lower));
									break;
								}

								if (floorlowertolowest.RequiresTexture(sd, tag))
								{
									SubmitResult(new ResultMissingTexture(sd, SidedefPart.Lower));
									break;
								}
							}
						}

						if (sd.Other.Sector.Tags.Count > 0)
						{
							foreach (int tag in sd.Other.Sector.Tags)
							{
								if (sector3dfloors.ContainsKey(tag) && sector3dfloors[tag].HasFlag(Flags3DFloor.UseLower))
								{
									SubmitResult(new ResultMissingTexture(sd, SidedefPart.Lower));
									break;
								}

								if (floorraisetonexthigher.RequiresTexture(sd.Other, tag) || floorraisetohighest.RequiresTexture(sd.Other, tag))
								{
									SubmitResult(new ResultMissingTexture(sd, SidedefPart.Lower));
									break;
								}
							}
						}
					}
				}

				if((progress & 255) == 0 && YieldForCancellation()) return;

				if((++progress / PROGRESS_STEP) > stepprogress)
				{
					stepprogress = (progress / PROGRESS_STEP);
					AddProgress(1);
				}
			}
		}

		#endregion
	}
}
