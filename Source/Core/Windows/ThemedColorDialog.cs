using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Controls;

namespace CodeImp.DoomBuilder.Windows
{
	internal sealed class ThemedColorDialog : ThemedForm
	{
		private const int HslRange = 240;
		private static readonly int[] basicColors =
		{
			0xFF8080, 0xFFFF80, 0x80FF80, 0x00FF80, 0x80FFFF, 0x0080FF, 0xFF80C0, 0xFF80FF,
			0xFF0000, 0xFFFF00, 0x80FF00, 0x00FF40, 0x00FFFF, 0x0080C0, 0x8080C0, 0xFF00FF,
			0x804040, 0xFF8040, 0x00FF00, 0x008080, 0x004080, 0x8080FF, 0x800040, 0xFF0080,
			0x800000, 0xFF8000, 0x008000, 0x008040, 0x0000FF, 0x0000A0, 0x800080, 0x8000FF,
			0x400000, 0x804000, 0x004000, 0x004040, 0x000080, 0x000040, 0x400040, 0x400080,
			0x000000, 0x808000, 0x808040, 0x808080, 0x408080, 0xC0C0C0, 0x400040, 0xFFFFFF
		};

		private readonly NumericUpDown red, green, blue, hue, saturation, lightness;
		private readonly ColorSpectrum spectrum;
		private readonly ColorSwatch preview;
		private readonly ColorPreviewButton[] customSwatches = new ColorPreviewButton[16];
		private readonly int[] customColors = new int[16];
		private int customSlot;
		private bool updating;
		private Color selectedColor;

		internal static DialogResult Show(ColorDialog dialog, IWin32Window owner)
		{
			if(!EditorAppearance.IsDark) return dialog.ShowDialog(owner);

			using(var themed = new ThemedColorDialog(dialog.Color, dialog.CustomColors))
			{
				DialogResult result = themed.ShowDialog(owner);
				if(result == DialogResult.OK)
				{
					dialog.Color = themed.selectedColor;
					dialog.CustomColors = themed.customColors;
				}
				return result;
			}
		}

		private ThemedColorDialog(Color initialColor, int[] initialCustomColors)
		{
			Text = "Color";
			Name = nameof(ThemedColorDialog);
			FormBorderStyle = FormBorderStyle.FixedDialog;
			StartPosition = FormStartPosition.CenterParent;
			ShowInTaskbar = false;
			ShowIcon = false;
			MaximizeBox = false;
			MinimizeBox = false;
			AutoScaleDimensions = new SizeF(96, 96);
			AutoScaleMode = AutoScaleMode.Dpi;
			ClientSize = new Size(528, 342);

			AddLabel("Basic colors", 16, 15);
			for(int i = 0; i < basicColors.Length; i++)
			{
				Color color = Color.FromArgb(unchecked((int)0xff000000) | basicColors[i]);
				var button = AddSwatch(color, i, 38, 10 + i, "Basic color");
				button.Click += (sender, args) => SetRgb(color);
			}

			AddLabel("Custom colors", 16, 182);
			for(int i = 0; i < customColors.Length; i++)
			{
				int slot = i;
				customColors[slot] = slot < initialCustomColors.Length
					? initialCustomColors[slot] & 0xffffff : 0xffffff;
				var swatch = AddSwatch(ColorTranslator.FromWin32(customColors[slot]), slot, 204, 10 + basicColors.Length + slot, "Custom color");
				customSwatches[slot] = swatch;
				swatch.Click += (sender, args) =>
				{
					customSlot = slot;
					SetRgb(swatch.PreviewColor);
				};
			}

			var add = new Button { Text = "Add to Custom Colors", Location = new Point(16, 259), Size = new Size(156, 25), TabIndex = 7 };
			add.Click += (sender, args) =>
			{
				customColors[customSlot] = ColorTranslator.ToWin32(selectedColor);
				customSwatches[customSlot].PreviewColor = selectedColor;
				customSlot = (customSlot + 1) % customColors.Length;
			};
			Controls.Add(add);

			spectrum = new ColorSpectrum { Location = new Point(272, 15), Size = new Size(240, 166) };
			spectrum.ColorPicked += SetHsl;
			Controls.Add(spectrum);
			preview = new ColorSwatch
			{
				AccessibleName = "Current color", BorderStyle = BorderStyle.FixedSingle,
				Location = new Point(272, 191), Size = new Size(240, 21)
			};
			Controls.Add(preview);

			red = AddChannel("Red", 272, 316, 220, 255, 1, RgbChanged);
			green = AddChannel("Green", 272, 316, 245, 255, 2, RgbChanged);
			blue = AddChannel("Blue", 272, 316, 270, 255, 3, RgbChanged);
			hue = AddChannel("Hue", 392, 456, 220, HslRange - 1, 4, HslChanged);
			saturation = AddChannel("Saturation", 392, 456, 245, HslRange, 5, HslChanged);
			lightness = AddChannel("Lightness", 392, 456, 270, HslRange, 6, HslChanged);

			var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(350, 303), Size = new Size(77, 26), TabIndex = 8 };
			var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(435, 303), Size = new Size(77, 26), TabIndex = 9 };
			Controls.Add(ok);
			Controls.Add(cancel);
			AcceptButton = ok;
			CancelButton = cancel;
			ActiveControl = red;

