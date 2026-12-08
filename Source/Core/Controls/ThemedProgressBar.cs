using System;
using System.Drawing;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Windows;

namespace CodeImp.DoomBuilder.Controls
{
	public sealed class ThemedProgressBar : Control
	{
		private int maximum = 100;
		private int value;

		public ThemedProgressBar()
		{
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
				ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Opaque, true);
			SetStyle(ControlStyles.Selectable, false);
			AccessibleRole = AccessibleRole.ProgressBar;
			AccessibleName = "Progress";
			TabStop = false;
		}

		protected override Size DefaultSize => new Size(100, 23);

		public int Maximum
		{
			get => maximum;
			set
			{
				if(value < 0) throw new ArgumentOutOfRangeException(nameof(value));
				if(maximum == value) return;
				maximum = value;
				this.value = Math.Min(this.value, maximum);
				Invalidate();
			}
		}

		public int Value
		{
			get => value;
			set
			{
				if(value < 0 || value > maximum) throw new ArgumentOutOfRangeException(nameof(value));
				if(this.value == value) return;
				this.value = value;
				Invalidate();
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Rectangle bounds = ClientRectangle;
			if(bounds.Width == 0 || bounds.Height == 0) return;
			bool dark = EditorAppearance.IsDark;
			using(var track = new SolidBrush(dark ? EditorAppearance.Field : SystemColors.Control))
			using(var border = new Pen(dark ? EditorAppearance.Border : SystemColors.ControlDark))
			{
				e.Graphics.FillRectangle(track, bounds);
				e.Graphics.DrawRectangle(border, 0, 0, bounds.Width - 1, bounds.Height - 1);
			}
			if(value == 0 || bounds.Width < 3 || bounds.Height < 3) return;
			int width = (int)((long)(bounds.Width - 2) * value / maximum);
			Color fillColor = SystemInformation.HighContrast ? SystemColors.Highlight
				: dark ? Color.FromArgb(43, 124, 62) : Color.FromArgb(22, 133, 53);
			using(var fill = new SolidBrush(fillColor))
				e.Graphics.FillRectangle(fill, 1, 1, width, bounds.Height - 2);
		}
	}
}
