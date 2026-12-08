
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
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Compilers;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data.Scripting;
using CodeImp.DoomBuilder.GZBuilder.Data;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Properties;
using CodeImp.DoomBuilder.Windows;
using ScintillaNET;

#endregion

namespace CodeImp.DoomBuilder.Controls
{
	internal enum ScriptStyleType
	{
		PlainText = 0,
		Keyword = 1,
		Constant = 2,
		Comment = 3,
		Literal = 4,
		LineNumber = 5,
		String = 6,
		Include = 7,
		Property = 8,
	}
	
	public partial class ScriptEditorControl : UserControl
	{
		#region ================== Enums

		internal enum ImageIndex
		{
			ScriptConstant = 0,
			ScriptKeyword = 1,
			ScriptError = 2,
			ScriptSnippet = 3,
			ScriptProperty = 4,
		}

		#endregion

		#region ================== Constants

		private const string LEXERS_RESOURCE = "Lexers.cfg";
		private const int HIGHLIGHT_INDICATOR = 8;
		private const string ENTRY_POSITION_MARKER = "[EP]";
		private const string LINE_BREAK_MARKER = "[LB]";

		const int SCI_ENSUREVISIBLEENFORCEPOLICY = 2234;
		const int SCI_SETBACKSPACEUNINDENTS = 2262;
		const int SCI_SETTABINDENTS = 2260;

		#endregion

		#region ================== Delegates / Events

		public delegate void ExplicitSaveTabDelegate();
		public delegate void OpenScriptBrowserDelegate();
		public delegate void OpenFindReplaceDelegate();
		public delegate bool FindNextDelegate();
		public delegate bool FindPreviousDelegate();
		public delegate bool FindNextWrapAroundDelegate(FindReplaceOptions options);
		public delegate bool FindPreviousWrapAroundDelegate(FindReplaceOptions options);
		public delegate void GoToLineDelegate();
		public delegate void CompileScriptDelegate();

		public event ExplicitSaveTabDelegate OnExplicitSaveTab;
		public event OpenScriptBrowserDelegate OnOpenScriptBrowser;
		public event OpenFindReplaceDelegate OnOpenFindAndReplace;
		public event FindNextDelegate OnFindNext;
		public event FindPreviousDelegate OnFindPrevious;
		public event FindNextWrapAroundDelegate OnFindNextWrapAround;
		public event FindPreviousWrapAroundDelegate OnFindPreviousWrapAround;
		public new event EventHandler OnTextChanged;
		public event EventHandler OnFunctionBarDropDown;
		public event GoToLineDelegate OnGoToLine;
		public event CompileScriptDelegate OnCompileScript;

		#endregion

		#region ================== Variables
		
		private ScriptConfiguration scriptconfig;

		private ScriptHandler handler;

		private Dictionary<int, ScriptStyleType> stylelookup;
		
		private int linenumbercharlength;
		private int lastcaretpos;
		private int caretoffset;
		private bool expandcodeblock;
		private string highlightedword;
		private static Encoding encoding = Encoding.GetEncoding(1251);

		private bool preventchanges;
		
		#endregion

		#region ================== Properties

		public bool IsChanged { get { return scriptedit.Modified; } }
		public int SelectionStart { get { return scriptedit.SelectionStart; } set { scriptedit.SelectionStart = value; } }
		public int SelectionEnd { get { return scriptedit.SelectionEnd; } set { scriptedit.SelectionEnd = value; } }
		public new string Text { get { return scriptedit.Text; } set { scriptedit.Text = value; } }
		public string SelectedText { get { return scriptedit.SelectedText; } }
		public bool ShowWhitespace { get { return scriptedit.ViewWhitespace != WhitespaceMode.Invisible; } set { scriptedit.ViewWhitespace = value ? WhitespaceMode.VisibleAlways : WhitespaceMode.Invisible; } }
		public bool WrapLongLines { get { return scriptedit.WrapMode != WrapMode.None; } set { scriptedit.WrapMode = (value ? WrapMode.Char : WrapMode.None); } }
		internal Scintilla Scintilla { get { return scriptedit; } }
		internal static Encoding Encoding { get { return encoding; } }

		#endregion

		#region ================== Contructor / Disposer

