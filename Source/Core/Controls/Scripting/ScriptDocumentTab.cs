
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
using System.Globalization;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Windows;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Compilers;
using CodeImp.DoomBuilder.ZDoom.Scripting;
using ScintillaNET;

#endregion

namespace CodeImp.DoomBuilder.Controls
{
	public abstract class ScriptDocumentTab : TabPage
	{
		#region ================== Constants

		private const int EDITOR_BORDER_TOP = 4;
		private const int EDITOR_BORDER_BOTTOM = 4;
		private const int EDITOR_BORDER_LEFT = 4;
		private const int EDITOR_BORDER_RIGHT = 4;

		const int SC_FOLDLEVELBASE = 1024;

		#endregion

		#region ================== Variables

		protected readonly ScriptEditorControl editor;
		private string title;
		protected ScriptDocumentTabType tabtype;

		protected ScriptConfiguration config;
		
		protected readonly ScriptEditorPanel panel;
		
		#endregion

		#region ================== Properties

		public virtual bool ExplicitSave { get { return true; } }
		public virtual bool IsSaveAsRequired { get { return true; } }
		public virtual bool IsClosable { get { return true; } }
		public virtual bool IsReconfigurable { get { return true; } }
		public virtual bool IsReadOnly { get { return false; } }
		public virtual string Filename { get { return null; } }
		public ScriptEditorPanel Panel { get { return panel; } }
		public ScriptEditorControl Editor { get { return editor; } }
		public string Title { get { return title; } }
		public bool IsChanged { get { return editor.IsChanged; } }
		public int SelectionStart { get { return editor.SelectionStart; } set { editor.SelectionStart = value; } }
		public int SelectionEnd { get { return editor.SelectionEnd; } set { editor.SelectionEnd = value; } }
		public bool ShowWhitespace { get { return editor.ShowWhitespace; } set { editor.ShowWhitespace = value; } }
		public bool WrapLongLines { get { return editor.WrapLongLines; } set { editor.WrapLongLines = value; } }
		public string SelectedText { get { return editor.SelectedText; } }
		public ScriptConfiguration Config { get { return config; } }
		
		#endregion
		
		#region ================== Events (mxd)

		public new event EventHandler OnTextChanged;

		#endregion

		#region ================== Constructor
		
		protected ScriptDocumentTab(ScriptEditorPanel panel, ScriptConfiguration config)
		{
			this.panel = panel;
			this.config = config;
			this.BackColor = SystemColors.ControlLightLight;
			
			editor = new ScriptEditorControl();
			editor.Location = new Point(EDITOR_BORDER_LEFT, EDITOR_BORDER_TOP);
			editor.Size = new Size(this.ClientSize.Width - EDITOR_BORDER_LEFT - EDITOR_BORDER_RIGHT,
								   this.ClientSize.Height - EDITOR_BORDER_TOP - EDITOR_BORDER_BOTTOM);
			editor.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
			editor.Name = "editor";
			editor.TabStop = true;
			editor.TabIndex = 1;
			this.Controls.Add(editor);

			editor.OnExplicitSaveTab += panel.ExplicitSaveCurrentTab;
			editor.OnOpenFindAndReplace += panel.OpenFindAndReplace;
			editor.OnFindNext += panel.FindNext;
			editor.OnFindPrevious += panel.FindPrevious;
			editor.OnFindNextWrapAround += panel.FindNextWrapAround;
			editor.OnFindPreviousWrapAround += panel.FindPreviousWrapAround;
			editor.OnTextChanged += editor_TextChanged;
			editor.OnGoToLine += panel.GoToLine;
			editor.OnCompileScript -= Compile;

			editor.OnFunctionBarDropDown += functionbar_DropDown;

			editor.SetupStyles(config);

			editor.ShowWhitespace = panel.ShowWhitespace;
			editor.WrapLongLines = panel.WrapLongLines;

			this.ImageIndex = panel.Icons.GetScriptIcon(config.ScriptType);
		}
		
		protected override void Dispose(bool disposing)
		{
			editor.OnExplicitSaveTab -= panel.ExplicitSaveCurrentTab;
			editor.OnOpenFindAndReplace -= panel.OpenFindAndReplace;
			editor.OnFindNext -= panel.FindNext;
			editor.OnFindPrevious -= panel.FindPrevious;
			editor.OnTextChanged -= editor_TextChanged;
			editor.OnGoToLine -= panel.GoToLine;
			editor.OnCompileScript -= Compile;
			
			base.Dispose(disposing);
		}
		
		#endregion
		
		#region ================== Methods

		public bool LaunchKeywordHelp()
		{
			return editor.LaunchKeywordHelp();
		}
		
		public virtual void RefreshSettings()
		{
			editor.RefreshStyle();
		}
		
