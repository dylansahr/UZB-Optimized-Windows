namespace CodeImp.DoomBuilder.Map
{
	public readonly struct SRB2WallPegging
	{
		public Linedef Line { get; }
		public Linedef FofControl { get; }
		public bool IsAvailable => Line != null && !Line.IsDisposed;

		public SRB2WallPegging(Linedef line, Linedef fofControl)
		{
			Line = line;
			FofControl = fofControl;
		}

		public bool IsUnpegged(bool upper)
		{
			return IsAvailable && (!upper || SRB2FOFOffsets.UsesTransferLine(FofControl))
				&& Line.IsFlagSet(GetFlag(upper));
		}

		public void SetUnpegged(bool upper, bool enabled)
		{
			if(!IsAvailable || (upper && enabled) || IsUnpegged(upper) == enabled) return;
			Line.SetFlag(GetFlag(upper), enabled);
		}

		private static string GetFlag(bool upper)
		{
			return upper ? General.Map.Config.UpperUnpeggedFlag : General.Map.Config.LowerUnpeggedFlag;
		}
	}
}
