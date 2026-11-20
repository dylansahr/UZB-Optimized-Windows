using System;
using CodeImp.DoomBuilder.Geometry;

namespace CodeImp.DoomBuilder.Map
{
	// Shared control offsets and the game's original Transfer Line lookup.
	public static class SRB2FOFOffsets
	{
		private static Sidedef Owner(Sidedef visible, Linedef control, Sector target)
		{
			if(visible == null || visible.IsDisposed || control == null) return null;
			if(target != null)
				return visible.Sector == target ? visible : visible.Other != null && visible.Other.Sector == target ? visible.Other : null;
			// Exterior-facing visual walls read the FOFs in the opposite sector.
			if(visible.Other != null && visible.Other.Sector.Tags.Contains(control.Args[0])) return visible.Other;
			return visible.Sector.Tags.Contains(control.Args[0]) ? visible : null;
		}

		public static Sidedef Source(Sidedef visible, Linedef control, Sector target = null)
		{
			if(control == null || control.IsDisposed || control.Front == null) return null;
			if(!control.IsFlagSet("transfer") && !control.IsFlagSet("32768")) return control.Front;
			Sidedef owner = Owner(visible, control, target);
			if(owner == null || control.Map == null) return control.Front;
			int firsttarget = int.MaxValue, firstsource = int.MaxValue, count = 0;
			foreach(Sidedef side in owner.Sector.Sidedefs) firsttarget = Math.Min(firsttarget, side.Line.Index);
			foreach(Sidedef side in control.Front.Sector.Sidedefs)
			{
				firstsource = Math.Min(firstsource, side.Line.Index);
				count++;
			}
			// SRB2 indexes the global linedef array, not the sector's boundary list.
			int index = firstsource + Math.Min(owner.Line.Index - firsttarget, count);
			if(index < 0 || index >= control.Map.Linedefs.Count) return control.Front;
			Linedef source = control.Map.GetLinedefByIndex(index);
			return source == null ? control.Front : source.Front ?? control.Front;
		}

		public static Vector2D Get(Sidedef visible, Linedef control, Sector target = null)
		{
			Sidedef source = Source(visible, control, target);
			if(source == null || visible == null) return new Vector2D();
			double x = visible.OffsetX + visible.Fields.GetValue("offsetx_mid", 0.0)
				+ source.Fields.GetValue("offsetx_mid", 0.0);
			double y = source.OffsetY + source.Fields.GetValue("offsety_mid", 0.0);
			return new Vector2D(x, y);
		}
	}
}
