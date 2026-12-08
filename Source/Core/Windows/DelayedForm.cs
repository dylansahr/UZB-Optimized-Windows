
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
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Actions;
using Action = CodeImp.DoomBuilder.Actions.Action;

#endregion


namespace CodeImp.DoomBuilder.Windows
{
	public class DelayedForm : ThemedForm
	{
		protected readonly string configname;

		protected override bool PaintBeforeShowing => !(this is MainForm) &&
			TopLevel && (base.PaintBeforeShowing || Opacity < 1.0);
		protected override double OpacityAfterPaint => 1.0;
		
		protected DelayedForm()
		{
			if(!(this is MainForm))
			{
				this.KeyPreview = true;
				this.KeyUp += OnKeyUp;
			}

			if(LicenseManager.UsageMode != LicenseUsageMode.Designtime)
			{
				configname = this.GetType().Name.ToLowerInvariant();
				General.Actions.BindMethods(this);
			}
		}

		protected override void OnLoad(EventArgs e)
		{
			base.OnLoad(e);

			if(this.DesignMode) return;
			
			this.SuspendLayout();

			if(this.FormBorderStyle == FormBorderStyle.Sizable || this.FormBorderStyle == FormBorderStyle.SizableToolWindow)
			{
				this.Size = new Size(General.Settings.ReadSetting("windows." + configname + ".sizewidth", this.Size.Width),
									 General.Settings.ReadSetting("windows." + configname + ".sizeheight", this.Size.Height));
			}

			Point? validlocation = null;
			Point location = new Point(General.Settings.ReadSetting("windows." + configname + ".positionx", int.MaxValue),
									   General.Settings.ReadSetting("windows." + configname + ".positiony", int.MaxValue));

			if(location.X < int.MaxValue && location.Y < int.MaxValue)
			{
				Rectangle bounds = new Rectangle(location, this.Size);
				bounds.Inflate(16, 16);
				if(SystemInformation.VirtualScreen.IntersectsWith(bounds)) validlocation = location;
			}

			if(!validlocation.HasValue && !(this is MainForm))
			{
				validlocation = new Point(General.MainWindow.Location.X + General.MainWindow.Width / 2 - this.Width / 2,
										  General.MainWindow.Location.Y + General.MainWindow.Height / 2 - this.Height / 2);
			}

			if(!validlocation.HasValue)
			{
				this.StartPosition = FormStartPosition.CenterParent;
			}
			else
			{
				this.StartPosition = FormStartPosition.Manual;
				this.Location = validlocation.Value;
			}

			if(this.MaximizeBox)
			{
				int state = General.Settings.ReadSetting("windows." + configname + ".windowstate", (int)FormWindowState.Normal);
				this.WindowState = state == (int)FormWindowState.Maximized ? FormWindowState.Maximized : FormWindowState.Normal;
			}

			this.ResumeLayout();
		}

		protected override void OnClosing(CancelEventArgs e)
		{
			if(e.Cancel) return;
			
			base.OnClosing(e);
			if(!e.Cancel) SaveWindowPlacement();
		}

		internal void SaveWindowPlacement()
		{
			string setting = "windows." + configname;
			if(this.MaximizeBox)
			{
				FormWindowState state = this.WindowState == FormWindowState.Maximized ? FormWindowState.Maximized : FormWindowState.Normal;
				General.Settings.WriteSetting(setting + ".windowstate", (int)state);
			}

			Rectangle bounds = this.WindowState == FormWindowState.Normal ? this.Bounds : this.RestoreBounds;
			if(bounds.Width <= 0 || bounds.Height <= 0) return;
			
			if(this.FormBorderStyle == FormBorderStyle.Sizable || this.FormBorderStyle == FormBorderStyle.SizableToolWindow)
			{
				General.Settings.WriteSetting(setting + ".sizewidth", bounds.Width);
				General.Settings.WriteSetting(setting + ".sizeheight", bounds.Height);
			}

			General.Settings.WriteSetting(setting + ".positionx", bounds.X);
			General.Settings.WriteSetting(setting + ".positiony", bounds.Y);
		}

		private void OnKeyUp(object sender, KeyEventArgs e)
		{
			e.Handled = (Form.ActiveForm == this && ProcessSaveScreenshotAction((int)e.KeyData));
			if(e.Handled) e.SuppressKeyPress = true;
		}

		private static bool ProcessSaveScreenshotAction(int key)
		{
			Action[] actions = General.Actions.GetActionsByKey(key);
			foreach(Action action in actions) 
			{
				if(action.ShortName == "savescreenshot" || action.ShortName == "saveeditareascreenshot")
				{
					General.Actions.InvokeAction(action.Name);
					return true;
				}
			}

			return false;
		}

		[EndAction("savescreenshot", BaseAction = true)]
		internal void SaveScreenshot() 
		{
			if(Form.ActiveForm == this) General.MainWindow.SaveScreenshot(false);
		}

		[EndAction("saveeditareascreenshot", BaseAction = true)]
		internal void SaveEditAreaScreenshot() 
		{
			if(Form.ActiveForm == this) General.MainWindow.SaveScreenshot(true);
		}
	}
}
