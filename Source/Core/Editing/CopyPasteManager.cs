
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
using System.Runtime.InteropServices;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Actions;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.GZBuilder.Data;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Types;
using CodeImp.DoomBuilder.Windows;
using CodeImp.DoomBuilder.VisualModes;

#endregion

namespace CodeImp.DoomBuilder.Editing
{
	public class CopyPasteManager
	{
		#region ================== Constants
		
		private const string CLIPBOARD_DATA_FORMAT = "GZDOOM_BUILDER_GEOMETRY";
		private const string CLIPBOARD_DATA_FORMAT_DB2 = "DOOM_BUILDER_GEOMETRY";

		#endregion
		
		#region ================== Variables
		
		private bool isdisposed;
		
		private string lastprefabfile;
		
		#endregion
		
		#region ================== Properties
		
		public bool IsDisposed { get { return isdisposed; } }
		public bool IsPreviousPrefabAvailable { get { return (lastprefabfile != null); } }

		#endregion
		
		#region ================== Constructor / Disposer
		
		internal CopyPasteManager()
		{
			
			General.Actions.BindMethods(this);
			
			GC.SuppressFinalize(this);
		}

		internal void Dispose()
		{
			if(!isdisposed)
			{
				General.Actions.UnbindMethods(this);
				
				isdisposed = true;
			}
		}
		
		#endregion
		
		#region ================== Methods
		
		private static MemoryStream MakePrefab()
		{
			if(General.Plugins.OnCopyBegin())
			{
				if(General.Editing.Mode.OnCopyBegin())
				{
					MapSet copyset = General.Map.Map.CloneMarked();
					
					if(!(General.Map.FormatInterface is UniversalMapSetIO)) copyset.TranslateToUDMF(General.Map.FormatInterface.GetType());

					MemoryStream memstream = new MemoryStream();
					UniversalStreamWriter writer = new UniversalStreamWriter();
					writer.RememberCustomTypes = false;
					writer.Write(copyset, memstream, null);

					memstream.Seek(0, SeekOrigin.Begin);
					MemoryStream compressed = SharpCompressHelper.CompressStream(memstream);

					memstream.Dispose();
					General.Editing.Mode.OnCopyEnd();
					General.Plugins.OnCopyEnd();
					return compressed;
				}
			}

			return null;
		}

		public void InsertPrefabStream(Stream stream, PasteOptions options)
		{
			General.Editing.DisengageVolatileMode();

			if(General.Plugins.OnPasteBegin(options))
			{
				if(General.Editing.Mode.OnPasteBegin(options))
				{
					Cursor oldcursor = Cursor.Current;
					Cursor.Current = Cursors.WaitCursor;
					
					if(stream != null)
						PastePrefab(stream, options);
					
					General.MainWindow.UpdateInterface();
					
					Cursor.Current = oldcursor;
				}
			}
		}
		
		private static void PastePrefab(Stream filedata, PasteOptions options)
		{
			General.MainWindow.DisplayStatus(StatusType.Action, "Inserted prefab.");
			General.Map.UndoRedo.CreateUndo("Insert prefab");
			
			MemoryStream memstream;
			
			try 
			{
				memstream = SharpCompressHelper.DecompressStream(filedata);
				memstream.Seek(0, SeekOrigin.Begin);
			}
			catch(Exception e)
			{
				General.ErrorLogger.Add(ErrorType.Error, e.GetType().Name + " while reading prefab from file: " + e.Message);
				General.WriteLogLine(e.StackTrace);
				General.ShowErrorMessage("Unable to load prefab. See log file for error details.", MessageBoxButtons.OK);
				return;
			}
			
			General.Map.Map.ClearAllMarks(true);
			
			UniversalStreamReader reader = new UniversalStreamReader(General.Map.FormatInterface.UIFields);
			reader.StrictChecking = false;
			General.Map.Map.BeginAddRemove();

			try
			{
				reader.Read(General.Map.Map, memstream);
			}
			catch(Exception e)
			{
				General.ErrorLogger.Add(ErrorType.Error, "Unable to load prefab. " + e.GetType().Name + ": " + e.Message);
				General.ShowErrorMessage("Unable to load prefab." + Environment.NewLine + Environment.NewLine + e.Message, MessageBoxButtons.OK);
				return;
			}
			finally
			{
				General.Map.Map.EndAddRemove();
			}
			
			General.Map.Map.InvertAllMarks();
			
			if(!(General.Map.FormatInterface is UniversalMapSetIO)) General.Map.Map.TranslateFromUDMF();

			if(options.ChangeTags == PasteOptions.TAGS_REMOVE) Tools.RemoveMarkedTags();
			if(options.ChangeTags == PasteOptions.TAGS_RENUMBER) Tools.RenumberMarkedTags();
			if(options.RemoveActions) Tools.RemoveMarkedActions();
			
			memstream.Dispose();
			General.Map.Map.UpdateConfiguration();
			General.Map.ThingsFilter.Update();
			General.Editing.Mode.OnPasteEnd(options);
			General.Plugins.OnPasteEnd(options);
		}
		
