#region === Copyright (c) 2010 Pascal van der Heiden ===

using CodeImp.DoomBuilder.Map;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal class EffectBrightnessLevel : SectorEffect
	{
		private readonly Linedef linedef;
		
		private SectorLevel toplevel;
		private SectorLevel bottomlevel;
		
		public EffectBrightnessLevel(SectorData data, Linedef sourcelinedef) : base(data)
		{
			linedef = sourcelinedef;

			if(data.Mode.VisualSectorExists(data.Sector))
			{
				BaseVisualSector vs = (BaseVisualSector)data.Mode.GetVisualSector(data.Sector);
				vs.UpdateSectorGeometry(false);
			}
		}
		
		public override void Update()
		{
			SectorData sd = data.Mode.GetSectorData(linedef.Front.Sector);
			if(!sd.Updated) sd.Update();
			sd.AddUpdateSector(data.Sector, false);

			if(toplevel == null)
			{
				toplevel = new SectorLevel(sd.Ceiling);
				data.AddSectorLevel(toplevel);
			}

			sd.Ceiling.CopyProperties(toplevel);
			toplevel.lighttype = (LightLevelType)General.Clamp(linedef.Args[1], 0, 2);
			toplevel.type = SectorLevelType.Light;

			if(toplevel.lighttype == LightLevelType.TYPE1)
			{
				if(bottomlevel == null)
				{
					bottomlevel = new SectorLevel(data.Ceiling);
					data.AddSectorLevel(bottomlevel);
				}

				data.Ceiling.CopyProperties(bottomlevel);
				bottomlevel.type = SectorLevelType.Light;
				bottomlevel.lighttype = LightLevelType.TYPE1_BOTTOM;
				bottomlevel.plane = sd.Floor.plane.GetInverted();
			}
		}
	}
}
