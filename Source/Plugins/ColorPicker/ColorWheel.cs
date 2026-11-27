using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace CodeImp.DoomBuilder.ColorPicker 
{
	public sealed class ColorWheel : IDisposable 
	{

		private Graphics g;
		private Region colorRegion;
		private Region brightnessRegion;
		private Bitmap colorImage;

		public delegate void ColorChangedEventHandler(object sender, ColorChangedEventArgs e);
		public ColorChangedEventHandler ColorChanged;

		private enum MouseState 
		{
			MouseUp,
			ClickOnColor,
			DragInColor,
			ClickOnBrightness,
			DragInBrightness,
			ClickOutsideRegion,
			DragOutsideRegion,
		}
		private MouseState currentState = MouseState.MouseUp;

		private const float DEGREES_PER_RADIAN = 180.0f / (float)Math.PI;

		private const int COLOR_COUNT = 6 * 256;

		private Point centerPoint;
		private int radius;

		private Rectangle colorRectangle;
		private Rectangle brightnessRectangle;
		private int brightnessX;
		private float brightnessScaling;

		private Color selectedColor = Color.White;
		private Color fullColor;

		private ColorHandler.RGB RGB;
		private ColorHandler.HSV HSV;

		private Point colorPoint;
		private Point brightnessPoint;

		private int brightness;
		private int brightnessMin;
		private int brightnessMax;

		public Color Color { get { return selectedColor; } }

		public ColorWheel(Rectangle colorRectangle, Rectangle brightnessRectangle) 
		{


			using(GraphicsPath path = new GraphicsPath()) 
			{
				this.colorRectangle = colorRectangle;
				this.brightnessRectangle = brightnessRectangle;

				this.radius = Math.Min(colorRectangle.Width, colorRectangle.Height) / 2;
				this.centerPoint = colorRectangle.Location;
				this.centerPoint.Offset(radius, radius);

				this.colorPoint = this.centerPoint;

				path.AddEllipse(colorRectangle);
				colorRegion = new Region(path);

				this.brightnessMin = this.brightnessRectangle.Top;
				this.brightnessMax = this.brightnessRectangle.Bottom;


				path.AddRectangle(new Rectangle(brightnessRectangle.Left, brightnessRectangle.Top - 10, brightnessRectangle.Width + 10, brightnessRectangle.Height + 20));
				brightnessRegion = new Region(path);

				brightnessX = brightnessRectangle.Left + brightnessRectangle.Width;
				brightnessScaling = 255.0f / (brightnessMax - brightnessMin);

				brightnessPoint = new Point(brightnessX, brightnessMax);

				CreateGradient();
			}
		}

		private void OnColorChanged(ColorHandler.RGB RGB, ColorHandler.HSV HSV) 
		{
			ColorChangedEventArgs e = new ColorChangedEventArgs(RGB, HSV);
			ColorChanged(this, e);
		}

		void IDisposable.Dispose() 
		{
			if(colorImage != null) colorImage.Dispose();
			if(colorRegion != null) colorRegion.Dispose();
			if(brightnessRegion != null) brightnessRegion.Dispose();
			if(g != null) g.Dispose();
		}

		public void SetMouseUp() 
		{
			currentState = MouseState.MouseUp;
		}

		public void Draw(Graphics g, ColorHandler.RGB RGB) 
		{
			this.g = g;
			this.HSV = ColorHandler.RGBtoHSV(RGB);
			CalcCoordsAndUpdate(this.HSV);
			UpdateDisplay();
		}

		public void Draw(Graphics g, Point mousePoint) 
		{

			Point newColorPoint = colorPoint;
			Point newBrightnessPoint = brightnessPoint;

			this.g = g;

			if(currentState == MouseState.MouseUp) 
			{
				if(!mousePoint.IsEmpty) 
				{
					if(colorRegion.IsVisible(mousePoint)) 
					{
						currentState = MouseState.ClickOnColor;
					} 
					else if(brightnessRegion.IsVisible(mousePoint)) 
					{
						currentState = MouseState.ClickOnBrightness;
					} 
					else 
					{
						currentState = MouseState.ClickOutsideRegion;
					}
				}
			}

			switch(currentState) 
			{
				case MouseState.ClickOnBrightness:
				case MouseState.DragInBrightness:
					Point newPoint = mousePoint;
					if(newPoint.Y < brightnessMin) 
					{
						newPoint.Y = brightnessMin;
					} 
					else if(newPoint.Y > brightnessMax) 
					{
						newPoint.Y = brightnessMax;
					}
					newBrightnessPoint = new Point(brightnessX, newPoint.Y);
					brightness = (int)((brightnessMax - newPoint.Y) * brightnessScaling);
					HSV.value = brightness;
					RGB = ColorHandler.HSVtoRGB(HSV);
					break;

				case MouseState.ClickOnColor:
				case MouseState.DragInColor:
					newColorPoint = mousePoint;

					Point delta = new Point(mousePoint.X - centerPoint.X, mousePoint.Y - centerPoint.Y);
					int degrees = CalcDegrees(delta);

					float distance = (float)Math.Sqrt(delta.X * delta.X + delta.Y * delta.Y) / radius;

					if(currentState == MouseState.DragInColor) 
					{
						if(distance > 1) 
						{
							distance = 1;
							newColorPoint = GetPoint(degrees, radius, centerPoint);
						}
					}

					HSV.Hue = degrees * 255 / 360;
					HSV.Saturation = (int)(distance * 255);
					HSV.value = brightness;
					RGB = ColorHandler.HSVtoRGB(HSV);
					fullColor = ColorHandler.HSVtoColor(HSV.Hue, HSV.Saturation, 255);
					break;
			}
			selectedColor = ColorHandler.HSVtoColor(HSV);

			OnColorChanged(RGB, HSV);

			switch(currentState) 
			{
				case MouseState.ClickOnBrightness:
					currentState = MouseState.DragInBrightness;
					break;
				case MouseState.ClickOnColor:
					currentState = MouseState.DragInColor;
					break;
				case MouseState.ClickOutsideRegion:
					currentState = MouseState.DragOutsideRegion;
					break;
			}

			colorPoint = newColorPoint;
			brightnessPoint = newBrightnessPoint;

			UpdateDisplay();
		}

		private Point CalcBrightnessPoint(int brightness) 
		{
			return new Point(brightnessX, (int)(brightnessMax - brightness / brightnessScaling));
		}

		private void UpdateDisplay() 
		{
			CreateGradient();

			g.DrawImage(colorImage, colorRectangle);

			DrawLinearGradient(fullColor);
			DrawColorPointer(colorPoint);
			DrawBrightnessPointer(brightnessPoint);
		}

		private void CalcCoordsAndUpdate(ColorHandler.HSV HSV) 
		{

			colorPoint = GetPoint((float)HSV.Hue / 255 * 360,
				(float)HSV.Saturation / 255 * radius, centerPoint);

			brightnessPoint = CalcBrightnessPoint(HSV.value);

			brightness = HSV.value;
			selectedColor = ColorHandler.HSVtoColor(HSV);
			RGB = ColorHandler.HSVtoRGB(HSV);

			fullColor = ColorHandler.HSVtoColor(HSV.Hue, HSV.Saturation, 255);
		}

		private void DrawLinearGradient(Color TopColor) 
		{
			using(LinearGradientBrush lgb = new LinearGradientBrush(brightnessRectangle, TopColor,
							 Color.Black, LinearGradientMode.Vertical)) 
			{
				g.FillRectangle(lgb, brightnessRectangle);
			}
		}

		private static int CalcDegrees(Point pt) 
		{
			int degrees;

			if(pt.X == 0) 
			{
				degrees = pt.Y > 0 ? 270 : 90;
			} 
			else 
			{
				degrees = (int)(-Math.Atan((float)pt.Y / pt.X) * DEGREES_PER_RADIAN);

				if(pt.X < 0) degrees += 180;

				degrees = (degrees + 360) % 360;
			}
			return degrees;
		}

		private void CreateGradient() 
		{
			using(PathGradientBrush pgb = new PathGradientBrush(GetPoints(radius, new Point(radius, radius)))) 
			{
				pgb.CenterColor = Color.White;
				pgb.CenterPoint = new PointF(radius, radius);
				pgb.SurroundColors = GetColors();

				colorImage = new Bitmap(colorRectangle.Width, colorRectangle.Height, PixelFormat.Format32bppArgb);

				using(Graphics newGraphics = Graphics.FromImage(colorImage)) 
				{
					newGraphics.FillEllipse(pgb, 0, 0, colorRectangle.Width, colorRectangle.Height);
				}
			}
		}

		private Color[] GetColors() 
		{
			Color[] Colors = new Color[COLOR_COUNT];

			for(int i = 0; i < COLOR_COUNT; i++)
				Colors[i] = ColorHandler.HSVtoColor((int)((float)(i * 255) / COLOR_COUNT), 255, HSV.value);
			return Colors;
		}

		private static Point[] GetPoints(float radius, Point centerPoint) 
		{
			Point[] Points = new Point[COLOR_COUNT];

			for(int i = 0; i < COLOR_COUNT; i++)
				Points[i] = GetPoint((float)(i * 360) / COLOR_COUNT, radius, centerPoint);
			return Points;
		}

		private static Point GetPoint(float degrees, float radius, Point centerPoint) 
		{
			float radians = degrees / DEGREES_PER_RADIAN;

			return new Point((int)(centerPoint.X + Math.Floor(radius * Math.Cos(radians))),
				(int)(centerPoint.Y - Math.Floor(radius * Math.Sin(radians))));
		}

		private void DrawColorPointer(Point pt) 
		{
			const int SIZE = 3;
			g.DrawRectangle(Pens.Black, pt.X - SIZE, pt.Y - SIZE, SIZE * 2, SIZE * 2);
		}

		private void DrawBrightnessPointer(Point pt) 
		{
			const int HEIGHT = 10;
			const int WIDTH = 7;

			Point[] Points = new Point[3];
			Points[0] = pt;
			Points[1] = new Point(pt.X + WIDTH, pt.Y + HEIGHT / 2);
			Points[2] = new Point(pt.X + WIDTH, pt.Y - HEIGHT / 2);
			g.FillPolygon(Brushes.Black, Points);
		}
	}
}
