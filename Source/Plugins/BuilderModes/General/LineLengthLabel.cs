
#region ================== Copyright (c) 2007 Pascal vd Heiden

/*
 * Copyright (c) 2007 Pascal vd Heiden, www.codeimp.com
 * This program is released under GNU General Public License
 * 
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 * 
 */

#endregion

#region ================== Namespaces

using System;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Geometry;
using System.Drawing;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	public class LineLengthLabel : CustomTextLabel, IDisposable
	{
		#region ================== Constants

		private const string VALUE_FORMAT = "0";

		#endregion

		#region ================== Variables

		protected Vector2D start;
		protected Vector2D end;

		private bool showangle;
		private bool offsetposition;
		
		#endregion

		#region ================== Properties

		public bool ShowAngle { get { return showangle; } set { showangle = value; UpdateText(); } }
		public bool OffsetPosition { get { return offsetposition; } set { offsetposition = value; Move(start, end); } }

		#endregion

		#region ================== Constructor / Disposer

		public LineLengthLabel()
		{
			this.showangle = true;
			this.offsetposition = true;
			
			Initialize();
		}

		public LineLengthLabel(bool showangle, bool offsetposition)
		{
			this.showangle = showangle;
			this.offsetposition = offsetposition;

			Initialize();
		}

		public LineLengthLabel(Vector2D start, Vector2D end)
		{
			this.showangle = true;
			this.offsetposition = true;
			
			Initialize();
			Move(start, end);
		}

		public LineLengthLabel(Vector2D start, Vector2D end, bool showangle, bool offsetposition)
		{
			this.showangle = showangle;
			this.offsetposition = offsetposition;
			
			Initialize();
			Move(start, end);
		}

		private void Initialize()
		{
			label = new TextLabel
					{
						AlignX = TextAlignmentX.Center, 
						AlignY = TextAlignmentY.Middle, 
						Color = General.Colors.Highlight, 
						BackColor = General.Colors.Background.WithAlpha(128), 
						TransformCoords = true,
					};
		}
		
		public void Dispose()
		{
			label.Dispose();
		}

		#endregion
		
		#region ================== Methods

		protected virtual void UpdateText()
		{
			Vector2D delta = end - start;

			double length = delta.GetLength();
			if(showangle)
			{
				int displayangle = (int)Math.Round(Angle2D.RadToDeg(delta.GetAngle()));
				label.Text = "L:" + length.ToString(VALUE_FORMAT) + "; A:" + displayangle;
			}
			else
			{
				label.Text = length.ToString(VALUE_FORMAT);
			}
		}

		public virtual void Move(Vector2D start, Vector2D end)
		{
			this.start = start;
			this.end = end;

			UpdateText();

			Vector2D lt = General.Map.Renderer2D.DisplayToMap(new Vector2D(0.0f, General.Interface.Display.Size.Height));
			Vector2D rb = General.Map.Renderer2D.DisplayToMap(new Vector2D(General.Interface.Display.Size.Width, 0.0f));
			RectangleF viewport = new RectangleF((float)lt.x, (float)lt.y, (float)(rb.x - lt.x), (float)(rb.y - lt.y));
			bool startvisible = viewport.Contains((float)start.x, (float)start.y);
			bool endvisible = viewport.Contains((float)end.x, (float)end.y);

			if((!startvisible && endvisible) || (startvisible && !endvisible))
			{
				Line2D drawnline = new Line2D(start, end);
				Line2D[] viewportsides = new[] {
					new Line2D(lt, rb.x, lt.y),
					new Line2D(lt.x, rb.y, rb.x, rb.y),
					new Line2D(lt, lt.x, rb.y),
					new Line2D(rb.x, lt.y, rb.x, rb.y),
				};

				foreach(Line2D side in viewportsides)
				{
					double u;
					if(!startvisible && side.GetIntersection(drawnline, out u))
					{
						start = drawnline.GetCoordinatesAt(u);
						break;
					}

					if(!endvisible && side.GetIntersection(drawnline, out u))
					{
						end = drawnline.GetCoordinatesAt(u);
						break;
					}
				}
			}

			if(offsetposition)
			{
				Vector2D perpendicular = (end - start).GetPerpendicular();
				double angle = perpendicular.GetAngle();
				SizeF textsize = General.Interface.MeasureString(label.Text, label.Font);
				double offset = textsize.Width * Math.Abs(Math.Sin(angle)) + textsize.Height * Math.Abs(Math.Cos(angle));
				perpendicular = perpendicular.GetNormal().GetScaled(offset / 2.0f / General.Map.Renderer2D.Scale);
				start += perpendicular;
				end += perpendicular;
			}

			Vector2D delta = end - start;
			label.Location = new Vector2D(start.x + delta.x * 0.5f, start.y + delta.y * 0.5f);
		}
		
		#endregion
	}
}
