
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
using System.IO;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Compilers;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data;

#endregion

namespace CodeImp.DoomBuilder.Controls
{
	public sealed class ScriptFileDocumentTab : ScriptDocumentTab
	{
		#region ================== Constants

		#endregion
		
		#region ================== Variables
		
		private string filepathname;
		
		#endregion
		
		#region ================== Properties
		
		public override bool IsSaveAsRequired { get { return (filepathname.Length == 0); } }
		public override string Filename { get { return filepathname; } }
		
		#endregion
		
		#region ================== Constructor / Disposer
		
		public ScriptFileDocumentTab(ScriptEditorPanel panel, ScriptConfiguration config) : base(panel, config)
		{
			string ext = "";
			
			this.filepathname = "";
			tabtype = ScriptDocumentTabType.FILE;
			if(config.Extensions.Length > 0) ext = "." + config.Extensions[0];
			SetTitle("Untitled" + ext);
			editor.ClearUndoRedo();
		}

		internal ScriptFileDocumentTab(ScriptResourceDocumentTab sourcetab)
			: base(sourcetab.Panel, sourcetab.Config)
		{
			tabtype = ScriptDocumentTabType.FILE;
			editor.Scintilla.Text = sourcetab.Editor.Scintilla.Text;
			SetViewSettings(sourcetab.GetViewSettings());

			SetTitle(sourcetab.Filename);
		}
		
		#endregion
		
		#region ================== Methods
		
		public override void Compile()
		{
			List<CompilerError> errors = new List<CompilerError>();
			if(DirectoryReader.CompileScriptLump(filepathname, config, errors))
			{
				errors.AddRange(UpdateNavigator());
			}

			panel.ShowErrors(errors, false);
		}

		public override bool VerifyErrorForScript(CompilerError e)
		{
			return (string.Compare(e.filename, filepathname, true) == 0);
		}
		
		public override bool Save()
		{
            RemoveTrailingWhitespace();

            try
			{
				File.WriteAllBytes(filepathname, editor.GetText());
			}
			catch(Exception e)
			{
				General.ErrorLogger.Add(ErrorType.Error, "Cannot open file \"" + filepathname + "\" for writing. Make sure the path exists and that the file is not in use by another application.");
				General.WriteLogLine(e.GetType().Name + ": " + e.Message);
				General.ShowErrorMessage("Unable to open file \"" + filepathname + "\" for writing. Make sure the path exists and that the file is not in use by another application.", MessageBoxButtons.OK);
				return false;
			}
			
			editor.SetSavePoint();
			UpdateTitle();
			return true;
		}
		
		public override bool SaveAs(string filename)
		{
			string oldfilename = filepathname;
			filepathname = filename;
			if(this.Save())
			{
				SetTitle(Path.GetFileName(filepathname));
				return true;
			}
			else
			{
				this.filepathname = oldfilename;
				return false;
			}
		}
		
		public bool Open(string filepathname)
		{
			try
			{
				editor.Text = File.ReadAllText(filepathname);
			}
			catch(Exception e)
			{
				General.ErrorLogger.Add(ErrorType.Error, "Cannot open file \"" + filepathname + "\" for reading. Make sure the path exists and that the file is not in use by another application.");
				General.WriteLogLine(e.GetType().Name + ": " + e.Message);
				General.ShowErrorMessage("Unable to open file \"" + filepathname + "\" for reading. Make sure the path exists and that the file is not in use by another application.", MessageBoxButtons.OK);
				return false;
			}
			
			this.filepathname = filepathname;
			editor.ClearUndoRedo();
			SetTitle(Path.GetFileName(filepathname));
			this.ToolTipText = filepathname;
			panel.ShowErrors(UpdateNavigator(), true);

			return true;
		}

		public override void ChangeScriptConfig(ScriptConfiguration newconfig)
		{
			if(filepathname.Length == 0)
			{
				string ext = (newconfig.Extensions.Length > 0 ? "." + newconfig.Extensions[0] : "");
				SetTitle("Untitled" + ext);
			}
			else
			{
				UpdateTitle();
			}

			base.ChangeScriptConfig(newconfig);
		}
		
		#endregion
		
		#region ================== Events
		
		#endregion
	}
}
