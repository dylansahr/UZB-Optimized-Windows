#region === Copyright (c) 2010 Pascal van der Heiden ===

using System;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal class Effect3DFloor : SectorEffect
	{
		private readonly Linedef linedef;
		
        public PixelColor ColorFloor { get; private set; }
		private SectorLevel floor;
        public PixelColor ColorCeiling { get; private set; }
		private SectorLevel ceiling;
		private bool levelsadded;

		private int alpha;
		
		private bool vavoomtype;

		private bool renderinside;

		private bool sloped3dfloor;

		private bool renderadditive;

		private bool clipsides;

		private bool mergetranslucentsides;

		private bool rendersides;
		private bool renderplanes;
		private bool splat;
		private bool previewinvisible;
		private bool water;
		private bool blocksplayers;
		private bool blocksfromabove;
		private bool blocksfrombelow;

		private bool ignorebottomheight;

		public int Alpha { get { return alpha; } }
		public SectorLevel Floor { get { return floor; } }
		public SectorLevel Ceiling { get { return ceiling; } }
		public Linedef Linedef { get { return linedef; } }
		public Sector TargetSector { get { return data != null ? data.Sector : null; } }
		public bool VavoomType { get { return vavoomtype; } }
		public bool RenderInside { get { return renderinside; } }
		public bool RenderAdditive { get { return renderadditive; } }
		public bool IgnoreBottomHeight { get { return ignorebottomheight; } }
		public bool Sloped3dFloor { get { return sloped3dfloor; } }
		public bool ClipSidedefs { get { return clipsides; } }
		public bool MergeTranslucentSides { get { return mergetranslucentsides; } }
		public bool RenderSides { get { return alpha > 0 && (rendersides || (previewinvisible && !water)); } }
		public bool RenderPlanes { get { return alpha > 0 && (renderplanes || (previewinvisible && !water)); } }
		internal bool UsesInvisiblePreview { get { return previewinvisible; } }
		public bool Splat { get { return splat; } }
		public bool IsWater { get { return water; } }
		public bool BlocksPlayers { get { return blocksplayers; } }
		public bool BlocksFromAbove { get { return blocksfromabove; } }
		public bool BlocksFromBelow { get { return blocksfrombelow; } }

		[Flags]
		public enum Flags
		{
			None = 0,
			DisableLighting = 1,
			RestrictLighting = 2,
			Fog = 4,
			IgnoreBottomHeight = 8,
			UseUpperTexture = 16,
			UseLowerTexture = 32,
			RenderAdditive = 64,
			Fade = 512,
			ResetLighting = 1024,
		}

		[Flags]
		public enum FloorTypes
		{
			VavoomStyle = 0,
			Solid = 1,
			Swimmable = 2,
			NonSolid = 3,
			RenderInside = 4,
			HiTagIsLineID = 8,
			InvertVisibilityRules = 16,
			InvertShootabilityRules = 32
		}
		
		public Effect3DFloor(SectorData data, Linedef sourcelinedef) : base(data)
		{
			linedef = sourcelinedef;
			
			if(data.Mode.VisualSectorExists(data.Sector))
			{
				BaseVisualSector vs = (BaseVisualSector)data.Mode.GetVisualSector(data.Sector);
				vs.UpdateSectorGeometry(true);
			}
		}

		public override void Update()
		{
			SectorData sd = data.Mode.GetSectorData(linedef.Front.Sector);
			if(!sd.Updated) sd.Update();
			sd.AddUpdateSector(data.Sector, true);

			alpha = 255;
			vavoomtype = false;
			renderinside = false;
			renderadditive = false;
			ignorebottomheight = false;
			mergetranslucentsides = false;
			rendersides = true;
			renderplanes = true;
			splat = false;
			water = false;
			blocksplayers = false;
			blocksfromabove = false;
			blocksfrombelow = false;

			int[] arguments = data.Mode.GetFOFRenderArguments(linedef, out bool hideWaterPlanes);
			string actionid = General.Map.Config.LinedefActions[linedef.Action].Id.ToLowerInvariant();
			bool exists = true;
			switch (actionid)
			{
				case "srb2_fofsolid":
					blocksplayers = (arguments[4] & 4) == 0;
					blocksfromabove = blocksplayers && (arguments[4] & 1) == 0;
					blocksfrombelow = blocksplayers && (arguments[4] & 2) == 0;
					mergetranslucentsides = true;
					renderplanes = (arguments[3] & 1) == 0;
					rendersides = (arguments[3] & 2) == 0;
					splat = (arguments[3] & 32) != 0;
					alpha = General.Clamp(arguments[1], 0, 255);
					renderinside = (arguments[3] & 4) == 4;
					renderadditive = arguments[2] == 1;
					break;
				case "srb2_fofwater":
					water = true;
					renderplanes = !hideWaterPlanes;
					rendersides = (arguments[3] & 1) == 0;
					alpha = General.Clamp(arguments[1], 0, 255);
					renderinside = true;
					renderadditive = arguments[2] == 1;
					break;
				case "srb2_fofcrumbling":
					blocksplayers = (arguments[3] & 4) == 0;
					blocksfromabove = blocksplayers && (arguments[3] & 1) == 0;
					blocksfrombelow = blocksplayers && (arguments[3] & 2) == 0;
					mergetranslucentsides = true;
					alpha = General.Clamp(arguments[1], 0, 255);
					renderinside = (arguments[3] & 7) != 0;
					renderadditive = arguments[2] == 1;
					break;
				case "srb2_foflight":
					alpha = 0;
					ignorebottomheight = arguments[1] == 1;
					break;
				case "srb2_fofintangibleinvisible":
				case "srb2_foffog":
					alpha = 0;
					break;
				case "srb2_fofintangible":
					alpha = General.Clamp(arguments[1], 0, 255);
					renderinside = (arguments[3] & 4) != 4;
					renderadditive = arguments[2] == 1;
					break;
				case "srb2_fofbustable":
					blocksplayers = blocksfromabove = blocksfrombelow = true;
					mergetranslucentsides = true;
					alpha = General.Clamp(arguments[1], 0, 255);
					renderadditive = arguments[2] == 1;
					break;
				case "srb2_foflaser":
					blocksplayers = blocksfromabove = blocksfrombelow = true;
					alpha = General.Clamp(arguments[1], 0, 255);
					renderadditive = arguments[2] == 1;
					break;
				case "srb2_fofcustom":
					var fofFlags = (SRB2FofFlags)arguments[3];
					exists = (fofFlags & SRB2FofFlags.Exists) != 0;
					blocksplayers = exists && (fofFlags & SRB2FofFlags.BlockPlayer) != 0;
					blocksfromabove = blocksplayers && (fofFlags & SRB2FofFlags.IntangibleFromAbove) == 0;
					blocksfrombelow = blocksplayers && (fofFlags & SRB2FofFlags.IntangibleFromBelow) == 0;
					rendersides = exists && (fofFlags & SRB2FofFlags.RenderSides) != 0;
					renderplanes = exists && (fofFlags & SRB2FofFlags.RenderPlanes) != 0;
					water = exists && (fofFlags & SRB2FofFlags.Swimmable) != 0;
					mergetranslucentsides = !water && (fofFlags & SRB2FofFlags.CutExtra) != 0;
					splat = (fofFlags & SRB2FofFlags.Splat) != 0;
					alpha = General.Clamp(arguments[1], 0, 255);
					renderinside = (fofFlags & SRB2FofFlags.BothPlanes) != 0;
					renderadditive = arguments[2] == 1;
					break;
				case "sector_set3dfloor":
					vavoomtype = arguments[1] == (int)FloorTypes.VavoomStyle;
					blocksplayers = vavoomtype
						|| (arguments[1] & 3) == (int)FloorTypes.Solid;
					blocksfromabove = blocksfrombelow = blocksplayers;
					mergetranslucentsides = vavoomtype || (arguments[1] & 3) == (int)FloorTypes.Solid;
					if (!vavoomtype)
					{
						renderadditive = (arguments[2] & (int)Flags.RenderAdditive) == (int)Flags.RenderAdditive;
						renderinside = ((((arguments[1] & (int)FloorTypes.Swimmable) == (int)FloorTypes.Swimmable) && (arguments[1] & (int)FloorTypes.NonSolid) != (int)FloorTypes.NonSolid))
									  || ((arguments[1] & (int)FloorTypes.RenderInside) == (int)FloorTypes.RenderInside);
						ignorebottomheight = ((arguments[2] & (int)Flags.IgnoreBottomHeight) == (int)Flags.IgnoreBottomHeight);
				
						alpha = General.Clamp(arguments[3], 0, 255);
					}
					break;
				case "srb2_fofsolidopaque":
					blocksplayers = blocksfromabove = blocksfrombelow = true;
					mergetranslucentsides = true;
					break;
			}

			bool invisiblemarioblock = actionid == "srb2_fofsolidopaque"
				&& linedef.Action == 250 && arguments[1] == 2;
			if(invisiblemarioblock) alpha = 0;
			previewinvisible = exists && alpha == 0
				&& actionid.StartsWith("srb2_fof", StringComparison.Ordinal);
			if(previewinvisible && General.Settings.ShowSRB2InvisibleFOFPreviews)
				alpha = linedef.GetSRB2InvisibleFOFPreviewAlpha();

			if(floor == null)
			{
				floor = new SectorLevel(sd.Floor);
				ceiling = new SectorLevel(sd.Ceiling);
			}

			bool needlevels = alpha > 0 || (actionid != "srb2_foffog" && actionid != "srb2_fofintangibleinvisible");
			if(needlevels != levelsadded)
			{
				if(needlevels)
				{
					data.AddSectorLevel(floor);
					data.AddSectorLevel(ceiling);
				}
				else
				{
					data.LightLevels.Remove(floor);
					data.LightLevels.Remove(ceiling);
				}
				levelsadded = needlevels;
			}

			if (!vavoomtype)
			{
				sd.Ceiling.CopyProperties(floor);
				sd.Floor.CopyProperties(ceiling);
				floor.type = SectorLevelType.Floor;
				floor.plane = sd.Ceiling.plane.GetInverted();
				ceiling.type = SectorLevelType.Ceiling;
				ceiling.plane = (ignorebottomheight ? sd.Ceiling.plane : sd.Floor.plane.GetInverted());

				if (sd.CeilingGlow == null || !sd.CeilingGlow.Fullbright) floor.color = 0;
			}
			else
			{
				floor.type = SectorLevelType.Ceiling;
				floor.plane = sd.Ceiling.plane;
				ceiling.type = SectorLevelType.Floor;
				ceiling.plane = sd.Floor.plane;

				if (sd.FloorGlow == null || !sd.FloorGlow.Fullbright) ceiling.color = 0;
			}

			clipsides = !splat && !previewinvisible && (renderplanes || rendersides)
				&& !renderinside && !renderadditive && alpha > 254 && !ignorebottomheight;

			floor.alpha = alpha;
			ceiling.alpha = alpha;

			floor.extrafloor = this;
			ceiling.extrafloor = this;
			floor.splitsides = !clipsides;
			ceiling.splitsides = (!clipsides && !ignorebottomheight);

			sloped3dfloor = false;

			bool disablelighting = false;
			bool restrictlighting = false;
			floor.resetlighting = false;

			switch (actionid)
			{
				case "srb2_fofsolid":
					disablelighting = (arguments[3] & 16) == 16;
					break;
				case "srb2_fofwater":
					restrictlighting = (arguments[3] & 2) == 2;
					break;
				case "srb2_fofcrumbling":
					disablelighting = (arguments[4] & 1) == 1;
					break;
				case "srb2_foflight":
					restrictlighting = arguments[1] == 0;
					break;
				case "srb2_foffog":
				case "srb2_fofintangibleinvisible":
				case "srb2_foflaser":
					disablelighting = true;
					break;
				case "srb2_fofintangible":
					disablelighting = (arguments[3] & 16) == 16;
					break;
				case "srb2_fofcustom":
					disablelighting = ((SRB2FofFlags)arguments[3] & SRB2FofFlags.NoShade) != 0;
					restrictlighting = ((SRB2FofFlags)arguments[3] & SRB2FofFlags.DoubleShadow) != 0;
					break;
				case "sector_set3dfloor":
					if (!vavoomtype)
					{
						disablelighting = ((arguments[2] & (int)Flags.DisableLighting) == (int)Flags.DisableLighting);
						restrictlighting = ((arguments[2] & (int)Flags.RestrictLighting) == (int)Flags.RestrictLighting);
						floor.resetlighting = ((arguments[2] & (int)Flags.ResetLighting) == (int)Flags.ResetLighting);
					}
					sloped3dfloor = ((alpha < 255 || renderadditive) &&
									 (Angle2D.RadToDeg(ceiling.plane.Normal.GetAngleZ()) != 270 ||
									  Angle2D.RadToDeg(floor.plane.Normal.GetAngleZ()) != 90));
					break;
			}

			if (disablelighting || restrictlighting)
			{
				floor.restrictlighting = restrictlighting;
				floor.disablelighting = disablelighting;

				if (disablelighting)
				{
					floor.color = 0;
					floor.brightnessbelow = -1;
					floor.colorbelow = PixelColor.FromInt(0);
				}

				ceiling.disablelighting = disablelighting;
				ceiling.restrictlighting = restrictlighting;

				ceiling.color = 0;
				ceiling.brightnessbelow = -1;
				ceiling.colorbelow = PixelColor.FromInt(0);
			}

			if (vavoomtype)
			{
				ColorFloor = sd.ColorCeiling;
				ColorCeiling = sd.ColorFloor;
			}
			else
			{
				ColorFloor = sd.ColorFloor;
				ColorCeiling = sd.ColorCeiling;
			}
		}
	}
}