		public virtual void MoveToLine(int linenumber)
		{
			editor.MoveToLine(linenumber);
		}
		
		public virtual void ClearMarks()
		{
			editor.ClearMarks();
		}
		
		public virtual void MarkScriptErrors(IEnumerable<CompilerError> errors)
		{
			ClearMarks();
			
			foreach(CompilerError e in errors)
			{
				if(VerifyErrorForScript(e))
				{
					editor.AddMark(e.linenumber);
				}
			}
		}
		
		public virtual bool VerifyErrorForScript(CompilerError e)
		{
			return false;
		}

		public virtual void Compile() { }

		protected void RemoveTrailingWhitespace()
		{
			int vscroll = editor.Scintilla.FirstVisibleLine;
			int selectionStart = editor.SelectionStart;
			int selectionEnd = editor.SelectionEnd;

            int[] folded = new int[editor.Scintilla.Lines.Count];
            bool[] expanded = new bool[editor.Scintilla.Lines.Count];
            for (int i = 0; i < folded.Length; i++)
            {
                Line l = editor.Scintilla.Lines[i];
                folded[i] = l.FoldLevel;
                expanded[i] = l.Expanded;
            }

			int offset = 0;
			string text = editor.Text;
			string[] atext = text.Split(new char[] { '\n' });
			for (int i = 0; i < atext.Length; i++)
			{
				string oldtext = atext[i];
				string newtext = oldtext.TrimEnd();
				int lendiff = oldtext.Length - newtext.Length;

				bool selectioninline1 = selectionStart >= offset && selectionStart < offset + oldtext.Length;
				bool selectioninline2 = selectionEnd >= offset && selectionEnd < offset + oldtext.Length;

				if (selectioninline1 && selectionStart > offset + newtext.Length)
					selectionStart = offset + newtext.Length;

				if (selectioninline2 && selectionEnd > offset + newtext.Length)
					selectionEnd = offset + newtext.Length;

				atext[i] = newtext;
				offset += newtext.Length + 1;
				if (selectionStart > offset)
					selectionStart -= lendiff;
				if (selectionEnd > offset)
					selectionEnd -= lendiff;
			}

			editor.Text = string.Join("\n", atext);
			editor.SelectionStart = selectionStart;
			editor.SelectionEnd = selectionEnd;
			editor.Scintilla.FirstVisibleLine = vscroll;

			for (int i = folded.Length - 1; i >= 0; i--)
			{
				Line l = editor.Scintilla.Lines[i];
				l.FoldLevel = folded[i];
				if (!expanded[i])
					l.FoldLine(FoldAction.Contract);
			}
		}

		public virtual bool Save()
		{
			return false;
		}
		
		public virtual bool SaveAs(string filename)
		{
			return false;
		}
		
		public virtual void ChangeScriptConfig(ScriptConfiguration newconfig)
		{
			config = newconfig;
			editor.SetupStyles(newconfig);
			List<CompilerError> errors = UpdateNavigator();
			if(panel.ActiveTab == this) panel.ShowErrors(errors, true);
			this.ImageIndex = panel.Icons.GetScriptIcon(config.ScriptType);
		}

		protected void SetTitle(string title)
		{
			this.title = title;
			base.Text = (editor.IsChanged ? "\u25CF " + title : title);
		}

		protected void UpdateTitle()
		{
			SetTitle(title);
		}

		public void Undo()
		{
			editor.Undo();
		}

		public void Redo()
		{
			editor.Redo();
		}

		public void Cut()
		{
			editor.Cut();
		}

		public void Copy()
		{
			editor.Copy();
		}

		public void Paste()
		{
			editor.Paste();
		}

		public bool FindNext(FindReplaceOptions options)
		{
			return FindNext(options, false);
		}
		
		public bool FindNext(FindReplaceOptions options, bool useselectionstart)
		{
			return editor.FindNext(options, useselectionstart);
		}

		public bool FindPrevious(FindReplaceOptions options)
		{
			return editor.FindPrevious(options);
		}
		
		public void ReplaceSelection(string replacement)
		{
			editor.ReplaceSelection(replacement);
		}

		public void UndoTransaction(Action callback)
		{
			editor.UndoTransaction(callback);
		}

		internal List<CompilerError> UpdateNavigator()
		{
			return editor.UpdateNavigator(this);
		}
		
		internal ScriptType VerifyScriptType() 
		{
			ScriptTypeParserSE parser = new ScriptTypeParserSE();
			TextResourceData data = new TextResourceData(new MemoryStream(editor.GetText()), new DataLocation(), config.Description);
			
			if(parser.Parse(data, false))
			{
				if(parser.ScriptType != ScriptType.UNKNOWN && config.ScriptType != parser.ScriptType)
					return parser.ScriptType;
			}

			if(parser.HasError)
				panel.ShowErrors(new List<CompilerError> { new CompilerError(parser.ErrorDescription, parser.ErrorSource, parser.ErrorLine) }, true);

			return ScriptType.UNKNOWN;
		}