		public ScriptEditorControl()
		{
			InitializeComponent();

			scriptedit.DirectMessage(SCI_SETBACKSPACEUNINDENTS, new IntPtr(1), IntPtr.Zero);
			scriptedit.DirectMessage(SCI_SETTABINDENTS, new IntPtr(1), IntPtr.Zero);

			scriptedit.Margins[0].Type = MarginType.Symbol;
			scriptedit.Margins[0].Width = 20;
			scriptedit.Margins[0].Mask = 1 << (int)ImageIndex.ScriptError;
			scriptedit.Margins[0].Cursor = MarginCursor.Arrow;
			scriptedit.Margins[0].Sensitive = true;
			
			if(General.Settings.ScriptShowLineNumbers)
			{
				scriptedit.Margins[1].Type = MarginType.Number;
				scriptedit.Margins[1].Width = 16;
			}
			scriptedit.Margins[1].Mask = 0;

			scriptedit.Margins[2].Type = MarginType.Symbol;
			scriptedit.Margins[2].Width = 5;
			scriptedit.Margins[2].Cursor = MarginCursor.Arrow;
			scriptedit.Margins[2].Mask = 0;

			RegisterAutoCompleteImage(ImageIndex.ScriptConstant, Resources.ScriptConstant);
			RegisterAutoCompleteImage(ImageIndex.ScriptKeyword, Resources.ScriptKeyword);
			RegisterAutoCompleteImage(ImageIndex.ScriptSnippet, Resources.ScriptSnippet);
			RegisterAutoCompleteImage(ImageIndex.ScriptProperty, Resources.ScriptProperty);
			RegisterMarkerImage(ImageIndex.ScriptError, Resources.ScriptError);

			scriptedit.AssignCmdKey(Keys.Control | Keys.Q, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.W, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.E, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.R, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.I, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.P, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.G, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.H, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.K, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.B, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.N, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.Shift | Keys.Q, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.Shift | Keys.W, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.Shift | Keys.E, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.Shift | Keys.R, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.Shift | Keys.Y, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.Shift | Keys.O, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.Shift | Keys.P, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.Shift | Keys.A, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.Shift | Keys.S, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.Shift | Keys.D, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.Shift | Keys.F, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.Shift | Keys.G, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.Shift | Keys.H, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.Shift | Keys.K, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.Shift | Keys.Z, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.Shift | Keys.X, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.Shift | Keys.C, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.Shift | Keys.V, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.Shift | Keys.B, Command.Null);
			scriptedit.AssignCmdKey(Keys.Control | Keys.Shift | Keys.N, Command.Null);
		}
		
		#endregion
		
		#region ================== Public methods
		
		public bool LaunchKeywordHelp()
		{
			string helpsite = scriptconfig.KeywordHelp;
			string currentword = GetCurrentWord();
			if(!string.IsNullOrEmpty(currentword) && (currentword.Length > 1) && !string.IsNullOrEmpty(helpsite))
			{
				currentword = scriptconfig.GetKeywordCase(currentword);
				helpsite = helpsite.Replace("%K", currentword);
				General.OpenWebsite(helpsite);
				return true;
			}

			return !string.IsNullOrEmpty(helpsite);
		}
		
		public void ReplaceSelection(string replacement)
		{
			scriptedit.ReplaceSelection(replacement);
		}
		
		public void MoveToLine(int linenumber)
		{
			linenumber = General.Clamp(linenumber, 0, scriptedit.Lines.Count);
			
			scriptedit.Lines[linenumber].Goto();
			EnsureLineVisible(linenumber);
			scriptedit.SetEmptySelection(scriptedit.Lines[linenumber].Position);
		}

		public void EnsureLineVisible(int linenumber)
		{
			int caretpos = scriptedit.CurrentPosition;
			
			int startline = Math.Max(0, linenumber - 4);
			int endline = Math.Min(scriptedit.Lines.Count, Math.Max(linenumber, linenumber + scriptedit.LinesOnScreen - 6));

			scriptedit.DirectMessage(SCI_ENSUREVISIBLEENFORCEPOLICY, (IntPtr)startline, IntPtr.Zero);
			scriptedit.ShowLines(startline, endline);

			if(scriptedit.FirstVisibleLine >= startline)
				scriptedit.Lines[startline].Goto();
			else if(scriptedit.FirstVisibleLine + scriptedit.LinesOnScreen <= endline)
				scriptedit.Lines[endline].Goto();
			
			scriptedit.CurrentPosition = caretpos;
		}

		private void SelectAndShow(int startpos, int endpos)
		{
			int startline = scriptedit.LineFromPosition(startpos);
			int endline = scriptedit.LineFromPosition(endpos);

			scriptedit.DirectMessage(SCI_ENSUREVISIBLEENFORCEPOLICY, (IntPtr)startline, IntPtr.Zero);
			scriptedit.ShowLines(startline, endline);
			scriptedit.GotoPosition(startpos);

			if(startline > 1 && scriptedit.FirstVisibleLine >= startline - 1)
				scriptedit.Lines[startline - 1].Goto();
			else if(endline < scriptedit.Lines.Count - 1 && scriptedit.FirstVisibleLine + scriptedit.LinesOnScreen <= endline + 1)
				scriptedit.Lines[endline + 1].Goto();

			scriptedit.SelectionStart = startpos;
			scriptedit.SelectionEnd = endpos;
		}

		public int LineFromPosition(int position)
		{
			return scriptedit.LineFromPosition(position);
		}
		
		public void ClearMarks()
		{
			scriptedit.MarkerDeleteAll((int)ImageIndex.ScriptError);
		}

		public void AddMark(int linenumber)
		{
			scriptedit.Lines[linenumber].MarkerAdd((int)ImageIndex.ScriptError);
		}

		private IReadOnlyList<PixelColor> appliedscriptpalette;

		public void RefreshStyle()
		{
			SetupStyles(scriptconfig);
		}

		internal void RefreshScriptColors()
		{
			IReadOnlyList<PixelColor> palette = General.Colors.ScriptPalette;
			if(stylelookup == null || ReferenceEquals(appliedscriptpalette, palette)) return;
			ApplyScriptColors(palette, refreshDefaultStyles: true);
		}

