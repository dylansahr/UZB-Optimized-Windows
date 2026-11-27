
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
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Linq;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Windows;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.Actions;
using CodeImp.DoomBuilder.BuilderModes;
using CodeImp.DoomBuilder.Controls;
using CodeImp.DoomBuilder.Config;

#endregion

namespace CodeImp.DoomBuilder.ThreeDFloorMode
{
	[EditMode(DisplayName = "3D Floor Mode",
			  SwitchAction = "threedfloorhelpermode",
			  ButtonImage = "ThreeDFloorIcon.png",
			  ButtonOrder = int.MinValue + 501,
			  ButtonGroup = "000_editing",
			  SupportedMapFormats = new[] { "HexenMapSetIO", "UniversalMapSetIO" },
			  RequiredMapFeatures = new[] { "Effect3DFloorSupport" },
			  UseByDefault = true,
			  SafeStartMode = false,
			  Volatile = false)]

	public class ThreeDFloorHelperMode : ClassicMode
	{
		#region ================== Constants

		private const string duplicateundodescription = "Duplicate 3D floor control sectors before pasting";

		#endregion

		#region ================== Variables

		protected Sector highlighted;
		protected ThreeDFloor highlighted3dfloor;
		private Association highlightasso;
		private FlatVertex[] overlayGeometry;
		private FlatVertex[] overlaygeometry3dfloors;
		private FlatVertex[] overlaygeometry3dfloors_highlighted;
		private FlatVertex[] overlaygeometry3dfloors_selected;

		private ThreeDFloorPanel panel;
		private Docker docker;

		private Dictionary<Sector, TextLabel[]> labels;
		private Dictionary<Sector, string[]> selected3Dfloorlabels;
		private Dictionary<Sector, string[]> unselected3Dfloorlabels;

		List<ThreeDFloorHelperTooltipElementControl> tooltipelements;

		ControlSectorArea.Highlight csahighlight = ControlSectorArea.Highlight.None;
		bool dragging = false;
		bool withdrawduplicateundo;

		bool paintselectpressed;

		private List<ThreeDFloor> threedfloors;
		private BlockMap<BlockEntry> blockmap;

		#endregion

		#region ================== Properties

		public override object HighlightedObject { get { return highlighted; } }
		public List<ThreeDFloor> ThreeDFloors { get { return threedfloors; } }

		#endregion

		#region ================== Constructor / Disposer

		public ThreeDFloorHelperMode()
		{
			threedfloors = BuilderPlug.GetThreeDFloors(General.Map.Map.Sectors.ToList());
			highlightasso = new Association(renderer);

			withdrawduplicateundo = false;

			if (General.Editing.Mode is EditSelectionMode &&
				((EditSelectionMode)General.Editing.Mode).Cancelled &&
				General.Map.UndoRedo.NextUndo != null &&
				General.Map.UndoRedo.NextUndo.Description == duplicateundodescription)
			{
				withdrawduplicateundo = true;
			}
		}

		public override void Dispose()
		{
			if(!isdisposed)
			{
				foreach(KeyValuePair<Sector, TextLabel[]> lbl in labels)
					foreach(TextLabel l in lbl.Value) l.Dispose();

				base.Dispose();
			}
		}

		#endregion

		#region ================== Methods



		public int CreateSelectionCRC()
		{
			CRC crc = new CRC();
			ICollection<Sector> orderedselection = General.Map.Map.GetSelectedSectors(true);
			crc.Add(orderedselection.Count);
			foreach(Sector s in orderedselection)
			{
				crc.Add(s.FixedIndex);
			}
			return (int)(crc.Value & 0xFFFFFFFF);
		}

		private void SetupLabels()
		{
			if(labels != null)
			{
				foreach(KeyValuePair<Sector, TextLabel[]> lbl in labels)
					foreach(TextLabel l in lbl.Value) l.Dispose();
			}

			labels = new Dictionary<Sector, TextLabel[]>(General.Map.Map.Sectors.Count);
			foreach(Sector s in General.Map.Map.Sectors)
			{
				TextLabel[] labelarray = new TextLabel[s.Labels.Count];
				for(int i = 0; i < s.Labels.Count; i++)
				{
					labelarray[i] = new TextLabel();
					labelarray[i].TransformCoords = true;
					labelarray[i].Location = s.Labels[i].position;
					labelarray[i].AlignX = TextAlignmentX.Center;
					labelarray[i].AlignY = TextAlignmentY.Middle;
					labelarray[i].Color = General.Colors.Highlight.WithAlpha(255);
					labelarray[i].BackColor = General.Colors.Background.WithAlpha(128);
				}
				labels.Add(s, labelarray);
			}
		}

