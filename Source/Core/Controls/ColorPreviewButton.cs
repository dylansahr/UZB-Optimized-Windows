using System;
using System.Drawing;
using System.Windows.Forms;

namespace CodeImp.DoomBuilder.Controls
{
	public sealed class ColorPreviewButton : Button
	{
		public ColorPreviewButton()
		{
			UseVisualStyleBackColor = false;
			FlatStyle = FlatStyle.Flat;
			FlatAppearance.BorderColor = Color.FromArgb(100, 100, 108);
		}

		public Color PreviewColor
		{
			get => BackColor;
			set
			{
				BackColor = Color.FromArgb(value.R, value.G, value.B);
				double luminance = 0.2126 * LinearChannel(value.R)
					+ 0.7152 * LinearChannel(value.G) + 0.0722 * LinearChannel(value.B);
				ForeColor = luminance > 0.179 ? Color.Black : Color.White;
				FlatAppearance.MouseOverBackColor = BackColor;
				FlatAppearance.MouseDownBackColor = BackColor;
			}
		}

		private static double LinearChannel(byte channel)
		{
			double value = channel / 255.0;
			return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
		}
	}
}

