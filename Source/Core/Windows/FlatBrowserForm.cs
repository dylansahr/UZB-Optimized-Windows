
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
using System.ComponentModel;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using CodeImp.DoomBuilder.IO;
using Microsoft.Win32;
using System.Diagnostics;
using CodeImp.DoomBuilder.Actions;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Controls;

#endregion

namespace CodeImp.DoomBuilder.Windows
{
	internal partial class FlatBrowserForm : ThemedForm
	{
		private const int COLUMN_WIDTH_COUNT = 52;
		
		private string selectedname;
		private Point lastposition;
		private Size lastsize;
		private ListViewGroup usedgroup;
		private ListViewGroup availgroup;
		private ListViewItem selectedset;
		private string selecttextureonfill;
		
		public string SelectedName { get { return selectedname; } }
		
		public FlatBrowserForm(string selecttexture)
		{
			Cursor.Current = Cursors.WaitCursor;
			ListViewItem item;
			bool foundselecttexture = false;
			long longname = Lump.MakeLongName(selecttexture ?? "");
			
			InitializeComponent();
			browser.ApplySettings();
			
			General.Map.Data.UpdateUsedTextures();

			countcolumn.Width = COLUMN_WIDTH_COUNT;
			namecolumn.Width = texturesets.ClientRectangle.Width - SystemInformation.VerticalScrollBarWidth - countcolumn.Width - 2;

			foreach(IFilledTextureSet ts in General.Map.Data.TextureSets)
			{
				item = texturesets.Items.Add(ts.Name);
				item.Tag = ts;
				item.ImageIndex = 0;
				item.UseItemStyleForSubItems = false;
				item.SubItems.Add(ts.Textures.Count.ToString(), item.ForeColor,
						item.BackColor, new Font(item.Font, FontStyle.Regular));
			}
			
			foreach(ResourceTextureSet ts in General.Map.Data.ResourceTextureSets)
			{
				item = texturesets.Items.Add(ts.Name);
				item.Tag = ts;
				item.ImageIndex = 2 + ts.Location.type;
				item.UseItemStyleForSubItems = false;
				item.SubItems.Add(ts.Textures.Count.ToString(), item.ForeColor,
						item.BackColor, new Font(item.Font, FontStyle.Regular));
			}

			item = texturesets.Items.Add(General.Map.Data.AllTextureSet.Name);
			item.Tag = General.Map.Data.AllTextureSet;
			item.ImageIndex = 1;
			item.UseItemStyleForSubItems = false;
			item.SubItems.Add(General.Map.Data.AllTextureSet.Textures.Count.ToString(),
				item.ForeColor, item.BackColor, new Font(item.Font, FontStyle.Regular));

			string selectname = General.Settings.ReadSetting("browserwindow.textureset", "");
			foreach(ListViewItem i in texturesets.Items)
			{
				if(i.Text == selectname)
				{
					IFilledTextureSet set = (i.Tag as IFilledTextureSet);
					foreach(ImageData img in set.Textures)
					{
						if(img.LongName == longname)
						{
							i.Selected = true;
							foundselecttexture = true;
							break;
						}
					}
					break;
				}
			}

			if(!foundselecttexture)
			{
				foreach(ListViewItem i in texturesets.Items)
				{
					IFilledTextureSet set = (i.Tag as IFilledTextureSet);
					foreach(ImageData img in set.Textures)
					{
						if(img.LongName == longname)
						{
							i.Selected = true;
							foundselecttexture = true;
							break;
						}
					}
				}
			}

			if(!foundselecttexture)
			{
				foreach(ListViewItem i in texturesets.Items)
				{
					if(i.Text == selectname)
					{
						i.Selected = true;
						foundselecttexture = true;
						break;
					}
				}
			}

			texturesets.Items[0].Selected = true;

			selecttextureonfill = selecttexture;

			usedgroup = browser.AddGroup("Used Textures");
			availgroup = browser.AddGroup("Available Textures");
			
			lastposition = this.Location;
			lastsize = this.Size;
			
			this.SuspendLayout();
			this.Size = new Size(General.Settings.ReadSetting("browserwindow.sizewidth", this.Size.Width),
								 General.Settings.ReadSetting("browserwindow.sizeheight", this.Size.Height));
			this.WindowState = (FormWindowState)General.Settings.ReadSetting("browserwindow.windowstate", (int)FormWindowState.Normal);
			if(this.WindowState == FormWindowState.Normal) this.StartPosition = FormStartPosition.CenterParent;
			this.ResumeLayout(true);
		}
		
