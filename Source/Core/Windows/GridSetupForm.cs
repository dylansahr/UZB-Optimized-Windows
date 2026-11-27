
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
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Editing;

#endregion

namespace CodeImp.DoomBuilder.Windows
{
	internal partial class GridSetupForm : DelayedForm
	{
		private string backgroundname;
		private int backgroundsource;
		
		public GridSetupForm()
		{
			InitializeComponent();

			gridsize.Text = General.Map.Grid.GridSizeF.ToString();
			
			if((General.Map.Grid.Background != null) &&
			   !(General.Map.Grid.Background is UnknownImage))
			{
				showbackground.Checked = true;
				backgroundname = General.Map.Grid.BackgroundName;
				backgroundsource = General.Map.Grid.BackgroundSource;
				backgroundimage.Image = General.Map.Grid.Background.GetBackgroundBitmap();
			}
			else
			{
				showbackground.Checked = false;
			}

			backoffsetx.Text = General.Map.Grid.BackgroundX.ToString();
			backoffsety.Text = General.Map.Grid.BackgroundY.ToString();
			int scalex = (int)(General.Map.Grid.BackgroundScaleX * 100.0f);
			int scaley = (int)(General.Map.Grid.BackgroundScaleY * 100.0f);
			backscalex.Text = General.Clamp(scalex, 1, 10000).ToString();
			backscaley.Text = General.Clamp(scaley, 1, 10000).ToString();
		}

		private void showbackground_CheckedChanged(object sender, EventArgs e)
		{
			selecttexture.Enabled = showbackground.Checked;
			selectflat.Enabled = showbackground.Checked;
			selectfile.Enabled = showbackground.Checked;
			backoffset.Enabled = showbackground.Checked;
			backscale.Enabled = showbackground.Checked;
			backoffsetx.Enabled = showbackground.Checked;
			backoffsety.Enabled = showbackground.Checked;
			backscalex.Enabled = showbackground.Checked;
			backscaley.Enabled = showbackground.Checked;
		}

		private void selecttexture_Click(object sender, EventArgs e)
		{
			string result = TextureBrowserForm.Browse(this, backgroundname, false);
			if(result != null)
			{
				backgroundname = result;
				backgroundsource = GridSetup.SOURCE_TEXTURES;
				ImageData img = General.Map.Data.GetTextureImage(result);
				backgroundimage.Image = img.GetBackgroundBitmap();
			}
		}

		private void selectflat_Click(object sender, EventArgs e)
		{
			string result = TextureBrowserForm.Browse(this, backgroundname, true);
			if(result != null)
			{
				backgroundname = result;
				backgroundsource = GridSetup.SOURCE_FLATS;
				ImageData img = General.Map.Data.GetFlatImage(result);
				backgroundimage.Image = img.GetBackgroundBitmap();
			}
		}

		private void selectfile_Click(object sender, EventArgs e)
		{
			if(browsefile.ShowDialog(this) == DialogResult.OK)
			{
				backgroundname = browsefile.FileName;
				backgroundsource = GridSetup.SOURCE_FILE;
				ImageData img = new FileImage(Path.GetFileNameWithoutExtension(backgroundname), backgroundname, false, 1.0f, 1.0f);
				backgroundimage.Image = new Bitmap(img.GetBackgroundBitmap());
				img.Dispose();
			}
		}
		
		private void cancel_Click(object sender, EventArgs e)
		{
			DialogResult = DialogResult.Cancel;
			this.Close();
		}

		private void apply_Click(object sender, EventArgs e)
		{
			double newgridsize = gridsize.GetResultFloat(General.Map.Grid.GridSizeF);
			if(newgridsize != General.Map.Grid.GridSizeF)
			{
				General.MainWindow.DisableDynamicGridResize();

				General.Map.Grid.SetGridSize(newgridsize);
			}
			
			General.Map.Grid.SetBackgroundView(backoffsetx.GetResult(General.Map.Grid.BackgroundX),
											   backoffsety.GetResult(General.Map.Grid.BackgroundY),
											   backscalex.GetResult((int)(General.Map.Grid.BackgroundScaleX * 100.0f)) / 100.0f,
											   backscaley.GetResult((int)(General.Map.Grid.BackgroundScaleY * 100.0f)) / 100.0f);
			
			if(showbackground.Checked)
			{
				General.Map.Grid.SetBackground(backgroundname, backgroundsource);
			}
			else
			{
				General.Map.Grid.SetBackground(null, 0);
			}

			DialogResult = DialogResult.OK;
			this.Close();
		}

		private void GridSetupForm_HelpRequested(object sender, HelpEventArgs hlpevent)
		{
			General.ShowHelp("w_gridsetup.html");
			hlpevent.Handled = true;
		}
	}
}