using System;
using System.Windows.Forms;

namespace CodeImp.DoomBuilder.Controls
{
	internal partial class HintsPanel : UserControl
	{
		public HintsPanel() 
		{
			InitializeComponent();
			hints.Clear();
		}

		internal void SetHints(string hintsText) 
		{
			hints.Clear();
			hints.SelectedRtf = hintsText;
		}

		internal void ClearHints() 
		{
			hints.Clear();
		}

		private void hints_Enter(object sender, EventArgs e) 
		{
			label1.Focus();
		}
	}
}
