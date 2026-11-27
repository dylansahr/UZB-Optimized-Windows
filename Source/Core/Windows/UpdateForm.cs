using System;

namespace CodeImp.DoomBuilder.Windows
{
	public partial class UpdateForm : DelayedForm
	{
		internal UpdateForm(Version version, bool caninstall)
		{
			InitializeComponent();
			Icon = General.MainWindow.Icon;
			label.Text = "Ultimate Zone Builder Optimized v" + version + " is available.";
			label2.Text = caninstall
				? "UZB installs the update after the editor closes."
				: "Choose where to save the Windows installer.";
			releasenotes.LinkClicked += (sender, e) => General.OpenWebsite(new Uri(WorkshopUpdateRelease.Page, "updates").AbsoluteUri);
		}
	}
}