		private void UpdateOverlay()
		{
			if(renderer.StartOverlay(true))
			{
				if (BuilderPlug.Me.UseHighlight)
				{
					renderer.RenderHighlight(overlayGeometry, General.Colors.Selection.WithAlpha(64).ToInt());
				}

				if (BuilderPlug.Me.UseHighlight && highlighted != null)
				{
					renderer.RenderHighlight(highlighted.FlatVertices, General.Colors.Highlight.WithAlpha(64).ToInt());

					if (highlighted3dfloor != null)
					{
						renderer.RenderHighlight(overlaygeometry3dfloors, General.Colors.ModelWireframe.WithAlpha(64).ToInt());

						PixelColor darker = General.Colors.ModelWireframe;
						darker.r = (byte)(darker.r * 0.5);
						darker.g = (byte)(darker.g * 0.5);
						darker.b = (byte)(darker.b * 0.5);
						renderer.RenderHighlight(overlaygeometry3dfloors_selected, darker.WithAlpha(64).ToInt());

						PixelColor lighter = General.Colors.ModelWireframe;
						lighter.r = (byte)(lighter.r + (0.5 * (255 - lighter.r)));
						lighter.g = (byte)(lighter.g + (0.5 * (255 - lighter.g)));
						lighter.b = (byte)(lighter.b + (0.5 * (255 - lighter.b)));
						renderer.RenderHighlight(overlaygeometry3dfloors_highlighted, lighter.WithAlpha(64).ToInt());
					}
				}

				if (BuilderModes.BuilderPlug.Me.ViewSelectionNumbers)
				{
					ICollection<Sector> orderedselection = General.Map.Map.GetSelectedSectors(true);
					foreach(Sector s in orderedselection)
					{
						TextLabel[] labelarray = labels[s];
						for(int i = 0; i < s.Labels.Count; i++)
						{
							TextLabel l = labelarray[i];

							float requiredsize = (l.TextSize.Height / 2) / renderer.Scale;
							if(requiredsize < s.Labels[i].radius) renderer.RenderText(l);
						}
					}
				}

				Render3DFloorLabels(unselected3Dfloorlabels);

				if (!BuilderModes.BuilderPlug.Me.ViewSelectionNumbers)
					Render3DFloorLabels(selected3Dfloorlabels);

				BuilderPlug.Me.ControlSectorArea.Draw(renderer, csahighlight);

				renderer.Finish();
			}
		}

		private void Render3DFloorLabels(Dictionary<Sector, string[]> labelsgroup)
		{
			Dictionary<string, float> sizecache = new Dictionary<string, float>();
			List<ITextLabel> textlabels = new List<ITextLabel>();

			foreach (KeyValuePair<Sector, string[]> group in labelsgroup)
			{
				TextLabel[] labelarray = labels[group.Key];
				for (int i = 0; i < group.Key.Labels.Count; i++)
				{
					TextLabel l = labelarray[i];
					l.Color = General.Colors.InfoLine;

					if (!sizecache.ContainsKey(group.Value[0]))
						sizecache[group.Value[0]] = (General.Interface.MeasureString(group.Value[0], l.Font).Width / 2) / renderer.Scale;

					float requiredsize = sizecache[group.Value[0]];

					if (requiredsize > group.Key.Labels[i].radius)
					{
						if (!sizecache.ContainsKey(group.Value[1]))
							sizecache[group.Value[1]] = (General.Interface.MeasureString(group.Value[1], l.Font).Width / 2) / renderer.Scale;

						requiredsize = sizecache[group.Value[1]];

						if (requiredsize > group.Key.Labels[i].radius)
							l.Text = (requiredsize > group.Key.Labels[i].radius * 4 ? string.Empty : "+");
						else
							l.Text = group.Value[1];
					}
					else
					{
						l.Text = group.Value[0];
					}

					if(!string.IsNullOrEmpty(l.Text))
						textlabels.Add(l);
				}
			}

			renderer.RenderText(textlabels);
		}

		private void UpdateDocker(Sector s)
		{
			List<ThreeDFloor> tdfs = new List<ThreeDFloor>();
			int count = 0;

			foreach (ThreeDFloor tdf in threedfloors.Where(o => o.TaggedSectors.Contains(s)).OrderByDescending(o => o.TopHeight))
				tdfs.Add(tdf);

			if (s == null || tdfs.Count == 0)
			{
				foreach (Control c in tooltipelements)
				{
					c.Visible = false;
				}

				return;
			}

			foreach (ThreeDFloor tdf in tdfs)
			{
				if (count >= tooltipelements.Count)
				{
					var tte = new ThreeDFloorHelperTooltipElementControl();
					panel.flowLayoutPanel1.Controls.Add(tte);
					tooltipelements.Add(tte);
				}

				tooltipelements[count].sectorBottomFlat.Image = General.Map.Data.GetFlatImage(tdf.BottomFlat).GetPreview();
				tooltipelements[count].sectorTopFlat.Image = General.Map.Data.GetFlatImage(tdf.TopFlat).GetPreview();
				tooltipelements[count].sectorBorderTexture.Image = General.Map.Data.GetFlatImage(tdf.BorderTexture).GetPreview();



				tooltipelements[count].bottomHeight.Text = tdf.BottomHeight.ToString();
				tooltipelements[count].topHeight.Text = tdf.TopHeight.ToString();
				tooltipelements[count].borderHeight.Text = (tdf.TopHeight - tdf.BottomHeight).ToString();

				if (tdf == highlighted3dfloor)
					tooltipelements[count].Highlighted = true;
				else
					tooltipelements[count].Highlighted = false;

				tooltipelements[count].Refresh();
				tooltipelements[count].Visible = true;

				count++;
			}

			for (; count < tooltipelements.Count; count++)
			{
				tooltipelements[count].Visible = false;
			}
		}

		private void updateOverlaySurfaces()
		{
			ICollection<Sector> orderedselection = General.Map.Map.GetSelectedSectors(true);
			List<FlatVertex> vertsList = new List<FlatVertex>();
			List<FlatVertex> vertsList_highlighted = new List<FlatVertex>();
			List<FlatVertex> vertsList_selected = new List<FlatVertex>();

			foreach (Sector s in orderedselection) vertsList.AddRange(s.FlatVertices);
			overlayGeometry = vertsList.ToArray();

			if (highlighted3dfloor != null)
			{
				vertsList = new List<FlatVertex>();
				vertsList_highlighted = new List<FlatVertex>();
				vertsList_selected = new List<FlatVertex>();

				foreach (Sector s in highlighted3dfloor.TaggedSectors)
				{
					if (s == highlighted)
						vertsList_highlighted.AddRange(s.FlatVertices);
					else if (s.Selected)
						vertsList_selected.AddRange(s.FlatVertices);
					else
						vertsList.AddRange(s.FlatVertices);
				}

				overlaygeometry3dfloors = vertsList.ToArray();
				overlaygeometry3dfloors_highlighted = vertsList_highlighted.ToArray();
				overlaygeometry3dfloors_selected = vertsList_selected.ToArray();
			}
		}
		
