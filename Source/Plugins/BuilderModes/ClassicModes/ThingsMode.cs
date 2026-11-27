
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
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Actions;
using CodeImp.DoomBuilder.BuilderModes.Interface;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.GZBuilder.Data;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Windows;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	[EditMode(DisplayName = "Things Mode",
			  SwitchAction = "thingsmode",
			  ButtonImage = "ThingsMode.png",
			  ButtonOrder = int.MinValue + 300,
			  ButtonGroup = "000_editing",
			  UseByDefault = true,
			  SafeStartMode = true)]
    
	public class ThingsMode : BaseClassicMode
	{
		#region ================== Constants

		private const int MAX_THING_LABELS = 256;

		#endregion

		#region ================== Variables

		private Thing highlighted;
		private readonly Association highlightasso;

		new private bool editpressed;
		private bool thinginserted;
		private bool awaitingMouseClick;

		private List<Line3D> persistenteventlines;
		private List<Line3D> dynamiclightshapes;
		private List<Line3D> ambientsoundshapes;

		private Dictionary<Thing, TextLabel> labels;
		private Dictionary<Sector, TextLabel[]> sectorlabels;
		private Dictionary<Sector, string[]> sectortexts;

		private Dictionary<string, float> textlabelsizecache;

		private ICollection<Thing> editthings;

		private bool allowautosave;

		private SRB2SpringTrajectoryResult springtrajectory;
		private Thing springtrajectorything;
		private readonly Dictionary<Thing, SRB2SpringTrajectoryResult> springtrajectorypreviews;
		private readonly Queue<Thing> springtrajectorypending;
		private readonly HashSet<Thing> springtrajectoryqueued;
		private long springtrajectorymapversion;
		private bool springtrajectoryreversegravity;
		private ICollection<Thing> springtrajectoryvisiblethings;
		private BlockMap<BlockEntry> springtrajectoryblockmap;
		private readonly List<Sector> springtrajectorysectors;
		private readonly HashSet<Linedef> springtrajectorylinedefs;
		private readonly TextLabel springtrajectorylabel;
		private bool springhandlearmed;
		private bool springhandledragging;
		private bool springhandlegesture;
		private bool springhandlehovered;
		private bool springhandledragtargetvalid;
		private Vector2D springhandledragtarget;

		#endregion

		#region ================== Properties

		public override object HighlightedObject { get { return highlighted; } }

		#endregion

		#region ================== Constructor / Disposer

		public ThingsMode()
		{
			highlightasso = new Association(renderer);

			textlabelsizecache = new Dictionary<string, float>();

			springtrajectorysectors = new List<Sector>(2);
			springtrajectorylinedefs = new HashSet<Linedef>();
			springtrajectorypreviews = new Dictionary<Thing, SRB2SpringTrajectoryResult>();
			springtrajectorypending = new Queue<Thing>();
			springtrajectoryqueued = new HashSet<Thing>();
			springtrajectorylabel = new TextLabel
			{
				TransformCoords = true,
				AlignX = TextAlignmentX.Center,
				AlignY = TextAlignmentY.Bottom,
				DrawBackground = true,
				Color = PixelColor.FromColor(Color.White),
				BackColor = new PixelColor(192, 0, 0, 0)
			};
			springtrajectorymapversion = -1;
			springtrajectoryvisiblethings = null;
		}

		public override void Dispose()
		{
			if(!isdisposed)
			{
				if(labels != null) foreach(TextLabel l in labels.Values) l.Dispose();
				if(sectorlabels != null)
				{
					foreach(TextLabel[] larr in sectorlabels.Values)
						foreach(TextLabel l in larr) l.Dispose();
				}
				if(springtrajectoryblockmap != null) springtrajectoryblockmap.Dispose();
				springtrajectorylabel.Dispose();

				base.Dispose();
			}
		}

		#endregion

		#region ================== Methods

		private static int CreateSelectionCRC(ICollection<Thing> selection) 
		{
			CRC crc = new CRC();
			crc.Add(selection.Count);
			foreach(Thing t in selection) crc.Add(t.Index);
			return (int)(crc.Value & 0xFFFFFFFF);
		}

		private void InvalidateSpringTrajectory(bool rebuildblockmap)
		{
			springtrajectory = null;
			springtrajectorything = null;
			springtrajectorypreviews.Clear();
			springtrajectorypending.Clear();
			springtrajectoryqueued.Clear();
			springtrajectorymapversion = -1;
			springtrajectoryvisiblethings = null;
			springhandlehovered = false;
			springhandledragtargetvalid = false;

			if(rebuildblockmap && springtrajectoryblockmap != null)
			{
				springtrajectoryblockmap.Dispose();
				springtrajectoryblockmap = null;
			}
		}

		private Thing GetSpringTrajectoryThing()
		{
			if((springhandlegesture || springhandlehovered) && springtrajectorything != null
				&& !springtrajectorything.IsDisposed)
				return springtrajectorything;

			if(General.Map.Map.SelectedThingsCount == 1)
			{
				Thing selectedthing = General.Map.Map.GetSelectedThings(true).First();
				return SRB2SpringTrajectory.IsSpring(selectedthing) ? selectedthing : null;
			}

			if(SRB2SpringTrajectory.IsSpring(highlighted)) return highlighted;
			return null;
		}

		internal Thing GetSpringScaleTarget()
		{
			return GetSpringTrajectoryThing();
		}

		internal void RefreshSpringScales(IEnumerable<Thing> springs)
		{
			springhandlegesture = false;
			springhandlearmed = false;
			springhandledragging = false;
			springhandlehovered = false;
			springhandledragtargetvalid = false;
			if(!BuilderPlug.Me.ShowSpringGuides)
			{
				InvalidateSpringTrajectory(false);
				return;
			}
			foreach(Thing spring in springs) QueueSpringTrajectoryPreview(spring);
			springtrajectorymapversion = General.Map.ChangeVersion;
			UpdateSpringTrajectoryPreview();
		}

		private bool EnsureSpringTrajectoryBlockMap()
		{
			if(springtrajectoryblockmap != null && !springtrajectoryblockmap.IsDisposed) return true;
			if(General.Map.Map.Sectors.Count == 0) return false;

			RectangleF area;
			if(General.Map.Map.Vertices.Count > 0)
			{
				area = MapSet.CreateArea(General.Map.Map.Vertices);
			}
			else
			{
				bool havearea = false;
				area = RectangleF.Empty;
				foreach(Sector sector in General.Map.Map.Sectors)
				{
					area = havearea ? RectangleF.Union(area, sector.BBox) : sector.BBox;
					havearea = true;
				}
				if(!havearea) return false;
			}

			if(General.Map.Map.Things.Count > 0)
				area = MapSet.IncreaseArea(area, General.Map.Map.Things);

			area = new RectangleF(area.Left - 64.0f, area.Top - 64.0f,
				Math.Max(1.0f, area.Width) + 128.0f,
				Math.Max(1.0f, area.Height) + 128.0f);
			springtrajectoryblockmap = new BlockMap<BlockEntry>(area, 512);
			springtrajectoryblockmap.AddSectorsSet(General.Map.Map.Sectors);
			return true;
		}

		private Sector GetSpringTrajectorySector(Vector2D position)
		{
			if(!EnsureSpringTrajectoryBlockMap()) return null;
			BlockEntry block = springtrajectoryblockmap.GetBlockAt(position);
			if(block == null) return null;

			springtrajectorysectors.Clear();
			foreach(Sector sector in block.Sectors)
				if(!sector.IsDisposed && sector.Intersect(position)) springtrajectorysectors.Add(sector);

			if(springtrajectorysectors.Count == 0) return null;
			if(springtrajectorysectors.Count == 1) return springtrajectorysectors[0];

			springtrajectorylinedefs.Clear();
			foreach(Sector sector in springtrajectorysectors)
				foreach(Sidedef side in sector.Sidedefs) springtrajectorylinedefs.Add(side.Line);

			Linedef nearest = MapSet.NearestLinedef(springtrajectorylinedefs, position);
			if(nearest == null) return springtrajectorysectors[0];
			double sideofline = nearest.SideOfLine(position);
			if(sideofline <= 0.0 && nearest.Front != null) return nearest.Front.Sector;
			if(nearest.Back != null) return nearest.Back.Sector;
			return null;
		}

		internal void OnSpringGuidesVisibilityChanged()
		{
			springhandlegesture = false;
			springhandlearmed = false;
			springhandledragging = false;
			InvalidateSpringTrajectory(false);
		}

		private void UpdateSpringTrajectoryPreview(bool force = false)
		{
			if(!BuilderPlug.Me.ShowSpringGuides) return;
			long mapversion = General.Map.ChangeVersion;
			ICollection<Thing> visiblethings = General.Map.ThingsFilter.VisibleThings;
			bool visibilitychanged = SRB2SpringTrajectory.UpdateVisibleThingsSnapshot(
				ref springtrajectoryvisiblethings, visiblethings);
			bool rebuild = force || mapversion != springtrajectorymapversion
				|| springtrajectoryreversegravity != BuilderPlug.Me.SpringGuideReverseGravity
				|| visibilitychanged;

			if(rebuild)
			{
				springtrajectorypreviews.Clear();
				springtrajectorypending.Clear();
				springtrajectoryqueued.Clear();
				foreach(Thing candidate in visiblethings)
					QueueSpringTrajectoryPreview(candidate);
				springtrajectorymapversion = mapversion;
				springtrajectoryreversegravity = BuilderPlug.Me.SpringGuideReverseGravity;
			}

			Thing spring = GetSpringTrajectoryThing();
			if(spring != null && !springtrajectoryqueued.Contains(spring)
				&& !springtrajectorypreviews.ContainsKey(spring)) spring = null;

			long started = Stopwatch.GetTimestamp();
			int built = 0;
			if(SRB2SpringTrajectory.IsSpring(spring)
				&& (springtrajectoryqueued.Remove(spring) || !springtrajectorypreviews.ContainsKey(spring)))
			{
				UpdateSingleSpringTrajectoryPreview(spring);
				built++;
			}
			while(springtrajectorypending.Count > 0 && built < 2
				&& (built == 0 || (Stopwatch.GetTimestamp() - started) * 1000L < Stopwatch.Frequency * 2L))
			{
				Thing candidate = springtrajectorypending.Dequeue();
				if(!springtrajectoryqueued.Remove(candidate) || !SRB2SpringTrajectory.IsSpring(candidate)) continue;
				UpdateSingleSpringTrajectoryPreview(candidate);
				built++;
			}
			if(springtrajectorypending.Count > 0) ((MainForm)General.Interface).DelayedRedraw();

			springtrajectorything = spring;
			springtrajectory = null;
			if(spring != null && !spring.IsDisposed) springtrajectorypreviews.TryGetValue(spring, out springtrajectory);
		}

		private void QueueSpringTrajectoryPreview(Thing spring)
		{
			if(SRB2SpringTrajectory.IsSpring(spring) && springtrajectoryqueued.Add(spring))
				springtrajectorypending.Enqueue(spring);
		}

		private void UpdateSingleSpringTrajectoryPreview(Thing spring)
		{
			if(spring == null || spring.IsDisposed) return;

			SRB2SpringTrajectoryResult preview;
			if(SRB2SpringTrajectory.TryBuild(spring, GetSpringTrajectorySector, out preview,
				reversegravity: BuilderPlug.Me.SpringGuideReverseGravity))
			{
				springtrajectorypreviews[spring] = preview;
			}
			else
			{
				springtrajectorypreviews.Remove(spring);
			}

			springtrajectorymapversion = General.Map.ChangeVersion;
		}

		private SRB2SpringTrajectoryResult GetSpringHandleUnderMouse()
		{
			return FindSpringHandleUnderMouse(false);
		}

		private SRB2SpringTrajectoryResult FindSpringHandleUnderMouse(bool includeheight)
		{
			if(!BuilderPlug.Me.ShowSpringGuides) return null;
			if(!mouseinside) return null;
			double radius = 14.0 / renderer.Scale;
			double radiussq = radius * radius;
			double bestdistance = double.MaxValue;
			SRB2SpringTrajectoryResult best = null;
			foreach(SRB2SpringTrajectoryResult preview in springtrajectorypreviews.Values)
			{
				if(preview.Spring.IsDisposed) continue;
				double distance = preview.HasDirectionHandle
					? (new Vector2D(preview.HandleTarget) - mousemappos).GetLengthSq() : double.MaxValue;
				if(includeheight && preview.HasHeightHandle)
					distance = Math.Min(distance, (new Vector2D(preview.HeightTarget) - mousemappos).GetLengthSq());
				if(distance <= radiussq && distance < bestdistance)
				{
					bestdistance = distance;
					best = preview;
				}
			}
			return best;
		}

		private void RenderSpringTrajectoryOverlay(SRB2SpringTrajectoryResult preview, bool active)
		{
			if(preview == null || preview.Spring.IsDisposed) return;

			Vector2D springpos = new Vector2D(preview.Spring.Position.x, preview.Spring.Position.y);
			Vector2D target = (active && springhandledragging && springhandledragtargetvalid
				&& preview.Spring == springtrajectorything)
				? springhandledragtarget
				: new Vector2D(preview.HandleTarget.x, preview.HandleTarget.y);
			PixelColor color = (active ? preview.Color : preview.Color.WithAlpha(144));
			float thickness = (active && (springhandledragging || springhandlehovered) ? 3.0f : 2.0f);

			if(preview.HasDirectionHandle)
			{
				renderer.RenderLine(springpos, target, thickness, color, true);
				double radius = 10.0 / renderer.Scale;
				PixelColor marker = (active && (springhandledragging || springhandlehovered))
					? General.Colors.Highlight : preview.Spring.Selected ? General.Colors.Selection
					: PixelColor.FromColor(Color.White).WithAlpha(active ? (byte)255 : (byte)176);
				Vector2D north = target + new Vector2D(0.0, radius);
				Vector2D east = target + new Vector2D(radius, 0.0);
				Vector2D south = target + new Vector2D(0.0, -radius);
				Vector2D west = target + new Vector2D(-radius, 0.0);
				renderer.RenderLine(north, east, 2.0f, marker, true);
				renderer.RenderLine(east, south, 2.0f, marker, true);
				renderer.RenderLine(south, west, 2.0f, marker, true);
				renderer.RenderLine(west, north, 2.0f, marker, true);

				if(preview.Blocked)
				{
					Vector2D impact = new Vector2D(preview.Target.x, preview.Target.y);
					double crossradius = 6.0 / renderer.Scale;
					PixelColor impactcolor = new PixelColor(255, 255, 80, 80);
					renderer.RenderLine(impact + new Vector2D(-crossradius, -crossradius),
						impact + new Vector2D(crossradius, crossradius), 2.0f, impactcolor, true);
					renderer.RenderLine(impact + new Vector2D(-crossradius, crossradius),
						impact + new Vector2D(crossradius, -crossradius), 2.0f, impactcolor, true);
				}

				if(active)
				{
					springtrajectorylabel.Location = target + new Vector2D(0.0, 16.0 / renderer.Scale);
					if(preview.Kind == SRB2SpringKind.Diagonal)
						springtrajectorylabel.Text = (preview.Blocked ? "Aim target (path blocked)" :
							(preview.Landed ? "Landing target" : "Trajectory limit"))
							+ " - right-drag to rotate; Shift+right-drag to scale";
					else
						springtrajectorylabel.Text = "1-second travel guide - right-drag to rotate; Shift+right-drag to scale";
				}
			}
			else if(active)
			{
				double height = Math.Abs(preview.Peak.z - preview.Points[0].z);
				springtrajectorylabel.Location = springpos + new Vector2D(0.0, 18.0 / renderer.Scale);
				springtrajectorylabel.Text = preview.HasHeightHandle
					? "Spring peak: +" + Math.Round(height, 1) + " units"
					: (preview.IsFlipped ? "Downward launch" : "Upward launch");
			}

			if(preview.HasHeightHandle)
			{
				Vector2D peak = new Vector2D(preview.HeightTarget.x, preview.HeightTarget.y);
				double radius = 9.0 / renderer.Scale;
				PixelColor peakcolor = preview.Spring.Selected ? General.Colors.Selection : new PixelColor(255, 80, 225, 255);
				Vector2D tip = peak + new Vector2D(0.0, radius);
				Vector2D left = peak + new Vector2D(-radius, -radius);
				Vector2D right = peak + new Vector2D(radius, -radius);
				renderer.RenderLine(tip, left, 2.0f, peakcolor, true);
				renderer.RenderLine(left, right, 2.0f, peakcolor, true);
				renderer.RenderLine(right, tip, 2.0f, peakcolor, true);
			}
			if(active) renderer.RenderText(springtrajectorylabel);
		}

		private void RenderSpringTrajectoryOverlay()
		{
			if(!BuilderPlug.Me.ShowSpringGuides) return;
			foreach(SRB2SpringTrajectoryResult preview in springtrajectorypreviews.Values)
				if(preview != springtrajectory) RenderSpringTrajectoryOverlay(preview, false);
			RenderSpringTrajectoryOverlay(springtrajectory, true);
		}

		private void UpdateSpringFromHandle()
		{
			if(!springhandledragging || springtrajectorything == null || springtrajectorything.IsDisposed) return;
			Thing spring = springtrajectorything;
			bool allowscaling = General.Interface.ShiftState
				|| (Control.ModifierKeys & Keys.Shift) == Keys.Shift;
			Vector2D target = allowscaling && General.Interface.SnapToGrid
				? General.Map.Grid.SnappedToGrid(mousemappos) : mousemappos;
			springhandledragtarget = target;
			springhandledragtargetvalid = allowscaling;

			int angle;
			double scale;
			if(!SRB2SpringTrajectory.TryGetHandleAdjustment(spring, target,
				GetSpringTrajectorySector,
				out angle, out scale, null, allowscaling, BuilderPlug.Me.SpringGuideReverseGravity)) return;

			double oldscale = UniFields.GetFloat(spring.Fields, "mobjscale", 1.0);
			bool changescale = !double.IsNaN(scale) && Math.Abs(oldscale - scale) >= 0.0000005;
			if(spring.AngleDoom == angle && !changescale)
			{
				General.Interface.RedrawDisplay();
				return;
			}
			ICollection<Thing> selected = General.Map.Map.GetSelectedThings(true);
			Dictionary<Thing, int> rotations = SRB2SpringTrajectory.GetRotationAngles(spring, angle, selected);
			Dictionary<Thing, double> scales = SRB2SpringTrajectory.GetObjectScales(spring, scale, selected);
			foreach(KeyValuePair<Thing, int> rotation in rotations) rotation.Key.Rotate(rotation.Value);
			foreach(KeyValuePair<Thing, double> resize in scales)
			{
				resize.Key.Fields.BeforeFieldsChange();
				UniFields.SetFloat(resize.Key.Fields, "mobjscale", resize.Value, 1.0);
			}

			HashSet<Thing> changed = new HashSet<Thing>(rotations.Keys);
			changed.UnionWith(scales.Keys);
			General.Map.IsChanged = true;
			foreach(Thing changedSpring in changed) QueueSpringTrajectoryPreview(changedSpring);
			springtrajectorymapversion = General.Map.ChangeVersion;
			springtrajectorything = spring;
			springhandlehovered = true;
			General.Interface.RefreshInfo();
			General.Interface.RedrawDisplay();
		}

		public override void OnHelp()
		{
			General.ShowHelp("e_things.html");
		}

		public override void OnCancel()
		{
			base.OnCancel();

			General.Editing.ChangeMode(new ThingsMode());
		}

		public override void OnEngage()
		{
			base.OnEngage();
			renderer.SetPresentation(Presentation.Things);

			General.Interface.BeginToolbarUpdate();
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.CopyProperties);
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.PasteProperties);
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.PastePropertiesOptions);
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.SeparatorCopyPaste);
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.ViewSelectionNumbers);
			if(General.Map.FormatInterface.HasThingAction)
			{
				BuilderPlug.Me.MenusForm.ViewSelectionEffects.Text = "View Sector Tags";
				General.Interface.AddButton(BuilderPlug.Me.MenusForm.ViewSelectionEffects);
			}
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.SeparatorSectors1);
			General.Interface.AddButton(BuilderPlug.Me.MenusForm.AlignThingsToWall);

			if (General.Map.Config.DynamicLightSupport) General.Interface.AddButton(BuilderPlug.Me.MenusForm.ButtonLightRadii, ToolbarSection.Helpers);
			if (General.Map.Config.SoundSupport) General.Interface.AddButton(BuilderPlug.Me.MenusForm.ButtonSoundRadii, ToolbarSection.Helpers);
			if (General.Map.Config.DynamicLightSupport) General.Interface.AddMenu(BuilderPlug.Me.MenusForm.ItemLightRadii, MenuSection.ViewHelpers);
			if (General.Map.Config.SoundSupport) General.Interface.AddMenu(BuilderPlug.Me.MenusForm.ItemSoundRadii, MenuSection.ViewHelpers);
			General.Interface.EndToolbarUpdate();
			
			General.Map.Map.ConvertSelection(SelectionType.Linedefs);
			General.Map.Map.SelectionType = SelectionType.Things;
			UpdateSelectionInfo();
			UpdateHelperObjects();
			SetupSectorLabels();
			InvalidateSpringTrajectory(true);

			allowautosave = true;
		}

		public override void OnDisengage()
		{
			springhandlearmed = false;
			springhandledragging = false;
			springhandlegesture = false;
			springhandledragtargetvalid = false;
			base.OnDisengage();

			General.Interface.BeginToolbarUpdate();
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.CopyProperties);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.PasteProperties);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.PastePropertiesOptions);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.SeparatorCopyPaste);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.ViewSelectionNumbers);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.ViewSelectionEffects);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.SeparatorSectors1);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.AlignThingsToWall);

			if (General.Map.Config.DynamicLightSupport) General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.ButtonLightRadii);
			if (General.Map.Config.SoundSupport) General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.ButtonSoundRadii);
			if (General.Map.Config.DynamicLightSupport) General.Interface.RemoveMenu(BuilderPlug.Me.MenusForm.ItemLightRadii);
			if (General.Map.Config.SoundSupport) General.Interface.RemoveMenu(BuilderPlug.Me.MenusForm.ItemSoundRadii);
			General.Interface.EndToolbarUpdate();

			if(highlighted != null) highlighted.Highlighted = false;

			EditSelectionMode mode = General.Editing.NewMode as EditSelectionMode;
			if(mode != null)
			{
				if(!mode.Pasting)
				{
					if((General.Map.Map.GetSelectedThings(true).Count == 0) && (highlighted != null))
					{
						highlighted.Selected = true;
					}
				}
			} 

			General.Interface.HideInfo();
			General.Interface.Display.HideToolTip();
		}

		public override void OnRedrawDisplay()
		{
			UpdateSpringTrajectoryPreview();
			renderer.RedrawSurface();
			List<Line3D> eventlines = new List<Line3D>();

			if(renderer.StartPlotter(true)) 
			{
				renderer.PlotLinedefSet(General.Map.Map.Linedefs);
				renderer.PlotVerticesSet(General.Map.Map.Vertices);

				if (highlighted != null && !highlighted.IsDisposed) highlightasso.Plot();
				
				renderer.Finish();
			}

			if(renderer.StartThings(true))
			{
				float alpha = (General.Settings.FixedThingsScale ? Presentation.THINGS_ALPHA : General.Settings.ActiveThingsAlpha);
				renderer.RenderThingSet(General.Map.ThingsFilter.HiddenThings, General.Settings.HiddenThingsAlpha);
				renderer.RenderThingSet(General.Map.ThingsFilter.VisibleThings, alpha);
				renderer.RenderSRB2Extras();

				if (highlighted != null && !highlighted.IsDisposed)
				{
					renderer.RenderThing(highlighted, General.Colors.Highlight, alpha);
					highlightasso.Render();
				}

				if(General.Settings.GZShowEventLines) eventlines.AddRange(persistenteventlines);

				if(BuilderPlug.Me.ShowLightRadii)
				{
					eventlines.AddRange(dynamiclightshapes);
					if(highlighted != null && !highlighted.IsDisposed)
						eventlines.AddRange(LinksCollector.GetDynamicLightShapes(new List<Thing> { highlighted }, true));
				}

				if(BuilderPlug.Me.ShowSoundRadii)
				{
					eventlines.AddRange(ambientsoundshapes);
					if(highlighted != null && !highlighted.IsDisposed)
						eventlines.AddRange(LinksCollector.GetAmbientSoundShapes(new List<Thing> { highlighted }, true));
				}

				if(eventlines.Count > 0) renderer.RenderArrows(eventlines);

				renderer.Finish();
			}

			if(renderer.StartOverlay(true))
			{
				RenderSpringTrajectoryOverlay();

				if(selecting) RenderMultiSelection();

				if(BuilderPlug.Me.ViewSelectionEffects && General.Map.FormatInterface.HasThingAction)
				{
					if(sectorlabels == null) SetupSectorLabels(); 
					
					List<ITextLabel> torender = new List<ITextLabel>(sectorlabels.Count);
					foreach(KeyValuePair<Sector, string[]> group in sectortexts)
					{
						TextLabel[] labelarray = sectorlabels[group.Key];
						for(int i = 0; i < group.Key.Labels.Count; i++)
						{
							TextLabel l = labelarray[i];

							if (!textlabelsizecache.ContainsKey(group.Value[0]))
								textlabelsizecache[group.Value[0]] = General.Interface.MeasureString(group.Value[0], l.Font).Width;

							float requiredsize = textlabelsizecache[group.Value[0]] / 2 / renderer.Scale;

							if (requiredsize > group.Key.Labels[i].radius)
							{
								if (!textlabelsizecache.ContainsKey(group.Value[1]))
									textlabelsizecache[group.Value[1]] = General.Interface.MeasureString(group.Value[1], l.Font).Width;

								requiredsize = textlabelsizecache[group.Value[1]] / 2 / renderer.Scale;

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

							if (!string.IsNullOrEmpty(l.Text)) torender.Add(l);
						}
					}

					renderer.RenderText(torender);
				}

				if(BuilderPlug.Me.ViewSelectionNumbers)
				{
					List<ITextLabel> torender = new List<ITextLabel>(labels.Count);
					foreach(KeyValuePair<Thing, TextLabel> group in labels)
					{
						float requiredsize = (group.Value.TextSize.Width) / renderer.Scale;
						if(group.Key.Size * 2 > requiredsize) torender.Add(group.Value);
					}

					renderer.RenderText(torender);
				}

				if(General.Map.UDMF && General.Settings.RenderComments) foreach(Thing t in General.Map.Map.Things) RenderComment(t);

				renderer.Finish();
			}

			renderer.Present();
		}
		
		private void Highlight(Thing t)
		{
			if(t != null)
			{
				if(labels.ContainsKey(t)) labels[t].Color = General.Colors.Selection;

				ThingTypeInfo ti = General.Map.Data.GetThingInfoEx(t.Type);
				int linktype = 0;
				if (ti != null)
					linktype = ti.ThingLink;

				highlightasso.Set(t);
			}
			else
			{
				highlightasso.Clear();
			}

			if(highlighted != null)
			{
				if(labels.ContainsKey(highlighted)) labels[highlighted].Color = General.Colors.Highlight;
				
				highlighted.Highlighted = false;
			}

			highlighted = t;
			General.Interface.RedrawDisplay();
			
			if((highlighted != null) && !highlighted.IsDisposed)
			{
				General.Interface.ShowThingInfo(highlighted);
			}
			else
			{
				General.Interface.Display.HideToolTip();
				General.Interface.HideInfo();
			}
		}

		protected override void OnSelectBegin()
		{
			if(awaitingMouseClick) 
			{
				awaitingMouseClick = false;
				ThingPointAtCursor();
				return;
			}

			UpdateSpringTrajectoryPreview();
			SRB2SpringTrajectoryResult handle = FindSpringHandleUnderMouse(true);
			if(handle != null) Highlight(handle.Spring);

			if((highlighted != null) && !highlighted.IsDisposed)
			{
				if(renderer.StartThings(false))
				{
					renderer.RenderThing(highlighted, renderer.DetermineThingColor(highlighted), General.Settings.FixedThingsScale ? Presentation.THINGS_ALPHA : General.Settings.ActiveThingsAlpha);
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
					highlighted.Selected = !highlighted.Selected;
					UpdateSelectionInfo();

					if(BuilderPlug.Me.ViewSelectionNumbers || BuilderPlug.Me.ShowSpringGuides)
					{
						General.Interface.RedrawDisplay();
					}
					else if(renderer.StartThings(false))
					{
						renderer.RenderThing(highlighted, General.Colors.Highlight, General.Settings.FixedThingsScale ? Presentation.THINGS_ALPHA : General.Settings.ActiveThingsAlpha);
						renderer.Finish();
						renderer.Present();
					}
				}
				else if(BuilderPlug.Me.AutoClearSelection && General.Map.Map.SelectedThingsCount > 0) 
				{
					General.Map.Map.ClearSelectedThings();
					UpdateSelectionInfo();
					General.Interface.RedrawDisplay();
				}
			}

			base.OnSelectEnd();
		}

		protected override void OnEditBegin()
		{
			thinginserted = false;
			UpdateSpringTrajectoryPreview();
			SRB2SpringTrajectoryResult handle = GetSpringHandleUnderMouse();
			if(handle != null)
			{
				springtrajectory = handle;
				springhandlearmed = true;
				springhandlegesture = true;
				springtrajectorything = handle.Spring;
				editpressed = false;
				base.OnEditBegin();
				return;
			}
			
			if(General.Map.Map.GetSelectedThings(true).Count != 0)
			{
				editpressed = true;
				editthings = General.Map.Map.GetSelectedThings(true);
			}
			else if((highlighted != null) && !highlighted.IsDisposed)
			{
				editpressed = true;
				
				if(!highlighted.Selected)
				{
					General.Map.Map.ClearSelectedThings();

					editthings = new List<Thing> { highlighted };

					UpdateSelectionInfo();
					General.Interface.RedrawDisplay();
				}
				else
				{
					editthings = General.Map.Map.GetSelectedThings(true);
				}

				if(renderer.StartThings(false))
				{
					renderer.RenderThing(highlighted, General.Colors.Highlight, General.Settings.FixedThingsScale ? Presentation.THINGS_ALPHA : General.Settings.ActiveThingsAlpha);
					renderer.Finish();
					renderer.Present();
				}
			}
			else if(mouseinside && !selecting && BuilderPlug.Me.AutoDrawOnEdit)
			{
				editpressed = true;
				thinginserted = true;

				General.Map.UndoRedo.CreateUndo("Insert thing");
				Thing t = InsertThing(mousemappos);

				if(t == null) 
				{
					General.Map.UndoRedo.WithdrawUndo();
				} 
				else 
				{
					General.Map.Map.ClearSelectedThings();
					General.Map.Map.ClearMarkedThings(false);
					editthings = new List<Thing> { t };
					Highlight(t);
					General.Interface.RedrawDisplay();
				}
			}

			base.OnEditBegin();
		}

		protected override void OnEditEnd()
		{
			if(springhandlegesture)
			{
				springhandlearmed = false;
				springhandledragging = false;
				springhandlegesture = false;
				springhandledragtargetvalid = false;
				editpressed = false;
				UpdateSpringTrajectoryPreview();
				General.Interface.RefreshInfo();
				General.Interface.RedrawDisplay();
				base.OnEditEnd();
				return;
			}

			if(editpressed && !EditReleaseInterrupted)
			{
				if(editthings?.Count > 0)
				{
					if(General.Interface.IsActiveWindow)
					{
						if(!thinginserted || BuilderPlug.Me.EditNewThing)
						{
							allowautosave = false;

							General.Interface.OnEditFormValuesChanged += thingEditForm_OnValuesChanged;
							DialogResult result = General.Interface.ShowEditThings(editthings);
							General.Interface.OnEditFormValuesChanged -= thingEditForm_OnValuesChanged;

							allowautosave = true;

							UpdateHelperObjects();

							UpdateSelectionInfo();

							General.Interface.RedrawDisplay();
						}
					}
				}
			}

			editpressed = false;
			base.OnEditEnd();
		}

		public override void OnMapElementsChanged()
		{
			base.OnMapElementsChanged();
			if(highlighted != null && !highlighted.IsDisposed) highlightasso.Set(highlighted);
			UpdateHelperObjects();
			SetupSectorLabels();
		}

		public override void OnUndoEnd()
		{
			base.OnUndoEnd();
			InvalidateSpringTrajectory(true);

			if (BuilderPlug.Me.SelectChangedafterUndoRedo)
			{
				General.Map.Map.SelectMarkedGeometry(true, true);
			}

			if (highlighted != null && !highlighted.IsDisposed)
				highlightasso.Set(highlighted);

			UpdateSelectionInfo();
			UpdateHelperObjects();
			SetupSectorLabels();
		}

		public override void OnRedoEnd()
		{
			base.OnRedoEnd();
			InvalidateSpringTrajectory(true);

			if (BuilderPlug.Me.SelectChangedafterUndoRedo)
			{
				General.Map.Map.SelectMarkedGeometry(true, true);
			}

			if (highlighted != null && !highlighted.IsDisposed)
				highlightasso.Set(highlighted);

			UpdateSelectionInfo();
			UpdateHelperObjects();
			SetupSectorLabels();
		}

		public override void OnScriptRunEnd()
		{
			base.OnScriptRunEnd();
			InvalidateSpringTrajectory(true);

			UpdateSelectionInfo();

			General.Interface.RedrawDisplay();
		}

		protected override void EndViewPan()
		{
			base.EndViewPan();
			if(General.Settings.GZShowEventLines) General.Interface.RedrawDisplay(); 
		}

		private void thingEditForm_OnValuesChanged(object sender, EventArgs e) 
		{
			General.Map.ThingsFilter.Update();

			General.Interface.RedrawDisplay();
		}

		public override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if(panning) return;
			if(springhandledragging)
			{
				UpdateSpringFromHandle();
				return;
			}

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
				Thing t = MapSet.NearestThingSquareRange(General.Map.ThingsFilter.VisibleThings, mousemappos, BuilderPlug.Me.HighlightThingsRange / renderer.Scale);

				if(t != null) 
				{
					if(t != highlighted) 
					{
						if(General.Interface.ShiftState ^ BuilderPlug.Me.AdditivePaintSelect)
							t.Selected = true;
						else if(General.Interface.CtrlState)
							t.Selected = false;
						else
							t.Selected = !t.Selected;
						highlighted = t;

						UpdateSelectionInfo();

						General.Interface.RedrawDisplay();
					}
				} 
				else if(highlighted != null) 
				{
					Highlight(null);
					
					General.Interface.RedrawDisplay();
				}
			}
			else if(e.Button == MouseButtons.None)
			{
				UpdateSpringTrajectoryPreview();
				SRB2SpringTrajectoryResult handle = GetSpringHandleUnderMouse();
				bool handlehovered = (handle != null);
				if(handlehovered)
				{
					springtrajectory = handle;
					springtrajectorything = handle.Spring;
				}
				if(handlehovered != springhandlehovered)
				{
					springhandlehovered = handlehovered;
					General.Interface.RedrawDisplay();
				}

				if(handlehovered) return;

				Thing t = MapSet.NearestThingSquareRange(General.Map.ThingsFilter.VisibleThings, mousemappos, BuilderPlug.Me.HighlightThingsRange / renderer.Scale);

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

				if(t != highlighted)
				{
					Highlight(t);
					UpdateSpringTrajectoryPreview();
				}
			} 
		}

		public override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			if(springhandledragging) return;
			springhandlehovered = false;

			Highlight(null);
			UpdateSpringTrajectoryPreview();
		}

		protected override void OnPaintSelectBegin() 
		{
			Highlight(null);

			base.OnPaintSelectBegin();
		}

		protected override void OnDragStart(MouseEventArgs e)
		{
			base.OnDragStart(e);

			if(springhandlearmed && springhandlegesture && springtrajectorything != null
				&& !springtrajectorything.IsDisposed)
			{
				General.Map.UndoRedo.CreateUndo("Adjust spring trajectory");
				springhandledragging = true;
				UpdateSpringFromHandle();
				return;
			}

			if(editpressed || General.Actions.CheckActionActive(null, "classicedit"))
			{
				if((highlighted != null) && !highlighted.IsDisposed)
				{
					ICollection<Thing> dragthings;

					if(!highlighted.Selected)
					{
						General.Map.Map.ClearSelectedThings();
						dragthings = new List<Thing> { highlighted };
					}
					else
					{
						dragthings = General.Map.Map.GetSelectedThings(true);
					}

					if(!BuilderPlug.Me.DontMoveGeometryOutsideMapBoundary || CanDrag(dragthings))
					{ 
						bool thingscloned = false;
						if(General.Interface.ShiftState) 
						{
							ICollection<Thing> clonedthings = new List<Thing>(dragthings.Count);
							if(dragthings.Count > 0)
							{
								General.Map.UndoRedo.CreateUndo((dragthings.Count == 1 ? "Clone-drag thing" : "Clone-drag " + dragthings.Count + " things"));

								foreach(Thing t in dragthings)
								{
									Thing clone = InsertThing(t.Position);
									t.CopyPropertiesTo(clone);

									ThingTypeInfo info = General.Map.Data.GetThingInfo(t.Type);
									int nextpointtagargnum = -1;

									switch(info.ClassName.ToLowerInvariant())
									{
										case "interpolationpoint":
											nextpointtagargnum = 3;
											break;

										case "patrolpoint":
											nextpointtagargnum = 0;
											break;
									}

									if(nextpointtagargnum != -1)
									{
										if(t.Tag == 0) t.Tag = General.Map.Map.GetNewTag();
										t.Args[nextpointtagargnum] = clone.Tag = General.Map.Map.GetNewTag();
									}

									t.Selected = false;

									clonedthings.Add(clone);
								}

								thingscloned = true;

								dragthings = clonedthings;

								General.Map.ThingsFilter.Update();
								General.Interface.RefreshInfo();

								UpdateHelperObjects();

								General.Interface.RedrawDisplay();
							}
						}

						General.Editing.ChangeMode(new DragThingsMode(new ThingsMode(), mousedownmappos, dragthings, !thingscloned));
					}
				}
			}
		}

		protected override void OnDragStop(MouseEventArgs e)
		{
			if(springhandledragging)
			{
				UpdateSpringFromHandle();
				springhandledragging = false;
				springhandlearmed = false;
				springhandledragtargetvalid = false;
				General.Interface.DisplayStatus(StatusType.Action,
					"Adjusted spring trajectory (angle " + springtrajectorything.AngleDoom
					+ " degrees, scale "
					+ Math.Round(UniFields.GetFloat(springtrajectorything.Fields, "mobjscale", 1.0), 3) + ").");
			}

			base.OnDragStop(e);
		}

		public override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if(springhandledragging && e.KeyCode == Keys.ShiftKey) UpdateSpringFromHandle();
		}

		public override void OnKeyUp(KeyEventArgs e)
		{
			base.OnKeyUp(e);
			if(springhandledragging && e.KeyCode == Keys.ShiftKey) UpdateSpringFromHandle();
		}

		public override bool OnAutoSaveBegin()
		{
			return allowautosave;
		}


		private static bool CanDrag(ICollection<Thing> dragthings) 
		{
			int unaffectedCount = 0;

			foreach(Thing t in dragthings) 
			{
				if(t.Position.x < General.Map.Config.LeftBoundary || t.Position.x > General.Map.Config.RightBoundary
					|| t.Position.y > General.Map.Config.TopBoundary || t.Position.y < General.Map.Config.BottomBoundary) 
				{
					unaffectedCount++;
				}
			}

			if (unaffectedCount == dragthings.Count)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Unable to drag selection: " + (dragthings.Count == 1 ? "selected thing is" : "all of selected things are") + " outside of map boundary!");
				General.Interface.RedrawDisplay();
				return false;
			}

			if (unaffectedCount > 0)
			{
				General.Interface.DisplayStatus(StatusType.Warning, unaffectedCount + " of selected vertices " + (unaffectedCount == 1 ? "is" : "are") + " outside of map boundary!");
				return false;
			}

			return true;
		}

		protected override void OnEndMultiSelection()
		{
			bool selectionvolume = ((Math.Abs(selectionrect.Width) > 0.1f) && (Math.Abs(selectionrect.Height) > 0.1f));

			if(selectionvolume)
			{
				switch(marqueSelectionMode) 
				{
					case MarqueSelectionMode.SELECT:
						List<Thing> selectresult = GetOrderedSelection(base.selectstart, selectionrect);

						foreach(Thing t in General.Map.Map.Things) t.Selected = false;

						foreach(Thing t in selectresult) t.Selected = true;
						break;

					case MarqueSelectionMode.ADD:
						List<Thing> addresult = GetOrderedSelection(selectstart, selectionrect);

						foreach(Thing t in addresult) t.Selected = false;

						foreach(Thing t in addresult) t.Selected = true;
						break;

					case MarqueSelectionMode.SUBTRACT:
						foreach(Thing t in General.Map.ThingsFilter.VisibleThings)
							if(IsThingInsideSelection(t, selectionrect)) t.Selected = false;
						break;

					default:
						foreach(Thing t in General.Map.ThingsFilter.VisibleThings)
							if(!IsThingInsideSelection(t, selectionrect)) t.Selected = false;
						break;
				}

				UpdateSelectionInfo();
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
				RenderSpringTrajectoryOverlay();
				RenderMultiSelection();
				renderer.Finish();
				renderer.Present();
			}
		}

		public override bool OnCopyBegin()
		{
			if((General.Map.Map.GetSelectedThings(true).Count == 0) && (highlighted != null))
			{
				highlighted.Selected = true;

				bool result = base.OnCopyBegin();
				highlighted.Selected = false;
				return result;
			}

			return base.OnCopyBegin();
		}

		private void RenderComment(Thing t)
		{
			if(t.Fields.ContainsKey("comment"))
			{
				float size = (((t.FixedSize || General.Settings.FixedThingsScale) && renderer.Scale > 1.0f) ? t.Size / renderer.Scale : t.Size);
				if(size * renderer.Scale < 1.5f) return;

				int iconindex = 0;
				string comment = t.Fields.GetValue("comment", string.Empty);
				if(comment.Length > 2)
				{
					string type = comment.Substring(0, 3);
					int index = Array.IndexOf(CommentType.Types, type);
					if(index != -1) iconindex = index;
				}

				RectangleF rect = new RectangleF((float)(t.Position.x + size - 10 / renderer.Scale), (float)(t.Position.y + size + 18 / renderer.Scale), 16 / renderer.Scale, -16 / renderer.Scale);
				PixelColor c = (t == highlighted ? General.Colors.Highlight : (t.Selected ? General.Colors.Selection : PixelColor.FromColor(Color.White)));
				renderer.RenderRectangleFilled(rect, c, true, General.Map.Data.CommentTextures[iconindex]);
			}
		}

		private bool IsThingInsideSelection(Thing thing, RectangleF selection)
		{
			if(selection.Contains((float)thing.Position.x, (float)thing.Position.y)) return true;
			SRB2SpringTrajectoryResult preview;
			if(!BuilderPlug.Me.ShowSpringGuides || !springtrajectorypreviews.TryGetValue(thing, out preview)) return false;
			return (preview.HasDirectionHandle
				&& selection.Contains((float)preview.HandleTarget.x, (float)preview.HandleTarget.y))
				|| (preview.HasHeightHandle
					&& selection.Contains((float)preview.HeightTarget.x, (float)preview.HeightTarget.y));
		}

		private List<Thing> GetOrderedSelection(Vector2D targetpoint, RectangleF selection)
		{
			List<Thing> result = new List<Thing>();
			foreach(Thing t in General.Map.ThingsFilter.VisibleThings)
			{
				if(IsThingInsideSelection(t, selection)) result.Add(t);
			}

			if(result.Count == 0) return result;

			result.Sort(delegate(Thing t1, Thing t2)
			{
				if(t1 == t2) return 0;

				double closest1 = Vector2D.DistanceSq(t1.Position, targetpoint);
				double closest2 = Vector2D.DistanceSq(t2.Position, targetpoint);

				return (closest1 - closest2) < 0 ? -1 : ((closest1 - closest2) > 0 ? 1 : 0);
			});

			return result;
		}

		private void SetupSectorLabels()
		{
			if(!General.Map.FormatInterface.HasThingAction) return;

			if(sectorlabels != null)
			{
				foreach(TextLabel[] larr in sectorlabels.Values)
					foreach(TextLabel l in larr) l.Dispose();
			}

			sectorlabels = new Dictionary<Sector, TextLabel[]>();
			sectortexts = new Dictionary<Sector, string[]>();
			foreach(Sector s in General.Map.Map.Sectors)
			{
				if(s.Tag == 0) continue;

				string[] tagdescarr = new string[2];
				if(s.Tags.Count > 1)
				{
					string[] stags = new string[s.Tags.Count];
					for(int i = 0; i < s.Tags.Count; i++) stags[i] = s.Tags[i].ToString();
					tagdescarr[0] = "Tags " + string.Join(", ", stags);
					tagdescarr[1] = "T" + string.Join(",", stags);
				}
				else
				{
					tagdescarr[0] = "Tag " + s.Tag;
					tagdescarr[1] = "T" + s.Tag;
				}

				sectortexts.Add(s, tagdescarr);

				TextLabel[] larr = new TextLabel[s.Labels.Count];
				for(int i = 0; i < s.Labels.Count; i++)
				{
					TextLabel l = new TextLabel();
					l.TransformCoords = true;
					l.Location = s.Labels[i].position;
					l.AlignX = TextAlignmentX.Center;
					l.AlignY = TextAlignmentY.Middle;
					l.Color = General.Colors.InfoLine;
					l.BackColor = General.Colors.Background.WithAlpha(128);
					larr[i] = l;
				}

				sectorlabels.Add(s, larr);
			}
		}

		public override void UpdateSelectionInfo()
		{
			base.UpdateSelectionInfo();
			
			if(labels != null)
			{
				foreach(TextLabel l in labels.Values) l.Dispose();
			}

			ICollection<Thing> orderedselection = General.Map.Map.GetSelectedThings(true);
			labels = new Dictionary<Thing, TextLabel>(orderedselection.Count);

			if(orderedselection.Count > MAX_THING_LABELS) return;

			int index = 0;
			foreach(Thing thing in orderedselection)
			{
				TextLabel l = new TextLabel();
				l.TransformCoords = true;

				if(thing.FixedSize)
				{
					l.Location = thing.Position;
					l.AlignX = TextAlignmentX.Center;
					l.AlignY = TextAlignmentY.Middle;
				}
				else
				{
					l.Location = new Vector2D(thing.Position.x - thing.Size + 1, thing.Position.y + thing.Size - 1);
					l.AlignX = TextAlignmentX.Left;
					l.AlignY = TextAlignmentY.Top;
				}
				
				l.Color = (thing == highlighted ? General.Colors.Selection : General.Colors.Highlight);
				l.BackColor = General.Colors.Background.WithAlpha(192);
				l.Text = (++index).ToString();
				labels.Add(thing, l);
			}
		}

		private void UpdateHelperObjects()
		{
			persistenteventlines = LinksCollector.GetHelperShapes(General.Map.ThingsFilter.VisibleThings);

			dynamiclightshapes = LinksCollector.GetDynamicLightShapes(General.Map.ThingsFilter.VisibleThings, false);

			ambientsoundshapes = LinksCollector.GetAmbientSoundShapes(General.Map.ThingsFilter.VisibleThings, false);
		}

		#endregion

		#region ================== Actions

		[BeginAction("classiccopyproperties")]
		public void CopyProperties()
		{
			ICollection<Thing> sel = null;
			if(General.Map.Map.SelectedThingsCount > 0) sel = General.Map.Map.GetSelectedThings(true);
			else if(highlighted != null) sel = new List<Thing> { highlighted };

			if(sel != null)
			{
				BuilderPlug.Me.CopiedThingProps = new ThingProperties(General.GetByIndex(sel, 0));
				General.Interface.DisplayStatus(StatusType.Action, "Copied thing properties.");
			}
			else
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action requires highlight or selection!");
			}
		}

		[BeginAction("classicpasteproperties")]
		public void PasteProperties()
		{
			if(BuilderPlug.Me.CopiedThingProps != null)
			{
				ICollection<Thing> sel = null;
				if(General.Map.Map.SelectedThingsCount > 0) sel = General.Map.Map.GetSelectedThings(true);
				else if(highlighted != null) sel = new List<Thing> {highlighted};

				if(sel != null)
				{
					string rest = (sel.Count == 1 ? "a single thing" : sel.Count + " things");
					General.Map.UndoRedo.CreateUndo("Paste properties to " + rest);
					BuilderPlug.Me.CopiedThingProps.Apply(sel, false);
					foreach(Thing t in sel) t.UpdateConfiguration();
					General.Interface.DisplayStatus(StatusType.Action, "Pasted properties to " + rest + ".");
					
					General.Map.IsChanged = true;
					General.Map.ThingsFilter.Update();
					General.Interface.RefreshInfo();

					UpdateHelperObjects();

					General.Interface.RedrawDisplay();
				}
				else
				{
					General.Interface.DisplayStatus(StatusType.Warning, "This action requires highlight or selection!");
				}
			}
			else
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Copy thing properties first!");
			}
		}

		[BeginAction("classicpastepropertieswithoptions")]
		public void PastePropertiesWithOptions()
		{
			if(BuilderPlug.Me.CopiedThingProps != null)
			{
				ICollection<Thing> sel = null;
				if(General.Map.Map.SelectedThingsCount > 0) sel = General.Map.Map.GetSelectedThings(true);
				else if(highlighted != null) sel = new List<Thing> { highlighted };

				if(sel != null)
				{
					PastePropertiesOptionsForm form = new PastePropertiesOptionsForm();
					if(form.Setup(MapElementType.THING) && form.ShowDialog(General.Interface) == DialogResult.OK)
					{
						string rest = (sel.Count == 1 ? "a single thing" : sel.Count + " things");
						General.Map.UndoRedo.CreateUndo("Paste properties with options to " + rest);
						BuilderPlug.Me.CopiedThingProps.Apply(sel, true);
						foreach(Thing t in sel) t.UpdateConfiguration();
						General.Interface.DisplayStatus(StatusType.Action, "Pasted properties with options to " + rest + ".");

						General.Map.IsChanged = true;
						General.Map.ThingsFilter.Update();
						General.Interface.RefreshInfo();

						UpdateHelperObjects();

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
				General.Interface.DisplayStatus(StatusType.Warning, "Copy thing properties first!");
			}
		}

		[BeginAction("clearselection", BaseAction = true)]
		public void ClearSelection()
		{
			General.Map.Map.ClearAllSelected();

			General.Interface.DisplayStatus(StatusType.Selection, string.Empty);

			foreach(TextLabel l in labels.Values) l.Dispose();
			labels.Clear();

			General.Interface.RedrawDisplay();
		}
		
		[BeginAction("insertitem", BaseAction = true)]
		public void InsertThing()
		{
			if(mouseinside)
			{
				General.Map.UndoRedo.CreateUndo("Insert thing");
				Thing t = InsertThing(mousemappos);

				if(t == null)
				{
					General.Map.UndoRedo.WithdrawUndo();
					return;
				}
				
				if(BuilderPlug.Me.EditNewThing)
				{
					General.Interface.RedrawDisplay();
					General.Interface.ShowEditThings(new List<Thing> { t });
				}

				General.Interface.DisplayStatus(StatusType.Action, "Inserted a new thing.");

				General.Map.ThingsFilter.Update();

				UpdateHelperObjects();

				General.Interface.RedrawDisplay();
			}
		}

		private static Thing InsertThing(Vector2D pos)
		{
			if(pos.x < General.Map.Config.LeftBoundary || pos.x > General.Map.Config.RightBoundary ||
			   pos.y > General.Map.Config.TopBoundary || pos.y < General.Map.Config.BottomBoundary)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Failed to insert thing: outside of map boundaries.");
				return null;
			}

			Thing t = General.Map.Map.CreateThing();
			if(t != null)
			{
				General.Settings.ApplyDefaultThingSettings(t);
				t.Move(pos);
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
			}
			
			return t;
		}

		[BeginAction("deleteitem", BaseAction = true)]
		public void DeleteItem()
		{
			List<Thing> selected = new List<Thing>(General.Map.Map.GetSelectedThings(true));
			if((selected.Count == 0) && (highlighted != null) && !highlighted.IsDisposed) selected.Add(highlighted);
			
			if(selected.Count > 0)
			{
				if(selected.Count > 1)
				{
					General.Map.UndoRedo.CreateUndo("Delete " + selected.Count + " things");
					General.Interface.DisplayStatus(StatusType.Action, "Deleted " + selected.Count + " things.");
				}
				else
				{
					General.Map.UndoRedo.CreateUndo("Delete thing");
					General.Interface.DisplayStatus(StatusType.Action, "Deleted a thing.");
				}

				DeleteThings(selected);
				
				General.Map.IsChanged = true;
				General.Map.ThingsFilter.Update();

				UpdateHelperObjects();

				UpdateSelectionInfo();
				General.Interface.RedrawDisplay();

				OnMouseMove(new MouseEventArgs(MouseButtons.None, 0, (int)mousepos.x, (int)mousepos.y, 0));
			}
		}

		[BeginAction("thingaligntowall")]
		public void AlignThingsToWall() 
		{
			List<Thing> selected = new List<Thing>(General.Map.Map.GetSelectedThings(true));
			if((selected.Count == 0) && (highlighted != null) && !highlighted.IsDisposed) selected.Add(highlighted);

			if(selected.Count == 0) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action requires a selection!");
				return;
			}

			List<Thing> toAlign = new List<Thing>();
			foreach(Thing t in selected)
			{
				if(Thing.AlignableRenderModes.Contains(t.RenderMode)) toAlign.Add(t);
			}

			if(toAlign.Count == 0) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action only works for models or things with FLATSPRITE/WALLSPRITE flags!");
				return;
			}
 
			if(toAlign.Count > 1) 
			{
				General.Map.UndoRedo.CreateUndo("Align " + toAlign.Count + " things");
				General.Interface.DisplayStatus(StatusType.Action, "Aligned " + toAlign.Count + " things.");
			} 
			else 
			{
				General.Map.UndoRedo.CreateUndo("Align thing");
				General.Interface.DisplayStatus(StatusType.Action, "Aligned a thing.");
			}

			foreach(Thing t in toAlign) 
			{
				HashSet<Linedef> excludedLines = new HashSet<Linedef>();
				bool aligned;

				do
				{
					Linedef l = General.Map.Map.NearestLinedef(t.Position, excludedLines);
					aligned = Tools.TryAlignThingToLine(t, l);
					
					if(!aligned) 
					{
						excludedLines.Add(l);
						if(excludedLines.Count == General.Map.Map.Linedefs.Count) 
						{
							ThingTypeInfo tti = General.Map.Data.GetThingInfo(t.Type);
							General.ErrorLogger.Add(ErrorType.Warning, "Unable to align " + tti.Title + " (index " + t.Index + ") to any linedef!");
							aligned = true;
						}
					}
				} while(!aligned);
			}

			General.Map.IsChanged = true;

			General.Interface.RedrawDisplay();
		}

		[BeginAction("thinglookatcursor")]
		public void ThingPointAtCursor() 
		{
			List<Thing> selected = new List<Thing>(General.Map.Map.GetSelectedThings(true));
			if((selected.Count == 0) && (highlighted != null) && !highlighted.IsDisposed)
				selected.Add(highlighted);

			if(selected.Count == 0) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action requires a selection!");
				return;
			}

			if(!mousemappos.IsFinite()) 
			{
				awaitingMouseClick = true;
				General.Interface.DisplayStatus(StatusType.Warning, "Now click in the editing area!");
				return;
			}

			awaitingMouseClick = false;

			if(selected.Count > 1) 
			{
				General.Map.UndoRedo.CreateUndo("Rotate " + selected.Count + " things");
				General.Interface.DisplayStatus(StatusType.Action, "Rotated " + selected.Count + " things.");
			} 
			else 
			{
				General.Map.UndoRedo.CreateUndo("Rotate thing");
				General.Interface.DisplayStatus(StatusType.Action, "Rotated a thing.");
			}

			if(General.Interface.CtrlState)
			{ 
				foreach(Thing t in selected) 
				{
					ThingTypeInfo info = General.Map.Data.GetThingInfo(t.Type);
					if (info == null || info.FixedRotation == true)
						continue;

					int newangle = Angle2D.RealToDoom(Vector2D.GetAngle(mousemappos, t.Position) + Angle2D.PI);
					if(General.Map.Config.DoomThingRotationAngles) newangle = (newangle + 22) / 45 * 45;

					t.Rotate(newangle);
				}
			} 
			else
			{ 
				foreach(Thing t in selected) 
				{
					ThingTypeInfo info = General.Map.Data.GetThingInfo(t.Type);
					if (info == null || info.FixedRotation == true)
						continue;

					int newangle = Angle2D.RealToDoom(Vector2D.GetAngle(mousemappos, t.Position));
					if(General.Map.Config.DoomThingRotationAngles) newangle = (newangle + 22) / 45 * 45;

					t.Rotate(newangle);
				}
			}

			General.Interface.RedrawDisplay();
		}

		[BeginAction("rotateclockwise")]
		public void RotateCW() 
		{
			RotateThings(General.Map.Config.DoomThingRotationAngles ? -45 : -5);
		}

		[BeginAction("rotatecounterclockwise")]
		public void RotateCCW() 
		{
			RotateThings(General.Map.Config.DoomThingRotationAngles ? 45 : 5);
		}

		private void RotateThings(int increment) 
		{
			List<Thing> selected = new List<Thing>(General.Map.Map.GetSelectedThings(true));
			if(selected.Count == 0 && highlighted != null && !highlighted.IsDisposed)
				selected.Add(highlighted);

			if(selected.Count == 0) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action requires a selection!");
				return;
			}

			if(selected.Count > 1) 
			{
				General.Map.UndoRedo.CreateUndo("Rotate " + selected.Count + " things", this, UndoGroup.ThingAngleChange, CreateSelectionCRC(selected));
				General.Interface.DisplayStatus(StatusType.Action, "Rotated " + selected.Count + " things.");
			} 
			else 
			{
				General.Map.UndoRedo.CreateUndo("Rotate thing", this, UndoGroup.ThingAngleChange, CreateSelectionCRC(selected));
				General.Interface.DisplayStatus(StatusType.Action, "Rotated a thing.");
			}

			foreach(Thing t in selected)
			{
				int newangle = t.AngleDoom + increment;
				if(General.Map.Config.DoomThingRotationAngles) newangle = newangle / 45 * 45;
				t.Rotate(General.ClampAngle(newangle));
			}

			General.Interface.RedrawDisplay();
			General.Interface.RefreshInfo();
		}

		[BeginAction("filterselectedthings")]
		public void ShowFilterDialog() 
		{
			ICollection<Thing> selection = General.Map.Map.GetSelectedThings(true);

			if(selection.Count == 0) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action requires a selection!");
				return;
			}

			new FilterSelectedThingsForm(selection, this).ShowDialog();
		}

		[BeginAction("selectsimilar")]
		public void SelectSimilar() 
		{
			ICollection<Thing> selection = General.Map.Map.GetSelectedThings(true);

			if(selection.Count == 0) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action requires a selection!");
				return;
			}

			var form = new SelectSimilarElementOptionsPanel();
			if(form.Setup(this)) form.ShowDialog(General.Interface);
		}

		[BeginAction("smartgridtransform", BaseAction = true)]
		protected void SmartGridTransform()
		{
			if(General.Map.Map.SelectedThingsCount > 1)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Either nothing or exactly one thing must be selected");
				General.Interface.MessageBeep(MessageBeepType.Warning);
				return;
			}

			Thing thing = null;

			if (General.Map.Map.SelectedThingsCount == 1)
				thing = General.Map.Map.GetSelectedThings(true).First();
			else if (highlighted != null)
				thing = highlighted;

			if(thing != null)
			{
				General.Map.Grid.SetGridOrigin(thing.Position.x, thing.Position.y);
				General.Map.GridVisibilityChanged();
				General.Interface.RedrawDisplay();
			}
			else
			{
				General.Map.Grid.SetGridRotation(0.0);
				General.Map.Grid.SetGridOrigin(0, 0);
				General.Map.GridVisibilityChanged();
				General.Interface.RedrawDisplay();
			}
		}

		[BeginAction("changemapelementindex")]
		private void ChangeMapElementIndex()
		{
			List<Thing> selected = General.Map.Map.GetSelectedThings(true).ToList();
			if ((selected.Count == 0) && (highlighted != null) && !highlighted.IsDisposed) selected.Add(highlighted);
			if (selected.Count != 1)
			{
				General.ToastManager.ShowToast(ToastMessages.CHANGEMAPELEMENTINDEX, ToastType.WARNING, "Changing thing index failed", "You need to select or highlight exactly 1 thing.");
				return;
			}

			ChangeMapElementIndexForm f = new ChangeMapElementIndexForm("thing", selected[0].Index, General.Map.Map.Things.Count - 1);
			if (f.ShowDialog() == DialogResult.OK)
			{
				int newindex = f.GetNewIndex();
				int oldindex = selected[0].Index;
				General.Map.UndoRedo.CreateUndo("Change thing index");

				selected[0].ChangeIndex(newindex);

				General.ToastManager.ShowToast(ToastMessages.CHANGEMAPELEMENTINDEX, ToastType.INFO, "Successfully change thing index", $"Changed index of thing {oldindex} to {newindex}.");
			}
		}

		#endregion
	}
}
