using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace CodeImp.DoomBuilder.Windows
{
	public partial class FlagsForm : DelayedForm
	{
		#region ================== Variables

		private string value;
		private IDictionary<string, string> flagdefs;

		#endregion

		#region ================== Properties

		public string Value { get { return value; } }

		#endregion

		#region ================== Methods

		public FlagsForm()
		{
			InitializeComponent();
		}

		public void Setup(string value, IDictionary<string, string> inflags)
		{
			this.value = value;
			flagdefs = inflags;

			int flagswidth = flags.Width;
			int flagsheight = flags.Height;

			flags.Columns = Math.Max(1, flagdefs.Count / 8);

			foreach(KeyValuePair<string, string> tf in flagdefs)
			{
				CheckBox cb = flags.Add(tf.Value, tf.Key);
				cb.ThreeState = true;
				cb.CheckState = CheckState.Indeterminate;
			}

			int newflagswidth = flags.GetWidth();
			int newflagsheight = flags.GetHeight();

			if(flagswidth < newflagswidth) this.Width += (newflagswidth - flagswidth);
			if(flagsheight < newflagsheight) this.Height += (newflagsheight - flagsheight);

			if(!string.IsNullOrEmpty(value.Trim()))
			{
				foreach(string s in value.Split(','))
				{
					string str = s.Trim();

					CheckState setflag = CheckState.Checked;
					if(str.StartsWith("!"))
					{
						setflag = CheckState.Unchecked;
						str = str.Substring(1, str.Length - 1);
					}

					if(!flagdefs.ContainsKey(str)) continue;

					foreach(CheckBox c in flags.Checkboxes)
					{
						if(c.Text == flagdefs[str]) c.CheckState = setflag;
					}
				}
			}
		}

		public static string ShowDialog(IWin32Window owner, string value, IDictionary<string, string> inflags)
		{
			string result = value;
			FlagsForm f = new FlagsForm();
			f.Setup(value, inflags);
			if(f.ShowDialog(owner) == DialogResult.OK) result = f.Value;
			f.Dispose();
			return result;
		}

		#endregion


		private void apply_Click(object sender, EventArgs e)
		{
			value = "";

			foreach(CheckBox c in flags.Checkboxes)
			{
				if(c.CheckState == CheckState.Indeterminate) continue;

				foreach(KeyValuePair<string, string> lf in flagdefs)
				{
					if(lf.Value == c.Text)
					{
						if(!string.IsNullOrEmpty(value)) value += ",";
						value += (c.CheckState == CheckState.Unchecked ? "!" + lf.Key : lf.Key);
					}
				}
			}

			DialogResult = DialogResult.OK;
			this.Close();
		}

		private void cancel_Click(object sender, EventArgs e)
		{
			DialogResult = DialogResult.Cancel;
			this.Close();
		}
	}
}