		private void JoinMergeSectors(bool removelines)
		{
			if(removelines)
			{
				List<Linedef> selectedlines = new List<Linedef>(General.Map.Map.GetSelectedLinedefs(true));
				foreach(Linedef ld in selectedlines)
				{
					if((ld.Front != null) && (ld.Back != null))
					{
						if(ld.Front.Sector.Selected && ld.Back.Sector.Selected &&
						   (ld.Front.Sector != ld.Back.Sector))
						{
							ld.Dispose();
						}
					}
				}
			}

			List<Sector> orderedselection = new List<Sector>(General.Map.Map.GetSelectedSectors(true));
			Sector first = null;
			foreach(Sector s in orderedselection)
				if(!s.IsDisposed) { first = s; break; }
			
			for(int i = 0; i < orderedselection.Count; i++)
				if((orderedselection[i] != first) && !orderedselection[i].IsDisposed)
					orderedselection[i].Join(first);

			General.Map.Map.ClearAllSelected();
			
			General.Map.Map.Update();
			
			SetupLabels();
			UpdateLabels();
		}

		protected void Highlight(Sector s)
		{
			bool completeredraw = false;


			if((highlighted != null) && (highlighted.Tag > 0)) completeredraw = true;

			if (s != null)
			{
				Vector2D center = (s.Labels.Count > 0 ? s.Labels[0].position : new Vector2D(s.BBox.X + s.BBox.Width / 2, s.BBox.Y + s.BBox.Height / 2));
				highlightasso.Set(s);
			}
			else
				highlightasso.Clear();

			if((s != null) && (s.Tag > 0)) completeredraw = true;

			if((highlighted != null) && !highlighted.IsDisposed)
			{
				TextLabel[] labelarray = labels[highlighted];
				foreach(TextLabel l in labelarray) l.Color = General.Colors.Selection;
			}
			
			if((s != null) && !s.IsDisposed)
			{
				TextLabel[] labelarray = labels[s];
				foreach(TextLabel l in labelarray) l.Color = General.Colors.Highlight;
			}
			
			if(completeredraw)
			{
				highlighted = s;
				highlighted3dfloor = null;
				General.Interface.RedrawDisplay();
			}
			else
			{
				if(renderer.StartPlotter(false))
				{
					if((highlighted != null) && !highlighted.IsDisposed)
						renderer.PlotSector(highlighted);
					
					highlighted = s;

					if((highlighted != null) && !highlighted.IsDisposed)
						renderer.PlotSector(highlighted, General.Colors.Highlight);
					
					renderer.Finish();
				}
				
				UpdateOverlay();
				renderer.Present();
			}

			UpdateDocker(s);

			if((highlighted != null) && !highlighted.IsDisposed)
				General.Interface.ShowSectorInfo(highlighted);
			else
				General.Interface.HideInfo();
		}

		protected void SelectSector(Sector s, bool selectstate, bool update)
		{
			bool selectionchanged = false;

			if(!s.IsDisposed)
			{
				if(selectstate && !s.Selected)
				{
					s.Selected = true;
					selectionchanged = true;
					
					ICollection<Sector> orderedselection = General.Map.Map.GetSelectedSectors(true);
					TextLabel[] labelarray = labels[s];
					foreach(TextLabel l in labelarray)
					{
						l.Text = orderedselection.Count.ToString();
						l.Color = General.Colors.Selection;
					}
				}
				else if(!selectstate && s.Selected)
				{
					s.Selected = false;
					selectionchanged = true;

					TextLabel[] labelarray = labels[s];
					foreach(TextLabel l in labelarray) l.Text = "";
				}

				if(selectionchanged)
				{
					foreach(Sidedef sd in s.Sidedefs)
					{
						bool front, back;
						if(sd.Line.Front != null) front = sd.Line.Front.Sector.Selected; else front = false;
						if(sd.Line.Back != null) back = sd.Line.Back.Sector.Selected; else back = false;
						sd.Line.Selected = front | back;
					}

					if (General.Interface.AltState ^ BuilderModes.BuilderPlug.Me.SyncronizeThingEdit)
					{
						List<BlockEntry> belist = blockmap.GetSquareRange(s.BBox);

						foreach (BlockEntry be in belist)
						{
							foreach (Thing t in be.Things)
							{
								t.DetermineSector(blockmap);

								if (t.Sector == s && t.Selected != s.Selected) t.Selected = s.Selected;
							}
						}
					}

					UpdateLabels();
				}

				if(update)
				{
					UpdateOverlay();
					renderer.Present();
				}
			}
		}

		private void UpdateLabels()
		{
			Update3DFloorLabels();

			if (BuilderModes.BuilderPlug.Me.ViewSelectionNumbers)
				UpdateSelectedLabels();
		}

		private void UpdateSelectedLabels()
		{
			ICollection<Sector> orderedselection = General.Map.Map.GetSelectedSectors(true);
			int index = 0;
			foreach(Sector s in orderedselection)
			{
				TextLabel[] labelarray = labels[s];
				foreach(TextLabel l in labelarray)
				{
					int labelnum = index + 1;
					l.Text = labelnum.ToString();
					l.Color = General.Colors.Selection;
				}
				index++;
			}
		}

