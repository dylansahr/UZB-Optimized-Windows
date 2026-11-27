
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
using System.Windows.Forms;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.Controls;

#endregion

namespace CodeImp.DoomBuilder.Windows
{
	internal partial class ThingsFiltersForm : DelayedForm
	{
		#region ================== Structs

		private class ThingCategoryData
		{
			public ThingCategory Category;
			public string FullName;

			public ThingCategoryData(ThingCategory category, string fullname)
			{
				Category = category;
				FullName = fullname;
			}

			public override string ToString() 
			{
				return FullName;
			}
		}

		#endregion

		#region ================== Variables

		private bool settingup;

		#endregion
		
		#region ================== Constructor

		public ThingsFiltersForm()
		{
			settingup = true;
			
			InitializeComponent();
			
			List<ThingTypeInfo> thingtypes = new List<ThingTypeInfo>(General.Map.Data.ThingTypes);
			INumberedTitle[] typeitems = new INumberedTitle[thingtypes.Count];
			for(int i = 0; i < thingtypes.Count; i++) typeitems[i] = thingtypes[i];
			filtertype.AddInfo(typeitems);
			
			filtercategory.Items.Add("(any category)");

			AddThingFilterCategories(General.Map.Data.ThingCategories, string.Empty);
			
			filteraction.GeneralizedCategories = General.Map.Config.GenActionCategories;
			filteraction.AddInfo(General.Map.Config.SortedLinedefActions.ToArray());
			
			if(General.Map.FormatInterface.HasCustomFields)
			{
				fieldslist.ListNoFixedFields();
				fieldslist.Setup("thing");
			}

			foreach(KeyValuePair<string, string> flag in General.Map.Config.ThingFlags)
			{
				CheckBox box = filterfields.Add(flag.Value, flag.Key);
				box.ThreeState = true;
				box.CheckStateChanged += filterfield_Check;
			}
			
			foreach(ThingsFilter f in General.Map.ConfigSettings.ThingsFilters)
			{
				ThingsFilter nf = new ThingsFilter(f);
				
				ListViewItem item = new ListViewItem(nf.Name);
				item.Tag = nf;
				item.ImageIndex = (nf.IsValid() ? -1 : 0);
				listfilters.Items.Add(item);
				
				if(General.Map.ThingsFilter == f) item.Selected = true;
			}
			
			listfilters.Sort();
			
			filterzheight.Visible = General.Map.FormatInterface.HasThingHeight;
			labelzheight.Visible = General.Map.FormatInterface.HasThingHeight;
			argumentspanel.Visible = General.Map.FormatInterface.HasActionArgs;
			labeltag.Visible = General.Map.FormatInterface.HasThingTag;
			filtertag.Visible = General.Map.FormatInterface.HasThingTag;
			if(!General.Map.FormatInterface.HasCustomFields)
				tabs.TabPages.Remove(tabcustom);
			if(!General.Map.FormatInterface.HasThingAction && !General.Map.FormatInterface.HasThingTag)
				tabs.TabPages.Remove(tabaction);
			
			settingup = false;
		}

		private void AddThingFilterCategories(List<ThingCategory> list, string fullname) 
		{
			foreach(ThingCategory cat in list)
			{
				string catname = (string.IsNullOrEmpty(fullname) ? cat.Title : fullname + " / " + cat.Title);
				filtercategory.Items.Add(new ThingCategoryData(cat, catname));
				AddThingFilterCategories(cat.Children, catname);
			}
		}

		private void ValidateFilter(ListViewItem item, ThingsFilter f)
		{
			int imageindex = (f.IsValid() ? -1 : 0);
			if(item.ImageIndex != imageindex)
			{
				item.ImageIndex = imageindex;
				listfilters.Invalidate();
			}
		}

		#endregion

		#region ================== Management

		private void apply_Click(object sender, EventArgs e)
		{
			string currentfiltername = string.Empty;
			if(!(General.Map.ThingsFilter is NullThingsFilter)) currentfiltername = General.Map.ThingsFilter.Name;
			
			General.Map.ConfigSettings.ThingsFilters.Clear();
			ThingsFilter currentfilter = new NullThingsFilter();
			foreach(ListViewItem item in listfilters.Items)
			{
				ThingsFilter f = item.Tag as ThingsFilter;
				if(!string.IsNullOrEmpty(currentfiltername) && f.Name == currentfiltername)
					currentfilter = f; 
				General.Map.ConfigSettings.ThingsFilters.Add(f);
			}
				
			
			General.Map.ChangeThingFilter(currentfilter);
			General.MainWindow.UpdateThingsFilters();
			General.Map.ConfigSettings.Changed = true;
			
			this.DialogResult = DialogResult.OK;
			this.Close();
		}