		private void browser_SelectedItemChanged()
		{
			apply.Enabled = (browser.SelectedItem != null);
		}

		private void apply_Click(object sender, EventArgs e)
		{
			if(browser.SelectedItem != null)
			{
				selectedname = browser.SelectedItem.Text;
				DialogResult = DialogResult.OK;
			}
			else
			{
				selectedname = "";
				DialogResult = DialogResult.Cancel;
			}
			this.Close();
		}

		private void cancel_Click(object sender, EventArgs e)
		{
			selectedname = "";
			DialogResult = DialogResult.Cancel;
			this.Close();
		}

		private void FlatBrowserForm_Activated(object sender, EventArgs e)
		{
			browser.FocusTextbox();
			Cursor.Current = Cursors.Default;
		}

		private void FlatBrowserForm_Load(object sender, EventArgs e)
		{
			if(this.WindowState == FormWindowState.Normal)
			{
				lastposition = this.Location;
				lastsize = this.Size;
			}
		}

		private void FlatBrowserForm_ResizeEnd(object sender, EventArgs e)
		{
			if(this.WindowState == FormWindowState.Normal)
			{
				lastposition = this.Location;
				lastsize = this.Size;
			}
		}

		private void FlatBrowserForm_Move(object sender, EventArgs e)
		{
			if(this.WindowState == FormWindowState.Normal)
			{
				lastposition = this.Location;
				lastsize = this.Size;
			}
		}

		private void FlatBrowserForm_FormClosing(object sender, FormClosingEventArgs e)
		{
			int windowstate;

			if(this.WindowState != FormWindowState.Minimized)
				windowstate = (int)this.WindowState;
			else
				windowstate = (int)FormWindowState.Normal;

			General.Settings.WriteSetting("browserwindow.positionx", lastposition.X);
			General.Settings.WriteSetting("browserwindow.positiony", lastposition.Y);
			General.Settings.WriteSetting("browserwindow.sizewidth", lastsize.Width);
			General.Settings.WriteSetting("browserwindow.sizeheight", lastsize.Height);
			General.Settings.WriteSetting("browserwindow.windowstate", windowstate);
			
			if(texturesets.SelectedItems.Count > 0)
				General.Settings.WriteSetting("browserwindow.textureset", texturesets.SelectedItems[0].Text);
			
			browser.CleanUp();
		}

		public static string Browse(IWin32Window parent, string select)
		{
			FlatBrowserForm browser = new FlatBrowserForm(select);
			if(browser.ShowDialog(parent) == DialogResult.OK)
			{
				return browser.SelectedName;
			}
			else
			{
				return select;
			}
		}
		
		private void texturesets_SelectedIndexChanged(object sender, EventArgs e)
		{
			if(texturesets.SelectedItems.Count > 0)
			{
				selectedset = texturesets.SelectedItems[0];
				FillImagesList(null);
			}
		}

		private void browser_SelectedItemDoubleClicked()
		{
			if(apply.Enabled) apply_Click(this, EventArgs.Empty);
		}

		private void FillImagesList(string selectflat)
		{
			IFilledTextureSet set = (selectedset.Tag as IFilledTextureSet);

			browser.BeginAdding(false);

			foreach(ImageData img in set.Flats)
				if(img.UsedInMap) browser.Add(img.Name, img, img, usedgroup);

			foreach(ImageData img in set.Flats)
				browser.Add(img.Name, img, img, availgroup);

			browser.EndAdding();
		}

		private void FlatBrowserForm_HelpRequested(object sender, HelpEventArgs hlpevent)
		{
			General.ShowHelp("w_imagesbrowser.html");
			hlpevent.Handled = true;
		}

		private void FlatBrowserForm_Shown(object sender, EventArgs e)
		{
			if(!string.IsNullOrEmpty(selecttextureonfill))
			{
				browser.SelectItem(selecttextureonfill, usedgroup);
				selecttextureonfill = null;
			}
		}
	}
}
