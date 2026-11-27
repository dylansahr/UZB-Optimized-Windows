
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
using System.Windows.Forms;
using CodeImp.DoomBuilder.Controls;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Config;

#endregion

namespace CodeImp.DoomBuilder.Windows
{
	internal partial class TextureSetForm : DelayedForm
	{
		private DefinedTextureSet textureset;
		
		public TextureSetForm()
		{
			InitializeComponent();
            matcheslist.ImageSize = 64;
            matcheslist.ApplySettings();
			
			matchesbutton.Visible = (General.Map != null);
			nomatchesbutton.Visible = (General.Map != null);
			matcheslist.Visible = (General.Map != null);
			noresultlabel.Visible = (General.Map == null);
		}
		
		public void Setup(DefinedTextureSet set)
		{
			textureset = set;
			
			name.Text = set.Name;
			
			foreach(string s in set.Filters)
				filters.Items.Add(s);
		}

		private void apply_Click(object sender, EventArgs e)
		{
			textureset.Name = name.Text;
			
			textureset.Filters.Clear();
			foreach(ListViewItem i in filters.Items) textureset.Filters.Add(i.Text);
			
			matcheslist.CleanUp();
			this.DialogResult = DialogResult.OK;
			this.Close();
		}

		private void cancel_Click(object sender, EventArgs e)
		{
			matcheslist.CleanUp();
			this.DialogResult = DialogResult.Cancel;
			this.Close();
		}
		
		private void addfilter_Click(object sender, EventArgs e)
		{
			ListViewItem i = new ListViewItem("");
			filters.Items.Add(i);
			i.BeginEdit();
		}
		
		private void removefilter_Click(object sender, EventArgs e)
		{
			int index = filters.SelectedIndices[0];
			foreach(ListViewItem i in filters.SelectedItems) i.Remove();

			if(filters.Items.Count > 0)
			{
				if(index >= filters.Items.Count) index = filters.Items.Count - 1;
				filters.Items[index].Selected = true;
			}

			filters.Focus();
			
			filterstimer.Start();
		}
		
		private void filters_SelectedIndexChanged(object sender, EventArgs e)
		{
			removefilter.Enabled = (filters.SelectedItems.Count > 0);
		}
		
		private void filters_DoubleClick(object sender, EventArgs e)
		{
			if(filters.SelectedItems.Count == 1)
				filters.SelectedItems[0].BeginEdit();
		}
		
		private void filterstimer_Tick(object sender, EventArgs e)
		{
			filterstimer.Stop();
			
			for(int i = filters.Items.Count - 1; i >= 0; i--)
			{
				if((filters.Items[i].Text == null) ||
				   (filters.Items[i].Text.Trim().Length == 0))
				{
					filters.Items.RemoveAt(i);
				}
				else
				{
					filters.Items[i].Text = filters.Items[i].Text.ToUpperInvariant();
				}
			}
			
			if(General.Map != null)
			{
				Cursor.Current = Cursors.AppStarting;
				
				List<string> filterslist = new List<string>(filters.Items.Count);
				foreach(ListViewItem i in filters.Items) filterslist.Add(i.Text);
				MatchingTextureSet set = new MatchingTextureSet(filterslist);
				
				string tooltiptext = null;
				if(nomatchesbutton.Checked) tooltiptext = "Double-click to include this texture";
				
				matcheslist.PreventSelection = matchesbutton.Checked;
				matcheslist.BeginAdding(true);
				
				foreach(ImageData img in General.Map.Data.Textures)
				{
					bool ismatch = set.IsMatch(img);
					if((ismatch && matchesbutton.Checked) || (!ismatch && nomatchesbutton.Checked))
						matcheslist.AddItem(img, tooltiptext);
				}
				
				if(!General.Map.Config.MixTexturesFlats)
				{
					foreach(ImageData img in General.Map.Data.Flats)
					{
						bool ismatch = set.IsMatch(img);
						if((ismatch && matchesbutton.Checked) || (!ismatch && nomatchesbutton.Checked))
							matcheslist.AddItem(img, tooltiptext);
					}
				}
				
				matcheslist.EndAdding();
				Cursor.Current = Cursors.Default;
			}
		}
		
		private void filters_AfterLabelEdit(object sender, LabelEditEventArgs e)
		{
			filterstimer.Start();
		}
		
		private void TextureSetForm_Shown(object sender, EventArgs e)
		{
			filterstimer.Start();
		}
		
		private void matchesbutton_Click(object sender, EventArgs e)
		{
			filterstimer.Start();
		}
		
		private void matcheslist_SelectedItemDoubleClicked(ImageBrowserItem item)
		{
			if(item != null) filters.Items.Add(item.TextureName);
			
			filterstimer.Start();
		}

		private void TextureSetForm_HelpRequested(object sender, HelpEventArgs hlpevent)
		{
			General.ShowHelp("w_textureset.html");
			hlpevent.Handled = true;
		}
	}
}

