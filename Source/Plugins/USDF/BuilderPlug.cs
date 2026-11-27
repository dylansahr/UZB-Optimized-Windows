
#region ================== Copyright (c) 2010 Pascal vd Heiden

/*
 * Copyright (c) 2010 Pascal vd Heiden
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
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Controls;
using CodeImp.DoomBuilder.Windows;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.Plugins;
using CodeImp.DoomBuilder.Actions;
using CodeImp.DoomBuilder.Types;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data;

#endregion

namespace CodeImp.DoomBuilder.USDF
{
	public class BuilderPlug : Plug
	{
		#region ================== Variables

		private static BuilderPlug me;
		
		private ToolsForm toolsform;
		
		private MainForm mainform;
		
		#endregion
		
		#region ================== Properties

		public static BuilderPlug Me { get { return me; } }
		
		public bool EditorOpen { get { return (mainform != null) && !mainform.IsDisposed; } }
		
		#endregion
		
		#region ================== Methods

		private void Load()
		{
			bool editlump = false;
			foreach(KeyValuePair<string, MapLumpInfo> lump in General.Map.Config.MapLumps)
			{
				if(lump.Key.Trim().ToUpperInvariant() == "DIALOGUE")
					editlump = true;
			}
			
			if(editlump)
			{
				if(toolsform == null)
					toolsform = new ToolsForm();
			}
		}
		
		private void Unload()
		{
			if(mainform != null)
				mainform.Dispose();
			
			if(toolsform != null)
				toolsform.Dispose();
			
			toolsform = null;
		}
		
		#endregion
		
		#region ================== Events

		public override void OnInitialize()
		{
			base.OnInitialize();

            me = this;

			General.Actions.BindMethods(this);
		}
		
		public override void Dispose()
		{
			General.Actions.UnbindMethods(this);
			Unload();
			base.Dispose();
        }

		public override void OnMapNewEnd()
		{
			base.OnMapNewEnd();
			Load();
		}

		public override void OnMapOpenEnd()
		{
			base.OnMapOpenEnd();
			Load();
		}
		
		public override void OnMapSaveBegin(SavePurpose purpose)
		{
			base.OnMapSaveBegin(purpose);
			if(this.EditorOpen)
				mainform.SaveData();
		}
		
		public override void OnMapCloseEnd()
		{
			base.OnMapCloseEnd();
			Unload();
		}

		public override void OnMapReconfigure()
		{
			base.OnMapReconfigure();
			Unload();
			Load();
		}
		
		#endregion
		
		#region ================== Actions
		
		[BeginAction("opendialogeditor")]
		public void OpenConversationEditor()
		{
			if(!this.EditorOpen)
			{
				mainform = new MainForm();
				
				if(General.Settings.ScriptOnTop)
					mainform.Show(General.Interface);
				else
					mainform.Show();
			}
			else
			{
				mainform.Activate();
			}
		}
		
		#endregion
	}
}
