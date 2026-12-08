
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
using System.Windows.Forms;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Windows;

#endregion

namespace CodeImp.DoomBuilder.Controls
{
	internal sealed class ColorSwatch : Panel { }

	public partial class ColorControl : UserControl
	{
		public event EventHandler ColorChanged;

		public string Label { get { return label.Text; } set { label.Text = value; } }
		public PixelColor Color { get { return PixelColor.FromColor(panel.BackColor); } set { panel.BackColor = System.Drawing.Color.FromArgb(value.ToInt()); } }

		public ColorControl()
		{
			InitializeComponent();
		}

		private void panel_Click(object sender, EventArgs e)
		{
			dialog.Color = panel.BackColor;
			dialog.CustomColors = General.Settings.ColorDialogCustomColors;
			if(ThemedColorDialog.Show(dialog, ParentForm) == DialogResult.OK)
			{
				panel.BackColor = dialog.Color;
				General.Settings.ColorDialogCustomColors = dialog.CustomColors;

				if(ColorChanged != null) ColorChanged(this, EventArgs.Empty);
			}
		}
	}
}