		private void Update3DFloorLabels()
		{
			Dictionary<Sector, int> num3dfloors = new Dictionary<Sector, int>();
			selected3Dfloorlabels = new Dictionary<Sector, string[]>();
			unselected3Dfloorlabels = new Dictionary<Sector, string[]>();

			foreach (ThreeDFloor tdf in threedfloors)
			{
				foreach (Sector s in tdf.TaggedSectors)
				{
					if (num3dfloors.ContainsKey(s))
						num3dfloors[s]++;
					else
						num3dfloors.Add(s, 1);
				}
			}

			foreach (KeyValuePair<Sector, int> group in num3dfloors)
			{
				if (group.Key.Selected)
					selected3Dfloorlabels.Add(group.Key, new string[] { group.Value + (group.Value == 1 ? " floor" : " floors"), group.Value.ToString() });
				else
					unselected3Dfloorlabels.Add(group.Key, new string[] { group.Value + (group.Value == 1 ? " floor" : " floors"), group.Value.ToString() });
			}

		}

		



		private void CreateBlockmap()
		{
			RectangleF area = MapSet.CreateArea(General.Map.Map.Vertices);
			area = MapSet.IncreaseArea(area, General.Map.Map.Things);
			blockmap = new BlockMap<BlockEntry>(area);
			blockmap.AddSectorsSet(General.Map.Map.Sectors);
			blockmap.AddThingsSet(General.Map.Map.Things);

		}

		#endregion

		#region ================== Events

		public override void OnHelp()
		{
			General.ShowHelp("gzdb/features/classic_modes/mode_3dfloor.html");
		}

		public override void OnCancel()
		{
			base.OnCancel();

			General.Editing.ChangeMode(new SectorsMode());
		}

		public override void OnEngage()
		{
			base.OnEngage();

			renderer.SetPresentation(Presentation.Standard);

			tooltipelements = new List<ThreeDFloorHelperTooltipElementControl>();

			panel = new ThreeDFloorPanel();
			docker = new Docker("threedfloorhelper", "3D floors", panel);
			General.Interface.AddDocker(docker);
			General.Interface.SelectDocker(docker);

			General.Interface.AddButton(BuilderModes.BuilderPlug.Me.MenusForm.ViewSelectionNumbers);
			BuilderModes.BuilderPlug.Me.MenusForm.ViewSelectionNumbers.Click += ViewSelectionNumbers_Click;

			General.Interface.AddButton(BuilderModes.BuilderPlug.Me.MenusForm.SyncronizeThingEditButton);

			General.Interface.AddButton(BuilderPlug.Me.MenusForm.RelocateControlSectors);

			General.Map.Map.ConvertSelection(SelectionType.Sectors);

			CreateBlockmap();

			if (BuilderModes.BuilderPlug.Me.SyncronizeThingEdit)
			{
				ICollection<Sector> sectors = General.Map.Map.GetSelectedSectors(true);

				foreach (Sector s in sectors)
				{
					List<BlockEntry> belist = blockmap.GetSquareRange(s.BBox);

					foreach (BlockEntry be in belist)
					{
						foreach (Thing t in be.Things)
						{
							t.DetermineSector(blockmap);

							if (t.Sector == s && t.Selected != s.Selected) t.Selected = s.Selected;
						}
					}
				}
			}

			SetupLabels();
			
			UpdateLabels();
			updateOverlaySurfaces();
			UpdateOverlay();

			if (withdrawduplicateundo)
				General.Map.UndoRedo.WithdrawUndo();
		}

		void ViewSelectionNumbers_Click(object sender, EventArgs e)
		{
			UpdateLabels();

			OnRedrawDisplay();
		}

		public override void OnDisengage()
		{
			base.OnDisengage();

			General.Interface.RemoveDocker(docker);

			General.Interface.RemoveButton(BuilderModes.BuilderPlug.Me.MenusForm.ViewSelectionNumbers);
			BuilderModes.BuilderPlug.Me.MenusForm.ViewSelectionNumbers.Click -= ViewSelectionNumbers_Click;

			General.Interface.RemoveButton(BuilderModes.BuilderPlug.Me.MenusForm.SyncronizeThingEditButton);

			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.RelocateControlSectors);

			General.Map.Map.ClearSelectedLinedefs();
			
			if(General.Editing.NewMode is EditSelectionMode)
			{
				EditSelectionMode editmode = (General.Editing.NewMode as EditSelectionMode);
				if(!editmode.Pasting)
				{
					if((General.Map.Map.GetSelectedSectors(true).Count == 0) && (highlighted != null))
					{
						SelectSector(highlighted, true, false);
					}
				}
			}

			BuilderPlug.Me.ControlSectorArea.SaveConfig();
			
			General.Interface.HideInfo();
		}

		public override void OnRedrawDisplay()
		{
			renderer.RedrawSurface();
			
			if(renderer.StartPlotter(true))
			{
				renderer.PlotLinedefSet(General.Map.Map.Linedefs);
				renderer.PlotVerticesSet(General.Map.Map.Vertices);
				if((highlighted != null) && !highlighted.IsDisposed)
				{
					renderer.PlotSector(highlighted, General.Colors.Highlight);
				}

				renderer.Finish();
			}

			if(renderer.StartThings(true))
			{
				renderer.RenderThingSet(General.Map.ThingsFilter.HiddenThings, Presentation.THINGS_HIDDEN_ALPHA);
				renderer.RenderThingSet(General.Map.ThingsFilter.VisibleThings, 1.0f);
				renderer.RenderSRB2Extras();
				renderer.Finish();
			}

			if(renderer.StartOverlay(true))
			{

				if(selecting) RenderMultiSelection();

				renderer.Finish();
			}

			UpdateOverlay();
			
			renderer.Present();
		}