		private void cancel_Click(object sender, EventArgs e)
		{
			this.DialogResult = DialogResult.Cancel;
			this.Close();
		}

		private void addfilter_Click(object sender, EventArgs e)
		{
			ThingsFilter newf = new ThingsFilter();

			ListViewItem item = new ListViewItem(newf.Name);
			item.Tag = newf;
			listfilters.Items.Add(item);
			item.Selected = true;

		}

		private void deletefilter_Click(object sender, EventArgs e)
		{
			if(listfilters.SelectedItems.Count > 0)
			{
				listfilters.Items.Remove(listfilters.SelectedItems[0]);
			}
		}
		
		private void listfilters_SelectedIndexChanged(object sender, EventArgs e)
		{
			if(listfilters.SelectedItems.Count > 0)
			{
				ThingsFilter f = listfilters.SelectedItems[0].Tag as ThingsFilter;

				settingup = true;
				deletefilter.Enabled = true;
				filtergroup.Enabled = true;
				
				filtername.Text = f.Name;

				filtermode.SelectedIndex = (int)f.DisplayMode;

				invert.Checked = f.Invert;
				
				foreach(object c in filtercategory.Items)
				{
					ThingCategoryData tc = (c as ThingCategoryData);
					if((tc != null) && (tc.Category.Name == f.CategoryName)) filtercategory.SelectedItem = tc;
				}
				if(filtercategory.SelectedIndex == -1) filtercategory.SelectedIndex = 0;
				
				if(f.ThingType > -1)
					filtertype.Value = f.ThingType;
				else
					filtertype.Empty = true;
				
				if(f.ThingAngle > -1)
					filterangle.Text = f.ThingAngle.ToString();
				else
					filterangle.Text = "";
					
				if(f.ThingZHeight > int.MinValue)
					filterzheight.Text = f.ThingZHeight.ToString();
				else
					filterzheight.Text = "";
				
				if(f.ThingAction > -1)
					filteraction.Value = f.ThingAction;
				else
					filteraction.Empty = true;
				
				if(f.ThingArgs[0] > -1) arg0.SetValue(f.ThingArgs[0]); else arg0.ClearValue();
				if(f.ThingArgs[1] > -1) arg1.SetValue(f.ThingArgs[1]); else arg1.ClearValue();
				if(f.ThingArgs[2] > -1) arg2.SetValue(f.ThingArgs[2]); else arg2.ClearValue();
				if(f.ThingArgs[3] > -1) arg3.SetValue(f.ThingArgs[3]); else arg3.ClearValue();
				if(f.ThingArgs[4] > -1) arg4.SetValue(f.ThingArgs[4]); else arg4.ClearValue();
				
				if(f.ThingTag > -1)
					filtertag.Text = f.ThingTag.ToString();
				else
					filtertag.Text = "";
				
				foreach(CheckBox b in filterfields.Checkboxes)
				{
					if(f.ForbiddenFields.Contains(b.Tag.ToString()))
					{
						b.CheckState = CheckState.Unchecked;
					}
					else if(f.RequiredFields.Contains(b.Tag.ToString()))
					{
						b.CheckState = CheckState.Checked;
					}
					else
					{
						b.CheckState = CheckState.Indeterminate;
					}
				}
				
				if(General.Map.FormatInterface.HasCustomFields)
				{ 
					fieldslist.ClearFields();
					fieldslist.Setup("thing");
					fieldslist.SetValues(f.ThingCustomFields, true);
				}

				settingup = false;
			}
			else
			{
				deletefilter.Enabled = false;
				filtergroup.Enabled = false;
				filtername.Text = "";
				filtercategory.SelectedIndex = -1;
				foreach(CheckBox c in filterfields.Checkboxes) c.CheckState = CheckState.Indeterminate;
			}
		}

