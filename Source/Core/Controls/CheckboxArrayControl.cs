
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
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Drawing2D;

#endregion

namespace CodeImp.DoomBuilder.Controls
{
	public partial class CheckboxArrayControl : UserControl
	{
		public event EventHandler OnValueChanged;

		private List<CheckBox> checkboxes;
		private int columns;
		private int spacingY = 1;
		
		public List<CheckBox> Checkboxes { get { return checkboxes; } }
		public int Columns { get { return columns; } set { columns = value; } }
		public int VerticalSpacing { get { return spacingY; } set { spacingY = value; } }
		
		public CheckboxArrayControl()
		{
			InitializeComponent();

			checkboxes = new List<CheckBox>();
		}

		public CheckBox Add(string text, object tag)
		{
			CheckBox c = new CheckBox();
			c.AutoSize = true;
			c.UseVisualStyleBackColor = true;
			c.Text = text;
			c.Tag = tag;
			c.CheckStateChanged += checkbox_OnCheckStateChanged;

			this.Controls.Add(c);
			checkboxes.Add(c);

			return c;
		}

		public int GetWidth() 
		{
			if(columns < 1 || checkboxes.Count < 1) return 0;
			int maxwidth = 0;
			foreach(CheckBox cb in checkboxes)
			{
				if(cb.Width > maxwidth) maxwidth = cb.Width;
			}

			return maxwidth * columns;
		}

		public int GetHeight() 
		{
			if(columns < 1 || checkboxes.Count < 1)	return 0;
			int col = (int)Math.Ceiling(checkboxes.Count / (float)columns);
			return col * checkboxes[0].Height + (col * spacingY + spacingY);
		}

		public void PositionCheckboxes()
		{
			int boxheight = 0;
			int row = 0;
			int col = 0;
			
			if(columns < 1 || checkboxes.Count < 1) return;
			
			int columnwidth = this.ClientSize.Width / columns;
			
			foreach(CheckBox c in checkboxes) if(c.Height > boxheight) boxheight = c.Height;

			int columnlength = 1 + (int)Math.Floor((this.ClientSize.Height - boxheight) / (float)(boxheight + spacingY));
			
			if((int)Math.Ceiling(checkboxes.Count / (float)columnlength) > columns)
			{
				columnlength = (int)Math.Ceiling(checkboxes.Count / (float)columns);
			}

			foreach(CheckBox c in checkboxes)
			{
				c.Location = new Point(col * columnwidth, row * boxheight + (row - 1) * spacingY + spacingY);

				if(++row == columnlength)
				{
					row = 0;
					col++;
				}
			}
		}

		public void Sort()
		{
			checkboxes.Sort(CheckboxesComparison);
		}

		private static int CheckboxesComparison(CheckBox cb1, CheckBox cb2)
		{
			return String.Compare(cb1.Text, cb2.Text, StringComparison.Ordinal);
		}

		private void CheckboxArrayControl_Layout(object sender, LayoutEventArgs e)
		{
			PositionCheckboxes();
		}

		private void CheckboxArrayControl_Paint(object sender, PaintEventArgs e)
		{
			if(this.DesignMode)
			{
				using(Pen p = new Pen(SystemColors.ControlDark, 1) { DashStyle = DashStyle.Dash })
				{
					e.Graphics.DrawRectangle(p, 0, 0, this.ClientRectangle.Width - 1, this.ClientRectangle.Height - 1);
				}
			}
		}

		private void checkbox_OnCheckStateChanged(object sender, EventArgs eventArgs) 
		{
			if(OnValueChanged != null) OnValueChanged(this, EventArgs.Empty);
		}
	}
}