		protected override void OnSelectBegin()
		{
			if((highlighted != null) && !highlighted.IsDisposed)
			{
				if(renderer.StartPlotter(false))
				{
					renderer.PlotSector(highlighted);
					renderer.Finish();
					renderer.Present();
				}
			}

			base.OnSelectBegin();
		}

		protected override void OnSelectEnd()
		{
			if(!selecting)
			{
				if((highlighted != null) && !highlighted.IsDisposed)
				{
					SelectSector(highlighted, !highlighted.Selected, true);

					if (renderer.StartPlotter(false))
					{
						renderer.PlotSector(highlighted, General.Colors.Highlight);
						renderer.Finish();
						renderer.Present();
					}

					TextLabel[] labelarray = labels[highlighted];
					foreach(TextLabel l in labelarray) l.Color = General.Colors.Highlight;
					updateOverlaySurfaces();
					UpdateOverlay();
					renderer.Present();

					if (General.Interface.AltState ^ BuilderModes.BuilderPlug.Me.SyncronizeThingEdit) General.Interface.RedrawDisplay();
				}
			}

			base.OnSelectEnd();
		}

		protected override void OnEditBegin()
		{
			if (((highlighted != null) && !highlighted.IsDisposed) || csahighlight == ControlSectorArea.Highlight.Body)
			{
				editpressed = true;

				if (csahighlight != ControlSectorArea.Highlight.Body)
				{
					if (!highlighted.Selected && (BuilderPlug.Me.AutoClearSelection || (General.Map.Map.SelectedSectorsCount == 0)))
					{
						General.Map.Map.ClearSelectedSectors();
						General.Map.Map.ClearSelectedLinedefs();
						SelectSector(highlighted, true, false);
						updateOverlaySurfaces();
						General.Interface.RedrawDisplay();
					}

					if (renderer.StartPlotter(false))
					{
						renderer.PlotSector(highlighted);
						renderer.Finish();
						renderer.Present();
					}
				}
			}
			
			base.OnEditBegin();
		}

		protected override void OnEditEnd()
		{
			if(editpressed && !dragging)
			{
				if (csahighlight == ControlSectorArea.Highlight.Body)
				{
					BuilderPlug.Me.ControlSectorArea.Edit();
				}
				else
				{
					ICollection<Sector> selected = General.Map.Map.GetSelectedSectors(true);
					if (selected.Count > 0)
					{
						if (General.Interface.IsActiveWindow)
						{
							DialogResult result = BuilderPlug.Me.ThreeDFloorEditor();

							if (result == DialogResult.OK)
							{
								BuilderPlug.ProcessThreeDFloors(BuilderPlug.TDFEW.ThreeDFloors);
								General.Map.Map.Update();

								threedfloors = BuilderPlug.GetThreeDFloors(General.Map.Map.Sectors.ToList());
							}

							if (selected.Count == 1)
							{
								General.Map.Map.ClearSelectedSectors();
								General.Map.Map.ClearSelectedLinedefs();
							}

							General.Map.Renderer2D.UpdateExtraFloorFlag();

							SetupLabels();
							UpdateLabels();

							updateOverlaySurfaces();
							UpdateOverlay();
							General.Interface.RedrawDisplay();
						}
					}
				}
			}

			editpressed = false;
			base.OnEditEnd();
		}
		
