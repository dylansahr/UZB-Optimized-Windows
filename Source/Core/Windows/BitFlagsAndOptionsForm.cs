#region ================== Namespaces

using System;
using System.Drawing;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Config;

#endregion

namespace CodeImp.DoomBuilder.Windows
{
	public partial class BitFlagsAndOptionsForm : DelayedForm
	{
		#region ================== Variables

		private bool blockupdate;
		private int value;

		#endregion

		#region ================== Properties

		public int Value { get { return value; } }

		#endregion

		#region ================== Constructor

		public BitFlagsAndOptionsForm()
		{
			InitializeComponent();
		}

		#endregion

		#region ================== Events

		private void flagsbox_CheckedChanged(object sender, EventArgs e)
		{
			if(!blockupdate)
			{
				blockupdate = true;

				CheckBox thisbox = (sender as CheckBox);

				if(thisbox.Checked)
				{
					foreach(CheckBox b in flags.Checkboxes)
					{
						if(b != thisbox)
						{
							if((int)b.Tag == 0 || (int)thisbox.Tag == 0 || (((int)b.Tag & (int)thisbox.Tag) != 0))
							{
								b.Checked = false;
							}
						}
					}
				}

				blockupdate = false;
			}
		}

		private void optionsbox_CheckedChanged(object sender, EventArgs e)
		{
			if(!blockupdate)
			{
				blockupdate = true;

				CheckBox thisbox = (sender as CheckBox);

				if(thisbox.Checked)
				{
					foreach(CheckBox b in options.Checkboxes)
					{
						if(b != thisbox)
						{
							b.Checked = false;
						}
					}
				}

				blockupdate = false;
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
			{
				if(b.Checked)
				{
					value = (int)b.Tag;
					break;
				}
			}

			foreach(CheckBox b in flags.Checkboxes) if(b.Checked) value |= (int)b.Tag;

			DialogResult = DialogResult.OK;
			this.Close();
		}

		#endregion

		#region ================== Methods

		public void Setup(EnumList optionslist, EnumList flagslist, int value)
		{
			blockupdate = true;
			this.value = value;
			int optionsheight = options.Height;
			int flagsheight = flags.Height;
			int optionsvalue = value;

			foreach(EnumItem item in flagslist)
			{
				int flag = item.GetIntValue();
				CheckBox box = flags.Add(flag + ": " + item.Title, item.GetIntValue());

				box.CheckedChanged += flagsbox_CheckedChanged;

				if((value & (int)box.Tag) == (int)box.Tag)
				{
					box.Checked = true;
					optionsvalue -= (int)box.Tag;

					foreach(CheckBox b in flags.Checkboxes)
					{
						if(b != box)
						{
							if(((int)b.Tag == 0 && value != 0) || ((int)b.Tag & (int)box.Tag) != 0)
							{
								b.Checked = false;
							}
						}
					}
				}
			}

			foreach(EnumItem item in optionslist)
			{
				int option = item.GetIntValue();
				CheckBox box = options.Add(option + ": " + item.Title, item.GetIntValue());

				box.CheckedChanged += optionsbox_CheckedChanged;

				box.Checked = ((int)box.Tag == optionsvalue);
			}

			int optionsheightdiff = (optionsheight - options.GetHeight());
			int flagsheightdiff = (flagsheight - flags.GetHeight());
			groupoptions.Height -= optionsheightdiff;
			groupflags.Location = new Point(groupflags.Location.X, groupflags.Location.Y - optionsheightdiff);
			groupflags.Height -= flagsheightdiff;
			this.Height -= optionsheightdiff + flagsheightdiff;
			int targetwidth = Math.Max(options.GetWidth(), flags.GetWidth());
			if(targetwidth > options.Width) this.Width += (targetwidth - options.Width);

			blockupdate = false;
		}

		public static int ShowDialog(IWin32Window owner, EnumList options, EnumList flags, int value)
		{
			int result = value;
			BitFlagsAndOptionsForm f = new BitFlagsAndOptionsForm();
			f.Setup(options, flags, value);
			if(f.ShowDialog(owner) == DialogResult.OK) result = f.Value;
			f.Dispose();
			return result;
		}

		#endregion
	}
}