		private void ThingsFiltersForm_HelpRequested(object sender, HelpEventArgs hlpevent)
		{
			General.ShowHelp("w_thingsfilter.html");
			hlpevent.Handled = true;
		}

		#endregion	

		#region ================== Filter Settings

		private void filtercategory_SelectedIndexChanged(object sender, EventArgs e)
		{
			if(!settingup && listfilters.SelectedItems.Count > 0)
			{
				ThingsFilter f = listfilters.SelectedItems[0].Tag as ThingsFilter;
				
				if((filtercategory.SelectedIndex > -1) && (filtercategory.SelectedItem is ThingCategoryData))
				{
					f.CategoryName = ((ThingCategoryData)filtercategory.SelectedItem).Category.Name;
				}
				else
				{
					f.CategoryName = "";
				}

				ValidateFilter(listfilters.SelectedItems[0], f);
			}
		}
		
		private void filtername_Validating(object sender, CancelEventArgs e)
		{
			if(listfilters.SelectedItems.Count > 0)
			{
				ThingsFilter f = listfilters.SelectedItems[0].Tag as ThingsFilter;

				if(string.IsNullOrEmpty(filtername.Text)) filtername.Text = ThingsFilter.DEFAULT_NAME;
				if(f.Name != filtername.Text)
				{
					f.Name = filtername.Text;
					listfilters.SelectedItems[0].Text = f.Name;
					listfilters.Sort();
				}
			}
		}

		private void filtername_Enter(object sender, EventArgs e)
		{
			if(filtername.Text == ThingsFilter.DEFAULT_NAME) filtername.Text = string.Empty;
		}

		private void filterfield_Check(object sender, EventArgs e)
		{
			CheckBox box = (sender as CheckBox);
			
			if(!settingup)
			{
				if(listfilters.SelectedItems.Count > 0)
				{
					ThingsFilter f = listfilters.SelectedItems[0].Tag as ThingsFilter;
					
					switch(box.CheckState)
					{
						case CheckState.Checked:
							f.ForbiddenFields.Remove(box.Tag.ToString());
							if(!f.RequiredFields.Contains(box.Tag.ToString())) f.RequiredFields.Add(box.Tag.ToString());
							break;
						case CheckState.Unchecked:
							f.RequiredFields.Remove(box.Tag.ToString());
							if(!f.ForbiddenFields.Contains(box.Tag.ToString())) f.ForbiddenFields.Add(box.Tag.ToString());
							break;
						default:
							f.ForbiddenFields.Remove(box.Tag.ToString());
							f.RequiredFields.Remove(box.Tag.ToString());
							break;
					}

					ValidateFilter(listfilters.SelectedItems[0], f);
				}
			}
		}
		
		private void filtertype_ValueChanges(object sender, EventArgs e)
		{
			if(listfilters.SelectedItems.Count > 0)
			{
				ThingsFilter f = listfilters.SelectedItems[0].Tag as ThingsFilter;
				if(filtertype.Empty)
					f.ThingType = -1;
				else
					f.ThingType = filtertype.GetValue();

				ValidateFilter(listfilters.SelectedItems[0], f);
			}
		}
		
		private void browsetype_Click(object sender, EventArgs e)
		{
			filtertype.Value = ThingBrowserForm.BrowseThing(this, filtertype.Value);
		}
		
		private void filterangle_WhenTextChanged(object sender, EventArgs e)
		{
			if(listfilters.SelectedItems.Count > 0)
			{
				ThingsFilter f = listfilters.SelectedItems[0].Tag as ThingsFilter;
				f.ThingAngle = filterangle.GetResult(-1);

				ValidateFilter(listfilters.SelectedItems[0], f);
			}
		}
		
		private void browseangle_Click(object sender, EventArgs e)
		{
			AngleForm af = new AngleForm();
			af.Setup(filterangle.GetResult(-1));
			if(af.ShowDialog() == DialogResult.OK)
				filterangle.Text = af.Value.ToString();
		}
		
		private void filterzheight_WhenTextChanged(object sender, EventArgs e)
		{
			if(listfilters.SelectedItems.Count > 0)
			{
				ThingsFilter f = listfilters.SelectedItems[0].Tag as ThingsFilter;
				f.ThingZHeight = filterzheight.GetResult(int.MinValue);

				ValidateFilter(listfilters.SelectedItems[0], f);
			}
		}

