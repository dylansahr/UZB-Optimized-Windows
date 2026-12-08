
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
using System.Globalization;
using System.Windows.Forms;
using System.Reflection;
using System.Diagnostics;
using CodeImp.DoomBuilder.Actions;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Windows;

#endregion

namespace CodeImp.DoomBuilder.Editing
{
	/// <summary>
	/// Provides basic user input interface functionality for a Doom Builder editing mode.
	/// </summary>
	public abstract class EditMode
	{
		#region ================== Constants

		public const int DRAG_START_MOVE_PIXELS = 5;

		#endregion

		#region ================== Variables
		
		protected EditModeAttribute attributes;
		
		protected bool isdisposed;

		#endregion

		#region ================== Properties

		public bool IsDisposed { get { return isdisposed; } }

		public EditModeAttribute Attributes { get { return attributes; } }
		
		public virtual string EditModeButtonName { get { return GetType().Name; } }

		public virtual object HighlightedObject { get { return null; } }

		#endregion

		#region ================== Constructor / Disposer

		/// <summary>
		/// Provides basic user input interface functionality for a Doom Builder editing mode.
		/// </summary>
		protected EditMode()
		{
			object[] attrs = this.GetType().GetCustomAttributes(true);
			foreach(object a in attrs)
			{
				EditModeAttribute attribute = a as EditModeAttribute;
				if(attribute != null)
				{
					attributes = attribute;
					break;
				}
			}

			if(attributes == null) throw new Exception("Editing mode \"" + this.GetType().Name + "\" is missing EditMode attributes!");
			
			GC.SuppressFinalize(this);
		}

		public virtual void Dispose()
		{
			if(!isdisposed)
			{

				isdisposed = true;
			}
		}

		#endregion

		#region ================== Static Methods

		public static EditMode Create(Type modetype, object[] args)
		{
			try
			{
				return (EditMode)General.ThisAssembly.CreateInstance(modetype.FullName, false,
					BindingFlags.Default, null, args, CultureInfo.CurrentCulture, new object[0]);
			}
			catch(TargetInvocationException e)
			{
				Debug.WriteLine(DateTime.Now.ToShortDateString() + " " + DateTime.Now.ToShortTimeString());
				Debug.WriteLine(e.InnerException.Source + " throws " + e.InnerException.GetType().Name + ":");
				Debug.WriteLine(e.InnerException.Message);
				Debug.WriteLine(e.InnerException.StackTrace);
				throw e.InnerException;
			}
		}
		
		#endregion

		#region ================== Methods

		public virtual void UpdateSelectionInfo()
		{
			List<string> info = new List<string>();

			if(General.Map.Map.SelectedSectorsCount > 0)
				info.Add(General.Map.Map.SelectedSectorsCount + (General.Map.Map.SelectedSectorsCount == 1 ? " sector" : " sectors"));

			if(General.Map.Map.SelectedLinedefsCount > 0)
				info.Add(General.Map.Map.SelectedLinedefsCount + (General.Map.Map.SelectedLinedefsCount == 1 ? " linedef" : " linedefs"));

			if(General.Map.Map.SelectedVerticessCount > 0)
				info.Add(General.Map.Map.SelectedVerticessCount + (General.Map.Map.SelectedVerticessCount == 1 ? " vertex" : " vertices"));

			if(General.Map.Map.SelectedThingsCount > 0)
				info.Add(General.Map.Map.SelectedThingsCount + (General.Map.Map.SelectedThingsCount == 1 ? " thing" : " things"));

			string result = string.Empty;
			if(info.Count > 0)
			{
				result = string.Join(", ", info.ToArray());
				int pos = result.LastIndexOf(",", StringComparison.Ordinal);
				if(pos != -1) result = result.Remove(pos, 1).Insert(pos, " and");
				result += " selected.";
			}

			General.Interface.DisplayStatus(StatusType.Selection, result);
		}

		#endregion

		#region ================== Events

		
		public virtual void OnEngage()
		{
			General.Actions.BindMethods(this);

			General.Hints.ShowHints(this.GetType(), HintsManager.GENERAL);

			General.Interface.HideInfo();
		}

		public virtual void OnDisengage()
		{
			General.Actions.UnbindMethods(this);
		}

		public virtual void OnHelp() { }

		public virtual void OnCancel() { }
		public virtual void OnAccept() { }

		public virtual bool OnCopyBegin() { return false; }

		public virtual void OnCopyEnd() { }
		
		public virtual bool OnPasteBegin(PasteOptions options) { return false; }

		public virtual void OnPasteEnd(PasteOptions options) { }
		
		public virtual bool OnUndoBegin() { return true; }
		public virtual bool OnRedoBegin() { return true; }
		public virtual void OnUndoEnd()
		{
			if(!General.Map.UndoRedo.WallPropertiesOnly) General.Map.Renderer2D.UpdateExtraFloorFlag();
		}

		public virtual void OnRedoEnd()
		{
			if(!General.Map.UndoRedo.WallPropertiesOnly) General.Map.Renderer2D.UpdateExtraFloorFlag();
		}
		
		public virtual void OnMouseClick(MouseEventArgs e) { }
		public virtual void OnMouseDoubleClick(MouseEventArgs e) { }
		public virtual void OnMouseDown(MouseEventArgs e) { }
		public virtual void OnMouseEnter(EventArgs e) { }
		public virtual void OnMouseLeave(EventArgs e) { }
		public virtual void OnMouseMove(MouseEventArgs e) { }
		public virtual void OnMouseUp(MouseEventArgs e) { }
		public virtual void OnKeyDown(KeyEventArgs e) { }
		public virtual void OnKeyUp(KeyEventArgs e) { }
		public virtual void OnMouseInput(Vector2D delta) { }
		
		public virtual void OnRedrawDisplay() { }
		public virtual void OnPresentDisplay() { }

		public virtual void OnProcess(long deltatime) { }
		public virtual void OnClockReset() { }
		
		public virtual void OnReloadResources() { }
		public virtual void OnMapSetChangeBegin() { }
		public virtual void OnMapSetChangeEnd() { }

		public virtual bool OnMapTestBegin(bool testFromCurrentPosition) { return true; }
		public virtual void OnMapTestEnd(bool testFromCurrentPosition) { }

		public virtual bool OnScriptRunBegin() { return true; }
		public virtual void OnScriptRunEnd() { }

		public virtual void OnMapElementsChanged() { }

		public virtual bool OnAutoSaveBegin() { return attributes.Volatile ? false : true; }
		public virtual void OnAutoSaveEnd() { }
		
		#endregion
	}
}