		private void ApplyScriptColors(IReadOnlyList<PixelColor> palette, bool refreshDefaultStyles)
		{
			Color background = palette[ColorCollection.SCRIPTBACKGROUND].ToColor();
			Color plain = palette[ColorCollection.PLAINTEXT].ToColor();
			StyleCollection styles = scriptedit.Styles;
			if(refreshDefaultStyles)
			{
				for(int i = 0; i < styles.Count; i++)
				{
					Style style = styles[i];
					style.BackColor = background;
					style.ForeColor = plain;
				}
			}

			foreach(var entry in stylelookup)
			{
				int color;
				switch(entry.Value)
				{
					case ScriptStyleType.Comment: color = ColorCollection.COMMENTS; break;
					case ScriptStyleType.Constant: color = ColorCollection.CONSTANTS; break;
					case ScriptStyleType.Keyword: color = ColorCollection.KEYWORDS; break;
					case ScriptStyleType.LineNumber: color = ColorCollection.LINENUMBERS; break;
					case ScriptStyleType.Literal: color = ColorCollection.LITERALS; break;
					case ScriptStyleType.String: color = ColorCollection.STRINGS; break;
					case ScriptStyleType.Include: color = ColorCollection.INCLUDES; break;
					case ScriptStyleType.Property: color = ColorCollection.PROPERTIES; break;
					default: continue;
				}
				styles[entry.Key].ForeColor = palette[color].ToColor();
			}

			styles[Style.LineNumber].ForeColor = palette[ColorCollection.LINENUMBERS].ToColor();
			styles[Style.BraceLight].BackColor = palette[ColorCollection.SCRIPTBRACEHIGHLIGHT].ToColor();
			styles[Style.BraceBad].BackColor = palette[ColorCollection.SCRIPTBADBRACEHIGHLIGHT].ToColor();
			scriptedit.CaretForeColor = palette[ColorCollection.SCRIPTBACKGROUND].Inverse().ToColor();
			scriptedit.SetWhitespaceForeColor(true, palette[ColorCollection.SCRIPTWHITESPACE].ToColor());
			scriptedit.SetSelectionForeColor(true, palette[ColorCollection.SCRIPTSELECTIONFORE].ToColor());
			scriptedit.SetSelectionBackColor(true, palette[ColorCollection.SCRIPTSELECTIONBACK].ToColor());
			scriptedit.Indicators[HIGHLIGHT_INDICATOR].ForeColor = palette[ColorCollection.SCRIPTINDICATOR].ToColor();

			Color foldbackground = palette[ColorCollection.SCRIPTFOLDBACK].ToColor();
			Color foldforeground = palette[ColorCollection.SCRIPTFOLDFORE].ToColor();
			scriptedit.SetFoldMarginColor(true, foldbackground);
			scriptedit.SetFoldMarginHighlightColor(true, foldbackground);
			for(int i = 25; i < 32; i++)
			{
				scriptedit.Markers[i].SetForeColor(foldbackground);
				scriptedit.Markers[i].SetBackColor(foldforeground);
			}

			appliedscriptpalette = palette;
		}