		private void filteraction_ValueChanges(object sender, EventArgs e)
		{
			int showaction = 0;

			if(listfilters.SelectedItems.Count > 0)
			{
				ThingsFilter f = listfilters.SelectedItems[0].Tag as ThingsFilter;
				if(filteraction.Empty)
					f.ThingAction = -1;
				else
					f.ThingAction = filteraction.GetValue();

				ValidateFilter(listfilters.SelectedItems[0], f);
			}
			
			if(General.Map.Config.LinedefActions.ContainsKey(filteraction.Value)) showaction = filteraction.Value;
			ArgumentInfo[] arginfo = General.Map.Config.LinedefActions[showaction].Args;
			
			arg0label.Text = arginfo[0].Title + ":";
			arg1label.Text = arginfo[1].Title + ":";
			arg2label.Text = arginfo[2].Title + ":";
			arg3label.Text = arginfo[3].Title + ":";
			arg4label.Text = arginfo[4].Title + ":";
			arg0label.Enabled = arginfo[0].Used;
			arg1label.Enabled = arginfo[1].Used;
			arg2label.Enabled = arginfo[2].Used;
			arg3label.Enabled = arginfo[3].Used;
			arg4label.Enabled = arginfo[4].Used;
			arg0.ForeColor = (arg0label.Enabled ? SystemColors.WindowText : SystemColors.GrayText);
			arg1.ForeColor = (arg1label.Enabled ? SystemColors.WindowText : SystemColors.GrayText);
			arg2.ForeColor = (arg2label.Enabled ? SystemColors.WindowText : SystemColors.GrayText);
			arg3.ForeColor = (arg3label.Enabled ? SystemColors.WindowText : SystemColors.GrayText);
			arg4.ForeColor = (arg4label.Enabled ? SystemColors.WindowText : SystemColors.GrayText);
			arg0.Setup(arginfo[0]);
			arg1.Setup(arginfo[1]);
			arg2.Setup(arginfo[2]);
			arg3.Setup(arginfo[3]);
			arg4.Setup(arginfo[4]);
		}
		
		private void browseaction_Click(object sender, EventArgs e)
		{
			filteraction.Value = ActionBrowserForm.BrowseAction(this, filteraction.Value);
		}
		
		private void filtertag_WhenTextChanged(object sender, EventArgs e)
		{
			if(listfilters.SelectedItems.Count > 0)
			{
				ThingsFilter f = listfilters.SelectedItems[0].Tag as ThingsFilter;
				f.ThingTag = filtertag.GetResult(-1);

				ValidateFilter(listfilters.SelectedItems[0], f);
			}
		}

		private void arg_Validated(object sender, EventArgs e)
		{
			if(listfilters.SelectedItems.Count > 0)
			{
				ThingsFilter f = listfilters.SelectedItems[0].Tag as ThingsFilter;
				
				int index;
				int.TryParse((sender as Control).Tag.ToString(), out index);
				ArgumentBox filterarg = (sender as ArgumentBox);
				f.ThingArgs[index] = filterarg.GetResult(-1);

				ValidateFilter(listfilters.SelectedItems[0], f);
			}
		}
		
		private void fieldslist_Validated(object sender, EventArgs e)
		{
			if(listfilters.SelectedItems.Count > 0)
			{
				ThingsFilter f = listfilters.SelectedItems[0].Tag as ThingsFilter;
				fieldslist.Apply(f.ThingCustomFields);

				ValidateFilter(listfilters.SelectedItems[0], f);
			}
		}

		private void invert_CheckedChanged(object sender, EventArgs e) 
		{
			if(!settingup && listfilters.SelectedItems.Count > 0) 
			{
				ThingsFilter f = listfilters.SelectedItems[0].Tag as ThingsFilter;
				f.Invert = invert.Checked;
			}
		}

		private void filtermode_SelectedIndexChanged(object sender, EventArgs e)
		{
			if(!settingup && listfilters.SelectedItems.Count > 0 && filtermode.SelectedIndex != -1) 
			{
				ThingsFilter f = listfilters.SelectedItems[0].Tag as ThingsFilter;
				f.DisplayMode = (ThingsFilterDisplayMode)filtermode.SelectedIndex;
			}
		}
		
		#endregion
	}
}
