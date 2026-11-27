using System;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Windows;

namespace CodeImp.DoomBuilder.BuilderEffects
{
	public partial class MenusForm : Form
	{
		public MenusForm() 
		{
			InitializeComponent();
		}

		private void InvokeTaggedAction(object sender, EventArgs e) 
		{
			General.Interface.InvokeTaggedAction(sender, e);
		}

		public void Register() 
		{
			General.Interface.BeginToolbarUpdate();

#if MONO_WINFORMS
			menuStrip.Items.Clear();
			toolStrip.Items.Clear();
			stripimport.DropDownItems.Clear();
			stripmodes.DropDownItems.Clear();
#endif

			General.Interface.AddModesMenu(menujitter, "002_modify");
			General.Interface.AddModesButton(buttonjitter, "002_modify");
			General.Interface.AddModesMenu(menusectorflatshading, "002_modify");
			General.Interface.AddModesButton(buttonsectorflatshading, "002_modify");
			General.Interface.AddMenu(toolStripMenuItem1, MenuSection.FileImport);

			General.Interface.EndToolbarUpdate();
		}

		public void Unregister() 
		{
			General.Interface.BeginToolbarUpdate();

			General.Interface.RemoveMenu(menujitter);
			General.Interface.RemoveButton(buttonjitter);
			General.Interface.RemoveMenu(menusectorflatshading);
			General.Interface.RemoveButton(buttonsectorflatshading);
			General.Interface.RemoveMenu(toolStripMenuItem1);

			General.Interface.EndToolbarUpdate();
		}
	}
}
