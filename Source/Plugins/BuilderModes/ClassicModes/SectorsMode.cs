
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
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Collections.Concurrent;
using CodeImp.DoomBuilder.Actions;
using CodeImp.DoomBuilder.BuilderModes.Interface;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Types;
using CodeImp.DoomBuilder.Windows;
using System.Runtime.ExceptionServices;
using CodeImp.DoomBuilder.BuilderModes.ClassicModes;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	[EditMode(DisplayName = "Sectors Mode",
			  SwitchAction = "sectorsmode",
			  ButtonImage = "SectorsMode.png",
			  ButtonOrder = int.MinValue + 200,
			  ButtonGroup = "000_editing",
			  UseByDefault = true,
			  SafeStartMode = true)]

	public class SectorsMode : BaseClassicMode
	{
		#region ================== Constants

		private const int MAX_SECTOR_LABELS = 256;

		#endregion

		#region ================== Variables

		private Sector highlighted;
		private readonly Association highlightasso;

		new private bool editpressed;

		private Dictionary<Sector, TextLabel[]> labels;
		private List<ITextLabel> torenderlabels;

		private readonly Dictionary<int, string[]> effects;
		
		private FlatVertex[] overlayGeometry;
		private Dictionary<Sector, string[]> selectedEffectLabels;
		private Dictionary<Sector, string[]> unselectedEffectLabels;

		BlockMap<BlockEntry> blockmap;
		bool addedlinedefstoblockmap;

		private Dictionary<string, float> textlabelsizecache;

		private ConcurrentDictionary<Thing, bool> determinedsectorthings;

		private ICollection<Sector> editsectors;

		private bool allowautosave;

		#endregion

		#region ================== Properties

		public override object HighlightedObject { get { return highlighted; } }

		#endregion

		#region ================== Constructor / Disposer

		public SectorsMode()
		{
			highlightasso = new Association(renderer);

			textlabelsizecache = new Dictionary<string, float>();

			effects = new Dictionary<int, string[]>();
			foreach(SectorEffectInfo info in General.Map.Config.SortedSectorEffects) 
			{
				string name = info.Index + ": " + info.Title;
				effects.Add(info.Index, new[] { name, "E" + info.Index });
			}
		}

		public override void Dispose()
		{
			if(!isdisposed)
			{
				foreach(TextLabel[] lbl in labels.Values)
					foreach(TextLabel l in lbl) l.Dispose();

				base.Dispose();
			}
		}

		#endregion

		#region ================== Methods


		private static int CreateSelectionCRC(ICollection<Sector> selection) 
		{
			CRC crc = new CRC();
			crc.Add(selection.Count);
			foreach(Sector s in selection) crc.Add(s.FixedIndex);
			return (int)(crc.Value & 0xFFFFFFFF);
		}

		private void SetupLabels()
		{
			if(labels != null)
			{
				foreach(TextLabel[] lbl in labels.Values)
					foreach(TextLabel l in lbl) l.Dispose();
			}

			PixelColor c = (General.Settings.UseHighlight ? General.Colors.Highlight : General.Colors.Selection);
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
					labelarray[i].Color = c;
					labelarray[i].BackColor = General.Colors.Background.WithAlpha(128);
				}
				labels.Add(s, labelarray);
			}
		}

		private void UpdateOverlay()
		{
			if(General.Map.Map.IsSafeToAccess && renderer.StartOverlay(true))
			{
				ICollection<Sector> orderedselection = General.Map.Map.GetSelectedSectors(true);
				
				if(General.Settings.UseHighlight) 
				{
					renderer.RenderHighlight(overlayGeometry, General.Colors.Selection.WithAlpha(64).ToInt());
				}

				if(General.Settings.UseHighlight && highlighted != null) 
				{
					renderer.RenderHighlight(highlighted.FlatVertices, General.Colors.Highlight.WithAlpha(64).ToInt());
				}

				if(General.Map.UDMF && General.Settings.RenderComments)
				{
					foreach(Sector s in General.Map.Map.Sectors) RenderComment(s);
				}

				if(BuilderPlug.Me.ViewSelectionNumbers && orderedselection.Count < MAX_SECTOR_LABELS) 
				{
					List<ITextLabel> torender = new List<ITextLabel>(orderedselection.Count);
					foreach(Sector s in orderedselection) 
					{
						if(labels[s].Length == 0) continue;
						
						TextLabel[] labelarray = labels[s];
						float requiredsize = (labelarray[0].TextSize.Height / 2) / renderer.Scale;
						for(int i = 0; i < s.Labels.Count; i++) 
						{
							if(!string.IsNullOrEmpty(labelarray[i].Text) && requiredsize < s.Labels[i].radius)
								torender.Add(labelarray[i]);
						}
					}
					renderer.RenderText(torender);
				}

				renderer.RenderText(torenderlabels);
				
				renderer.Finish();
			}
		}

		private string[] GetEffectText(Sector s) 
		{
			string tagstr = string.Empty;
			string tagstrshort = string.Empty;
			string effectstr = string.Empty;
			string effectstrshort = string.Empty;

			if(s.Effect != 0)
			{
				if(effects.ContainsKey(s.Effect))
					effectstr = effects[s.Effect][0];
				else
					effectstr = s.Effect + " - " + General.Map.Config.GetGeneralizedSectorEffectName(s.Effect);
				effectstrshort = "E" + s.Effect;
			}

			if(s.Tag != 0)
			{
				if(s.Tags.Count > 1)
				{
					string[] stags = new string[s.Tags.Count];
					for(int i = 0; i < s.Tags.Count; i++) stags[i] = s.Tags[i].ToString();
					tagstr = "Tags " + string.Join(", ", stags);
					tagstrshort = "T" + string.Join(",", stags);
				}
				else
				{
					tagstr = "Tag " + s.Tag;
					tagstrshort = "T" + s.Tag;
				}
			}

			string[] result = new[] { string.Empty, string.Empty };
			if(s.Effect != 0 && s.Tag != 0)
			{
				result[0] = tagstr + Environment.NewLine + effectstr;
				result[1] = tagstrshort + Environment.NewLine + effectstrshort;
			}
			else if(s.Effect != 0)
			{
				result[0] = effectstr;
				result[1] = effectstrshort;
			} 
			else if(s.Tag != 0)
			{
				result[0] = tagstr;
				result[1] = tagstrshort;
			}

			return result;
		}

		private void UpdateOverlaySurfaces() 
		{
			ICollection<Sector> orderedselection = General.Map.Map.GetSelectedSectors(true);
			List<FlatVertex> vertsList = new List<FlatVertex>();
			
			foreach(Sector s in orderedselection) vertsList.AddRange(s.FlatVertices);
			overlayGeometry = vertsList.ToArray();
		}

		private void UpdateEffectLabels()
		{
			selectedEffectLabels = new Dictionary<Sector, string[]>();
			unselectedEffectLabels = new Dictionary<Sector, string[]>();

			ICollection<Sector> orderedselection = General.Map.Map.GetSelectedSectors(true);
			foreach(Sector s in orderedselection) 
			{
				string[] labelText = GetEffectText(s);
				if(!string.IsNullOrEmpty(labelText[0])) 
					selectedEffectLabels.Add(s, labelText);
			}

			orderedselection = General.Map.Map.GetSelectedSectors(false);
			foreach(Sector s in orderedselection) 
			{
				string[] labelText = GetEffectText(s);
				if(!string.IsNullOrEmpty(labelText[0]))
					unselectedEffectLabels.Add(s, labelText);
			}

			UpdateToRenderLabels();
		}

		private void UpdateEffectLabels(IEnumerable<Sector> changedsectors)
		{
			foreach(Sector sector in changedsectors)
			{
				selectedEffectLabels.Remove(sector);
				unselectedEffectLabels.Remove(sector);

				string[] labeltext = GetEffectText(sector);
				if(string.IsNullOrEmpty(labeltext[0])) continue;
				if(sector.Selected) selectedEffectLabels[sector] = labeltext;
				else unselectedEffectLabels[sector] = labeltext;
			}

			UpdateToRenderLabels();
		}

		private void UpdateToRenderLabels()
		{
			UpdateToRenderLabels(renderer.Scale);
		}

		private void UpdateToRenderLabels(float scale)
		{
			torenderlabels = new List<ITextLabel>();
			List<Dictionary<Sector, string[]>> alllabelsgroups = new List<Dictionary<Sector, string[]>>();
			if(BuilderPlug.Me.ViewSelectionEffects)
			{
				if (!BuilderPlug.Me.ViewSelectionNumbers) alllabelsgroups.Add(selectedEffectLabels);
				alllabelsgroups.Add(unselectedEffectLabels);
			}

			foreach (Dictionary<Sector, string[]> labelsGroup in alllabelsgroups)
			{
				foreach (KeyValuePair<Sector, string[]> group in labelsGroup)
				{
					TextLabel[] labelarray = labels[group.Key];
					for (int i = 0; i < group.Key.Labels.Count; i++)
					{
						TextLabel l = labelarray[i];
						l.Color = General.Colors.InfoLine;

						if (!textlabelsizecache.ContainsKey(group.Value[0]))
							textlabelsizecache[group.Value[0]] = General.Interface.MeasureString(group.Value[0], l.Font).Width;

						float requiredsize = textlabelsizecache[group.Value[0]] / 2 / scale;

						if (requiredsize > group.Key.Labels[i].radius)
						{
							if (!textlabelsizecache.ContainsKey(group.Value[1]))
								textlabelsizecache[group.Value[1]] = General.Interface.MeasureString(group.Value[1], l.Font).Width;

							requiredsize = textlabelsizecache[group.Value[1]] / 2 / scale;

							string newtext;

							if (requiredsize > group.Key.Labels[i].radius)
								newtext = (requiredsize > group.Key.Labels[i].radius * 4 ? string.Empty : "+");
							else
								newtext = group.Value[1];

							if (l.Text != newtext)
								l.Text = newtext;
						}
						else
						{
							if (group.Value[0] != l.Text)
								l.Text = group.Value[0];
						}

						if (!string.IsNullOrEmpty(l.Text)) torenderlabels.Add(l);
					}
				}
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
			UpdateSelectedLabels();
		}

		private void Highlight(Sector s)
		{

			bool completeredraw = (highlighted != null) && (highlighted.Tag != 0 || Association.SectorHasUDMFFieldAssociations(highlighted));

			if(s != null && (s.Tag != 0 || Association.SectorHasUDMFFieldAssociations(s)))
			{
				highlightasso.Set(s);
			} 
			else 
			{
				highlightasso.Clear();
			}

			if((s != null) && (s.Tag != 0 || Association.SectorHasUDMFFieldAssociations(s))) completeredraw = true;

			if((highlighted != null) && !highlighted.IsDisposed)
			{
				TextLabel[] labelarray = labels[highlighted];
				PixelColor c = (General.Settings.UseHighlight ? General.Colors.Highlight : General.Colors.Selection);
				foreach(TextLabel l in labelarray) l.Color = c;
			}
			
			if((s != null) && !s.IsDisposed)
			{
				TextLabel[] labelarray = labels[s];
				PixelColor c = (General.Settings.UseHighlight ? General.Colors.Selection : General.Colors.Highlight);
				foreach(TextLabel l in labelarray) l.Color = c;
			}

			UpdateToRenderLabels();

			if (completeredraw)
			{
				highlighted = s;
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

			if((highlighted != null) && !highlighted.IsDisposed)
			{
				General.Interface.ShowSectorInfo(highlighted);
			}
			else
			{
				General.Interface.Display.HideToolTip();
				General.Interface.HideInfo();
			}
		}

		private void SelectSector(Sector s, bool selectstate, bool update)
		{
			bool selectionchanged = false;

			if(!s.IsDisposed)
			{
				if(selectstate && !s.Selected)
				{
					s.Selected = true;
					selectionchanged = true;
					
					if(update) 
					{ 
						string selectedCount = General.Map.Map.SelectedSectorsCount.ToString();
						PixelColor c = (General.Settings.UseHighlight ? General.Colors.Highlight : General.Colors.Selection);
						TextLabel[] labelarray = labels[s];
						foreach(TextLabel l in labelarray) 
						{
							l.Text = selectedCount;
							l.Color = c;
						}

						UpdateEffectLabels();
					}
				}
				else if(!selectstate && s.Selected)
				{
					s.Selected = false;
					selectionchanged = true;

					if(update) 
					{
						TextLabel[] labelarray = labels[s];

						foreach (TextLabel l in labelarray)
						{
							l.Text = "";
							l.Color = General.Colors.InfoLine;
						}

						UpdateSelectedLabels();
					}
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

					if(General.Interface.AltState ^ BuilderPlug.Me.SyncronizeThingEdit)
					{
						List<BlockEntry> belist = blockmap.GetSquareRange(s.BBox);
						HashSet<Thing> detthings = new HashSet<Thing>();
						ConcurrentBag<Thing> selthings = new ConcurrentBag<Thing>();

						foreach (BlockEntry be in belist)
						{
							foreach(Thing t in be.Things)
							{
								if (!determinedsectorthings.ContainsKey(t))
									detthings.Add(t);
								else if (t.Sector == s && t.Selected != s.Selected)
									selthings.Add(t);
							}
						}

						Parallel.ForEach(detthings, t => {
							t.DetermineSector(blockmap);
							determinedsectorthings[t] = true;
							if (t.Sector == s && t.Selected != s.Selected) selthings.Add(t);
						});

						foreach (Thing t in selthings)
							t.Selected = s.Selected;
					}

					if (update) 
					{
						UpdateOverlay();
						renderer.Present();
					}
				}
			}
		}

		private void UpdateSelectedLabels()
		{
			ICollection<Sector> orderedselection = General.Map.Map.GetSelectedSectors(true);
			PixelColor c = (General.Settings.UseHighlight ? General.Colors.Highlight : General.Colors.Selection);
			int index = 0;
			foreach(Sector s in orderedselection)
			{
				TextLabel[] labelarray = labels[s];
				foreach(TextLabel l in labelarray)
				{
					int labelnum = index + 1;
					l.Text = labelnum.ToString();
					l.Color = c;
				}
				index++;
			}

			UpdateEffectLabels();
		}

		private bool IsInSelectionRect(Sector s, List<Line2D> selectionOutline) 
		{
			if(selectionrect.Contains(s.BBox)) return true;

			if(BuilderPlug.Me.MarqueSelectTouching && s.BBox.IntersectsWith(selectionrect)) 
			{
				foreach(Sidedef side in s.Sidedefs) 
				{
					if((selectionrect.Contains((float)side.Line.Start.Position.x, (float)side.Line.Start.Position.y)
						|| selectionrect.Contains((float)side.Line.End.Position.x, (float)side.Line.End.Position.y))) 
						return true;
				}

				foreach(Sidedef side in s.Sidedefs) 
				{
					foreach(Line2D line in selectionOutline) 
					{
						if(Line2D.GetIntersection(side.Line.Line, line)) return true;
					}
				}
			}

			return false;
		}

		private List<Sector> GetOrderedSelection(Vector2D targetpoint, List<Line2D> selectionoutline)
		{
			List<Sector> result = new List<Sector>();
			foreach(Sector s in General.Map.Map.Sectors)
			{
				if(IsInSelectionRect(s, selectionoutline)) result.Add(s);
			}

			if(result.Count == 0) return result;

			result.Sort(delegate(Sector s1, Sector s2)
			{
				if(s1 == s2) return 0;

				double closest1 = double.MaxValue;
				foreach(Sidedef side in s1.Sidedefs)
				{
					Vector2D pos = (side.IsFront ? side.Line.Start : side.Line.End).Position;
					double curdistance = Vector2D.DistanceSq(pos, targetpoint);
					if(curdistance < closest1) closest1 = curdistance;
				}

				double closest2 = double.MaxValue;
				foreach(Sidedef side in s2.Sidedefs)
				{
					Vector2D pos = (side.IsFront ? side.Line.Start : side.Line.End).Position;
					double curdistance = Vector2D.DistanceSq(pos, targetpoint);
					if(curdistance < closest2) closest2 = curdistance;
				}

				return (closest1 - closest2) < 0 ? -1 : ((closest1 - closest2) > 0 ? 1 : 0);
			});

			return result;
		}

		public override void SelectMapElement(SelectableElement element)
		{
			Sector sector = element as Sector;
			if(sector != null) 
			{
				SelectSector(sector, true, true);

				UpdateOverlaySurfaces();
				UpdateSelectionInfo();
			}
		}

		



		public override void ZoomIn()
		{
			float z = renderer.Scale * (1.0f + General.Settings.ZoomFactor * 0.1f);

			UpdateToRenderLabels(z);

			base.ZoomIn();
		}

		



		public override void ZoomOut()
		{
			float z = renderer.Scale * (1.0f / (1.0f + General.Settings.ZoomFactor * 0.1f));

			UpdateToRenderLabels(z);

			base.ZoomOut();
		}

		



		private void CreateBlockmap()
		{
			RectangleF area = MapSet.CreateArea(General.Map.Map.Vertices);
			area = MapSet.IncreaseArea(area, General.Map.Map.Things);
			blockmap = new BlockMap<BlockEntry>(area, 512);
			blockmap.AddSectorsSet(General.Map.Map.Sectors);
			blockmap.AddThingsSet(General.Map.Map.Things);

			addedlinedefstoblockmap = false;
		}

		#endregion
		
		#region ================== Events

		public override void OnHelp()
		{
			General.ShowHelp("e_sectors.html");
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

			General.Interface.BeginToolbarUpdate();
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.CopyProperties);
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.PasteProperties);
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.PastePropertiesOptions);
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.SeparatorCopyPaste);
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.ViewSelectionNumbers);
			BuilderPlug.Me.MenusForm.ViewSelectionEffects.Text = "View Tags and Effects";
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.ViewSelectionEffects);
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.SeparatorSectors1);
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.MakeDoor);
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.SeparatorSectors2);
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.MakeGradientBrightness);
			if(General.Map.UDMF) General.Interface.AddButton(BuilderPlug.Me.MenusForm.GradientModeMenu);
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.GradientInterpolationMenu);
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.MakeGradientFloors);
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.MakeGradientCeilings);
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.SeparatorSectors3);
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.MarqueSelectTouching);
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.SyncronizeThingEditButton);
			if (General.Map.UDMF)
			{
				General.Interface.AddButton(BuilderPlug.Me.MenusForm.TextureOffsetLock, ToolbarSection.Geometry);
				General.Interface.AddButton(BuilderPlug.Me.MenusForm.TextureOffset3DFloorLock, ToolbarSection.Geometry);
			}
			General.Interface.EndToolbarUpdate();
			
			General.Map.Map.ConvertSelection(SelectionType.Sectors);

			BuilderPlug.Me.MenusForm.SyncronizeThingEditButton.ToolTipText = "Synchronized Things Editing" + Environment.NewLine + BuilderPlug.Me.MenusForm.SyncronizeThingEditSectorsItem.ToolTipText;

			CreateBlockmap();

			if(BuilderPlug.Me.SyncronizeThingEdit)
			{
				ICollection<Sector> sectors = General.Map.Map.GetSelectedSectors(true);

				foreach(Sector s in sectors)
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

			determinedsectorthings = new ConcurrentDictionary<Thing, bool>();

			SetupLabels();
			
			UpdateSelectedLabels();
			UpdateOverlaySurfaces();
			UpdateSelectionInfo();

			allowautosave = true;
		}

		public override void OnDisengage()
		{
			base.OnDisengage();

			General.Interface.BeginToolbarUpdate();
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.CopyProperties);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.PasteProperties);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.PastePropertiesOptions);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.SeparatorCopyPaste);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.ViewSelectionNumbers);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.ViewSelectionEffects);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.SeparatorSectors1);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.MakeDoor);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.SeparatorSectors2);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.MakeGradientBrightness);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.GradientModeMenu);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.GradientInterpolationMenu);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.MakeGradientFloors);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.MakeGradientCeilings);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.SeparatorSectors3);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.MarqueSelectTouching);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.SyncronizeThingEditButton);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.TextureOffsetLock);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.TextureOffset3DFloorLock);
			General.Interface.EndToolbarUpdate();
			
			General.Map.Map.ClearSelectedLinedefs();
			
			EditSelectionMode mode = General.Editing.NewMode as EditSelectionMode;
			if(mode != null)
			{
				if(!mode.Pasting)
				{
					if((General.Map.Map.GetSelectedSectors(true).Count == 0) && (highlighted != null))
					{
						SelectSector(highlighted, true, false);
						UpdateSelectedLabels();
					}
				}
			}
			
			General.Interface.HideInfo();
			General.Interface.Display.HideToolTip();
		}
		
		public override void OnRedrawDisplay()
		{
			renderer.RedrawSurface();
			List<Line3D> eventlines = new List<Line3D>();
			
			if(renderer.StartPlotter(true))
			{
				renderer.PlotLinedefSet(General.Map.Map.Linedefs);
				renderer.PlotVerticesSet(General.Map.Map.Vertices);
				if((highlighted != null) && !highlighted.IsDisposed)
				{
					renderer.PlotSector(highlighted, General.Colors.Highlight);
					highlightasso.Plot();
				}
				renderer.Finish();
			}

			if(renderer.StartThings(true))
			{
				renderer.RenderThingSet(General.Map.ThingsFilter.HiddenThings, General.Settings.HiddenThingsAlpha);
				renderer.RenderThingSet(General.Map.ThingsFilter.VisibleThings, General.Settings.ActiveThingsAlpha);
				renderer.RenderSRB2Extras();
				renderer.Finish();
			}

			UpdateOverlay();

			if(renderer.StartOverlay(false)) 
			{
				if (highlighted != null && !highlighted.IsDisposed) highlightasso.Render();
				if (selecting) RenderMultiSelection();

				renderer.Finish();
			}
			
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
					
					if(renderer.StartPlotter(false))
					{
						renderer.PlotSector(highlighted, General.Colors.Highlight);
						renderer.Finish();
						renderer.Present();
					}

					TextLabel[] labelarray = labels[highlighted];
					PixelColor c;
					
					if(highlighted.Selected)
						c = General.Settings.UseHighlight ? General.Colors.Selection : General.Colors.Highlight;
					else
						c = General.Colors.InfoLine;

					foreach (TextLabel l in labelarray) l.Color = c;
					UpdateOverlaySurfaces();
					UpdateOverlay();
					renderer.Present();

					if(General.Interface.AltState ^ BuilderPlug.Me.SyncronizeThingEdit) General.Interface.RedrawDisplay();
				}
				else if(BuilderPlug.Me.AutoClearSelection)
				{
					if(General.Map.Map.SelectedSectorsCount > 0)
					{
						General.Map.Map.ClearSelectedLinedefs();
						General.Map.Map.ClearSelectedSectors();
						UpdateOverlaySurfaces();
					}

					if(BuilderPlug.Me.SyncronizeThingEdit && General.Map.Map.SelectedThingsCount > 0)
					{
						General.Map.Map.ClearSelectedThings();
					}
					
					General.Interface.RedrawDisplay();
				}

				UpdateSelectionInfo();
			}

			base.OnSelectEnd();
		}

		protected override void OnEditBegin()
		{
			if(General.Map.Map.GetSelectedSectors(true).Count != 0)
			{
				editpressed = true;
				editsectors = General.Map.Map.GetSelectedSectors(true);
			}
			else if((highlighted != null) && !highlighted.IsDisposed)
			{
				editpressed = true;

				if (!highlighted.Selected)
				{
					General.Map.Map.ClearSelectedSectors();
					General.Map.Map.ClearSelectedLinedefs();

					editsectors = new List<Sector> { highlighted };

					UpdateSelectedLabels();
					UpdateOverlaySurfaces();
					UpdateSelectionInfo();
					General.Interface.RedrawDisplay();
				}
				else
				{
					editsectors = General.Map.Map.GetSelectedSectors(true);
				}

				if(renderer.StartPlotter(false))
				{
					renderer.PlotSector(highlighted, General.Colors.Highlight);
					renderer.Finish();
					renderer.Present();
				}
			}
			else if(!selecting && BuilderPlug.Me.AutoDrawOnEdit)
			{
				DrawGeometryMode drawmode = new DrawGeometryMode();
				bool snaptogrid = General.Interface.ShiftState ^ General.Interface.SnapToGrid;
				bool snaptonearest = General.Interface.CtrlState ^ General.Interface.AutoMerge;
				DrawnVertex v = DrawGeometryMode.GetCurrentPosition(mousemappos, snaptonearest, snaptogrid, false, false, renderer, new List<DrawnVertex>());
				
				if(drawmode.DrawPointAt(v))
					General.Editing.ChangeMode(drawmode);
				else
					General.Interface.DisplayStatus(StatusType.Warning, "Failed to draw point: outside of map boundaries.");
			}
			
			base.OnEditBegin();
		}

		protected override void OnEditEnd()
		{
			if(editpressed && !EditReleaseInterrupted)
			{
				if(editsectors?.Count > 0)
				{
					if(General.Interface.IsActiveWindow)
					{
						allowautosave = false;
						int oldtagsignature = GetSectorTagSignature(editsectors);

						try
						{
							General.Interface.OnEditFormValuesChanged += sectorEditForm_OnValuesChanged;
							General.Interface.ShowEditSectors(editsectors);
						}
						finally
						{
							General.Interface.OnEditFormValuesChanged -= sectorEditForm_OnValuesChanged;
							allowautosave = true;
						}

						if(oldtagsignature != GetSectorTagSignature(editsectors))
							General.Map.Renderer2D.UpdateExtraFloorFlag();

						UpdateEffectLabels(editsectors);

						UpdateOverlaySurfaces();
						General.Interface.RedrawDisplay();
					}
				}

				UpdateSelectionInfo();
			}

			editpressed = false;
			base.OnEditEnd();
		}

		private void sectorEditForm_OnValuesChanged(object sender, EventArgs e)
		{
			if(editsectors != null)
			{
				foreach(Sector sector in editsectors)
					if(sector != null && !sector.IsDisposed) sector.UpdateCache();
			}
			General.Interface.RedrawDisplay();
		}

		private static int GetSectorTagSignature(IEnumerable<Sector> sectors)
		{
			unchecked
			{
				int result = 17;
				foreach(Sector sector in sectors)
				{
					result = result * 31 + sector.Index;
					foreach(int tag in sector.Tags) result = result * 31 + tag;
					result = result * 31 + sector.Fields.GetValue("triggertag", 0);
				}
				return result;
			}
		}
		
		public override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if(panning) return;

			if(selectpressed && !editpressed && !selecting) 
			{
				Vector2D delta = mousedownpos - mousepos;
				if((Math.Abs(delta.x) > BuilderPlug.Me.MouseSelectionThreshold) ||
				   (Math.Abs(delta.y) > BuilderPlug.Me.MouseSelectionThreshold)) 
				{
					StartMultiSelection();
				}
			}
			else if(paintselectpressed && !editpressed && !selecting)
			{
				if (!addedlinedefstoblockmap)
				{
					blockmap.AddLinedefsSet(General.Map.Map.Linedefs);
					addedlinedefstoblockmap = true;
				}

				Linedef l = General.Map.Map.NearestLinedefRange(mousemappos, BuilderPlug.Me.HighlightRange / renderer.Scale);
				Sector s = null;

				if(l != null) 
				{
					double side = l.SideOfLine(mousemappos);
					if(side > 0) 
					{
						if(l.Back != null) s = l.Back.Sector;
					} 
					else 
					{
						if(l.Front != null) s = l.Front.Sector;
					}

					if(s != null) 
					{
						if(s != highlighted) 
						{
							highlighted = s;
							if(General.Interface.ShiftState ^ BuilderPlug.Me.AdditivePaintSelect)
								SelectSector(highlighted, true, true);
							else if(General.Interface.CtrlState)
								SelectSector(highlighted, false, true);
							else
								SelectSector(highlighted, !highlighted.Selected, true);

							UpdateOverlaySurfaces();
							General.Interface.RedrawDisplay();
						}
					} 
					else if(highlighted != null) 
					{
						Highlight(null);

						General.Interface.RedrawDisplay();
					}

					UpdateSelectionInfo();
				}
			} 
			else if(e.Button == MouseButtons.None)
			{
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
						else
						{
							if(highlighted != null) Highlight(null);
						}
					}
					else
					{
						if(l.Front != null)
						{
							if(l.Front.Sector != highlighted) Highlight(l.Front.Sector);
						}
						else
						{
							if(highlighted != null) Highlight(null);
						}
					}
				}
				else
				{
					if(highlighted != null) Highlight(null);
				}

				if(General.Map.UDMF && General.Settings.RenderComments && mouselastpos != mousepos && highlighted != null && !highlighted.IsDisposed && highlighted.Fields.ContainsKey("comment"))
				{
					string comment = highlighted.Fields.GetValue("comment", string.Empty);
					if(comment.Length > 2)
					{
						string type = comment.Substring(0, 3);
						int index = Array.IndexOf(CommentType.Types, type);
						if(index > 0) comment = comment.TrimStart(type.ToCharArray());
					}
					General.Interface.Display.ShowToolTip("Comment:", comment, (int)(mousepos.x + 32 * MainForm.DPIScaler.Width), (int)(mousepos.y + 8 * MainForm.DPIScaler.Height));
				}
			} 
		}

		public override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);

			Highlight(null);
		}

		protected override void OnPaintSelectBegin() 
		{
			if(highlighted != null) 
			{
				if(General.Interface.ShiftState ^ BuilderPlug.Me.AdditivePaintSelect)
					SelectSector(highlighted, true, true);
				else if(General.Interface.CtrlState)
					SelectSector(highlighted, false, true);
				else
					SelectSector(highlighted, !highlighted.Selected, true);

				UpdateOverlaySurfaces();
				General.Interface.RedrawDisplay();
			}

			base.OnPaintSelectBegin();
		}

		protected override void OnDragStart(MouseEventArgs e)
		{
			base.OnDragStart(e);

			if(editpressed || General.Actions.CheckActionActive(null, "classicedit"))
			{
				if((highlighted != null) && !highlighted.IsDisposed)
				{
					ICollection<Sector> dragsectors;
					ICollection<Thing> dragthings = null;

					if (!highlighted.Selected)
					{
						General.Map.Map.ClearSelectedSectors();
						dragsectors = new List<Sector> { highlighted };


						if (BuilderPlug.Me.SyncronizeThingEdit)
							dragthings = General.Map.Map.Things.Where(t => t.Sector == highlighted).ToList();

						UpdateOverlaySurfaces();
					}
					else
					{
						dragsectors = General.Map.Map.GetSelectedSectors(true);
					}

					if(!BuilderPlug.Me.DontMoveGeometryOutsideMapBoundary || CanDrag(dragsectors))
						General.Editing.ChangeMode(new DragSectorsMode(mousedownmappos, dragsectors, dragthings));
				}
			}
		}

		private bool CanDrag(ICollection<Sector> dragsectors) 
		{
			int unaffectedCount = 0;

			foreach(Sector s in dragsectors) 
			{
				foreach(Sidedef sd in s.Sidedefs) 
				{
					if(sd.Line.Start.Position.x < General.Map.Config.LeftBoundary || sd.Line.Start.Position.x > General.Map.Config.RightBoundary
						|| sd.Line.Start.Position.y > General.Map.Config.TopBoundary || sd.Line.Start.Position.y < General.Map.Config.BottomBoundary
						|| sd.Line.End.Position.x < General.Map.Config.LeftBoundary || sd.Line.End.Position.x > General.Map.Config.RightBoundary
						|| sd.Line.End.Position.y > General.Map.Config.TopBoundary || sd.Line.End.Position.y < General.Map.Config.BottomBoundary) 
					{
						unaffectedCount++;
						break;
					}
				}
			}

			if (unaffectedCount == dragsectors.Count)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Unable to drag selection: " + (dragsectors.Count == 1 ? "selected sector is" : "all of selected sectors are") + " outside of map boundary!");
				General.Interface.RedrawDisplay();
				return false;
			}

			if (unaffectedCount > 0)
			{
				General.Interface.DisplayStatus(StatusType.Warning, unaffectedCount + " of selected sectors " + (unaffectedCount == 1 ? "is" : "are") + " outside of map boundary!");
				return false;
			}

			return true;
		}

		protected override void OnEndMultiSelection()
		{
			bool selectionvolume = ((Math.Abs(base.selectionrect.Width) > 0.1f) && (Math.Abs(base.selectionrect.Height) > 0.1f));

			if(selectionvolume)
			{
				List<Line2D> selectionoutline = new List<Line2D>
				{
					new Line2D(selectionrect.Left, selectionrect.Top, selectionrect.Right, selectionrect.Top),
					new Line2D(selectionrect.Right, selectionrect.Top, selectionrect.Right, selectionrect.Bottom),
					new Line2D(selectionrect.Left, selectionrect.Bottom, selectionrect.Right, selectionrect.Bottom),
					new Line2D(selectionrect.Left, selectionrect.Bottom, selectionrect.Left, selectionrect.Top)
				};
				
				switch(marqueSelectionMode) 
				{
					case MarqueSelectionMode.SELECT:
						List<Sector> selectresult = GetOrderedSelection(base.selectstart, selectionoutline);

						foreach(Sector s in General.Map.Map.Sectors) SelectSector(s, false, false);
						
						foreach(Sector s in selectresult) SelectSector(s, true, false);
						break;

					case MarqueSelectionMode.ADD:
						List<Sector> addresult = GetOrderedSelection(selectstart, selectionoutline);

						foreach(Sector s in addresult) SelectSector(s, false, false);

						foreach(Sector s in addresult) SelectSector(s, true, false);
						break;

					case MarqueSelectionMode.SUBTRACT:
						foreach(Sector s in General.Map.Map.Sectors) 
						{
							if(!s.Selected) continue;
							if(IsInSelectionRect(s, selectionoutline))
								SelectSector(s, false, false);
						}
						break;

					default: 
						foreach(Sector s in General.Map.Map.Sectors) 
						{
							if(!s.Selected) continue;
							if(!IsInSelectionRect(s, selectionoutline))
								SelectSector(s, false, false);
						}
						break;
				}

				foreach(Sidedef sd in General.Map.Map.Sidedefs)
					sd.Line.Selected = sd.Sector.Selected || (sd.Other != null && sd.Other.Sector.Selected);

				if(marqueSelectionMode != MarqueSelectionMode.ADD) 
				{
					ICollection<Sector> orderedselection = General.Map.Map.GetSelectedSectors(false);
					foreach(Sector s in orderedselection)
					{
						TextLabel[] labelarray = labels[s];
						foreach(TextLabel l in labelarray) l.Text = "";
					}
				}

				UpdateSelectedLabels();
				UpdateSelectionInfo();
				UpdateOverlaySurfaces();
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
				SelectSector(highlighted, true, false);

				bool result = base.OnCopyBegin();
				SelectSector(highlighted, false, false);
				return result;
			}

			return base.OnCopyBegin();
		}

		public override bool OnUndoBegin()
		{
			General.Map.Map.ClearAllSelected();

			return base.OnUndoBegin();
		}

		public override void OnUndoEnd()
		{
			CreateBlockmap();

			if (BuilderPlug.Me.SelectChangedafterUndoRedo)
			{
				General.Map.Map.SelectMarkedGeometry(true, true);
				General.Map.Map.ConvertSelection(SelectionType.Sectors);
			}

			determinedsectorthings = new ConcurrentDictionary<Thing, bool>();

			if (highlighted != null && !highlighted.IsDisposed)
				highlightasso.Set(highlighted);

			SetupLabels();
			UpdateEffectLabels();
			UpdateOverlaySurfaces();
			base.OnUndoEnd();
		}
		
		public override bool OnRedoBegin()
		{
			General.Map.Map.ClearAllSelected();

			return base.OnRedoBegin();
		}

		public override void OnRedoEnd()
		{
			CreateBlockmap();

			if (BuilderPlug.Me.SelectChangedafterUndoRedo)
			{
				General.Map.Map.SelectMarkedGeometry(true, true);
				General.Map.Map.ConvertSelection(SelectionType.Sectors);
			}

			determinedsectorthings = new ConcurrentDictionary<Thing, bool>();

			if (highlighted != null && !highlighted.IsDisposed)
				highlightasso.Set(highlighted);

			SetupLabels();
			UpdateEffectLabels();
			UpdateOverlaySurfaces();
			base.OnRedoEnd();
		}

		public override void OnScriptRunEnd()
		{
			base.OnScriptRunEnd();

			CreateBlockmap();

			SetupLabels();
			UpdateEffectLabels();
			UpdateSelectedLabels();
			UpdateOverlay();
			UpdateOverlaySurfaces();

			General.Interface.RedrawDisplay();
		}

		


		public override void OnMapElementsChanged()
		{
			if(highlighted != null && highlighted.IsDisposed) highlighted = null;
			base.OnMapElementsChanged();
		}

		public override void OnViewSelectionNumbersChanged(bool enabled)
		{
			UpdateSelectedLabels();
		}

		protected override void ToggleHighlight()
		{
			PixelColor c = (General.Settings.UseHighlight ? General.Colors.Selection : General.Colors.Highlight);
			foreach(TextLabel[] labelarray in labels.Values)
				foreach(TextLabel l in labelarray) l.Color = c;

			if((highlighted != null) && !highlighted.IsDisposed)
			{
				TextLabel[] labelarray = labels[highlighted];
				c = (General.Settings.UseHighlight ? General.Colors.Highlight : General.Colors.Selection);
				foreach(TextLabel l in labelarray) l.Color = c;
			}
			
			base.ToggleHighlight();
		}

		public override bool OnAutoSaveBegin()
		{
			return allowautosave;
		}

		private void RenderComment(Sector s)
		{
			if(s.Selected || !s.Fields.ContainsKey("comment")) return;

			int iconindex = 0;
			string comment = s.Fields.GetValue("comment", string.Empty);
			if(comment.Length > 2)
			{
				string type = comment.Substring(0, 3);
				int index = Array.IndexOf(CommentType.Types, type);
				if(index != -1) iconindex = index;
			}

			if(s.Labels.Count > 0)
				foreach(LabelPositionInfo info in s.Labels) RenderComment(s, info.position, iconindex);
			else
				RenderComment(s, new Vector2D(s.BBox.Left + s.BBox.Width / 2, s.BBox.Top + s.BBox.Height / 2), iconindex);
		}

		private void RenderComment(Sector s, Vector2D center, int iconindex)
		{
			RectangleF rect = new RectangleF((float)(center.x - 8 / renderer.Scale), (float)(center.y + 8 / renderer.Scale), 16 / renderer.Scale, -16 / renderer.Scale);
			PixelColor c = (s == highlighted ? General.Colors.Highlight : PixelColor.FromColor(Color.White));
			renderer.RenderRectangleFilled(rect, c, true, General.Map.Data.CommentTextures[iconindex]);
		}
		
		#endregion

		#region ================== Actions

		[BeginAction("classiccopyproperties")]
		public void CopyProperties()
		{
			ICollection<Sector> sel = null;
			if(General.Map.Map.SelectedSectorsCount > 0) sel = General.Map.Map.GetSelectedSectors(true);
			else if(highlighted != null) sel = new List<Sector> { highlighted };
			
			if(sel != null)
			{
				BuilderPlug.Me.CopiedSectorProps = new SectorProperties(General.GetByIndex(sel, 0));
				General.Interface.DisplayStatus(StatusType.Action, "Copied sector properties.");
			}
			else
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action requires highlight or selection!");
			}
		}

		[BeginAction("classicpasteproperties")]
		public void PasteProperties()
		{
			if(BuilderPlug.Me.CopiedSectorProps != null)
			{
				ICollection<Sector> sel = null;
				if(General.Map.Map.SelectedSectorsCount > 0) sel = General.Map.Map.GetSelectedSectors(true);
				else if(highlighted != null) sel = new List<Sector> { highlighted };
				
				if(sel != null)
				{
					string rest = (sel.Count == 1 ? "a single sector" : sel.Count + " sectors");
					General.Map.UndoRedo.CreateUndo("Paste properties to " + rest);
					BuilderPlug.Me.CopiedSectorProps.Apply(sel, false);
					foreach(Sector s in sel)
					{
						s.UpdateCeilingSurface();
						s.UpdateFloorSurface();
					}
					General.Interface.DisplayStatus(StatusType.Action, "Pasted properties to " + rest + ".");
					
					General.Map.IsChanged = true;
					General.Interface.RefreshInfo();
					General.Map.Renderer2D.UpdateExtraFloorFlag();
					UpdateEffectLabels();
					General.Interface.RedrawDisplay();
				}
				else
				{
					General.Interface.DisplayStatus(StatusType.Warning, "This action requires highlight or selection!");
				}
			}
			else
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Copy sector properties first!");
			}
		}

		[BeginAction("classicpastepropertieswithoptions")]
		public void PastePropertiesWithOptions()
		{
			if(BuilderPlug.Me.CopiedSectorProps != null)
			{
				ICollection<Sector> sel = null;
				if(General.Map.Map.SelectedSectorsCount > 0) sel = General.Map.Map.GetSelectedSectors(true);
				else if(highlighted != null) sel = new List<Sector> { highlighted };

				if(sel != null)
				{
					PastePropertiesOptionsForm form = new PastePropertiesOptionsForm();
					if(form.Setup(MapElementType.SECTOR) && form.ShowDialog(General.Interface) == DialogResult.OK)
					{
						string rest = (sel.Count == 1 ? "a single sector" : sel.Count + " sectors");
						General.Map.UndoRedo.CreateUndo("Paste properties with options to " + rest);
						BuilderPlug.Me.CopiedSectorProps.Apply(sel, true);
						foreach(Sector s in sel)
						{
							s.UpdateCeilingSurface();
							s.UpdateFloorSurface();
						}
						General.Interface.DisplayStatus(StatusType.Action, "Pasted properties with options to " + rest + ".");

						General.Map.IsChanged = true;
						General.Interface.RefreshInfo();
						General.Map.Renderer2D.UpdateExtraFloorFlag();
						UpdateEffectLabels();
						General.Interface.RedrawDisplay();
					}
				}
				else
				{
					General.Interface.DisplayStatus(StatusType.Warning, "This action requires highlight or selection!");
				}
			}
			else
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Copy sector properties first!");
			}
		}

		[BeginAction("insertitem", BaseAction = true)]
		public void InsertVertexAction()
		{
			DrawGeometryMode drawmode = new DrawGeometryMode();
			if(mouseinside)
			{
				bool snaptogrid = General.Interface.ShiftState ^ General.Interface.SnapToGrid;
				bool snaptonearest = General.Interface.CtrlState ^ General.Interface.AutoMerge;
				DrawnVertex v = DrawGeometryMode.GetCurrentPosition(mousemappos, snaptonearest, snaptogrid, false, false, renderer, new List<DrawnVertex>());
				drawmode.DrawPointAt(v);
			}
			General.Editing.ChangeMode(drawmode);
		}

		[BeginAction("makedoor")]
		public void MakeDoor()
		{
			ICollection<Sector> orderedselection = General.Map.Map.GetSelectedSectors(true);
			
			if(orderedselection.Count == 0 && highlighted != null)
			{
				orderedselection.Add(highlighted);
			}
			
			if(orderedselection.Count > 0)
			{
				string doortex = BuilderPlug.Me.MakeDoor.DoorTexture;
				string tracktex = BuilderPlug.Me.MakeDoor.TrackTexture;
				string ceiltex = BuilderPlug.Me.MakeDoor.CeilingTexture;
				string floortex = null;
				bool resetoffsets = BuilderPlug.Me.MakeDoor.ResetOffsets;
				bool applyactionspecials = BuilderPlug.Me.MakeDoor.ApplyActionSpecials;
				bool applytag = BuilderPlug.Me.MakeDoor.ApplyTag;

				foreach (Sector s in orderedselection)
				{
					if(floortex == null) floortex = s.FloorTexture; else if(floortex != s.FloorTexture) floortex = "";
				}
				
				MakeDoorForm form = new MakeDoorForm();
				if(form.Show(General.Interface, doortex, tracktex, ceiltex, floortex, resetoffsets, applyactionspecials, applytag) == DialogResult.OK)
				{
					doortex = form.DoorTexture;
					tracktex = form.TrackTexture;
					ceiltex = form.CeilingTexture;
					floortex = form.FloorTexture;
					resetoffsets = form.ResetOffsets;
					applyactionspecials = form.ApplyActionSpecials;
					applytag = form.ApplyTag;

					BuilderPlug.Me.MakeDoor = new BuilderPlug.MakeDoorSettings(doortex, tracktex, ceiltex, resetoffsets, applyactionspecials, applytag);
					
					General.Map.UndoRedo.CreateUndo("Make door (" + doortex + ")");
					General.Interface.DisplayStatus(StatusType.Action, "Created a " + doortex + " door.");
					
					foreach(Sector s in orderedselection)
					{
						s.CeilHeight = s.FloorHeight;

						int tag = General.Map.Map.GetNewTag();

						foreach(Sidedef sd in s.Sidedefs)
						{
							if(sd.Other == null)
							{
								sd.SetTextureHigh("-");
								if(!string.IsNullOrEmpty(tracktex)) sd.SetTextureMid(tracktex);
								sd.SetTextureLow("-");

								sd.Line.SetFlag(General.Map.Config.UpperUnpeggedFlag, false);
								sd.Line.SetFlag(General.Map.Config.LowerUnpeggedFlag, true);
							}
							else
							{
								if(!string.IsNullOrEmpty(floortex)) s.SetFloorTexture(floortex);
								if(!string.IsNullOrEmpty(ceiltex)) s.SetCeilTexture(ceiltex);
								if(!string.IsNullOrEmpty(doortex)) sd.Other.SetTextureHigh(doortex);

								sd.Line.SetFlag(General.Map.Config.UpperUnpeggedFlag, false);
								sd.Line.SetFlag(General.Map.Config.LowerUnpeggedFlag, false);

								if (applyactionspecials)
								{
									sd.Line.Action = General.Map.Config.MakeDoorAction;

									sd.Line.Activate = General.Map.Config.MakeDoorActivate;

									foreach (var flagpair in General.Map.Config.MakeDoorFlags)
										sd.Line.SetFlag(flagpair.Key, flagpair.Value);
								}

								if (applytag)
								{
									s.Tag = tag;
								}

								for(int i = 0; i < General.Map.Config.MakeDoorArgs.Length; i++)
								{
									if(General.Map.Config.MakeDoorArgs[i] == -1)
									{
										sd.Line.Args[i] = tag;
										s.Tag = tag;
									}
									else
									{
										sd.Line.Args[i] = General.Map.Config.MakeDoorArgs[i];
									}
								}

								if(sd.IsFront)
								{
									sd.Line.FlipVertices();
									sd.Line.FlipSidedefs();
								}
							}

							if(resetoffsets)
							{
								sd.OffsetX = 0;
								sd.OffsetY = 0;

								if(sd.Other != null)
								{
									sd.Other.OffsetX = 0;
									sd.Other.OffsetY = 0;
								}
							}
						}
					}
					
					if(orderedselection.Count == 1) ClearSelection();

					General.Map.Data.UpdateUsedTextures();
				}
				
				form.Dispose();
				General.Interface.RedrawDisplay();
			}
			else
			{
				General.ToastManager.ShowToast("makedoor", ToastType.WARNING, "Couldn't create door", "You need to highlight or select at least one sector to create a door.");
			}
		}
		
		[BeginAction("deleteitem", BaseAction = true)]
		public void DeleteItem()
		{
			List<Thing> selectedthings = (BuilderPlug.Me.SyncronizeThingEdit ? new List<Thing>(General.Map.Map.GetSelectedThings(true)) : new List<Thing>());
			
			List<Sector> selectedsectors = new List<Sector>(General.Map.Map.GetSelectedSectors(true));
			if((selectedsectors.Count == 0) && (highlighted != null) && !highlighted.IsDisposed)
			{
				selectedsectors.Add(highlighted);

				if(BuilderPlug.Me.SyncronizeThingEdit)
				{
					foreach(Thing t in General.Map.Map.Things)
					{
						if(t.Sector == null) t.DetermineSector();
						if(t.Sector == highlighted) selectedthings.Add(t);
					}
				}
			}
			if(selectedsectors.Count == 0 && selectedthings.Count == 0) return;

			List<string> info = new List<string>();

			if(selectedsectors.Count > 1)
				info.Add(selectedsectors.Count + " sectors");
			else
				info.Add("a sector");

			if(selectedthings.Count > 1)
				info.Add(selectedthings.Count + " things");
			else if(selectedthings.Count == 1)
				info.Add("a thing");

			string rest = string.Join(" and ", info.ToArray());
			General.Map.UndoRedo.CreateUndo("Delete " + rest);
			General.Interface.DisplayStatus(StatusType.Action, "Deleted " + rest + ".");

			if(selectedthings.Count > 0)
			{
				DeleteThings(selectedthings);
				General.Map.ThingsFilter.Update();
			}

			if(selectedsectors.Count > 0)
			{
				General.Map.Map.BeginAddRemove();

				foreach(Sector s in selectedsectors)
				{
					List<Linedef> lines = new List<Linedef>(s.Sidedefs.Count);
					foreach(Sidedef side in s.Sidedefs) lines.Add(side.Line);
					
					s.Dispose();

					for(int i = lines.Count - 1; i >= 0; i--)
					{
						if((lines[i].Front == null) && (lines[i].Back == null))
						{
							lines[i].Dispose();
						}
						else
						{
							if((lines[i].Front == null) && (lines[i].Back != null))
							{
								lines[i].FlipVertices();
								lines[i].FlipSidedefs();
							}

							if(lines[i].Front.MiddleRequired() && lines[i].Front.LongMiddleTexture == MapSet.EmptyLongName) 
							{
								if(lines[i].Front.LongHighTexture != MapSet.EmptyLongName) 
								{
									lines[i].Front.SetTextureMid(lines[i].Front.HighTexture);
								} 
								else if(lines[i].Front.LongLowTexture != MapSet.EmptyLongName) 
								{
									lines[i].Front.SetTextureMid(lines[i].Front.LowTexture);
								}
							}

							lines[i].Front.RemoveUnneededTextures(false);
							
							lines[i].ApplySidedFlags();
						}
					}
				}

				General.Map.Map.EndAddRemove();

				CreateBlockmap();

				determinedsectorthings = new ConcurrentDictionary<Thing, bool>();
			}

			if(selectedthings.Count > 0 || selectedsectors.Count > 0)
			{
				General.Map.IsChanged = true;
				General.Map.Map.Update();
				UpdateOverlaySurfaces();
				
				SetupLabels();
				UpdateSelectedLabels();
				
				UpdateSelectionInfo();
				General.Map.Renderer2D.UpdateExtraFloorFlag();
				General.Interface.RedrawDisplay();
			}
		}

		[BeginAction("dissolveitem", BaseAction = true)]
		public void DissolveItem() 
		{
			DeleteItem();
		}
		
		[BeginAction("joinsectors")]
		public void JoinSectors()
		{
			ICollection<Sector> selected = General.Map.Map.GetSelectedSectors(true);
			if(selected.Count > 1)
			{
				General.Map.UndoRedo.CreateUndo("Join " + selected.Count + " sectors");
				General.Interface.DisplayStatus(StatusType.Action, "Joined " + selected.Count + " sectors.");

				List<Thing> affectedthings = new List<Thing>();
				foreach(Thing t in General.Map.Map.Things)
					if(t.Sector != null && selected.Contains(t.Sector)) affectedthings.Add(t);
					
				JoinMergeSectors(false);

				foreach(Thing t in affectedthings) t.DetermineSector();

				General.Map.IsChanged = true;

				General.Interface.DisplayStatus(StatusType.Selection, string.Empty);

				CreateBlockmap();

				determinedsectorthings = new ConcurrentDictionary<Thing, bool>();

				UpdateOverlaySurfaces();
				UpdateEffectLabels();
				General.Map.Renderer2D.UpdateExtraFloorFlag();

				General.Interface.RedrawDisplay();
			}
		}

		[BeginAction("mergesectors")]
		public void MergeSectors()
		{
			ICollection<Sector> selected = General.Map.Map.GetSelectedSectors(true);
			if(selected.Count > 1)
			{
				General.Map.UndoRedo.CreateUndo("Merge " + selected.Count + " sectors");
				General.Interface.DisplayStatus(StatusType.Action, "Merged " + selected.Count + " sectors.");

				List<Thing> affectedthings = new List<Thing>();
				foreach(Thing t in General.Map.Map.Things)
					if(t.Sector != null && selected.Contains(t.Sector)) affectedthings.Add(t);

				JoinMergeSectors(true);

				foreach(Thing t in affectedthings) t.DetermineSector();

				General.Map.IsChanged = true;

				General.Interface.DisplayStatus(StatusType.Selection, string.Empty);

				if (highlighted != null && !highlighted.IsDisposed)
					highlightasso.Set(highlighted);

				CreateBlockmap();

				determinedsectorthings = new ConcurrentDictionary<Thing, bool>();

				UpdateOverlaySurfaces();
				UpdateEffectLabels();
				General.Map.Renderer2D.UpdateExtraFloorFlag();

				General.Interface.RedrawDisplay();
			}
		}

		[BeginAction("gradientbrightness")]
		public void MakeGradientBrightness()
		{
			ICollection<Sector> orderedselection = General.Map.Map.GetSelectedSectors(true);
			if(orderedselection.Count > 2) 
			{
				General.Interface.DisplayStatus(StatusType.Action, "Created gradient brightness over selected sectors.");
				General.Map.UndoRedo.CreateUndo("Gradient brightness");

				Sector start = General.GetByIndex(orderedselection, 0);
				Sector end = General.GetByIndex(orderedselection, orderedselection.Count - 1);

				string mode = (string)BuilderPlug.Me.MenusForm.GradientModeMenu.SelectedItem;
				InterpolationTools.Mode interpolationmode = (InterpolationTools.Mode) BuilderPlug.Me.MenusForm.GradientInterpolationMenu.SelectedIndex;
				if(General.Map.UDMF && mode != MenusForm.BrightnessGradientModes.Sectors) 
				{
					if(mode == MenusForm.BrightnessGradientModes.Ceilings || mode == MenusForm.BrightnessGradientModes.Floors) 
					{
						string lightKey;
						string lightAbsKey;
						int startbrightness, endbrightness;

						if(mode == MenusForm.BrightnessGradientModes.Ceilings) 
						{
							lightKey = "lightceiling";
							lightAbsKey = "lightceilingabsolute";
						}
						else
						{
							lightKey = "lightfloor";
							lightAbsKey = "lightfloorabsolute";
						}

						if(start.Fields.GetValue(lightAbsKey, false))
							startbrightness = start.Fields.GetValue(lightKey, 0);
						else
							startbrightness = Math.Min(255, Math.Max(0, start.Brightness + start.Fields.GetValue(lightKey, 0)));

						if(end.Fields.GetValue(lightAbsKey, false))
							endbrightness = end.Fields.GetValue(lightKey, 0);
						else
							endbrightness = Math.Min(255, Math.Max(0, end.Brightness + end.Fields.GetValue(lightKey, 0)));

						int index = 0;
						foreach(Sector s in orderedselection) 
						{
							s.Fields.BeforeFieldsChange();
							double u = index / (double)(orderedselection.Count - 1);
							double b = Math.Round(InterpolationTools.Interpolate(startbrightness, endbrightness, u, interpolationmode));

							if(s.Fields.GetValue(lightAbsKey, false)) 
							{
								if(s.Fields.ContainsKey(lightKey))
									s.Fields[lightKey].Value = (int) b;
								else
									s.Fields.Add(lightKey, new UniValue(UniversalType.Integer, (int) b));
							}
							else 
							{
								UniFields.SetInteger(s.Fields, lightKey, (int) b - s.Brightness, 0);
							}

							s.UpdateNeeded = true;
							index++;
						}
					} 
					else if(mode == MenusForm.BrightnessGradientModes.Fade) 
					{
						ApplyColorGradient(orderedselection, start, end, interpolationmode, "fadecolor", 0);
					} 
					else if(mode == MenusForm.BrightnessGradientModes.Light) 
					{
						ApplyColorGradient(orderedselection, start, end, interpolationmode, "lightcolor", 0xFFFFFF);
					} 
					else if(mode == MenusForm.BrightnessGradientModes.LightAndFade) 
					{
						ApplyColorGradient(orderedselection, start, end, interpolationmode, "fadecolor", 0);
						ApplyColorGradient(orderedselection, start, end, interpolationmode, "lightcolor", 0xFFFFFF);
					}
				}
				else 
				{
					int index = 0;
					foreach(Sector s in orderedselection) 
					{
						double u = index / (double)(orderedselection.Count - 1);
						s.Brightness = (int)Math.Round(InterpolationTools.Interpolate(start.Brightness, end.Brightness, u, interpolationmode));
						index++;
					}
				}

				General.Map.Map.Update();
				General.Interface.RedrawDisplay();
				General.Interface.RefreshInfo();
				General.Map.IsChanged = true;
			} 
			else 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Select at least 3 sectors first!");
			}
		}

		private static void ApplyColorGradient(ICollection<Sector> orderedselection, Sector start, Sector end, InterpolationTools.Mode interpolationmode, string key, int defaultvalue) 
		{
			if(!start.Fields.ContainsKey(key) && !end.Fields.ContainsKey(key)) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "First or last selected sector must have the \"" + key + "\" property!");
			} 
			else 
			{
				PixelColor startcolor, endcolor;
				if(key == "fadecolor")
				{
					startcolor = Tools.GetSectorFadeColor(start);
					endcolor = Tools.GetSectorFadeColor(end);
				}
				else
				{
					startcolor = PixelColor.FromInt(start.Fields.GetValue(key, defaultvalue));
					endcolor = PixelColor.FromInt(end.Fields.GetValue(key, defaultvalue));
				}

				int index = 0;
				foreach(Sector s in orderedselection) 
				{
					if(index > 0 && index < orderedselection.Count - 1)
					{
						s.Fields.BeforeFieldsChange();
						float u = index / (orderedselection.Count - 1.0f);
						int c = InterpolationTools.InterpolateColor(startcolor, endcolor, u, interpolationmode).WithAlpha(0).ToInt();

						UniFields.SetInteger(s.Fields, key, c, defaultvalue);
						s.UpdateNeeded = true;
					}
					index++;
				}
			}
		}

		[BeginAction("gradientfloors")]
		public void MakeGradientFloors()
		{
			ICollection<Sector> orderedselection = General.Map.Map.GetSelectedSectors(true);
			if(orderedselection.Count > 2) 
			{
				General.Interface.DisplayStatus(StatusType.Action, "Created gradient floor heights over selected sectors.");
				General.Map.UndoRedo.CreateUndo("Gradient floor heights");

				int startlevel = General.GetByIndex(orderedselection, 0).FloorHeight;
				int endlevel = General.GetByIndex(orderedselection, orderedselection.Count - 1).FloorHeight;
				InterpolationTools.Mode interpolationmode = (InterpolationTools.Mode)BuilderPlug.Me.MenusForm.GradientInterpolationMenu.SelectedIndex;

				int index = 0;
				foreach(Sector s in orderedselection) 
				{
					float u = index / (float)(orderedselection.Count - 1);
					s.FloorHeight = (int)Math.Round(InterpolationTools.Interpolate(startlevel, endlevel, u, interpolationmode));
					index++;
				}

				General.Interface.RefreshInfo();
				General.Map.IsChanged = true;
			} 
			else 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Select at least 3 sectors first!");
			}
		}

		[BeginAction("gradientceilings")]
		public void MakeGradientCeilings()
		{
			ICollection<Sector> orderedselection = General.Map.Map.GetSelectedSectors(true);
			if(orderedselection.Count > 2) 
			{
				General.Interface.DisplayStatus(StatusType.Action, "Created gradient ceiling heights over selected sectors.");
				General.Map.UndoRedo.CreateUndo("Gradient ceiling heights");

				int startlevel = General.GetByIndex(orderedselection, 0).CeilHeight;
				int endlevel = General.GetByIndex(orderedselection, orderedselection.Count - 1).CeilHeight;
				InterpolationTools.Mode interpolationmode = (InterpolationTools.Mode)BuilderPlug.Me.MenusForm.GradientInterpolationMenu.SelectedIndex;

				int index = 0;
				foreach(Sector s in orderedselection) 
				{
					float u = (float)index / (orderedselection.Count - 1);
					s.CeilHeight = (int)Math.Round(InterpolationTools.Interpolate(startlevel, endlevel, u, interpolationmode));
					index++;
				}

				General.Interface.RefreshInfo();
				General.Map.IsChanged = true;
			} 
			else 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Select at least 3 sectors first!");
			}
		}

		[BeginAction("lowerfloor8")]
		public void LowerFloors8() 
		{
			ICollection<Sector> selected = General.Map.Map.GetSelectedSectors(true);
			if(selected.Count == 0 && highlighted != null && !highlighted.IsDisposed)
				selected.Add(highlighted);

			if(selected.Count == 0) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action requires a selection!");
				return;
			}

			General.Interface.DisplayStatus(StatusType.Action, "Lowered floor heights by 8mp.");
			General.Map.UndoRedo.CreateUndo("Floor heights change", this, UndoGroup.FloorHeightChange, CreateSelectionCRC(selected));

			foreach(Sector s in selected) s.FloorHeight -= 8;

			General.Interface.RefreshInfo();
			General.Map.IsChanged = true;
		}

		[BeginAction("raisefloor8")]
		public void RaiseFloors8() 
		{
			ICollection<Sector> selected = General.Map.Map.GetSelectedSectors(true);
			if(selected.Count == 0 && highlighted != null && !highlighted.IsDisposed)
				selected.Add(highlighted);

			if(selected.Count == 0) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action requires a selection!");
				return;
			}

			General.Interface.DisplayStatus(StatusType.Action, "Raised floor heights by 8mp.");
			General.Map.UndoRedo.CreateUndo("Floor heights change", this, UndoGroup.FloorHeightChange, CreateSelectionCRC(selected));

			foreach(Sector s in selected) s.FloorHeight += 8;

			General.Interface.RefreshInfo();
			General.Map.IsChanged = true;
		}

		[BeginAction("lowerceiling8")]
		public void LowerCeilings8() 
		{
			ICollection<Sector> selected = General.Map.Map.GetSelectedSectors(true);
			if((selected.Count == 0) && (highlighted != null) && !highlighted.IsDisposed)
				selected.Add(highlighted);

			if(selected.Count == 0) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action requires a selection!");
				return;
			}

			General.Interface.DisplayStatus(StatusType.Action, "Lowered ceiling heights by 8mp.");
			General.Map.UndoRedo.CreateUndo("Ceiling heights change", this, UndoGroup.CeilingHeightChange, CreateSelectionCRC(selected));

			foreach(Sector s in selected) s.CeilHeight -= 8;

			General.Interface.RefreshInfo();
			General.Map.IsChanged = true;
		}

		[BeginAction("raiseceiling8")]
		public void RaiseCeilings8() 
		{
			ICollection<Sector> selected = General.Map.Map.GetSelectedSectors(true);
			if(selected.Count == 0 && highlighted != null && !highlighted.IsDisposed)
				selected.Add(highlighted);

			if(selected.Count == 0) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action requires a selection!");
				return;
			}

			General.Interface.DisplayStatus(StatusType.Action, "Raised ceiling heights by 8mp.");
			General.Map.UndoRedo.CreateUndo("Ceiling heights change", this, UndoGroup.CeilingHeightChange, CreateSelectionCRC(selected));

			foreach(Sector s in selected) s.CeilHeight += 8;

			General.Interface.RefreshInfo();
			General.Map.IsChanged = true;
		}

		[BeginAction("raisebrightness8")]
		public void RaiseBrightness8() 
		{
			ICollection<Sector> selected = General.Map.Map.GetSelectedSectors(true);
			if((selected.Count == 0) && (highlighted != null) && !highlighted.IsDisposed) 
				selected.Add(highlighted);

			if(selected.Count == 0) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action requires a selection!");
				return;
			}

			Sector first = General.GetByIndex(selected, 0);
			int diff = General.Map.Config.BrightnessLevels.GetNextHigher(first.Brightness) - first.Brightness;
			General.Interface.DisplayStatus(StatusType.Action, "Raised sector brightness by " + diff + ".");
			General.Map.UndoRedo.CreateUndo("Sector brightness change", this, UndoGroup.SectorBrightnessChange, CreateSelectionCRC(selected));

			foreach(Sector s in selected) 
			{
				s.Brightness = General.Map.Config.BrightnessLevels.GetNextHigher(s.Brightness);
				s.UpdateNeeded = true;
				s.UpdateCache();
			}

			General.Interface.RefreshInfo();
			General.Map.IsChanged = true;

			General.Interface.RedrawDisplay();
		}

		[BeginAction("lowerbrightness8")]
		public void LowerBrightness8() 
		{
			ICollection<Sector> selected = General.Map.Map.GetSelectedSectors(true);
			if(selected.Count == 0 && highlighted != null && !highlighted.IsDisposed)
				selected.Add(highlighted);

			if(selected.Count == 0) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action requires a selection!");
				return;
			}

			Sector first = General.GetByIndex(selected, 0);
			int diff = first.Brightness - General.Map.Config.BrightnessLevels.GetNextLower(first.Brightness);
			General.Interface.DisplayStatus(StatusType.Action, "Lowered sector brightness by " + diff + ".");
			General.Map.UndoRedo.CreateUndo("Sector brightness change", this, UndoGroup.SectorBrightnessChange, CreateSelectionCRC(selected));

			foreach(Sector s in selected) 
			{
				s.Brightness = General.Map.Config.BrightnessLevels.GetNextLower(s.Brightness);
				s.UpdateNeeded = true;
				s.UpdateCache();
			}

			General.Interface.RefreshInfo();
			General.Map.IsChanged = true;

			General.Interface.RedrawDisplay();
		}

		[BeginAction("clearselection", BaseAction = true)]
		public void ClearSelection()
		{
			General.Map.Map.ClearAllSelected();

			General.Interface.DisplayStatus(StatusType.Selection, string.Empty); 

			foreach(TextLabel[] labelarray in labels.Values)
				foreach(TextLabel l in labelarray) l.Text = "";
			UpdateOverlaySurfaces();
			UpdateEffectLabels();
			
			General.Interface.RedrawDisplay();
		}

		[BeginAction("placethings")]
		public void PlaceThings() 
		{
			ICollection<Sector> sectors = General.Map.Map.GetSelectedSectors(true);
			List<Vector2D> positions = new List<Vector2D>();
			
			if(sectors.Count == 0) 
			{
				if(highlighted != null && !highlighted.IsDisposed) 
				{
					sectors.Add(highlighted);
				} 
				else 
				{
					General.Interface.DisplayStatus(StatusType.Warning, "This action requires selection of some description!");
					return;
				}
			}

			foreach(Sector s in sectors) 
			{
				Vector2D pos = (s.Labels.Count > 0 ? s.Labels[0].position : new Vector2D(s.BBox.X + s.BBox.Width / 2, s.BBox.Y + s.BBox.Height / 2));
				if(!positions.Contains(pos)) positions.Add(pos);
			}

			if(positions.Count < 1) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Unable to get vertex positions from selection!");
				return;
			}

			PlaceThingsAtPositions(positions);
		}

		[BeginAction("rotateclockwise")]
		public void RotateCW() 
		{
			RotateTextures(5);
		}

		[BeginAction("rotatecounterclockwise")]
		public void RotateCCW() 
		{
			RotateTextures(-5);
		}

		private void RotateTextures(float increment) 
		{
			if(!General.Map.UDMF) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action works only in UDMF map format!");
				return;
			}

			ICollection<Sector> sectors = General.Map.Map.GetSelectedSectors(true);

			if(sectors.Count == 0 && highlighted != null && !highlighted.IsDisposed)
				sectors.Add(highlighted);

			if(sectors.Count == 0) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action requires a selection!");
				return;
			}

			string targets;
			string target;
			switch(General.Map.Renderer2D.ViewMode) 
			{
				case ViewMode.FloorTextures:
					target = " a floor";
					targets = " floors";
					break;

				case ViewMode.CeilingTextures:
					target = " a ceiling";
					targets = " ceilings";
					break;

				default:
					target = " a floor and a ceiling";
					targets = " floors and ceilings";
					break;
			}

			if(sectors.Count > 1) 
			{
				General.Map.UndoRedo.CreateUndo("Rotate " + sectors.Count + targets, this, UndoGroup.TextureRotationChange, CreateSelectionCRC(sectors));
				General.Interface.DisplayStatus(StatusType.Action, "Rotated " + sectors.Count + targets + ".");
			} 
			else 
			{
				General.Map.UndoRedo.CreateUndo("Rotate" + target, this, UndoGroup.TextureRotationChange, CreateSelectionCRC(sectors));
				General.Interface.DisplayStatus(StatusType.Action, "Rotated" + target + ".");
			}

			foreach(Sector s in sectors) 
			{
				s.Fields.BeforeFieldsChange();

				if(General.Map.Renderer2D.ViewMode != ViewMode.CeilingTextures)
				{
					UniFields.SetFloat(s.Fields, "rotationfloor", General.ClampAngle(UniFields.GetFloat(s.Fields, "rotationfloor") + increment));
					s.UpdateNeeded = true;
				}

				if(General.Map.Renderer2D.ViewMode != ViewMode.FloorTextures) 
				{
					UniFields.SetFloat(s.Fields, "rotationceiling", General.ClampAngle(UniFields.GetFloat(s.Fields, "rotationceiling") + increment));
					s.UpdateNeeded = true;
				}
			}

			General.Map.Map.Update();
			General.Interface.RedrawDisplay();
			General.Interface.RefreshInfo();
		}

		[BeginAction("selectsimilar")]
		public void SelectSimilar() 
		{
			ICollection<Sector> selection = General.Map.Map.GetSelectedSectors(true);

			if(selection.Count == 0) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action requires a selection!");
				return;
			}

			var form = new SelectSimilarElementOptionsPanel();
			if(form.Setup(this)) form.ShowDialog(General.Interface);
		}
		
		[BeginAction("fliplinedefs")]
		public void FlipLinedefs() 
		{
			ICollection<Sector> selected = General.Map.Map.GetSelectedSectors(true);

			if(selected.Count == 0 && highlighted != null && !highlighted.IsDisposed)
				selected.Add(highlighted);

			if(selected.Count == 0)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action requires a selection!");
				return;
			}

			if(selected.Count > 1)
			{
				General.Map.UndoRedo.CreateUndo("Flip linedefs of " + selected.Count + " sectors");
				General.Interface.DisplayStatus(StatusType.Action, "Flipped linedefs of " + selected.Count + "sectors.");
			}
			else
			{
				General.Map.UndoRedo.CreateUndo("Flip sector linedefs");
				General.Interface.DisplayStatus(StatusType.Action, "Flipped sector linedefs.");
			}

			HashSet<Linedef> selectedlines = new HashSet<Linedef>();
			foreach(Sector s in selected)
			{
				foreach(Sidedef side in s.Sidedefs)
				{
					if(!selectedlines.Contains(side.Line) && (side.Line.Back != null || side.Line.Front == null))
						selectedlines.Add(side.Line);
				}
			}

			foreach(Linedef l in selectedlines)
			{
				l.FlipVertices();
				l.FlipSidedefs();
			}

			General.Map.Map.Update();
			General.Map.IsChanged = true;
			General.Interface.RefreshInfo();
			General.Interface.RedrawDisplay();
		}
		
		[BeginAction("alignlinedefs")]
		public void AlignLinedefs() 
		{
			ICollection<Sector> selection = General.Map.Map.GetSelectedSectors(true);

			if(selection.Count == 0 && highlighted != null && !highlighted.IsDisposed)
				selection.Add(highlighted);

			if(selection.Count == 0) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action requires a selection!");
				return;
			}

			if(selection.Count > 1) 
			{
				General.Map.UndoRedo.CreateUndo("Align linedefs of " + selection.Count + " sectors");
				General.Interface.DisplayStatus(StatusType.Action, "Aligned linedefs of " + selection.Count + "sectors.");
			} 
			else 
			{
				General.Map.UndoRedo.CreateUndo("Align sector linedefs");
				General.Interface.DisplayStatus(StatusType.Action, "Aligned sector linedefs.");
			}

			Tools.FlipSectorLinedefs(selection, false);
			
			General.Map.Map.Update();
			General.Map.IsChanged = true;
			General.Interface.RefreshInfo();
			General.Interface.RedrawDisplay();
		}

		[BeginAction("triangulatesectors")]
		public void TriangulateSectors()
		{
			ICollection<Sector> selection = General.Map.Map.GetSelectedSectors(true);

			if(selection.Count == 0 && highlighted != null && !highlighted.IsDisposed)
				selection.Add(highlighted);

			List<Thing> affectedthings = new List<Thing>();
			foreach (Thing t in General.Map.Map.Things)
				if (t.Sector != null && selection.Contains(t.Sector)) affectedthings.Add(t);

			if(selection.Count == 0) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action requires a selection!");
				return;
			}

			string humanized = selection.Count == 1 ? "sector" : "sectors";
			General.Map.UndoRedo.CreateUndo("Triangulate " + selection.Count + " " + humanized);
			General.Interface.DisplayStatus(StatusType.Action, "Triangulated " + selection.Count + " " + humanized);

			Triangulation triangulator = new Triangulation();
			foreach (Sector sector in selection)
			{
				triangulator.Triangulate(sector);
				List<DrawnVertex> vertices = triangulator.Vertices
					.Select(v => new DrawnVertex
					{
						pos = v,
						stitch = true,
						stitchline = true,
					})
					.ToList();

				int index = 0;
				foreach (int vertexCount in triangulator.IslandVertices)
				{
					int nextEndIndex = index + vertexCount;
					while (index < nextEndIndex)
					{
						Tools.DrawLines(vertices.GetRange(index, 3).Append(vertices[index]).ToList(), false, BuilderPlug.Me.AutoAlignTextureOffsetsOnCreate);

						index += 3;
					}
				}
			}

			foreach (Thing t in affectedthings) t.DetermineSector();

			General.Map.IsChanged = true;
			General.Map.Map.Update();

			General.Map.Map.ClearAllSelected();

			if (highlighted != null && !highlighted.IsDisposed)
				highlightasso.Set(highlighted);

			CreateBlockmap();

			determinedsectorthings = new ConcurrentDictionary<Thing, bool>();

			SetupLabels();
			UpdateSelectedLabels();

			UpdateOverlaySurfaces();
			UpdateEffectLabels();
			General.Map.Renderer2D.UpdateExtraFloorFlag();

			General.Interface.RefreshInfo();
			General.Interface.RedrawDisplay();
		}

		[BeginAction("smartgridtransform", BaseAction = true)]
		protected void SmartGridTransform()
		{
			General.Map.Grid.SetGridRotation(0.0);
			General.Map.Grid.SetGridOrigin(0, 0);
			General.Map.GridVisibilityChanged();
			General.Interface.RedrawDisplay();
		}

		[BeginAction("changemapelementindex")]
		private void ChangeMapElementIndex()
		{
			List<Sector> selected = General.Map.Map.GetSelectedSectors(true).ToList();
			if ((selected.Count == 0) && (highlighted != null) && !highlighted.IsDisposed) selected.Add(highlighted);
			if (selected.Count != 1)
			{
				General.ToastManager.ShowToast(ToastMessages.CHANGEMAPELEMENTINDEX, ToastType.WARNING, "Changing sector index failed", "You need to select or highlight exactly 1 sector.");
				return;
			}

			ChangeMapElementIndexForm f = new ChangeMapElementIndexForm("sector", selected[0].Index, General.Map.Map.Sectors.Count - 1);
			if (f.ShowDialog() == DialogResult.OK)
			{
				int newindex = f.GetNewIndex();
				int oldindex = selected[0].Index;
				General.Map.UndoRedo.CreateUndo("Change sector index");

				selected[0].ChangeIndex(newindex);

				General.ToastManager.ShowToast(ToastMessages.CHANGEMAPELEMENTINDEX, ToastType.INFO, "Successfully change sector index", $"Changed index of sector {oldindex} to {newindex}.");
			}
		}

		#endregion
	}
}