		public static bool DoCopySelection(string desc)
		{
			if(General.Editing.Mode.Attributes.AllowCopyPaste)
			{
				if(General.Plugins.OnCopyBegin())
				{
					if(General.Editing.Mode.OnCopyBegin())
					{
						bool oldmapischanged = General.Map.IsChanged;

						General.MainWindow.DisplayStatus(StatusType.Action, desc);

						MapSet copyset = General.Map.Map.CloneMarked();

						if(!(General.Map.FormatInterface is UniversalMapSetIO)) copyset.TranslateToUDMF(General.Map.FormatInterface.GetType());

						MemoryStream memstream = new MemoryStream();
						ClipboardStreamWriter writer = new ClipboardStreamWriter();
						writer.Write(copyset, memstream);

						try
						{
							#if !MONO_WINFORMS
							DataObject copydata = new DataObject();
							copydata.SetData(CLIPBOARD_DATA_FORMAT, memstream);
							Clipboard.SetDataObject(copydata, true, 5, 200);
							#else
							Clipboard.SetText(CLIPBOARD_DATA_FORMAT + Convert.ToBase64String(memstream.ToArray()));
							#endif
						}
						catch(ExternalException)
						{
							General.Interface.DisplayStatus(StatusType.Warning, "Failed to perform a Clipboard operation...");
							memstream.Dispose();
							return false;
						}

						if (oldmapischanged == false)
							General.Map.ForceMapIsChangedFalse();

						memstream.Dispose();
						General.Editing.Mode.OnCopyEnd();
						General.Plugins.OnCopyEnd();
						return true;
					}
				}
			}
			else
			{
				General.MessageBeep(MessageBeepType.Warning);
			}
			
			return false;
		}
		