		public void SetupStyles(ScriptConfiguration config)
		{
			handler = General.Types.GetScriptHandler(config.ScriptType);
			handler.Initialize(this, config);

			functionbar.Enabled = (config.ScriptType != ScriptType.UNKNOWN);

			Configuration lexercfg = new Configuration();

			stylelookup = new Dictionary<int, ScriptStyleType>();
			
			scriptconfig = config;
			
			string[] resnames = General.ThisAssembly.GetManifestResourceNames();
			foreach(string rn in resnames)
			{
				if(rn.EndsWith(LEXERS_RESOURCE, StringComparison.OrdinalIgnoreCase))
				{
					Stream lexersdata = General.ThisAssembly.GetManifestResourceStream(rn);
					if(lexersdata != null)
					{
						StreamReader lexersreader = new StreamReader(lexersdata, Encoding.ASCII);

						lexercfg.InputConfiguration(lexersreader.ReadToEnd());

						lexersreader.Dispose();
					}

					break;
				}
			}

			scriptedit.ClearDocumentStyle();
			scriptedit.StyleResetDefault();
			
			string lexername = "lexer" + (int)scriptconfig.Lexer;
			if(!lexercfg.SettingExists(lexername)) throw new InvalidOperationException("Unknown lexer " + scriptconfig.Lexer + " specified in script configuration!");
			scriptedit.Lexer = scriptconfig.Lexer;

			if(!string.IsNullOrEmpty(scriptconfig.ExtraWordCharacters))
				scriptedit.WordChars += scriptconfig.ExtraWordCharacters;
			
			scriptedit.Styles[Style.Default].Font = General.Settings.ScriptFontName;
			scriptedit.Styles[Style.Default].Size = General.Settings.ScriptFontSize;
			scriptedit.Styles[Style.Default].Bold = General.Settings.ScriptFontBold;
			scriptedit.Styles[Style.Default].Italic = false;
			scriptedit.Styles[Style.Default].Underline = false;
			scriptedit.Styles[Style.Default].Case = StyleCase.Mixed;
			IReadOnlyList<PixelColor> palette = General.Colors.ScriptPalette;
			scriptedit.Styles[Style.Default].ForeColor = palette[ColorCollection.PLAINTEXT].ToColor();
			scriptedit.Styles[Style.Default].BackColor = palette[ColorCollection.SCRIPTBACKGROUND].ToColor();
			scriptedit.CaretPeriod = SystemInformation.CaretBlinkTime;
			
			scriptedit.UseTabs = General.Settings.ScriptUseTabs;
			scriptedit.TabWidth = General.Settings.ScriptTabWidth;
			scriptedit.DirectMessage(SCI_SETTABINDENTS, new IntPtr(1), IntPtr.Zero);
			scriptedit.DirectMessage(SCI_SETBACKSPACEUNINDENTS, new IntPtr(1), IntPtr.Zero);
			
			scriptedit.StyleClearAll();


			scriptedit.Styles[Style.Default].Bold = this.Font.Bold;
			scriptedit.Styles[Style.Default].Italic = this.Font.Italic;
			scriptedit.Styles[Style.Default].Underline = this.Font.Underline;

			for(int i = 0; i < 9; i++) scriptedit.SetKeywords(i, null);
			
			IDictionary dic = lexercfg.ReadSetting(lexername, new Hashtable());
			foreach(DictionaryEntry de in dic)
			{
				int stylenum;
				if(int.TryParse(de.Key.ToString(), out stylenum))
				{
					stylelookup.Add(stylenum, (ScriptStyleType)(int)de.Value);
				}
			}

			ApplyScriptColors(palette, refreshDefaultStyles: false);
			handler.SetKeywords(lexercfg, lexername);

			if(General.Settings.ScriptShowFolding && (scriptconfig.Lexer == Lexer.Cpp || (int)scriptconfig.Lexer == 35))
			{
				scriptedit.SetProperty("fold", "1");
				scriptedit.SetProperty("fold.compact", "0");
				scriptedit.SetProperty("fold.comment", "1");
				scriptedit.SetProperty("fold.preprocessor", "1");
				scriptedit.SetFoldFlags(FoldFlags.LineAfterContracted);

				scriptedit.Margins[2].Type = MarginType.Symbol;
				scriptedit.Margins[2].Mask = Marker.MaskFolders;
				scriptedit.Margins[2].Sensitive = true;
				scriptedit.Margins[2].Width = 12;

				scriptedit.Markers[Marker.Folder].Symbol = MarkerSymbol.BoxPlus;
				scriptedit.Markers[Marker.FolderOpen].Symbol = MarkerSymbol.BoxMinus;
				scriptedit.Markers[Marker.FolderEnd].Symbol = MarkerSymbol.BoxPlusConnected;
				scriptedit.Markers[Marker.FolderMidTail].Symbol = MarkerSymbol.TCorner;
				scriptedit.Markers[Marker.FolderOpenMid].Symbol = MarkerSymbol.BoxMinusConnected;
				scriptedit.Markers[Marker.FolderSub].Symbol = MarkerSymbol.VLine;
				scriptedit.Markers[Marker.FolderTail].Symbol = MarkerSymbol.LCorner;

				scriptedit.AutomaticFold = (AutomaticFold.Show | AutomaticFold.Click | AutomaticFold.Change);
			}
			else
			{
				scriptedit.SetProperty("fold", "0");
				scriptedit.SetProperty("fold.compact", "0");

				scriptedit.Margins[2].Type = MarginType.Symbol;
				scriptedit.Margins[2].Mask = 0;
				scriptedit.Margins[2].Sensitive = false;
				scriptedit.Margins[2].Width = 5;

				scriptedit.AutomaticFold = AutomaticFold.None;
			}

			this.PerformLayout();
		}
		
		public string GetCurrentWord()
		{
			return GetWordAt(scriptedit.CurrentPosition);
		}

		public string GetWordAt(int position)
		{
			return scriptedit.GetWordFromPosition(position);
		}

		public void UndoTransaction(Action callback)
		{
			scriptedit.BeginUndoAction();

			try
			{
				callback.Invoke();
			}
			finally
			{
				scriptedit.EndUndoAction();
			}
		}

		public void Undo()
		{
			scriptedit.Undo();
		}

		public void Redo()
		{
			scriptedit.Redo();
		}

		public void ClearUndoRedo()
		{
			scriptedit.EmptyUndoBuffer();
		}

		public void SetSavePoint()
		{
			scriptedit.SetSavePoint();
		}

		public void Cut()
		{
			scriptedit.Cut();
		}

		public void Copy()
		{
			scriptedit.Copy();
		}

		public void Paste()
		{
			scriptedit.Paste();
		}
		
		public void GrabFocus()
		{
			scriptedit.Focus();
		}

		public byte[] GetText()
		{
			return encoding.GetBytes(scriptedit.Text);
		}

		public void SetText(byte[] text)
		{
			scriptedit.Text = encoding.GetString(text);
		}

		public void InsertSnippet(string[] lines) 
		{
			List<string> processedlines = new List<string>(lines.Length);
			int curline = scriptedit.LineFromPosition(scriptedit.SelectionStart);
			int indent = scriptedit.Lines[scriptedit.CurrentLine].Indentation;
			string tabs = Environment.NewLine + GetIndentationString(indent);
			string spaces = new String(' ', General.Settings.ScriptTabWidth);
			string[] linebreak = { LINE_BREAK_MARKER };
			int entrypos = -1;
			int entryline = -1;

			foreach(string line in lines)
			{
				if(line.IndexOf(linebreak[0], StringComparison.Ordinal) != -1)
				{
					if(General.Settings.ScriptAllmanStyle)
						processedlines.AddRange(line.Split(linebreak, StringSplitOptions.RemoveEmptyEntries));
					else
						processedlines.Add(line.Replace(linebreak[0], " "));
				}
				else
				{
					processedlines.Add(line);
				}
			}

			for(int i = 0; i < processedlines.Count; i++) 
			{
				if(!scriptedit.UseTabs) processedlines[i] = processedlines[i].Replace("\t", spaces);

				if(entrypos == -1) 
				{
					int pos = processedlines[i].IndexOf(ENTRY_POSITION_MARKER, StringComparison.OrdinalIgnoreCase);
					if(pos != -1) 
					{
						processedlines[i] = processedlines[i].Remove(pos, 4);
						entryline = curline + i;
						entrypos = processedlines[i].Length - pos;
					}
				}
			}

			string text = string.Join(tabs, processedlines.ToArray());
			scriptedit.SelectionStart = scriptedit.WordStartPosition(scriptedit.CurrentPosition, true);
			scriptedit.SelectionEnd = scriptedit.WordEndPosition(scriptedit.CurrentPosition, true);
			scriptedit.ReplaceSelection(text);

			if(entrypos != -1) 
			{
				int pos = scriptedit.Lines[entryline].EndPosition - entrypos;
				if(scriptedit.Lines[entryline].Text.EndsWith(Environment.NewLine)) pos -= 2;
				scriptedit.SetEmptySelection(pos);
			}
		}

