#region ================== Namespaces

using CodeImp.DoomBuilder.Map;
using System.Threading;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	[ErrorChecker("Check unused textures", true, 60)]
	public class CheckUnusedTextures : BaseCheckTextures
	{
		#region ================== Constants

		private const int PROGRESS_STEP = 1000;

		#endregion

		#region ================== Constructor / Destructor

		public CheckUnusedTextures() : base()
		{
		}

		#endregion

		#region ================== Methods

		public override void Run()
		{
			int progress = 0;
			int stepprogress = 0;

			BuildTextureUsage(false);

			foreach(Sidedef sd in General.Map.Map.Sidedefs)
			{
				if(sd.LongHighTexture != MapSet.EmptyLongName && !(RequiresUpperTexture(sd, true) || sd.Line.HasSkyTransfer()))
				{
					if(sd.Other == null)
						SubmitResult(new ResultUnusedTexture(sd, SidedefPart.Upper));
					else
					{
						bool unused = true;

						if (sd.Sector.Tags.Count > 0)
						{
							foreach (int tag in sd.Sector.Tags)
							{
								if (sector3dfloors.ContainsKey(tag) && sector3dfloors[tag].HasFlag(Flags3DFloor.UseUpper) && sector3dfloors[tag].HasFlag(Flags3DFloor.RenderInside))
								{
									unused = false;
									break;
								}
							}
						}

						if(sd.Other.Sector.Tags.Count > 0)
						{
							foreach(int tag in sd.Other.Sector.Tags)
							{
								if(sector3dfloors.ContainsKey(tag) && sector3dfloors[tag].HasFlag(Flags3DFloor.UseUpper))
								{
									unused = false;
									break;
								}
							}
						}

						if (unused) SubmitResult(new ResultUnusedTexture(sd, SidedefPart.Upper));
					}
				}

				if(sd.LongMiddleTexture != MapSet.EmptyLongName && IsUnusedMiddleTexture(sd))
					SubmitResult(new ResultUnusedTexture(sd, SidedefPart.Middle));

				if(sd.LongLowTexture != MapSet.EmptyLongName && !(RequiresLowerTexture(sd, true) || sd.Line.HasSkyTransferStaticInit()))
				{
					if(sd.Other == null)
						SubmitResult(new ResultUnusedTexture(sd, SidedefPart.Lower));
					else
					{
						bool unused = true;

						if (sd.Sector.Tags.Count > 0)
						{
							foreach (int tag in sd.Sector.Tags)
							{
								if (sector3dfloors.ContainsKey(tag) && sector3dfloors[tag].HasFlag(Flags3DFloor.UseLower) && sector3dfloors[tag].HasFlag(Flags3DFloor.RenderInside))
								{
									unused = false;
									break;
								}

								if (floorlowertolowest.RequiresTexture(sd, tag))
								{
									unused = false;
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
									unused = false;
									break;
								}

								if (floorraisetonexthigher.RequiresTexture(sd.Other, tag) || floorraisetohighest.RequiresTexture(sd.Other, tag))
								{
									unused = false;
									break;
								}
							}
						}

						if (unused) SubmitResult(new ResultUnusedTexture(sd, SidedefPart.Lower));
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
