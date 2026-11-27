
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
using CodeImp.DoomBuilder.Config;

#endregion

namespace CodeImp.DoomBuilder.Controls
{
	public partial class ActionSelectorControl : UserControl
	{
		public event EventHandler ValueChanges;
		
		private List<GeneralizedCategory> generalizedcategories;
		private List<GeneralizedOption> generalizedoptions;
		private bool controlpressed;
		private readonly Dictionary<int, int> itemindices;
		private readonly Timer valuechangetimer;
		
		private const string NUMBER_SEPERATOR = "\t";
		
		public bool Empty { get { return (number.Text.Length == 0); } set { if(value) number.Text = ""; } }
		public int Value { get { return GetValue(); } set { number.Text = value.ToString(); } }
		public List<GeneralizedCategory> GeneralizedCategories { get { return generalizedcategories; } set { generalizedcategories = value; } }
		public List<GeneralizedOption> GeneralizedOptions { get { return generalizedoptions; } set { generalizedoptions = value; } }
		
		public ActionSelectorControl()
		{
			InitializeComponent();
			itemindices = new Dictionary<int, int>();
			valuechangetimer = new Timer { Interval = 120 };
			valuechangetimer.Tick += valuechangetimer_Tick;
			number.Leave += number_Leave;
			Disposed += ActionSelectorControl_Disposed;
			number.MouseWheel += number_OnMouseWheel;
		}

		public int GetValue()
		{
			int val = 0;

			if(number.Text.Length > 0)
			{
				try
				{
					val = Convert.ToInt32(number.Text);
				}
				catch(Exception) { }
			}
			
			return val;
		}

		public void ClearInfo()
		{
			list.Items.Clear();
			itemindices.Clear();
		}
		
		public void AddInfo(INumberedTitle[] infolist)
		{
			int firstindex = list.Items.Count;
			list.Items.AddRange(infolist);
			for(int i = 0; i < infolist.Length; i++)
				if(!itemindices.ContainsKey(infolist[i].Index))
					itemindices.Add(infolist[i].Index, firstindex + i);
		}

		private void ActionSelectorControl_Resize(object sender, EventArgs e)
		{
			list.Width = ClientRectangle.Width - list.Left;
			ClientSize = new Size(ClientSize.Width, list.Height);
		}

		private void ActionSelectorControl_Layout(object sender, LayoutEventArgs e)
		{
			ActionSelectorControl_Resize(sender, e);
		}

		private void list_DrawItem(object sender, DrawItemEventArgs e)
		{
			Brush displaybrush = SystemBrushes.WindowText;
			Brush backbrush = SystemBrushes.Window;
			string displayname = string.Empty;

			if(!this.DesignMode)
			{
				if(e.Index < 0)
				{
					displaybrush = new SolidBrush(SystemColors.GrayText);
					backbrush = new SolidBrush(SystemColors.Window);

					int intnumber;
					int.TryParse(number.Text, out intnumber);

					if(number.Text.Length == 0)
						displayname = "";
					else if(intnumber == 0)
						displayname = "None";
					else if((generalizedcategories != null) && GameConfiguration.IsGeneralized(intnumber, generalizedcategories))
						displayname = "Generalized (" + General.Map.Config.GetGeneralizedActionCategory(intnumber) + ")";
					else if((generalizedoptions != null) && GameConfiguration.IsGeneralizedSectorEffect(intnumber, generalizedoptions))
						displayname = General.Map.Config.GetGeneralizedSectorEffectName(intnumber);
					else
						displayname = "Unknown";
				}
				else if((e.State & DrawItemState.ComboBoxEdit) != 0)
				{
					INumberedTitle item = (INumberedTitle)list.Items[e.Index];
					displayname = item.Title.Trim();

					if(item.Index == 0)
					{
						displaybrush = new SolidBrush(SystemColors.GrayText);
						backbrush = new SolidBrush(SystemColors.Window);
					}
					else
					{
						displaybrush = new SolidBrush(list.ForeColor);
						backbrush = new SolidBrush(SystemColors.Window);
					}
				}
				else
				{
					INumberedTitle item = (INumberedTitle)list.Items[e.Index];
					displayname = item.Index + NUMBER_SEPERATOR + item.Title;

					if((e.State & DrawItemState.Focus) != 0)
					{
						displaybrush = new SolidBrush(SystemColors.HighlightText);
						backbrush = new SolidBrush(SystemColors.Highlight);
					}
					else
					{
						displaybrush = new SolidBrush(list.ForeColor);
						backbrush = new SolidBrush(SystemColors.Window);
					}
				}
			}

			e.Graphics.FillRectangle(backbrush, e.Bounds);
			e.Graphics.DrawString(displayname, list.Font, displaybrush, e.Bounds.X, e.Bounds.Y);

			if(!this.DesignMode)
			{
				backbrush.Dispose();
				displaybrush.Dispose();
			}
		}

