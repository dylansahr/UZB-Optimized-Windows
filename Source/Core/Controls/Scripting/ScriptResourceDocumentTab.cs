#region ================== Namespaces

using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Compilers;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Data.Scripting;

#endregion

namespace CodeImp.DoomBuilder.Controls
{
	internal sealed class ScriptResourceDocumentTab : ScriptDocumentTab
	{
		#region ================== Variables

		private ScriptResource source;
		private string hash;
		private string filepathname;

		#endregion

		#region ================== Properties

		public override bool IsReconfigurable { get { return false; } }
		public override bool IsSaveAsRequired { get { return false; } }
		public override string Filename { get { return filepathname; } }
		internal ScriptResource Resource { get { return source; } }

		#endregion

		#region ================== Constructor

		internal ScriptResourceDocumentTab(ScriptEditorPanel panel, ScriptResource resource, ScriptConfiguration config) : base(panel, config)
		{
			source = resource;

			MemoryStream stream = source.Resource.LoadFile(source.Filename, source.LumpIndex);
			if(stream != null)
			{
				hash = MD5Hash.Get(stream);
				editor.SetText(stream.ToArray());
				editor.Scintilla.ReadOnly = source.IsReadOnly;
				editor.ClearUndoRedo();
				editor.SetSavePoint();
			}
			else
			{
				General.ErrorLogger.Add(ErrorType.Warning, "Failed to load " + source.ScriptType + " resource \"" + source.Filename + "\" from \"" + source.Resource.Location.GetDisplayName() + "\".");
			}

			tabtype = ScriptDocumentTabType.RESOURCE;
			filepathname = source.FilePathName;
			SetTitle(source.ToString());
			this.ToolTipText = filepathname;

			panel.ShowErrors(UpdateNavigator(), true);
		}

		#endregion

		#region ================== Methods

		public override void Compile()
		{
			List<CompilerError> errors = new List<CompilerError>();
			DataReader reader = source.Resource;
			if(reader != null && reader.CompileLump(source.Filename, source.LumpIndex, config, errors))
			{
				errors.AddRange(UpdateNavigator());
			}

			panel.ShowErrors(errors, false);
		}

		public override bool VerifyErrorForScript(CompilerError e)
		{
			return (string.Compare(e.filename, source.Filename, true) == 0);
		}

		public override bool Save()
		{
			if(source.IsReadOnly || !editor.IsChanged) return false;

            RemoveTrailingWhitespace();

            bool dosave = true;
			DataReader reader = source.Resource;
            if (reader.FileExists(source.Filename, source.LumpIndex))
            {
                using (MemoryStream ms = reader.LoadFile(source.Filename, source.LumpIndex))
                {
                    if (MD5Hash.Get(ms) != hash
                        && MessageBox.Show("Target lump was modified by another application. Do you still want to replace it?", "Warning", MessageBoxButtons.OKCancel)
                        == DialogResult.Cancel)
                    {
                        dosave = false;
                    }
                }
            }

            if (dosave)
            {
                using (MemoryStream stream = new MemoryStream(editor.GetText()))
                {
                    if (reader.SaveFile(stream, source.Filename, source.LumpIndex))
                    {
                        hash = MD5Hash.Get(stream);
                        editor.SetSavePoint();
                        UpdateTitle();
                    }
                }
            }

			return dosave;
		}

		internal override ScriptDocumentSettings GetViewSettings()
		{
			var settings = base.GetViewSettings();
			DataReader reader = source.Resource;
			if(reader != null)
			{
				settings.ResourceLocation = reader.Location.location;
				settings.Filename = Path.Combine(reader.Location.location, filepathname);
			}
			return settings;
		}

		internal void OnReloadResources()
		{
			DataReader reader = source.Resource;
			if(reader == null)
			{
				panel.OnScriptResourceLost(this);
			}
			else
			{
				filepathname = source.FilePathName;
				this.ToolTipText = filepathname;
			}
		}

		#endregion
	}
}
