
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
using CodeImp.DoomBuilder.Windows;
using System.Reflection;
using System.Globalization;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	public partial class FindReplaceForm : DelayedForm
	{
		#region ================== Constants
		
		#endregion

		#region ================== Variables

		private FindReplaceMode mode;
		private FindReplaceType newfinder;
		private FindReplaceType finder;
		private List<FindReplaceType> findtypeslist;
		private bool controlpressed;
		private bool shiftpressed;
		private bool suppressevents;
		private Font hintfont;
		
		#endregion

		#region ================== Properties

		internal FindReplaceType Finder { get { return finder; } }

		#endregion

		#region ================== Constructor

		public FindReplaceForm()
		{
			InitializeComponent();

			hintfont = new Font(this.Font, FontStyle.Underline);

			Type[] findtypes = BuilderPlug.Me.FindClasses(typeof(FindReplaceType));
			findtypeslist = new List<FindReplaceType>(findtypes.Length);
			foreach(Type t in findtypes)
			{
				object[] attr = t.GetCustomAttributes(typeof(FindReplaceAttribute), true);
				if(attr.Length > 0)
				{
					FindReplaceType finderinst;
					try
					{
						finderinst = (FindReplaceType)Assembly.GetExecutingAssembly().CreateInstance(t.FullName, false, BindingFlags.Default, null, null, CultureInfo.CurrentCulture, new object[0]);
					}
					catch(TargetInvocationException ex)
					{
						General.ErrorLogger.Add(ErrorType.Error, "Failed to create class instance \"" + t.Name + "\"");
						General.WriteLogLine(ex.InnerException.GetType().Name + ": " + ex.InnerException.Message);
						throw;
					}
					catch(Exception ex)
					{
						General.ErrorLogger.Add(ErrorType.Error, "Failed to create class instance \"" + t.Name + "\"");
						General.WriteLogLine(ex.GetType().Name + ": " + ex.Message);
						throw;
					}
					
					findtypeslist.Add(finderinst);
				}
			}
		}
		
		#endregion

		#region ================== Events

		private void doreplace_CheckedChanged(object sender, EventArgs e)
		{
			findbutton.Text = (doreplace.Checked ? "Replace" : "Find");
			replaceinput.Enabled = doreplace.Checked;
			browsereplace.Enabled = doreplace.Checked && newfinder != null && newfinder.Attributes.BrowseButton;
		}

		private void searchtypes_SelectedIndexChanged(object sender, EventArgs e)
		{
			newfinder = (FindReplaceType)searchtypes.SelectedItem;
			
			browsefind.Enabled = newfinder.Attributes.BrowseButton;
			browsefind.Image = newfinder.BrowseImage;
			browsereplace.Enabled = newfinder.Attributes.BrowseButton;
			browsereplace.Image = newfinder.BrowseImage;
			if(!newfinder.CanReplace()) doreplace.Checked = false;
			doreplace_CheckedChanged(this, EventArgs.Empty);
			doreplace.Enabled = newfinder.CanReplace();

			if(!string.IsNullOrEmpty(newfinder.UsageHint))
			{
				tooltip.SetToolTip(labelfind, newfinder.UsageHint);
				labelfind.Font = hintfont;
				labelfind.ForeColor = SystemColors.HotTrack;
				labelfind.Cursor = Cursors.Hand;
			}
			else if(labelfind.ForeColor == SystemColors.HotTrack)
			{
				tooltip.SetToolTip(labelfind, string.Empty);
				labelfind.Font = this.Font;
				labelfind.ForeColor = SystemColors.ControlText;
				labelfind.Cursor = Cursors.Default;
			}
		}
		
		private void browsefind_Click(object sender, EventArgs e)
		{
			findinput.Text = newfinder.Browse(findinput.Text);
		}

		private void browsereplace_Click(object sender, EventArgs e)
		{
			replaceinput.Text = newfinder.BrowseReplace(replaceinput.Text);
		}

		private void findinput_TextChanged(object sender, EventArgs e)
		{
			findbutton.Enabled = !string.IsNullOrEmpty(findinput.Text);
		}

		private void findbutton_Click(object sender, EventArgs e)
		{
			suppressevents = true;
			resultslist.Items.Clear();
			
			General.Interface.HideInfo();
			
			finder = newfinder;
			
			editbutton.Enabled = false;
			deletebutton.Visible = finder.AllowDelete;
			deletebutton.Enabled = false;
			resultslist.BeginUpdate();
			
			if(doreplace.Checked)
			{
				General.Map.UndoRedo.CreateUndo("Replace " + searchtypes.SelectedItem);

				resultslist.Items.AddRange(finder.Find(findinput.Text, withinselection.Checked, true, replaceinput.Text, false));
				resultscount.Text = resultslist.Items.Count + " items found and replaced.";

				if(resultslist.Items.Count < 1)
				{
					mode.Volatile = false;
					General.Map.UndoRedo.WithdrawUndo();
					mode.Volatile = true;
				}
			}
			else
			{
				resultslist.Items.AddRange(finder.Find(findinput.Text, withinselection.Checked, false, string.Empty, false));
				resultscount.Text = resultslist.Items.Count + " items found.";
			}
			
			General.Map.Map.ClearAllSelected();
			for(int i = 0; i < resultslist.Items.Count; i++)
				resultslist.SelectedIndices.Add(i);
			
			FindReplaceObject[] selection = GetSelection();
			finder.ObjectSelected(selection);
			
			this.Size = new Size(this.Width, this.Height - this.ClientSize.Height + resultspanel.Top + resultspanel.Height);
			resultspanel.Visible = true;
			resultslist.EndUpdate();
			suppressevents = false;
			
			editbutton.Enabled = (resultslist.SelectedIndex > -1);
			deletebutton.Enabled = (resultslist.SelectedIndex > -1);
			
			General.Map.Renderer2D.SetPresentation(finder.RenderPresentation);
			
			General.Interface.RedrawDisplay();
		}
		
		private void resultslist_SelectedIndexChanged(object sender, EventArgs e)
		{
			if(!suppressevents)
			{
				FindReplaceObject[] selection = GetSelection();
				finder.ObjectSelected(selection);
				
				editbutton.Enabled = (resultslist.SelectedIndex > -1);
				deletebutton.Enabled = (resultslist.SelectedIndex > -1);

				General.Interface.RedrawDisplay();
			}
		}

		private void resultslist_MouseUp(object sender, MouseEventArgs e)
		{
			if(e.Button == MouseButtons.Right)
			{
				int index = resultslist.IndexFromPoint(e.Location);
				if(index != ListBox.NoMatches)
				{
					if(!resultslist.SelectedIndices.Contains(index))
					{
						if(!controlpressed && !shiftpressed) resultslist.SelectedItems.Clear();
						resultslist.SelectedIndices.Add(index);
						Update();
					}
					
					editbutton_Click(this, EventArgs.Empty);
				}
			}
			
			editbutton.Enabled = (resultslist.SelectedIndex > -1);
			deletebutton.Enabled = (resultslist.SelectedIndex > -1);
		}
		
		private void resultslist_MouseDoubleClick(object sender, MouseEventArgs e)
		{
			resultslist_MouseUp(sender, new MouseEventArgs(MouseButtons.Right, 1, e.X, e.Y, e.Delta));
		}
		
		private void FindReplaceForm_FormClosing(object sender, FormClosingEventArgs e)
		{
			if(e.CloseReason == CloseReason.UserClosing)
			{
				e.Cancel = true;
				General.Interface.Focus();
				General.Editing.CancelMode();
			}

			hintfont.Dispose();
		}

		private void closebutton_Click(object sender, EventArgs e)
		{
			General.Interface.Focus();
			General.Editing.CancelMode();
		}

		private void FindReplaceForm_KeyDown(object sender, KeyEventArgs e)
		{
			controlpressed = e.Control;
			shiftpressed = e.Shift;

			editbutton.Enabled = (resultslist.SelectedIndex > -1);
			deletebutton.Enabled = (resultslist.SelectedIndex > -1);
		}

		private void FindReplaceForm_KeyUp(object sender, KeyEventArgs e)
		{
			controlpressed = e.Control;
			shiftpressed = e.Shift;

			editbutton.Enabled = (resultslist.SelectedIndex > -1);
			deletebutton.Enabled = (resultslist.SelectedIndex > -1);
		}

		private void editbutton_Click(object sender, EventArgs e)
		{
			FindReplaceObject[] items = GetSelection();
			if(items.Length > 0)
			{
				suppressevents = true;
				finder.EditObjects(items);
				suppressevents = false;
				resultslist_SelectedIndexChanged(sender, e);
				
				General.Interface.RedrawDisplay();
			}
		}

		private void deletebutton_Click(object sender, EventArgs e)
		{
			FindReplaceObject[] items = GetSelection();
			if(items.Length > 0)
			{
				suppressevents = true;
				finder.DeleteObjects(items);
				foreach(FindReplaceObject obj in items)
				{
					resultslist.Items.Remove(obj);
				}
				suppressevents = false;
				resultslist_SelectedIndexChanged(sender, e);
				
				General.Interface.RedrawDisplay();
			}
		}

		private void FindReplaceForm_HelpRequested(object sender, HelpEventArgs hlpevent)
		{
			General.ShowHelp("e_findreplace.html");
		}
		
		#endregion

		#region ================== Methods

		public void Show(Form owner, FindReplaceMode mode)
		{
			this.mode = mode;
			
			searchtypes.Items.Clear();
			foreach(FindReplaceType t in findtypeslist)
			{
				if(t.DetermineVisiblity())
				{
					searchtypes.Items.Add(t);
				}
			}
			
			for(int i = 0; i < searchtypes.Items.Count; i++)
			{
				if(searchtypes.Items[i] == newfinder)
					searchtypes.SelectedIndex = i;
			}
			
			if(searchtypes.SelectedIndex < 0) searchtypes.SelectedIndex = 0;
			
			resultspanel.Visible = false;
			this.Size = new Size(this.Width, this.Height - this.ClientSize.Height + resultspanel.Top);

			base.Show(owner);
		}

		new public void Hide()
		{
			base.Hide();
			
			resultslist.Items.Clear();
		}
		
		internal FindReplaceObject[] GetSelection()
		{
			FindReplaceObject[] list = new FindReplaceObject[resultslist.SelectedItems.Count];
			int index = 0;
			foreach(object obj in resultslist.SelectedItems)
			{
				list[index++] = (FindReplaceObject)obj;
			}
			return list;
		}
		
		#endregion

	}
}
