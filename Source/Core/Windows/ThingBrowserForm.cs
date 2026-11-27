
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
	public partial class ThingBrowserForm : DelayedForm
	{
		private int selectedtype;
		
		public int SelectedType { get { return selectedtype; } }
		
		public ThingBrowserForm(int type)
		{
			InitializeComponent();

			thingslist.Setup();

			thingslist.SelectType(type);
		}

		public static int BrowseThing(IWin32Window owner, int type)
		{
			ThingBrowserForm f = new ThingBrowserForm(type);
			if(f.ShowDialog(owner) == DialogResult.OK) type = f.SelectedType;
			f.Dispose();
			return type;
		}
		
		private void apply_Click(object sender, EventArgs e)
		{
			selectedtype = thingslist.GetResult(selectedtype);

			this.DialogResult = DialogResult.OK;
			this.Close();
		}

		private void cancel_Click(object sender, EventArgs e)
		{
			this.DialogResult = DialogResult.Cancel;
			this.Close();
		}

		private void thingslist_OnTypeDoubleClicked()
		{
			apply_Click(this, EventArgs.Empty);
		}

		private void ThingBrowserForm_Shown(object sender, EventArgs e)
		{
			thingslist.FocusTextbox();
		}
	}
}