#region ================== Namespaces

using System;
using System.Linq;
using System.Windows.Forms;

#endregion

namespace CodeImp.DoomBuilder.Windows
{
	public partial class ThingMultipleBrowserForm : DelayedForm
	{
		private int[] selectedtypes;

		public int[] SelectedTypes { get { return selectedtypes; } }

		public ThingMultipleBrowserForm(int[] types)
		{
			InitializeComponent();

			thingslist.Setup();

			thingslist.SelectMultipleTypes(types);
		}

		public static int[] BrowseThings(IWin32Window owner, int[] type)
		{
			ThingMultipleBrowserForm f = new ThingMultipleBrowserForm(type);
			if (f.ShowDialog(owner) == DialogResult.OK) type = f.SelectedTypes;
			f.Dispose();
			return type;
		}

		private void apply_Click(object sender, EventArgs e)
		{
			selectedtypes = thingslist.GetMultiResult(selectedtypes);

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

		private void ThingMultipleBrowserForm_Shown(object sender, EventArgs e)
		{
			thingslist.FocusTextbox();
		}
	}
}