		public static void DoPasteSelection(PasteOptions options)
		{
			if(General.Editing.Mode.Attributes.AllowCopyPaste)
			{
				#if !MONO_WINFORMS
				bool havepastedata = Clipboard.ContainsData(CLIPBOARD_DATA_FORMAT);
				bool havedb2pastedata = Clipboard.ContainsData(CLIPBOARD_DATA_FORMAT_DB2);
				#else
				bool havepastedata = Clipboard.ContainsText() && Clipboard.GetText().Length > CLIPBOARD_DATA_FORMAT.Length && Clipboard.GetText().Substring(0, CLIPBOARD_DATA_FORMAT.Length) == CLIPBOARD_DATA_FORMAT;
				bool havedb2pastedata = false;
				#endif
				
				if(havepastedata || havedb2pastedata)
				{
					General.Editing.DisengageVolatileMode();
					
					if(General.Plugins.OnPasteBegin(options))
					{
						if(General.Editing.Mode.OnPasteBegin(options.Copy()))
						{
							General.MainWindow.DisplayStatus(StatusType.Action, "Pasted selected elements.");
							General.Map.UndoRedo.CreateUndo("Paste");

							General.Map.Map.ClearAllMarks(true);

							if(havepastedata)
							{
								#if !MONO_WINFORMS
								using(Stream memstream = (Stream)Clipboard.GetData(CLIPBOARD_DATA_FORMAT))
								#else
								using(Stream memstream = new MemoryStream(Convert.FromBase64String(((string)Clipboard.GetData(DataFormats.Text)).Substring(CLIPBOARD_DATA_FORMAT.Length))))
								#endif
								{
									if (memstream == null) return;
									
									memstream.Seek(0, SeekOrigin.Begin);

									ClipboardStreamReader reader = new ClipboardStreamReader();
									General.Map.Map.BeginAddRemove();
									bool success = reader.Read(General.Map.Map, memstream);
									General.Map.Map.EndAddRemove();
									if(!success)
									{
										General.Map.UndoRedo.WithdrawUndo();
										General.Map.Map.ClearAllMarks(true);
									}
								}
							}
							else if(havedb2pastedata)
							{
								using(Stream memstream = (Stream)Clipboard.GetData(CLIPBOARD_DATA_FORMAT_DB2))
								{
									if (memstream == null) return;
								
									UniversalStreamReader reader = new UniversalStreamReader(new Dictionary<MapElementType, Dictionary<string, UniversalType>>());
									reader.StrictChecking = false;
									General.Map.Map.BeginAddRemove();
									reader.Read(General.Map.Map, memstream);
									General.Map.Map.EndAddRemove();
								}
							}
							else
							{
								throw new NotImplementedException("Unknown clipboard data format!");
							}
							
							General.Map.Map.InvertAllMarks();

							List<Thing> things = General.Map.Map.GetMarkedThings(true);
							int totalpasted = things.Count;
							totalpasted += General.Map.Map.GetMarkedVertices(true).Count;
							totalpasted += General.Map.Map.GetMarkedLinedefs(true).Count;
							totalpasted += General.Map.Map.GetMarkedSidedefs(true).Count;
							totalpasted += General.Map.Map.GetMarkedSectors(true).Count;
							
							if(totalpasted > 0)
							{
								if(!(General.Map.FormatInterface is UniversalMapSetIO)) General.Map.Map.TranslateFromUDMF();

								if(options.ChangeTags == PasteOptions.TAGS_REMOVE) Tools.RemoveMarkedTags();
								if(options.ChangeTags == PasteOptions.TAGS_RENUMBER) Tools.RenumberMarkedTags();
								if(options.RemoveActions) Tools.RemoveMarkedActions();
								
								foreach(Thing t in things) t.UpdateConfiguration();
								General.Map.ThingsFilter.Update();
								General.Editing.Mode.OnPasteEnd(options.Copy());
								General.Plugins.OnPasteEnd(options);
							}
						}
					}
				}
				else
				{
                    if (!(General.Editing.Mode is VisualMode))
                    {
                        General.MessageBeep(MessageBeepType.Warning);
                    }
                }
			}
			else
			{
				General.MessageBeep(MessageBeepType.Warning);
			}
		}
		
#endregion
		
#region ================== Actions
		
		[BeginAction("copyselection")]
		public void CopySelection()
		{
			DoCopySelection("Copied selected elements.");
		}
		
		[BeginAction("cutselection")]
		public void CutSelection()
		{
			if(DoCopySelection("Cut selected elements."))
			{
				Actions.Action deleteitem = General.Actions["builder_deleteitem"];
				if(deleteitem.BeginBound)
				{
					deleteitem.Begin();
					deleteitem.End();
				}
				else
				{
					General.Interface.DisplayStatus(StatusType.Warning, "Cannot remove that in this mode.");
				}
			}
		}
		
		[BeginAction("pasteselectionspecial")]
		public void PasteSelectionSpecial()
		{
			if(General.Editing.Mode.Attributes.AllowCopyPaste)
			{
				PasteOptionsForm form = new PasteOptionsForm();
				DialogResult result = form.ShowDialog(General.MainWindow);
				if(result == DialogResult.OK) DoPasteSelection(form.Options);
				form.Dispose();
			}
			else
			{
				General.MessageBeep(MessageBeepType.Warning);
			}
		}
		
		[BeginAction("pasteselection")]
		public void PasteSelection()
		{
			DoPasteSelection(General.Settings.PasteOptions);
		}

