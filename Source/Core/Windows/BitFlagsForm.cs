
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
using CodeImp.DoomBuilder.Config;

#endregion

namespace CodeImp.DoomBuilder.Windows
{
	public partial class BitFlagsForm : DelayedForm
	{
		#region ================== Variables

		private bool setup;
		private int value;
		
		#endregion

		#region ================== Properties

		public int Value { get { return value; } }

		#endregion
		
		#region ================== Constructor

		public BitFlagsForm()
		{
			InitializeComponent();
		}

		#endregion

		#region ================== Events

		private void box_CheckedChanged(object sender, EventArgs e)
		{
			if(!setup)
			{
				setup = true;

				CheckBox thisbox = (sender as CheckBox);
				
				if(thisbox.Checked)
				{
					foreach(CheckBox b in options.Checkboxes)
					{
						if(b != thisbox && b.Tag is int flag)
						{
							if(flag == 0 || (int)thisbox.Tag == 0 || (flag & (int)thisbox.Tag) != 0)
							{
								b.Checked = false;
							}
						}
					}
				}

				setup = false;
			}
		}
		
		private void cancel_Click(object sender, EventArgs e)
		{
			DialogResult = DialogResult.Cancel;
			this.Close();
		}

		private void apply_Click(object sender, EventArgs e)
		{
			this.value = 0;
			
			foreach(CheckBox b in options.Checkboxes)
				if(b.Checked && b.Tag is int flag) value |= flag;
			
			DialogResult = DialogResult.OK;
			this.Close();
		}

		#endregion

		#region ================== Methods
		
		public void Setup(EnumList flags, int value)
		{
			setup = true;
			this.value = value;
			int optionsheight = options.Height;
			
			foreach(EnumItem item in flags)
			{
				int flag = item.GetIntValue();
				CheckBox box = options.Add(flag + ": " + item.Title, item.GetIntValue());
				
				box.CheckedChanged += box_CheckedChanged;

				if((value & (int)box.Tag) == (int)box.Tag)
				{
					box.Checked = true;
					
					foreach(CheckBox b in options.Checkboxes)
					{
						if(b != box && b.Tag is int otherFlag)
						{
							if((otherFlag == 0 && value != 0) || (otherFlag & flag) != 0)
							{
								b.Checked = false;
							}
						}
					}
				}
			}

			this.Height -= (optionsheight - options.GetHeight());
			int targetwidth = options.GetWidth();
			if(targetwidth > options.Width) this.Width += (targetwidth - options.Width);

			setup = false;
		}

		internal CheckBox AddOption(string title, bool isChecked)
		{
			int previousHeight = options.GetHeight();
			CheckBox box = options.Add(title, null);
			box.Checked = isChecked;
			Height += options.GetHeight() - previousHeight;
			Width += Math.Max(0, options.GetWidth() - options.Width);
			return box;
		}

		public static int ShowDialog(IWin32Window owner, EnumList flags, int value)
		{
			int result = value;
			BitFlagsForm f = new BitFlagsForm();
			f.Setup(flags, value);
			if(f.ShowDialog(owner) == DialogResult.OK) result = f.Value;
			f.Dispose();
			return result;
		}
		
		#endregion
	}
}