		internal void InsertSnippet(string name)
		{
			string[] lines = config.GetSnippet(name);
			if(lines != null) editor.InsertSnippet(lines);
		}

		internal void IndentSelection(bool indent)
		{
			editor.IndentSelection(indent);
		}

		internal virtual void SetViewSettings(ScriptDocumentSettings settings)
		{
			if(settings.TabType != tabtype) throw new Exception("TabType mismatch!");
			
			long hash = MurmurHash2.Hash(Text);
			bool applyfolding = General.Settings.ScriptShowFolding && (editor.Scintilla.Lexer == Lexer.Cpp || (int)editor.Scintilla.Lexer == 35);
			if(hash == settings.Hash)
			{
				if(applyfolding) ApplyFolding(settings.FoldLevels ?? GetFoldLevels());

				editor.Scintilla.FirstVisibleLine = settings.FirstVisibleLine;

				editor.Scintilla.SetEmptySelection(settings.CaretPosition);
			}
			else if(applyfolding)
			{
				ApplyFolding(GetFoldLevels());
			}
		}

		internal void SetDefaultViewSettings()
		{
			if(General.Settings.ScriptShowFolding && (editor.Scintilla.Lexer == Lexer.Cpp || (int)editor.Scintilla.Lexer == 35))
				ApplyFolding(GetFoldLevels());
		}

		private void ApplyFolding(Dictionary<int, HashSet<int>> foldlevelsarr)
		{
			int[] fl = new int[foldlevelsarr.Keys.Count];
			foldlevelsarr.Keys.CopyTo(fl, 0);

			List<int> foldlevels = new List<int>(fl);
			foldlevels.Sort((a, b) => -1 * a.CompareTo(b));

			foreach(int level in foldlevels)
			{
				foreach(int line in foldlevelsarr[level])
					editor.Scintilla.Lines[line].FoldLine(FoldAction.Contract);
			}
		}

		private Dictionary<int, HashSet<int>> GetFoldLevels()
		{
			Dictionary<int, HashSet<int>> foldlevels = new Dictionary<int, HashSet<int>>();
			int foldlevel = SC_FOLDLEVELBASE;

			for(int i = 0; i < editor.Scintilla.Lines.Count; i++)
			{
				string line = editor.Scintilla.Lines[i].Text.TrimStart();
				if(line.StartsWith("#region", true, CultureInfo.InvariantCulture))
				{
					foldlevel++;
					if(!foldlevels.ContainsKey(foldlevel)) foldlevels.Add(foldlevel, new HashSet<int>());
					foldlevels[foldlevel].Add(i);
				}
				else if(line.StartsWith("#endregion", true, CultureInfo.InvariantCulture) && foldlevel > SC_FOLDLEVELBASE)
				{
					foldlevel--;
				}
			}

			return foldlevels;
		}

		internal virtual ScriptDocumentSettings GetViewSettings()
		{
			Dictionary<int, HashSet<int>> foldlevels = new Dictionary<int, HashSet<int>>();

			for(int i = 0; i < editor.Scintilla.Lines.Count; i++)
			{
				if(!editor.Scintilla.Lines[i].Expanded)
				{
					if(!foldlevels.ContainsKey(editor.Scintilla.Lines[i].FoldLevel))
						foldlevels.Add(editor.Scintilla.Lines[i].FoldLevel, new HashSet<int>());
					foldlevels[editor.Scintilla.Lines[i].FoldLevel].Add(i);
				}
			}

			return new ScriptDocumentSettings
			{
				Filename = this.Filename,
				FoldLevels = foldlevels,
				ScriptType = config.ScriptType,
				CaretPosition = editor.Scintilla.SelectionStart,
				TabType = tabtype,
				IsActiveTab = (this.Panel.ActiveTab == this),
				FirstVisibleLine = editor.Scintilla.FirstVisibleLine,
				Hash = MurmurHash2.Hash(Text),
			};
		}

		#endregion
		
		#region ================== Events
		
		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);

			editor.Focus();
			editor.GrabFocus();
		}
		
		protected override void OnGotFocus(EventArgs e)
		{
			base.OnGotFocus(e);
			
			editor.Focus();
			editor.GrabFocus();
		}

		private void functionbar_DropDown(object sender, EventArgs e) 
		{
			if(editor.IsChanged) panel.ShowErrors(UpdateNavigator(), true);
		}

		private void editor_TextChanged(object sender, EventArgs eventArgs)
		{
			UpdateTitle();
			if(OnTextChanged != null) OnTextChanged(this, EventArgs.Empty);
		}
		
		#endregion
	}
}