		public bool FindNext(FindReplaceOptions options, bool useselectionstart)
		{
			if(string.IsNullOrEmpty(options.FindText)) return false;

			if(scriptedit.ReadOnly && options.ReplaceWith != null)
			{
				if(options.SearchMode != FindReplaceSearchMode.CURRENT_FILE && OnFindNextWrapAround != null)
					return OnFindNextWrapAround(options);
				return false;
			}

			int startpos = (useselectionstart ? Math.Min(scriptedit.SelectionStart, scriptedit.SelectionEnd) : Math.Max(scriptedit.SelectionStart, scriptedit.SelectionEnd));

			scriptedit.TargetStart = startpos;
			scriptedit.TargetEnd = scriptedit.TextLength;
			scriptedit.SearchFlags = options.CaseSensitive ? SearchFlags.MatchCase : SearchFlags.None;
			if(options.WholeWord) scriptedit.SearchFlags |= SearchFlags.WholeWord;

			int result = scriptedit.SearchInTarget(options.FindText);
			
			if(result == -1)
			{
				if (options.WrapAroundDisabled)
					return false;

				if (options.SearchMode != FindReplaceSearchMode.CURRENT_FILE 
					&& OnFindNextWrapAround != null && OnFindNextWrapAround(options))
				{
					return true;
				}

				scriptedit.TargetStart = 0;
				scriptedit.TargetEnd = startpos;
				result = scriptedit.SearchInTarget(options.FindText);
			}

			if(result != -1)
			{
				SelectAndShow(result, result + options.FindText.Length);

				HighlightWord(options.FindText);

				return true;
			}

			return false;
		}

		public bool FindPrevious(FindReplaceOptions options)
		{
			if(string.IsNullOrEmpty(options.FindText)) return false;

			if(scriptedit.ReadOnly && options.ReplaceWith != null)
			{
				if(options.SearchMode != FindReplaceSearchMode.CURRENT_FILE && OnFindPreviousWrapAround != null)
					return OnFindPreviousWrapAround(options);
				return false;
			}

			int endpos = Math.Max(0, Math.Min(scriptedit.SelectionStart, scriptedit.SelectionEnd) - 1);

			scriptedit.TargetStart = endpos;
			scriptedit.TargetEnd = 0;
			scriptedit.SearchFlags = options.CaseSensitive ? SearchFlags.MatchCase : SearchFlags.None;
			if(options.WholeWord) scriptedit.SearchFlags |= SearchFlags.WholeWord;

			int result = scriptedit.SearchInTarget(options.FindText);

			if(result == -1)
			{
				if(options.SearchMode != FindReplaceSearchMode.CURRENT_FILE 
					&& OnFindPreviousWrapAround != null && OnFindPreviousWrapAround(options))
				{
					return true;
				}

				scriptedit.TargetStart = scriptedit.TextLength;
				scriptedit.TargetEnd = endpos;
				result = scriptedit.SearchInTarget(options.FindText);
			}

			if(result != -1)
			{
				SelectAndShow(result, result + options.FindText.Length);

				HighlightWord(options.FindText);

				return true;
			}

			return false;
		}

		public void IndentSelection(bool indent)
		{
			int startline = scriptedit.LineFromPosition(scriptedit.SelectionStart);
			int endline = scriptedit.LineFromPosition(scriptedit.SelectionEnd);

			for(int i = startline; i < endline + 1; i++)
			{
				scriptedit.Lines[i].Indentation += (indent ? General.Settings.ScriptTabWidth : -General.Settings.ScriptTabWidth);
			}
		}

		public void DuplicateLine()
		{
			
			var curline = scriptedit.Lines[scriptedit.CurrentLine];
			scriptedit.InsertText(curline.EndPosition, curline.Text);

			scriptedit.SetEmptySelection(curline.EndPosition + (scriptedit.SelectionStart - curline.Position));
		}

		internal List<CompilerError> UpdateNavigator(ScriptDocumentTab tab)
		{
			List<CompilerError> result = new List<CompilerError>();

			if(scriptedit.Text.Length == 0)
			{
				functionbar.Items.Clear();
				functionbar.Enabled = false;
				return result;
			}

			string prevtext = functionbar.Text;

			result = handler.UpdateFunctionBarItems(tab, new MemoryStream(GetText()), functionbar);

			functionbar.Enabled = (functionbar.Items.Count > 0);
			if(functionbar.Items.Count > 0)
			{
				preventchanges = true;

				if(!string.IsNullOrEmpty(prevtext))
				{
					foreach(var item in functionbar.Items)
					{
						if(item.ToString() == prevtext)
						{
							functionbar.Text = item.ToString();
							break;
						}
					}
				}

				if(string.IsNullOrEmpty(functionbar.Text))
					functionbar.Text = functionbar.Items[0].ToString();

				preventchanges = false;
			}

			return result;
		}