		public override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);

			if (selectpressed && !editpressed && !selecting)
			{
				Vector2D delta = mousedownpos - mousepos;
				if ((Math.Abs(delta.x) > 2) || (Math.Abs(delta.y) > 2))
				{
					StartMultiSelection();
				}
			}
			else if (paintselectpressed && !editpressed && !selecting)
			{
				Linedef l = General.Map.Map.NearestLinedefRange(mousemappos, BuilderPlug.Me.HighlightRange / renderer.Scale);
				Sector s = null;

				if (l != null)
				{
					double side = l.SideOfLine(mousemappos);
					if (side > 0)
					{
						if (l.Back != null) s = l.Back.Sector;
					}
					else
					{
						if (l.Front != null) s = l.Front.Sector;
					}

					if (s != null)
					{
						if (s != highlighted)
						{
							highlighted = s;
							if (General.Interface.ShiftState ^ BuilderPlug.Me.AdditivePaintSelect)
								SelectSector(highlighted, true, true);
							else if (General.Interface.CtrlState)
								SelectSector(highlighted, false, true);
							else
								SelectSector(highlighted, !highlighted.Selected, true);

							updateOverlaySurfaces();
							UpdateOverlay();
							General.Interface.RedrawDisplay();
						}
					}
					else if (highlighted != null)
					{
						Highlight(null);

						updateOverlaySurfaces();
						UpdateOverlay();
						General.Interface.RedrawDisplay();
					}

					UpdateSelectionInfo();
				}
			}
			else if (e.Button == MouseButtons.None)
			{
				csahighlight = BuilderPlug.Me.ControlSectorArea.CheckHighlight(mousemappos, renderer.Scale);

				if (csahighlight != ControlSectorArea.Highlight.None)
				{
					switch (csahighlight)
					{
						case ControlSectorArea.Highlight.OuterTop:
						case ControlSectorArea.Highlight.OuterBottom:
							General.Interface.SetCursor(Cursors.SizeNS);
							break;
						case ControlSectorArea.Highlight.OuterLeft:
						case ControlSectorArea.Highlight.OuterRight:
							General.Interface.SetCursor(Cursors.SizeWE);
							break;
						case ControlSectorArea.Highlight.OuterTopLeft:
						case ControlSectorArea.Highlight.OuterBottomRight:
							General.Interface.SetCursor(Cursors.SizeNWSE);
							break;
						case ControlSectorArea.Highlight.OuterTopRight:
						case ControlSectorArea.Highlight.OuterBottomLeft:
							General.Interface.SetCursor(Cursors.SizeNESW);
							break;
						case ControlSectorArea.Highlight.Body:
							General.Interface.SetCursor(Cursors.Hand);
							break;
					}

					Highlight(null);
					return;
				}

				General.Interface.SetCursor(Cursors.Default);

				Linedef l = General.Map.Map.NearestLinedef(mousemappos);
				if (l != null)
				{
					double side = l.SideOfLine(mousemappos);
					if (side > 0)
					{
						if (l.Back != null)
						{
							if (l.Back.Sector != highlighted) Highlight(l.Back.Sector);
						}
						else
						{
							Highlight(null);
						}
					}
					else
					{
						if (l.Front != null)
						{
							if (l.Front.Sector != highlighted) Highlight(l.Front.Sector);
						}
						else
						{
							Highlight(null);
						}
					}
				}
				else
				{
					Highlight(null);
				}
			}
			else if (dragging && csahighlight != ControlSectorArea.Highlight.None)
			{
				BuilderPlug.Me.ControlSectorArea.SnapToGrid(csahighlight, mousemappos, renderer.DisplayToMap(mouselastpos));
				Highlight(null);
			}
		}

		public override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);

			Highlight(null);
		}

		protected override void OnDragStart(MouseEventArgs e)
		{
			base.OnDragStart(e);

			if(e.Button == MouseButtons.Right)
				dragging = true;

		}

		protected override void OnDragStop(MouseEventArgs e)
		{
			dragging = false;

			BuilderPlug.Me.ControlSectorArea.SaveConfig();
		}

		protected override void OnEndMultiSelection()
		{
			bool selectionvolume = ((Math.Abs(base.selectionrect.Width) > 0.1f) && (Math.Abs(base.selectionrect.Height) > 0.1f));

			if(BuilderPlug.Me.AutoClearSelection && !selectionvolume)
			{
				General.Map.Map.ClearSelectedLinedefs();
				General.Map.Map.ClearSelectedSectors();
			}

			if(selectionvolume)
			{
				if(General.Interface.ShiftState ^ BuilderPlug.Me.AdditiveSelect)
				{
					foreach(Linedef l in General.Map.Map.Linedefs)
					{
						l.Selected |= ((l.Start.Position.x >= selectionrect.Left) &&
									   (l.Start.Position.y >= selectionrect.Top) &&
									   (l.Start.Position.x <= selectionrect.Right) &&
									   (l.Start.Position.y <= selectionrect.Bottom) &&
									   (l.End.Position.x >= selectionrect.Left) &&
									   (l.End.Position.y >= selectionrect.Top) &&
									   (l.End.Position.x <= selectionrect.Right) &&
									   (l.End.Position.y <= selectionrect.Bottom));
					}
				}
				else
				{
					foreach(Linedef l in General.Map.Map.Linedefs)
					{
						l.Selected = ((l.Start.Position.x >= selectionrect.Left) &&
									  (l.Start.Position.y >= selectionrect.Top) &&
									  (l.Start.Position.x <= selectionrect.Right) &&
									  (l.Start.Position.y <= selectionrect.Bottom) &&
									  (l.End.Position.x >= selectionrect.Left) &&
									  (l.End.Position.y >= selectionrect.Top) &&
									  (l.End.Position.x <= selectionrect.Right) &&
									  (l.End.Position.y <= selectionrect.Bottom));
					}
				}
				
				foreach(Sector s in General.Map.Map.Sectors)
				{
					bool allselected = true;
					foreach(Sidedef sd in s.Sidedefs)
					{
						if(!sd.Line.Selected)
						{
							allselected = false;
							break;
						}
					}
					
					SelectSector(s, allselected, false);
				}
				
				foreach(Sidedef sd in General.Map.Map.Sidedefs)
					if(!sd.Sector.Selected && ((sd.Other == null) || !sd.Other.Sector.Selected))
						sd.Line.Selected = false;

				updateOverlaySurfaces();
			}
			
			base.OnEndMultiSelection();
			if(renderer.StartOverlay(true)) renderer.Finish();
			General.Interface.RedrawDisplay();
		}

		protected override void OnUpdateMultiSelection()
		{
			base.OnUpdateMultiSelection();

			if(renderer.StartOverlay(true))
			{
				RenderMultiSelection();
				renderer.Finish();
				renderer.Present();
			}
		}

		public override bool OnCopyBegin()
		{
			if((General.Map.Map.GetSelectedSectors(true).Count == 0) && (highlighted != null))
			{
				SelectSector(highlighted, true, true);
			}

			General.Map.Map.MarkAllSelectedGeometry(true, false, true, true, false);

			return General.Map.Map.GetMarkedSectors(true).Count > 0;
		}

		public override bool OnPasteBegin(PasteOptions options)
		{
			return true;
		}

		public override void OnPasteEnd(PasteOptions options)
		{
			General.Map.Map.ClearAllSelected();
			General.Map.Map.SelectMarkedGeometry(true, true);
			General.Map.Renderer2D.UpdateExtraFloorFlag();

			EditSelectionMode editmode = new EditSelectionMode();
			editmode.Pasting = true;
			editmode.UpdateSlopes = true;
			editmode.PasteOptions = options;
			General.Editing.ChangeMode(editmode);
		}

		public override bool OnUndoBegin()
		{
			General.Map.Map.ClearAllSelected();

			return base.OnUndoBegin();
		}

		public override void OnUndoEnd()
		{
			threedfloors = BuilderPlug.GetThreeDFloors(General.Map.Map.Sectors.ToList());

			if (BuilderPlug.Me.SelectChangedAfterUndoRedo)
			{
				General.Map.Map.SelectMarkedGeometry(true, true);
				General.Map.Map.ConvertSelection(SelectionType.Sectors);
			}

			SetupLabels();
			UpdateLabels();
		}
		
		public override bool OnRedoBegin()
		{
			General.Map.Map.ClearAllSelected();

			return base.OnRedoBegin();
		}

		public override void OnRedoEnd()
		{
			threedfloors = BuilderPlug.GetThreeDFloors(General.Map.Map.Sectors.ToList());

			if (BuilderPlug.Me.SelectChangedAfterUndoRedo)
			{
				General.Map.Map.SelectMarkedGeometry(true, true);
				General.Map.Map.ConvertSelection(SelectionType.Sectors);
			}

			SetupLabels();
			UpdateLabels();
		}

		[BeginAction("classicpaintselect", Library = "BuilderModes" )]
		void OnPaintSelectBegin()
		{
			if (highlighted != null)
			{
				if (General.Interface.ShiftState ^ BuilderPlug.Me.AdditivePaintSelect)
					SelectSector(highlighted, true, true);
				else if (General.Interface.CtrlState)
					SelectSector(highlighted, false, true);
				else
					SelectSector(highlighted, !highlighted.Selected, true);

				updateOverlaySurfaces();
				UpdateOverlay();
				General.Interface.RedrawDisplay();
			}

			paintselectpressed = true;
		}

		[EndAction("classicpaintselect", Library = "BuilderModes")]
		void OnPaintSelectEnd()
		{
			paintselectpressed = false;
		}

		#endregion

		#region ================== Actions

		[BeginAction("clearselection", BaseAction = true)]
		public void ClearSelection()
		{
			General.Map.Map.ClearAllSelected();

			foreach (TextLabel[] labelarray in labels.Values)
				foreach (TextLabel l in labelarray) l.Text = "";

			SetupLabels();
			UpdateLabels();

			updateOverlaySurfaces();

			General.Interface.RedrawDisplay();
		}

		[BeginAction("cyclehighlighted3dfloorup")]
		public void CycleHighlighted3DFloorUp()
		{
			if (highlighted == null)
				return;

			List<ThreeDFloor> tdfs = new List<ThreeDFloor>();

			foreach (ThreeDFloor tdf in threedfloors.Where(o => o.TaggedSectors.Contains(highlighted)).OrderByDescending(o => o.TopHeight))
				tdfs.Add(tdf);

			if (tdfs.Count == 0)
			{
				highlighted3dfloor = null;
			}
			else if (highlighted3dfloor == null)
			{
				highlighted3dfloor = tdfs.Last();
			}
			else
			{
				int i;

				for (i = tdfs.Count-1; i >= 0; i--)
				{
					if (tdfs[i] == highlighted3dfloor)
					{
						if (i > 0)
						{
							highlighted3dfloor = tdfs[i - 1];
							break;
						}
					}
				}

				if (i < 0)
					highlighted3dfloor = null;
			}

			UpdateDocker(highlighted);

			updateOverlaySurfaces();

			General.Interface.RedrawDisplay();

		}

		[BeginAction("cyclehighlighted3dfloordown")]
		public void CycleHighlighted3DFloorDown()
		{
			if (highlighted == null)
				return;

			List<ThreeDFloor> tdfs = new List<ThreeDFloor>();

			foreach (ThreeDFloor tdf in threedfloors.Where(o => o.TaggedSectors.Contains(highlighted)).OrderByDescending(o => o.TopHeight))
				tdfs.Add(tdf);

			if (tdfs.Count == 0)
			{
				highlighted3dfloor = null;
			}
			else if (highlighted3dfloor == null)
			{
				highlighted3dfloor = tdfs[0];
			}
			else
			{
				int i;

				for (i = 0; i < tdfs.Count; i++)
				{
					if (tdfs[i] == highlighted3dfloor)
					{
						if (i < tdfs.Count-1)
						{
							highlighted3dfloor = tdfs[i + 1];
							break;
						}
					}
				}

				if (i == tdfs.Count)
					highlighted3dfloor = null;
			}

			UpdateDocker(highlighted);

			updateOverlaySurfaces();

			General.Interface.RedrawDisplay();
		}

		[BeginAction("relocate3dfloorcontrolsectors")]
		public void RelocateControlSectors()
		{
			List<Vector2D> positions;
			Dictionary<Sector, List<Thing>> controlsectorthings = new Dictionary<Sector, List<Thing>>();

			if (threedfloors.Count == 0)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "There are no control sectors to relocate");
				return;
			}

			try
			{
				 positions = BuilderPlug.Me.ControlSectorArea.GetRelocatePositions(threedfloors.Count);
			}
			catch (Exception e)
			{
				General.Interface.DisplayStatus(StatusType.Warning, e.Message + ". Please increase the size of the control sector area");
				return;
			}

			if (positions.Count != threedfloors.Count)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Mismatch between number of relocation points and control sectors. Aborted");
				return;
			}

			Parallel.ForEach(General.Map.Map.Things, t => {
				t.DetermineSector(blockmap);
			});

			foreach (ThreeDFloor tdf in threedfloors)
			{
				tdf.Sector.UpdateBBox();

				if (tdf.Sector.BBox.Width > BuilderPlug.Me.ControlSectorArea.SectorSize || tdf.Sector.BBox.Height > BuilderPlug.Me.ControlSectorArea.SectorSize)
				{
					General.Interface.DisplayStatus(StatusType.Warning, string.Format("Control sector {0} exceeds horizontal or vertical dimension of {1}. Aborted", tdf.Sector.Index, BuilderPlug.Me.ControlSectorArea.SectorSize));
					return;
				}

				if (!controlsectorthings.ContainsKey(tdf.Sector))
					controlsectorthings.Add(tdf.Sector, new List<Thing>());

				List<BlockEntry> belist = blockmap.GetSquareRange(tdf.Sector.BBox);
				foreach (BlockEntry be in belist)
					foreach (Thing t in be.Things)
						if(t.Sector == tdf.Sector)
							controlsectorthings[tdf.Sector].Add(t);
			}

			General.Map.UndoRedo.CreateUndo("Relocate 3D floor control sectors");

			int i = 0;

			foreach (ThreeDFloor tdf in threedfloors)
			{
				Vector2D offset = new Vector2D(tdf.Sector.BBox.Left - positions[i].x, tdf.Sector.BBox.Bottom - positions[i].y);
				HashSet<Vertex> vertices = new HashSet<Vertex>();

				foreach (Sidedef sd in tdf.Sector.Sidedefs)
				{
					vertices.Add(sd.Line.Start);
					vertices.Add(sd.Line.End);
				}

				foreach (Vertex v in vertices)
					v.Move(v.Position - offset);

				foreach (Thing t in controlsectorthings[tdf.Sector])
					t.Move(t.Position - new Vector3D(offset));

				tdf.Sector.UpdateBBox();

				i++;
			}

			CreateBlockmap();

			General.Map.Map.Update();
			General.Interface.RedrawDisplay();
		}

		[BeginAction("select3dfloorcontrolsector")]
		public void Select3DFloorControlSector()
		{
			if (highlighted3dfloor == null)
			{
				CycleHighlighted3DFloorDown();
			}

			if (highlighted3dfloor == null)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "You have to highlight a 3D floor to select its control sector");
				return;
			}

			SelectSector(highlighted3dfloor.Sector, true, true);

			updateOverlaySurfaces();

			General.Interface.RedrawDisplay();

			General.Interface.DisplayStatus(StatusType.Info, String.Format("3D floor control sector selected. {0} sector(s) selected.", General.Map.Map.GetSelectedSectors(true).Count));
		}

		[BeginAction("duplicate3dfloorgeometry")]
		public void Duplicate3DFloorGeometry()
		{
			List<Sector> selectedsectors;
			List<ThreeDFloor> duplicatethreedfloors;
			List<DrawnVertex> drawnvertices;
			Dictionary<int, int> tagreplacements = new Dictionary<int, int>();
			List<int> tagblacklist = new List<int>();

			if ((General.Map.Map.GetSelectedSectors(true).Count == 0) && (highlighted != null))
			{
				SelectSector(highlighted, true, true);
			}

			selectedsectors = General.Map.Map.GetSelectedSectors(true).ToList();

			duplicatethreedfloors = BuilderPlug.GetThreeDFloors(selectedsectors);

			foreach (ThreeDFloor tdf in threedfloors)
				foreach (int tag in tdf.Tags)
					if (!tagblacklist.Contains(tag))
						tagblacklist.Add(tag);

			if (duplicatethreedfloors.Count == 0)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Selected geometry doesn't contain 3D floors");
				return;
			}

			try
			{
				drawnvertices = BuilderPlug.Me.ControlSectorArea.GetNewControlSectorVertices(duplicatethreedfloors.Count);
			}
			catch (NoSpaceInCSAException e)
			{
				General.Interface.DisplayStatus(StatusType.Warning, string.Format("Could not create 3D floor control sector geometry: {0}", e.Message));
				return;
			}

			General.Map.UndoRedo.CreateUndo(duplicateundodescription);
			
			foreach (ThreeDFloor tdf in duplicatethreedfloors)
			{
				int newtag;
				int oldtag = tdf.UDMFTag;

				if(!tdf.CreateGeometry(new List<int>(), drawnvertices, tdf.LinedefProperties, tdf.SectorProperties, true, out newtag))
				{
					General.Map.UndoRedo.WithdrawUndo();
					return;
				}

				tagreplacements[oldtag] = newtag;
			}

			foreach (Sector s in selectedsectors)
			{
				foreach (int oldtag in tagreplacements.Keys)
				{
					if (s.Tags.Contains(oldtag))
					{
						s.Tags.Remove(oldtag);
						s.Tags.Add(tagreplacements[oldtag]);
					}
				}
			}

			if(!CopyPasteManager.DoCopySelection("3D floor test copy!"))
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Something failed trying to copy the selection");
				General.Map.UndoRedo.WithdrawUndo();
				return;
			}

			foreach(Sector s in selectedsectors)
			{
				foreach(int oldtag in tagreplacements.Keys)
				{
					if(s.Tags.Contains(tagreplacements[oldtag]))
					{
						s.Tags.Remove(tagreplacements[oldtag]);
						s.Tags.Add(oldtag);
					}
				}
			}

			PasteOptions po = new PasteOptions() { ChangeTags = 0, RemoveActions = false };

			CopyPasteManager.DoPasteSelection(po);
		}

		#endregion
	}
}