		[BeginAction("createprefab")]
		public void CreatePrefab()
		{
			if(General.Editing.Mode.Attributes.AllowCopyPaste)
			{
				Cursor oldcursor = Cursor.Current;
				Cursor.Current = Cursors.WaitCursor;
				
				MemoryStream data = MakePrefab();
				if(data != null)
				{
					Cursor.Current = oldcursor;
					
					SaveFileDialog savefile = new SaveFileDialog();
					savefile.Filter = "Doom Builder Prefabs (*.dbprefab)|*.dbprefab";
					savefile.Title = "Save Prefab As";
					savefile.AddExtension = true;
					savefile.CheckPathExists = true;
					savefile.OverwritePrompt = true;
					savefile.ValidateNames = true;
					if(savefile.ShowDialog(General.MainWindow) == DialogResult.OK)
					{
						try
						{
							Cursor.Current = Cursors.WaitCursor;
							if(File.Exists(savefile.FileName)) File.Delete(savefile.FileName);
							File.WriteAllBytes(savefile.FileName, data.ToArray());
						}
						catch(Exception e)
						{
							Cursor.Current = oldcursor;
							General.ErrorLogger.Add(ErrorType.Error, e.GetType().Name + " while writing prefab to file: " + e.Message);
							General.WriteLogLine(e.StackTrace);
							General.ShowErrorMessage("Error while writing prefab to file! See log file for error details.", MessageBoxButtons.OK);
						}
					}
					data.Dispose();
				}
				else
				{
					General.MessageBeep(MessageBeepType.Warning);
				}
				
				General.MainWindow.UpdateInterface();
				Cursor.Current = oldcursor;
			}
			else
			{
				General.MessageBeep(MessageBeepType.Warning);
			}
		}
		
		[BeginAction("insertprefabfile")]
		public void InsertPrefabFile()
		{
			if(General.Editing.Mode.Attributes.AllowCopyPaste)
			{
				PasteOptions options = General.Settings.PasteOptions.Copy();

				General.Editing.DisengageVolatileMode();

				if(General.Plugins.OnPasteBegin(options))
				{
					if(General.Editing.Mode.OnPasteBegin(options))
					{
						Cursor oldcursor = Cursor.Current;

						OpenFileDialog openfile = new OpenFileDialog();
						openfile.Filter = "Doom Builder Prefabs (*.dbprefab)|*.dbprefab";
						openfile.Title = "Open Prefab";
						openfile.AddExtension = false;
						openfile.CheckFileExists = true;
						openfile.Multiselect = false;
						openfile.ValidateNames = true;
						if(openfile.ShowDialog(General.MainWindow) == DialogResult.OK)
						{
							FileStream stream = null;

							try
							{
								Cursor.Current = Cursors.WaitCursor;
								stream = File.OpenRead(openfile.FileName);
							}
							catch(Exception e)
							{
								Cursor.Current = oldcursor;
								General.ErrorLogger.Add(ErrorType.Error, e.GetType().Name + " while reading prefab from file: " + e.Message);
								General.WriteLogLine(e.StackTrace);
								General.ShowErrorMessage("Error while reading prefab from file! See log file for error details.", MessageBoxButtons.OK);
							}

							if(stream != null)
							{
								PastePrefab(stream, options);
								lastprefabfile = openfile.FileName;
								stream.Dispose();
							}
							General.MainWindow.UpdateInterface();
						}

						Cursor.Current = oldcursor;
					}
				}
			}
			else
			{
				General.MessageBeep(MessageBeepType.Warning);
			}
		}
		
		[BeginAction("insertpreviousprefab")]
		public void InsertPreviousPrefab()
		{
			if(General.Editing.Mode.Attributes.AllowCopyPaste)
			{
				PasteOptions options = General.Settings.PasteOptions.Copy();

				if(IsPreviousPrefabAvailable)
				{
					if(File.Exists(lastprefabfile))
					{
						General.Editing.DisengageVolatileMode();

						if(General.Plugins.OnPasteBegin(options))
						{
							if(General.Editing.Mode.OnPasteBegin(options))
							{
								Cursor oldcursor = Cursor.Current;
								FileStream stream = null;

								try
								{
									Cursor.Current = Cursors.WaitCursor;
									stream = File.OpenRead(lastprefabfile);
								}
								catch(Exception e)
								{
									Cursor.Current = oldcursor;
									General.ErrorLogger.Add(ErrorType.Error, e.GetType().Name + " while reading prefab from file: " + e.Message);
									General.WriteLogLine(e.StackTrace);
									General.ShowErrorMessage("Error while reading prefab from file! See log file for error details.", MessageBoxButtons.OK);
								}

								if(stream != null)
								{
									PastePrefab(stream, options);
									stream.Dispose();
								}
								General.MainWindow.UpdateInterface();
								Cursor.Current = oldcursor;
							}
						}
					}
					else
					{
						General.MessageBeep(MessageBeepType.Warning);
						lastprefabfile = null;
						General.MainWindow.UpdateInterface();
					}
				}
				else
				{
					General.MessageBeep(MessageBeepType.Warning);
				}
			}
			else
			{
				General.MessageBeep(MessageBeepType.Warning);
			}
		}
		
#endregion
	}
}