		#endregion

		#region ================== Utility methods

		internal ScriptStyleType GetScriptStyle(int scintillastyle)
		{
			return (stylelookup.ContainsKey(scintillastyle) ? stylelookup[scintillastyle] : ScriptStyleType.PlainText);
		}
		
		private void RegisterAutoCompleteImage(ImageIndex index, Bitmap image)
		{
			scriptedit.RegisterRgbaImage((int)index, image);
		}

		private void RegisterMarkerImage(ImageIndex index, Bitmap image)
		{
			scriptedit.Markers[(int)index].DefineRgbaImage(image);
			scriptedit.Markers[(int)index].Symbol = MarkerSymbol.RgbaImage;
		}

		private string GetIndentationString(int indent)
		{
			if(scriptedit.UseTabs)
			{
				string indentstr = string.Empty;
				int numtabs = indent / scriptedit.TabWidth;
				if(numtabs > 0) indentstr = new string('\t', numtabs);

				if(numtabs * scriptedit.TabWidth < indent)
				{
					int numspaces = indent - numtabs * scriptedit.TabWidth;
					indentstr += new string(' ', numspaces);
				}

				return indentstr;
			}
			else
			{
				return new string(' ', indent);
			}
		}

		private void HighlightWord(string text)
		{
			scriptedit.IndicatorCurrent = HIGHLIGHT_INDICATOR;
			scriptedit.IndicatorClearRange(0, scriptedit.TextLength);

			scriptedit.Indicators[HIGHLIGHT_INDICATOR].Style = IndicatorStyle.RoundBox;
			scriptedit.Indicators[HIGHLIGHT_INDICATOR].Under = true;
			scriptedit.Indicators[HIGHLIGHT_INDICATOR].ForeColor = General.Colors.ScriptPalette[ColorCollection.SCRIPTINDICATOR].ToColor();
			scriptedit.Indicators[HIGHLIGHT_INDICATOR].OutlineAlpha = 50;
			scriptedit.Indicators[HIGHLIGHT_INDICATOR].Alpha = 30;

			scriptedit.TargetStart = 0;
			scriptedit.TargetEnd = scriptedit.TextLength;
			scriptedit.SearchFlags = SearchFlags.WholeWord;

			while(scriptedit.SearchInTarget(text) != -1)
			{
				if(scriptedit.SelectionStart != scriptedit.TargetStart && scriptedit.SelectionEnd != scriptedit.TargetEnd)
				{
					scriptedit.IndicatorFillRange(scriptedit.TargetStart, scriptedit.TargetEnd - scriptedit.TargetStart);
				}

				scriptedit.TargetStart = scriptedit.TargetEnd;
				scriptedit.TargetEnd = scriptedit.TextLength;
			}
		}

		protected override bool ProcessCmdKey(ref Message msg, Keys keydata)
		{
			if(keydata == Keys.F3)
			{
				if(OnFindNext != null) OnFindNext();
				return true;
			}

			if(keydata == Keys.F2)
			{
				if(OnFindPrevious != null) OnFindPrevious();
				return true;
			}

			if(keydata == Keys.F5)
			{
				if(OnCompileScript != null) OnCompileScript();
				return true;
			}

			if(keydata == (Keys.Control | Keys.F))
			{
				if(OnOpenFindAndReplace != null) OnOpenFindAndReplace();
				return true;
			}

			if(keydata == (Keys.Control | Keys.G))
			{
				if(OnGoToLine != null) OnGoToLine();
				return true;
			}

			if(!scriptedit.ReadOnly && keydata == (Keys.Control | Keys.S))
			{
				if(OnExplicitSaveTab != null) OnExplicitSaveTab();
				return true;
			}

			if(keydata == (Keys.Control | Keys.O))
			{
				if(OnOpenScriptBrowser != null) OnOpenScriptBrowser();
				return true;
			}

			if(!scriptedit.ReadOnly && keydata == (Keys.Control | Keys.Space))
			{
				scriptedit.CallTipCancel();

				handler.ShowAutoCompletionList();
				return true;
			}

			if(!scriptedit.ReadOnly && keydata == Keys.Tab && !scriptedit.AutoCActive)
			{
				string curword = GetCurrentWord().ToLowerInvariant();
				if(scriptconfig.Snippets.Contains(curword) && scriptedit.CurrentPosition == scriptedit.WordEndPosition(scriptedit.CurrentPosition, true))
				{
					InsertSnippet(scriptconfig.GetSnippet(curword));
					return true;
				}
			}

			Actions.Action[] actions = General.Actions.GetActionsByKey((int)keydata);
			foreach(Actions.Action action in actions)
			{
				if(action.ShortName == "savescreenshot" || action.ShortName == "saveeditareascreenshot") return true;
			}

			return base.ProcessCmdKey(ref msg, keydata);
		}

		#endregion
		
		#region ================== Events
		
