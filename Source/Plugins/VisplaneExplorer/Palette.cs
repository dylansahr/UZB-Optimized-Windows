#region === Copyright (c) 2010 Pascal van der Heiden ===

using System.Drawing;

#endregion

namespace CodeImp.DoomBuilder.Plugins.VisplaneExplorer
{
	internal class Palette
	{
		private readonly int[] colors;

		public int[] Colors { get { return colors; } }

		public Palette(Bitmap bmp)
		{
			colors = new int[bmp.Size.Width];
			for(int x = 0; x < bmp.Size.Width; x++)
				colors[x] = bmp.GetPixel(x, 0).ToArgb();
		}

		public void SetColor(int index, int color)
		{
			colors[index] = color;
		}
	}
}