			SetRgb(initialColor);
		}

		private ColorPreviewButton AddSwatch(Color color, int index, int top, int tabIndex, string label)
		{
			var button = new ColorPreviewButton
			{
				PreviewColor = color, AccessibleName = label + " " + (index + 1),
				Location = new Point(16 + (index % 8) * 30, top + (index / 8) * 22),
				Size = new Size(26, 18), TabIndex = tabIndex
			};
			Controls.Add(button);
			return button;
		}

		private void AddLabel(string text, int x, int y)
		{
			Controls.Add(new Label { Text = text, BackColor = Color.Transparent, AutoSize = true, Location = new Point(x, y) });
		}

		private NumericUpDown AddChannel(string name, int labelX, int fieldX, int y, int maximum, int tabIndex, EventHandler onChange)
		{
			AddLabel(name, labelX, y + 3);
			var field = new NumericUpDown
			{
				AccessibleName = name, Location = new Point(fieldX, y), Size = new Size(56, 22),
				Maximum = maximum, TabIndex = tabIndex
			};
			field.ValueChanged += onChange;
			Controls.Add(field);
			return field;
		}

		private void RgbChanged(object sender, EventArgs args)
		{
			if(!updating) SetRgb(Color.FromArgb((int)red.Value, (int)green.Value, (int)blue.Value));
		}

		private void HslChanged(object sender, EventArgs args)
		{
			if(!updating) SetHsl((int)hue.Value, (int)saturation.Value, (int)lightness.Value);
		}

		private void SetRgb(Color color)
		{
			int h = (int)Math.Round(color.GetHue() * HslRange / 360) % HslRange;
			int s = (int)Math.Round(color.GetSaturation() * HslRange);
			int l = (int)Math.Round(color.GetBrightness() * HslRange);
			UpdateColor(Color.FromArgb(color.R, color.G, color.B), h, s, l);
		}

		private void SetHsl(int h, int s, int l)
		{
			UpdateColor(FromHsl(h / (double)HslRange, s / (double)HslRange, l / (double)HslRange), h, s, l);
		}

		private void UpdateColor(Color color, int h, int s, int l)
		{
			updating = true;
			selectedColor = color;
			red.Value = color.R;
			green.Value = color.G;
			blue.Value = color.B;
			hue.Value = h;
			saturation.Value = s;
			lightness.Value = l;
			preview.BackColor = color;
			spectrum.SetPosition(h, s, l);
			updating = false;
		}

		private static Color FromHsl(double hue, double saturation, double lightness)
		{
			double chroma = (1 - Math.Abs(2 * lightness - 1)) * saturation;
			int Channel(double offset)
			{
				double distance = (offset + hue * 12) % 12;
				double ratio = Math.Max(-1, Math.Min(1, Math.Min(distance - 3, 9 - distance)));
				return (int)Math.Round((lightness - ratio * chroma / 2) * 255);
			}
			return Color.FromArgb(Channel(0), Channel(8), Channel(4));
		}

		private sealed class ColorSpectrum : Control
		{
			private static readonly ColorBlend hues = new ColorBlend(7)
			{
				Colors = new[] { Color.Red, Color.Yellow, Color.Lime, Color.Cyan, Color.Blue, Color.Magenta, Color.Red },
				Positions = new[] { 0f, 1f / 6, 2f / 6, 0.5f, 4f / 6, 5f / 6, 1f }
			};
			private int hue, saturation, lightness;
			private bool draggingLightness;

			internal event Action<int, int, int> ColorPicked;
			private Rectangle Plane => new Rectangle(0, 0, Width - 27, Height);
			private Rectangle LightnessBar => new Rectangle(Width - 18, 0, 18, Height);

			internal ColorSpectrum()
			{
				DoubleBuffered = true;
				ResizeRedraw = true;
				Cursor = Cursors.Cross;
				TabStop = false;
			}

			internal void SetPosition(int h, int s, int l)
			{
				hue = h;
				saturation = s;
				lightness = l;
				Invalidate();
			}

			protected override void OnPaint(PaintEventArgs e)
			{
				base.OnPaint(e);
				Rectangle plane = Plane;
				Rectangle bar = LightnessBar;
				if(plane.Width < 2 || plane.Height < 2) return;

				using(var rainbow = new LinearGradientBrush(plane, Color.Red, Color.Red, LinearGradientMode.Horizontal))
				using(var gray = new LinearGradientBrush(plane, Color.FromArgb(0, 128, 128, 128), Color.Gray, LinearGradientMode.Vertical))
				using(var shading = new LinearGradientBrush(bar, Color.White, Color.Black, LinearGradientMode.Vertical))
				{
					rainbow.InterpolationColors = hues;
					shading.InterpolationColors = new ColorBlend(3)
					{
						Colors = new[] { Color.White, FromHsl(hue / (double)HslRange, saturation / (double)HslRange, 0.5), Color.Black },
						Positions = new[] { 0f, 0.5f, 1f }
					};
					e.Graphics.FillRectangle(rainbow, plane);
					e.Graphics.FillRectangle(gray, plane);
					e.Graphics.FillRectangle(shading, bar);
				}

				int x = hue * (plane.Width - 1) / (HslRange - 1);
				int y = (HslRange - saturation) * (plane.Height - 1) / HslRange;
				int l = (HslRange - lightness) * (bar.Height - 1) / HslRange;
				e.Graphics.DrawEllipse(Pens.Black, x - 4, y - 4, 8, 8);
				e.Graphics.DrawEllipse(Pens.White, x - 3, y - 3, 6, 6);
				e.Graphics.DrawLine(Pens.Black, bar.Left, l, bar.Right - 1, l);
				e.Graphics.DrawLine(Pens.White, bar.Left, l == 0 ? 1 : l - 1, bar.Right - 1, l == 0 ? 1 : l - 1);
			}

			protected override void OnMouseDown(MouseEventArgs e)
			{
				base.OnMouseDown(e);
				if(e.Button != MouseButtons.Left) return;
				draggingLightness = LightnessBar.Contains(e.Location);
				PickColor(e.Location);
			}

			protected override void OnMouseMove(MouseEventArgs e)
			{
				base.OnMouseMove(e);
				if(Capture && e.Button == MouseButtons.Left) PickColor(e.Location);
			}

			private void PickColor(Point point)
			{
				Rectangle plane = Plane;
				int height = Math.Max(1, plane.Height - 1);
				int amount = HslRange - General.Clamp(point.Y, 0, height) * HslRange / height;
				if(draggingLightness)
				{
					ColorPicked?.Invoke(hue, saturation, amount);
				}
				else
				{
					int width = Math.Max(1, plane.Width - 1);
					int h = General.Clamp(point.X, 0, width) * (HslRange - 1) / width;
					ColorPicked?.Invoke(h, amount, lightness);
				}
			}
		}
	}
}