		protected override void OnLayout(LayoutEventArgs e)
		{
			base.OnLayout(e);

			if(functionbar.Visible)
			{
				scriptpanel.Top = functionbar.Bottom + 6;
				scriptpanel.Height = this.ClientSize.Height - scriptpanel.Top;
			}
			else
			{
				scriptpanel.Top = 0;
				scriptpanel.Height = this.ClientSize.Height;
			}
		}

		private void scriptedit_TextChanged(object sender, EventArgs e)
		{
			int curlinenumbercharlength = scriptedit.Lines.Count.ToString().Length;

			if(curlinenumbercharlength != linenumbercharlength)
			{
				const int padding = 2;
				scriptedit.Margins[1].Width = scriptedit.TextWidth(Style.LineNumber, new string('9', curlinenumbercharlength + 1)) + padding;
				linenumbercharlength = curlinenumbercharlength;
			}
			
			if(OnTextChanged != null) OnTextChanged(this, EventArgs.Empty);
		}

		private void scriptedit_CharAdded(object sender, CharAddedEventArgs e)
		{
			scriptedit.CallTipCancel();

			if(caretoffset != 0)
			{
				scriptedit.SetEmptySelection(scriptedit.SelectionStart + caretoffset);
				caretoffset = 0;
				if(!expandcodeblock) return;
			}

			if(expandcodeblock)
			{
				if(scriptedit.CurrentLine > 0)
				{
					string linetext = scriptedit.Lines[scriptedit.CurrentLine - 1].Text;
					int blockopenpos = (string.IsNullOrEmpty(scriptconfig.CodeBlockOpen) ? -1 : linetext.LastIndexOf(scriptconfig.CodeBlockOpen, StringComparison.Ordinal));
					if(blockopenpos != -1)
					{
						string linestart = linetext.Substring(0, blockopenpos).Trim();
						if(linestart.Length > 0)
						{
							scriptedit.InsertText(scriptedit.Lines[scriptedit.CurrentLine - 1].Position + blockopenpos, 
								Environment.NewLine + GetIndentationString(scriptedit.Lines[scriptedit.CurrentLine - 1].Indentation));
						}
					}
				}

				expandcodeblock = false;
				return;
			}

			if(General.Settings.ScriptAutoCloseBrackets)
			{
				bool endpos = (scriptedit.CurrentPosition == scriptedit.TextLength);
				if(!string.IsNullOrEmpty(scriptconfig.CodeBlockOpen) && e.Char == scriptconfig.CodeBlockOpen[0] && !string.IsNullOrEmpty(scriptconfig.CodeBlockClose) &&
					(endpos || (char)scriptedit.GetCharAt(scriptedit.CurrentPosition + 1) != scriptconfig.CodeBlockClose[0]))
				{
					scriptedit.InsertText(scriptedit.CurrentPosition, scriptconfig.CodeBlockClose);
					return;
				}
				
				if(!string.IsNullOrEmpty(scriptconfig.FunctionOpen) && e.Char == scriptconfig.FunctionOpen[0] && !string.IsNullOrEmpty(scriptconfig.FunctionClose) &&
					(endpos || (char)scriptedit.GetCharAt(scriptedit.CurrentPosition + 1) != scriptconfig.FunctionClose[0]))
				{
					scriptedit.InsertText(scriptedit.CurrentPosition, scriptconfig.FunctionClose);
					return;
				}
				
				if(!string.IsNullOrEmpty(scriptconfig.ArrayOpen) && e.Char == scriptconfig.ArrayOpen[0] && !string.IsNullOrEmpty(scriptconfig.ArrayClose) &&
					(endpos || (char)scriptedit.GetCharAt(scriptedit.CurrentPosition + 1) != scriptconfig.ArrayClose[0]))
				{
					scriptedit.InsertText(scriptedit.CurrentPosition, scriptconfig.ArrayClose);
					return;
				}
			}

			if(!scriptedit.ReadOnly && General.Settings.ScriptAutoShowAutocompletion)
			{
				handler.ShowAutoCompletionList();
			}
		}

		private void scriptedit_UpdateUI(object sender, UpdateUIEventArgs e)
		{
			if(scriptedit.SelectedText != highlightedword)
			{
				if(!string.IsNullOrEmpty(scriptedit.SelectedText) && scriptedit.GetWordFromPosition(scriptedit.SelectionStart) == scriptedit.SelectedText)
				{
					HighlightWord(scriptedit.SelectedText);
				}
				else
				{
					scriptedit.IndicatorCurrent = HIGHLIGHT_INDICATOR;
					scriptedit.IndicatorClearRange(0, scriptedit.TextLength);
				}

				highlightedword = scriptedit.SelectedText;
			}
			
			int caretpos = scriptedit.CurrentPosition;
			if(lastcaretpos != caretpos && scriptconfig.BraceChars.Count > 0)
			{
				lastcaretpos = caretpos;
				int bracepos1 = -1;

				if(caretpos > 0 && scriptconfig.BraceChars.Contains((char)scriptedit.GetCharAt(caretpos - 1)))
					bracepos1 = (caretpos - 1);
				else if(scriptconfig.BraceChars.Contains((char)(scriptedit.GetCharAt(caretpos))))
					bracepos1 = caretpos;

				if(bracepos1 > -1)
				{
					int bracepos2 = scriptedit.BraceMatch(bracepos1);
					if(bracepos2 == Scintilla.InvalidPosition)
						scriptedit.BraceBadLight(bracepos1);
					else
						scriptedit.BraceHighlight(bracepos1, bracepos2);
				}
				else
				{
					scriptedit.BraceHighlight(Scintilla.InvalidPosition, Scintilla.InvalidPosition);
				}
			}
		}

