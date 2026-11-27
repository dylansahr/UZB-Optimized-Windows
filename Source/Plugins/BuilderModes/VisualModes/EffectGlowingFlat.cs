using CodeImp.DoomBuilder.GZBuilder.Data;
using CodeImp.DoomBuilder.Rendering;

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal class EffectGlowingFlat
	{
		private readonly SectorData data;

		private SectorLevel ceillevel;
		private SectorLevel floorlevel;
		
		public EffectGlowingFlat(SectorData sourcedata)
		{
			data = sourcedata;
		}

		public void Update()
		{
			data.CeilingGlow = GetGlowData(false);
			if(data.CeilingGlow != null)
			{
				if(ceillevel == null)
				{
					ceillevel = new SectorLevel(data.Ceiling) { type = SectorLevelType.Glow, disablelighting = true };
					data.AddSectorLevel(ceillevel);
				}

				ceillevel.brightnessbelow = -1;
				ceillevel.color = 0;
				ceillevel.plane = data.Ceiling.plane;
				ceillevel.plane.Offset -= data.CeilingGlow.Height;
				data.CeilingGlowPlane = ceillevel.plane;
			}

			data.FloorGlow = GetGlowData(true);
			if(data.FloorGlow != null)
			{
				if(floorlevel == null)
				{
					floorlevel = new SectorLevel(data.Floor) { type = SectorLevelType.Glow, disablelighting = true };
					data.AddSectorLevel(floorlevel);
				}

				floorlevel.plane = data.Floor.plane.GetInverted();
				floorlevel.plane.Offset += data.FloorGlow.Height;

				if(floorlevel.plane.Offset < data.Ceiling.plane.Offset)
				{
					floorlevel.brightnessbelow = -1;
					floorlevel.color = 0;
					floorlevel.colorbelow = new PixelColor(0, 0, 0, 0);
				}
				else
				{
					floorlevel.brightnessbelow = data.Ceiling.brightnessbelow;
					floorlevel.color = data.Ceiling.color;
					floorlevel.colorbelow = data.Ceiling.colorbelow;
				}

				data.FloorGlowPlane = floorlevel.plane;
			}
		}

		private GlowingFlatData GetGlowData(bool floor)
		{
			if(General.Map.UDMF)
			{
				int glowcolor = data.Sector.Fields.GetValue((floor ? "floorglowcolor" : "ceilingglowcolor"), 0);

				if(glowcolor == -1) return null;

				if(glowcolor > 0)
				{
					double glowheight = data.Sector.Fields.GetValue((floor ? "floorglowheight" : "ceilingglowheight"), 0.0);
					if(glowheight > 0f)
					{
						PixelColor c = PixelColor.FromInt(glowcolor);
						return new GlowingFlatData
						{
							Color = c,
							Height = glowheight,
							Brightness = (c.r + c.g + c.b) / 3,
						};
					}
				}
			}

			long texture = (floor ? data.Sector.LongFloorTexture : data.Sector.LongCeilTexture);
			return (General.Map.Data.GlowingFlats.ContainsKey(texture) ? General.Map.Data.GlowingFlats[texture] : null);
		}
	}
}
