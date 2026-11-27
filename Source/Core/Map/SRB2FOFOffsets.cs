using System;
using CodeImp.DoomBuilder.Geometry;

namespace CodeImp.DoomBuilder.Map
{
	public static class SRB2FOFOffsets
	{
		private static Sidedef Owner(Sidedef visible, Linedef control, Sector target)
		{
			if(visible == null || visible.IsDisposed || control == null) return null;
			if(target != null)
				return visible.Sector == target ? visible : visible.Other != null && visible.Other.Sector == target ? visible.Other : null;
			if(visible.Other != null && visible.Other.Sector.Tags.Contains(control.Args[0])) return visible.Other;
			return visible.Sector.Tags.Contains(control.Args[0]) ? visible : null;
		}

		public static bool UsesTransferLine(Linedef control)
		{
			return control != null && (control.IsFlagSet("transfer") || control.IsFlagSet("32768"));
		}

		public static Sidedef Source(Sidedef visible, Linedef control, Sector target = null)
		{
			if(control == null || control.IsDisposed || control.Front == null) return null;
			return UsesTransferLine(control)
				? FindTransferSide(visible, control, target) ?? control.Front
				: control.Front;
		}

		public static Sidedef EditableTransferSide(Sidedef visible, Linedef control, Sector target)
		{
			if(!UsesTransferLine(control) || control.IsDisposed || control.Front == null) return null;
			Sidedef source = FindTransferSide(visible, control, target);
			return source != null && !source.IsDisposed && source.Sector == control.Front.Sector ? source : null;
		}

		private static Sidedef FindTransferSide(Sidedef visible, Linedef control, Sector target)
		{
			Sidedef owner = Owner(visible, control, target);
			Sector model = control.Front.Sector;
			if(owner?.Sector == null || model == null || model.IsDisposed || control.Map == null) return null;
			int count = GetControlLineCount(model, out int firstsource);
			if(count == 0) return null;

			long index = (long)firstsource + Math.Min(owner.Line.Index - FirstLineIndex(owner.Sector), count);
			if(index < 0 || index >= control.Map.Linedefs.Count) return null;
			return control.Map.GetLinedefByIndex((int)index)?.Front;
		}

		private static int FirstLineIndex(Sector sector)
		{
			int first = int.MaxValue;
			foreach(Sidedef side in sector.Sidedefs) first = Math.Min(first, side.Line.Index);
			return first;
		}

		private static int GetControlLineCount(Sector model, out int first)
		{
			first = int.MaxValue;
			int count = 0;
			foreach(Sidedef side in model.Sidedefs)
			{
				first = Math.Min(first, side.Line.Index);
				if(side.IsFront || side.Other == null || side.Other.Sector != model) count++;
			}
			return count;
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