		private void scriptedit_InsertCheck(object sender, InsertCheckEventArgs e)
		{
			if(!expandcodeblock && General.Settings.ScriptAutoIndent && e.Text == "\r\n")
			{
				string linetext = scriptedit.Lines[scriptedit.CurrentLine].Text;
				int selectionpos = scriptedit.SelectionStart - scriptedit.Lines[scriptedit.CurrentLine].Position;
				int indent = 0;
				for(int i = 0; i < selectionpos; i++)
				{
					switch(linetext[i])
					{
						case  ' ': indent++; break;
						case '\t': indent += scriptedit.TabWidth; break;
						default: i = selectionpos; break;
					}
				}

				int initialindent = indent;

				int blockopenpos = (string.IsNullOrEmpty(scriptconfig.CodeBlockOpen) ? -1 : linetext.LastIndexOf(scriptconfig.CodeBlockOpen, selectionpos, StringComparison.Ordinal));
				int blockclosepos = (string.IsNullOrEmpty(scriptconfig.CodeBlockOpen) ? -1 : linetext.IndexOf(scriptconfig.CodeBlockClose, selectionpos, StringComparison.Ordinal));

				bool addindent = (blockopenpos != -1 && blockopenpos < selectionpos) && (blockclosepos == -1 || (blockopenpos < blockclosepos && blockclosepos >= selectionpos));
				if(addindent) indent += scriptedit.TabWidth;

				string indentstr = GetIndentationString(indent);

				expandcodeblock = General.Settings.ScriptAllmanStyle;

				if(addindent && blockclosepos != -1)
				{
					string initialindentstr = GetIndentationString(initialindent);
					indentstr += Environment.NewLine + initialindentstr;
					
					caretoffset = -(initialindentstr.Length + Environment.NewLine.Length);
				}

				e.Text += indentstr;
			}
		}

		private void scriptedit_AutoCCompleted(object sender, AutoCSelectionEventArgs e)
		{
			string[] lines = scriptconfig.GetSnippet(e.Text);
			if(lines != null)
			{
				InsertSnippet(lines);
			}
			else
			{
				string definition = scriptconfig.GetFunctionDefinition(e.Text);
				if(!string.IsNullOrEmpty(definition))
				{
					int entrypos = definition.IndexOf(ENTRY_POSITION_MARKER, StringComparison.OrdinalIgnoreCase);
					
					if(e.Text.StartsWith("$") || entrypos != -1)
					{
						if(entrypos != -1) definition = definition.Remove(entrypos, 4);
						
						int startpos = scriptedit.WordStartPosition(scriptedit.CurrentPosition, true);
						scriptedit.SelectionStart = startpos;
						scriptedit.SelectionEnd = scriptedit.WordEndPosition(scriptedit.CurrentPosition, true);
						scriptedit.ReplaceSelection(definition);

						if(entrypos != -1) scriptedit.SetEmptySelection(startpos + entrypos);
					}
				}
			}
		}

		private void functionbar_SelectedIndexChanged(object sender, EventArgs e)
		{
			if(!preventchanges && functionbar.SelectedItem is ScriptItem)
			{
				ScriptItem si = (ScriptItem)functionbar.SelectedItem;
				EnsureLineVisible(LineFromPosition(si.CursorPosition));
				scriptedit.SelectionStart = si.CursorPosition;
				scriptedit.SelectionEnd = si.CursorPosition;

				scriptedit.Focus();
			}
		}

		private void functionbar_DropDown(object sender, EventArgs e)
		{
			if(OnFunctionBarDropDown != null) OnFunctionBarDropDown(sender, e);
		}
		
		#endregion

		#region ================== Context menu Events

		private void contextmenu_Opening(object sender, System.ComponentModel.CancelEventArgs e)
		{
			menuundo.Enabled = scriptedit.CanUndo;
			menuredo.Enabled = scriptedit.CanRedo;

			bool cancopy = (scriptedit.SelectionEnd > scriptedit.SelectionStart);
			menucut.Enabled = cancopy;
			menucopy.Enabled = cancopy;
			menupaste.Enabled = scriptedit.CanPaste;
			menudelete.Enabled = cancopy;

			menufindusages.Enabled = !string.IsNullOrEmpty(scriptedit.GetWordFromPosition(scriptedit.SelectionStart));
		}

		private void menuundo_Click(object sender, EventArgs e)
		{
			scriptedit.Undo();
		}

		private void menuredo_Click(object sender, EventArgs e)
		{
			scriptedit.Redo();
		}

		private void menucut_Click(object sender, EventArgs e)
		{
			scriptedit.Cut();
		}

		private void menucopy_Click(object sender, EventArgs e)
		{
			scriptedit.Copy();
		}

		private void menupaste_Click(object sender, EventArgs e)
		{
			scriptedit.Paste();
		}

		private void menudelete_Click(object sender, EventArgs e)
		{
			scriptedit.DeleteRange(scriptedit.SelectionStart, scriptedit.SelectionEnd - scriptedit.SelectionStart);
		}

		private void menuduplicateline_Click(object sender, EventArgs e)
		{
			DuplicateLine();
		}

		private void menuselectall_Click(object sender, EventArgs e)
		{
			scriptedit.SelectAll();
		}

		#endregion

	}
}