		private void list_DropDownClosed(object sender, EventArgs e)
		{
			number.SelectAll();
			number.Focus();
		}

		private void number_TextChanged(object sender, EventArgs e)
		{
			int itemindex = -1;

			if(number.Text.Length > 0)
			{
				int enteredvalue;
				if(int.TryParse(number.Text, out enteredvalue))
				{
					int foundindex;
					if(itemindices.TryGetValue(enteredvalue, out foundindex)) itemindex = foundindex;
				}
			}

			if(list.SelectedIndex != itemindex)
			{
				list.SelectedIndex = itemindex;
				list.Invalidate();
			}
			else if(itemindex == -1)
			{
				list.Invalidate();
			}

			if(number.Focused)
			{
				valuechangetimer.Stop();
				valuechangetimer.Start();
			}
			else
			{
				RaiseValueChanges();
			}
		}

		private void valuechangetimer_Tick(object sender, EventArgs e)
		{
			valuechangetimer.Stop();
			RaiseValueChanges();
		}

		private void number_Leave(object sender, EventArgs e)
		{
			if(!valuechangetimer.Enabled) return;
			valuechangetimer.Stop();
			RaiseValueChanges();
		}

		private void RaiseValueChanges()
		{
			if(ValueChanges != null) ValueChanges(this, EventArgs.Empty);
		}

		private void ActionSelectorControl_Disposed(object sender, EventArgs e)
		{
			valuechangetimer.Dispose();
		}

		private void number_KeyDown(object sender, KeyEventArgs e)
		{
			controlpressed = e.Control;

			if(e.KeyData == (Keys.Control | Keys.A))
			{
				number.SelectAll();
				e.SuppressKeyPress = true;
				return;
			}

			if(controlpressed && ((e.KeyCode == Keys.X) || (e.KeyCode == Keys.C) || (e.KeyCode == Keys.V))) return;

			if(e.KeyCode == Keys.Down)
			{
				if(list.SelectedIndex > 0)
				{
					list.SelectedIndex--;
					list_SelectionChangeCommitted(list, EventArgs.Empty);
				}
				e.Handled = true;
				return;
			}
			if(e.KeyCode == Keys.Up) 
			{
				if(list.SelectedIndex < list.Items.Count - 1)
				{
					list.SelectedIndex++;
					list_SelectionChangeCommitted(list, EventArgs.Empty);
				}
				e.Handled = true;
				return;
			}

			if(((e.KeyValue < 48) || (e.KeyValue > 57)) &&
			   (e.KeyCode != Keys.Back) && (e.KeyCode != Keys.Left) &&
			   (e.KeyCode != Keys.Right) && (e.KeyCode != Keys.Delete))
			{
				e.Handled = true;
			}
		}

		private void number_KeyPress(object sender, KeyPressEventArgs e)
		{
			if(controlpressed && ((e.KeyChar == '\u0018') || (e.KeyChar == '\u0003') || (e.KeyChar == '\u0016'))) return;
			
			if(((e.KeyChar < 48) || (e.KeyChar > 57)) && (e.KeyChar != 8))
			{
				e.Handled = true;
			}
		}

		private void number_OnMouseWheel(object sender, MouseEventArgs e) 
		{
			if(e.Delta < 0 && list.SelectedIndex > 0)
			{
				list.SelectedIndex--;
				list_SelectionChangeCommitted(list, EventArgs.Empty);
			}
			else if(e.Delta > 0 && list.SelectedIndex < list.Items.Count - 1)
			{
				list.SelectedIndex++;
				list_SelectionChangeCommitted(list, EventArgs.Empty);
			}
		}
		
		private void list_SelectionChangeCommitted(object sender, EventArgs e)
		{
			INumberedTitle item = (INumberedTitle)list.SelectedItem;
			number.Text = item.Index.ToString();
		}
	}
}
