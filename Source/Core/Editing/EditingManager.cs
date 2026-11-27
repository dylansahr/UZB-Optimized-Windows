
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
using System.Collections.Generic;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Windows;
using CodeImp.DoomBuilder.Actions;
using CodeImp.DoomBuilder.Plugins;
using CodeImp.DoomBuilder.VisualModes;

#endregion

namespace CodeImp.DoomBuilder.Editing
{
	public sealed class EditingManager
	{
		#region ================== Constants
		
		#endregion
		
		#region ================== Variables
		
		private List<string> groups;
		
		private List<EditModeInfo> allmodes;
		
		private List<EditModeInfo> usedmodes;
		
		private EditMode mode;
		private EditMode newmode;
		private Type prevmode;
		private Type prevstablemode;
		private Type prevclassicmode;
		private bool disengaging;
		private VisualMode cachedvisualmode;
		private long cachedvisualmodeversion = -1;

		private bool isdisposed;
		
		#endregion
		
		#region ================== Properties
		
		internal List<EditModeInfo> ModesInfo { get { return allmodes; } }
		public EditMode Mode { get { return mode; } }
		public EditMode NewMode { get { return newmode; } }
		public Type PreviousMode { get { return prevmode; } }
		public Type PreviousStableMode { get { return prevstablemode; } }
		public Type PreviousClassicMode { get { return prevclassicmode; } }
		public bool IsDisposed { get { return isdisposed; } }
		
		#endregion
		
		#region ================== Constructor / Disposer
		
		internal EditingManager()
		{
			allmodes = new List<EditModeInfo>();
			usedmodes = new List<EditModeInfo>();
			groups = new List<string>();
			
			General.Actions.BindMethods(this);
			
			foreach(Plugin p in General.Plugins.Plugins)
			{
				Type[] editclasses = p.FindClasses(typeof(EditMode));
				foreach(Type t in editclasses)
				{
					EditModeAttribute[]  emattrs = (EditModeAttribute[])t.GetCustomAttributes(typeof(EditModeAttribute), false);
					foreach(EditModeAttribute a in emattrs)
					{
						EditModeInfo modeinfo = new EditModeInfo(p, t, a);
						allmodes.Add(modeinfo);
						
						if(!groups.Contains(modeinfo.Attributes.ButtonGroup))
							groups.Add(modeinfo.Attributes.ButtonGroup);
					}
				}
			}
			
			allmodes.Sort();
			groups.Sort();
			
			UpdateCurrentEditModes();
			
			GC.SuppressFinalize(this);
		}
		
		internal void Dispose()
		{
			if(!isdisposed)
			{
				General.Actions.UnbindMethods(this);
				
				DisposeCachedVisualMode();
				foreach(EditModeInfo i in allmodes) i.Dispose();
				
				isdisposed = true;
			}
		}
		
		#endregion

		#region ================== Switch Actions
		
		private void UnbindSwitchActions()
		{
			foreach(EditModeInfo emi in allmodes)
			{
				emi.UnbindSwitchAction();
			}
		}
		
		private void BindAvailableSwitchActions()
		{
			if(mode is VisualMode)
			{
				EditModeInfo info = GetEditModeInfo(mode.GetType());
				if(info != null) info.BindSwitchAction();
				else General.WriteLogLine("Unable to bind switch action for unavailable edit mode " + mode.GetType().Name + ".");
			}
			else
			{
				foreach(EditModeInfo emi in usedmodes)
				{
					emi.BindSwitchAction();
				}
			}
		}
		
		#endregion

		#region ================== Methods

		internal EditMode TakeCachedVisualMode(Type requestedtype)
		{
			if(cachedvisualmode == null) return null;

			if(General.Map != null && !cachedvisualmode.IsDisposed
				&& cachedvisualmode.GetType() == requestedtype
				&& cachedvisualmodeversion == General.Map.ChangeVersion)
			{
				VisualMode result = cachedvisualmode;
				cachedvisualmode = null;
				cachedvisualmodeversion = -1;
				General.WriteLogLine("Reusing unchanged Visual Mode geometry cache.");
				return result;
			}

			DisposeCachedVisualMode();
			return null;
		}

