using System;
using System.Drawing;

namespace CodeImp.DoomBuilder.ColorPicker
{
	public static class ColorHandler 
	{
		public struct RGB 
		{
			public int Red;
			public int Green;
			public int Blue;

			public RGB(int R, int G, int B) 
			{
				Red = R;
				Green = G;
				Blue = B;
			}
		}

		public struct HSV 
		{
			public int Hue;
			public int Saturation;
			public int value;

			public HSV(int H, int S, int V) 
			{
				Hue = H;
				Saturation = S;
				value = V;
			}

			public override string ToString() 
			{
				return String.Format("({0}, {1}, {2})", Hue, Saturation, value);
			}
		}

		public static RGB HSVtoRGB(int H, int S, int V) 
		{
			return HSVtoRGB(new HSV(H, S, V));
		}

		public static Color HSVtoColor(HSV hsv) 
		{
			RGB RGB = HSVtoRGB(hsv);
			return Color.FromArgb(RGB.Red, RGB.Green, RGB.Blue);
		}

		public static Color HSVtoColor(int H, int S, int V) 
		{
			return HSVtoColor(new HSV(H, S, V));
		}

		public static Color RGBtoColor(RGB rgb) 
		{
			return Color.FromArgb(rgb.Red, rgb.Green, rgb.Blue);
		}

		public static RGB HSVtoRGB(HSV HSV) 
		{


			float r = 0;
			float g = 0;
			float b = 0;

			float h = ((float)HSV.Hue / 255 * 360) % 360;
			float s = (float)HSV.Saturation / 255;
			float v = (float)HSV.value / 255;

			if(s == 0) 
			{
				r = v;
				g = v;
				b = v;
			} 
			else 
			{
				float sectorPos = h / 60;
				int sectorNumber = (int)(Math.Floor(sectorPos));

				float fractionalSector = sectorPos - sectorNumber;

				float p = v * (1 - s);
				float q = v * (1 - (s * fractionalSector));
				float t = v * (1 - (s * (1 - fractionalSector)));

				switch(sectorNumber) 
				{
					case 0:
						r = v;
						g = t;
						b = p;
						break;

					case 1:
						r = q;
						g = v;
						b = p;
						break;

					case 2:
						r = p;
						g = v;
						b = t;
						break;

					case 3:
						r = p;
						g = q;
						b = v;
						break;

					case 4:
						r = t;
						g = p;
						b = v;
						break;

					case 5:
						r = v;
						g = p;
						b = q;
						break;
				}
			}
			return new RGB((int)(r * 255), (int)(g * 255), (int)(b * 255));
		}

		public static HSV RGBtoHSV(RGB RGB) 
		{

			float r = (float)RGB.Red / 255;
			float g = (float)RGB.Green / 255;
			float b = (float)RGB.Blue / 255;

			float h, s, v;

			float min = Math.Min(Math.Min(r, g), b);
			float max = Math.Max(Math.Max(r, g), b);
			v = max;
			float delta = max - min;
			if(max == 0 || delta == 0) 
			{
				s = 0;
				h = 0;
			} 
			else 
			{
				s = delta / max;
				if(r == max) 
				{
					h = (g - b) / delta;
				} 
				else if(g == max) 
				{
					h = 2 + (b - r) / delta;
				} 
				else 
				{
					h = 4 + (r - g) / delta;
				}

			}
			h *= 60;
			if(h < 0) h += 360;

			return new HSV((int)(h / 360 * 255), (int)(s * 255), (int)(v * 255));
		}
	}
}
