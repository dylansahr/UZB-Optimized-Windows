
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

#endregion

namespace CodeImp.DoomBuilder.Windows
{
	public partial class TextEditForm : DelayedForm
	{
		public string Value { get { return textbox.Text; } set { textbox.Text = value; } }

		public TextEditForm()
		{
			InitializeComponent();
		}

		public static string ShowDialog(IWin32Window owner, string value)
		{
			TextEditForm f = new TextEditForm();
			f.Value = value;
			if(f.ShowDialog(owner) == DialogResult.OK) value = f.Value;
			f.Dispose();
			return value;
		}

		private void apply_Click(object sender, EventArgs e)
		{
			this.DialogResult = DialogResult.OK;
			this.Close();
		}

		private void cancel_Click(object sender, EventArgs e)
		{
			this.DialogResult = DialogResult.Cancel;
			this.Close();
		}

		private void TextEditForm_Activated(object sender, EventArgs e)
		{
			textbox.Focus();
		}
	}
}