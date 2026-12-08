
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
using System.Windows.Forms;
using CodeImp.DoomBuilder.Controls;

#endregion

namespace CodeImp.DoomBuilder.Windows
{
	public partial class ScriptEditorForm : DelayedForm
	{
		#region ================== Variables

		private bool appclose;
		
		#endregion
		
		#region ================== Properties
		
		public ScriptEditorPanel Editor { get { return editor; } }
		
		#endregion
		
		#region ================== Constructor
		
		public ScriptEditorForm()
		{
			InitializeComponent();
			editor.Initialize(this);
			KeyPreview = true;
			PreviewKeyDown += new PreviewKeyDownEventHandler(ScriptEditorForm_PreviewKeyDown);
			KeyDown += new KeyEventHandler(ScriptEditorForm_KeyDown);
			KeyUp += new KeyEventHandler(ScriptEditorForm_KeyDown);
		}

		#endregion

		#region ================== Methods

		internal override void RefreshThemeColors() => editor.RefreshScriptColors();

		public bool AskSaveAll()
		{
			editor.ImplicitSave();
			
			return editor.AskSaveAll();
		}
		
		new public void Close()
		{
			appclose = true;
			base.Close();
		}

		internal void DisplayError(TextResourceErrorItem error)
		{
			editor.ShowError(error);
		}


		#endregion

		#region ================== Events

		private void ScriptEditorForm_PreviewKeyDown(object sender, PreviewKeyDownEventArgs e)
		{
			if (e.KeyCode == Keys.F10)
				e.IsInputKey = true;
		}

		private void ScriptEditorForm_KeyDown(object sender, KeyEventArgs e)
		{
			if (e.KeyCode == Keys.F10)
			{
				e.SuppressKeyPress = true;
				e.Handled = true;
			}
		}

		private void ScriptEditorForm_Load(object sender, EventArgs e)
		{
			editor.ApplySettings();
		}
		
		private void ScriptEditorForm_Shown(object sender, EventArgs e)
		{
			editor.ForceFocus();
		}
		
		private void ScriptEditorForm_FormClosing(object sender, FormClosingEventArgs e)
		{
			editor.SaveSettings();
			
			if(!appclose && (e.CloseReason == CloseReason.UserClosing || e.CloseReason == CloseReason.FormOwnerClosing))
			{
				General.Map.ApplyScriptChanged();
				
				if(AskSaveAll())
				{
					General.Map.CloseScriptEditor(true);
				}
				else
				{
					e.Cancel = true;
				}
			}

			if(!e.Cancel) editor.OnClose();
		}

		private void ScriptEditorForm_HelpRequested(object sender, HelpEventArgs hlpevent)
		{
			if(!editor.LaunchKeywordHelp())	General.ShowHelp("w_scripteditor.html");
			hlpevent.Handled = true;
		}
		
		#endregion
	}
}