		private void CacheVisualMode(VisualMode visualmode)
		{
			if(visualmode == null || visualmode.IsDisposed || General.Map == null)
			{
				if(visualmode != null && !visualmode.IsDisposed) visualmode.Dispose();
				return;
			}

			DisposeCachedVisualMode();
			cachedvisualmode = visualmode;
			cachedvisualmodeversion = General.Map.ChangeVersion;
		}

		internal void DisposeCachedVisualMode()
		{
			VisualMode oldcache = cachedvisualmode;
			cachedvisualmode = null;
			cachedvisualmodeversion = -1;
			if(oldcache != null && !oldcache.IsDisposed) oldcache.Dispose();
		}
		
		public bool CancelVolatileMode()
		{
			if((General.Map != null) & (mode != null) && mode.Attributes.Volatile && !disengaging)
			{
				disengaging = true;
				General.Plugins.OnEditCancel();
				mode.OnCancel();
				return true;
			}
			else
			{
				return false;
			}
		}
		
		public bool DisengageVolatileMode()
		{
			if((General.Map != null) && (mode != null) && mode.Attributes.Volatile && !disengaging)
			{
				disengaging = true;
				ChangeMode(prevstablemode.Name);
				return true;
			}
			else
			{
				return false;
			}
		}
		
		internal EditModeInfo GetEditModeInfo(string editmodename)
		{
			foreach(EditModeInfo emi in usedmodes)
			{
				if(emi.Type.Name == editmodename) return emi;
			}
			
			return null;
		}
		
		internal EditModeInfo GetEditModeInfo(Type modetype)
		{
			foreach(EditModeInfo emi in usedmodes)
			{
				if(emi.Type == modetype) return emi;
			}
			
			return null;
		}

		public bool ReturnToPreviousClassicMode()
		{
			EditModeInfo target = null;
			if(prevclassicmode != null) target = GetEditModeInfo(prevclassicmode);
			if(target == null && prevstablemode != null && typeof(ClassicMode).IsAssignableFrom(prevstablemode))
				target = GetEditModeInfo(prevstablemode);

			if(target == null)
			{
				foreach(EditModeInfo info in usedmodes)
				{
					if(typeof(ClassicMode).IsAssignableFrom(info.Type) && !info.Attributes.Volatile)
					{
						target = info;
						break;
					}
				}
			}

			if(target == null)
			{
				General.WriteLogLine("Unable to leave Visual Mode because no classic editing mode is available.");
				General.Interface.MessageBeep(MessageBeepType.Error);
				return false;
			}

			if(prevclassicmode == null || target.Type != prevclassicmode)
				General.WriteLogLine("Mode exit is using fallback classic mode " + target.Type.Name + ".");
			target.SwitchToMode();
			return true;
		}
		
		internal void UpdateCurrentEditModes()
		{
			UnbindSwitchActions();
			
			usedmodes.Clear();
			if(General.Map != null)
			{
				foreach(EditModeInfo emi in allmodes)
				{
					if( (emi.Attributes.SupportedMapFormats == null || Array.IndexOf(emi.Attributes.SupportedMapFormats, General.Map.Config.FormatInterface) != -1) &&
						(emi.Attributes.RequiredMapFeatures == null || General.Map.Config.SupportsMapFeatures(emi.Attributes.RequiredMapFeatures)) &&
						((General.Map.ConfigSettings.EditModes.ContainsKey(emi.Type.FullName) && 
						General.Map.ConfigSettings.EditModes[emi.Type.FullName] ) 
						 || !emi.IsOptional) )
					{
						usedmodes.Add(emi);
					}
				}
			}
			
			BindAvailableSwitchActions();
			
			General.MainWindow.RemoveEditModeButtons();
			
			foreach(string grp in groups)
			{
				General.MainWindow.AddEditModeSeperator(grp);
				
				foreach(EditModeInfo emi in usedmodes)
				{
					if((emi.ButtonImage != null) && (emi.ButtonDesc != null) &&
					   (emi.Attributes.ButtonGroup == grp))
						General.MainWindow.AddEditModeButton(emi);
				}
			}
		}
		
