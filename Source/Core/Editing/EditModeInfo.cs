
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
using System.Diagnostics;
using System.Drawing;
using System.IO;
using CodeImp.DoomBuilder.Actions;
using CodeImp.DoomBuilder.Plugins;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.VisualModes;

#endregion

namespace CodeImp.DoomBuilder.Editing
{
	internal class EditModeInfo : IComparable<EditModeInfo>
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		private Plugin plugin;
		private readonly Type type;
		private readonly EditModeAttribute attribs;
		
		private readonly BeginActionAttribute switchactionattr;
		private ActionDelegate switchactiondel;

		private readonly Image buttonimage;
		private readonly string buttondesc;
		private readonly int buttonorder = int.MaxValue;

		private bool isdisposed;
		
		#endregion

		#region ================== Properties

		public Plugin Plugin { get { return plugin; } }
		public Type Type { get { return type; } }
		public bool IsOptional { get { return ((switchactionattr != null) || (buttonimage != null)) && attribs.Optional; } }
		public BeginActionAttribute SwitchAction { get { return switchactionattr; } }
		public Image ButtonImage { get { return buttonimage; } }
		public string ButtonDesc { get { return buttondesc; } }
		public EditModeAttribute Attributes { get { return attribs; } }
		
		#endregion

		#region ================== Constructor / Disposer

		public EditModeInfo(Plugin plugin, Type type, EditModeAttribute attr)
		{
			this.plugin = plugin;
			this.type = type;
			this.attribs = attr;
			
			if(!string.IsNullOrEmpty(attribs.SwitchAction))
				switchactionattr = new BeginActionAttribute(attribs.SwitchAction);
			
			if(!string.IsNullOrEmpty(attr.ButtonImage))
			{
				using(Stream stream = plugin.GetResourceStream(attr.ButtonImage))
				{
					if(stream != null)
					{
						buttonimage = Image.FromStream(stream);
						buttondesc = attr.DisplayName + (attribs.IsDeprecated ? " (deprecated)" : "");
						buttonorder = attr.ButtonOrder;
					}
				}
			}
			
			GC.SuppressFinalize(this);
		}

		public void Dispose()
		{
			if(!isdisposed)
			{
				UnbindSwitchAction();
				if(buttonimage != null) buttonimage.Dispose();

				plugin = null;

				isdisposed = true;
			}
		}
		
		#endregion

		#region ================== Methods
		
		public void BindSwitchAction()
		{
			if(!isdisposed && plugin != null && (switchactiondel == null) && (switchactionattr != null))
			{
				switchactiondel = UserSwitchToMode;
				General.Actions.BindBeginDelegate(plugin.Assembly, switchactiondel, switchactionattr);
			}
		}
		
		public void UnbindSwitchAction()
		{
			if(switchactiondel != null && plugin != null)
			{
				General.Actions.UnbindBeginDelegate(plugin.Assembly, switchactiondel, switchactionattr);
				switchactiondel = null;
			}
		}
		
		public void UserSwitchToMode()
		{
			if(General.Map != null && General.Editing != null && !General.Editing.IsDisposed)
			{
				EditMode currentmode = General.Editing.Mode;
				if(currentmode == null)
				{
					General.WriteLogLine("Ignored edit-mode shortcut because no editing mode is active.");
					return;
				}

				if(type != currentmode.GetType())
				{
					if(currentmode.Attributes.Volatile && this.attribs.Volatile)
					{
						General.Editing.CancelVolatileMode();
					}
					
					Stopwatch visualentrywatch = (typeof(VisualMode).IsAssignableFrom(type) ? Stopwatch.StartNew() : null);

					EditMode newmode = General.Editing.TakeCachedVisualMode(type)
						?? plugin.CreateObject<EditMode>(type);

					if(newmode != null) General.Editing.ChangeMode(newmode);
					if(visualentrywatch != null)
						General.WriteLogLine("Visual Mode entry timing: " + visualentrywatch.ElapsedMilliseconds + " ms");
				}
				else if(currentmode is VisualMode)
				{
					General.Editing.ReturnToPreviousClassicMode();
				}
				else if(General.Editing.Mode is ClassicMode && General.Settings.SwitchViewModes)
				{
					ClassicMode.SetViewMode(General.Map.Renderer2D.ViewMode == ViewMode.FloorTextures ? ViewMode.CeilingTextures : ViewMode.FloorTextures);
				}
			}
		}
		
		public void SwitchToMode()
		{
			if(General.Map != null)
			{
				Stopwatch visualentrywatch = (typeof(VisualMode).IsAssignableFrom(type) ? Stopwatch.StartNew() : null);

				EditMode newmode = General.Editing.TakeCachedVisualMode(type)
					?? plugin.CreateObject<EditMode>(type);

				if(newmode != null) General.Editing.ChangeMode(newmode);
				if(visualentrywatch != null)
					General.WriteLogLine("Visual Mode entry timing: " + visualentrywatch.ElapsedMilliseconds + " ms");
			}
		}

		public void SwitchToMode(object[] args)
		{
			if(General.Map != null)
			{
				Stopwatch visualentrywatch = (typeof(VisualMode).IsAssignableFrom(type) ? Stopwatch.StartNew() : null);

				EditMode newmode = plugin.CreateObjectA<EditMode>(type, args);

				if(!General.Editing.ChangeMode(newmode))
				{
					newmode.Dispose();
				}
				if(visualentrywatch != null)
					General.WriteLogLine("Visual Mode entry timing: " + visualentrywatch.ElapsedMilliseconds + " ms");
			}
		}
		
		public override string ToString()
		{
			return attribs.DisplayName;
		}

		public int CompareTo(EditModeInfo other)
		{
			if(this.buttonorder > other.buttonorder) return 1;
			if(this.buttonorder < other.buttonorder) return -1;
			return 0;
		}
		
		#endregion
	}
}
