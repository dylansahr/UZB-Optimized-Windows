
#region ================== Copyright (c) 2007 Pascal vd Heiden, 2014 Boris Iwanski

/*
 * Copyright (c) 2007 Pascal vd Heiden, www.codeimp.com
 * Copyright (c) 2014 Boris Iwanski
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
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Actions;
using CodeImp.DoomBuilder.Controls;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Windows;

#endregion

namespace CodeImp.DoomBuilder.SoundPropagationMode
{
	[EditMode(DisplayName = "Sound Environment Mode",
			  SwitchAction = "soundenvironmentmode",
			  ButtonImage = "ZDoomSoundEnvironment.png",
			  ButtonOrder = int.MinValue + 502,
			  ButtonGroup = "000_editing",
			  UseByDefault = true,
			  SafeStartMode = false,
			  SupportedMapFormats = new[] { "UniversalMapSetIO" },
			  RequiredMapFeatures = new[] { "SoundSupport" },
			  Volatile = false)]

	public class SoundEnvironmentMode : ClassicMode
	{
		#region ================== Variables

		private Sector highlighted;
		private SoundEnvironment highlightedsoundenvironment;
		private SoundEnvironment oldhighlightedsoundenvironment;
		private Linedef highlightedline;
		private Thing highlightedthing;

		private static SoundEnvironmentPanel panel;
		private Docker docker;

		private BackgroundWorker worker;

		BlockMap<BlockEntry> blockmap;

		#endregion

		#region ================== Properties

		public override object HighlightedObject { get { return highlighted; } }
		internal const string ZoneBoundaryFlag = "zoneboundary";
		internal static SoundEnvironmentPanel SoundEnvironmentPanel { get { return panel; } }

		#endregion

		#region ================== Constructor / Disposer

		public override void Dispose()
		{
			if(!isdisposed)
			{
				base.Dispose();
			}
		}

		#endregion

		#region ================== Methods

		private void Highlight(Sector s)
		{
			highlighted = s;
			highlightedsoundenvironment = null;

			if(!worker.IsBusy && highlighted != null)
			{
				foreach(SoundEnvironment se in BuilderPlug.Me.SoundEnvironments)
				{
					if(se.Sectors.Contains(highlighted))
					{
						highlightedsoundenvironment = se;
						break;
					}
				}
			}

			panel.HighlightSoundEnvironment(highlightedsoundenvironment);
		}

		private void UpdateData() 
		{
			BuilderPlug.Me.DataIsDirty = false;

			panel.SoundEnvironments.Nodes.Clear();

			if((General.Map.IsChanged || !BuilderPlug.Me.SoundEnvironmentIsUpdated) && !worker.IsBusy) 
			{
				General.Interface.DisplayStatus(StatusType.Busy, "Updating sound environments");
				worker.RunWorkerAsync();
			} 
			else if(!worker.IsBusy) 
			{
				panel.BeginUpdate();
				
				foreach(SoundEnvironment se in BuilderPlug.Me.SoundEnvironments)
					panel.AddSoundEnvironment(se);

				panel.EndUpdate();
			}
		}

		



		private void CreateBlockmap()
		{
			RectangleF area = MapSet.CreateArea(General.Map.Map.Vertices);
			blockmap = new BlockMap<BlockEntry>(area);
			blockmap.AddLinedefsSet(General.Map.Map.Linedefs);
		}

		#endregion

		#region ================== Events

		public override void OnHelp()
		{
			General.ShowHelp("gzdb/features/classic_modes/mode_soundenvironment.html");
		}

		public override void OnCancel()
		{
			base.OnCancel();

			General.Editing.ChangeMode(new SoundEnvironmentMode());
		}

		public override void OnEngage()
		{
			base.OnEngage();

			General.Interface.AddButton(BuilderPlug.Me.MenusForm.ColorConfiguration);

			panel = new SoundEnvironmentPanel();
			panel.OnShowWarningsOnlyChanged += PanelOnOnShowWarningsOnlyChanged;
			docker = new Docker("soundenvironments", "Sound Environments", panel);
			General.Interface.AddDocker(docker, true);
			General.Interface.SelectDocker(docker);

			worker = new BackgroundWorker();
			worker.WorkerReportsProgress = true;
			worker.WorkerSupportsCancellation = true;

			worker.DoWork += BuilderPlug.Me.UpdateSoundEnvironments;
			worker.ProgressChanged += worker_ProgressChanged;
			worker.RunWorkerCompleted += worker_RunWorkerCompleted;

			CreateBlockmap();

			UpdateData();

			CustomPresentation presentation = new CustomPresentation();
			presentation.AddLayer(new PresentLayer(RendererLayer.Background, BlendingMode.Mask, General.Settings.BackgroundAlpha));
			presentation.AddLayer(new PresentLayer(RendererLayer.Grid, BlendingMode.Mask));
			presentation.AddLayer(new PresentLayer(RendererLayer.Overlay, BlendingMode.Alpha, 1f, true));
			presentation.AddLayer(new PresentLayer(RendererLayer.Things, BlendingMode.Alpha, 1.0f));
			presentation.AddLayer(new PresentLayer(RendererLayer.Geometry, BlendingMode.Alpha, 1f, true));
			renderer.SetPresentation(presentation);
		}

		protected override void OnSelectEnd() 
		{
			if(highlightedline != null)
			{
				General.Map.UndoRedo.CreateUndo("Toggle Sound Zone Boundary");

				highlightedline.SetFlag(ZoneBoundaryFlag, !highlightedline.IsFlagSet(ZoneBoundaryFlag));

				UpdateData();
				General.Interface.RedrawDisplay();
			}
			else
			{
				panel.SelectSoundEnvironment(highlightedsoundenvironment);
			}
		}

		protected override void OnEditBegin()
		{
			base.OnEditBegin();

			editpressed = true;
		}

		protected override void OnEditEnd()
		{
			if (!editpressed)
				return;

			if(highlightedthing != null)
			{
				ReverbsPickerForm form = new ReverbsPickerForm(highlightedthing);
				if(form.ShowDialog((Form) General.Interface) == DialogResult.OK)
				{
					General.Map.UndoRedo.CreateUndo("Change Sound Environment Settings");

					form.ApplyTo(highlightedthing);

					UpdateData();
					General.Interface.RedrawDisplay();
				}
			}
			else
			{
				InsertThing();
			}
		}

		public override void OnUndoEnd()
		{
			base.OnUndoEnd();

			CreateBlockmap();

			UpdateData();
			General.Interface.RedrawDisplay();
		}

		public override void OnRedoEnd()
		{
			base.OnRedoEnd();

			CreateBlockmap();

			UpdateData();
			General.Interface.RedrawDisplay();
		}

		private void worker_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
		{
			if(e.Cancelled) return;

			panel.HighlightSoundEnvironment(highlightedsoundenvironment);
			General.Interface.DisplayStatus(StatusType.Ready, "Finished updating sound environments");
			General.Interface.RedrawDisplay();
		}

		private void worker_ProgressChanged(object sender, ProgressChangedEventArgs e)
		{
			SoundEnvironment se = e.UserState as SoundEnvironment;
			General.Interface.DisplayStatus(StatusType.Busy, "Updating sound environments (" + e.ProgressPercentage + "%)");
			panel.AddSoundEnvironment(se);
			General.Interface.RedrawDisplay();
		}

		public override void OnDisengage()
		{
			base.OnDisengage();

			worker.CancelAsync();
			worker.Dispose();
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.ColorConfiguration);
			General.Interface.RemoveDocker(docker);
			panel.Dispose();
			panel = null;

			General.Interface.HideInfo();
		}

		public override void OnRedrawDisplay()
		{
			if(BuilderPlug.Me.DataIsDirty) UpdateData();

			renderer.RedrawSurface();

			if (renderer.StartPlotter(true))
			{
				foreach(Linedef ld in General.Map.Map.Linedefs)
				{
					PixelColor c;
					
					if(ld.IsFlagSet(General.Map.Config.ImpassableFlag))
						c = General.Colors.Linedefs;
					else
						c = General.Colors.Linedefs.WithAlpha(General.Settings.DoubleSidedAlphaByte);

					renderer.PlotLine(ld.Start.Position, ld.End.Position, c, BuilderPlug.LINE_LENGTH_SCALER);
				}

				lock(BuilderPlug.Me.BlockingLinedefs)
				{
					foreach(Linedef ld in BuilderPlug.Me.BlockingLinedefs)
					{
						renderer.PlotLine(ld.Start.Position, ld.End.Position, BuilderPlug.Me.BlockSoundColor, BuilderPlug.LINE_LENGTH_SCALER);
					}
				}

				if(highlightedline != null) 
				{
					renderer.PlotLine(highlightedline.Start.Position, highlightedline.End.Position, General.Colors.Highlight, BuilderPlug.LINE_LENGTH_SCALER);
				}

				renderer.Finish();
			}

			if(renderer.StartThings(true))
			{
				renderer.RenderThingSet(General.Map.ThingsFilter.HiddenThings, General.Settings.HiddenThingsAlpha * 0.5f);
				renderer.RenderThingSet(General.Map.ThingsFilter.VisibleThings, General.Settings.ActiveThingsAlpha * 0.5f);

				lock(BuilderPlug.Me.SoundEnvironments)
				{
					foreach(SoundEnvironment se in BuilderPlug.Me.SoundEnvironments)
					{
						if(se.Things.Count == 0) continue;
						if(se == highlightedsoundenvironment)
						{
							foreach(Thing t in se.Things)
								renderer.RenderThing(t, General.Colors.Highlight, General.Settings.ActiveThingsAlpha);
						}
						else
						{
							renderer.RenderThingSet(se.Things, General.Settings.ActiveThingsAlpha);
						}
					}
				}

				if(highlightedthing != null) 
					renderer.RenderThing(highlightedthing, General.Colors.Selection, General.Settings.ActiveThingsAlpha);

				renderer.Finish();
			}

			if(BuilderPlug.Me.OverlayGeometry != null)
			{
				lock(BuilderPlug.Me.OverlayGeometry)
				{
					if(BuilderPlug.Me.OverlayGeometry.Length > 0 && renderer.StartOverlay(true))
					{
						renderer.RenderGeometry(BuilderPlug.Me.OverlayGeometry, null, true);
						
						if(General.Settings.UseHighlight && highlightedsoundenvironment != null)
							renderer.RenderHighlight(highlightedsoundenvironment.SectorsGeometry, General.Colors.Highlight.WithAlpha(128).ToInt());

						renderer.Finish();
					}
				}
			}

			renderer.Present();
		}

		public override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);

			if(e.Button == MouseButtons.None)
			{
				General.Interface.SetCursor(Cursors.Default);

				Linedef l = General.Map.Map.NearestLinedef(mousemappos);
				if(l != null)
				{
					double side = l.SideOfLine(mousemappos);
					if(side > 0)
					{
						if(l.Back != null)
						{
							if(l.Back.Sector != highlighted) Highlight(l.Back.Sector);
						}
						else if(highlighted != null)
						{
							Highlight(null);
						}
					}
					else
					{
						if(l.Front != null)
						{
							if(l.Front.Sector != highlighted) Highlight(l.Front.Sector);
						}
						else if(highlighted != null)
						{
							Highlight(null);
						}
					}
				}
				else if(highlighted != null)
				{
					Highlight(null);
				}

				l = General.Map.Map.NearestLinedefRange(mousemappos, 20 / renderer.Scale);
				if(l != null && ((l.Front == null || l.Back == null) && !l.IsFlagSet(ZoneBoundaryFlag))) l = null;

				bool redrawrequired = false;
				if(highlightedline != l) 
				{
					highlightedline = l;
					redrawrequired = true;
				}

				if(oldhighlightedsoundenvironment != highlightedsoundenvironment)
				{
					oldhighlightedsoundenvironment = highlightedsoundenvironment;
					redrawrequired = true;
				}

				if(highlightedline == null && highlightedsoundenvironment != null)
				{
					Thing t = MapSet.NearestThingSquareRange(highlightedsoundenvironment.Things, mousemappos, 10 / renderer.Scale);
					if(highlightedthing != t)
					{
						highlightedthing = t;
						redrawrequired = true;
					}
				} 
				else if(highlightedthing != null)
				{
					highlightedthing = null;
					redrawrequired = true;
				}

				if(redrawrequired)
				{
					if(highlightedline != null && !highlightedline.IsDisposed)
						General.Interface.ShowLinedefInfo(highlightedline);
					else if(highlighted != null && !highlighted.IsDisposed)
						General.Interface.ShowSectorInfo(highlighted);
					else
						General.Interface.HideInfo();

					General.Interface.RedrawDisplay();
				}
			}
		}

		public override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);

			Highlight(null);
		}

		private void PanelOnOnShowWarningsOnlyChanged(object sender, EventArgs eventArgs)
		{
			UpdateData();
		}

		#endregion

		#region ================== Actions

		[BeginAction("soundpropagationcolorconfiguration")]
		public void ConfigureColors() 
		{
			ColorConfiguration cc = new ColorConfiguration();
			if(cc.ShowDialog((Form)General.Interface) == DialogResult.OK)
			{
				General.Interface.RedrawDisplay();
			}
		}

		[BeginAction("insertitem", BaseAction = true)]
		public void InsertThing()
		{
			if(mouseinside) 
			{
				if(mousemappos.x < General.Map.Config.LeftBoundary || mousemappos.x > General.Map.Config.RightBoundary ||
				   mousemappos.y > General.Map.Config.TopBoundary || mousemappos.y < General.Map.Config.BottomBoundary)
				{
					General.Interface.DisplayStatus(StatusType.Warning, "Failed to insert thing: outside of map boundaries.");
					return;
				}
				
				General.Map.UndoRedo.CreateUndo("Insert sound environment thing");
				
				Thing t = General.Map.Map.CreateThing();
				if(t == null)
				{
					General.Map.UndoRedo.WithdrawUndo();
					return;
				}

				General.Settings.ApplyCleanThingSettings(t, BuilderPlug.SOUND_ENVIROMNEMT_THING_TYPE);
				t.Move(mousemappos);
				t.UpdateConfiguration();

				General.Map.ThingsFilter.Update();

				if(General.Interface.SnapToGrid)
				{
					t.SnapToGrid();
				}
				else
				{
					t.SnapToAccuracy();
				}

				if(highlightedsoundenvironment != null) 
				{
					lock(highlightedsoundenvironment) 
					{
						highlightedsoundenvironment.Things.Add(t);
					}
				}

				highlightedthing = t;
				General.Interface.RedrawDisplay();
				OnEditEnd();

				General.Interface.DisplayStatus(StatusType.Action, "Inserted a new sound environment thing.");

				General.Map.ThingsFilter.Update();

				UpdateData();

				General.Interface.RedrawDisplay();
			}
		}

		[BeginAction("deleteitem", BaseAction = true)]
		public void DeleteItem() 
		{
			if(highlightedthing == null) return;

			General.Map.UndoRedo.CreateUndo("Delete sound environment thing");
			General.Interface.DisplayStatus(StatusType.Action, "Deleted a sound environment thing.");

			if(highlightedsoundenvironment != null && highlightedsoundenvironment.Things.Contains(highlightedthing))
			{
				lock(highlightedsoundenvironment)
				{
					highlightedsoundenvironment.Things.Remove(highlightedthing);
				}
			}

			General.Map.Map.BeginAddRemove();
			highlightedthing.Dispose();
			highlightedthing = null;
			General.Map.Map.EndAddRemove();

			General.Map.IsChanged = true;
			General.Map.ThingsFilter.Update();

			UpdateData();

			highlightedsoundenvironment = null;
			OnMouseMove(new MouseEventArgs(MouseButtons.None, 0, (int)mousepos.x, (int)mousepos.y, 0));

			General.Interface.RedrawDisplay();
		}

		#endregion
	}
}
