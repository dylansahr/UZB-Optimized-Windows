#region === Copyright (c) 2010 Pascal van der Heiden ===

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Windows;
using System.IO;

#endregion

namespace CodeImp.DoomBuilder.USDF
{
	public partial class MainForm : DelayedForm
	{
		#region ================== Constants
		
		#endregion
		
		#region ================== Variables
		
		private Point lastposition;
		private Size lastsize;
		
		#endregion
		
		#region ================== Properties
		
		#endregion
		
		#region ================== Constructor / Destructor
		
		public MainForm()
		{
			InitializeComponent();
			
			MemoryStream s = General.Map.GetLumpData("DIALOGUE");
			if(s != null)
			{
				
			}
		}
		
		#endregion
		
		#region ================== Methods
		
		public void SaveData()
		{
		}
		
		#endregion
		
		#region ================== Events
		
		private void MainForm_Load(object sender, EventArgs e)
		{
			this.SuspendLayout();
			this.Location = new Point(General.Settings.ReadPluginSetting("mainwindow.positionx", this.Location.X),
									  General.Settings.ReadPluginSetting("mainwindow.positiony", this.Location.Y));
			this.Size = new Size(General.Settings.ReadPluginSetting("mainwindow.sizewidth", this.Size.Width),
								 General.Settings.ReadPluginSetting("mainwindow.sizeheight", this.Size.Height));
			this.WindowState = (FormWindowState)General.Settings.ReadPluginSetting("mainwindow.windowstate", (int)FormWindowState.Normal);
			this.ResumeLayout(true);
			
			if(this.WindowState == FormWindowState.Normal)
			{
				lastposition = this.Location;
				lastsize = this.Size;
			}
		}
		
		private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
		{
			int windowstate;
			
			if(this.WindowState != FormWindowState.Minimized)
				windowstate = (int)this.WindowState;
			else
				windowstate = (int)FormWindowState.Normal;
			
			General.Settings.WritePluginSetting("mainwindow.positionx", lastposition.X);
			General.Settings.WritePluginSetting("mainwindow.positiony", lastposition.Y);
			General.Settings.WritePluginSetting("mainwindow.sizewidth", lastsize.Width);
			General.Settings.WritePluginSetting("mainwindow.sizeheight", lastsize.Height);
			General.Settings.WritePluginSetting("mainwindow.windowstate", windowstate);
			
			SaveData();
		}
		
		private void MainForm_ResizeEnd(object sender, EventArgs e)
		{
			if(this.WindowState == FormWindowState.Normal)
			{
				lastposition = this.Location;
				lastsize = this.Size;
			}
		}
		
		private void MainForm_Move(object sender, EventArgs e)
		{
			if(this.WindowState == FormWindowState.Normal)
			{
				lastposition = this.Location;
				lastsize = this.Size;
			}
		}
		
		#endregion
	}
}