		public bool ChangeMode(EditMode nextmode)
		{
			EditMode oldmode = mode;
			
			if(nextmode != null)
			{
				bool allowuse = false;
				foreach(EditModeInfo emi in usedmodes)
				{
					if(emi.Type.FullName == nextmode.GetType().FullName)
					{
						allowuse = true;
						break;
					}
				}

				if(!allowuse)
				{
					General.Interface.MessageBeep(MessageBeepType.Error);
					General.WriteLogLine("Attempt to switch to an invalid edit mode " + nextmode.GetType().Name + "!");
					return false;
				}
				else
				{
					General.WriteLogLine("Preparing to change editing mode to " + nextmode.GetType().Name + "...");
				}
			}
			else
			{
				General.WriteLogLine("Stopping editing mode...");
			}
			
			newmode = nextmode;
			if(mode != null)
			{
				prevmode = mode.GetType();
				if(!mode.Attributes.Volatile)
				{
					prevstablemode = prevmode;
					if(mode is ClassicMode) prevclassicmode = prevmode;
				}
			}
			else
			{
				prevmode = null;
				prevstablemode = null;
				prevclassicmode = null;
			}
			
			if(General.Plugins.ModeChanges(oldmode, newmode))
			{
				if(newmode is VisualMode && oldmode is ClassicMode)
					((VisualMode)newmode).UpdateInitialCameraPosition(oldmode);

				disengaging = true;
				if(oldmode != null)
				{
					General.Plugins.OnEditDisengage(oldmode, newmode);
					oldmode.OnDisengage();
				}
				
				General.Interface.SetCursor(Cursors.Default);
				
				General.WriteLogLine("Editing mode changes from " + TypeNameOrNull(oldmode) + " to " + TypeNameOrNull(nextmode));
				General.WriteLogLine("Previous stable mode is " + TypeNameOrNull(prevstablemode) + ", previous classic mode is " + TypeNameOrNull(prevclassicmode));
				mode = newmode;
				disengaging = false;
				
				if(newmode != null)
				{
					if (newmode.Attributes.IsDeprecated)
						General.ErrorLogger.Add(ErrorType.Warning, "The editing mode \"" + newmode.Attributes.DisplayName + "\" is deprecated and will be removed in the future. " + newmode.Attributes.DeprecationMessage);

					newmode.OnEngage();
					General.Plugins.OnEditEngage(oldmode, newmode);
				}
				
				UnbindSwitchActions();
				BindAvailableSwitchActions();
				
				General.MainWindow.EditModeChanged();
				
				if(nextmode == null) DisposeCachedVisualMode();
				if(oldmode is VisualMode && nextmode != null)
					CacheVisualMode((VisualMode)oldmode);
				else if(oldmode != null)
					oldmode.Dispose();
				
				General.WriteLogLine("Editing mode change complete.");
				newmode = null;
				
				General.MainWindow.RedrawDisplay();
				return true;
			}
			else
			{
				General.WriteLogLine("Editing mode change cancelled.");
				return false;
			}
		}
		
		public void ChangeMode(string classname, params object[] args)
		{
			EditModeInfo emi = GetEditModeInfo(classname);
			if(emi != null) emi.SwitchToMode(args);
		}

		private static string TypeNameOrNull(Type type)
		{
			return (type != null) ? type.Name : "NULL";
		}

		private static string TypeNameOrNull(object obj)
		{
			return (obj != null) ? obj.GetType().Name : "NULL";
		}
		
		#endregion
		
		#region ================== Actions
		
		/// <summary>
		/// This cancels the current mode.
		/// </summary>
		[BeginAction("cancelmode")]
		public void CancelMode()
		{
			if(mode != null)
			{
				General.Plugins.OnEditCancel();
				mode.OnCancel();
			}
		}
		
		/// <summary>
		/// This accepts the changes in the current mode.
		/// </summary>
		[BeginAction("acceptmode")]
		public void AcceptMode()
		{
			if(mode != null)
			{
				General.Plugins.OnEditAccept();
				mode.OnAccept();
			}
		}
		
		#endregion
	}
}
