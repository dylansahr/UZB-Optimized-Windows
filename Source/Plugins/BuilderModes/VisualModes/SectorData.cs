#region === Copyright (c) 2010 Pascal van der Heiden ===

using System;
using System.Collections.Generic;
using CodeImp.DoomBuilder.GZBuilder.Data;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal class SectorData
	{
		#region ================== Variables
		
		private readonly BaseVisualMode mode;
		
		private readonly Sector sector;
		
		private bool updated;
		
		private bool isupdating;
		
		private readonly List<SectorLevel> lightlevels;
		
		private readonly List<SectorEffect> alleffects;
		private readonly List<Effect3DFloor> extrafloors;
		private readonly EffectGlowingFlat glowingflateffect;

		internal GlowingFlatData CeilingGlow;
		internal GlowingFlatData FloorGlow;
		internal Plane FloorGlowPlane;
		internal Plane CeilingGlowPlane;

        internal PixelColor ColorCeiling;
        internal PixelColor ColorFloor;
        internal PixelColor ColorWallBottom;
        internal PixelColor ColorWallTop;
        internal PixelColor ColorSprites;
		
		private readonly Dictionary<Sector, bool> updatesectors;
		private HashSet<Sector> foftexturetargets;
		
		private readonly SectorLevel floor;
		private readonly SectorLevel floorbase;
		private readonly SectorLevel ceiling;
		private readonly SectorLevel ceilingbase;
		
		private bool floorchanged;
		private bool ceilingchanged;

		private bool lightfloorabsolute;
		private bool lightceilingabsolute;
		private int lightfloor;
		private int lightceiling;

		#endregion
		
		#region ================== Properties
		
		public Sector Sector { get { return sector; } }
		public bool Updated { get { return updated; } }
		public bool FloorChanged { get { return floorchanged; } set { floorchanged |= value; } }
		public bool CeilingChanged { get { return ceilingchanged; } set { ceilingchanged |= value; } }
		public List<SectorLevel> LightLevels { get { return lightlevels; } }
		public List<Effect3DFloor> ExtraFloors { get { return extrafloors; } }
		public List<SectorEffect> Effects { get { return alleffects; } }
		public SectorLevel Floor { get { return floor; } }
		public SectorLevel Ceiling { get { return ceiling; } }
		public BaseVisualMode Mode { get { return mode; } }
		public Dictionary<Sector, bool> UpdateAlso { get { return updatesectors; } }
		internal IEnumerable<Sector> FofTextureTargets { get { return foftexturetargets; } }
		
		#endregion
		
		#region ================== Constructor / Destructor
		
		public SectorData(BaseVisualMode mode, Sector s)
		{
			this.mode = mode;
			this.sector = s;
			this.updated = false;
			this.floorchanged = false;
			this.ceilingchanged = false;
			this.lightlevels = new List<SectorLevel>(2);
			this.extrafloors = new List<Effect3DFloor>(1);
			this.alleffects = new List<SectorEffect>(1);
			this.updatesectors = new Dictionary<Sector, bool>(2);
			this.floor = new SectorLevel(sector, SectorLevelType.Floor);
			this.floorbase = new SectorLevel(sector, SectorLevelType.Floor);
			this.ceiling = new SectorLevel(sector, SectorLevelType.Ceiling);
			this.ceilingbase = new SectorLevel(sector, SectorLevelType.Ceiling);
			this.glowingflateffect = new EffectGlowingFlat(this);
			
			lightlevels.Add(floor);
			lightlevels.Add(ceiling);

            BasicSetup();
		}
		
		#endregion
		
		#region ================== Public Methods
		
		public void AddEffect3DFloor(Linedef sourcelinedef)
		{
			Effect3DFloor e = new Effect3DFloor(this, sourcelinedef);
			extrafloors.Add(e);
			AddEffect(e);
			SectorData source = mode.GetSectorData(sourcelinedef.Front.Sector);
			if(source.foftexturetargets == null) source.foftexturetargets = new HashSet<Sector>();
			source.foftexturetargets.Add(Sector);

			foreach(Sidedef sd in this.Sector.Sidedefs)
			{
				if(sd.Other != null && sd.Other.Sector != null)
					AddUpdateSector(sd.Other.Sector, false);
			}
		}
		
		public void AddEffectBrightnessLevel(Linedef sourcelinedef)
		{
			EffectBrightnessLevel e = new EffectBrightnessLevel(this, sourcelinedef);
			AddEffect(e);
		}

		public void AddEffectTransferFloorBrightness(Linedef sourcelinedef) 
		{
			EffectTransferFloorBrightness e = new EffectTransferFloorBrightness(this, sourcelinedef);
			AddEffect(e);
		}

		public void AddEffectTransferCeilingBrightness(Linedef sourcelinedef) 
		{
			EffectTransferCeilingBrightness e = new EffectTransferCeilingBrightness(this, sourcelinedef);
			AddEffect(e);
		}

		public void AddEffectLineSlope(Linedef sourcelinedef)
		{
			EffectLineSlope e = new EffectLineSlope(this, sourcelinedef);
			AddEffect(e);
		}

		public void AddEffectPlaneClopySlope(Linedef sourcelinedef, bool front) 
		{
			EffectPlaneCopySlope e = new EffectPlaneCopySlope(this, sourcelinedef, front);
			AddEffect(e);
		}

		public void AddEffectSRB2CopySlope(Sector floorsource, Sector ceilingsource)
		{
			AddEffect(new EffectPlaneCopySlope(this, floorsource, ceilingsource));
		}

		public void AddEffectThingVertexSlope(List<Thing> sourcethings, bool slopefloor)
		{
			EffectThingVertexSlope e = new EffectThingVertexSlope(this, sourcethings, slopefloor);
			AddEffect(e);
		}

		public void AddEffectSRB2ThingVertexSlope(List<Thing> sourcethings, bool slopefloor)
		{
			EffectSRB2ThingVertexSlope e = new EffectSRB2ThingVertexSlope(this, sourcethings, slopefloor);
			AddEffect(e);
		}

		public void AddEffectVertexOffset() 
		{
			EffectUDMFVertexOffset e = new EffectUDMFVertexOffset(this);
			AddEffect(e);
		}

		private void AddEffect(SectorEffect effect)
		{
			alleffects.Add(effect);
			updated = false;
		}
		
		public void AddUpdateSector(Sector s, bool includeneighbours)
		{
			bool previous;
			updatesectors[s] = includeneighbours || (updatesectors.TryGetValue(s, out previous) && previous);
		}
		
		public void AddSectorLevel(SectorLevel level)
		{
			lightlevels.Insert(lightlevels.Count - 1, level);
		}
		

		public void Reset(bool resetneighbours)
		{
			if(isupdating) return;
			isupdating = true;

			updated = false;
			mode.UpdateVisualThingsInSector(sector, false);

			if(mode.VisualSectorExists(sector))
			{
				BaseVisualSector vs = (BaseVisualSector)mode.GetVisualSector(sector);
				vs.Changed = true;
			}

			if(resetneighbours)
			{
				foreach(KeyValuePair<Sector, bool> s in updatesectors)
				{
					SectorData sd = mode.GetSectorDataEx(s.Key);
					if(sd != null) sd.Reset(s.Value);
				}
			}

			isupdating = false;
		}

		private void BasicSetup()
		{
			if(sector.FloorSlope.GetLengthSq() > 0 && !double.IsNaN(sector.FloorSlopeOffset / sector.FloorSlope.z)) 
			{
				floor.plane = new Plane(sector.FloorSlope, sector.FloorSlopeOffset);
			} 
			else 
			{
				floor.plane = new Plane(new Vector3D(0, 0, 1), -sector.FloorHeight);
			}

			if(sector.CeilSlope.GetLengthSq() > 0 && !double.IsNaN(sector.CeilSlopeOffset / sector.CeilSlope.z)) 
			{
				ceiling.plane = new Plane(sector.CeilSlope, sector.CeilSlopeOffset);
			} 
			else 
			{
				ceiling.plane = new Plane(new Vector3D(0, 0, -1), sector.CeilHeight);
			}
			
			int color = sector.Fields.GetValue("lightcolor", -1);
			lightfloor = sector.Fields.GetValue("lightfloor", 0);
			lightfloorabsolute = sector.Fields.GetValue("lightfloorabsolute", false);
			lightceiling = sector.Fields.GetValue("lightceiling", 0);
			lightceilingabsolute = sector.Fields.GetValue("lightceilingabsolute", false);
            if (!lightfloorabsolute) lightfloor = sector.Brightness + lightfloor;
            if (!lightceilingabsolute) lightceiling = sector.Brightness + lightceiling;

            ColorCeiling = PixelColor.FromInt(sector.Fields.GetValue("color_ceiling", PixelColor.INT_WHITE));
            ColorFloor = PixelColor.FromInt(sector.Fields.GetValue("color_floor", PixelColor.INT_WHITE));
            ColorSprites = PixelColor.FromInt(sector.Fields.GetValue("color_sprites", PixelColor.INT_WHITE));
            ColorWallTop = PixelColor.FromInt(sector.Fields.GetValue("color_walltop", PixelColor.INT_WHITE));
            ColorWallBottom = PixelColor.FromInt(sector.Fields.GetValue("color_wallbottom", PixelColor.INT_WHITE));

            PixelColor floorbrightness = PixelColor.FromInt(mode.CalculateBrightness(lightfloor));
            PixelColor ceilingbrightness = PixelColor.FromInt(mode.CalculateBrightness(lightceiling));
            PixelColor lightcolor = PixelColor.FromInt(color);
            PixelColor floorcolor = PixelColor.Modulate(ColorFloor, PixelColor.Modulate(lightcolor, floorbrightness));
            PixelColor ceilingcolor = PixelColor.Modulate(ColorCeiling, PixelColor.Modulate(lightcolor, ceilingbrightness));
            floor.color = floorcolor.WithAlpha(255).ToInt();
            floor.brightnessbelow = sector.Brightness;
            floor.colorbelow = lightcolor.WithAlpha(255);
			floor.d64color = ColorFloor;
            ceiling.color = ceilingcolor.WithAlpha(255).ToInt();
            ceiling.brightnessbelow = sector.Brightness;
            ceiling.colorbelow = lightcolor.WithAlpha(255);
			ceiling.d64color = ColorCeiling;

            floor.CopyProperties(floorbase);
			ceiling.CopyProperties(ceilingbase);

			ceilingbase.brightnessbelow = sector.Brightness;
			ceilingbase.color = PixelColor.FromInt(mode.CalculateBrightness(sector.Brightness)).WithAlpha(255).ToInt();

			glowingflateffect.Update();
        }

		public void UpdateForced() 
		{
			updated = false;
			Update();
		}

		public void Update()
		{
			if(isupdating || updated) return;
			isupdating = true;
			
			BasicSetup();

			for(int phase = 0; phase < 3; phase++)
				foreach(SectorEffect e in alleffects)
					if(GetEffectPhase(e) == phase) e.Update();
			
			if(lightlevels.Count > 2)
			{
				SectorLevelComparer comparer = new SectorLevelComparer(sector);
				lightlevels.Sort(0, lightlevels.Count, comparer);

				SectorLevel stored = ceilingbase;

				if(lightlevels[lightlevels.Count - 1].disablelighting)
				{
					lightlevels[lightlevels.Count - 1].colorbelow = stored.colorbelow;
					lightlevels[lightlevels.Count - 1].brightnessbelow = stored.brightnessbelow;
					lightlevels[lightlevels.Count - 1].color = GetLevelColor(stored, lightlevels[lightlevels.Count - 1]);
				}

				for(int i = lightlevels.Count - 2; i >= 0; i--)
				{
					SectorLevel l = lightlevels[i];
					SectorLevel pl = lightlevels[i + 1];

					if(pl.type == SectorLevelType.Glow && lightlevels.Count > i + 2) pl = lightlevels[i + 2];

					if(l.lighttype == LightLevelType.TYPE1)
					{
						stored = pl;
					}
					else if(l.disablelighting)
					{
						l.colorbelow = stored.colorbelow;
						l.brightnessbelow = stored.brightnessbelow;
						l.color = GetLevelColor(stored, l);
					}
					else if(l.restrictlighting)
					{
						if(!pl.restrictlighting && pl != ceiling) stored = pl;
						l.color = GetLevelColor(stored, l);

						if(l.type == SectorLevelType.Ceiling)
						{
							if(pl.restrictlighting && pl.type == SectorLevelType.Floor && pl.sector.Index != l.sector.Index)
							{
								l.colorbelow = pl.colorbelow;
								l.brightnessbelow = pl.brightnessbelow;
								l.color = GetLevelColor(pl, l);

								if(i + 2 < lightlevels.Count) pl.color = GetLevelColor(lightlevels[i + 2], pl);
							}
							else
							{
								l.colorbelow = stored.colorbelow;
								l.brightnessbelow = stored.brightnessbelow;
							}
						}
					}
					else if(l.lighttype == LightLevelType.TYPE1_BOTTOM)
					{
						if(pl.type == SectorLevelType.Light && pl.lighttype != LightLevelType.TYPE1)
						{
							l.brightnessbelow = pl.brightnessbelow;
							l.colorbelow = pl.colorbelow;
						}
						else if(stored.type == SectorLevelType.Light)
						{
							l.brightnessbelow = stored.brightnessbelow;
							l.colorbelow = stored.colorbelow;
						}
					}
					else if(l.lighttype == LightLevelType.UNKNOWN)
					{
						SectorLevel src = (pl.disablelighting || (pl.restrictlighting && pl.type == SectorLevelType.Ceiling) ? stored : pl);

						if((src == ceilingbase && l == ceiling)
							|| (src == ceiling && l == floor && src.LightPropertiesMatch(ceilingbase)))
							continue;
						
						if(src.colorbelow.a > 0 && src.brightnessbelow != -1)
						{
							if(!l.affectedbyglow) l.color = GetLevelColor(src, l);

							if(!(l.extrafloor != null && l.type == SectorLevelType.Floor))
							{
								l.brightnessbelow = src.brightnessbelow;
								l.colorbelow = src.colorbelow;
							}
						}

						if(l.extrafloor != null && l.type == SectorLevelType.Ceiling && !l.restrictlighting && !l.disablelighting) stored = l;
					}

					if(l.resetlighting) stored = ceilingbase;
				}
			}

			if(CeilingGlow != null && CeilingGlow.Fullbright)
			{
				ceiling.color = PixelColor.INT_WHITE;
			}

			if(FloorGlow != null)
			{
				if(FloorGlow.Fullbright) floor.color = PixelColor.INT_WHITE;

				floor.brightnessbelow = (FloorGlow.Fullbright ? 255 : Math.Max(128, floor.brightnessbelow));
				
				if(floor.colorbelow.ToInt() == 0)
				{
					byte bb = (byte)floor.brightnessbelow;
					floor.colorbelow = new PixelColor(255, bb, bb, bb);
				}
			}

			floor.affectedbyglow = (FloorGlow != null);
			ceiling.affectedbyglow = (CeilingGlow != null);

			floorchanged = false;
			ceilingchanged = false;
			updated = true;
			isupdating = false;
		}

		private static int GetEffectPhase(SectorEffect effect)
		{
			if(effect is EffectPlaneCopySlope) return 1;
			if(effect is EffectLineSlope || effect is EffectThingVertexSlope
				|| effect is EffectSRB2ThingVertexSlope || effect is EffectUDMFVertexOffset) return 0;
			return 2;
		}

		public SectorLevel GetLevelAbove(Vector3D pos)
		{
			SectorLevel found = null;
			double dist = double.MaxValue;
			
			foreach(SectorLevel l in lightlevels)
			{
				double d = l.plane.GetZ(pos) - pos.z;
				if((d > 0.0f) && (d < dist))
				{
					dist = d;
					found = l;
				}
			}
			
			return found;
		}

		public SectorLevel GetLevelAboveOrAt(Vector3D pos)
		{
			SectorLevel found = null;
			double dist = double.MaxValue;

			foreach(SectorLevel l in lightlevels) 
			{
				double d = l.plane.GetZ(pos) - pos.z;
				if((d >= 0.0f) && (d < dist)) 
				{
					dist = d;
					found = l;
				}
			}

			return found;
		}

		public SectorLevel GetCeilingAbove(Vector3D pos)
		{
			SectorLevel found = null;
			double dist = double.MaxValue;

			foreach(SectorLevel l in lightlevels)
			{
				if(l.type == SectorLevelType.Ceiling)
				{
					double d = l.plane.GetZ(pos) - pos.z;
					if((d > 0.0f) && (d < dist))
					{
						dist = d;
						found = l;
					}
				}
			}

			return found;
		}

		public SectorLevel GetLevelBelow(Vector3D pos)
		{
			SectorLevel found = null;
			double dist = double.MaxValue;

			foreach(SectorLevel l in lightlevels)
			{
				double d = pos.z - l.plane.GetZ(pos);
				if((d > 0.0f) && (d < dist))
				{
					dist = d;
					found = l;
				}
			}

			return found;
		}

		public SectorLevel GetFloorBelow(Vector3D pos)
		{
			SectorLevel found = null;
			double dist = double.MaxValue;

			foreach(SectorLevel l in lightlevels)
			{
				if(l.type == SectorLevelType.Floor)
				{
					double d = pos.z - l.plane.GetZ(pos);
					if((d > 0.0f) && (d < dist))
					{
						dist = d;
						found = l;
					}
				}
			}

			return found;
		}

		private int GetLevelColor(SectorLevel src, SectorLevel target)
		{
			PixelColor brightness;
			if(lightfloorabsolute && target == floor)
				brightness = PixelColor.FromInt(mode.CalculateBrightness(lightfloor));
			else if(lightceilingabsolute && target == ceiling)
				brightness = PixelColor.FromInt(mode.CalculateBrightness(lightceiling));
			else
				brightness = PixelColor.FromInt(mode.CalculateBrightness(src.brightnessbelow));

			PixelColor color = PixelColor.Modulate(target.d64color, PixelColor.Modulate(src.colorbelow, brightness));
			return color.WithAlpha(255).ToInt();
		}
		
		#endregion
	}
}
