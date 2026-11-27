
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
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Windows;
using System.Reflection;
using System.Globalization;
using System.Threading;
using System.Diagnostics;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	public partial class ErrorCheckForm : DelayedForm
	{
		#region ================== Constants

		#endregion

		#region ================== Delegates

		private delegate void CallVoidMethodDeletage();
		private delegate void CallIntMethodDelegate(int i);
		private delegate void CallResultMethodDelegate(ErrorResult r);
		
		#endregion
		
		#region ================== Variables
		
		private volatile bool running;
		private volatile bool stoprequested;
		private Thread checksthread;
		private BlockMap<BlockEntry> blockmap;
		private Size initialsize;
		private List<ErrorResult> resultslist;
		private List<Type> hiddentresulttypes;
		private bool bathselectioninprogress;
		private long blockmapversion = -1;
		private readonly object pendingresultslock = new object();
		private readonly List<ErrorResult> pendingresults = new List<ErrorResult>();
		private bool pendingresultsupdate;
		private readonly object pendingprogresslock = new object();
		private int pendingprogress;
		private bool pendingprogressupdate;
		
		#endregion

		#region ================== Properties
		
		public List<ErrorResult> SelectedResults { 
			get 
			{
				List<ErrorResult> selection = new List<ErrorResult>();
				foreach(Object ro in results.SelectedItems)
				{
					ErrorResult result = ro as ErrorResult;
					if(result == null) continue;
					selection.Add(result);
				}
				return selection;
			} 
		}
		public BlockMap<BlockEntry> BlockMap { get { return blockmap; } }
		
		#endregion
		
		#region ================== Constructor / Show

		public ErrorCheckForm()
		{
			InitializeComponent();
			
			Type[] checkertypes = BuilderPlug.Me.FindClasses(typeof(ErrorChecker));
			foreach(Type t in checkertypes)
			{
				object[] attr = t.GetCustomAttributes(typeof(ErrorCheckerAttribute), true);
				if(attr.Length > 0)
				{
					ErrorChecker checker;

					try
					{
						checker = (ErrorChecker)Assembly.GetExecutingAssembly().CreateInstance(t.FullName, false, BindingFlags.Default, null, null, CultureInfo.CurrentCulture, new object[0]);
					}
					catch(TargetInvocationException ex)
					{
						Exception actual = ex.InnerException ?? ex;
						General.ErrorLogger.Add(ErrorType.Error, "Failed to create class instance \"" + t.Name + "\"");
						General.WriteLogLine(actual.GetType().Name + ": " + actual.Message);
						continue;
					}
					catch(Exception ex)
					{
						General.ErrorLogger.Add(ErrorType.Error, "Failed to create class instance \"" + t.Name + "\"");
						General.WriteLogLine(ex.GetType().Name + ": " + ex.Message);
						continue;
					}

					if(checker.SkipCheck) continue;
					
					ErrorCheckerAttribute checkerattr = (attr[0] as ErrorCheckerAttribute);

					string checkclassname = t.Name.ToLowerInvariant();
					CheckBox c = checks.Add(checkerattr.DisplayName, t);
					c.Checked = General.Settings.ReadPluginSetting("errorchecks." + checkclassname, checkerattr.DefaultChecked);
				}
			}
			checks.Sort();

			initialsize = this.Size;
			resultslist = new List<ErrorResult>();
			hiddentresulttypes = new List<Type>();
		}
		
		public void Show(Form owner)
		{
			checks.PerformLayout();
			buttoncheck.Top = checks.Bottom + 14;
			resultspanel.Top = buttoncheck.Bottom + 14;
			this.Text = "Map Analysis";

			resultspanel.Visible = false;
			this.Size = new Size(initialsize.Width, this.Height - this.ClientSize.Height + resultspanel.Top);
			this.MinimumSize = this.Size;
			this.MaximumSize = this.Size;
			
			base.Show(owner);
		}
		
		#endregion
		
		#region ================== Thread Calls

		public void SubmitResult(ErrorResult result)
		{
			if(results.InvokeRequired)
			{
				bool schedule;
				lock(pendingresultslock)
				{
					pendingresults.Add(result);
					schedule = !pendingresultsupdate;
					pendingresultsupdate = true;
				}

				if(schedule)
				{
					try { BeginInvoke(new CallVoidMethodDeletage(FlushPendingResults)); }
					catch(ObjectDisposedException) { }
					catch(InvalidOperationException) { }
				}
			}
			else
			{
				if(!result.IsHidden && !hiddentresulttypes.Contains(result.GetType()))
				{
					results.Items.Add(result);
				}
				resultslist.Add(result);
				UpdateTitle();
			}
		}

		private void FlushPendingResults()
		{
			ErrorResult[] batch;
			lock(pendingresultslock)
			{
				batch = pendingresults.ToArray();
				pendingresults.Clear();
				pendingresultsupdate = false;
			}

			if(batch.Length == 0) return;
			List<ErrorResult> visible = new List<ErrorResult>(batch.Length);
			foreach(ErrorResult result in batch)
			{
				if(!result.IsHidden && !hiddentresulttypes.Contains(result.GetType())) visible.Add(result);
				resultslist.Add(result);
			}

			if(visible.Count > 0)
			{
				results.BeginUpdate();
				results.Items.AddRange(visible.ToArray());
				results.EndUpdate();
			}
			UpdateTitle();
		}

		private void SetProgressMaximum(int maximum)
		{
			if(progress.InvokeRequired)
			{
				CallIntMethodDelegate d = SetProgressMaximum;
				try { progress.Invoke(d, maximum); }
				catch(ThreadInterruptedException) { }
			}
			else
			{
				progress.Maximum = maximum;
			}
		}

		public void AddProgressValue(int value)
		{
			if(progress.InvokeRequired)
			{
				bool schedule;
				lock(pendingprogresslock)
				{
					pendingprogress += value;
					schedule = !pendingprogressupdate;
					pendingprogressupdate = true;
				}

				if(schedule)
				{
					try { BeginInvoke(new CallVoidMethodDeletage(FlushPendingProgress)); }
					catch(ObjectDisposedException) { }
					catch(InvalidOperationException) { }
				}
			}
			else
			{
				progress.Value = Math.Min(progress.Maximum, progress.Value + value);
			}
		}

		private void FlushPendingProgress()
		{
			int value;
			lock(pendingprogresslock)
			{
				value = pendingprogress;
				pendingprogress = 0;
				pendingprogressupdate = false;
			}

			if(value > 0)
				progress.Value = Math.Min(progress.Maximum, progress.Value + value);
		}

		private void UpdateTitle()
		{
			int hiddencount = resultslist.Count - results.Items.Count;
			string title = "Map Analysis [" + resultslist.Count + " results";
			if(hiddencount > 0) title += hiddencount + " hidden";
			title += ", " + results.SelectedItems.Count + " selected";
			this.Text = title + @"]";
		}
		
		private void StopChecking()
		{
			if(this.InvokeRequired)
			{
				CallVoidMethodDeletage d = StopChecking;
				try { BeginInvoke(d); }
				catch(ObjectDisposedException) { }
				catch(InvalidOperationException) { }
				return;
			}
			else
			{
				FlushPendingResults();
				FlushPendingProgress();
				checksthread = null;
				progress.Value = 0;
				buttoncheck.Text = "Start Analysis";
				Cursor.Current = Cursors.Default;
				running = false;
				stoprequested = false;
				if(!Visible && blockmap != null)
				{
					blockmap.Dispose();
					blockmap = null;
					blockmapversion = -1;
				}
				
				if(resultslist.Count == 0) 
				{
					results.Items.Add(new ResultNoErrors());
					results.Enabled = false;
					UpdateTitle();
				} 
				else 
				{ 
					ClearSelectedResult();
				}
			}
		}
		
		private void StartChecking()
		{
			if(running) return;
			stoprequested = false;
			
			Cursor.Current = Cursors.WaitCursor;
			
			if(blockmap == null || blockmapversion != General.Map.ChangeVersion)
			{
				if(blockmap != null) blockmap.Dispose();
				Stopwatch blockmapwatch = Stopwatch.StartNew();
				blockmap = ErrorChecker.CreateBlockMap(General.Map.Map);
				blockmapversion = General.Map.ChangeVersion;
				General.WriteLogLine("Map Analysis spatial index built in " + blockmapwatch.ElapsedMilliseconds + " ms.");
			}
			else
			{
				General.WriteLogLine("Map Analysis reused the spatial index for unchanged map revision " + blockmapversion + ".");
			}
			
			if(!resultspanel.Visible) 
			{
				this.MinimumSize = new Size();
				this.MaximumSize = new Size();
				this.Size = initialsize;
				resultspanel.Size = new Size(resultspanel.Width, this.ClientSize.Height - resultspanel.Top);
				resultspanel.Visible = true;
			}
			progress.Value = 0;
			results.Items.Clear();
			results.Enabled = true;
			resultslist = new List<ErrorResult>();
			lock(pendingresultslock)
			{
				pendingresults.Clear();
				pendingresultsupdate = false;
			}
			lock(pendingprogresslock)
			{
				pendingprogress = 0;
				pendingprogressupdate = false;
			}
			ClearSelectedResult();
			buttoncheck.Text = "Abort Analysis";
			General.Interface.RedrawDisplay();
			
			running = true;
			checksthread = new Thread(RunChecks);
			checksthread.Name = "Error Checking Management";
			checksthread.Priority = ThreadPriority.Normal;
			checksthread.Start();
			
			Cursor.Current = Cursors.Default;
		}

		#endregion

		#region ================== Methods
		
		public void CloseWindow()
		{
			if(running)
			{
				Cursor.Current = Cursors.WaitCursor;
				stoprequested = true;
			}

			ClearSelectedResult();
			
			resultslist.Clear();
			results.Items.Clear();
			if(!running && blockmap != null)
			{
				blockmap.Dispose();
				blockmap = null;
				blockmapversion = -1;
			}

			foreach(CheckBox c in checks.Checkboxes)
			{
				Type t = c.Tag as Type;

				if (t != null)
					General.Settings.WritePluginSetting("errorchecks." + t.Name.ToLowerInvariant(), c.Checked);
			}

			this.Hide();
		}

		private void ClearSelectedResult()
		{
			results.SelectedItems.Clear();
			if(results.Items.Count == 0 && resultslist.Count > 0)
				resultinfo.Text = "All results are hidden. Use context menu to show them.";
			else
				resultinfo.Text = "Select a result from the list to see more information.\r\nHold 'Ctrl' to select several results.\r\nHold 'Shift' to select a range of results.\r\nRight-click on a result to show context menu.";
			resultinfo.Enabled = false;
			fix1.Visible = false;
			fix2.Visible = false;
			fix3.Visible = false;

			UpdateTitle();
		}
		
		private void RunChecks()
		{
			List<ErrorChecker> checkers = new List<ErrorChecker>();
			List<Thread> threads = new List<Thread>();
			int maxthreads = ErrorChecker.MaxConcurrentChecks;
			int totalprogress = 0;
			int nextchecker = 0;
			
			foreach(CheckBox c in checks.Checkboxes)
			{
				if(c.Checked)
				{
					Type t = (c.Tag as Type);
					ErrorChecker checker;
					
					try
					{
						checker = (ErrorChecker)Assembly.GetExecutingAssembly().CreateInstance(t.FullName, false, BindingFlags.Default, null, null, CultureInfo.CurrentCulture, new object[0]);
					}
					catch(TargetInvocationException ex)
					{
						Exception actual = ex.InnerException ?? ex;
						General.ErrorLogger.Add(ErrorType.Error, "Failed to create class instance \"" + t.Name + "\"");
						General.WriteLogLine(actual.GetType().Name + ": " + actual.Message);
						SubmitResult(new ResultCheckerFailed(t.Name, actual.GetType().Name + ": " + actual.Message));
						continue;
					}
					catch(Exception ex)
					{
						General.ErrorLogger.Add(ErrorType.Error, "Failed to create class instance \"" + t.Name + "\"");
						General.WriteLogLine(ex.GetType().Name + ": " + ex.Message);
						SubmitResult(new ResultCheckerFailed(t.Name, ex.GetType().Name + ": " + ex.Message));
						continue;
					}
					
					if(checker != null)
					{
						checkers.Add(checker);
						totalprogress += checker.TotalProgress;
					}
				}
			}
			
			checkers.Sort();
			
			SetProgressMaximum(totalprogress);
			
			while(!stoprequested && ((nextchecker < checkers.Count) || (threads.Count > 0)))
			{
				while(!stoprequested && (threads.Count < maxthreads) && (nextchecker < checkers.Count))
				{
					ErrorChecker c = checkers[nextchecker++];
					Thread t = new Thread(RunCheckerSafely);
					t.Name = "Error Checker '" + c.GetType().Name + "'";
					t.Priority = ThreadPriority.BelowNormal;
					t.Start(c);
					threads.Add(t);
				}
				
				for(int i = threads.Count - 1; i >= 0; i--)
					if(!threads[i].IsAlive) threads.RemoveAt(i);
				
				try { Thread.Sleep(1); }
				catch(ThreadInterruptedException)
				{
					stoprequested = true;
					break;
				}
			}
			
			foreach(Thread t in threads)
			{
				while(t.IsAlive)
				{
					try
					{ 
						t.Interrupt();
						t.Join(1);
					}
					catch(ThreadInterruptedException)
					{
					}
				}
			}
			
			StopChecking();
		}

		private void RunCheckerSafely(object state)
		{
			ErrorChecker checker = state as ErrorChecker;
			if(checker == null) return;
			Stopwatch watch = Stopwatch.StartNew();

			try
			{
				checker.Run();
			}
			catch(ThreadInterruptedException)
			{
			}
			catch(Exception ex)
			{
				string checkername = checker.GetType().Name;
				General.ErrorLogger.Add(ErrorType.Error, "Map analysis checker \"" + checkername + "\" failed: " + ex.Message);
				General.WriteLogLine("Map analysis checker \"" + checkername + "\" failed: " + ex);
				SubmitResult(new ResultCheckerFailed(checkername, ex.GetType().Name + ": " + ex.Message));
			}
			finally
			{
				General.WriteLogLine("Map Analysis checker \"" + checker.GetType().Name + "\" completed in "
					+ watch.ElapsedMilliseconds + " ms.");
			}
		}

		private Dictionary<Type, bool> GetSelectedTypes()
		{
			Dictionary<Type, bool> selectedtypes = new Dictionary<Type, bool>();
			foreach(var ro in results.SelectedItems)
			{
				ErrorResult r = ro as ErrorResult;
				if(r == null) continue;
				Type t = r.GetType();
				if(!selectedtypes.ContainsKey(t)) selectedtypes.Add(t, false);
			}

			return selectedtypes;
		}
		
		#endregion
		
		#region ================== Events
		
		private void ErrorCheckForm_FormClosing(object sender, FormClosingEventArgs e)
		{
			resultslist.Clear();
			results.Items.Clear();
			
			if(e.CloseReason == CloseReason.UserClosing)
			{
				e.Cancel = true;
				General.Interface.Focus();
				General.Editing.CancelMode();
			}
		}
		
		private void buttoncheck_Click(object sender, EventArgs e)
		{
			if(running)
			{
				Cursor.Current = Cursors.WaitCursor;
				stoprequested = true;
			}
			else
			{
				StartChecking();
			}
		}

		private void closebutton_Click(object sender, EventArgs e)
		{
			General.Interface.Focus();
			General.Editing.CancelMode();
		}
		
		private void results_SelectedIndexChanged(object sender, EventArgs e)
		{
			if(bathselectioninprogress) return;
			
			if(results.SelectedItems.Count > 0)
			{
				ErrorResult firstresult = (results.SelectedItems[0] as ErrorResult);
				if(firstresult == null)
				{
					ClearSelectedResult();
				}
				else
				{
					bool sametype = true;
					List<ErrorResult> validresults = new List<ErrorResult>();

					foreach(var ri in results.SelectedItems)
					{
						ErrorResult result = ri as ErrorResult;
						if(result == null) continue;
						validresults.Add(result);

						if(result.Buttons != firstresult.Buttons || result.Button1Text != firstresult.Button1Text
							|| result.Button2Text != firstresult.Button2Text || result.Button3Text != firstresult.Button3Text)
						{
							sametype = false;
							break;
						}
					}

					resultinfo.Enabled = true;

					if(sametype)
					{
						resultinfo.Text = firstresult.Description;
						fix1.Text = firstresult.Button1Text;
						fix2.Text = firstresult.Button2Text;
						fix3.Text = firstresult.Button3Text;
						fix1.Visible = (firstresult.Buttons > 0);
						fix2.Visible = (firstresult.Buttons > 1);
						fix3.Visible = (firstresult.Buttons > 2);
					}
					else
					{
						resultinfo.Text = "Several types of map analysis results are selected. To display fixes, make sure that only a single result type is selected.";
						fix1.Visible = false;
						fix2.Visible = false;
						fix3.Visible = false;
					}

					if(validresults.Count > 0)
					{
						RectangleF zoomarea = validresults[0].GetZoomArea();
						foreach(ErrorResult result in validresults)
						{
							zoomarea = RectangleF.Union(zoomarea, result.GetZoomArea());
						}

						ClassicMode editmode = (General.Editing.Mode as ClassicMode);
						editmode.CenterOnArea(zoomarea, 0.6f);
					}
				}

				UpdateTitle();
			}
			else
			{
				ClearSelectedResult();
			}
			
			General.Interface.RedrawDisplay();
		}
		
		private void fix1_Click(object sender, EventArgs e)
		{
			if(results.SelectedItems.Count > 0)
			{
				if(running)
				{
					General.ShowWarningMessage("You must stop the analysis before you can make changes to your map!", MessageBoxButtons.OK);
				}
				else
				{
					ErrorResult r = (results.SelectedItem as ErrorResult);
					bool removingUnusedTextures = r is ResultUnusedTexture;
					if(removingUnusedTextures && !CanRemoveSelectedMiddleTextures())
					{
						StartChecking();
						return;
					}
					if(r.Button1Click(false))
					{
						if(results.SelectedItems.Count > 1) FixSimilarErrors(r.GetType(), 1);
						if(removingUnusedTextures) General.Map.Data.UpdateUsedTextures();
						StartChecking();
					} 
					else 
					{
						General.Interface.RedrawDisplay();
					}
				}
			}
		}
		
		private bool CanRemoveSelectedMiddleTextures()
		{
			SRB2TextureUsage usage = null;
			foreach(object selected in results.SelectedItems)
			{
				var result = selected as ResultUnusedTexture;
				if(result == null || !result.IsMiddleTexture) continue;

				if(usage == null) usage = new SRB2TextureUsage(General.Map.Map, false);
				if(!result.CanRemoveMiddleTexture(usage)) return false;
			}
			return true;
		}

		private void fix2_Click(object sender, EventArgs e)
		{
			if(results.SelectedIndex >= 0)
			{
				if(running)
				{
					General.ShowWarningMessage("You must stop the analysis before you can make changes to your map!", MessageBoxButtons.OK);
				}
				else
				{
					ErrorResult r = (results.SelectedItem as ErrorResult);
					if(r.Button2Click(false)) 
					{
						if(results.SelectedItems.Count > 1) FixSimilarErrors(r.GetType(), 2);
						StartChecking();
					} 
					else 
					{
						General.Interface.RedrawDisplay();
					}
				}
			}
		}
		
		private void fix3_Click(object sender, EventArgs e)
		{
			if(results.SelectedIndex >= 0)
			{
				if(running)
				{
					General.ShowWarningMessage("You must stop the analysis before you can make changes to your map!", MessageBoxButtons.OK);
				}
				else
				{
					ErrorResult r = (results.SelectedItem as ErrorResult);
					if(r.Button3Click(false)) 
					{
						if(results.SelectedItems.Count > 1) FixSimilarErrors(r.GetType(), 3);
						StartChecking();
					} 
					else 
					{
						General.Interface.RedrawDisplay();
					}
				}
			}
		}

		private void FixSimilarErrors(Type type, int fixIndex) 
		{
			foreach(Object item in results.SelectedItems) 
			{
				if(item == results.SelectedItem) continue;
				if(item.GetType() != type) continue;

				ErrorResult r = item as ErrorResult;

				if(fixIndex == 1 && !r.Button1Click(true)) break;
				if(fixIndex == 2 && !r.Button2Click(true)) break;
				if(fixIndex == 3 && !r.Button3Click(true)) break;
			}
		}

		private void toggleall_CheckedChanged(object sender, EventArgs e) 
		{
			foreach(CheckBox cb in checks.Checkboxes) cb.Checked = toggleall.Checked;
		}

		private void ErrorCheckForm_HelpRequested(object sender, HelpEventArgs hlpevent)
		{
			General.ShowHelp("e_mapanalysis.html");
		}
		
		#endregion

		#region ================== Results Context Menu (mxd)

		private void resultcontextmenustrip_Opening(object sender, System.ComponentModel.CancelEventArgs e) 
		{
			bool haveresult = resultslist.Count > 0 && results.SelectedItems.Count > 0;
			resultshowall.Enabled = (resultslist.Count > 0 && resultslist.Count > results.Items.Count);
			resultselectcurrenttype.Enabled = haveresult;
			resultcopytoclipboard.Enabled = haveresult;
			resulthidecurrent.Enabled = haveresult;
			resulthidecurrenttype.Enabled = haveresult;
			resultshowonlycurrent.Enabled = haveresult;
		}

		private void resultshowall_Click(object sender, EventArgs e) 
		{
			foreach(ErrorResult result in resultslist) result.Hide(false);
			
			results.Items.Clear();
			results.Items.AddRange(resultslist.ToArray());
			hiddentresulttypes.Clear();

			ClearSelectedResult();
		}

		private void resulthidecurrent_Click(object sender, EventArgs e) 
		{
			List<ErrorResult> tohide = new List<ErrorResult>();
			foreach(var ro in results.SelectedItems)
			{
				ErrorResult r = ro as ErrorResult;
				if(r == null) return;
				r.Hide(true);
				tohide.Add(r);
			}
			
			results.BeginUpdate();
			foreach(ErrorResult r in tohide) results.Items.Remove(r);
			results.EndUpdate();

			ClearSelectedResult();
		}

		private void resulthidecurrenttype_Click(object sender, EventArgs e)
		{
			Dictionary<Type, bool> tohide = GetSelectedTypes();
			List<ErrorResult> filtered = new List<ErrorResult>();
			hiddentresulttypes.AddRange(tohide.Keys);

			foreach(ErrorResult result in results.Items)
			{
				if(!tohide.ContainsKey(result.GetType())) filtered.Add(result);
			}

			results.Items.Clear();
			results.Items.AddRange(filtered.ToArray());

			ClearSelectedResult();
		}

		private void resultshowonlycurrent_Click(object sender, EventArgs e) 
		{
			Dictionary<Type, bool> toshow = GetSelectedTypes();
			List<ErrorResult> filtered = new List<ErrorResult>();
			hiddentresulttypes.Clear();

			foreach(ErrorResult result in results.Items)
			{
				Type curresulttype = result.GetType();
				if(!toshow.ContainsKey(curresulttype))
				{
					hiddentresulttypes.Add(curresulttype);
				}
				else
				{
					filtered.Add(result);
				}
			}

			results.Items.Clear();
			results.Items.AddRange(filtered.ToArray());

			ClearSelectedResult();
		}

		private void resultcopytoclipboard_Click(object sender, EventArgs e)
		{
			StringBuilder sb = new StringBuilder();
			foreach(ErrorResult result in results.SelectedItems) sb.AppendLine(result.ToString());
			
			try
			{
				Clipboard.SetDataObject(sb.ToString(), true, 5, 200);

				General.Interface.DisplayStatus(StatusType.Info, "Analysis results copied to clipboard.");
			}
			catch(ExternalException)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Failed to perform a Clipboard operation...");
			}
		}

		private void results_KeyUp(object sender, KeyEventArgs e) 
		{
			if(e.Control && e.KeyCode == Keys.C)
			{
				resultcopytoclipboard_Click(sender, EventArgs.Empty);
			} 
			else if(e.Control && e.KeyCode == Keys.A)
			{
				results.SelectedItems.Clear();

				bathselectioninprogress = true;
				results.BeginUpdate();
				for(int i = 0; i < results.Items.Count; i++) results.SelectedItems.Add(results.Items[i]);
				results.EndUpdate();
				bathselectioninprogress = false;

				results_SelectedIndexChanged(this, EventArgs.Empty);
			}
		}

		private void resultselectcurrenttype_Click(object sender, EventArgs e)
		{
			Dictionary<Type, bool> toselect = GetSelectedTypes();
			results.SelectedItems.Clear();

			bathselectioninprogress = true;
			results.BeginUpdate();

			for(int i = 0; i < results.Items.Count; i++) 
			{
				if(toselect.ContainsKey(results.Items[i].GetType())) results.SelectedItems.Add(results.Items[i]);
			}

			results.EndUpdate();
			bathselectioninprogress = false;

			results_SelectedIndexChanged(this, EventArgs.Empty);
		}

		#endregion

	}
}
