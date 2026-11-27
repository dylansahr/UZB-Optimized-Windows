using System;

namespace CodeImp.DoomBuilder.Map
{
	[Flags]
	public enum SRB2FofFlags
	{
		Exists = 0x1,
		BlockPlayer = 0x2,
		RenderSides = 0x8,
		RenderPlanes = 0x10,
		Swimmable = 0x20,
		NoShade = 0x40,
		CutExtra = 0x100,
		CutSprites = 0x200,
		BothPlanes = 0x400,
		Extra = 0x800,
		AllSides = 0x8000,
		DoubleShadow = 0x20000,
		GooWater = 0x200000,
		IntangibleFromBelow = 0x2000000,
		IntangibleFromAbove = 0x4000000,
		Ripple = 0x8000000,
		ColormapOnly = 0x10000000,
		Splat = 0x40000000
	}
}
