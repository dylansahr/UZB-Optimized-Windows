using System;
using System.Windows.Forms;

namespace CodeImp.DoomBuilder.SoundPropagationMode
{
	public partial class MenusForm : Form
	{
		public ToolStripButton ColorConfiguration { get { return colorconfiguration; } }

		public MenusForm()
		{
			InitializeComponent();
		}

		private void InvokeTaggedAction(object sender, EventArgs e)
		{
			General.Interface.InvokeTaggedAction(sender, e);
		}
	}
}
