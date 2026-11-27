#region === Copyright (c) 2010 Pascal van der Heiden ===

using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal class SectorLevel
	{
		public SectorLevelType type;

		public LightLevelType lighttype = LightLevelType.UNKNOWN;  

		public Sector sector;
		
		public Plane plane;
		
		public int alpha;
		
		public int color;
		
		public int brightnessbelow;
		public PixelColor colorbelow;
		public PixelColor d64color;
		public bool disablelighting;
		public bool restrictlighting;
		public bool resetlighting;
		public bool affectedbyglow;
		public Effect3DFloor extrafloor;
		public bool splitsides;
		
		public SectorLevel(Sector s, SectorLevelType type)
		{
			this.type = type;
			this.sector = s;
			this.alpha = 255;
			this.splitsides = true;
		}
		
		public SectorLevel(SectorLevel source)
		{
			source.CopyProperties(this);
		}

		public void CopyProperties(SectorLevel target)
		{
			target.sector = this.sector;
			target.type = this.type;
			target.lighttype = this.lighttype;
			target.plane = this.plane;
			target.alpha = this.alpha;
			target.color = this.color;
			target.brightnessbelow = this.brightnessbelow;
			target.colorbelow = this.colorbelow;
			target.d64color = this.d64color;
			target.affectedbyglow = this.affectedbyglow;
			target.disablelighting = this.disablelighting;
			target.restrictlighting = this.restrictlighting;
			target.resetlighting = this.resetlighting;
			target.splitsides = this.splitsides;
		}

		public bool LightPropertiesMatch(SectorLevel other)
		{
			return (this.type == other.type && this.lighttype == other.lighttype && this.alpha == other.alpha && this.splitsides == other.splitsides
				&& this.color == other.color && this.brightnessbelow == other.brightnessbelow && this.colorbelow.ToInt() == other.colorbelow.ToInt()
				&& this.disablelighting == other.disablelighting && this.restrictlighting == other.restrictlighting 
				&& this.resetlighting == other.resetlighting);
		}

#if DEBUG
		public override string ToString()
		{
			switch(type)
			{
				case SectorLevelType.Ceiling: return (extrafloor != null ? "ExtraCeiling" : "Ceiling");
				case SectorLevelType.Floor: return (extrafloor != null ? "ExtraFloor" : "Floor");
				case SectorLevelType.Glow: return "Glow Level";
				case SectorLevelType.Light: return "Light Level (" + GetLightType() + ")";
				default: return "Unknown Level Type!!!";
			}
		}

		private string GetLightType()
		{
			switch(lighttype)
			{
				case LightLevelType.TYPE0: return "Type 0";
				case LightLevelType.TYPE1: return "Type 1";
				case LightLevelType.TYPE1_BOTTOM: return "Type 1 (bottom)";
				case LightLevelType.TYPE2: return "Type 2";
				default: return "Unknown";
			}
		}
#endif
	}
}
