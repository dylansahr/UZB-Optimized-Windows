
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
using CodeImp.DoomBuilder.BuilderModes.Interface;
using CodeImp.DoomBuilder.Windows;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.Actions;
using CodeImp.DoomBuilder.VisualModes;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.GZBuilder.Data;
using CodeImp.DoomBuilder.Types;
using CodeImp.DoomBuilder.Data;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	[EditMode(DisplayName = "Visual Mode",
			  SwitchAction = "gzdbvisualmode",
			  ButtonImage = "VisualMode.png",
			  ButtonOrder = 1,
			  ButtonGroup = "001_visual",
			  UseByDefault = true)]

	public class BaseVisualMode : VisualMode
	{
		#region ================== Constants
		private const long PICK_INTERVAL = 32;
		private const long PICK_INTERVAL_PAINT_SELECT = 10;
		private const long TEXTURE_COMPLETION_POLL_INTERVAL = 16;
		private const long TEXTURE_COMPLETION_IDLE_RESCAN_INTERVAL = 100;
		private const int TEXTURE_REFRESH_BUDGET_MS = 2;
		private const int TEXTURE_REFRESH_MAX_SURFACES = 512;
		private const int SPRING_BUILD_BUDGET_MS = 2;
		private const int SPRING_BUILD_MAX_PER_FRAME = 2;
		private const int ALIGNMENT_REFRESH_BUDGET_MS = 2;
		private const int RETAINED_REFRESH_BUDGET_MS = 4;
		private const int RETAINED_REFRESH_MAX_SECTORS_PER_FRAME = 4;
		private const int UNDO_VISIBLE_REFRESH_BUDGET_MS = 12;
		private const int UNDO_VISIBLE_REFRESH_MAX_SECTORS = 32;
		private const int SKYBOX_IDLE_REFRESH_INTERVAL_MS = 125;

		private const float GRAVITY = -0.06f;
		
		#endregion
		
		#region ================== Variables

		private Vector3D gravity;
		private double cameraflooroffset = 41.0;
		private double cameraceilingoffset = 10.0;
		
		private VisualPickResult target;
		private long lastpicktime;
		private long lastpickgeometryversion;
		private bool haslastpickview;
		private Vector3D lastpickposition;
		private Vector3D lastpickdirection;
		private PickingMode lastpickmode;
		private long lasttexturecompletionpolltime;
		private long lasttexturegeometryscantime;
		private long lasttexturecompletionversion = -1;
		private int pendingtexturescanremaining;
		private readonly Queue<VisualGeometry> pendingtexturegeometry;
		private readonly HashSet<VisualGeometry> pendingtexturegeometryset;
		private readonly HashSet<VisualSector> textureupdatedsectors;
		private bool locktarget;
		private bool useSelectionFromClassicMode;
		private readonly Timer selectioninfoupdatetimer;
		private readonly List<VisualVertex> rendervisualvertices;
		private readonly HashSet<Vertex> rendervisualvertexset;
		private long rendervisualverticesversion = -1;
		private bool slopehandlesdirty;
		private HashSet<Sector> invalidatedvisualthingsectors;
		private readonly Queue<Sidedef> pendingalignedsidedefs;
		private readonly HashSet<Sidedef> pendingalignedsidedefset;
		private bool alignmentrefreshactive;
		private long alignmentrefreshstart;
		private bool texturealignmentundoredo;
		private bool refreshingundo;
		private int textureeditbatchdepth;
		private bool usedtexturesupdatepending;
		private readonly HashSet<Sidedef> batchedtexturesides = new HashSet<Sidedef>();
		private bool batchedtexturepriority;
		private readonly Queue<Sector> pendingretainedsectors;
		private readonly HashSet<Sector> pendingretainedsectorset;
		private readonly Queue<Thing> pendingretainedthings;
		private readonly HashSet<Thing> pendingretainedthingset;
		private bool retainedrefreshactive;
		private long retainedrefreshstart;
		private int retainedrefreshinitialsectors;
		private int retainedrefreshinitialthings;
		private readonly HashSet<MapElement3D> pendingselectionrestore;
		private Sector undorefreshprioritysector;
		private readonly Thing[] skyboxviewpoints;
		private readonly Thing[] skyboxcenterpoints;
		private readonly Vector2D[] skyboxviewpointsectorpositions;
		private readonly bool[] skyboxviewpointsectorpositionsvalid;
		private readonly ToolStripLabel skyboxpreviewlabel;
		private readonly ToolStripComboBox skyboxpreviewselector;
		private readonly ToolStripLabel skyboxcenterpointlabel;
		private readonly ToolStripComboBox skyboxcenterpointselector;
		private int selectedskyboxid;
		private int selectedskyboxcenterpointid;
		private bool skyboxpreviewenabled;
		private bool updateskyboxselector;
		private bool skyboxselectorvisible;
		private bool hasskyboxframe;
		private long lastskyboxrendertime;
		private Vector3D lastskyboxcameraposition;
		private Vector3D lastskyboxcameratarget;
		private const int SKYBOX_CENTER_MATCH_VIEWPOINT = -2;
		private const int SKYBOX_CENTER_NONE = -1;

		private Dictionary<Sector, SectorData> sectordata;
		private Dictionary<Thing, ThingData> thingdata;
		private Dictionary<Vertex, VertexData> vertexdata;
		private long elementdatamapversion;
		private bool showinvisiblefofpreviews;
		private FOFRenderPreviewEventArgs fofrenderpreview;
		internal long ScriptGeometryVersion { get; private set; }
		private long textureeditbaseversion = -1;
		private readonly HashSet<Sector> vertexoffseteffectsectors;
		private MouseEventArgs lockedmousemoveargs;
		private MouseButtons lockedmousemovebuttons;
		
		private bool singleselection;
		
		private bool selectionchanged;
		private int lastundogroup;
		private VisualActionResult actionresult;
		private bool undocreated;

		private List<IVisualEventReceiver> selectedobjects;
		private readonly HashSet<BaseVisualGeometrySector> changedvisualsurfaces;

		private long springtrajectorysignature;
		private long springtrajectorymapversion;
		private long springtrajectorynextupdatetime;
		private readonly List<Thing> springtrajectorythings;
		private readonly HashSet<Thing> springtrajectorythingset;
		private readonly Dictionary<Thing, SRB2SpringTrajectoryResult> springtrajectorycache;
		private bool springtrajectoryreversegravity;
		private readonly Dictionary<Thing, VisualSpringHandle> springheighthandles;
		private readonly Dictionary<Thing, VisualSpringHandle> springlandinghandles;
		private VisualSpringHandle draggingspringheight;
		private double springheightdragz;
		private bool springheightdragundo;
		private Vector2D springdragpixels;
		private double springdragplanez;
		private readonly List<VisualBlockEntry> springtrajectoryblocks;
		private readonly List<Sector> springtrajectorysectors;
		private readonly HashSet<Linedef> springtrajectorylinedefs;
		
		private readonly List<ThingCopyData> copybuffer;
		private Type lasthighlighttype;

		protected bool paintselectpressed;
		protected Type paintselecttype = null;
		private IVisualEventReceiver lastpaintselectedobject1;
		private IVisualEventReceiver lastpaintselectedobject2;
		protected IVisualPickable highlighted;

		private struct SidedefAlignJob
		{
			public Sidedef sidedef;

			public double offsetx;
			public double scaleX;
			public double scaleY;

			private Sidedef controlside;
			public Sidedef controlSide
			{
				get
				{
					return controlside;
				}
				set
				{
					controlside = value;
					ceilingheight = (controlside.Index != sidedef.Index && controlside.Line.Args[1] == 0 ? controlside.Sector.FloorHeight : controlside.Sector.CeilHeight);
				}
			}

			private int ceilingheight;
			public int ceilingHeight { get { return ceilingheight; } }

			public bool forward;
		}
		
		#endregion
		
		#region ================== Properties

		public override object HighlightedObject
		{
			get
			{
				VisualGeometry vg = target.picked as VisualGeometry;
				if(vg != null)
				{
					if(vg.Sidedef != null) return vg.Sidedef;
					if(vg.Sector != null) return vg.Sector;
					return null;
				}
				VisualThing vt = target.picked as VisualThing;
				if(vt != null) return vt.Thing;

				return null;
			}
		}

		public object HighlightedTarget { get { return target.picked; } }
		public bool UseSelectionFromClassicMode { get { return useSelectionFromClassicMode; } }

		new public IRenderer3D Renderer { get { return renderer; } }
		
		public bool IsSingleSelection { get { return singleselection; } }
		public bool SelectionChanged { get { return selectionchanged; } set { selectionchanged |= value; } }

		public bool PaintSelectPressed { get { return paintselectpressed; } }
		public Type PaintSelectType { get { return paintselecttype; } set { paintselecttype = value; } }
		internal IVisualEventReceiver LastPaintSelectedObject1 { get { return lastpaintselectedobject1; } set { lastpaintselectedobject1 = value; } }
		internal IVisualEventReceiver LastPaintSelectedObject2 { get { return lastpaintselectedobject2; } set { lastpaintselectedobject2 = value; } }
		public IVisualPickable Highlighted { get { return highlighted; } }
		public Group3D SelectedGroup3D { get; internal set; }
		public Group3D LastSelectedGroup3D { get; internal set; }

		#endregion
		
		#region ================== Constructor / Disposer

		public BaseVisualMode()
		{
			this.gravity = new Vector3D(0.0f, 0.0f, 0.0f);
			this.selectedobjects = new List<IVisualEventReceiver>();
			this.changedvisualsurfaces = new HashSet<BaseVisualGeometrySector>();
			this.pendingtexturegeometry = new Queue<VisualGeometry>();
			this.pendingtexturegeometryset = new HashSet<VisualGeometry>();
			this.textureupdatedsectors = new HashSet<VisualSector>();
			this.springtrajectoryblocks = new List<VisualBlockEntry>(8);
			this.springtrajectorysectors = new List<Sector>(2);
			this.springtrajectorylinedefs = new HashSet<Linedef>();
			this.springtrajectorythings = new List<Thing>(8);
			this.springtrajectorythingset = new HashSet<Thing>();
			this.springtrajectorycache = new Dictionary<Thing, SRB2SpringTrajectoryResult>();
			this.springheighthandles = new Dictionary<Thing, VisualSpringHandle>();
			this.springlandinghandles = new Dictionary<Thing, VisualSpringHandle>();
			this.springtrajectorysignature = long.MinValue;
			this.springtrajectorymapversion = -1;
			this.springtrajectorynextupdatetime = 0;
			this.elementdatamapversion = -1;
			
			this.copybuffer = new List<ThingCopyData>();
			this.rendervisualvertices = new List<VisualVertex>();
			this.rendervisualvertexset = new HashSet<Vertex>();
			this.pendingalignedsidedefs = new Queue<Sidedef>();
			this.pendingalignedsidedefset = new HashSet<Sidedef>();
			this.pendingretainedsectors = new Queue<Sector>();
			this.pendingretainedsectorset = new HashSet<Sector>();
			this.pendingretainedthings = new Queue<Thing>();
			this.pendingretainedthingset = new HashSet<Thing>();
			this.pendingselectionrestore = new HashSet<MapElement3D>();
			this.skyboxviewpoints = new Thing[16];
			this.skyboxcenterpoints = new Thing[16];
			this.skyboxviewpointsectorpositions = new Vector2D[16];
			this.skyboxviewpointsectorpositionsvalid = new bool[16];
			this.selectedskyboxid = 0;
			this.selectedskyboxcenterpointid = SKYBOX_CENTER_MATCH_VIEWPOINT;
			this.skyboxpreviewenabled = true;
			this.skyboxpreviewlabel = new ToolStripLabel("Skybox view:");
			this.skyboxpreviewselector = new ToolStripComboBox
			{
				DropDownStyle = ComboBoxStyle.DropDownList,
				AutoSize = false,
				Width = 190,
				ToolTipText = "Choose the SRB2 skybox viewpoint tag to preview."
			};
			this.skyboxpreviewselector.SelectedIndexChanged += SkyboxPreviewSelectorOnSelectedIndexChanged;
			this.skyboxcenterpointlabel = new ToolStripLabel("Center:");
			this.skyboxcenterpointselector = new ToolStripComboBox
			{
				DropDownStyle = ComboBoxStyle.DropDownList,
				AutoSize = false,
				Width = 170,
				ToolTipText = "Choose a different skybox centerpoint tag, match the viewpoint tag, or use none."
			};
			this.skyboxcenterpointselector.SelectedIndexChanged += SkyboxCenterpointSelectorOnSelectedIndexChanged;
			this.vertexoffseteffectsectors = new HashSet<Sector>();
			this.slopehandlesdirty = true;
			this.selectioninfoupdatetimer = new Timer();
			selectioninfoupdatetimer.Interval = 100;
			selectioninfoupdatetimer.Tick += SelectioninfoupdatetimerOnTick;
			
			GC.SuppressFinalize(this);
		}

		public override void Dispose()
		{
			if(!isdisposed)
			{
				HideSkyboxSelector();
				selectioninfoupdatetimer.Dispose();
				rendervisualvertices.Clear();
				rendervisualvertexset.Clear();
				pendingalignedsidedefs.Clear();
				pendingalignedsidedefset.Clear();
				pendingretainedsectors.Clear();
				pendingretainedsectorset.Clear();
				pendingretainedthings.Clear();
				pendingretainedthingset.Clear();
				pendingselectionrestore.Clear();
				springtrajectorycache.Clear();
				renderer.SetHelperLines(null);
				skyboxpreviewselector.SelectedIndexChanged -= SkyboxPreviewSelectorOnSelectedIndexChanged;
				skyboxcenterpointselector.SelectedIndexChanged -= SkyboxCenterpointSelectorOnSelectedIndexChanged;
				skyboxpreviewselector.Dispose();
				skyboxpreviewlabel.Dispose();
				skyboxcenterpointselector.Dispose();
				skyboxcenterpointlabel.Dispose();
				
				base.Dispose();
			}
		}

		#endregion
		
		#region ================== Methods

		internal int CalculateBrightness(int level)
		{
			return renderer.CalculateBrightness(level);
		}

		private void RefreshSkyboxObjects()
		{
			hasskyboxframe = false;
			InvalidateSkyboxVisibility();
			Array.Clear(skyboxviewpoints, 0, skyboxviewpoints.Length);
			Array.Clear(skyboxcenterpoints, 0, skyboxcenterpoints.Length);
			Array.Clear(skyboxviewpointsectorpositionsvalid, 0, skyboxviewpointsectorpositionsvalid.Length);

			foreach(Thing thing in General.Map.Map.Things)
			{
				if(thing == null || thing.IsDisposed || thing.Type != 780 || thing.Tag < 0 || thing.Tag > 15) continue;
				if(thing.Args[0] == 0) skyboxviewpoints[thing.Tag] = thing;
				else skyboxcenterpoints[thing.Tag] = thing;
			}

			updateskyboxselector = true;
			skyboxpreviewselector.Items.Clear();
			skyboxcenterpointselector.Items.Clear();
			skyboxpreviewselector.Items.Add(new SkyboxPreviewChoice(-1, "Off (regular sky texture)"));
			skyboxcenterpointselector.Items.Add(new SkyboxPreviewChoice(SKYBOX_CENTER_MATCH_VIEWPOINT, "Match viewpoint tag"));
			skyboxcenterpointselector.Items.Add(new SkyboxPreviewChoice(SKYBOX_CENTER_NONE, "None"));
			int selectedindex = 0;
			int selectedcenterindex = (selectedskyboxcenterpointid == SKYBOX_CENTER_NONE ? 1 : 0);
			int firstviewpointid = -1;
			for(int id = 0; id < skyboxviewpoints.Length; id++)
			{
				Thing viewpoint = skyboxviewpoints[id];
				if(viewpoint != null)
				{
					if(firstviewpointid < 0) firstviewpointid = id;
					int index = skyboxpreviewselector.Items.Add(new SkyboxPreviewChoice(id,
						"Tag " + id + " — thing " + viewpoint.Index));
					if(skyboxpreviewenabled && id == selectedskyboxid) selectedindex = index;
				}

				Thing centerpoint = skyboxcenterpoints[id];
				if(centerpoint != null)
				{
					int index = skyboxcenterpointselector.Items.Add(new SkyboxPreviewChoice(id,
						"Tag " + id + " — thing " + centerpoint.Index));
					if(id == selectedskyboxcenterpointid) selectedcenterindex = index;
				}
			}

			if(selectedskyboxid < 0 || selectedskyboxid >= skyboxviewpoints.Length
				|| skyboxviewpoints[selectedskyboxid] == null)
			{
				selectedskyboxid = firstviewpointid;
				skyboxpreviewenabled = false;
				selectedindex = 0;
			}
			if(selectedskyboxcenterpointid >= 0
				&& (selectedskyboxcenterpointid >= skyboxcenterpoints.Length
					|| skyboxcenterpoints[selectedskyboxcenterpointid] == null))
			{
				selectedskyboxcenterpointid = SKYBOX_CENTER_MATCH_VIEWPOINT;
				selectedcenterindex = 0;
			}
			skyboxpreviewselector.SelectedIndex = selectedindex;
			skyboxcenterpointselector.SelectedIndex = selectedcenterindex;
			updateskyboxselector = false;

			bool hasviewpoint = skyboxpreviewselector.Items.Count > 1;
			if(hasviewpoint && !skyboxselectorvisible)
			{
				General.Interface.AddButton(skyboxpreviewlabel);
				General.Interface.AddButton(skyboxpreviewselector);
				General.Interface.AddButton(skyboxcenterpointlabel);
				General.Interface.AddButton(skyboxcenterpointselector);
				skyboxselectorvisible = true;
			}
			else if(!hasviewpoint)
			{
				HideSkyboxSelector();
			}
		}

		private Thing GetSpringTrajectoryThing()
		{
			if(draggingspringheight != null && !draggingspringheight.Spring.IsDisposed)
				return draggingspringheight.Spring;
			VisualSpringHandle targetedhandle = target.picked as VisualSpringHandle;
			if(targetedhandle != null && !targetedhandle.Spring.IsDisposed) return targetedhandle.Spring;
			BaseVisualThing targetthing = target.picked as BaseVisualThing;
			if(targetthing != null && SRB2SpringTrajectory.IsSpring(targetthing.Thing))
				return targetthing.Thing;

			foreach(IVisualEventReceiver selected in selectedobjects)
			{
				VisualSpringHandle selectedhandle = selected as VisualSpringHandle;
				if(selectedhandle != null && !selectedhandle.Spring.IsDisposed) return selectedhandle.Spring;
				BaseVisualThing selectedthing = selected as BaseVisualThing;
				if(selectedthing != null && SRB2SpringTrajectory.IsSpring(selectedthing.Thing))
					return selectedthing.Thing;
			}

			return null;
		}

		private Sector GetSpringTrajectorySector(Vector2D position)
		{
			return blockmap.GetSectorAt(position, springtrajectoryblocks,
				springtrajectorysectors, springtrajectorylinedefs);
		}

		private Plane GetSpringTrajectoryPlane(Sector sector, bool ceiling)
		{
			SectorData data = GetSectorData(sector);
			if(!data.Updated) data.Update();
			return ceiling ? data.Ceiling.plane : data.Floor.plane;
		}

		private double GetSpringContactZ(Thing spring)
		{
			VisualThing visual;
			if(!allthings.TryGetValue(spring, out visual) || visual == null) return double.NaN;
			ThingTypeInfo info = General.Map.Data.GetThingInfo(spring.Type);
			bool centered = info != null && info.CenterHitbox;
			if(spring.Type >= 558 && spring.Type <= 560)
				return visual.PositionV3.Z + (centered ? 0.0 : spring.Height * 0.5);
			return visual.PositionV3.Z + (spring.IsFlipped
				? (centered ? -spring.Height * 0.5 : 0.0)
				: (centered ? spring.Height * 0.5 : spring.Height));
		}

		internal void SpringHandleSelectionChanged()
		{
			springtrajectorysignature = long.MinValue;
			UpdateSelectionInfo();
			General.Interface.DisplayStatus(StatusType.Info,
				"Landing diamond: right-drag to rotate; Shift+right-drag to scale. Peak triangle: right-drag to set height; Shift disables height snapping.");
			General.Interface.RedrawDisplay();
		}

		internal void BeginSpringHeightDrag(VisualSpringHandle handle)
		{
			draggingspringheight = handle;
			springheightdragz = handle.Position.z;
			springheightdragundo = false;
			springdragpixels = new Vector2D();
			springdragplanez = handle.Position.z;
			LockTarget();
		}

		internal void EndSpringHeightDrag()
		{
			draggingspringheight = null;
			springheightdragundo = false;
			UnlockTarget();
		}

		internal bool ResetSpringScale(Thing spring)
		{
			if(!SRB2SpringTrajectory.CanResetObjectScale(spring)) return false;
			if(draggingspringheight != null && draggingspringheight.Spring == spring) EndSpringHeightDrag();
			CreateUndo("Reset spring scale");
			SRB2SpringTrajectory.ResetObjectScale(spring);
			General.Map.IsChanged = true;
			VisualThing visual;
			if(allthings.TryGetValue(spring, out visual) && visual is BaseVisualThing)
				((BaseVisualThing)visual).Rebuild();
			RefreshSpringHandleTrajectory(spring);
			SetActionResult("Spring scale reset to default (100%).");
			return true;
		}

		internal void ResetSpringScales()
		{
			EndSpringHeightDrag();
			PreAction(UndoGroup.None);
			HashSet<Thing> springs = GetSelectedSpringThings();
			int changed = 0;
			foreach(Thing spring in springs)
				if(ResetSpringScale(spring)) changed++;
			SetActionResult(changed > 0 ? "Reset " + changed
				+ (changed == 1 ? " spring" : " springs") + " to default scale (100%)."
				: springs.Count > 0 ? "Spring scale is already at its default (100%)."
				: "Select or highlight a spring to reset its scale.");
			UpdateSpringTrajectoryPreview();
			InvalidatePickTarget(true);
			PostAction(false, true);
			General.Interface.RedrawDisplay();
		}

		internal HashSet<Thing> GetSelectedSpringThings()
		{
			HashSet<Thing> springs = new HashSet<Thing>();
			foreach(IVisualEventReceiver receiver in GetSelectedObjects(false, false, true, false, false, true))
			{
				VisualSpringHandle handle = receiver as VisualSpringHandle;
				BaseVisualThing thing = receiver as BaseVisualThing;
				Thing spring = handle != null ? handle.Spring : (thing != null ? thing.Thing : null);
				if(SRB2SpringTrajectory.IsSpring(spring)) springs.Add(spring);
			}
			return springs;
		}

		internal void AdjustSpringHandleHeight(VisualSpringHandle handle, double targetz, bool createundo)
		{
			if(handle == null || handle.Spring == null || handle.Spring.IsDisposed) return;
			SRB2SpringTrajectoryResult trajectory;
			if(!springtrajectorycache.TryGetValue(handle.Spring, out trajectory) || trajectory == null) return;
			double contact = trajectory.Points[0].z + trajectory.RenderZOffset;
			double scale;
			if(!SRB2SpringTrajectory.TryGetHeightAdjustment(handle.Spring, targetz,
				GetSpringTrajectorySector, contact, out scale, BuilderPlug.Me.SpringGuideReverseGravity)) return;
			double oldscale = UniFields.GetFloat(handle.Spring.Fields, "mobjscale", 1.0);
			if(Math.Abs(scale - oldscale) < 0.0000005) return;
			if(createundo) CreateUndo("Adjust spring peak height");
			else if(!springheightdragundo)
			{
				General.Map.UndoRedo.CreateUndo("Adjust spring peak height");
				springheightdragundo = true;
			}
			Dictionary<Thing, double> scales = SRB2SpringTrajectory.GetObjectScales(handle.Spring, scale,
				createundo ? null : GetSelectedSpringThings());
			General.Map.IsChanged = true;
			foreach(KeyValuePair<Thing, double> resize in scales)
			{
				resize.Key.Fields.BeforeFieldsChange();
				UniFields.SetFloat(resize.Key.Fields, "mobjscale", resize.Value, 1.0);
				VisualThing visual;
				if(allthings.TryGetValue(resize.Key, out visual) && visual is BaseVisualThing)
					((BaseVisualThing)visual).Rebuild();
				RefreshSpringHandleTrajectory(resize.Key);
			}
			UpdateSpringTrajectoryPreview();
			General.Interface.RefreshInfo();
			General.Interface.ShowThingInfo(handle.Spring);
			General.Interface.RedrawDisplay();
		}

		public override void OnMouseInput(Vector2D delta)
		{
			if(draggingspringheight != null)
			{
				if(delta.GetLengthSq() < 0.000001) return;
				if(!draggingspringheight.IsHeightHandle)
				{
					springdragpixels += delta;
					Vector2D center = new Vector2D(General.Interface.Display.ClientSize.Width * 0.5,
						General.Interface.Display.ClientSize.Height * 0.5);
					Vector3D direction = renderer.DisplayToWorld(center + springdragpixels);
					if(Math.Abs(direction.z) < 0.0001) return;
					double fraction = (springdragplanez - General.Map.VisualCamera.Position.z) / direction.z;
					if(fraction <= 0.0) return;
					Vector2D point = General.Map.VisualCamera.Position + direction * fraction;
					bool allowscaling = General.Interface.ShiftState || (Control.ModifierKeys & Keys.Shift) != 0;
					if(allowscaling && General.Interface.SnapToGrid) point = General.Map.Grid.SnappedToGrid(point);
					AdjustSpringLandingHandle(draggingspringheight, point, allowscaling);
					return;
				}
				double distance = (draggingspringheight.Position - General.Map.VisualCamera.Position).GetLength();
				double unitsperpixel = Math.Max(0.1, distance / Math.Max(1, General.Interface.Display.ClientSize.Height));
				springheightdragz -= delta.y * unitsperpixel;
				bool free = !General.Interface.SnapToGrid || General.Interface.ShiftState
					|| (Control.ModifierKeys & Keys.Shift) != 0;
				double height = free ? springheightdragz
					: Math.Round(springheightdragz / General.Map.Grid.GridSizeF) * General.Map.Grid.GridSizeF;
				AdjustSpringHandleHeight(draggingspringheight, height, false);
				return;
			}
			base.OnMouseInput(delta);
		}

		private void AdjustSpringLandingHandle(VisualSpringHandle handle, Vector2D point, bool allowscaling)
		{
			int angle;
			double scale;
			if(!SRB2SpringTrajectory.TryGetHandleAdjustment(handle.Spring, point,
				GetSpringTrajectorySector, out angle, out scale, GetSpringTrajectoryPlane, allowscaling,
				BuilderPlug.Me.SpringGuideReverseGravity)) return;
			double oldscale = UniFields.GetFloat(handle.Spring.Fields, "mobjscale", 1.0);
			bool changescale = !double.IsNaN(scale) && Math.Abs(scale - oldscale) >= 0.0000005;
			if(handle.Spring.AngleDoom == angle && !changescale) return;
			if(!springheightdragundo)
			{
				General.Map.UndoRedo.CreateUndo("Adjust spring landing target");
				springheightdragundo = true;
			}
			HashSet<Thing> selected = GetSelectedSpringThings();
			Dictionary<Thing, int> rotations = SRB2SpringTrajectory.GetRotationAngles(handle.Spring, angle, selected);
			Dictionary<Thing, double> scales = SRB2SpringTrajectory.GetObjectScales(handle.Spring, scale, selected);
			foreach(KeyValuePair<Thing, int> rotation in rotations) rotation.Key.Rotate(rotation.Value);
			foreach(KeyValuePair<Thing, double> resize in scales)
			{
				resize.Key.Fields.BeforeFieldsChange();
				UniFields.SetFloat(resize.Key.Fields, "mobjscale", resize.Value, 1.0);
			}
			General.Map.IsChanged = true;
			HashSet<Thing> changed = new HashSet<Thing>(rotations.Keys);
			changed.UnionWith(scales.Keys);
			foreach(Thing spring in changed)
			{
				VisualThing visual;
				if(allthings.TryGetValue(spring, out visual) && visual is BaseVisualThing)
					((BaseVisualThing)visual).Rebuild();
				RefreshSpringHandleTrajectory(spring);
			}
			UpdateSpringTrajectoryPreview();
			General.Interface.RefreshInfo();
			General.Interface.ShowThingInfo(handle.Spring);
			General.Interface.RedrawDisplay();
		}

		private void RefreshSpringHandleTrajectory(Thing spring)
		{
			springtrajectorycache.Remove(spring);
			springtrajectorymapversion = General.Map.ChangeVersion;
			springtrajectorysignature = long.MinValue;
			InvalidatePickTarget(false);
		}

		private bool TryGetSpringTrajectoryFOFCollision(Sector sector,
			Vector3D from, Vector3D to, bool flipped, double playerheight,
			bool enteredsector, out Vector3D impact, out bool landing)
		{
			impact = new Vector3D();
			landing = false;
			if(sector == null || sector.IsDisposed || sectordata == null) return false;

			SectorData data = GetSectorData(sector);
			if(!data.Updated) data.Update();
			if(data.ExtraFloors.Count == 0) return false;

			const double epsilon = 0.01;
			double bestfraction = double.MaxValue;
			bool bestlanding = false;
			Vector3D bestimpact = new Vector3D();

			foreach(Effect3DFloor effect in data.ExtraFloors)
			{
				if(effect == null || !effect.BlocksPlayers
					|| effect.Floor == null || effect.Ceiling == null) continue;

				double floorfrom = effect.Floor.plane.GetZ(from);
				double ceilingfrom = effect.Ceiling.plane.GetZ(from);
				double floorto = effect.Floor.plane.GetZ(to);
				double ceilingto = effect.Ceiling.plane.GetZ(to);
				double topfrom = Math.Max(floorfrom, ceilingfrom);
				double bottomfrom = Math.Min(floorfrom, ceilingfrom);
				double topto = Math.Max(floorto, ceilingto);
				double bottomto = Math.Min(floorto, ceilingto);

				if(effect.BlocksFromBelow)
				{
					double gapfrom = bottomfrom - (from.z + playerheight);
					double gapto = bottomto - (to.z + playerheight);
					if(gapfrom >= -epsilon && gapto <= epsilon && gapto < gapfrom)
					{
						double denominator = gapfrom - gapto;
						double fraction = (Math.Abs(denominator) > 0.0001
							? gapfrom / denominator : 1.0);
						fraction = Math.Max(0.0, Math.Min(1.0, fraction));
						if(fraction < bestfraction)
						{
							Vector3D candidate = from + (to - from) * fraction;
							candidate.z = bottomfrom + (bottomto - bottomfrom) * fraction
								- playerheight;
							bestfraction = fraction;
							bestimpact = candidate;
							bestlanding = flipped;
						}
					}
				}

				if(effect.BlocksFromAbove)
				{
					double gapfrom = from.z - topfrom;
					double gapto = to.z - topto;
					if(gapfrom >= -epsilon && gapto <= epsilon && gapto < gapfrom)
					{
						double denominator = gapfrom - gapto;
						double fraction = (Math.Abs(denominator) > 0.0001
							? gapfrom / denominator : 1.0);
						fraction = Math.Max(0.0, Math.Min(1.0, fraction));
						if(fraction < bestfraction)
						{
							Vector3D candidate = from + (to - from) * fraction;
							candidate.z = topfrom + (topto - topfrom) * fraction;
							bestfraction = fraction;
							bestimpact = candidate;
							bestlanding = !flipped;
						}
					}
				}

				if(enteredsector && bestfraction == double.MaxValue
					&& to.z < topto - epsilon
					&& to.z + playerheight > bottomto + epsilon)
				{
					bestfraction = 1.0;
					bestimpact = to;
					bestlanding = false;
				}
			}

			if(bestfraction == double.MaxValue) return false;
			impact = bestimpact;
			landing = bestlanding;
			return true;
		}

		private bool TryGetSpringTrajectoryPreview(Thing spring, bool priority,
			long buildstart, ref int built, ref bool pending,
			out SRB2SpringTrajectoryResult trajectory)
		{
			if(springtrajectorycache.TryGetValue(spring, out trajectory)) return trajectory != null;
			if(!priority && (built >= SPRING_BUILD_MAX_PER_FRAME
				|| (built > 0 && (Stopwatch.GetTimestamp() - buildstart) * 1000L
					>= Stopwatch.Frequency * SPRING_BUILD_BUDGET_MS)))
			{
				pending = true;
				return false;
			}

			built++;
			SRB2SpringTrajectory.TryBuild(spring, GetSpringTrajectorySector,
				out trajectory, TryGetSpringTrajectoryFOFCollision, GetSpringTrajectoryPlane, GetSpringContactZ,
				BuilderPlug.Me.SpringGuideReverseGravity);
			springtrajectorycache[spring] = trajectory;
			if(trajectory != null && trajectory.HasHeightHandle)
			{
				VisualSpringHandle handle;
				if(!springheighthandles.TryGetValue(spring, out handle))
					springheighthandles[spring] = handle = new VisualSpringHandle(this, spring);
				handle.Update(trajectory);
			}
			if(trajectory != null && trajectory.HasDirectionHandle)
			{
				VisualSpringHandle handle;
				if(!springlandinghandles.TryGetValue(spring, out handle))
					springlandinghandles[spring] = handle = new VisualSpringHandle(this, spring, false);
				handle.Update(trajectory);
			}
			return trajectory != null;
		}

		internal void OnSpringGuideGravityChanged()
		{
			springtrajectoryreversegravity = BuilderPlug.Me.SpringGuideReverseGravity;
			EndSpringHeightDrag();
			foreach(KeyValuePair<Thing, VisualSpringHandle> entry in springheighthandles.ToArray())
			{
				if(!entry.Key.IsDisposed && entry.Key.IsFlipped == BuilderPlug.Me.SpringGuideReverseGravity) continue;
				entry.Value.Selected = false;
				RemoveSelectedObject(entry.Value);
				springheighthandles.Remove(entry.Key);
				if(target.picked == entry.Value)
				{
					target = new VisualPickResult();
					highlighted = null;
				}
			}
			springtrajectorymapversion = -1;
			OnSpringGuidesVisibilityChanged();
			UpdateSelectionInfo();
		}

		internal void OnSpringGuidesVisibilityChanged()
		{
			if(!BuilderPlug.Me.ShowSpringGuides)
			{
				EndSpringHeightDrag();
				foreach(IVisualEventReceiver selected in selectedobjects.ToArray())
				{
					VisualSpringHandle handle = selected as VisualSpringHandle;
					if(handle == null) continue;
					handle.Selected = false;
					RemoveSelectedObject(selected);
				}
				if(lastpaintselectedobject1 is VisualSpringHandle) lastpaintselectedobject1 = null;
				if(lastpaintselectedobject2 is VisualSpringHandle) lastpaintselectedobject2 = null;
				if(target.picked is VisualSpringHandle)
				{
					target = new VisualPickResult();
					highlighted = null;
				}
				springtrajectorythings.Clear();
				springtrajectorythingset.Clear();
				renderer.SetHelperLines(null);
				UpdateSelectionInfo();
			}
			springtrajectorysignature = long.MinValue;
			springtrajectorynextupdatetime = 0;
			if(BuilderPlug.Me.ShowSpringGuides) UpdateSpringTrajectoryPreview();
			InvalidatePickTarget(true);
		}

		private void UpdateSpringTrajectoryPreview()
		{
			if(!BuilderPlug.Me.ShowSpringGuides) return;
			if(springtrajectoryreversegravity != BuilderPlug.Me.SpringGuideReverseGravity)
			{
				OnSpringGuideGravityChanged();
				return;
			}
			long mapversion = General.Map.ChangeVersion;
			long now = Stopwatch.GetTimestamp();
			if(mapversion != springtrajectorymapversion)
			{
				springtrajectorymapversion = mapversion;
				springtrajectorysignature = long.MinValue;
				springtrajectorycache.Clear();
			}
			else if(springtrajectorysignature != long.MinValue
				&& now < springtrajectorynextupdatetime) return;

			springtrajectorynextupdatetime = now + Math.Max(1L, Stopwatch.Frequency / 4L);
			springtrajectorythings.Clear();
			springtrajectorythingset.Clear();
			Thing focused = GetSpringTrajectoryThing();
			if(focused != null && !General.Map.ThingsFilter.IsThingVisible(focused)) focused = null;
			Vector3D cameraposition = General.Map.VisualCamera.Position;
			double viewdistance = Math.Max(256.0, General.Settings.ViewDistance * 1.05);
			double viewdistancesq = viewdistance * viewdistance;
			int built = 0;
			bool pending = false;
			long buildstart = Stopwatch.GetTimestamp();

			if(SRB2SpringTrajectory.IsSpring(focused))
			{
				SRB2SpringTrajectoryResult trajectory;
				if(TryGetSpringTrajectoryPreview(focused, true, buildstart, ref built,
					ref pending, out trajectory) && springtrajectorythingset.Add(focused))
					springtrajectorythings.Add(focused);
			}

			foreach(VisualThing visualthing in visiblethings)
			{
				Thing spring = visualthing.Thing;
				if(!SRB2SpringTrajectory.IsSpring(spring)) continue;

				SRB2SpringTrajectoryResult trajectory;
				if(!TryGetSpringTrajectoryPreview(spring, false, buildstart, ref built,
					ref pending, out trajectory)) continue;

				if(springtrajectorythingset.Add(spring)) springtrajectorythings.Add(spring);
			}

			foreach(KeyValuePair<Thing, SRB2SpringTrajectoryResult> entry in springtrajectorycache)
			{
				Thing spring = entry.Key;
				if(spring == null || spring.IsDisposed || springtrajectorythingset.Contains(spring)
					|| !General.Map.ThingsFilter.IsThingVisible(spring)) continue;
				if(IsSpringTrajectoryWithinView(entry.Value, cameraposition, viewdistancesq)
					&& springtrajectorythingset.Add(spring)) springtrajectorythings.Add(spring);
			}

			if(pending)
				springtrajectorynextupdatetime = now + Math.Max(1L, Stopwatch.Frequency / 60L);

			springtrajectorythings.Sort((left, right) => left.Index.CompareTo(right.Index));

			long signature = 17;
			unchecked
			{
				foreach(Thing spring in springtrajectorythings)
					signature = signature * 31 + spring.Index;
				signature = signature * 31 + (focused != null ? focused.Index : -1);
			}
			if(signature == springtrajectorysignature) return;
			springtrajectorysignature = signature;

			List<Line3D> lines = new List<Line3D>();
			int maxsegments = (springtrajectorythings.Count > 64 ? 6
				: springtrajectorythings.Count > 24 ? 8
				: springtrajectorythings.Count > 8 ? 12 : 18);
			foreach(Thing spring in springtrajectorythings)
			{
				SRB2SpringTrajectoryResult trajectory;
				if(!springtrajectorycache.TryGetValue(spring, out trajectory) || trajectory == null) continue;

				VisualSpringHandle handle;
				PixelColor heightcolor = springheighthandles.TryGetValue(spring, out handle)
					&& (handle.Selected || object.ReferenceEquals(target.picked, handle))
					? General.Colors.Highlight : new PixelColor(255, 80, 225, 255);
				PixelColor landingcolor = springlandinghandles.TryGetValue(spring, out handle)
					&& (handle.Selected || object.ReferenceEquals(target.picked, handle))
					? General.Colors.Highlight : new PixelColor(255, 255, 255, 255);
				lines.AddRange(SRB2SpringTrajectory.Create3DLines(trajectory,
					spring == focused ? 24 : maxsegments,
					trajectory.Kind == SRB2SpringKind.Vertical ? heightcolor : landingcolor));
				if(trajectory.Kind == SRB2SpringKind.Diagonal)
					lines.AddRange(SRB2SpringTrajectory.CreateHeightHandleLines(trajectory, heightcolor));
			}
			renderer.SetHelperLines(lines.Count > 0 ? lines : null);
		}

		private static bool IsSpringTrajectoryWithinView(SRB2SpringTrajectoryResult trajectory,
			Vector3D cameraposition, double viewdistancesq)
		{
			if(trajectory == null) return false;
			double zoffset = trajectory.RenderZOffset;
			foreach(Vector3D point in trajectory.Points)
			{
				double dx = point.x - cameraposition.x;
				double dy = point.y - cameraposition.y;
				double dz = point.z + zoffset - cameraposition.z;
				if(dx * dx + dy * dy + dz * dz <= viewdistancesq) return true;
			}
			return false;
		}

		private void HideSkyboxSelector()
		{
			if(!skyboxselectorvisible) return;
			General.Interface.RemoveButton(skyboxpreviewselector);
			General.Interface.RemoveButton(skyboxpreviewlabel);
			General.Interface.RemoveButton(skyboxcenterpointselector);
			General.Interface.RemoveButton(skyboxcenterpointlabel);
			skyboxselectorvisible = false;
		}

		internal int[] GetFOFRenderArguments(Linedef linedef, out bool hideWaterPlanes)
		{
			hideWaterPlanes = false;
			if(fofrenderpreview == null || !fofrenderpreview.Arguments.TryGetValue(linedef, out int[] arguments))
				return linedef.Args;

			hideWaterPlanes = fofrenderpreview.HideWaterPlanes;
			return arguments;
		}

		internal void ClearFOFRenderPreview()
		{
			SetFOFRenderPreview(null, false);
		}

		private void SetFOFRenderPreview(FOFRenderPreviewEventArgs preview, bool redraw)
		{
			if(preview == null && fofrenderpreview == null) return;

			var changed = new HashSet<Linedef>();
			if(fofrenderpreview != null) changed.UnionWith(fofrenderpreview.Arguments.Keys);
			if(preview != null) changed.UnionWith(preview.Arguments.Keys);
			fofrenderpreview = preview;
			RefreshFOFPreview(floor => changed.Contains(floor.Linedef), redraw);
		}

		private void RefreshInvisibleFOFPreview(IEnumerable<Linedef> controllines)
		{
			if(controllines == null) return;

			HashSet<Linedef> controls = new HashSet<Linedef>(controllines.Where(line =>
				line != null && !line.IsDisposed));
			if(controls.Count > 0)
				RefreshFOFPreview(floor => controls.Contains(floor.Linedef), true);
		}

		private void ApplyInvisibleFOFPreviewVisibility(bool redraw)
		{
			bool show = General.Settings.ShowSRB2InvisibleFOFPreviews;
			if(showinvisiblefofpreviews == show) return;
			showinvisiblefofpreviews = show;

			RefreshFOFPreview(floor => floor.UsesInvisiblePreview && !floor.Linedef.IsDisposed
				&& floor.Linedef.GetSRB2InvisibleFOFPreviewAlpha() > 0, redraw);
		}

		private void RefreshFOFPreview(Func<Effect3DFloor, bool> affectsfloor, bool redraw)
		{
			if(sectordata == null || allsectors == null) return;

			List<Sector> affectedtargets = new List<Sector>();
			foreach(KeyValuePair<Sector, SectorData> pair in sectordata)
			{
				if(pair.Key == null || pair.Key.IsDisposed || pair.Value == null) continue;
				foreach(Effect3DFloor floor in pair.Value.ExtraFloors)
				{
					if(!affectsfloor(floor)) continue;
					affectedtargets.Add(pair.Key);
					break;
				}
			}

			if(affectedtargets.Count == 0) return;
			ResetChangedVisualSurfaces();
			foreach(Sector targetsector in affectedtargets)
				sectordata[targetsector].UpdateForced();

			HashSet<Sector> affectedvisualsectors = new HashSet<Sector>(affectedtargets);
			foreach(Sector targetsector in affectedtargets)
			{
				foreach(Sidedef side in targetsector.Sidedefs)
				{
					if(side != null && !side.IsDisposed && side.Other != null
						&& side.Other.Sector != null && !side.Other.Sector.IsDisposed)
						affectedvisualsectors.Add(side.Other.Sector);
				}
			}

			List<VisualSector> rebuiltsectors = new List<VisualSector>();
			foreach(Sector affectedsector in affectedvisualsectors)
			{
				VisualSector visualsector;
				if(allsectors.TryGetValue(affectedsector, out visualsector) && visualsector != null)
				{
					BaseVisualSector sector = visualsector as BaseVisualSector;
					if(sector != null)
					{
						sector.Rebuild();
						rebuiltsectors.Add(sector);
					}
				}
			}

			if(rebuiltsectors.Count == 0) return;

			RefreshVisibleSectorGeometry(rebuiltsectors);
			hasskyboxframe = false;
			InvalidatePickTarget(redraw);
			if(redraw)
			{
				ShowTargetInfo();
				General.Interface.RedrawDisplay();
			}
		}

		private void SkyboxPreviewSelectorOnSelectedIndexChanged(object sender, EventArgs e)
		{
			if(updateskyboxselector) return;
			SkyboxPreviewChoice choice = skyboxpreviewselector.SelectedItem as SkyboxPreviewChoice;
			if(choice == null) return;
			if(choice.Id < 0)
			{
				skyboxpreviewenabled = false;
			}
			else
			{
				selectedskyboxid = choice.Id;
				skyboxpreviewenabled = true;
			}
			hasskyboxframe = false;
			InvalidateSkyboxVisibility();
			General.Interface.RedrawDisplay();
		}

		private void SkyboxCenterpointSelectorOnSelectedIndexChanged(object sender, EventArgs e)
		{
			if(updateskyboxselector) return;
			SkyboxPreviewChoice choice = skyboxcenterpointselector.SelectedItem as SkyboxPreviewChoice;
			if(choice == null) return;
			selectedskyboxcenterpointid = choice.Id;
			hasskyboxframe = false;
			InvalidateSkyboxVisibility();
			General.Interface.RedrawDisplay();
		}

		private void SetSkyboxPreviewSelection(int id, bool enabled)
		{
			if(enabled && (id < 0 || id >= skyboxviewpoints.Length || skyboxviewpoints[id] == null)) enabled = false;
			if(id >= 0 && id < skyboxviewpoints.Length && skyboxviewpoints[id] != null) selectedskyboxid = id;
			skyboxpreviewenabled = enabled;
			hasskyboxframe = false;
			InvalidateSkyboxVisibility();

			updateskyboxselector = true;
			int wantedid = (enabled ? selectedskyboxid : -1);
			for(int i = 0; i < skyboxpreviewselector.Items.Count; i++)
			{
				SkyboxPreviewChoice choice = skyboxpreviewselector.Items[i] as SkyboxPreviewChoice;
				if(choice != null && choice.Id == wantedid)
				{
					skyboxpreviewselector.SelectedIndex = i;
					break;
				}
			}
			updateskyboxselector = false;
			General.Interface.RedrawDisplay();
		}

		private void SetSkyboxCenterpointSelection(int id)
		{
			if(id >= 0 && (id >= skyboxcenterpoints.Length || skyboxcenterpoints[id] == null))
				id = SKYBOX_CENTER_MATCH_VIEWPOINT;

			selectedskyboxcenterpointid = id;
			hasskyboxframe = false;
			InvalidateSkyboxVisibility();

			updateskyboxselector = true;
			for(int i = 0; i < skyboxcenterpointselector.Items.Count; i++)
			{
				SkyboxPreviewChoice choice = skyboxcenterpointselector.Items[i] as SkyboxPreviewChoice;
				if(choice != null && choice.Id == id)
				{
					skyboxcenterpointselector.SelectedIndex = i;
					break;
				}
			}
			updateskyboxselector = false;
			General.Interface.RedrawDisplay();
		}

		private string GetSkyboxPreviewDescription(int id)
		{
			Thing viewpoint = (id >= 0 && id < skyboxviewpoints.Length ? skyboxviewpoints[id] : null);
			Thing centerpoint = GetSelectedSkyboxCenterpoint(id);
			if(viewpoint == null) return "No skybox viewpoints are available.";
			int centerid = (selectedskyboxcenterpointid == SKYBOX_CENTER_MATCH_VIEWPOINT
				? id : selectedskyboxcenterpointid);
			return "Skybox viewpoint tag " + id + " (thing " + viewpoint.Index + ")"
				+ (centerpoint != null ? " with centerpoint tag " + centerid + " (thing " + centerpoint.Index + ")."
					: "; no centerpoint selected.");
		}

		private Thing GetSelectedSkyboxCenterpoint(int viewpointid)
		{
			int id = (selectedskyboxcenterpointid == SKYBOX_CENTER_MATCH_VIEWPOINT
				? viewpointid : selectedskyboxcenterpointid);
			if(id < 0 || id >= skyboxcenterpoints.Length) return null;
			Thing centerpoint = skyboxcenterpoints[id];
			return (centerpoint != null && !centerpoint.IsDisposed ? centerpoint : null);
		}

		private void CycleSkyboxPreview(int direction)
		{
			List<int> available = new List<int>(skyboxviewpoints.Length);
			for(int id = 0; id < skyboxviewpoints.Length; id++)
				if(skyboxviewpoints[id] != null) available.Add(id);

			if(available.Count == 0)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "No skybox viewpoints are available in this map.");
				return;
			}

			int index = (skyboxpreviewenabled ? available.IndexOf(selectedskyboxid) : (direction > 0 ? -1 : 0));
			index = (index + direction + available.Count) % available.Count;
			SetSkyboxPreviewSelection(available[index], true);
			General.Interface.DisplayStatus(StatusType.Info, GetSkyboxPreviewDescription(available[index]));
		}

		private void CycleSkyboxCenterpoint(int direction)
		{
			List<int> available = new List<int>(skyboxcenterpoints.Length);
			for(int id = 0; id < skyboxcenterpoints.Length; id++)
				if(skyboxcenterpoints[id] != null) available.Add(id);

			if(available.Count == 0)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "No skybox centerpoints are available in this map.");
				return;
			}

			int index = available.IndexOf(selectedskyboxcenterpointid);
			if(index < 0) index = (direction > 0 ? -1 : 0);
			index = (index + direction + available.Count) % available.Count;
			int selectedid = available[index];
			SetSkyboxCenterpointSelection(selectedid);
			Thing centerpoint = skyboxcenterpoints[selectedid];
			General.Interface.DisplayStatus(StatusType.Info,
				"Skybox centerpoint tag " + selectedid + " (thing " + centerpoint.Index + ").");
		}

		[BeginAction("toggleskyboxpreview")]
		public void ToggleSkyboxPreview()
		{
			if(skyboxpreviewenabled)
			{
				SetSkyboxPreviewSelection(selectedskyboxid, false);
				General.Interface.DisplayStatus(StatusType.Info, "Live skybox preview disabled.");
				return;
			}

			int id = selectedskyboxid;
			if(id < 0 || id >= skyboxviewpoints.Length || skyboxviewpoints[id] == null)
			{
				id = -1;
				for(int i = 0; i < skyboxviewpoints.Length; i++)
					if(skyboxviewpoints[i] != null) { id = i; break; }
			}

			if(id < 0)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "No skybox viewpoints are available in this map.");
				return;
			}

			SetSkyboxPreviewSelection(id, true);
			General.Interface.DisplayStatus(StatusType.Info, GetSkyboxPreviewDescription(id));
		}

		[BeginAction("cycleskyboxviewpoint")]
		public void CycleSkyboxViewpoint() { CycleSkyboxPreview(1); }

		[BeginAction("cycleskyboxcenterpoint")]
		public void CycleSkyboxCenterpoint() { CycleSkyboxCenterpoint(1); }

		[BeginAction("matchskyboxcenterpoint")]
		public void MatchSkyboxCenterpoint()
		{
			SetSkyboxCenterpointSelection(SKYBOX_CENTER_MATCH_VIEWPOINT);
			General.Interface.DisplayStatus(StatusType.Info,
				"Skybox centerpoint now matches the selected viewpoint tag.");
		}

		private double GetSkyboxThingZ(Thing thing, int skyboxid)
		{
			Vector2D currentposition = thing.Position;
			if(!skyboxviewpointsectorpositionsvalid[skyboxid]
				|| skyboxviewpointsectorpositions[skyboxid] != currentposition)
			{
				thing.DetermineSector(blockmap);
				skyboxviewpointsectorpositions[skyboxid] = currentposition;
				skyboxviewpointsectorpositionsvalid[skyboxid] = true;
			}
			ThingTypeInfo info = General.Map.Data.GetThingInfo(thing.Type);
			if(thing.AbsoluteZ || (info != null && info.AbsoluteZ) || thing.Sector == null)
				return thing.Position.z;

			return thing.Position.z + Sector.GetFloorPlane(thing.Sector).GetZ(thing.Position);
		}

		private static double ApplySkyboxScale(double value, int scale)
		{
			if(scale > 0) return value / scale;
			if(scale < 0) return value * -scale;
			return 0.0;
		}

		private bool TryGetSkyboxView(out Vector3D position, out Vector3D targetposition)
		{
			position = new Vector3D();
			targetposition = new Vector3D();
			if(!skyboxpreviewenabled) return false;
			if(selectedskyboxid < 0 || selectedskyboxid >= skyboxviewpoints.Length) return false;

			Thing viewpoint = skyboxviewpoints[selectedskyboxid];
			if(viewpoint == null || viewpoint.IsDisposed)
			{
				RefreshSkyboxObjects();
				viewpoint = (selectedskyboxid >= 0 ? skyboxviewpoints[selectedskyboxid] : null);
				if(viewpoint == null || viewpoint.IsDisposed) return false;
			}

			Vector3D camera = General.Map.VisualCamera.Position;
			position = new Vector3D(viewpoint.Position.x, viewpoint.Position.y, GetSkyboxThingZ(viewpoint, selectedskyboxid));
			double skyboxrotation = Angle2D.DegToRad(viewpoint.AngleDoom);
			Thing centerpoint = GetSelectedSkyboxCenterpoint(selectedskyboxid);
			if(centerpoint != null)
			{
				Vector2D offset = new Vector2D(
					ApplySkyboxScale(camera.x - centerpoint.Position.x, General.Map.Data.MapInfo.SkyboxScaleX),
					ApplySkyboxScale(camera.y - centerpoint.Position.y, General.Map.Data.MapInfo.SkyboxScaleY));
				offset = offset.GetRotated(skyboxrotation);
				position.x += offset.x;
				position.y += offset.y;
			}

			position.z += ApplySkyboxScale(camera.z, General.Map.Data.MapInfo.SkyboxScaleZ);
			double angle = General.Map.VisualCamera.AngleXY + skyboxrotation;
			Vector3D direction = Vector3D.FromAngleXYZ(angle, General.Map.VisualCamera.AngleZ) * 100.0;
			targetposition = position + direction;
			return true;
		}

		internal int CalculateBrightness(int level, Sidedef sd) 
		{
			return renderer.CalculateBrightness(level, sd);
		}
		
		internal void AddSelectedObject(IVisualEventReceiver obj)
		{
			selectedobjects.Add(obj);
			lastpaintselectedobject2 = lastpaintselectedobject1;
			lastpaintselectedobject1 = obj;
			selectionchanged = true;
			selectioninfoupdatetimer.Start();
		}
		
		internal void RemoveSelectedObject(IVisualEventReceiver obj)
		{
			selectedobjects.Remove(obj);
			if (obj == lastpaintselectedobject1)
			{
				lastpaintselectedobject1 = lastpaintselectedobject2;
				lastpaintselectedobject2 = null;
			}
			selectionchanged = true;
			selectioninfoupdatetimer.Start();
		}
		
		public void PreAction(int multiselectionundogroup)
		{
			textureeditbaseversion = General.Map.ChangeVersion;
			actionresult = new VisualActionResult();

			PickTargetUnlocked();

			if ((target.picked != null) && !target.picked.Selected && (BuilderPlug.Me.VisualModeClearSelection || (selectedobjects.Count == 0)))
			{
				singleselection = true;

				if(BuilderPlug.Me.VisualModeClearSelection && selectedobjects.Count > 0)
					ClearSelection();

				undocreated = false;
			}
			else
			{
				singleselection = false;
				
				if((lastundogroup != multiselectionundogroup) || (lastundogroup == UndoGroup.None) ||
				   (multiselectionundogroup == UndoGroup.None) || selectionchanged)
				{
					lastundogroup = multiselectionundogroup;
					undocreated = false;
				}
				else
				{
					undocreated = true;
				}
			}
		}

		private void PreActionNoChange()
		{
			actionresult = new VisualActionResult();
			singleselection = false;
			undocreated = false;
		}
		
		private void PostAction()
		{
			PostAction(true, true, false);
		}

		private void PostAction(bool updategeometry, bool updateinfo)
		{
			PostAction(updategeometry, updateinfo, false);
		}

		private void PostAction(bool updategeometry, bool updateinfo, bool forcevisibilityrefresh)
		{
			if(!string.IsNullOrEmpty(actionresult.displaystatus))
				General.Interface.DisplayStatus(StatusType.Action, actionresult.displaystatus);
			
			selectionchanged = false;

			if (singleselection && selectedobjects.Count > 0) ClearSelection();
			
			if(updategeometry)
			{
				UpdateChangedObjects();
				if(forcevisibilityrefresh)
				{
					DoCulling();
					PickTargetUnlocked();
				}
				ResetChangedVisualSurfaces();
				General.Interface.RedrawDisplay();
			}
			if(updateinfo)
			{
				General.Interface.RefreshInfo();
				ShowTargetInfo();
			}
		}

		internal void RefreshChangedGeometryImmediately()
		{
			UpdateChangedObjects();
			hasskyboxframe = false;
			ResetChangedVisualSurfaces();
			General.Interface.RedrawDisplay();
		}

		internal void UpdateVisualThingsInSector(Sector sector, bool rebuild)
		{
			if(sector == null || sector.IsDisposed) return;
			if(!rebuild && invalidatedvisualthingsectors != null && !invalidatedvisualthingsectors.Add(sector)) return;

			foreach(KeyValuePair<Thing, VisualThing> pair in allthings)
			{
				Thing thing = pair.Key;
				BaseVisualThing visualthing = pair.Value as BaseVisualThing;
				if(thing == null || thing.IsDisposed || visualthing == null || thing.Sector != sector) continue;

				if(rebuild)
					visualthing.Rebuild();
				else
					visualthing.Changed = true;
			}
		}

		internal void RegisterChangedVisualSurface(BaseVisualGeometrySector surface)
		{
			if(surface != null) changedvisualsurfaces.Add(surface);
		}

		private void ResetChangedVisualSurfaces()
		{
			foreach(BaseVisualGeometrySector surface in changedvisualsurfaces)
				surface.Changed = false;

			changedvisualsurfaces.Clear();
		}
		
		public void SetActionResult(VisualActionResult result)
		{
			actionresult = result;
		}

		public void SetActionResult(string displaystatus)
		{
			actionresult = new VisualActionResult {displaystatus = displaystatus};
		}
		
		public int CreateUndo(string description, int group, int grouptag)
		{
			if(!undocreated)
			{
				undocreated = true;

				if(singleselection)
					return General.Map.UndoRedo.CreateUndo(description, this, group, grouptag);
				return General.Map.UndoRedo.CreateUndo(description, this, UndoGroup.None, 0);
			}

			return 0;
		}

		public int CreateUndo(string description)
		{
			return CreateUndo(description, UndoGroup.None, 0);
		}

		private void RebuildSelectedObjectsList()
		{
			selectedobjects = new List<IVisualEventReceiver>();
			foreach(VisualSpringHandle handle in springheighthandles.Values)
				if(handle.Selected && !handle.Spring.IsDisposed) selectedobjects.Add(handle);
			foreach(VisualSpringHandle handle in springlandinghandles.Values)
				if(handle.Selected && !handle.Spring.IsDisposed) selectedobjects.Add(handle);
			foreach(KeyValuePair<Sector, VisualSector> vs in allsectors)
			{
				if(vs.Value != null)
				{
					BaseVisualSector bvs = (BaseVisualSector)vs.Value;
					if((bvs.Floor != null) && bvs.Floor.Selected) selectedobjects.Add(bvs.Floor);
					if((bvs.Ceiling != null) && bvs.Ceiling.Selected) selectedobjects.Add(bvs.Ceiling);
					
					if (bvs.ExtraFloors.Count > 0)
						foreach (VisualFloor vf in bvs.ExtraFloors)
							if (vf.Selected) selectedobjects.Add(vf);

					if (bvs.ExtraBackFloors.Count > 0)
						foreach (VisualFloor vf in bvs.ExtraBackFloors)
							if (vf.Selected) selectedobjects.Add(vf);

					if (bvs.ExtraCeilings.Count > 0)
						foreach (VisualCeiling vc in bvs.ExtraCeilings)
							if (vc.Selected) selectedobjects.Add(vc);

					if (bvs.ExtraBackCeilings.Count > 0)
						foreach (VisualCeiling vc in bvs.ExtraBackCeilings)
							if (vc.Selected) selectedobjects.Add(vc);

					foreach (Sidedef sd in vs.Key.Sidedefs)
					{
						List<VisualGeometry> sidedefgeos = bvs.GetSidedefGeometry(sd);
						foreach(VisualGeometry sdg in sidedefgeos)
						{
							if(sdg.Selected) selectedobjects.Add((IVisualEventReceiver)sdg);
						}
					}
				}
			}

			foreach(KeyValuePair<Thing, VisualThing> vt in allthings)
			{
				if(vt.Value != null)
				{
					BaseVisualThing bvt = (BaseVisualThing)vt.Value;
					if(bvt.Selected) selectedobjects.Add(bvt);
				}
			}

			if(General.Map.UDMF && General.Map.Config.VertexHeightSupport && General.Settings.GZShowVisualVertices)
			{
				foreach(KeyValuePair<Vertex, VisualVertexPair> pair in vertices) 
				{
					if(pair.Value.CeilingVertex.Selected)
						selectedobjects.Add((BaseVisualVertex)pair.Value.CeilingVertex);
					if(pair.Value.FloorVertex.Selected)
						selectedobjects.Add((BaseVisualVertex)pair.Value.FloorVertex);
				}
			}

			if (General.Map.UDMF)
			{
				foreach (KeyValuePair<Sector, List<VisualSlope>> kvp in allslopehandles)
				{
					foreach (BaseVisualSlope handle in kvp.Value)
						if (handle.Selected) selectedobjects.Add(handle);
				}
			}

			UpdateSelectionInfo();
		}

		internal BaseVisualSector CreateBaseVisualSector(Sector s)
		{
			EnsureVertexOffsetEffect(s);
			BaseVisualSector vs = new BaseVisualSector(this, s);
			allsectors.Add(s, vs);
			return vs;
		}

		protected override VisualSector CreateVisualSector(Sector s)
		{
			return CreateBaseVisualSector(s);
		}

		internal VisualSlope CreateVisualSlopeHandle(SectorLevel level, Sidedef sd, bool up)
		{
			VisualSidedefSlope handle = new VisualSidedefSlope(this, level, sd, up);

			if (!allslopehandles.ContainsKey(sd.Sector))
				allslopehandles.Add(sd.Sector, new List<VisualSlope>());

			if (!sidedefslopehandles.ContainsKey(sd.Sector))
				sidedefslopehandles.Add(sd.Sector, new List<VisualSlope>());

			allslopehandles[sd.Sector].Add(handle);
			sidedefslopehandles[sd.Sector].Add(handle);

			return handle;
		}

		internal VisualSlope CreateVisualSlopeHandle(SectorLevel level, Vertex v, Sector s, bool up)
		{
			VisualVertexSlope handle = new VisualVertexSlope(this, level, v, s, up);


			if (!allslopehandles.ContainsKey(s))
				allslopehandles.Add(s, new List<VisualSlope>());

			if (!vertexslopehandles.ContainsKey(s))
				vertexslopehandles.Add(s, new List<VisualSlope>());

			allslopehandles[s].Add(handle);
			vertexslopehandles[s].Add(handle);

			return handle;
		}

		protected override VisualThing CreateVisualThing(Thing t)
		{
			BaseVisualThing vt = new BaseVisualThing(this, t);
			return vt.Setup() ? vt : null;
		}

		internal BaseVisualSector GetBaseVisualSector(Sector s)
		{
			return GetVisualSector(s) as BaseVisualSector;
		}

		public void LockTarget()
		{
			locktarget = true;
		}
		
		public void UnlockTarget()
		{
			locktarget = false;
		}
		
		private void PickTargetUnlocked()
		{
			if(!locktarget) PickTarget();
		}

		private void InvalidatePickTarget(bool repicknow)
		{
			haslastpickview = false;
			if(repicknow) PickTargetUnlocked();
		}
		
		private void PickTarget()
		{
			Vector3D start = General.Map.VisualCamera.Position;
			Vector3D direction = PickingDir;
			long geometryversion = visiblegeometryversion;
			Vector3D delta = direction.GetFixedLength(General.Settings.ViewDistance * PICK_RANGE);
			VisualPickResult newtarget = PickObject(start, start + delta);
			if(BuilderPlug.Me.ShowSpringGuides && pickingmode == PickingMode.Default)
			{
				double closesthandle = 1.0;
				foreach(Thing spring in springtrajectorythings)
				{
					if(!General.Map.ThingsFilter.IsThingVisible(spring)) continue;
					VisualSpringHandle handle;
					double fraction = closesthandle;
					if(springheighthandles.TryGetValue(spring, out handle)
						&& handle.PickAccurate(start, start + delta, direction, ref fraction))
					{
						newtarget.picked = handle;
						newtarget.u_ray = fraction;
						newtarget.hitpos = handle.Position;
						closesthandle = fraction;
					}
					fraction = closesthandle;
					if(springlandinghandles.TryGetValue(spring, out handle)
						&& handle.PickAccurate(start, start + delta, direction, ref fraction))
					{
						newtarget.picked = handle;
						newtarget.u_ray = fraction;
						newtarget.hitpos = handle.Position;
						closesthandle = fraction;
					}
				}
			}
			VisualSlope pickedhandle = null;
			
			bool updateinfo = (newtarget.picked != target.picked);
			if(updateinfo && (newtarget.picked is VisualSpringHandle || target.picked is VisualSpringHandle))
				springtrajectorysignature = long.MinValue;

			if (updateinfo)
			{
				if (target.picked is VisualSlope)
				{
					List<VisualSlope> sph = new List<VisualSlope>();

					foreach (VisualSlope vs in usedslopehandles)
					{
						if(vs.SmartPivot && !(vs.Selected || vs.Pivot))
							sph.Add(vs);

						vs.SmartPivot = false;
					}

					foreach (VisualSlope vs in sph)
						usedslopehandles.Remove(vs);

					if (!((VisualSlope)target.picked).Selected && !((VisualSlope)target.picked).Pivot)
						usedslopehandles.Remove((VisualSlope)target.picked);
				}

				if(newtarget.picked is VisualSlope)
				{
					usedslopehandles.Add((VisualSlope)newtarget.picked);

					pickedhandle = ((VisualSlope)newtarget.picked);
				}
			}

			target = newtarget;

			if(!paintselectpressed)
			{
				if(target.picked is VisualGeometry)
					highlighted = (VisualGeometry)target.picked;
				else if(target.picked is VisualThing)
					highlighted = (VisualThing)target.picked;
				else
					highlighted = null;
			}

			VisualGeometry aimedgeometry = target.picked as VisualGeometry;
			if(aimedgeometry != null && aimedgeometry.Texture != null)
			{
				ImageData aimedtexture = aimedgeometry.Texture;
				aimedtexture.RequestImmediateLoad();
				if(aimedtexture.IsImageLoaded)
				{
					Texture uploadedtexture = General.Settings.ClassicRendering
						? aimedtexture.IndexedTexture : aimedtexture.Texture;
				}
			}

			if (pickedhandle != null)
			{
				VisualSlope handle = pickedhandle.GetSmartPivotHandle();
				if (handle != null)
				{
					handle.SmartPivot = true;
					usedslopehandles.Add(handle);
				}
			}

			if (updateinfo)
				ShowTargetInfo();

			lastpickposition = start;
			lastpickdirection = direction;
			lastpickmode = pickingmode;
			lastpickgeometryversion = geometryversion;
			lastpicktime = Clock.CurrentTime;
			haslastpickview = true;
		}

		private void RefreshPickBeforeDrawing()
		{
			if(locktarget) return;

			if(!haslastpickview || visiblegeometryversion != lastpickgeometryversion || pickingmode != lastpickmode)
			{
				PickTarget();
				return;
			}

			long interval = paintselectpressed ? PICK_INTERVAL_PAINT_SELECT : PICK_INTERVAL;
			if(Clock.CurrentTime - lastpicktime < interval) return;

			if(paintselectpressed || General.Map.VisualCamera.Position != lastpickposition || PickingDir != lastpickdirection)
				PickTarget();
		}

		public void ShowTargetInfo()
		{
			VisualSpringHandle springhandle = target.picked as VisualSpringHandle;
			if(springhandle != null)
			{
				General.Interface.ShowThingInfo(springhandle.Spring);
				return;
			}
			if(target.picked != null)
			{
				if(target.picked is VisualGeometry)
				{
					VisualGeometry pickedgeo = (VisualGeometry)target.picked;
					
					if(pickedgeo is BaseVisualGeometrySidedef)
					{
						BaseVisualGeometrySidedef pickedsidedef = (BaseVisualGeometrySidedef)pickedgeo;
						Linedef controlline = pickedsidedef.GetControlLinedef();
						Sidedef infoside = pickedsidedef.Sidedef;

						if(controlline != null && (infoside == null || infoside.Line != controlline))
							infoside = (controlline.Front != null ? controlline.Front : controlline.Back);

						General.Interface.ShowLinedefInfo(controlline, infoside, GetWallPegging(pickedsidedef));
					}
					else if(pickedgeo is BaseVisualGeometrySector)
					{
						BaseVisualGeometrySector pickedsector = (BaseVisualGeometrySector)pickedgeo;
						bool isceiling = (pickedsector is VisualCeiling);
						General.Interface.ShowSectorInfo(pickedsector.Level.sector, isceiling, !isceiling);
					}
					else
					{
						General.Interface.HideInfo();
					}
				} 
				else if(target.picked is VisualThing) 
				{ 
					VisualThing pickedthing = (VisualThing)target.picked;
					General.Interface.ShowThingInfo(pickedthing.Thing);
				} 
				else if(target.picked is VisualVertex)
				{
					VisualVertex pickedvert = (VisualVertex)target.picked;
					General.Interface.ShowVertexInfo(pickedvert.Vertex);
				}
			}
			else
			{
				General.Interface.HideInfo();
			}
		}
		
		internal void TrackPendingTexture(VisualGeometry geometry)
		{
			if(pendingtexturegeometryset.Add(geometry))
			{
				pendingtexturegeometry.Enqueue(geometry);
				pendingtexturescanremaining = pendingtexturegeometry.Count;
			}
		}

		internal void RefreshLoadedTextureGeometry(VisualGeometry geometry, bool present)
		{
			geometry.Sector.SetGeometryPresent(geometry, present);
			textureupdatedsectors.Add(geometry.Sector);
		}

		private void ProcessPendingTextureGeometry(long deltatime)
		{
			if(pendingtexturegeometry.Count == 0
				|| Clock.CurrentTime - lasttexturecompletionpolltime < TEXTURE_COMPLETION_POLL_INTERVAL) return;
			long completionversion = General.Map.Data.ImageLoadCompletionVersion;
			if(completionversion != lasttexturecompletionversion
				|| (pendingtexturescanremaining <= 0
					&& Clock.CurrentTime - lasttexturegeometryscantime >= TEXTURE_COMPLETION_IDLE_RESCAN_INTERVAL))
			{
				lasttexturecompletionversion = completionversion;
				pendingtexturescanremaining = pendingtexturegeometry.Count;
			}
			if(pendingtexturescanremaining <= 0) return;
			lasttexturecompletionpolltime = Clock.CurrentTime;
			lasttexturegeometryscantime = lasttexturecompletionpolltime;
			long start = Stopwatch.GetTimestamp();
			int count = Math.Min(TEXTURE_REFRESH_MAX_SURFACES,
				Math.Min(pendingtexturegeometry.Count, pendingtexturescanremaining));
			textureupdatedsectors.Clear();

			for(int i = 0; i < count; i++)
			{
				pendingtexturescanremaining--;
				VisualGeometry geometry = pendingtexturegeometry.Dequeue();
				pendingtexturegeometryset.Remove(geometry);
				VisualSector owner = geometry.Sector;
				VisualSector current;
				if(owner == null || owner.IsDisposed || owner.Sector == null || owner.Sector.IsDisposed
					|| !allsectors.TryGetValue(owner.Sector, out current)
					|| !object.ReferenceEquals(owner, current)) continue;
				BaseVisualSector currentsector = current as BaseVisualSector;
				if(currentsector == null || !currentsector.IsCurrentTextureSurface(geometry)) continue;

				BaseVisualGeometrySidedef wall = geometry as BaseVisualGeometrySidedef;
				BaseVisualGeometrySector flat = geometry as BaseVisualGeometrySector;
				if(wall != null)
				{
					if(wall.Sidedef == null || wall.Sidedef.IsDisposed) continue;
					wall.OnProcess(deltatime);
					if(wall.TextureLoadPending && pendingtexturegeometryset.Add(wall)) pendingtexturegeometry.Enqueue(wall);
				}
				else if(flat != null)
				{
					if(flat.Level == null || flat.Level.sector == null || flat.Level.sector.IsDisposed) continue;
					flat.OnProcess(deltatime);
					if(flat.TextureLoadPending && pendingtexturegeometryset.Add(flat)) pendingtexturegeometry.Enqueue(flat);
				}

				if((Stopwatch.GetTimestamp() - start) * 1000L
					>= Stopwatch.Frequency * TEXTURE_REFRESH_BUDGET_MS) break;
			}

			if(textureupdatedsectors.Count > 0)
			{
				RefreshVisibleSectorGeometry(textureupdatedsectors);
				InvalidatePickTarget(true);
				hasskyboxframe = false;
			}
		}

		internal void UpdateChangedObjects()
		{
			List<VisualSector> rebuiltsectors = new List<VisualSector>();
			bool geometrychanged = false;
			foreach(KeyValuePair<Sector, VisualSector> vs in allsectors)
			{
				if(vs.Value != null)
				{
					BaseVisualSector bvs = (BaseVisualSector)vs.Value;
					if(bvs.Changed)
					{
						bvs.Rebuild();
						rebuiltsectors.Add(bvs);
						geometrychanged = true;

						if (allslopehandles.ContainsKey(vs.Key))
							foreach (VisualSlope handle in allslopehandles[vs.Key])
								handle.Update();
					}
				}
			}

			foreach(KeyValuePair<Thing, VisualThing> vt in allthings)
			{
				if(vt.Value != null)
				{
					BaseVisualThing bvt = (BaseVisualThing)vt.Value;
					if(bvt.Changed)
					{
						bvt.Rebuild();
						geometrychanged = true;
					}
				}
			}

			if(General.Map.UDMF && General.Map.Config.VertexHeightSupport)
			{
				foreach(KeyValuePair<Vertex, VisualVertexPair> pair in vertices)
					pair.Value.Update();
			}

			RefreshVisibleSectorGeometry(rebuiltsectors);
			if(geometrychanged)
			{
				InvalidatePickTarget(true);
				springtrajectorymapversion = -1;
			}

			if(General.Settings.GZShowEventLines)
				renderer.SetEventLines(General.Map.GetVisualEventLines(blockmap));
		}

		protected override void MoveSelectedThings(Vector2D direction, bool absoluteposition) 
		{
			List<VisualThing> visualthings = GetSelectedVisualThings(true);
			if(visualthings.Count == 0) return;

			PreAction(UndoGroup.ThingMove);

			Vector3D[] coords = new Vector3D[visualthings.Count];
			for(int i = 0; i < visualthings.Count; i++)
				coords[i] = visualthings[i].Thing.Position;

			Vector3D[] translatedcoords = TranslateCoordinates(coords, direction, absoluteposition);
			for(int i = 0; i < visualthings.Count; i++) 
			{
				BaseVisualThing t = (BaseVisualThing)visualthings[i];
				t.OnMove(translatedcoords[i]);
			}

			FillBlockMap();

			PostAction();
		}

		private static Vector3D[] TranslateCoordinates(Vector3D[] coordinates, Vector2D direction, bool absolutePosition) 
		{
			if(coordinates.Length == 0) return null;

			Vector3D[] translatedCoords = new Vector3D[coordinates.Length];

			if(!absolutePosition)
			{ 
				int camAngle = (int)Math.Round(Angle2D.RadToDeg(General.Map.VisualCamera.AngleXY));
				int sector = General.ClampAngle(camAngle - 45) / 90;
				direction = direction.GetRotated(sector * Angle2D.PIHALF);

				direction.x = Math.Round(direction.x, 6);
				direction.y = Math.Round(direction.y, 6);

				for (int i = 0; i < coordinates.Length; i++)
					translatedCoords[i] = coordinates[i] + new Vector3D(direction);

				return translatedCoords;
			}

			if(coordinates.Length == 1)
			{
				translatedCoords[0] = new Vector3D(direction.x, direction.y, coordinates[0].z);
				return translatedCoords;
			}

			double minX = coordinates[0].x;
			double maxX = minX;
			double minY = coordinates[0].y;
			double maxY = minY;

			for(int i = 1; i < coordinates.Length; i++) 
			{
				if(coordinates[i].x < minX)
					minX = coordinates[i].x;
				else if(coordinates[i].x > maxX)
					maxX = coordinates[i].x;

				if(coordinates[i].y < minY)
					minY = coordinates[i].y;
				else if(coordinates[i].y > maxY)
					maxY = coordinates[i].y;
			}

			Vector2D selectionCenter = new Vector2D(minX + (maxX - minX) / 2, minY + (maxY - minY) / 2);

			for(int i = 0; i < coordinates.Length; i++)
				translatedCoords[i] = new Vector3D(Math.Round(direction.x - (selectionCenter.x - coordinates[i].x)), Math.Round(direction.y - (selectionCenter.y - coordinates[i].y)), Math.Round(coordinates[i].z));

			return translatedCoords;
		}

		public override void UpdateSelectionInfo() 
		{
			int numWalls = 0;
			int numFloors = 0;
			int numCeilings = 0;
			int numThings = 0;
			int numVerts = 0;

			foreach(IVisualEventReceiver obj in selectedobjects) 
			{
				if(!obj.Selected) continue;

				if(obj is BaseVisualThing || obj is VisualSpringHandle) numThings++;
				else if(obj is BaseVisualVertex) numVerts++;
				else if(obj is VisualCeiling) numCeilings++;
				else if(obj is VisualFloor)	numFloors++;
				else if(obj is VisualMiddleSingle || obj is VisualMiddleDouble || obj is VisualLower || obj is VisualUpper || obj is VisualMiddle3D || obj is VisualMiddleBack)
					numWalls++;
			}

			List<string> results = new List<string>();
			if(numWalls > 0) results.Add(numWalls + (numWalls > 1 ? " sidedefs" : " sidedef"));
			if(numFloors > 0) results.Add(numFloors + (numFloors > 1 ? " floors" : " floor"));
			if(numCeilings > 0) results.Add(numCeilings + (numCeilings > 1 ? " ceilings" : " ceiling"));
			if(numThings > 0) results.Add(numThings + (numThings > 1 ? " things" : " thing"));
			if(numVerts > 0) results.Add(numVerts + (numVerts > 1 ? " vertices" : " vertex"));

			string result = string.Empty;
			if(results.Count > 0) 
			{
				result = string.Join(", ", results.ToArray());
				int pos = result.LastIndexOf(",", StringComparison.Ordinal);
				if(pos != -1) result = result.Remove(pos, 1).Insert(pos, " and");
				result += " selected.";
			}

			General.Interface.DisplayStatus(StatusType.Selection, result);
		}

		internal void StartRealtimeInterfaceUpdate(SelectionType selectiontype)
		{
			textureeditbaseversion = General.Map.ChangeVersion;
			switch(selectiontype)
			{
				case SelectionType.All:
				case SelectionType.Linedefs:
				case SelectionType.Sectors:
					General.Interface.OnEditFormValuesChanged += Interface_OnSectorEditFormValuesChanged;
					break;
				case SelectionType.Things:
					General.Interface.OnEditFormValuesChanged += Interface_OnThingEditFormValuesChanged;
					break;
				default:
					General.Interface.OnEditFormValuesChanged += Interface_OnEditFormValuesChanged;
					break;
			}
		}

		internal void StopRealtimeInterfaceUpdate(SelectionType selectiontype)
		{
			switch(selectiontype)
			{
				case SelectionType.All:
				case SelectionType.Linedefs:
				case SelectionType.Sectors:
					General.Interface.OnEditFormValuesChanged -= Interface_OnSectorEditFormValuesChanged;
					break;
				case SelectionType.Things:
					General.Interface.OnEditFormValuesChanged -= Interface_OnThingEditFormValuesChanged;
					break;
				default:
					General.Interface.OnEditFormValuesChanged -= Interface_OnEditFormValuesChanged;
					break;
			}
		}

		private List<VisualSidedefSlope> GetSlopeHandlePair()
		{
			List<VisualSidedefSlope> handles = GetSelectedSlopeHandles();

			if (handles.Count == 0 && HighlightedTarget is VisualSidedefSlope)
			{
				VisualSidedefSlope handle = (VisualSidedefSlope)((VisualSidedefSlope)HighlightedTarget).GetSmartPivotHandle();
				if (handle == null)
				{
					General.Interface.DisplayStatus(StatusType.Warning, "Couldn't find a smart pivot handle.");
					return handles;
				}

				handles.Add((VisualSidedefSlope)HighlightedTarget);
				handles.Add(handle);
			}
			else if (handles.Count == 1)
			{
				if (HighlightedTarget == handles[0] || !(HighlightedTarget is VisualSidedefSlope))
				{
					VisualSidedefSlope handle;

					if (HighlightedTarget is VisualSidedefSlope)
						handle = (VisualSidedefSlope)((VisualSidedefSlope)HighlightedTarget).GetSmartPivotHandle();
					else
						handle = (VisualSidedefSlope)(handles[0].GetSmartPivotHandle());

					if (handle == null)
					{
						General.Interface.DisplayStatus(StatusType.Warning, "Couldn't find a smart pivot handle.");
						return handles;
					}

					handles.Add(handle);
				}
				else
				{
					handles.Add((VisualSidedefSlope)HighlightedTarget);
				}
			}
			else if (handles.Count > 2)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Too many slope handles selected.");
				return handles;
			}
			else if (handles.Count != 2)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "No slope handles selected or highlighted.");
				return handles;
			}

			return handles;
		}

		private IVisualEventReceiver GetObjectByMapElement3D(MapElement3D element)
		{
			if(element == null || element.IsDisposed)
				return null;
			else if (element is Floor3D floor)
				return VisualSectorExists(floor.Sector) ? GetBaseVisualSector(floor.Sector).Floor : null;
			else if (element is Ceiling3D ceiling)
				return VisualSectorExists(ceiling.Sector) ? GetBaseVisualSector(ceiling.Sector).Ceiling : null;
			else if (element is Lower3D lower)
				return VisualSectorExists(lower.Sidedef.Sector)
					? GetBaseVisualSector(lower.Sidedef.Sector).GetSidedefParts(lower.Sidedef).lower : null;
			else if (element is Upper3D upper)
				return VisualSectorExists(upper.Sidedef.Sector)
					? GetBaseVisualSector(upper.Sidedef.Sector).GetSidedefParts(upper.Sidedef).upper : null;
			else if (element is Middle3D middle)
			{
				if(!VisualSectorExists(middle.Sidedef.Sector)) return null;
				var parts = GetBaseVisualSector(middle.Sidedef.Sector).GetSidedefParts(middle.Sidedef);
				if (parts.middlesingle != null)
					return parts.middlesingle;
				else
					return parts.middledouble;
			}
			else if (element is Vertex3D vertex)
				return GetVisualVertex(vertex.Vertex, vertex.IsFloor);
			else if (element is Thing3D thing)
			{
				VisualThing visualthing;
				return allthings.TryGetValue(thing.Thing, out visualthing)
					? visualthing as BaseVisualThing : null;
			}
			else if (element is ThreeDFloorBottom3D threedfloorbottom)
			{
				if(!VisualSectorExists(threedfloorbottom.Sector)) return null;
				var vs = GetBaseVisualSector(threedfloorbottom.Sector);
				return vs.ExtraFloors.Find(f => f.ExtraFloor.Linedef == threedfloorbottom.ControlLinedef);
			}
			else if (element is ThreeDFloorTop3D threedfloortop)
			{
				if(!VisualSectorExists(threedfloortop.Sector)) return null;
				var vs = GetBaseVisualSector(threedfloortop.Sector);
				return vs.ExtraCeilings.Find(f => f.ExtraFloor.Linedef == threedfloortop.ControlLinedef);
			}
			else if (element is ThreeDFloorSide3D threedfloorside)
			{
				if(!VisualSectorExists(threedfloorside.Sidedef.Sector)) return null;
				var vs = GetBaseVisualSector(threedfloorside.Sidedef.Sector);
				var parts = vs.GetSidedefParts(threedfloorside.Sidedef).middle3d;
				return parts.Find(p => p.GetControlLinedef() == threedfloorside.ControlLinedef);
			}
			if (element is SidedefSlope3D sideslope)
			{
				List<VisualSlope> handles;
				if(!sidedefslopehandles.TryGetValue(sideslope.Sidedef.Sector, out handles)) return null;
				return handles
					?.Find(s => {
						var ss = s as VisualSidedefSlope;
		
						return
							ss.Sidedef == sideslope.Sidedef &&
							ss.Level.extrafloor?.Linedef == sideslope.ControlLinedef &&
							ss.Level.type == (sideslope.IsFloor ? SectorLevelType.Floor : SectorLevelType.Ceiling);
					}) as VisualSidedefSlope;
			}
			else if (element is VertexSlope3D vertexslope)
			{
				List<VisualSlope> handles;
				if(!vertexslopehandles.TryGetValue(vertexslope.Sector, out handles)) return null;
				return handles
					?.Find(s => {
						var vs = s as VisualVertexSlope;

						return
							vs.Vertex == vertexslope.Vertex &&
							vs.Level.extrafloor?.Linedef == vertexslope.ControlLinedef &&
						vs.Level.type == (vertexslope.IsFloor ? SectorLevelType.Floor : SectorLevelType.Ceiling);
					}) as VisualVertexSlope;
			}
			else
				return null;
		}

		#endregion

		#region ================== Extended Methods

		internal SectorData GetSectorData(Sector s)
		{
			if(!sectordata.ContainsKey(s))
				sectordata[s] = new SectorData(this, s);
			
			return sectordata[s];
		}

		internal SectorData GetSectorDataEx(Sector s)
		{
			return (sectordata.ContainsKey(s) ? sectordata[s] : null);
		}

		internal ThingData GetThingData(Thing t)
		{
			if(!thingdata.ContainsKey(t))
				thingdata[t] = new ThingData(this, t);
			
			return thingdata[t];
		}

		internal VertexData GetVertexData(Vertex v) 
		{
			if(!vertexdata.ContainsKey(v))
				vertexdata[v] = new VertexData(this, v);
			return vertexdata[v];
		}

		internal BaseVisualVertex GetVisualVertex(Vertex v, bool floor) 
		{
			if(!vertices.ContainsKey(v))
				vertices.Add(v, new VisualVertexPair(new BaseVisualVertex(this, v, false), new BaseVisualVertex(this, v, true)));

			return (floor ? (BaseVisualVertex)vertices[v].FloorVertex : (BaseVisualVertex)vertices[v].CeilingVertex);
		}

		internal void UpdateVertexHandle(Vertex v)
		{
			if(!vertices.ContainsKey(v))
				vertices.Add(v, new VisualVertexPair(new BaseVisualVertex(this, v, false), new BaseVisualVertex(this, v, true)));
			else
				vertices[v].Changed = true;
		}

		private sealed class SkyboxPreviewChoice
		{
			public readonly int Id;
			private readonly string text;

			public SkyboxPreviewChoice(int id, string text)
			{
				Id = id;
				this.text = text;
			}

			public override string ToString() { return text; }
		}

		private void EnsureVertexOffsetEffect(Sector s)
		{
			if(!General.Settings.EnhancedRenderingEffects || !General.Map.UDMF || sectordata == null
				|| s == null || s.IsDisposed || s.Sidedefs.Count != 3) return;
			if(vertexoffseteffectsectors.Add(s)) GetSectorData(s).AddEffectVertexOffset();
		}

		private static void CopyTaggedSRB2Slope(Sector target, int tag,
			Dictionary<int, List<Sector>> tags, Dictionary<Sector, Sector> sources)
		{
			List<Sector> candidates;
			if(target == null || tag == 0 || sources.ContainsKey(target) || !tags.TryGetValue(tag, out candidates)) return;
			foreach(Sector candidate in candidates)
			{
				Sector source;
				if(!sources.TryGetValue(candidate, out source)) continue;
				sources[target] = source;
				return;
			}
		}

		private static void ShareSRB2Slope(Sector target, Sector from, Dictionary<Sector, Sector> sources)
		{
			Sector source;
			if(target != null && from != null && !sources.ContainsKey(target) && sources.TryGetValue(from, out source))
				sources[target] = source;
		}

		private void AddSRB2CopySlopes(Linedef line, Dictionary<int, List<Sector>> tags,
			Dictionary<Sector, Sector> floorsources, Dictionary<Sector, Sector> ceilingsources)
		{
			Sector front = line.Front != null ? line.Front.Sector : null;
			Sector back = line.Back != null ? line.Back.Sector : null;
			bool frontfloor = front != null && floorsources.ContainsKey(front);
			bool frontceiling = front != null && ceilingsources.ContainsKey(front);
			bool backfloor = back != null && floorsources.ContainsKey(back);
			bool backceiling = back != null && ceilingsources.ContainsKey(back);

			CopyTaggedSRB2Slope(front, line.Args[0], tags, floorsources);
			CopyTaggedSRB2Slope(front, line.Args[1], tags, ceilingsources);
			CopyTaggedSRB2Slope(back, line.Args[2], tags, floorsources);
			CopyTaggedSRB2Slope(back, line.Args[3], tags, ceilingsources);
			if((line.Args[4] & 1) != 0) ShareSRB2Slope(back, front, floorsources);
			if((line.Args[4] & 2) != 0) ShareSRB2Slope(front, back, floorsources);
			if((line.Args[4] & 4) != 0) ShareSRB2Slope(back, front, ceilingsources);
			if((line.Args[4] & 8) != 0) ShareSRB2Slope(front, back, ceilingsources);

			Sector floorsource, ceilingsource;
			if(front != null)
			{
				floorsources.TryGetValue(front, out floorsource);
				ceilingsources.TryGetValue(front, out ceilingsource);
				if((!frontfloor && floorsource != null) || (!frontceiling && ceilingsource != null))
					GetSectorData(front).AddEffectSRB2CopySlope(frontfloor ? null : floorsource, frontceiling ? null : ceilingsource);
			}
			if(back != null && back != front)
			{
				floorsources.TryGetValue(back, out floorsource);
				ceilingsources.TryGetValue(back, out ceilingsource);
				if((!backfloor && floorsource != null) || (!backceiling && ceilingsource != null))
					GetSectorData(back).AddEffectSRB2CopySlope(backfloor ? null : floorsource, backceiling ? null : ceilingsource);
			}
		}
		
		internal void RebuildElementData()
		{
			invalidatedvisualthingsectors = new HashSet<Sector>();
			try
			{
				RebuildElementDataCore();
			}
			finally
			{
				invalidatedvisualthingsectors = null;
			}
		}

		private void RebuildElementDataCore()
		{
			showinvisiblefofpreviews = General.Settings.ShowSRB2InvisibleFOFPreviews;
			springtrajectorymapversion = -1;
			HashSet<Sector> effectsectors = null;
			List<Linedef>[] slopelinedefpass = new List<Linedef>[] { new List<Linedef>(), new List<Linedef>() };
			List<VisualBlockEntry> vertexblocks = new List<VisualBlockEntry>(8);

			if (!General.Settings.EnhancedRenderingEffects)
			{
				if (sectordata != null && sectordata.Count > 0)
					effectsectors = new HashSet<Sector>(sectordata.Keys);
			}
			
			if (!General.Settings.EnhancedRenderingEffects)
			{
				if(vertices != null && vertices.Count > 0) 
				{
                    for (int i = 0; i < selectedobjects.Count; i++)
                    {
                        if (selectedobjects[i] is BaseVisualVertex)
                        {
                            RemoveSelectedObject(selectedobjects[i]);
                            i--;
                        }
                    }
				}
			}

			Dictionary<int, List<Sector>> sectortags = new Dictionary<int, List<Sector>>();
			Dictionary<int, List<Thing>> thingtags = new Dictionary<int, List<Thing>>();
			Dictionary<Sector, Sector> floorslopesources = new Dictionary<Sector, Sector>();
			Dictionary<Sector, Sector> ceilingslopesources = new Dictionary<Sector, Sector>();
			sectordata = new Dictionary<Sector, SectorData>(General.Map.Map.Sectors.Count);
			thingdata = new Dictionary<Thing, ThingData>(General.Map.Map.Things.Count);

			if(effectsectors != null) 
			{
				foreach(Sector s in effectsectors)
				{
					if(!VisualSectorExists(s)) continue;

					BaseVisualSector vs = GetBaseVisualSector(s);
					vs.UpdateSectorGeometry(true);
				}
			}

			if(General.Map.UDMF) 
			{
				vertexdata = new Dictionary<Vertex, VertexData>(General.Map.Map.Vertices.Count);
				vertices.Clear();
				vertexoffseteffectsectors.Clear();
			}

			if(!General.Settings.EnhancedRenderingEffects)
			{
				elementdatamapversion = General.Map.ChangeVersion;
				return;
			}
			
			foreach(Sector s in General.Map.Map.Sectors)
			{
				if(General.Map.UDMF)
				{
					if(s.FloorSlope.GetLengthSq() > 0 && !double.IsNaN(s.FloorSlopeOffset / s.FloorSlope.z)) floorslopesources[s] = s;
					if(s.CeilSlope.GetLengthSq() > 0 && !double.IsNaN(s.CeilSlopeOffset / s.CeilSlope.z)) ceilingslopesources[s] = s;
				}
				foreach(int tag in s.Tags)
				{
					if(tag == 0) continue;
					if(!sectortags.ContainsKey(tag)) sectortags[tag] = new List<Sector>();
					sectortags[tag].Add(s);
				}

				if (s.Sidedefs.Count == 3)
				{
					if(General.Map.UDMF)
					{
						bool hasflooroffset = false, hasceilingoffset = false;
						foreach(Sidedef sd in s.Sidedefs)
						{
							Vertex v = sd.IsFront ? sd.Line.End : sd.Line.Start;
							hasflooroffset |= !double.IsNaN(v.ZFloor);
							hasceilingoffset |= !double.IsNaN(v.ZCeiling);
						}

						if(hasflooroffset || hasceilingoffset) EnsureVertexOffsetEffect(s);
						if(hasflooroffset) floorslopesources[s] = s;
						if(hasceilingoffset) ceilingslopesources[s] = s;
					}
					List<Thing> slopeceilingthings = new List<Thing>(3);
					List<Thing> slopefloorthings = new List<Thing>(3);

					foreach (Sidedef sd in s.Sidedefs)
					{
						Vertex v = sd.IsFront ? sd.Line.End : sd.Line.Start;

						blockmap.GetBlocks(v.Position, vertexblocks);
						foreach (VisualBlockEntry block in vertexblocks)
						{
							foreach (Thing t in block.Things)
							{
								if ((Vector2D)t.Position == v.Position)
								{
									switch (t.Type)
									{
										case 1504: slopefloorthings.Add(t); break;
										case 1505: slopeceilingthings.Add(t); break;
									}
								}
							}
						}
					}

					if (slopefloorthings.Count > 0)
					{
						SectorData sd = GetSectorData(s);
						sd.AddEffectThingVertexSlope(slopefloorthings, true);
						floorslopesources[s] = s;
					}

					if (slopeceilingthings.Count > 0)
					{
						SectorData sd = GetSectorData(s);
						sd.AddEffectThingVertexSlope(slopeceilingthings, false);
						ceilingslopesources[s] = s;
					}
				}
			}

			foreach (Thing t in General.Map.Map.Things)
			{
				if (t.Type == 750)
				{
					if (!thingtags.ContainsKey(t.Tag)) thingtags[t.Tag] = new List<Thing>();
					thingtags[t.Tag].Add(t);
				}
			}

			foreach (Linedef l in General.Map.Map.Linedefs)
			{
				if (l.Action == 0 || !General.Map.Config.LinedefActions.ContainsKey(l.Action)) continue;

				switch(General.Map.Config.LinedefActions[l.Action].Id.ToLowerInvariant())
				{
					case "plane_align":
						slopelinedefpass[0].Add(l);
						break;

					case "plane_copy":
						slopelinedefpass[1].Add(l);
						break;

					case "srb2_vertexslope":
					{
						List<Thing> sourcethings = new List<Thing>();
						if (!thingtags.ContainsKey(l.Args[1]) || thingtags[l.Args[1]].Count == 0)
							break;
						foreach (Thing thing in thingtags[l.Args[1]])
						{
							if (sourcethings.Contains(thing))
								continue;
							sourcethings.Add(thing);
							break;
						}
						if (!thingtags.ContainsKey(l.Args[2]) || thingtags[l.Args[2]].Count == 0)
							break;
						foreach (Thing thing in thingtags[l.Args[2]])
						{
							if (sourcethings.Contains(thing))
								continue;
							sourcethings.Add(thing);
							break;
						}
						if (!thingtags.ContainsKey(l.Args[3]) || thingtags[l.Args[3]].Count == 0)
							break;
						foreach (Thing thing in thingtags[l.Args[3]])
						{
							if (sourcethings.Contains(thing))
								continue;
							sourcethings.Add(thing);
							break;
						}
						SectorData sd = GetSectorData((l.Args[0] < 2) ? l.Front.Sector : l.Back.Sector);
						sd.AddEffectSRB2ThingVertexSlope(sourcethings, (l.Args[0] & 1) != 1);
						if((l.Args[0] & 1) == 0) floorslopesources[sd.Sector] = sd.Sector;
						else ceilingslopesources[sd.Sector] = sd.Sector;
						break;
					}

					case "sector_set3dfloor":
						if(l.Front != null)
						{
							int sectortag = (General.Map.UDMF || (l.Args[1] & (int)Effect3DFloor.FloorTypes.HiTagIsLineID) != 0) ? l.Args[0] : l.Args[0] + (l.Args[4] << 8);
							if(sectortags.ContainsKey(sectortag)) 
							{
								List<Sector> sectors = sectortags[sectortag];
								foreach(Sector s in sectors) 
								{
									SectorData sd = GetSectorData(s);
									sd.AddEffect3DFloor(l);
								}
							}
						}
						break;

					case "srb2_fofsolid":
					case "srb2_fofwater":
					case "srb2_fofsolidopaque":
					case "srb2_fofcrumbling":
					case "srb2_fofintangible":
					case "srb2_fofbustable":
					case "srb2_foflaser":
					case "srb2_fofcustom":
					case "srb2_foflight":
					case "srb2_foffog":
					case "srb2_fofintangibleinvisible":
						if (l.Front != null && sectortags.TryGetValue(l.Args[0], out List<Sector> targets))
						{
							foreach (Sector targetsector in targets)
								GetSectorData(targetsector).AddEffect3DFloor(l);
						}
						break;

					case "extrafloor_lightonly":
						if(l.Front != null && sectortags.ContainsKey(l.Args[0]))
						{
							List<Sector> sectors = sectortags[l.Args[0]];
							foreach(Sector s in sectors) 
							{
								SectorData sd = GetSectorData(s);
								sd.AddEffectBrightnessLevel(l);
							}
						}
						break;

					case "transfer_floorlight":
						if(l.Front != null && sectortags.ContainsKey(l.Args[0])) 
						{
							List<Sector> sectors = sectortags[l.Args[0]];
							foreach(Sector s in sectors) 
							{
								SectorData sd = GetSectorData(s);
								sd.AddEffectTransferFloorBrightness(l);
							}
						}
						break;

					case "transfer_ceilinglight":
						if(l.Front != null && sectortags.ContainsKey(l.Args[0])) 
						{
							List<Sector> sectors = sectortags[l.Args[0]];
							foreach(Sector s in sectors) 
							{
								SectorData sd = GetSectorData(s);
								sd.AddEffectTransferCeilingBrightness(l);
							}
						}
						break;

					case "boom_transfer_floorlight":
						if(l.Front != null && sectortags.ContainsKey(l.Tag))
						{
							List<Sector> sectors = sectortags[l.Tag];
							foreach(Sector s in sectors)
							{
								SectorData sd = GetSectorData(s);
								sd.AddEffectTransferFloorBrightness(l);
							}
						}
						break;

					case "boom_transfer_ceilinglight":
						if(l.Front != null && sectortags.ContainsKey(l.Tag))
						{
							List<Sector> sectors = sectortags[l.Tag];
							foreach(Sector s in sectors)
							{
								SectorData sd = GetSectorData(s);
								sd.AddEffectTransferCeilingBrightness(l);
							}
						}
						break;
				}
			}

			foreach (Linedef l in slopelinedefpass[0])
			{
				if (l.Action == 0 || !General.Map.Config.LinedefActions.ContainsKey(l.Action)) continue;

				switch (General.Map.Config.LinedefActions[l.Action].Id.ToLowerInvariant())
				{
					case "plane_align":
						if (((l.Args[0] == 1) || (l.Args[1] == 1)) && (l.Front != null))
						{
							SectorData sd = GetSectorData(l.Front.Sector);
							sd.AddEffectLineSlope(l);
							if(l.Back != null)
							{
								if(l.Args[0] == 1) floorslopesources[sd.Sector] = sd.Sector;
								if(l.Args[1] == 1) ceilingslopesources[sd.Sector] = sd.Sector;
							}
						}
						if (((l.Args[0] == 2) || (l.Args[1] == 2)) && (l.Back != null))
						{
							SectorData sd = GetSectorData(l.Back.Sector);
							sd.AddEffectLineSlope(l);
							if(l.Front != null)
							{
								if(l.Args[0] == 2) floorslopesources[sd.Sector] = sd.Sector;
								if(l.Args[1] == 2) ceilingslopesources[sd.Sector] = sd.Sector;
							}
						}
						break;
				}
			}

			foreach (Linedef l in slopelinedefpass[1])
			{
				if (l.Action == 0 || !General.Map.Config.LinedefActions.ContainsKey(l.Action)) continue;

				switch (General.Map.Config.LinedefActions[l.Action].Id.ToLowerInvariant())
				{
					case "plane_copy":
						{
							if(l.Action == 720)
							{
								AddSRB2CopySlopes(l, sectortags, floorslopesources, ceilingslopesources);
								break;
							}
							bool floorCopyToBack = false;
							bool floorCopyToFront = false;
							bool ceilingCopyToBack = false;
							bool ceilingCopyToFront = false;

							if (l.Args[4] > 0 && l.Args[4] != 3 && l.Args[4] != 12)
							{
								floorCopyToBack = (l.Args[4] & 1) == 1;
								floorCopyToFront = (l.Args[4] & 2) == 2;
								ceilingCopyToBack = (l.Args[4] & 4) == 4;
								ceilingCopyToFront = (l.Args[4] & 8) == 8;
							}

							if (l.Front != null)
							{
								if ((l.Args[0] > 0 || l.Args[1] > 0) || (l.Back != null && (floorCopyToFront || ceilingCopyToFront)))
								{
									SectorData sd = GetSectorData(l.Front.Sector);
									sd.AddEffectPlaneClopySlope(l, true);
								}
							}

							if (l.Back != null)
							{
								if ((l.Args[2] > 0 || l.Args[3] > 0) || (l.Front != null && (floorCopyToBack || ceilingCopyToBack)))
								{
									SectorData sd = GetSectorData(l.Back.Sector);
									sd.AddEffectPlaneClopySlope(l, false);
								}
							}
						}
						break;
				}
			}

			List<SectorData> slopedata = new List<SectorData>();
			foreach(SectorData data in new List<SectorData>(sectordata.Values))
			{
				foreach(SectorEffect effect in data.Effects)
				{
					if(effect is EffectLineSlope || effect is EffectPlaneCopySlope
						|| effect is EffectThingVertexSlope
						|| effect is EffectSRB2ThingVertexSlope || effect is EffectUDMFVertexOffset)
					{
						slopedata.Add(data);
						break;
					}
				}
			}
			// Slope evaluation can change which sector a thing belongs to.
			invalidatedvisualthingsectors = null;
			foreach(SectorData data in slopedata)
				if(!data.Updated) data.Update();

			foreach (KeyValuePair<Sector, List<VisualSlope>> kvp in allslopehandles)
			{
				foreach (VisualSlope handle in kvp.Value)
					if (handle != null && handle.Selected)
						if (handle is BaseVisualSlope)
							RemoveSelectedObject((BaseVisualSlope)handle);

				kvp.Value.Clear();
			}
			usedslopehandles.Clear();
			allslopehandles.Clear();
			sidedefslopehandles.Clear();
			vertexslopehandles.Clear();

			slopehandlesdirty = General.Map.UDMF;
			if (pickingmode != PickingMode.Default) EnsureSlopeHandles();
			elementdatamapversion = General.Map.ChangeVersion;
		}

		private void EnsureSlopeHandles()
		{
			if (!slopehandlesdirty) return;

			if (General.Map.UDMF)
				BuildSlopeHandles(General.Map.Map.Sectors);

			slopehandlesdirty = false;
		}

		private void BuildSlopeHandles(IEnumerable<Sector> sectors)
		{
			if (!General.Map.UDMF)
				return;

			foreach (Sector s in sectors)
			{
				if (s.IsDisposed)
					continue;

				SectorData sectordata = GetSectorData(s);
				sectordata.Update();

				if (allslopehandles.ContainsKey(s)) allslopehandles.Remove(s);
				if (sidedefslopehandles.ContainsKey(s))	sidedefslopehandles.Remove(s);
				if (vertexslopehandles.ContainsKey(s)) vertexslopehandles.Remove(s);


				foreach (Sidedef sidedef in s.Sidedefs)
				{
					CreateVisualSlopeHandle(sectordata.Floor, sidedef, true);
					CreateVisualSlopeHandle(sectordata.Ceiling, sidedef, false);

					if (sectordata.ExtraFloors.Count > 0)
					{
						foreach (Effect3DFloor floor in sectordata.ExtraFloors)
						{
							CreateVisualSlopeHandle(floor.Floor, sidedef, false);
							CreateVisualSlopeHandle(floor.Ceiling, sidedef, true);
						}
					}
				}
			}

			foreach(Vertex v in General.Map.Map.Vertices)
			{
				if (v.IsDisposed || v.Linedefs.Count == 0)
					continue;

				HashSet<Sector> vertexsectors = new HashSet<Sector>();

				foreach(Linedef ld in v.Linedefs)
				{
					if (ld.IsDisposed)
						continue;

					if (ld.Front != null && ld.Front.Sector != null && !ld.Front.Sector.IsDisposed) vertexsectors.Add(ld.Front.Sector);
					if (ld.Back != null && ld.Back.Sector != null && !ld.Back.Sector.IsDisposed) vertexsectors.Add(ld.Back.Sector);
				}

				foreach(Sector s in vertexsectors)
				{
					SectorData sectordata = GetSectorData(s);
					sectordata.Update();

					CreateVisualSlopeHandle(sectordata.Floor, v, s, true);
					CreateVisualSlopeHandle(sectordata.Ceiling, v, s, false);

					if (sectordata.ExtraFloors.Count > 0)
					{
						foreach (Effect3DFloor floor in sectordata.ExtraFloors)
						{
							CreateVisualSlopeHandle(floor.Floor, v, s, false);
							CreateVisualSlopeHandle(floor.Ceiling, v, s, true);
						}
					}
				}
			}
		}
		
		#endregion

		#region ================== Events

		public override void OnHelp()
		{
			General.ShowHelp("e_visual.html");
		}

		public override void OnEngage()
		{
			EndSpringHeightDrag();
			Stopwatch engagewatch = Stopwatch.StartNew();
			springtrajectorysignature = long.MinValue;
			springtrajectorymapversion = -1;
			springtrajectorynextupdatetime = 0;
			springtrajectorythings.Clear();
			springtrajectorythingset.Clear();
			springtrajectorycache.Clear();
			renderer.SetHelperLines(null);

			locktarget = false;
			target = new VisualPickResult();
			highlighted = null;
			lasthighlighttype = null;
			haslastpickview = false;

			useSelectionFromClassicMode = BuilderPlug.Me.SyncSelection ? !General.Interface.ShiftState : General.Interface.ShiftState;
			if(useSelectionFromClassicMode)	UpdateSelectionInfo();

			cameraflooroffset = General.Map.Config.ReadSetting("cameraflooroffset", cameraflooroffset);
			cameraceilingoffset = General.Map.Config.ReadSetting("cameraceilingoffset", cameraceilingoffset);

			if(!BlockMapIsCurrent)
			{
				foreach(Sector s in General.Map.Map.Sectors)
					s.UpdateFogColor();
			}
			long fogready = engagewatch.ElapsedMilliseconds;

			if(!BlockMapIsCurrent) FillBlockMap();
			long blockmapready = engagewatch.ElapsedMilliseconds;

			bool rebuiltelementdata = (sectordata == null || thingdata == null
				|| elementdatamapversion != General.Map.ChangeVersion);
			if(rebuiltelementdata)
			{
				RebuildElementData();
				if(allsectors.Count > 0)
				{
					foreach(VisualSector visualsector in allsectors.Values)
					{
						BaseVisualSector sector = visualsector as BaseVisualSector;
						if(sector != null) sector.Changed = true;
					}
					UpdateChangedObjects();
				}
			}
			else
			{
				ApplyInvisibleFOFPreviewVisibility(false);
			}
			RefreshSkyboxObjects();
			long effectsready = engagewatch.ElapsedMilliseconds;

			if (useSelectionFromClassicMode)
			{
				foreach (Sector s in General.Map.Map.GetSelectedSectors(true))
				{
					BaseVisualSector bvs = GetBaseVisualSector(s);
					bvs.Ceiling.PerformAutoSelection();
					bvs.Floor.PerformAutoSelection();
				}

				foreach (Thing t in General.Map.Map.GetSelectedThings(true))
					allthings[t] = CreateVisualThing(t);

				foreach (Linedef ld in General.Map.Map.GetSelectedLinedefs(true))
				{
					foreach (Sidedef sd in new Sidedef[] { ld.Front, ld.Back })
					{
						if (sd != null)
						{
							BaseVisualSector selectedsector = GetBaseVisualSector(sd.Sector);
							selectedsector.PrepareSidedefGeometry(sd);
							VisualSidedefParts vsp = selectedsector.GetSidedefParts(sd);
							vsp.upper?.PerformAutoSelection();
							vsp.middlesingle?.PerformAutoSelection();
							vsp.middledouble?.PerformAutoSelection();
							vsp.lower?.PerformAutoSelection();

							if (vsp.middle3d != null)
								foreach (VisualMiddle3D vm in vsp.middle3d)
									vm.PerformAutoSelection();

							if (vsp.middleback != null)
								foreach (VisualMiddleBack vm in vsp.middleback)
									vm.PerformAutoSelection();
						}
					}
				}
			}

			renderer.SetEventLines(General.Map.GetVisualEventLines(blockmap));
			long eventlinesready = engagewatch.ElapsedMilliseconds;

			base.OnEngage();
			if(General.Map.UDMF && General.Map.Config.UseLocalSidedefTextureOffsets)
				General.Interface.AddButton(BuilderPlug.Me.MenusForm.FitTextureWidth, ToolbarSection.Geometry);
			General.WriteLogLine("Visual Mode setup timings: fog " + fogready + " ms, blockmap "
				+ (blockmapready - fogready) + " ms, effects " + (effectsready - blockmapready)
				+ " ms, selection/event lines " + (eventlinesready - effectsready)
				+ " ms, final " + (engagewatch.ElapsedMilliseconds - eventlinesready)
				+ " ms, total " + engagewatch.ElapsedMilliseconds + " ms");
        }

		public override void OnDisengage()
		{
			var fitwidth = BuilderPlug.Me.MenusForm.FitTextureWidth;
			if(fitwidth.Owner != null) General.Interface.RemoveButton(fitwidth);
			EndSpringHeightDrag();
			HideSkyboxSelector();
			renderer.SetHelperLines(null);
			springtrajectorysignature = long.MinValue;
			springtrajectorymapversion = -1;
			springtrajectorynextupdatetime = 0;
			springtrajectorythings.Clear();
			springtrajectorythingset.Clear();
			springtrajectorycache.Clear();
			gravity = new Vector3D(0.0, 0.0, 0.0);
			base.OnDisengage();

			if(BuilderPlug.Me.SyncSelection ? !General.Interface.ShiftState : General.Interface.ShiftState)
			{
				General.Map.Map.ClearAllSelected();
				
				List<int> selectedsectorindices = new List<int>();
				List<int> selectedlineindices = new List<int>();
				List<int> selectedvertexindices = new List<int>();

				foreach(IVisualEventReceiver obj in selectedobjects)
				{
					if(obj is BaseVisualThing) 
					{
						((BaseVisualThing)obj).Thing.Selected = true;
					}
					else if(obj is VisualFloor || obj is VisualCeiling) 
					{
						VisualGeometry vg = (VisualGeometry)obj;
						if(vg.Sector != null && vg.Sector.Sector != null && !selectedsectorindices.Contains(vg.Sector.Sector.Index))
						{
							selectedsectorindices.Add(vg.Sector.Sector.Index);
							vg.Sector.Sector.Selected = true;
						}
					}
					else if(obj is VisualLower || obj is VisualUpper || obj is VisualMiddleDouble 
						|| obj is VisualMiddleSingle || obj is VisualMiddle3D) 
					{
						VisualGeometry vg = (VisualGeometry)obj;
						if(vg.Sidedef != null && !selectedlineindices.Contains(vg.Sidedef.Line.Index))
						{
							selectedlineindices.Add(vg.Sidedef.Line.Index);
							vg.Sidedef.Line.Selected = true;
						}
					}
					else if(obj is VisualVertex)
					{
						VisualVertex v = (VisualVertex)obj;
						if(!selectedvertexindices.Contains(v.Vertex.Index))
						{
							selectedvertexindices.Add(v.Vertex.Index);
							v.Vertex.Selected = true;
						}
					}
				}
			}

			General.Map.Map.Update();

			ClearSelection(true, true, true, true, true, false);
			SelectedGroup3D = null;

			locktarget = false;
			target = new VisualPickResult();
			highlighted = null;
			lasthighlighttype = null;
			haslastpickview = false;
		}
		
		public override void OnProcess(long deltatime)
		{
			base.ProcessThings = (BuilderPlug.Me.ShowVisualThings != 0);
			
			Vector3D movemultiplier = new Vector3D(1.0, 1.0, 1.0);
			if(BuilderPlug.Me.UseGravity) movemultiplier.z = 0.0;
			General.Map.VisualCamera.MoveMultiplier = movemultiplier;
			
			if(BuilderPlug.Me.UseGravity && (General.Map.VisualCamera.Sector != null))
			{
				SectorData sd = GetSectorData(General.Map.VisualCamera.Sector);
				if(!sd.Updated) sd.Update();

				Vector3D feetposition = General.Map.VisualCamera.Position;
				SectorLevel floorlevel = sd.GetFloorBelow(feetposition) ?? sd.Floor;
				double floorheight = floorlevel.plane.GetZ(General.Map.VisualCamera.Position);
				if(General.Map.VisualCamera.Position.z < (floorheight + cameraflooroffset + 0.1))
				{
					gravity = new Vector3D(0.0, 0.0, 0.0);
					General.Map.VisualCamera.Position = new Vector3D(General.Map.VisualCamera.Position.x,
																	 General.Map.VisualCamera.Position.y,
																	 floorheight + cameraflooroffset);
				}
				else
				{
					gravity.z += GRAVITY * General.Map.VisualCamera.Gravity * deltatime;
					if(gravity.z > 3.0) gravity.z = 3.0;

					if((General.Map.VisualCamera.Position.z + gravity.z) < (floorheight + cameraflooroffset + 0.1))
					{
						gravity = new Vector3D(0.0, 0.0, 0.0);
						General.Map.VisualCamera.Position = new Vector3D(General.Map.VisualCamera.Position.x,
																		 General.Map.VisualCamera.Position.y,
																		 floorheight + cameraflooroffset);
					}
					else
					{
						General.Map.VisualCamera.Position += gravity;
					}
				}

				feetposition = General.Map.VisualCamera.Position - new Vector3D(0, 0, cameraflooroffset - 7.0);
				SectorLevel ceillevel = sd.GetCeilingAbove(feetposition) ?? sd.Ceiling;
				double ceilheight = ceillevel.plane.GetZ(General.Map.VisualCamera.Position);
				if(General.Map.VisualCamera.Position.z > (ceilheight - cameraceilingoffset - 0.01))
				{
					General.Map.VisualCamera.Position = new Vector3D(General.Map.VisualCamera.Position.x,
																	 General.Map.VisualCamera.Position.y,
																	 ceilheight - cameraceilingoffset);
				}
			}
			else
			{
				gravity = new Vector3D(0.0, 0.0, 0.0);
			}
			
			if(draggingspringheight != null && Control.MouseButtons == MouseButtons.None)
				EndSpringHeightDrag();

			if(locktarget
				&& (Control.MouseButtons == MouseButtons.None
						|| (!General.Actions.CheckActionActive(General.ThisAssembly, "visualedit")
							&& !General.Actions.CheckActionActive(General.ThisAssembly, "visualselect")
						&& !General.Actions.CheckActionActive(General.ThisAssembly, "textureselect"))))
			{
				locktarget = false;
				InvalidatePickTarget(false);
			}

			base.OnProcess(deltatime);

			if(!cursorunlocked)
			{
				MouseButtons buttons = General.Interface.MouseButtons;
				if(paintselectpressed || buttons != MouseButtons.None)
				{
					if(lockedmousemoveargs == null || lockedmousemovebuttons != buttons)
					{
						lockedmousemovebuttons = buttons;
						lockedmousemoveargs = new MouseEventArgs(buttons, 0, 0, 0, 0);
					}
					OnMouseMove(lockedmousemoveargs);
				}
			}
		}

		public override void OnPropertyPreview(long deltatime)
		{
			ProcessPendingPreviewUpdates(deltatime);
		}

		protected override void ProcessPendingPreviewUpdates(long deltatime)
		{
			ProcessPendingRetainedVisuals();
			ProcessPendingAlignedSidedefs();
			ProcessPendingTextureGeometry(deltatime);
		}

		public override void OnClockReset()
		{
			base.OnClockReset();
			lastpicktime = 0;
			lasttexturecompletionpolltime = 0;
			lasttexturegeometryscantime = 0;
			lasttexturecompletionversion = -1;
			pendingtexturescanremaining = pendingtexturegeometry.Count;
			haslastpickview = false;
		}

		protected override void OnThingsFilterChanged()
		{
			base.OnThingsFilterChanged();
			hasskyboxframe = false;
			springtrajectorysignature = long.MinValue;
			springtrajectorynextupdatetime = 0;
			InvalidatePickTarget(false);
		}

		public override void OnRedrawDisplay()
		{
			RefreshThingsFilter();
			UpdateSpringTrajectoryPreview();
			RefreshPickBeforeDrawing();
			renderer.SetClassicLightingColorMap(General.Map.Data.MainColorMap);

			if(renderer.Start())
			{
				renderer.SetFogMode(true);

				renderer.ShowSelection = General.Settings.GZOldHighlightMode || General.Settings.UseHighlight;

				if(General.Settings.UseHighlight)
					renderer.SetHighlightedObject(target.picked);

				Vector3D skyboxposition;
				Vector3D skyboxtarget;
				bool renderskybox = TryGetSkyboxView(out skyboxposition, out skyboxtarget);
				bool normalselection = renderer.ShowSelection;
				bool normalhighlight = renderer.ShowHighlight;
				bool normalcages = renderer.DrawThingCages;

				if(renderskybox)
				{
					long currenttime = Clock.CurrentTime;
					Vector3D maincameraposition = General.Map.VisualCamera.Position;
					Vector3D maincameratarget = General.Map.VisualCamera.Target;
					bool cameramoved = !hasskyboxframe || maincameraposition != lastskyboxcameraposition
						|| maincameratarget != lastskyboxcameratarget;
					long skyboxframeage = currenttime - lastskyboxrendertime;
					bool updateskyboxframe = cameramoved || skyboxframeage < 0
						|| skyboxframeage >= SKYBOX_IDLE_REFRESH_INTERVAL_MS;
					if(updateskyboxframe)
					{
						renderer.PositionAndLookAt(skyboxposition, skyboxtarget);
						renderer.ApplyCurrentView();
						UpdateSkyboxVisibility(skyboxposition);
						renderer.SetSkyboxRenderPass(true);
						renderer.SkyboxBackground = false;
						renderer.ShowSelection = false;
						renderer.ShowHighlight = false;
						renderer.DrawThingCages = false;
						renderer.BeginSkyboxTarget();
						renderer.StartGeometry();
						foreach(VisualGeometry g in skyboxvisiblegeometry) renderer.AddSectorGeometry(g);
						if(BuilderPlug.Me.ShowVisualThings != 0)
							foreach(VisualThing t in skyboxvisiblethings) renderer.AddThingGeometry(t);
						renderer.FinishGeometry();
						lastskyboxrendertime = currenttime;
						lastskyboxcameraposition = maincameraposition;
						lastskyboxcameratarget = maincameratarget;
						hasskyboxframe = true;
					}

					renderer.PositionAndLookAt(General.Map.VisualCamera.Position, General.Map.VisualCamera.Target);
					renderer.CompositeSkyboxTarget();
					renderer.SetSkyboxRenderPass(false);
					renderer.SkyboxBackground = true;
					renderer.ShowSelection = normalselection;
					renderer.ShowHighlight = normalhighlight;
					renderer.DrawThingCages = normalcages;
				}
				else
				{
					renderer.PositionAndLookAt(General.Map.VisualCamera.Position, General.Map.VisualCamera.Target);
					renderer.ApplyCurrentView();
					renderer.SetSkyboxRenderPass(false);
					renderer.SkyboxBackground = false;
					renderer.ShowSelection = normalselection;
					renderer.ShowHighlight = normalhighlight;
					renderer.DrawThingCages = normalcages;
				}

				renderer.StartGeometry();

				foreach(VisualGeometry g in visiblegeometry)
					renderer.AddSectorGeometry(g);

				if(BuilderPlug.Me.ShowVisualThings != 0)
				{
					renderer.DrawThingCages = ((BuilderPlug.Me.ShowVisualThings & 2) != 0);
					
					foreach(VisualThing t in visiblethings)
						renderer.AddThingGeometry(t);
				}

				if(General.Map.UDMF && General.Map.Config.VertexHeightSupport && General.Settings.GZShowVisualVertices && vertices.Count > 0)
				{
					if(rendervisualverticesversion != visiblegeometryversion)
					{
						rendervisualvertices.Clear();
						rendervisualvertexset.Clear();
						foreach(Linedef ld in visiblelines)
						{
							VisualVertexPair pair;
							if(rendervisualvertexset.Add(ld.Start) && vertices.TryGetValue(ld.Start, out pair))
								rendervisualvertices.AddRange(pair.Vertices);
							if(rendervisualvertexset.Add(ld.End) && vertices.TryGetValue(ld.End, out pair))
								rendervisualvertices.AddRange(pair.Vertices);
						}
						rendervisualverticesversion = visiblegeometryversion;
					}

					renderer.SetVisualVertices(rendervisualvertices);
				}

				renderer.SetVisualSlopeHandles(usedslopehandles);

				renderer.FinishGeometry();

				renderer.RenderCrosshair();
				
				renderer.Finish();
			}
		}
		
		public override void OnMapElementsChanged()
		{
			base.OnMapElementsChanged();
			ResourcesReloaded();
			ClearSelection();
			InvalidatePickTarget(true);
			General.Interface.RedrawDisplay();
		}

		protected override void ResourcesReloaded()
		{
			pendingtexturegeometry.Clear();
			pendingtexturegeometryset.Clear();
			pendingtexturescanremaining = 0;
			lasttexturecompletionversion = -1;
			textureupdatedsectors.Clear();
			ClearPendingRetainedVisuals();
			pendingselectionrestore.Clear();
			base.ResourcesReloaded();
			PickTarget();
		}

		protected override void PrepareReloadResources()
		{
			base.PrepareReloadResources();
			Array.Clear(skyboxviewpointsectorpositionsvalid, 0, skyboxviewpointsectorpositionsvalid.Length);

			pendingalignedsidedefs.Clear();
			pendingalignedsidedefset.Clear();
			alignmentrefreshactive = false;

			foreach(Thing thing in General.Map.Map.Things)
				if(!thing.IsDisposed) thing.UpdateConfiguration();

			RebuildElementData();
			RefreshSkyboxObjects();
			InvalidatePickTarget(false);
		}

		protected override void ExpandPartialReloadMarks()
		{
			base.ExpandPartialReloadMarks();

			Queue<Sector> pending = new Queue<Sector>();
			Dictionary<Sector, bool> queued = new Dictionary<Sector, bool>();
			HashSet<Sector> processed = new HashSet<Sector>();
			HashSet<Sector> neighboursprocessed = new HashSet<Sector>();
			int addedmarks = 0;

			foreach(Sector sector in General.Map.Map.Sectors)
				if(sector.Marked) QueuePartialReloadSector(pending, queued, sector, true);

			if(sectordata != null)
			{
				foreach(KeyValuePair<Sector, SectorData> entry in sectordata)
				{
					if(entry.Key == null || (!entry.Key.IsDisposed && !entry.Key.Marked)) continue;
					foreach(KeyValuePair<Sector, bool> update in entry.Value.UpdateAlso)
						QueuePartialReloadSector(pending, queued, update.Key, update.Value);
				}
			}

			if(thingdata != null)
			{
				foreach(KeyValuePair<Thing, ThingData> entry in thingdata)
				{
					if(entry.Key == null || (!entry.Key.IsDisposed && !entry.Key.Marked)) continue;
					foreach(KeyValuePair<Sector, bool> update in entry.Value.UpdateAlso)
						QueuePartialReloadSector(pending, queued, update.Key, update.Value);
				}
			}

			if(vertexdata != null)
			{
				foreach(KeyValuePair<Vertex, VertexData> entry in vertexdata)
				{
					if(entry.Key == null || (!entry.Key.IsDisposed && !entry.Key.Marked)) continue;
					foreach(KeyValuePair<Sector, bool> update in entry.Value.UpdateAlso)
						QueuePartialReloadSector(pending, queued, update.Key, update.Value);
				}
			}

			while(pending.Count > 0)
			{
				Sector sector = pending.Dequeue();
				bool includeneighbours = queued[sector];
				queued.Remove(sector);
				if(sector == null || sector.IsDisposed) continue;

				if(!sector.Marked)
				{
					sector.Marked = true;
					addedmarks++;
				}

				if(includeneighbours && neighboursprocessed.Add(sector))
				{
					foreach(Sidedef side in sector.Sidedefs)
						if(side.Other != null) QueuePartialReloadSector(pending, queued, side.Other.Sector, false);
				}

				if(!includeneighbours || !processed.Add(sector) || sectordata == null) continue;
				SectorData data;
				if(!sectordata.TryGetValue(sector, out data)) continue;
				foreach(KeyValuePair<Sector, bool> update in data.UpdateAlso)
					QueuePartialReloadSector(pending, queued, update.Key, update.Value);
			}

			if(addedmarks > 0)
				General.WriteLogLine("Visual Mode undo/redo added " + addedmarks
					+ " effect-dependent sectors to the partial refresh");
		}

		private static void QueuePartialReloadSector(Queue<Sector> pending,
			Dictionary<Sector, bool> queued, Sector sector, bool includeneighbours)
		{
			if(sector == null || sector.IsDisposed) return;

			bool current;
			if(queued.TryGetValue(sector, out current))
			{
				if(includeneighbours && !current) queued[sector] = true;
			}
			else
			{
				queued.Add(sector, includeneighbours);
				pending.Enqueue(sector);
			}
		}

		protected override void PreparePartialReloadResources()
		{
			base.PreparePartialReloadResources();
			RefreshSkyboxObjects();
			RebuildElementData();
		}

		protected override bool RetainPartialReloadSector(Sector sector, VisualSector visualsector)
		{
			if(sector == null || sector.IsDisposed || !(visualsector is BaseVisualSector)) return false;

			if(pendingretainedsectorset.Add(sector))
				pendingretainedsectors.Enqueue(sector);
			return true;
		}

		protected override bool RetainPartialReloadThing(Thing thing, VisualThing visualthing)
		{
			if(thing == null || thing.IsDisposed || !(visualthing is BaseVisualThing)) return false;

			if(pendingretainedthingset.Add(thing))
				pendingretainedthings.Enqueue(thing);
			return true;
		}

		protected override void ResourcesReloadedPartial()
		{
			if(refreshingundo && General.Map.UndoRedo.WallPropertiesOnly)
			{
				List<Sidedef> sides = General.Map.Map.GetMarkedSidedefs(true);
				foreach(Linedef line in General.Map.Map.GetMarkedLinedefs(true))
				{
					sides.Add(line.Front);
					sides.Add(line.Back);
				}
				UpdateAlignedSidedefs(sides, true);
				return;
			}

			List<Sidedef> markedtexturesides = null;
			List<Sector> markedtexturesectors = null;
			if(texturealignmentundoredo && !General.Map.UndoRedo.GeometryChanged
				&& !General.Map.UndoRedo.PopulationChanged
				&& ((markedtexturesides = General.Map.Map.GetMarkedSidedefs(true)).Count > 0
					|| (markedtexturesectors = General.Map.Map.GetMarkedSectors(true)).Count > 0))
			{
				if(markedtexturesectors == null)
					markedtexturesectors = General.Map.Map.GetMarkedSectors(true);

				HashSet<Sector> wallsectors = new HashSet<Sector>();
				foreach(Sidedef side in markedtexturesides)
				{
					if(side != null && side.Sector != null) wallsectors.Add(side.Sector);
				}

				List<Sector> markedflats = new List<Sector>();
				foreach(Sector sector in markedtexturesectors)
				{
					if(sector != null && !sector.IsDisposed && !wallsectors.Contains(sector))
						markedflats.Add(sector);
				}

				UpdateAlignedSidedefs(markedtexturesides, true);

				UpdateChangedFlatSurfaces(markedflats);
				return;
			}

			foreach(IVisualEventReceiver selectedobject in selectedobjects)
			{
				if(selectedobject == null || selectedobject is VisualSpringHandle) continue;
				MapElement3D element = selectedobject.AsMapElement3D;
				if(element != null && !element.IsDisposed)
					pendingselectionrestore.Add(element);
			}

			base.ResourcesReloadedPartial();

			bool retainedvisuals = pendingretainedsectors.Count > 0 || pendingretainedthings.Count > 0;
			if(retainedvisuals)
			{
				if(!retainedrefreshactive)
				{
					retainedrefreshactive = true;
					retainedrefreshstart = Clock.CurrentTime;
					retainedrefreshinitialsectors = pendingretainedsectors.Count;
					retainedrefreshinitialthings = pendingretainedthings.Count;
					General.WriteLogLine("Visual Mode retained refresh queued "
						+ retainedrefreshinitialsectors + " sectors and "
						+ retainedrefreshinitialthings + " things");
				}
			}

			if (General.Map.UndoRedo.GeometryChanged)
			{
				if (General.Map.UDMF)
				{
					List<Sector> removedsectors = new List<Sector>();

					foreach(Sector s in allslopehandles.Keys)
					{
						if (s.IsDisposed)
							removedsectors.Add(s);
					}

					foreach(Sector s in removedsectors)
					{
						allslopehandles[s].Clear();
						allslopehandles.Remove(s);

						sidedefslopehandles[s].Clear();
						sidedefslopehandles.Remove(s);

						vertexslopehandles[s].Clear();
						vertexslopehandles.Remove(s);
					}

					if (!slopehandlesdirty)
						BuildSlopeHandles(General.Map.Map.GetMarkedSectors(true));
				}

				if(retainedvisuals) return;
			}
			else
			{
				if(retainedvisuals) return;

				bool sectorsmarked = false;

				foreach (Sector s in General.Map.Map.Sectors)
				{
					if(s.Marked)
					{
						sectorsmarked = true;
						foreach(Sidedef sd in s.Sidedefs)
						{
							sd.Marked = true;
							if(sd.Other != null) sd.Other.Marked = true;
						}
					}
				}
				
				foreach(Sidedef sd in General.Map.Map.Sidedefs)
				{
					if(sd.Marked && VisualSectorExists(sd.Sector))
					{
						BaseVisualSector vs = GetBaseVisualSector(sd.Sector);
						vs.PrepareSidedefGeometry(sd);
						VisualSidedefParts parts = vs.GetSidedefParts(sd);
						parts.SetupAllParts();
					}
				}
				
				foreach(Sector s in General.Map.Map.Sectors)
				{
					if(s.Marked)
					{
						SectorData sd = GetSectorDataEx(s);
						if(sd != null)
						{
							sd.Reset(false);

							foreach(KeyValuePair<Sector, bool> us in sd.UpdateAlso)
							{
								if(VisualSectorExists(us.Key))
								{
									BaseVisualSector vs = GetBaseVisualSector(us.Key);
									vs.UpdateSectorGeometry(us.Value);
								}
							}
						}
						
						if(VisualSectorExists(s))
						{
							BaseVisualSector vs = GetBaseVisualSector(s);
							vs.UpdateSectorGeometry(false);
						}
					}
				}
				
				if(!sectorsmarked)
				{
					HashSet<Thing> toremove = new HashSet<Thing>();
					foreach(KeyValuePair<Thing, VisualThing> vt in allthings)
					{
						if((vt.Value != null) && vt.Key.Marked)
						{
							if(vt.Key.IsDisposed) toremove.Add(vt.Key);
							else ((BaseVisualThing)vt.Value).Rebuild();
						}
					}

					foreach(Thing t in toremove)
					{
						if(allthings[t] != null) allthings[t].Dispose();
						allthings.Remove(t);
					}
				}
				else
				{
					HashSet<Thing> toremove = new HashSet<Thing>();
					foreach(KeyValuePair<Thing, VisualThing> vt in allthings)
					{
						if(vt.Key == null || vt.Key.IsDisposed || vt.Key.Sector == null || vt.Key.Sector.Marked)
						{
							if(vt.Value != null) vt.Value.Dispose();
							toremove.Add(vt.Key);
						}
					}
					foreach(Thing thing in toremove) allthings.Remove(thing);
				}
				
				visiblesectors.Clear();
				visibleblocks.Clear();
				visiblegeometry.Clear();
				visiblethings.Clear();
				
				UpdateChangedObjects();
				
				DoCulling();
			}
			
			PickTarget();
			RestorePendingSelection();
		}
		
		public override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			IVisualEventReceiver o = GetTargetEventReceiver(true);
			o.OnMouseMove(e);

			if(o.GetType() != lasthighlighttype) 
			{
				if(General.Interface.ActiveDockerTabName == "Help") 
				{
					if(o is BaseVisualGeometrySidedef) 
					{
						General.Hints.ShowHints(this.GetType(), "sidedefs");
					}
					else if(o is BaseVisualGeometrySector) 
					{
						General.Hints.ShowHints(this.GetType(), "sectors");
					}
					else if(o is BaseVisualThing) 
					{
						General.Hints.ShowHints(this.GetType(), "things");
					}
					else if(o is BaseVisualVertex) 
					{
						General.Hints.ShowHints(this.GetType(), "vertices");
					}
					else 
					{
						General.Hints.ShowHints(this.GetType(), HintsManager.GENERAL);
					}
				}

				lasthighlighttype = o.GetType();
			}

			if (o is NullVisualEventReceiver)
				highlighted = null;
			else if (o is VisualGeometry)
				highlighted = (VisualGeometry)o;
			else if (o is VisualThing)
				highlighted = (VisualThing)o;
		}
		
		private static bool IsTextureAlignmentSnapshot(UndoSnapshot snapshot)
		{
			if(snapshot == null || string.IsNullOrEmpty(snapshot.Description)) return false;
			return snapshot.Description.StartsWith("Auto-align", StringComparison.Ordinal)
				|| snapshot.Description.StartsWith("Reset texture offsets", StringComparison.Ordinal)
				|| snapshot.Description.StartsWith("Reset local texture offsets", StringComparison.Ordinal)
				|| snapshot.Description.StartsWith("Reset FOF texture offsets", StringComparison.Ordinal)
				|| snapshot.Description.StartsWith("Reset FOF face texture offsets", StringComparison.Ordinal)
				|| snapshot.Description.StartsWith("Change texture offsets", StringComparison.Ordinal)
				|| snapshot.Description.StartsWith("Change texture rotation", StringComparison.Ordinal)
				|| snapshot.Description.StartsWith("Change texture scale", StringComparison.Ordinal)
				|| snapshot.Description.StartsWith("Fit texture", StringComparison.Ordinal)
				|| snapshot.Description.StartsWith("Paste texture", StringComparison.Ordinal)
				|| snapshot.Description.StartsWith("Flood-fill ", StringComparison.Ordinal)
				|| snapshot.Description.StartsWith("Change texture ", StringComparison.Ordinal)
				|| snapshot.Description.StartsWith("Create middle texture", StringComparison.Ordinal)
				|| snapshot.Description.StartsWith("Delete texture", StringComparison.Ordinal);
		}

		public override bool OnUndoBegin()
		{
			refreshingundo = true;
			textureeditbaseversion = General.Map.ChangeVersion;
			texturealignmentundoredo = IsTextureAlignmentSnapshot(General.Map.UndoRedo.NextUndo);
			CaptureUndoRefreshPriority();
			return base.OnUndoBegin();
		}

		public override bool OnRedoBegin()
		{
			refreshingundo = true;
			textureeditbaseversion = General.Map.ChangeVersion;
			texturealignmentundoredo = IsTextureAlignmentSnapshot(General.Map.UndoRedo.NextRedo);
			CaptureUndoRefreshPriority();
			return base.OnRedoBegin();
		}

		private void CaptureUndoRefreshPriority()
		{
			VisualGeometry geometry = target.picked as VisualGeometry;
			undorefreshprioritysector = (geometry != null && geometry.Sector != null)
				? geometry.Sector.Sector : null;
		}

		private void FinishImmediateUndoRefresh()
		{
			bool rebuiltimmediate = false;
			Sector priority = undorefreshprioritysector;
			undorefreshprioritysector = null;
			if(General.Map.UndoRedo.WallPropertiesOnly)
			{
				PickTarget();
				return;
			}

			if(RebuildPendingRetainedSector(priority)) rebuiltimmediate = true;

			if(RebuildVisiblePendingRetainedSectors() > 0) rebuiltimmediate = true;

			if(pendingretainedsectorset.Count <= 6 && pendingretainedthingset.Count <= 32)
			{
				while(retainedrefreshactive) ProcessPendingRetainedVisuals();
			}

			if(pendingalignedsidedefset.Count <= 96)
			{
				while(pendingalignedsidedefs.Count > 0) ProcessPendingAlignedSidedefs();
			}

			if(rebuiltimmediate)
				DoCulling();

			PickTarget();
		}

		private bool RebuildPendingRetainedSector(Sector sector)
		{
			if(sector == null || !pendingretainedsectorset.Remove(sector)) return false;
			if(sector.IsDisposed) return false;

			VisualSector visualsector;
			if(!allsectors.TryGetValue(sector, out visualsector) || !(visualsector is BaseVisualSector)) return false;
			((BaseVisualSector)visualsector).Rebuild();

			List<VisualSlope> handles;
			if(allslopehandles.TryGetValue(sector, out handles))
				foreach(VisualSlope handle in handles) handle.Update();

			return true;
		}

		private int RebuildVisiblePendingRetainedSectors()
		{
			if(pendingretainedsectors.Count == 0 || pendingretainedsectorset.Count == 0
				|| visiblesectors.Count == 0) return 0;

			HashSet<Sector> visibleset = new HashSet<Sector>();
			foreach(VisualSector visualsector in visiblesectors)
				if(visualsector != null && visualsector.Sector != null)
					visibleset.Add(visualsector.Sector);

			long start = Clock.CurrentTime;
			int rebuilt = 0;
			int queued = pendingretainedsectors.Count;
			for(int i = 0; i < queued; i++)
			{
				Sector sector = pendingretainedsectors.Dequeue();
				if(!pendingretainedsectorset.Contains(sector)) continue;

				bool withinbudget = rebuilt < UNDO_VISIBLE_REFRESH_MAX_SECTORS
					&& (rebuilt == 0 || Clock.CurrentTime - start < UNDO_VISIBLE_REFRESH_BUDGET_MS);
				if(withinbudget && visibleset.Contains(sector))
				{
					if(RebuildPendingRetainedSector(sector)) rebuilt++;
				}
				else
				{
					pendingretainedsectors.Enqueue(sector);
				}
			}

			return rebuilt;
		}

		public override void OnUndoEnd()
		{
			try
			{
				base.OnUndoEnd();
				FinishImmediateUndoRefresh();
				RebuildSelectedObjectsList();
			}
			finally
			{
				texturealignmentundoredo = false;
				refreshingundo = false;
			}

			lastundogroup = UndoGroup.None;
		}
		
		public override void OnRedoEnd()
		{
			try
			{
				base.OnRedoEnd();
				FinishImmediateUndoRefresh();
				RebuildSelectedObjectsList();
			}
			finally
			{
				texturealignmentundoredo = false;
				refreshingundo = false;
			}
		}

		protected override void PrepareVisibleSectorGeometry(VisualSector sector)
		{
			BaseVisualSector visualsector = sector as BaseVisualSector;
			if(visualsector != null) visualsector.RefreshAfterScript();
		}

		public override void OnScriptRunEnd()
		{
			ScriptGeometryVersion++;
			// Scripts can move geometry without setting the undo/redo playback flags.
			if(!General.Map.UndoRedo.GeometryChanged && !General.Map.UndoRedo.PopulationChanged)
				FillBlockMap();

			base.OnScriptRunEnd();
			InvalidatePickTarget(false);
			RebuildSelectedObjectsList();
		}

		private void Interface_OnSectorEditFormValuesChanged(object sender, EventArgs e) 
		{
			if(allsectors == null) return;

			if(e is FOFRenderPreviewEventArgs preview)
			{
				SetFOFRenderPreview(preview, true);
				return;
			}

			ILinedefEditForm linedefform = sender as ILinedefEditForm;
			if(linedefform != null && sender is Form form && form.DialogResult == DialogResult.OK) return;
			if(linedefform != null && linedefform.InvisibleFOFPreviewAlphaChanged)
			{
				RefreshInvisibleFOFPreview(linedefform.EditedLinedefs);
				return;
			}

			ResetChangedVisualSurfaces();

			UpdateChangedObjects();
			ShowTargetInfo();
			General.Interface.RedrawDisplay();
		}

		private void Interface_OnThingEditFormValuesChanged(object sender, EventArgs e) 
		{
			List<Thing> things = GetSelectedThings();
			foreach(Thing t in things) 
			{
				if(thingdata.ContainsKey(t)) 
				{
					ThingData td = GetThingData(t);
					foreach(KeyValuePair<Sector, bool> s in td.UpdateAlso) 
					{
						if(VisualSectorExists(s.Key)) 
						{
							BaseVisualSector vs = GetBaseVisualSector(s.Key);
							vs.UpdateSectorGeometry(s.Value);
						}
					}
				}
			}
			
			UpdateChangedObjects();
			ShowTargetInfo();
			General.Interface.RedrawDisplay();
		}

		private void Interface_OnEditFormValuesChanged(object sender, EventArgs e) 
		{
			UpdateChangedObjects();
			ShowTargetInfo();
		}

		private void Interface_OnUpdateChangedObjects(object sender, EventArgs e)
		{
			UpdateChangedObjects();
		}

		private void SelectioninfoupdatetimerOnTick(object sender, EventArgs eventArgs) 
		{
			selectioninfoupdatetimer.Stop();
			UpdateSelectionInfo();
		}
		
		#endregion

		#region ================== Action Assist

		
		public void ApplyTextureOffsetChange(int dx, int dy)
		{
			BeginTextureEditBatch();
			try
			{
				List<IVisualEventReceiver> objs = GetSelectedObjects(false, true, false, false, false);
				
				if(General.Map.UDMF && General.Map.Config.UseLocalSidedefTextureOffsets)
				{
					var doneWalls = new HashSet<BaseVisualGeometrySidedef>();
					var doneFofX = new HashSet<Sidedef>();
					var doneFofY = new HashSet<Sidedef>();
					foreach(BaseVisualGeometrySidedef wall in objs)
					{
						if(!doneWalls.Add(wall) || !wall.Texture.UsedInMap) continue;
						int x = (int)(dx / wall.Texture.Scale.x);
						int y = (int)(dy / wall.Texture.Scale.y);

						if(wall is VisualMiddle3D fof)
						{
							if(!fof.TryGetControlSide(out Sidedef source)) continue;
							if(x != 0 && !doneFofX.Add(fof.GetHorizontalOffsetSide(source))) x = 0;
							if(y != 0 && !doneFofY.Add(source)) y = 0;
						}

						if(x != 0 || y != 0) wall.OnChangeTextureOffset(x, y, false);
					}
				}
				else
				{
					HashSet<Sidedef> donesides = new HashSet<Sidedef>();
					foreach(IVisualEventReceiver i in objs) 
					{
						BaseVisualGeometrySidedef vs = (BaseVisualGeometrySidedef)i;
						if(!donesides.Contains(vs.Sidedef)) 
						{
							if(vs.Texture.UsedInMap)
								vs.OnChangeTextureOffset((int)(dx / vs.Texture.Scale.x), (int)(dy / vs.Texture.Scale.y), false);

							donesides.Add(vs.Sidedef);
						}
					}
				}
			}
			finally { EndTextureEditBatch(); }
		}

		public void ApplyFlatOffsetChange(int dx, int dy)
		{
			HashSet<int> donesectors = new HashSet<int>();
			List<IVisualEventReceiver> objs = GetSelectedObjects(true, false, false, false, false);
			foreach(IVisualEventReceiver i in objs)
			{
				BaseVisualGeometrySector bvs = (BaseVisualGeometrySector)i;
				if(bvs != null && !donesectors.Contains(bvs.Sector.Sector.Index))
				{
					if(bvs.Level.sector.Index != bvs.Sector.Sector.Index)
					{
						if(!donesectors.Contains(bvs.Level.sector.Index))
						{
							bvs.OnChangeTextureOffset(dx, dy, false);

							SectorData sd = GetSectorData(bvs.Level.sector);
							sd.Update();
							BaseVisualSector vs = GetBaseVisualSector(bvs.Level.sector);
							vs.Rebuild();

							donesectors.Add(bvs.Level.sector.Index);

							List<Sector> updatealso = new List<Sector>(sd.UpdateAlso.Keys);
							foreach(Sector other in updatealso)
							{
								if(!donesectors.Contains(other.Index))
								{
									BaseVisualSector vsother = GetBaseVisualSector(other);
									vsother.Rebuild();

									donesectors.Add(other.Index);
								}
							}
						}
					}
					else
					{
						bvs.OnChangeTextureOffset(dx, dy, false);

						donesectors.Add(bvs.Sector.Sector.Index);
					}

					bvs.Sector.Rebuild();
				}
			}
		}

		public void ApplyUpperUnpegged(bool set)
		{
			bool srb2 = string.Equals(General.Map.Config.EngineName, "srb2", StringComparison.OrdinalIgnoreCase);
			foreach(IVisualEventReceiver wall in GetSelectedObjects(false, true, false, false, false))
			{
				if(srb2 && wall is VisualMiddle3D) continue;
				wall.ApplyUpperUnpegged(set);
			}
		}

		public void ApplyLowerUnpegged(bool set)
		{
			var changed = new HashSet<Sidedef>();
			bool srb2 = string.Equals(General.Map.Config.EngineName, "srb2", StringComparison.OrdinalIgnoreCase);
			string flag = General.Map.Config.LowerUnpeggedFlag;
			foreach(BaseVisualGeometrySidedef wall in GetSelectedObjects(false, true, false, false, false))
			{
				if(srb2 && wall is VisualMiddle3D) continue;
				Linedef line = wall.GetLowerUnpeggedLinedef();
				if(line == null || line.IsDisposed || line.IsFlagSet(flag) == set) continue;
				wall.ApplyLowerUnpegged(set);
				changed.Add(line.Front);
				changed.Add(line.Back);
			}
			if(changed.Count != 0) UpdateAlignedSidedefs(changed, true);
		}

		internal SRB2WallPegging? GetWallPegging(BaseVisualGeometrySidedef wall)
		{
			if(!(wall is VisualMiddle3D fof) || wall.Sidedef == null || wall.Sidedef.IsDisposed
				|| !string.Equals(General.Map.Config.EngineName, "srb2", StringComparison.OrdinalIgnoreCase)) return null;
			return new SRB2WallPegging(fof.GetLowerUnpeggedLinedef(), fof.GetControlLinedef());
		}

		public void ApplyLineFlag(string flag, string name, string explanation = null)
		{
			List<IVisualEventReceiver> objs = GetSelectedObjects(false, true, false, false, false);
			HashSet<Linedef> lines = new HashSet<Linedef>();
			foreach(IVisualEventReceiver receiver in objs)
			{
				BaseVisualGeometrySidedef wall = receiver as BaseVisualGeometrySidedef;
				if(wall == null) continue;
				Linedef line = wall.Sidedef.Line;
				if(wall is VisualMiddle3D fof)
					line = flag == "skewtd" ? fof.GetSlopeSkewLinedef() : fof.GetControlLinedef();
				if(line != null && !line.IsDisposed) lines.Add(line);
			}
			if(lines.Count == 0) return;

			CreateUndo("Change " + name + " flag");
			foreach(Linedef line in lines) line.SetFlag(flag, !line.IsFlagSet(flag));

			HashSet<Sidedef> refreshsides = new HashSet<Sidedef>();
			HashSet<Sector> refreshsectors = new HashSet<Sector>();
			foreach(Linedef line in lines)
			{
				if(line.Front != null && !line.Front.IsDisposed) refreshsides.Add(line.Front);
				if(line.Back != null && !line.Back.IsDisposed) refreshsides.Add(line.Back);
			}

			foreach(VisualSector visualsector in allsectors.Values)
			{
				BaseVisualSector sector = visualsector as BaseVisualSector;
				if(sector == null) continue;
				foreach(Sidedef side in sector.Sector.Sidedefs)
				{
					if(!sector.SidedefGeometryReady(side)) continue;
					foreach(VisualGeometry geometry in sector.GetSidedefGeometry(side))
					{
						VisualMiddle3D fofwall = geometry as VisualMiddle3D;
						if(fofwall != null && (lines.Contains(fofwall.GetControlLinedef())
							|| (flag == "skewtd" && lines.Contains(fofwall.GetSlopeSkewLinedef()))))
						{
							refreshsides.Add(side);
							break;
						}
					}
				}
			}

			foreach(Sidedef side in refreshsides)
			{
				if(side != null && !side.IsDisposed && side.Sector != null && !side.Sector.IsDisposed)
					refreshsectors.Add(side.Sector);
			}

			foreach(Sector mapsector in refreshsectors)
			{
				SectorData data = GetSectorDataEx(mapsector);
				if(data != null) data.Reset(true);
				if(VisualSectorExists(mapsector)) GetBaseVisualSector(mapsector).Changed = true;
			}

			string result = "Changed " + name + " flag on " + lines.Count
				+ (lines.Count == 1 ? " linedef." : " linedefs.");
			if(!string.IsNullOrEmpty(explanation)) result += " " + explanation;
			SetActionResult(result);
		}

		public void ApplySelectTexture(string texture, bool flat)
		{
			List<IVisualEventReceiver> objs;
			
			if(General.Map.Config.MixTexturesFlats)
			{
				objs = GetSelectedObjects(true, true, false, false, false);
			}
			else
			{
				objs = GetSelectedObjects(flat, !flat, false, false, false);
			}
			
			foreach(IVisualEventReceiver i in objs)
			{
				i.ApplyTexture(texture);
			}
		}

        internal List<IVisualEventReceiver> GetSelectedObjects(bool includesectors, bool includesidedefs, bool includethings, bool includevertices, bool includeslopehandles, bool includespringhandles = false)
		{
			List<IVisualEventReceiver> objs = new List<IVisualEventReceiver>();
			foreach(IVisualEventReceiver i in selectedobjects)
			{
				if(includesectors && (i is BaseVisualGeometrySector)) objs.Add(i);
				else if(includesidedefs && (i is BaseVisualGeometrySidedef)) objs.Add(i);
				else if(includethings && i is BaseVisualThing) objs.Add(i);
				else if(includespringhandles && i is VisualSpringHandle) objs.Add(i);
				else if(includevertices && (i is BaseVisualVertex)) objs.Add(i);
				else if (includeslopehandles && (i is VisualSlope)) objs.Add(i);
			}

			if(selectedobjects.Count == 0)
			{
				IVisualEventReceiver i = (target.picked as IVisualEventReceiver);
				if(includesectors && (i is BaseVisualGeometrySector)) objs.Add(i);
				else if(includesidedefs && (i is BaseVisualGeometrySidedef)) objs.Add(i);
				else if(includethings && i is BaseVisualThing) objs.Add(i);
				else if(includespringhandles && i is VisualSpringHandle) objs.Add(i);
				else if(includevertices && (i is BaseVisualVertex)) objs.Add(i);
				else if (includeslopehandles && (i is VisualSlope)) objs.Add(i);
			}

			return objs;
		}

		private static IEnumerable<IVisualEventReceiver> RemoveDuplicateSidedefs(IEnumerable<IVisualEventReceiver> objs) 
		{
			HashSet<Sidedef> processed = new HashSet<Sidedef>();
			HashSet<long> processedfofparts = new HashSet<long>();
			List<IVisualEventReceiver> result = new List<IVisualEventReceiver>();

			if(General.Map.UDMF)
			{
				foreach(IVisualEventReceiver i in objs)
				{
					if(i is VisualMiddle3D)
					{
						VisualMiddle3D vm = i as VisualMiddle3D;
						Sidedef controlside;
						if(vm.Sidedef == null || !vm.TryGetControlSide(out controlside)) continue;

						long partkey = ((long)vm.Sidedef.Line.Index << 32) | (uint)controlside.Index;
						if(processedfofparts.Add(partkey))
						{
							result.Add(i);
						}
					}
					else
					{
						result.Add(i);
					}
				}
			}
			else
			{
				foreach(IVisualEventReceiver i in objs)
				{
					BaseVisualGeometrySidedef sidedef = i as BaseVisualGeometrySidedef;
					if(sidedef != null)
					{
						if(!processed.Contains(sidedef.Sidedef))
						{
							processed.Add(sidedef.Sidedef);
							result.Add(i);
						}
					}
					else
					{
						result.Add(i);
					}
				}
			}

			return result;
		}

		public List<Sector> GetSelectedSectors()
		{
			HashSet<Sector> added = new HashSet<Sector>();
			List<Sector> sectors = new List<Sector>();
			foreach(IVisualEventReceiver i in selectedobjects)
			{
				BaseVisualGeometrySector sector = i as BaseVisualGeometrySector;
				if(sector != null && !added.Contains(sector.Level.sector))
				{
					sectors.Add(sector.Level.sector);
					added.Add(sector.Level.sector);
				}
			}

			if((selectedobjects.Count == 0) && (target.picked is BaseVisualGeometrySector))
			{
				Sector s = ((BaseVisualGeometrySector)target.picked).Level.sector;
				if(!added.Contains(s)) sectors.Add(s);
			}
			
			return sectors;
		}

		





		public void GetSelectedSurfaceTypesBySector(Sector sector, out bool floor, out bool ceiling)
		{
			floor = ceiling = false;

			foreach(IVisualEventReceiver i in selectedobjects)
			{
				if (i is VisualFloor && ((VisualFloor)i).Level.sector == sector)
					floor = true;
				else if (i is VisualCeiling && ((VisualCeiling)i).Level.sector == sector)
					ceiling = true;
			}
		}

		public void SetSelectedFloorBySector(Sector sector, bool selected)
		{
			if (selected)
			{
				var floor = GetBaseVisualSector(sector).Floor;
				floor.Selected = true;
				AddSelectedObject(floor);

				foreach (BaseVisualGeometrySector surface in GetVisualSurfacesByControlSector(sector, true, false, false))
				{
					surface.Selected = true;
					AddSelectedObject(surface);
				}
			}
			else
			{
				VisualFloor floor = null;
				foreach (IVisualEventReceiver i in selectedobjects)
					if (i is VisualFloor vf && ((VisualFloor)i).Level.sector == sector)
						floor = vf;

				if (floor != null)
				{
					floor.Selected = false;
					RemoveSelectedObject(floor);

					foreach (BaseVisualGeometrySector surface in GetVisualSurfacesByControlSector(sector, true, false, false))
					{
						surface.Selected = false;
						RemoveSelectedObject(surface);
					}
				}
			}
		}

		public void SetSelectedCeilingBySector(Sector sector, bool selected)
		{
			if (selected)
			{
				var ceiling = GetBaseVisualSector(sector).Ceiling;
				ceiling.Selected = true;
				AddSelectedObject(ceiling);

				foreach (BaseVisualGeometrySector surface in GetVisualSurfacesByControlSector(sector, false, true, false))
				{
					surface.Selected = true;
					AddSelectedObject(surface);
				}
			}
			else
			{
				VisualCeiling ceiling = null;
				foreach (IVisualEventReceiver i in selectedobjects)
					if (i is VisualCeiling vc && ((VisualCeiling)i).Level.sector == sector)
						ceiling = vc;

				if (ceiling != null)
				{
					ceiling.Selected = false;
					RemoveSelectedObject(ceiling);

					foreach (BaseVisualGeometrySector surface in GetVisualSurfacesByControlSector(sector, false, true, false))
					{
						surface.Selected = false;
						RemoveSelectedObject(surface);
					}
				}
			}
		}

		public List<Linedef> GetSelectedLinedefs() { return GetSelectedLinedefs(false); }

		internal List<Linedef> GetSelectedLinedefs(bool editFofTexture)
		{
			var added = new HashSet<Linedef>();
			var linedefs = new List<Linedef>();
			foreach(BaseVisualGeometrySidedef wall in GetSelectedObjects(false, true, false, false, false))
			{
				Linedef line = wall.GetLinedefEditSide(editFofTexture)?.Line;
				if(line != null && !line.IsDisposed && added.Add(line)) linedefs.Add(line);
			}
			return linedefs;
		}

		






		public void GetSelectedSurfaceTypesBySidedef(Sidedef sidedef, out bool upper, out bool middle, out bool lower)
		{
			upper = middle = lower = false;

			foreach(IVisualEventReceiver i in selectedobjects)
			{
				if (i is VisualUpper && ((VisualUpper)i).Sidedef == sidedef)
					upper = true;
				else if ((i is VisualMiddleSingle || i is VisualMiddleDouble || i is VisualMiddleBack) && ((BaseVisualGeometrySidedef)i).Sidedef == sidedef)
					middle = true;
				else if (i is VisualLower && ((VisualLower)i).Sidedef == sidedef)
					lower = true;
			}
		}

		public void SetSelectedUpperBySidedef(Sidedef sidedef, bool selected)
		{
		}

		public void SetSelectedMiddleBySidedef(Sidedef sidedef, bool selected)
		{
			if (selected)
			{
				var vs = GetBaseVisualSector(sidedef.Sector);
				vs.PrepareSidedefGeometry(sidedef);
				VisualSidedefParts parts = vs.GetSidedefParts(sidedef);

				if (parts.middlesingle != null)
				{
					parts.middlesingle.Selected = true;
					AddSelectedObject(parts.middlesingle);
				}
				else
				{
					parts.middledouble.Selected = true;
					AddSelectedObject(parts.middledouble);
				}
			}
			else
			{
				BaseVisualGeometrySidedef middle = null;
				foreach (IVisualEventReceiver i in selectedobjects)
					if ((i is VisualMiddleSingle || i is VisualMiddleDouble || i is VisualMiddle3D || i is VisualMiddleBack) && ((BaseVisualGeometrySidedef)i).Sidedef == sidedef)
						middle = (BaseVisualGeometrySidedef)i;

				if (middle != null)
				{
					middle.Selected = false;
					RemoveSelectedObject(middle);
				}
			}
		}

		public void SetSelectedLowerBySidedef(Sidedef sidedef, bool selected)
		{
		}

		public List<Sidedef> GetSelectedSidedefs()
		{
			HashSet<Sidedef> added = new HashSet<Sidedef>();
			List<Sidedef> sidedefs = new List<Sidedef>();
			foreach(IVisualEventReceiver i in selectedobjects)
			{
				BaseVisualGeometrySidedef sidedef = i as BaseVisualGeometrySidedef;
				if(sidedef != null && !added.Contains(sidedef.Sidedef))
				{
					sidedefs.Add(sidedef.Sidedef);
					added.Add(sidedef.Sidedef);
				}
			}


			return sidedefs;
		}

		public List<Thing> GetSelectedThings()
		{
			HashSet<Thing> added = new HashSet<Thing>();
			List<Thing> things = new List<Thing>();
			foreach(IVisualEventReceiver i in selectedobjects)
			{
				BaseVisualThing thing = i as BaseVisualThing;
				if(thing != null && !added.Contains(thing.Thing))
				{
					things.Add(thing.Thing);
					added.Add(thing.Thing);
				}
			}

			if((selectedobjects.Count == 0) && (target.picked is BaseVisualThing))
			{
				Thing t = ((BaseVisualThing)target.picked).Thing;
				if(!added.Contains(t)) things.Add(t);
			}

			return things;
		}

		public List<Vertex> GetSelectedVertices() 
		{
			HashSet<Vertex> added = new HashSet<Vertex>();
			List<Vertex> verts = new List<Vertex>();

			foreach(IVisualEventReceiver i in selectedobjects)
			{
				BaseVisualVertex vertex = i as BaseVisualVertex;
				if(vertex != null && !added.Contains(vertex.Vertex)) 
				{
					verts.Add(vertex.Vertex);
					added.Add(vertex.Vertex);
				}
			}

			if((selectedobjects.Count == 0) && (target.picked is BaseVisualVertex)) 
			{
				Vertex v = ((BaseVisualVertex)target.picked).Vertex;
				if(!added.Contains(v)) verts.Add(v);
			}

			return verts;
		}

		private List<VisualSidedefSlope> GetSelectedSlopeHandles()
		{
			HashSet<VisualSidedefSlope> added = new HashSet<VisualSidedefSlope>();
			List<VisualSidedefSlope> handles = new List<VisualSidedefSlope>();

			foreach(IVisualEventReceiver i in selectedobjects)
			{
				VisualSidedefSlope handle = i as VisualSidedefSlope;
				if(handle != null && !added.Contains(handle))
				{
					handles.Add(handle);
					added.Add(handle);
				}
			}

			if((selectedobjects.Count == 0) && (target.picked is VisualSidedefSlope))
			{
				VisualSidedefSlope handle = (VisualSidedefSlope)target.picked;
				if (!added.Contains(handle)) handles.Add(handle);
			}

			return handles;
		}
		
		private IVisualEventReceiver GetTargetEventReceiver(bool targetonly)
		{
			if(target.picked != null)
			{
				if(singleselection || target.picked.Selected || targetonly
					|| target.picked is VisualSlope || target.picked is VisualSpringHandle)
				{
					return (IVisualEventReceiver)target.picked;
				}

				if(selectedobjects.Count > 0)
				{
					return selectedobjects[0];
				}

				return (IVisualEventReceiver)target.picked;
			}

			return new NullVisualEventReceiver();
		}

		private IVisualEventReceiver GetSelectionTargetEventReceiver()
		{
			return GetTargetEventReceiver(true);
		}

		private static Thing CreateThing(Vector2D pos) 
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
				General.Map.IsChanged = true;
				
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
		
		public List<Sector> GetControlLinedefTargetsSectors(Linedef linedef)
		{
			var targetSectors = new List<Sector>();

			if (linedef.Front == null)
				return targetSectors;

			foreach (Sector sector in General.Map.Map.Sectors)
				if (sector.Tags.Contains(linedef.Args[0]))
					targetSectors.Add(sector);

			return targetSectors;
		}

		public List<Sector> GetControlSectorTargetsSectors(Sector sector)
		{
			var targetSectors = new List<Sector>();

			foreach (Sidedef sidedef in sector.Sidedefs)
				targetSectors.AddRange(GetControlLinedefTargetsSectors(sidedef.Line));

			return targetSectors;
		}

		internal List<BaseVisualGeometrySector> GetVisualSurfacesByControlLinedef(Linedef linedef, bool floors = true, bool ceilings = true, bool backs = true)
		{
			var visualSurfaces = new List<BaseVisualGeometrySector>();

			foreach (Sector sector in GetControlLinedefTargetsSectors(linedef))
			{
				var vs = GetBaseVisualSector(sector);

				if (floors)
				{
					foreach (VisualFloor vf in vs.ExtraFloors)
						if (vf.GetControlSector() == sector)
							visualSurfaces.Add(vf);

					if (backs)
					{
						foreach (VisualFloor vf in vs.ExtraBackFloors)
							if (vf.GetControlSector() == sector)
								visualSurfaces.Add(vf);
					}
				}

				if (ceilings)
				{
					foreach (VisualCeiling vc in vs.ExtraCeilings)
						if (vc.GetControlSector() == sector)
							visualSurfaces.Add(vc);

					if (backs)
					{
						foreach (VisualCeiling vc in vs.ExtraBackCeilings)
							if (vc.GetControlSector() == sector)
								visualSurfaces.Add(vc);
					}
				}
			}

			return visualSurfaces;
		}

		internal List<BaseVisualGeometrySector> GetVisualSurfacesByControlSector(Sector sector, bool floors = true, bool ceilings = true, bool backs = true)
		{
			var visualFloors = new List<BaseVisualGeometrySector>();

			foreach (Sidedef sidedef in sector.Sidedefs)
				visualFloors.AddRange(GetVisualSurfacesByControlLinedef(sidedef.Line, floors, ceilings, backs));

			return visualFloors;
		}

		internal Dictionary<string, object> GetVisualObjectAsDictionary(object o)
		{
			var dict = new Dictionary<string, object>();

			if (o is VisualFloor && (o as VisualFloor).ExtraFloor == null)
			{
				var floor = o as VisualFloor;
				dict["type"] = "floor";
				dict["sector"] = floor.Sector.Sector;
			}
			else if (o is VisualCeiling && (o as VisualCeiling).ExtraFloor == null)
			{
				var ceiling = o as VisualCeiling;
				dict["type"] = "ceiling";
				dict["sector"] = ceiling.Sector.Sector;
			}
			else if (o is VisualCeiling)
			{
				var ceiling = o as VisualCeiling;
				dict["type"] = "3dfloor_top";
				dict["sector"] = ceiling.Sector.Sector;
				dict["controlLinedef"] = ceiling.ExtraFloor.Linedef;
			}
			else if (o is VisualMiddle3D || o is VisualMiddleBack)
			{
				var middle = o as VisualMiddle3D;
				dict["type"] = "3dfloor_side";
				dict["sidedef"] = middle.Sidedef;
				dict["sector"] = o is VisualMiddle3D ? middle.Sidedef.Other.Sector : middle.Sidedef.Sector;
				dict["controlLinedef"] = middle.ExtraFloor.Linedef;
			}
			else if (o is VisualFloor)
			{
				var floor = o as VisualFloor;
				dict["type"] = "3dfloor_bottom";
				dict["sector"] = floor.Sector.Sector;
				dict["controlLinedef"] = floor.ExtraFloor.Linedef;
			}
			else if (o is BaseVisualGeometrySidedef)
			{
				var middle = o as BaseVisualGeometrySidedef;
				dict["type"] = o is VisualUpper ? "side_upper" : o is VisualLower ? "side_lower" : "side_middle";
				dict["sidedef"] = middle.Sidedef;
			}

			return dict;
		}

		public List<Dictionary<string, object>> GetSelectedObjectsAsDictionary()
		{
			var list = new List<Dictionary<string, object>>();

			list.Select(o => GetVisualObjectAsDictionary(o));
			foreach (var o in selectedobjects)
				list.Add(GetVisualObjectAsDictionary(o));

			return list;
		}

		public Dictionary<string, object> GetHighlightedObjectAsDictionary()
		{
			return GetVisualObjectAsDictionary(HighlightedTarget);
		}

		internal List<Group3D> FindGroups3DWithObject(IVisualEventReceiver o)
		{
			if (General.Map.Map.GroupsByMapElement3D.ContainsKey(o.AsMapElement3D))
			{
				var groups = General.Map.Map.GroupsByMapElement3D[o.AsMapElement3D];
				groups.RemoveAll(g => General.Map.Map.CleanupGroup3D(g));
				return groups;
			}
			else
			{
				return new List<Group3D>();
			}
		}

		public Group3D FindSelectedGroup3D()
		{
			return General.Map.Map.Groups3D
				.Find(group =>
					group.Count == selectedobjects.Count &&
						selectedobjects.All(o => group.Contains(o.AsMapElement3D))
				);
		}

		#endregion

		#region ================== Actions

        private void ClearSelection(bool clearsectors, bool clearsidedefs, bool clearthings, bool clearvertices, bool clearslopehandles, bool displaystatus)
        {
			if(clearthings)
			{
				foreach(VisualSpringHandle handle in springheighthandles.Values) handle.Selected = false;
				foreach(VisualSpringHandle handle in springlandinghandles.Values) handle.Selected = false;
				springtrajectorysignature = long.MinValue;
			}
            selectedobjects.RemoveAll(obj =>
            {
                return ((obj is BaseVisualGeometrySector && clearsectors) ||
                        (obj is BaseVisualGeometrySidedef && clearsidedefs) ||
						((obj is BaseVisualThing || obj is VisualSpringHandle) && clearthings) ||
                        (obj is BaseVisualVertex && clearvertices) ||
						(obj is VisualSlope && clearslopehandles));
            });

            foreach (KeyValuePair<Sector, VisualSector> vs in allsectors)
            {
                if (vs.Value != null)
                {
                    BaseVisualSector bvs = (BaseVisualSector)vs.Value;
                    if (clearsectors)
                    {
                        if (bvs.Floor != null) bvs.Floor.Selected = false;
                        if (bvs.Ceiling != null) bvs.Ceiling.Selected = false;
                        foreach (VisualFloor vf in bvs.ExtraFloors) vf.Selected = false;
                        foreach (VisualCeiling vc in bvs.ExtraCeilings) vc.Selected = false;
                        foreach (VisualFloor vf in bvs.ExtraBackFloors) vf.Selected = false;
                        foreach (VisualCeiling vc in bvs.ExtraBackCeilings) vc.Selected = false;
                    }

                    if (clearsidedefs)
                    {
                        foreach (Sidedef sd in vs.Key.Sidedefs)
                        {
                            bvs.GetSidedefParts(sd).DeselectAllParts();
                        }
                    }
                }
            }

            if (clearthings)
            {
                foreach (KeyValuePair<Thing, VisualThing> vt in allthings)
                {
                    if (vt.Value != null)
                    {
                        BaseVisualThing bvt = (BaseVisualThing)vt.Value;
                        bvt.Selected = false;
                    }
                }
            }

            if (clearvertices)
            {
                if (General.Map.UDMF)
                {
                    foreach (KeyValuePair<Vertex, VisualVertexPair> pair in vertices) pair.Value.Deselect();
                }
            }

			if (clearslopehandles)
			{
				if (General.Map.UDMF)
				{
					VisualSlope oldsmartpivot = null;

					foreach (KeyValuePair<Sector, List<VisualSlope>> kvp in allslopehandles)
					{
						foreach (VisualSlope handle in kvp.Value)
						{
							if (handle.SmartPivot)
								oldsmartpivot = handle;

							handle.Selected = false;
							handle.Pivot = false;
							handle.SmartPivot = false;
						}
					}

					usedslopehandles.Clear();

					if (target.picked is VisualSlope)
					{
						usedslopehandles.Add((VisualSlope)target.picked);

						if (oldsmartpivot != null)
						{
							oldsmartpivot.SmartPivot = true;
							usedslopehandles.Add(oldsmartpivot);
						}
					}
				}
			}

			if (displaystatus)
            {
               General.Interface.DisplayStatus(StatusType.Selection, string.Empty);
            }
        }

        [BeginAction("clearselection", BaseAction = true)]
		public void ClearSelection()
		{
            ClearSelection(true, true, true, true, true, true);
			SelectedGroup3D = null;
		}

		[BeginAction("visualselect", BaseAction = true)]
		public void BeginSelect()
		{
			PreActionNoChange();
			PickTargetUnlocked();
			GetSelectionTargetEventReceiver().OnSelectBegin();
			PostAction(false, false);
		}

		[EndAction("visualselect", BaseAction = true)]
		public void EndSelect()
		{
			IVisualEventReceiver target = GetSelectionTargetEventReceiver();
			target.OnSelectEnd();

			bool rangeselected = false;
			if(General.Interface.ShiftState && General.Interface.CtrlState && target.Selected
				&& target is BaseVisualGeometrySidedef)
			{
				rangeselected = TrySelectTextureRange((BaseVisualGeometrySidedef)target);
			}

			if(!rangeselected && (General.Interface.ShiftState || General.Interface.CtrlState) && selectedobjects.Count > 0) 
			{
				if (General.Interface.AltState || !BuilderPlug.Me.UseBuggyFloodSelect)
				{
					target.SelectNeighbours(target.Selected, General.Interface.ShiftState, General.Interface.CtrlState, General.Interface.AltState);
				}
				else
				{
					IVisualEventReceiver[] selection = new IVisualEventReceiver[selectedobjects.Count];
					selectedobjects.CopyTo(selection);

					foreach (IVisualEventReceiver obj in selection)
						obj.SelectNeighbours(target.Selected, General.Interface.ShiftState, General.Interface.CtrlState, false);
				}
			}

			Renderer.ShowSelection = true;
			Renderer.ShowHighlight = true;
			PostAction(false, false);
		}

		private bool TrySelectTextureRange(BaseVisualGeometrySidedef end)
		{
			BaseVisualGeometrySidedef start = null;
			if(end.Sidedef == null || end.Sidedef.IsDisposed || end.Sidedef.Sector == null)
				return true;

			string texture = end.GetTextureName();
			for(int i = selectedobjects.Count - 1; i >= 0; i--)
			{
				BaseVisualGeometrySidedef candidate = selectedobjects[i] as BaseVisualGeometrySidedef;
				if(candidate == null || candidate == end || candidate.Sidedef == null
					|| candidate.Sidedef.IsDisposed) continue;
				if(string.Equals(candidate.GetTextureName(), texture, StringComparison.OrdinalIgnoreCase))
				{
					start = candidate;
					break;
				}
			}

			if(start == null)
			{
				SetActionResult("Wall range start selected. Ctrl+Shift-click the other connected wall face.");
				return true;
			}

			Queue<BaseVisualGeometrySidedef> pending = new Queue<BaseVisualGeometrySidedef>();
			Dictionary<BaseVisualGeometrySidedef, BaseVisualGeometrySidedef> previous
				= new Dictionary<BaseVisualGeometrySidedef, BaseVisualGeometrySidedef>();
			pending.Enqueue(start);
			previous.Add(start, null);

			while(pending.Count > 0 && !previous.ContainsKey(end))
			{
				BaseVisualGeometrySidedef current = pending.Dequeue();
				foreach(BaseVisualGeometrySidedef next in GetTextureRangeNeighbours(current, texture))
				{
					if(previous.ContainsKey(next)) continue;
					previous.Add(next, current);
					pending.Enqueue(next);
					if(next == end) break;
				}
			}

			if(!previous.ContainsKey(end))
			{
				SetActionResult("No connected matching-texture path was found between the selected surfaces.");
				return true;
			}

			int pathcount = 0;
			for(BaseVisualGeometrySidedef current = end; current != null; current = previous[current])
			{
				pathcount++;
				if(!current.Selected)
				{
					current.Selected = true;
					AddSelectedObject(current);
				}
			}

			SetActionResult("Selected matching texture range (" + pathcount + " surfaces).");
			return true;
		}

		private IEnumerable<BaseVisualGeometrySidedef> GetTextureRangeNeighbours(
			BaseVisualGeometrySidedef current, string texture)
		{
			if(current.Sidedef == null || current.Sidedef.IsDisposed || current.Sidedef.Line == null)
				yield break;

			Rectangle currentrect = BuilderModesTools.GetSidedefPartSize(current);
			if(currentrect.Width == 0 || currentrect.Height == 0) yield break;

			HashSet<BaseVisualGeometrySidedef> yielded = new HashSet<BaseVisualGeometrySidedef>();
			for(int direction = 0; direction < 2; direction++)
			{
				bool forward = (direction == 0);
				Vertex vertex;
				if(forward)
					vertex = current.Sidedef.IsFront ? current.Sidedef.Line.End : current.Sidedef.Line.Start;
				else
					vertex = current.Sidedef.IsFront ? current.Sidedef.Line.Start : current.Sidedef.Line.End;

				foreach(Linedef line in vertex.Linedefs)
				{
					if(line == null || line.IsDisposed || line == current.Sidedef.Line) continue;

					Sidedef side = null;
					if(forward)
					{
						if(line.Start == vertex) side = line.Front;
						else if(line.End == vertex) side = line.Back;
					}
					else
					{
						if(line.Start == vertex) side = line.Back;
						else if(line.End == vertex) side = line.Front;
					}

					if(side == null || side.IsDisposed || side.Sector == null || side.Sector.IsDisposed)
						continue;

					BaseVisualSector visualsector = GetBaseVisualSector(side.Sector);
					if(visualsector == null) continue;
					visualsector.PrepareSidedefGeometry(side);
					VisualSidedefParts parts = visualsector.GetSidedefParts(side);
					List<BaseVisualGeometrySidedef> candidates = new List<BaseVisualGeometrySidedef>(8);
					if(parts.lower != null) candidates.Add(parts.lower);
					if(parts.middlesingle != null) candidates.Add(parts.middlesingle);
					if(parts.middledouble != null) candidates.Add(parts.middledouble);
					if(parts.upper != null) candidates.Add(parts.upper);
					if(parts.middle3d != null) candidates.AddRange(parts.middle3d);
					if(parts.middleback != null) candidates.AddRange(parts.middleback);

					foreach(BaseVisualGeometrySidedef candidate in candidates)
					{
						if(candidate == null || candidate.Triangles < 1
							|| !string.Equals(candidate.GetTextureName(), texture, StringComparison.OrdinalIgnoreCase)) continue;

						Rectangle candidaterect = BuilderModesTools.GetSidedefPartSize(candidate);
						if(candidaterect.Width == 0 || candidaterect.Height == 0
							|| !candidaterect.IntersectsWith(currentrect)) continue;

						if(yielded.Add(candidate)) yield return candidate;
					}
				}
			}
		}

		[BeginAction("visualedit", BaseAction = true)]
		public void BeginEdit()
		{
			PreAction(UndoGroup.None);
			GetTargetEventReceiver(false).OnEditBegin();
			PostAction();
		}

		[EndAction("visualedit", BaseAction = true)]
		public void EndEdit()
		{
			PreActionNoChange();
			GetTargetEventReceiver(false).OnEditEnd();
			PostAction();
		}

		[BeginAction("raisesector8")]
		public void RaiseSector8()
		{
			PreAction(UndoGroup.SectorHeightChange);
			List<IVisualEventReceiver> objs = GetSelectedObjects(true, true, true, true, true, true);
			bool hasvisualslopehandles = objs.Any(o => o is VisualSlope);
			foreach (IVisualEventReceiver i in objs)
				if (!hasvisualslopehandles || (hasvisualslopehandles && i is VisualSlope))
					i.OnChangeTargetHeight(8);
			PostAction(true, true, true);
		}

		[BeginAction("lowersector8")]
		public void LowerSector8()
		{
			PreAction(UndoGroup.SectorHeightChange);
			List<IVisualEventReceiver> objs = GetSelectedObjects(true, true, true, true, true, true);
			bool hasvisualslopehandles = objs.Any(o => o is VisualSlope);
			foreach (IVisualEventReceiver i in objs)
				if (!hasvisualslopehandles || (hasvisualslopehandles && i is VisualSlope))
					i.OnChangeTargetHeight(-8);
			PostAction(true, true, true);
		}

	    [BeginAction("raisesector1")]
	    public void RaiseSector1() {
	        PreAction(UndoGroup.SectorHeightChange);
			List<IVisualEventReceiver> objs = GetSelectedObjects(true, true, true, true, true, true);
			bool hasvisualslopehandles = objs.Any(o => o is VisualSlope);
			foreach (IVisualEventReceiver i in objs)
				if (!hasvisualslopehandles || (hasvisualslopehandles && i is VisualSlope))
					i.OnChangeTargetHeight(1);
			PostAction(true, true, true);
	    }

	    [BeginAction("lowersector1")]
	    public void LowerSector1() {
	        PreAction(UndoGroup.SectorHeightChange);
			List<IVisualEventReceiver> objs = GetSelectedObjects(true, true, true, true, true, true);
			bool hasvisualslopehandles = objs.Any(o => o is VisualSlope);
			foreach (IVisualEventReceiver i in objs)
				if (!hasvisualslopehandles || (hasvisualslopehandles && i is VisualSlope))
					i.OnChangeTargetHeight(-1);
			PostAction(true, true, true);
	    }

	    [BeginAction("raisesector128")]
	    public void RaiseSector128() {
	        PreAction(UndoGroup.SectorHeightChange);
			List<IVisualEventReceiver> objs = GetSelectedObjects(true, true, true, true, true, true);
			bool hasvisualslopehandles = objs.Any(o => o is VisualSlope);
			foreach (IVisualEventReceiver i in objs)
				if (!hasvisualslopehandles || (hasvisualslopehandles && i is VisualSlope))
					i.OnChangeTargetHeight(128);
			PostAction(true, true, true);
	    }

	    [BeginAction("lowersector128")]
	    public void LowerSector128() {
	        PreAction(UndoGroup.SectorHeightChange);
			List<IVisualEventReceiver> objs = GetSelectedObjects(true, true, true, true, true, true);
			bool hasvisualslopehandles = objs.Any(o => o is VisualSlope);
			foreach (IVisualEventReceiver i in objs)
				if (!hasvisualslopehandles || (hasvisualslopehandles && i is VisualSlope))
					i.OnChangeTargetHeight(-128);
			PostAction(true, true, true);
	    }

		[BeginAction("raisemapelementbygridsize")]
		public void RaiseMapElementByGridSize()
		{
			PreAction(UndoGroup.SectorHeightChange);
			List<IVisualEventReceiver> objs = GetSelectedObjects(true, true, true, true, true, true);
			bool hasvisualslopehandles = objs.Any(o => o is VisualSlope);
			foreach (IVisualEventReceiver i in objs)
				if (!hasvisualslopehandles || (hasvisualslopehandles && i is VisualSlope))
					i.OnChangeTargetHeight(General.Map.Grid.GridSize);
			PostAction(true, true, true);
		}

		[BeginAction("lowermapelementbygridsize")]
		public void LowerMapElementByGridSize()
		{
			PreAction(UndoGroup.SectorHeightChange);
			List<IVisualEventReceiver> objs = GetSelectedObjects(true, true, true, true, true, true);
			bool hasvisualslopehandles = objs.Any(o => o is VisualSlope);
			foreach (IVisualEventReceiver i in objs)
				if (!hasvisualslopehandles || (hasvisualslopehandles && i is VisualSlope))
					i.OnChangeTargetHeight(-General.Map.Grid.GridSize);
			PostAction(true, true, true);
		}


		[BeginAction("raisesectortonearest")]
		public void RaiseSectorToNearest() 
		{
			List<VisualSidedefSlope> selectedhandles = GetSelectedSlopeHandles();

			if (selectedhandles.Count > 0)
			{
				if (selectedhandles.Count > 1)
				{
					General.Interface.DisplayStatus(StatusType.Warning, "Can only raise to nearest when one visual slope handle is selected");
					return;
				}

				int startheight = (int)Math.Round(selectedhandles[0].GetCenterPoint().z);
				int targetheight = int.MaxValue;

				foreach (KeyValuePair<Sector, List<VisualSlope>> kvp in sidedefslopehandles)
				{
					foreach (VisualSidedefSlope handle in kvp.Value)
					{
						if (handle != selectedhandles[0] && handle.Sidedef.Line == selectedhandles[0].Sidedef.Line)
						{
							int z = (int)Math.Round(handle.GetCenterPoint().z);

							if (z > startheight && z < targetheight)
								targetheight = z;
						}
					}
				}

				if (targetheight != int.MaxValue)
				{
					PreAction(UndoGroup.SectorHeightChange);
					selectedhandles[0].OnChangeTargetHeight(targetheight - startheight);
					PostAction(true, true, true);
				}
				else
				{
					General.Interface.DisplayStatus(StatusType.Warning, "Can't raise: already at the highest level");
				}
			}
			else
			{
				Dictionary<Sector, VisualFloor> floors = new Dictionary<Sector, VisualFloor>();
				Dictionary<Sector, VisualCeiling> ceilings = new Dictionary<Sector, VisualCeiling>();
				List<BaseVisualThing> things = new List<BaseVisualThing>();
				bool withinSelection = General.Interface.CtrlState;

				if (selectedobjects.Count == 0)
				{
					if (target.picked is VisualFloor)
					{
						VisualFloor vf = (VisualFloor)target.picked;
						floors[vf.Level.sector] = vf;
					}
					else if (target.picked is VisualCeiling)
					{
						VisualCeiling vc = (VisualCeiling)target.picked;
						ceilings[vc.Level.sector] = vc;
					}
					else if (target.picked is BaseVisualThing)
					{
						things.Add((BaseVisualThing)target.picked);
					}
				}
				else
				{
					foreach (IVisualEventReceiver i in selectedobjects)
					{
						if (i is VisualFloor)
						{
							VisualFloor vf = (VisualFloor)i;
							floors[vf.Level.sector] = vf;
						}
						else if (i is VisualCeiling)
						{
							VisualCeiling vc = (VisualCeiling)i;
							ceilings[vc.Level.sector] = vc;
						}
						else if (i is BaseVisualThing)
						{
							things.Add((BaseVisualThing)i);
						}
					}
				}

				if (floors.Count + ceilings.Count == 0 && (things.Count == 0 || !General.Map.FormatInterface.HasThingHeight))
				{
					General.Interface.DisplayStatus(StatusType.Warning, "No suitable objects found!");
					return;
				}

				if (withinSelection)
				{
					string s = string.Empty;

					if (floors.Count == 1) s = "floors";

					if (ceilings.Count == 1)
					{
						if (!string.IsNullOrEmpty(s)) s += " and ";
						s += "ceilings";
					}

					if (!string.IsNullOrEmpty(s))
					{
						General.Interface.DisplayStatus(StatusType.Warning, "Can't do: at least 2 selected " + s + " are required!");
						return;
					}
				}

				int maxSelectedHeight = int.MinValue;
				int minSelectedCeilingHeight = int.MaxValue;
				int targetCeilingHeight = int.MaxValue;

				foreach (KeyValuePair<Sector, VisualCeiling> group in ceilings)
				{
					if (group.Key.CeilHeight > maxSelectedHeight) maxSelectedHeight = group.Key.CeilHeight;
				}

				if (withinSelection)
				{
					targetCeilingHeight = maxSelectedHeight;
				}
				else
				{
					foreach (Sector s in BuilderModesTools.GetSectorsAround(this, ceilings.Keys))
					{
						if (s.FloorHeight < targetCeilingHeight && s.FloorHeight > maxSelectedHeight)
							targetCeilingHeight = s.FloorHeight;
						else if (s.CeilHeight < targetCeilingHeight && s.CeilHeight > maxSelectedHeight)
							targetCeilingHeight = s.CeilHeight;
					}
				}

				maxSelectedHeight = int.MinValue;
				int targetFloorHeight = int.MaxValue;

				foreach (KeyValuePair<Sector, VisualFloor> group in floors)
				{
					if (group.Key.FloorHeight > maxSelectedHeight) maxSelectedHeight = group.Key.FloorHeight;
					if (group.Key.CeilHeight < minSelectedCeilingHeight) minSelectedCeilingHeight = group.Key.CeilHeight;
				}

				if (withinSelection)
				{
					if (minSelectedCeilingHeight < maxSelectedHeight)
					{
						General.Interface.DisplayStatus(StatusType.Warning, "Can't do: lowest ceiling is lower than highest floor!");
						return;
					}
					targetFloorHeight = maxSelectedHeight;
				}
				else
				{
					foreach (Sector s in BuilderModesTools.GetSectorsAround(this, floors.Keys))
					{
						if (s.FloorHeight > maxSelectedHeight && s.FloorHeight < targetFloorHeight && s.FloorHeight <= minSelectedCeilingHeight)
							targetFloorHeight = s.FloorHeight;
						else if (s.CeilHeight > maxSelectedHeight && s.CeilHeight < targetFloorHeight && s.CeilHeight <= minSelectedCeilingHeight)
							targetFloorHeight = s.CeilHeight;
					}
				}

				string alignFailDescription = string.Empty;

				if (floors.Count > 0 && targetFloorHeight == int.MaxValue)
				{
					if (!withinSelection && minSelectedCeilingHeight > maxSelectedHeight)
					{
						targetFloorHeight = minSelectedCeilingHeight;
					}
					else
					{
						alignFailDescription = floors.Count > 1 ? "floors" : "floor";
					}
				}

				if (ceilings.Count > 0 && targetCeilingHeight == int.MaxValue)
				{
					if (!string.IsNullOrEmpty(alignFailDescription)) alignFailDescription += " and ";
					alignFailDescription += ceilings.Count > 1 ? "ceilings" : "ceiling";
				}

				if (!string.IsNullOrEmpty(alignFailDescription))
				{
					General.Interface.DisplayStatus(StatusType.Warning, "Unable to align selected " + alignFailDescription + "!");
					return;
				}

				PreAction(UndoGroup.SectorHeightChange);

				if (floors.Count > 0)
				{
					foreach (KeyValuePair<Sector, VisualFloor> group in floors)
					{
						if (targetFloorHeight != group.Key.FloorHeight)
							group.Value.OnChangeTargetHeight(targetFloorHeight - group.Key.FloorHeight);
					}
				}

				if (ceilings.Count > 0)
				{
					foreach (KeyValuePair<Sector, VisualCeiling> group in ceilings)
					{
						if (targetCeilingHeight != group.Key.CeilHeight)
							group.Value.OnChangeTargetHeight(targetCeilingHeight - group.Key.CeilHeight);
					}
				}

				if (General.Map.FormatInterface.HasThingHeight)
				{
					foreach (BaseVisualThing vt in things)
					{
						if (vt.Thing.Sector == null) continue;
						SectorData sd = GetSectorData(vt.Thing.Sector);
						vt.OnMove(new Vector3D(vt.Thing.Position, BuilderModesTools.GetHigherThingZ(this, sd, vt)));
					}
				}

				PostAction(true, true, true);
			}
		}

		[BeginAction("lowersectortonearest")]
		public void LowerSectorToNearest() 
		{
			List<VisualSidedefSlope> selectedhandles = GetSelectedSlopeHandles();

			if (selectedhandles.Count > 0)
			{
				if (selectedhandles.Count > 1)
				{
					General.Interface.DisplayStatus(StatusType.Warning, "Can only lower to nearest when one visual slope handle is selected");
					return;
				}

				int startheight = (int)Math.Round(selectedhandles[0].GetCenterPoint().z);
				int targetheight = int.MinValue;

				foreach (KeyValuePair<Sector, List<VisualSlope>> kvp in sidedefslopehandles)
				{
					foreach (VisualSidedefSlope handle in kvp.Value)
					{
						if (handle != selectedhandles[0] && handle.Sidedef.Line == selectedhandles[0].Sidedef.Line)
						{
							int z = (int)Math.Round(handle.GetCenterPoint().z);

							if (z < startheight && z > targetheight)
								targetheight = z;
						}
					}
				}

				if (targetheight != int.MinValue)
				{
					PreAction(UndoGroup.SectorHeightChange);
					selectedhandles[0].OnChangeTargetHeight(-(startheight - targetheight));
					PostAction(true, true, true);
				}
				else
				{
					General.Interface.DisplayStatus(StatusType.Warning, "Can't lower: already at the lowest level");
				}
			}
			else
			{
				Dictionary<Sector, VisualFloor> floors = new Dictionary<Sector, VisualFloor>();
				Dictionary<Sector, VisualCeiling> ceilings = new Dictionary<Sector, VisualCeiling>();
				List<BaseVisualThing> things = new List<BaseVisualThing>();
				bool withinSelection = General.Interface.CtrlState;

				if (selectedobjects.Count == 0)
				{
					if (target.picked is VisualFloor)
					{
						VisualFloor vf = (VisualFloor)target.picked;
						floors[vf.Level.sector] = vf;
					}
					else if (target.picked is VisualCeiling)
					{
						VisualCeiling vc = (VisualCeiling)target.picked;
						ceilings[vc.Level.sector] = vc;
					}
					else if (target.picked is BaseVisualThing)
					{
						things.Add((BaseVisualThing)target.picked);
					}
				}
				else
				{
					foreach (IVisualEventReceiver i in selectedobjects)
					{
						if (i is VisualFloor)
						{
							VisualFloor vf = (VisualFloor)i;
							floors[vf.Level.sector] = vf;
						}
						else if (i is VisualCeiling)
						{
							VisualCeiling vc = (VisualCeiling)i;
							ceilings[vc.Level.sector] = vc;
						}
						else if (i is BaseVisualThing)
						{
							things.Add((BaseVisualThing)i);
						}
					}
				}

				if (floors.Count + ceilings.Count == 0 && (things.Count == 0 || !General.Map.FormatInterface.HasThingHeight))
				{
					General.Interface.DisplayStatus(StatusType.Warning, "No suitable objects found!");
					return;
				}

				if (withinSelection)
				{
					string s = string.Empty;

					if (floors.Count == 1) s = "floors";

					if (ceilings.Count == 1)
					{
						if (!string.IsNullOrEmpty(s)) s += " and ";
						s += "ceilings";
					}

					if (!string.IsNullOrEmpty(s))
					{
						General.Interface.DisplayStatus(StatusType.Warning, "Can't do: at least 2 selected " + s + " are required!");
						return;
					}
				}

				int minSelectedHeight = int.MaxValue;
				int targetFloorHeight = int.MinValue;

				foreach (KeyValuePair<Sector, VisualFloor> group in floors)
				{
					if (group.Key.FloorHeight < minSelectedHeight) minSelectedHeight = group.Key.FloorHeight;
				}

				if (withinSelection)
				{
					targetFloorHeight = minSelectedHeight;
				}
				else
				{
					foreach (Sector s in BuilderModesTools.GetSectorsAround(this, floors.Keys))
					{
						if (s.CeilHeight > targetFloorHeight && s.CeilHeight < minSelectedHeight)
							targetFloorHeight = s.CeilHeight;
						else if (s.FloorHeight > targetFloorHeight && s.FloorHeight < minSelectedHeight)
							targetFloorHeight = s.FloorHeight;
					}
				}

				minSelectedHeight = int.MaxValue;
				int maxSelectedFloorHeight = int.MinValue;
				int targetCeilingHeight = int.MinValue;

				foreach (KeyValuePair<Sector, VisualCeiling> group in ceilings)
				{
					if (group.Key.CeilHeight < minSelectedHeight) minSelectedHeight = group.Key.CeilHeight;
					if (group.Key.FloorHeight > maxSelectedFloorHeight) maxSelectedFloorHeight = group.Key.FloorHeight;
				}

				if (withinSelection)
				{
					if (minSelectedHeight < maxSelectedFloorHeight)
					{
						General.Interface.DisplayStatus(StatusType.Warning, "Can't do: lowest ceiling is lower than highest floor!");
						return;
					}
					targetCeilingHeight = minSelectedHeight;
				}
				else
				{
					foreach (Sector s in BuilderModesTools.GetSectorsAround(this, ceilings.Keys))
					{
						if (s.CeilHeight > targetCeilingHeight && s.CeilHeight < minSelectedHeight && s.CeilHeight >= maxSelectedFloorHeight)
							targetCeilingHeight = s.CeilHeight;
						else if (s.FloorHeight > targetCeilingHeight && s.FloorHeight < minSelectedHeight && s.FloorHeight >= maxSelectedFloorHeight)
							targetCeilingHeight = s.FloorHeight;
					}
				}

				string alignFailDescription = string.Empty;

				if (floors.Count > 0 && targetFloorHeight == int.MinValue)
					alignFailDescription = floors.Count > 1 ? "floors" : "floor";

				if (ceilings.Count > 0 && targetCeilingHeight == int.MinValue)
				{
					if (!withinSelection && maxSelectedFloorHeight < minSelectedHeight)
					{
						targetCeilingHeight = maxSelectedFloorHeight;
					}
					else
					{
						if (!string.IsNullOrEmpty(alignFailDescription)) alignFailDescription += " and ";
						alignFailDescription += ceilings.Count > 1 ? "ceilings" : "ceiling";
					}
				}

				if (!string.IsNullOrEmpty(alignFailDescription))
				{
					General.Interface.DisplayStatus(StatusType.Warning, "Unable to align selected " + alignFailDescription + "!");
					return;
				}

				PreAction(UndoGroup.SectorHeightChange);

				if (floors.Count > 0)
				{
					foreach (KeyValuePair<Sector, VisualFloor> group in floors)
					{
						if (targetFloorHeight != group.Key.FloorHeight)
							group.Value.OnChangeTargetHeight(targetFloorHeight - group.Key.FloorHeight);
					}
				}

				if (ceilings.Count > 0)
				{
					foreach (KeyValuePair<Sector, VisualCeiling> group in ceilings)
					{
						if (targetCeilingHeight != group.Key.CeilHeight)
							group.Value.OnChangeTargetHeight(targetCeilingHeight - group.Key.CeilHeight);
					}
				}

				if (General.Map.FormatInterface.HasThingHeight)
				{
					foreach (BaseVisualThing vt in things)
					{
						if (vt.Thing.Sector == null) continue;
						SectorData sd = GetSectorData(vt.Thing.Sector);
						vt.OnMove(new Vector3D(vt.Thing.Position, BuilderModesTools.GetLowerThingZ(this, sd, vt)));
					}
				}

				PostAction(true, true, true);
			}
		}

		[BeginAction("matchbrightness")]
		public void MatchBrightness() 
		{
			if(!General.Map.UDMF) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "'Match Brightness' action works only in UDMF map format!");
				return;
			}

			if(selectedobjects.Count == 0) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "'Match Brightness' action requires a selection!");
				return;
			}

			IVisualEventReceiver highlighted = (IVisualEventReceiver)target.picked;

			if(highlighted is BaseVisualThing) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Highlight a surface, to which you want to match the brightness.");
				return;
			}

			int targetbrightness;
			if(highlighted is VisualFloor) 
			{
				VisualFloor v = (VisualFloor)highlighted;
				targetbrightness = v.Level.sector.Fields.GetValue("lightfloor", 0);
				if(!v.Level.sector.Fields.GetValue("lightfloorabsolute", false)) 
				{
					targetbrightness += v.Level.sector.Brightness;
				}
			} 
			else if(highlighted is VisualCeiling) 
			{
				VisualCeiling v = (VisualCeiling)highlighted;
				targetbrightness = v.Level.sector.Fields.GetValue("lightceiling", 0);
				if(!v.Level.sector.Fields.GetValue("lightceilingabsolute", false)) 
				{
					targetbrightness += v.Level.sector.Brightness;
				}
			} 
			else if(highlighted is VisualUpper || highlighted is VisualMiddleSingle || highlighted is VisualMiddleDouble || highlighted is VisualLower) 
			{
				BaseVisualGeometrySidedef v = (BaseVisualGeometrySidedef)highlighted;
				targetbrightness = v.Sidedef.Fields.GetValue("light", 0);
				if(!v.Sidedef.Fields.GetValue("lightabsolute", false)) 
				{
					targetbrightness += v.Sidedef.Sector.Brightness;
				}
			} 
			else if(highlighted is VisualMiddle3D) 
			{
				VisualMiddle3D v = (VisualMiddle3D)highlighted;
				Sidedef sd = v.GetControlLinedef().Front;
				if(sd == null) 
				{
					General.Interface.DisplayStatus(StatusType.Warning, "Highlight a surface, to which you want to match the brightness.");
					return;
				}
				targetbrightness = sd.Fields.GetValue("light", 0);
				if(!sd.Fields.GetValue("lightabsolute", false)) 
				{
					targetbrightness += sd.Sector.Brightness;
				}

			} 
			else 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Highlight a surface, to which you want to match the brightness.");
				return;
			}

			CreateUndo("Match Brightness");
			targetbrightness = General.Clamp(targetbrightness, 0, 255);

			foreach(IVisualEventReceiver obj in selectedobjects) 
			{
				if(obj == highlighted) continue;

				if(obj is VisualFloor) 
				{
					VisualFloor v = (VisualFloor)obj;
					v.Level.sector.Fields.BeforeFieldsChange();
					v.Sector.Changed = true;

					if(v.Level.sector.Fields.GetValue("lightfloorabsolute", false)) 
					{
						v.Level.sector.Fields["lightfloor"] = new UniValue(UniversalType.Integer, targetbrightness);
					} 
					else 
					{
						UniFields.SetInteger(v.Level.sector.Fields, "lightfloor", targetbrightness - v.Level.sector.Brightness, 0);
					}

					v.Sector.UpdateSectorGeometry(false);
				} 
				else if(obj is VisualCeiling) 
				{
					VisualCeiling v = (VisualCeiling)obj;
					v.Level.sector.Fields.BeforeFieldsChange();
					v.Sector.Changed = true;
					v.Sector.Sector.UpdateNeeded = true;

					if(v.Level.sector.Fields.GetValue("lightceilingabsolute", false)) 
					{
						v.Level.sector.Fields["lightceiling"] = new UniValue(UniversalType.Integer, targetbrightness);
					} 
					else 
					{
						UniFields.SetInteger(v.Level.sector.Fields, "lightceiling", targetbrightness - v.Level.sector.Brightness, 0);
					}

					v.Sector.UpdateSectorGeometry(false);
				} 
				else if(obj is VisualUpper || obj is VisualMiddleSingle || obj is VisualMiddleDouble || obj is VisualLower) 
				{
					BaseVisualGeometrySidedef v = (BaseVisualGeometrySidedef)obj;
					v.Sidedef.Fields.BeforeFieldsChange();
					v.Sector.Changed = true;

					if(v.Sidedef.Fields.GetValue("lightabsolute", false)) 
					{
						v.Sidedef.Fields["light"] = new UniValue(UniversalType.Integer, targetbrightness);
					} 
					else 
					{
						UniFields.SetInteger(v.Sidedef.Fields, "light", targetbrightness - v.Sidedef.Sector.Brightness, 0);
					}

					Tools.UpdateLightFogFlag(v.Sidedef);
				}
			}

			General.Interface.DisplayStatus(StatusType.Action, "Matched brightness for " + selectedobjects.Count + " surfaces.");
			Interface_OnSectorEditFormValuesChanged(this, EventArgs.Empty);
		}

		[BeginAction("showvisualthings")]
		public void ShowVisualThings()
		{
			BuilderPlug.Me.ShowVisualThings++;
			if(BuilderPlug.Me.ShowVisualThings > 2) BuilderPlug.Me.ShowVisualThings = 0;

			string shortmessage = "Thing visibility is now " + (BuilderPlug.Me.ShowVisualThings > 0 ? (BuilderPlug.Me.ShowVisualThings > 1 ? "ON" : "SPRITE ONLY") : "OFF") + ".";
			string message = shortmessage;
			string key = Actions.Action.GetShortcutKeyDesc(General.Actions.Current.ShortcutKey);

			if (!string.IsNullOrEmpty(key))
				message += $" Press '{key}' to change.";

			General.ToastManager.ShowToast("showvisualthings", ToastType.INFO, "Changed thing visibility", message, new StatusInfo(StatusType.Action, shortmessage));
		}

		[BeginAction("raisebrightness8")]
		public void RaiseBrightness8()
		{
			bool local = General.Interface.AltState;
			PreAction(UndoGroup.SectorBrightnessChange);
			List<IVisualEventReceiver> objs = GetSelectedObjects(true, true, false, false, false);
			foreach(IVisualEventReceiver i in objs) i.OnChangeTargetBrightness(true, local);
			PostAction();
		}

		[BeginAction("lowerbrightness8")]
		public void LowerBrightness8()
		{
			bool local = General.Interface.AltState;
			PreAction(UndoGroup.SectorBrightnessChange);
			List<IVisualEventReceiver> objs = GetSelectedObjects(true, true, false, false, false);
			foreach(IVisualEventReceiver i in objs) i.OnChangeTargetBrightness(false, local);
			PostAction();
		}

		[BeginAction("movetextureleft")]	public void MoveTextureLeft1() { MoveTextureByOffset(-1, 0); }
		[BeginAction("movetextureright")]	public void MoveTextureRight1() { MoveTextureByOffset(1, 0); }
		[BeginAction("movetextureup")]		public void MoveTextureUp1() { MoveTextureByOffset(0, -1); }
		[BeginAction("movetexturedown")]	public void MoveTextureDown1() { MoveTextureByOffset(0, 1); }
		[BeginAction("movetextureleft8")]	public void MoveTextureLeft8() { MoveTextureByOffset(-8, 0); }
		[BeginAction("movetextureright8")]	public void MoveTextureRight8() { MoveTextureByOffset(8, 0); }
		[BeginAction("movetextureup8")]		public void MoveTextureUp8() { MoveTextureByOffset(0, -8); }
		[BeginAction("movetexturedown8")]	public void MoveTextureDown8() { MoveTextureByOffset(0, 8); }
		[BeginAction("movetextureleftgs")]	public void MoveTextureLeftGrid() { MoveTextureByOffset(-General.Map.Grid.GridSize, 0); }
		[BeginAction("movetexturerightgs")]	public void MoveTextureRightGrid() { MoveTextureByOffset(General.Map.Grid.GridSize, 0); }
		[BeginAction("movetextureupgs")]	public void MoveTextureUpGrid() { MoveTextureByOffset(0, -General.Map.Grid.GridSize); }
		[BeginAction("movetexturedowngs")]	public void MoveTextureDownGrid() { MoveTextureByOffset(0, General.Map.Grid.GridSize); }

		private void MoveTextureByOffset(int ox, int oy)
		{
			PreAction(UndoGroup.TextureOffsetChange);
			BeginTextureEditBatch();
			try
			{
				IEnumerable<IVisualEventReceiver> objs = RemoveDuplicateSidedefs(GetSelectedObjects(true, true, false, false, false));

				HashSet<Sidedef> processed = new HashSet<Sidedef>();
				foreach (IVisualEventReceiver i in objs)
				{
					if (i is VisualMiddle3D)
					{
						VisualMiddle3D vm = i as VisualMiddle3D;
						Sidedef controlside;
						if(vm.TryGetControlSide(out controlside) && processed.Add(controlside))
						{
							i.OnChangeTextureOffset(ox, oy, true);
						}
					}
					else
						i.OnChangeTextureOffset(ox, oy, true);
				}
			}
			finally { EndTextureEditBatch(redraw: false); }
			PostAction();
		}

		[BeginAction("scaleup")]	public void ScaleTextureUp() { ScaleTexture(1, 1); }
		[BeginAction("scaledown")]  public void ScaleTextureDown() { ScaleTexture(-1, -1); }
		[BeginAction("scaleupx")]   public void ScaleTextureUpX() { ScaleTexture(1, 0); }
		[BeginAction("scaledownx")] public void ScaleTextureDownX() { ScaleTexture(-1, 0); }
		[BeginAction("scaleupy")]   public void ScaleTextureUpY() { ScaleTexture(0, 1); } 
		[BeginAction("scaledowny")] public void ScaleTextureDownY() { ScaleTexture(0, -1); }
		[BeginAction("scalemultiply")] public void ScaleTextureMultiply() { ScaleTexture(2, 2); }
		[BeginAction("scaledivide")] public void ScaleTextureDivide() { ScaleTexture(-2, -2); }
		[BeginAction("invertscalex")] public void ScaleInvertX() { ScaleTexture(3, 0); }
		[BeginAction("invertscaley")] public void ScaleInvertY() { ScaleTexture(0, 3); }

		private void ScaleTexture(int incrementx, int incrementy)
		{
			PreAction(UndoGroup.TextureScaleChange);
			IEnumerable<IVisualEventReceiver> objs = RemoveDuplicateSidedefs(GetSelectedObjects(true, true, true, false, false));

			HashSet<Sidedef> processed = new HashSet<Sidedef>();
			foreach (IVisualEventReceiver i in objs)
			{
				if (i is VisualMiddle3D)
				{
					VisualMiddle3D vm = i as VisualMiddle3D;
					if (!processed.Contains(vm.ExtraFloor.Linedef.Front))
					{
						processed.Add(vm.ExtraFloor.Linedef.Front);
						i.OnChangeScale(incrementx, incrementy);
					}
				}
				else
					i.OnChangeScale(incrementx, incrementy);
			}

			PostAction();
		}

		[BeginAction("textureselect")]
		public void TextureSelect()
		{
			PreAction(UndoGroup.None);
			renderer.SetCrosshairBusy(true);
			LockTarget();
			General.Interface.RedrawDisplay();
			GetTargetEventReceiver(false).OnSelectTexture();
			UnlockTarget();
			renderer.SetCrosshairBusy(false);
			PostAction();
		}

		[BeginAction("texturecopy")]
		public void TextureCopy()
		{
			PreActionNoChange();
			IVisualEventReceiver i = GetTargetEventReceiver(true);
			i.OnCopyTexture();
			if(!(i is VisualThing)) copybuffer.Clear();
			PostAction();
		}

		[BeginAction("texturepaste")]
		public void TexturePaste()
		{
			PreAction(UndoGroup.None);
			IEnumerable<IVisualEventReceiver> objs = RemoveDuplicateSidedefs(GetSelectedObjects(true, true, false, false, false));
			foreach(IVisualEventReceiver i in objs) i.OnPasteTexture();
			PostAction();
		}

		[BeginAction("visualautoalign")]
		public void TextureAutoAlign()
		{
			PreAction(UndoGroup.None);
			renderer.SetCrosshairBusy(true);
			General.Interface.RedrawDisplay();
			GetTargetEventReceiver(false).OnTextureAlign(true, true);
			renderer.SetCrosshairBusy(false);
			PostAction(undocreated, true);
			if(!undocreated) General.Interface.RedrawDisplay();
		}

		[BeginAction("visualautoalignx")]
		public void TextureAutoAlignX()
		{
			PreAction(UndoGroup.None);
			renderer.SetCrosshairBusy(true);
			General.Interface.RedrawDisplay();
			GetTargetEventReceiver(false).OnTextureAlign(true, false);
			renderer.SetCrosshairBusy(false);
			PostAction(undocreated, true);
			if(!undocreated) General.Interface.RedrawDisplay();
		}

		[BeginAction("visualautoaligny")]
		public void TextureAutoAlignY()
		{
			PreAction(UndoGroup.None);
			renderer.SetCrosshairBusy(true);
			General.Interface.RedrawDisplay();
			GetTargetEventReceiver(false).OnTextureAlign(false, true);
			renderer.SetCrosshairBusy(false);
			PostAction(undocreated, true);
			if(!undocreated) General.Interface.RedrawDisplay();
		}

		[BeginAction("visualautoaligntoselection")]
		public void TextureAlignToSelected() 
		{
			PreAction(UndoGroup.None);
			renderer.SetCrosshairBusy(true);
			General.Interface.RedrawDisplay();

			AutoAlignTexturesToSelected(true, true);

			UpdateChangedObjects();
			renderer.SetCrosshairBusy(false);
			PostAction();
		}

		[BeginAction("visualautoaligntoselectionx")]
		public void TextureAlignToSelectedX() 
		{
			PreAction(UndoGroup.None);
			renderer.SetCrosshairBusy(true);
			General.Interface.RedrawDisplay();

			AutoAlignTexturesToSelected(true, false);

			UpdateChangedObjects();
			renderer.SetCrosshairBusy(false);
			PostAction();
		}

		[BeginAction("visualautoaligntoselectiony")]
		public void TextureAlignToSelectedY() 
		{
			PreAction(UndoGroup.None);
			renderer.SetCrosshairBusy(true);
			General.Interface.RedrawDisplay();

			AutoAlignTexturesToSelected(false, true);

			UpdateChangedObjects();
			renderer.SetCrosshairBusy(false);
			PostAction();
		}

		private void AutoAlignTexturesToSelected(bool alignX, bool alignY) 
		{
			string rest;
			if(alignX && alignY) rest = "(X and Y)";
			else if(alignX) rest = "(X)";
			else rest = "(Y)";

			SetActionResult("Auto-aligned textures to selected sidedefs " + rest + ".");

			General.Map.Map.ClearMarkedSidedefs(false);
			
			List<IVisualEventReceiver> objs = GetSelectedObjects(false, true, false, false, false);

			HashSet<Sidedef> changes = new HashSet<Sidedef>();
			foreach(IVisualEventReceiver i in objs)
			{
				BaseVisualGeometrySidedef side = (BaseVisualGeometrySidedef)i;
				
				if(!side.Texture.IsImageLoaded) side.Texture.LoadImageNow();

				changes.UnionWith(AutoAlignTextures(side, side.Texture, alignX, alignY, false, false));
			}

			UpdateAlignedSidedefs(changes, true);
		}

		[BeginAction("visualfittextures")]
		private void FitTextures() 
		{
			PreAction(UndoGroup.None);
			
			IEnumerable<IVisualEventReceiver> objs = RemoveDuplicateSidedefs(GetSelectedObjects(false, true, false, false, false));
			List<BaseVisualGeometrySidedef> sides = new List<BaseVisualGeometrySidedef>();
			foreach(IVisualEventReceiver i in objs)
			{
				BaseVisualGeometrySidedef side = (BaseVisualGeometrySidedef)i;
				if(side != null) sides.Add(side);
			}

			if(sides.Count == 0)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Fit Textures requires a selected or highlighted wall surface.");
				PostAction();
				return;
			}

			FitTexturesForm form = new FitTexturesForm();

			if(form.Setup(sides) && form.ShowDialog((Form)General.Interface) == DialogResult.Cancel)
				General.Map.UndoRedo.WithdrawUndo();

			PostAction();
		}

		[BeginAction("visualautofittexture")]
		private void AutoFitTexture()
		{
			PreAction(UndoGroup.None);

			IEnumerable<IVisualEventReceiver> objs = RemoveDuplicateSidedefs(GetSelectedObjects(false, true, false, false, false));
			List<BaseVisualGeometrySidedef> sides = new List<BaseVisualGeometrySidedef>();
			foreach(IVisualEventReceiver obj in objs)
			{
				BaseVisualGeometrySidedef side = obj as BaseVisualGeometrySidedef;
				if(side != null) sides.Add(side);
			}

			List<SortedVisualSide> sorted = BuilderModesTools.SortVisualSides(sides);
			if(sorted.Count == 0)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Auto-fit Texture requires a visible selected or highlighted wall surface.");
				PostAction();
				return;
			}

			FitTextureOptions options = new FitTextureOptions
			{
				FitWidth = true,
				FitHeight = true,
				FitAcrossSurfaces = false,
				AutoWidth = false,
				AutoHeight = false,
				HorizontalRepeat = 1.0,
				VerticalRepeat = 1.0
			};

			foreach(SortedVisualSide side in sorted) side.OnTextureFit(options);
			SetActionResult("Auto-fitted " + sorted.Count + " wall texture" + (sorted.Count == 1 ? "." : "s."));
			PostAction();
		}

		[BeginAction("visualfittexturewidth")]
		private void FitTextureWidth()
		{
			if(!General.Map.UDMF || !General.Map.Config.UseLocalSidedefTextureOffsets)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Fit Texture Width requires UDMF wall scales.");
				return;
			}

			PreAction(UndoGroup.None);
			var scales = new Dictionary<(Sidedef Side, string Field), double>();
			var conflicting = new HashSet<(Sidedef Side, string Field)>();
			foreach(BaseVisualGeometrySidedef wall in GetSelectedObjects(false, true, false, false, false)
				.OfType<BaseVisualGeometrySidedef>())
			{
				Sidedef side = wall.Sidedef;
				ImageData image = wall.Texture;
				if(side == null || side.IsDisposed || side.Line == null || wall.Triangles == 0
					|| wall.TextureLoadPending || image == null || !image.IsImageLoaded || image.LoadFailed
					|| image == General.Map.Data.MissingTexture3D || image == General.Map.Data.UnknownTexture3D) continue;

				if(wall is VisualMiddle3D fof && !fof.TryGetControlSide(out side)) continue;
				string field = wall.GeometryType == VisualGeometryType.WALL_UPPER ? "scalex_top"
					: wall.GeometryType == VisualGeometryType.WALL_LOWER ? "scalex_bottom" : "scalex_mid";
				double length = wall.Sidedef.Line.Length;
				if(length <= 0.0 || image.ScaledWidth <= 0.0) continue;
				double scale = Math.Round(image.ScaledWidth / length, General.Map.FormatInterface.VertexDecimals);
				if(scale <= 0.0 || double.IsNaN(scale) || double.IsInfinity(scale)) continue;
				if(side.Fields.GetValue(field, 1.0) < 0.0) scale = -scale;

				var key = (side, field);
				if(scales.TryGetValue(key, out double previous) && previous != scale) conflicting.Add(key);
				else scales[key] = scale;
			}

			var edits = new SidedefTextureAlignment();
			foreach(var entry in scales)
				if(!conflicting.Contains(entry.Key)) edits.Set(entry.Key.Side, entry.Key.Field, entry.Value);
			HashSet<Sidedef> changes = edits.Apply(() => CreateUndo("Fit texture width to linedef"));
			if(changes.Count != 0) UpdateAlignedSidedefs(changes, true);

			if(conflicting.Count != 0)
				SetActionResult("Skipped shared FOF texture scales that would need different values for the selected widths.");
			else if(changes.Count != 0)
				SetActionResult("Fitted texture width to the linedef.");
			else if(scales.Count == 0)
				SetActionResult("Aim at or select a wall with a loaded texture.");
			else SetActionResult("The selected texture widths already fit their linedefs.");
			PostAction(false, true);
		}

		[BeginAction("toggleupperunpegged")]
		public void ToggleUpperUnpegged()
		{
			PreAction(UndoGroup.None);
			if(!TryToggleAimedWallPegging(true))
				GetTargetEventReceiver(false).OnToggleUpperUnpegged();
			PostAction(true, true);
		}

		[BeginAction("togglelowerunpegged")]
		public void ToggleLowerUnpegged()
		{
			PreAction(UndoGroup.None);
			if(TryToggleAimedWallPegging(false))
			{
				PostAction(true, true);
				return;
			}
			GetTargetEventReceiver(false).OnToggleLowerUnpegged();
			PostAction();
		}

		private bool TryToggleAimedWallPegging(bool upper)
		{
			if(!(GetTargetEventReceiver(false) is VisualMiddle3D wall)) return false;
			SRB2WallPegging? aimed = GetWallPegging(wall);
			if(!aimed.HasValue) return false;

			SRB2WallPegging pegging = aimed.Value;
			if(upper && !pegging.IsUnpegged(true))
			{
				SetActionResult("FOF sides use Lower Unpegged to choose the texture anchor.");
				return true;
			}
			if(!pegging.IsAvailable)
			{
				SetActionResult("This FOF side needs a matching control linedef.");
				return true;
			}
			bool enabled = !pegging.IsUnpegged(upper);
			CreateUndo(upper ? "Remove Upper Unpegged" : enabled ? "Set Lower Unpegged" : "Remove Lower Unpegged");
			pegging.SetUnpegged(upper, enabled);
			UpdateAlignedSidedefs(new[] { pegging.Line.Front, pegging.Line.Back, wall.Sidedef }, true);
			SetActionResult(UnpeggedStatus(upper, enabled));
			return true;
		}

		internal static string UnpeggedStatus(bool upper, bool enabled)
		{
			return (upper ? "Upper Unpegged" : "Lower Unpegged") + (enabled ? " enabled." : " cleared.");
		}

		[BeginAction("togglepegmidtexture")]
		public void TogglePegMidtexture()
		{
			PreAction(UndoGroup.None);
			GetTargetEventReceiver(false).OnTogglePegMidtexture();
			PostAction();
		}

		[BeginAction("toggleslopeskew")]
		public void ToggleSlopeSkew()
		{
			PreAction(UndoGroup.None);
			GetTargetEventReceiver(false).OnToggleSlopeSkew();
			PostAction();
		}

		[BeginAction("togglegravity")]
		public void ToggleGravity()
		{
			BuilderPlug.Me.UseGravity = !BuilderPlug.Me.UseGravity;

			string shortmessage = "Gravity is now " + (BuilderPlug.Me.UseGravity ? "ON" : "OFF") + ".";
			string message = shortmessage;
			string key = Actions.Action.GetShortcutKeyDesc(General.Actions.Current.ShortcutKey);

			if (!string.IsNullOrEmpty(key))
				message += $" Press '{key}' to toggle.";

			General.ToastManager.ShowToast("togglegravity", ToastType.INFO, "Changed gravity", message, new StatusInfo(StatusType.Action, shortmessage));
		}

		[BeginAction("resettexture")]
		public void ResetTexture()
		{
			PreAction(UndoGroup.None);
			List<IVisualEventReceiver> objs = GetSelectedObjects(true, true, true, false, false, true);
			foreach(IVisualEventReceiver i in objs) i.OnResetTextureOffset();
			PostAction();
		}

		[BeginAction("resettextureudmf")]
		public void ResetLocalOffsets() 
		{
			PreAction(UndoGroup.None);
			List<IVisualEventReceiver> objs = GetSelectedObjects(true, true, true, false, false, true);
			foreach(IVisualEventReceiver i in objs) i.OnResetLocalTextureOffset();
			PostAction();
		}

		[BeginAction("floodfilltextures")]
		public void FloodfillTextures()
		{
			PreAction(UndoGroup.None);
			GetTargetEventReceiver(false).OnTextureFloodfill();
			PostAction();
		}

		[BeginAction("texturecopyoffsets")]
		public void TextureCopyOffsets()
		{
			PreActionNoChange();
			GetTargetEventReceiver(true).OnCopyTextureOffsets();
			PostAction();
		}

		[BeginAction("texturepasteoffsets")]
		public void TexturePasteOffsets()
		{
			PreAction(UndoGroup.None);
			List<IVisualEventReceiver> objs = GetSelectedObjects(true, true, false, false, false);
			foreach(IVisualEventReceiver i in objs) i.OnPasteTextureOffsets();
			PostAction();
		}

		[BeginAction("copyproperties")]
		public void CopyProperties()
		{
			PreActionNoChange();
			GetTargetEventReceiver(true).OnCopyProperties();
			PostAction();
		}

		[BeginAction("pasteproperties")]
		public void PasteProperties()
		{
			PreAction(UndoGroup.None);
			List<IVisualEventReceiver> objs = GetSelectedObjects(true, true, true, true, false);
			foreach(IVisualEventReceiver i in objs) i.OnPasteProperties(false);
			PostAction();
		}

		[BeginAction("pastepropertieswithoptions")]
		public void PastePropertiesWithOptions()
		{
			HashSet<int> added;
			var targettypes = new List<MapElementType>();
			var selection = new List<IVisualEventReceiver>();

			var obj = GetSelectedObjects(true, false, false, false, false);
			if(obj.Count > 0)
			{
				targettypes.Add(MapElementType.SECTOR);

				added = new HashSet<int>();
				foreach(IVisualEventReceiver receiver in obj)
				{
					VisualGeometry vg = (VisualGeometry)receiver;
					if(vg != null && !added.Contains(vg.Sector.GetHashCode()))
					{
						selection.Add(receiver);
						added.Add(vg.Sector.GetHashCode());
					}
				}
			}

			obj = GetSelectedObjects(false, true, false, false, false);
			if(obj.Count > 0)
			{
				targettypes.Add(MapElementType.SIDEDEF);

				added = new HashSet<int>();
				foreach(IVisualEventReceiver receiver in obj)
				{
					VisualGeometry vg = (VisualGeometry)receiver;
					if(vg != null && !added.Contains(vg.Sidedef.Line.GetHashCode()))
					{
						selection.Add(receiver);
						added.Add(vg.Sidedef.Line.GetHashCode());
					}
				}
			}

			obj = GetSelectedObjects(false, false, true, false, false);
			if(obj.Count > 0)
			{
				targettypes.Add(MapElementType.THING);

				added = new HashSet<int>();
				foreach(IVisualEventReceiver receiver in obj)
				{
					VisualThing vt = (VisualThing)receiver;
					if(vt != null && !added.Contains(vt.Thing.GetHashCode()))
					{
						selection.Add(receiver);
						added.Add(vt.Thing.GetHashCode());
					}
				}
			}

			obj = GetSelectedObjects(false, false, false, true, false);
			if(obj.Count > 0)
			{
				targettypes.Add(MapElementType.VERTEX);

				added = new HashSet<int>();
				foreach(IVisualEventReceiver receiver in obj)
				{
					VisualVertex vv = (VisualVertex)receiver;
					if(vv != null && !added.Contains(vv.Vertex.GetHashCode()))
					{
						selection.Add(receiver);
						added.Add(vv.Vertex.GetHashCode());
					}
				}
			}

			if(selection.Count == 0)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action requires highlight or selection!");
				return;
			}

			PastePropertiesOptionsForm form = new PastePropertiesOptionsForm();
			if(form.Setup(targettypes) && form.ShowDialog(General.Interface) == DialogResult.OK)
			{
				PreAction(UndoGroup.None);
				foreach(IVisualEventReceiver i in selection)i.OnPasteProperties(true);
				PostAction();
			}
		}

		[BeginAction("insertitem", BaseAction = true)] 
		public void InsertThing()
		{
			Vector2D hitpos = GetHitPosition();

			if(!hitpos.IsFinite()) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Cannot insert thing here!");
				return;
			}
			
			ClearSelection();
			PreActionNoChange();
			General.Map.UndoRedo.ClearAllRedos();
			General.Map.UndoRedo.CreateUndo("Insert thing");

			Thing t = CreateThing(new Vector2D(hitpos.x, hitpos.y));

			if(t == null) 
			{
				General.Map.UndoRedo.WithdrawUndo();
				return;
			}

			if(BuilderPlug.Me.EditNewThing) General.Interface.ShowEditThings(new List<Thing> { t });

			blockmap.AddThing(t);

			General.Interface.DisplayStatus(StatusType.Action, "Inserted a new thing.");
			PostAction();
		}

		[BeginAction("deleteitem", BaseAction = true)]
		public void Delete()
		{
			PreAction(UndoGroup.None);
			List<IVisualEventReceiver> objs = GetSelectedObjects(true, true, true, true, false);
			BeginTextureEditBatch();
			try
			{
				foreach (IVisualEventReceiver i in objs)
				{
					if (i is BaseVisualThing)
					{
						visiblethings.Remove((BaseVisualThing)i);
						allthings.Remove(((BaseVisualThing)i).Thing);
					}
					i.OnDelete();
				}
			}
			finally
			{
				EndTextureEditBatch(redraw: false);
			}
			PostAction();

			ClearSelection();
		}

		[BeginAction("copyselection", BaseAction = true)]
		public void CopySelection() 
		{
			List<IVisualEventReceiver> objs = GetSelectedObjects(false, false, true, false, false);
			if(objs.Count == 0) return;

			copybuffer.Clear();
			foreach(IVisualEventReceiver i in objs) 
			{
				VisualThing vt = (VisualThing)i;
				if(vt != null) copybuffer.Add(new ThingCopyData(vt.Thing));
			}

			string rest = copybuffer.Count + (copybuffer.Count > 1 ? " things." : " thing.");
			General.Interface.DisplayStatus(StatusType.Info, "Copied " + rest);
		}

		[BeginAction("cutselection", BaseAction = true)]
		public void CutSelection() 
		{
			CopySelection();

			string rest = copybuffer.Count + (copybuffer.Count > 1 ? " things." : " thing.");
			CreateUndo("Cut " + rest);
			General.Interface.DisplayStatus(StatusType.Info, "Cut " + rest);

			List<IVisualEventReceiver> objs = GetSelectedObjects(false, false, true, false, false);
			foreach(IVisualEventReceiver i in objs) 
			{
				BaseVisualThing thing = (BaseVisualThing)i;
                visiblethings.Remove(thing);
                thing.Thing.Fields.BeforeFieldsChange();
				thing.Thing.Dispose();
				thing.Dispose();
			}

			General.Map.IsChanged = true;
			General.Map.ThingsFilter.Update();

            ClearSelection(false, false, true, false, false, false);

			if(General.Settings.GZShowEventLines)
				renderer.SetEventLines(General.Map.GetVisualEventLines(blockmap));
		}

		[BeginAction("pasteselection", BaseAction = true)]
		public void PasteSelection() 
		{
			if(copybuffer.Count == 0)
			{
				TexturePaste();
				return;
			}
			
			Vector2D hitpos = GetHitPosition();

			if(!hitpos.IsFinite()) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Cannot paste here!");
				return;
			}

			hitpos.x = Math.Round(hitpos.x);
			hitpos.y = Math.Round(hitpos.y);

			string rest = copybuffer.Count + (copybuffer.Count > 1 ? " things." : " thing.");
			General.Map.UndoRedo.CreateUndo("Paste " + rest);
			General.Interface.DisplayStatus(StatusType.Info, "Pasted " + rest);
			
			PreActionNoChange();
			ClearSelection();

			Vector3D[] coords = new Vector3D[copybuffer.Count];
			for(int i = 0; i < copybuffer.Count; i++ )
				coords[i] = copybuffer[i].Position;

			Vector3D[] translatedCoords = TranslateCoordinates(coords, hitpos, true);

			for(int i = 0; i < copybuffer.Count; i++) 
			{
				Thing t = CreateThing(new Vector2D());
				if(t != null) 
				{
					copybuffer[i].ApplyTo(t);
					t.Move(translatedCoords[i]);
					blockmap.AddThing(t);
				}
			}

			General.Map.IsChanged = true;
			General.Map.ThingsFilter.Update();

			PostAction();
		}

		[BeginAction("rotateclockwise")]
		public void RotateCW() 
		{
			RotateThingsAndTextures(General.Map.Config.DoomThingRotationAngles ? 45 : 5, 5);
		}

		[BeginAction("rotatecounterclockwise")]
		public void RotateCCW() 
		{
			RotateThingsAndTextures(General.Map.Config.DoomThingRotationAngles ? -45 : -5, - 5);
		}

		private void RotateThingsAndTextures(int thingangleincrement, int textureangleincrement) 
		{
			PreAction(UndoGroup.ThingAngleChange);

			List<IVisualEventReceiver> selection = GetSelectedObjects(true, false, true, false, false);
			if(selection.Count == 0) return;

			foreach(IVisualEventReceiver obj in selection) 
			{
				if(obj is BaseVisualThing) 
				{
					BaseVisualThing t = (BaseVisualThing)obj;

					int newangle = t.Thing.AngleDoom + thingangleincrement;
					if(General.Map.Config.DoomThingRotationAngles) newangle = newangle / 45 * 45;
					t.SetAngle(General.ClampAngle(newangle));

					if(thingdata.ContainsKey(t.Thing))
					{
						ThingData td = GetThingData(t.Thing);
						foreach(KeyValuePair<Sector, bool> s in td.UpdateAlso)
						{
							if(VisualSectorExists(s.Key))
							{
								BaseVisualSector vs = GetBaseVisualSector(s.Key);
								vs.UpdateSectorGeometry(s.Value);
							}
						}
					}
				}
				else if(obj is VisualFloor) 
				{
					VisualFloor vf = (VisualFloor)obj;
					vf.OnChangeTextureRotation(General.ClampAngle(vf.GetControlSector().Fields.GetValue("rotationfloor", 0.0) + textureangleincrement));
				} 
				else if(obj is VisualCeiling) 
				{
					VisualCeiling vc = (VisualCeiling)obj;
					vc.OnChangeTextureRotation(General.ClampAngle(vc.GetControlSector().Fields.GetValue("rotationceiling", 0.0) + textureangleincrement));
				}
			}

			PostAction();
		}

		[BeginAction("pitchclockwise")]
		public void PitchCW() 
		{
			ChangeThingsPitch(-5);
		}

		[BeginAction("pitchcounterclockwise")]
		public void PitchCCW() 
		{
			ChangeThingsPitch(5);
		}

		private void ChangeThingsPitch(int increment) 
		{
			PreAction(UndoGroup.ThingPitchChange);

			List<IVisualEventReceiver> selection = GetSelectedObjects(false, false, true, false, false);
			if(selection.Count == 0) return;

			foreach(IVisualEventReceiver obj in selection) 
			{
				BaseVisualThing t = (BaseVisualThing)obj;
				if(t != null) t.SetPitch(General.ClampAngle(t.Thing.Pitch + increment));
			}

			PostAction();
		}

		[BeginAction("rollclockwise")]
		public void RollCW() 
		{
			ChangeThingsRoll(-5);
		}

		[BeginAction("rollcounterclockwise")]
		public void RollCCW() 
		{
			ChangeThingsRoll(5);
		}

		private void ChangeThingsRoll(int increment) 
		{
			PreAction(UndoGroup.ThingRollChange);

			List<IVisualEventReceiver> selection = GetSelectedObjects(false, false, true, false, false);
			if(selection.Count == 0) return;

			foreach(IVisualEventReceiver obj in selection) 
			{
				BaseVisualThing t = (BaseVisualThing)obj;
				if(t != null) t.SetRoll(General.ClampAngle(t.Thing.Roll + increment));
			}

			PostAction();
		}

		[BeginAction("togglesrb2invisiblefof", BaseAction = true)]
		public void ToggleSRB2InvisibleFOFs()
		{
			ApplyInvisibleFOFPreviewVisibility(true);
		}

		[BeginAction("gztoggleenhancedrendering", BaseAction = true)]
		public void ToggleEnhancedRendering() 
		{
			foreach(VisualSector vs in allsectors.Values)
			{
				BaseVisualSector sector = vs as BaseVisualSector;
				if(sector != null) sector.Changed = true;
			}

			RebuildElementData();
			UpdateChangedObjects();
		}

		[BeginAction("thingaligntowall")]
		public void AlignThingsToWall() 
		{
			List<VisualThing> visualThings = GetSelectedVisualThings(true);

			if(visualThings.Count == 0) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action requires selected Things!");
				return;
			}

			List<Thing> things = new List<Thing>();

			foreach(VisualThing vt in visualThings)
				things.Add(vt.Thing);

			if(things.Count > 1) 
			{
				General.Map.UndoRedo.CreateUndo("Align " + things.Count + " things");
				General.Interface.DisplayStatus(StatusType.Action, "Aligned " + things.Count + " things.");
			} 
			else 
			{
				General.Map.UndoRedo.CreateUndo("Align thing");
				General.Interface.DisplayStatus(StatusType.Action, "Aligned a thing.");
			}

			foreach(Thing t in things) 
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

			for(int i = 0; i < visualThings.Count; i++) 
			{
				BaseVisualThing t = (BaseVisualThing)visualThings[i];
				t.Changed = true;

				ThingData td = GetThingData(t.Thing);
				foreach(KeyValuePair<Sector, bool> s in td.UpdateAlso) 
				{
					if(VisualSectorExists(s.Key)) 
					{
						BaseVisualSector vs = GetBaseVisualSector(s.Key);
						vs.UpdateSectorGeometry(s.Value);
					}
				}
			}

			UpdateChangedObjects();
			ShowTargetInfo();
		}

		[BeginAction("lookthroughthing")]
		public void LookThroughThing() 
		{
			List<VisualThing> visualThings = GetSelectedVisualThings(true);

			if(visualThings.Count != 1) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Look Through Selection action requires 1 selected Thing!");
				return;
			}

			Thing t = visualThings[0].Thing;
			if((t.Type == 9072 || t.Type == 9073) && t.Args[3] > 0)
			{ 
				if(t.Type == 9072 && (t.Args[0] > 0 || t.Args[1] > 0))
				{ 
					int ipTag = t.Args[0] + (t.Args[1] << 8);
					Thing ip = null;

					foreach(Thing tgt in General.Map.Map.Things) 
					{
						if(tgt.Tag == ipTag && tgt.Type == 9070) 
						{
							ip = tgt;
							break;
						}
					}

					if(ip != null) 
					{
						VisualThing vTarget = !VisualThingExists(ip) ? CreateVisualThing(ip) : GetVisualThing(ip);
						Vector3D targetPos;
						if(vTarget == null) 
						{
							targetPos = ip.Position;
							if(ip.Sector != null) targetPos.z += ip.Sector.FloorHeight;
						} 
						else 
						{
							targetPos = vTarget.CenterV3D;
						}

						General.Map.VisualCamera.Position = targetPos;
					} 
					else 
					{
						General.Map.VisualCamera.Position = visualThings[0].CenterV3D;
					}

				}
				else
				{
					General.Map.VisualCamera.Position = visualThings[0].CenterV3D;
				}

				Thing target = null;

				foreach(Thing tgt in General.Map.Map.Things) 
				{
					if(tgt.Tag == t.Args[3]) 
					{
						target = tgt;
						break;
					}
				}

				if(target == null) 
				{
					General.Interface.DisplayStatus(StatusType.Warning, "Camera target with Tag " + t.Args[3] + " does not exist!");
					General.Map.VisualCamera.AngleXY = t.Angle - Angle2D.PI;
					General.Map.VisualCamera.AngleZ = Angle2D.PI;
				} 
				else 
				{
					VisualThing vTarget = !VisualThingExists(target) ? CreateVisualThing(target) : GetVisualThing(target);
					Vector3D targetPos;
					if(vTarget == null) 
					{
						targetPos = target.Position;
						if(target.Sector != null) targetPos.z += target.Sector.FloorHeight;
					} 
					else 
					{
						targetPos = vTarget.CenterV3D;
					}

					bool pitch = (t.Args[2] & 4) != 0;
					Vector3D delta = General.Map.VisualCamera.Position - targetPos;
					General.Map.VisualCamera.AngleXY = delta.GetAngleXY();
					General.Map.VisualCamera.AngleZ = pitch ? -delta.GetAngleZ() : Angle2D.PI;
				}
			} 
			else if((t.Type == 9025 || t.Type == 9073 || t.Type == 9070) && t.Args[0] != 0)
			{ 
				General.Map.VisualCamera.Position = visualThings[0].CenterV3D;
				General.Map.VisualCamera.AngleXY = t.Angle - Angle2D.PI;
				General.Map.VisualCamera.AngleZ = Angle2D.PI + Angle2D.DegToRad(t.Args[0]);
			} 
			else
			{ 
				General.Map.VisualCamera.Position = visualThings[0].CenterV3D;
				General.Map.VisualCamera.AngleXY = t.Angle - Angle2D.PI;

				if (General.Map.UDMF)
					General.Map.VisualCamera.AngleZ = Angle2D.DegToRad(t.Pitch) + Angle2D.PI;
				else
					General.Map.VisualCamera.AngleZ = Angle2D.PI;
			}
		}

		[BeginAction("toggleslope")]
		public void ToggleSlope() 
		{
			List<VisualGeometry> selection = GetSelectedSurfaces();

			if(selection.Count == 0) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Toggle Slope action requires selected surfaces!");
				return;
			}

			List<BaseVisualSector> toUpdate = new List<BaseVisualSector>();
			General.Map.UndoRedo.CreateUndo("Toggle Slope");

			foreach(VisualGeometry vg in selection) 
			{
				bool update = false;

				if(vg.GeometryType == VisualGeometryType.WALL_LOWER) 
				{
					if(vg.Sidedef.Line.Action == 0 || (vg.Sidedef.Line.Action == 700 && vg.Sidedef.Line.Args[0] == 0)) 
					{
						foreach(Sidedef side in vg.Sidedef.Sector.Sidedefs) 
						{
							if(side == vg.Sidedef || side.Line.Action != 700) continue;

							int arg = (side == side.Line.Front ? 1 : 2);

							if(side.Line.Args[0] == arg) 
							{
								if(side.Line.Args[1] == 0)
									side.Line.Action = 0;
								else
									side.Line.Args[0] = 0;
							}
						}

						vg.Sidedef.Line.Action = 700;
						vg.Sidedef.Line.Args[0] = (vg.Sidedef == vg.Sidedef.Line.Front ? 1 : 2);
						update = true;
					}
				} 
				else if(vg.GeometryType == VisualGeometryType.WALL_UPPER) 
				{
					if(vg.Sidedef.Line.Action == 0 || (vg.Sidedef.Line.Action == 700 && vg.Sidedef.Line.Args[1] == 0)) 
					{
						foreach(Sidedef side in vg.Sidedef.Sector.Sidedefs) 
						{
							if(side == vg.Sidedef || side.Line.Action != 700) continue;

							int arg = (side == side.Line.Front ? 1 : 2);

							if(side.Line.Args[1] == arg) 
							{
								if(side.Line.Args[0] == 0)
									side.Line.Action = 0;
								else
									side.Line.Args[1] = 0;
							}
						}

						vg.Sidedef.Line.Action = 700;
						vg.Sidedef.Line.Args[1] = (vg.Sidedef == vg.Sidedef.Line.Front ? 1 : 2);
						update = true;
					}
				} 
				else if(vg.GeometryType == VisualGeometryType.CEILING) 
				{
					foreach(Sidedef side in vg.Sector.Sector.Sidedefs) 
					{
						if(side.Line.Action != 700)	continue;

						int arg = (side == side.Line.Front ? 1 : 2);

						if(side.Line.Args[1] == arg) 
						{
							if(side.Line.Args[0] == 0)
								side.Line.Action = 0;
							else
								side.Line.Args[1] = 0;

							update = true;
						}
					}
				} 
				else if(vg.GeometryType == VisualGeometryType.FLOOR) 
				{
					foreach(Sidedef side in vg.Sector.Sector.Sidedefs) 
					{
						if(side.Line.Action != 700)	continue;

						int arg = (side == side.Line.Front ? 1 : 2);

						if(side.Line.Args[0] == arg) 
						{
							if(side.Line.Args[1] == 0)
								side.Line.Action = 0;
							else
								side.Line.Args[0] = 0;

							update = true;
						}
					}
				}

				if(update) toUpdate.Add((BaseVisualSector)vg.Sector);
			}

			if(toUpdate.Count > 0) 
			{
				RebuildElementData();

				foreach(BaseVisualSector vs in toUpdate)
					vs.UpdateSectorGeometry(true);

				UpdateChangedObjects();
				ClearSelection();
				ShowTargetInfo();
			}

			General.Interface.DisplayStatus(StatusType.Action, "Toggled Slope for " + toUpdate.Count + (toUpdate.Count == 1 ? " surface." : " surfaces."));
		}

		[BeginAction("alphabasedtexturehighlighting")]
		public void ToggleAlphaBasedTextureHighlighting()
		{
			BuilderPlug.Me.AlphaBasedTextureHighlighting = !BuilderPlug.Me.AlphaBasedTextureHighlighting;
			General.Interface.DisplayStatus(StatusType.Info, "Alpha-based textures highlighting is " + (BuilderPlug.Me.AlphaBasedTextureHighlighting ? "ENABLED" : "DISABLED"));
		}

		[BeginAction("visualpaintselect")]
		protected virtual void OnPaintSelectBegin()
		{
			paintselectpressed = true;
			GetTargetEventReceiver(true).OnPaintSelectBegin();
		}

		[EndAction("visualpaintselect")]
		protected virtual void OnPaintSelectEnd()
		{
			paintselectpressed = false;
			paintselecttype = null;
			lastpaintselectedobject1 = null;
			lastpaintselectedobject2 = null;
			GetTargetEventReceiver(true).OnPaintSelectEnd();
		}

		[BeginAction("togglevisualslopepicking")]
		public void ToggleVisualSidedefSlopePicking()
		{
			if (!General.Map.UDMF)
			{
				General.ToastManager.ShowToast(ToastMessages.VISUALSLOPING, ToastType.WARNING, "Visual sloping", "Visual sloping is supported in UDMF only.");
				return;
			}
			else if(!General.Map.Config.PlaneEquationSupport)
			{
				General.ToastManager.ShowToast(ToastMessages.VISUALSLOPING, ToastType.WARNING, "Visual sloping", "Visual sloping is not supported in this game configuration.");
				return;
			}

			if (pickingmode != PickingMode.SidedefSlopeHandles)
			{
				EnsureSlopeHandles();
				pickingmode = PickingMode.SidedefSlopeHandles;
			}
			else
			{
				pickingmode = PickingMode.Default;

				foreach (KeyValuePair<Sector, List<VisualSlope>> kvp in allslopehandles)
					foreach (VisualSlope checkhandle in kvp.Value)
						if (checkhandle.SmartPivot && !(checkhandle.Selected || checkhandle.Pivot))
						{
							checkhandle.SmartPivot = false;
							usedslopehandles.Remove(checkhandle);
						}
			}
		}

		[BeginAction("togglevisualvertexslopepicking")]
		public void ToggleVisualVertexSlopePicking()
		{
			if (!General.Map.UDMF)
			{
				General.ToastManager.ShowToast(ToastMessages.VISUALSLOPING, ToastType.WARNING, "Visual sloping", "Visual sloping is supported in UDMF only.");
				return;
			}
			else if (!General.Map.Config.PlaneEquationSupport)
			{
				General.ToastManager.ShowToast(ToastMessages.VISUALSLOPING, ToastType.WARNING, "Visual sloping", "Visual sloping is not supported in this game configuration.");
				return;
			}

			if (pickingmode != PickingMode.VertexSlopeHandles)
			{
				EnsureSlopeHandles();
				pickingmode = PickingMode.VertexSlopeHandles;
			}
			else
			{
				pickingmode = PickingMode.Default;

				foreach (KeyValuePair<Sector, List<VisualSlope>> kvp in allslopehandles)
					foreach (VisualSlope checkhandle in kvp.Value)
						if (checkhandle.SmartPivot && !(checkhandle.Selected || checkhandle.Pivot))
						{
							checkhandle.SmartPivot = false;
							usedslopehandles.Remove(checkhandle);
						}
			}
		}

		[BeginAction("togglevisualvertexslopeadjacentselection")]
		public void ToggleVisualVertexSlopeAdjacentSelection()
		{
			if (!General.Map.UDMF)
			{
				General.ToastManager.ShowToast(ToastMessages.VISUALSLOPING, ToastType.WARNING, "Visual sloping", "Visual sloping is not supported in this game configuration.");
				return;
			}
			else if (!General.Map.Config.PlaneEquationSupport)
			{
				General.ToastManager.ShowToast(ToastMessages.VISUALSLOPING, ToastType.WARNING, "Visual sloping", "Visual sloping is not supported in this game configuration.");
				return;
			}

			BuilderPlug.Me.SelectAdjacentVisualVertexSlopeHandles = !BuilderPlug.Me.SelectAdjacentVisualVertexSlopeHandles;

			General.Interface.DisplayStatus(StatusType.Action, "Adjacant selection of visual vertex slop handles is " + (BuilderPlug.Me.SelectAdjacentVisualVertexSlopeHandles ? "ENABLED" : "DISABLED"));
		}


		[BeginAction("resetslope")]
		public void ResetSlope()
		{
			List<IVisualEventReceiver> selectedsectors = GetSelectedObjects(true, false, false, false, false);
			if (selectedsectors.Count == 0)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "You need to select at least one floor or ceiling to reset slope.");
				return;
			}

			General.Map.UndoRedo.CreateUndo("Reset plane slope");

			int numfloors = 0;
			int numceilings = 0;

			foreach (BaseVisualGeometrySector bvgs in selectedsectors)
			{
				SectorLevel level = bvgs.Level;
				bool applytoceiling = false;
				if (level.extrafloor != null)
				{
					if (level.type == SectorLevelType.Floor)
						applytoceiling = true;
				}
				else
				{
					if (level.type == SectorLevelType.Ceiling)
						applytoceiling = true;
				}

				if (applytoceiling)
				{

					level.sector.CeilSlopeOffset = double.NaN;
					level.sector.CeilSlope = new Vector3D();
					numceilings++;
				}
				else
				{

					level.sector.FloorSlopeOffset = double.NaN;
					level.sector.FloorSlope = new Vector3D();
					numfloors++;
				}

				BaseVisualSector vs;
				if (VisualSectorExists(level.sector))
				{
					vs = GetBaseVisualSector(level.sector);
				}
				else
				{
					vs = CreateBaseVisualSector(level.sector);
				}

				if (vs != null) vs.UpdateSectorGeometry(true);
			}

			string ptype = "plane";
			if (numfloors == 0) ptype = "ceiling";
			else if (numceilings == 0) ptype = "floor";

			UpdateChangedObjects();

			General.Interface.DisplayStatus(StatusType.Action, string.Format("{1} {0} slopes reset.", ptype, numfloors+numceilings));
		}

		[BeginAction("slopebetweenhandles")]
		public void SlopeBetweenHandles()
		{
			List<IVisualEventReceiver> selectedsectors = GetSelectedObjects(true, false, false, false, false);
			if (selectedsectors.Count == 0)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "You need to select floors or ceilings to slope between slope handles.");
				return;
			}

			List<VisualSidedefSlope> handles = GetSlopeHandlePair();

			if (handles.Count != 2)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "You need to select exactly two slope handles.");
				return;
			}

			General.Map.UndoRedo.CreateUndo("Slope between slope handles");

			Vector3D p1 = new Vector3D(handles[0].Sidedef.Line.Start.Position, handles[0].Level.plane.GetZ(handles[0].Sidedef.Line.Start.Position));
			Vector3D p2 = new Vector3D(handles[0].Sidedef.Line.End.Position, handles[0].Level.plane.GetZ(handles[0].Sidedef.Line.End.Position));
			Vector3D p3 = new Vector3D(handles[1].Sidedef.Line.Line.GetCoordinatesAt(0.5f), handles[1].Level.plane.GetZ(handles[1].Sidedef.Line.Line.GetCoordinatesAt(0.5f)));
			Plane plane = new Plane(p1, p2, p3, true);

			foreach (BaseVisualGeometrySector bvgs in selectedsectors)
			{
				VisualSidedefSlope.ApplySlope(bvgs.Level, plane, this);
				bvgs.Sector.UpdateSectorGeometry(true);
			}

			UpdateChangedObjects();

			General.Interface.DisplayStatus(StatusType.Action, "Sloped between slope handles.");
		}

		


		[BeginAction("archbetweenhandles")]
		public void ArchBetweenHandles()
		{
			List<IVisualEventReceiver> selectedsectors = GetSelectedObjects(true, false, false, false, false);

			if (selectedsectors.Count < 2)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "You need to select at least two floors and ceilings to slope arch between slope handles.");
				return;
			}

			List<VisualSidedefSlope> handles = GetSlopeHandlePair();

			if (handles.Count != 2)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "You need to select exactly two slope handles.");
				return;
			}

			General.Map.UndoRedo.CreateUndo("Arch between slope handles");

			Vector3D p1 = handles[0].GetCenterPoint();
			Vector3D p2 = handles[1].GetCenterPoint();
			double linelength = Line2D.GetLength(p2.x - p1.x, p2.y - p1.y);
			double zdiff = Math.Abs(p1.z - p2.z);
			double theta;
			double offsetangle;

			if (zdiff == 0.0)
			{
				theta = Math.PI;
				offsetangle = 0.0;
			}
			else
			{
				theta = Math.Atan(zdiff / linelength) * 2;
				offsetangle = Math.PI / 2.0;

				if (p2.z < p1.z)
					offsetangle -= theta;
			}

			SlopeArcher sa = new SlopeArcher(this, selectedsectors, handles[0], handles[1], theta, offsetangle, 1.0);

			SlopeArchForm saf = new SlopeArchForm(sa);
			saf.UpdateChangedObjects += Interface_OnUpdateChangedObjects;
			DialogResult result = saf.ShowDialog();
			saf.UpdateChangedObjects -= Interface_OnUpdateChangedObjects;

			if (result == DialogResult.Cancel)
				General.Map.UndoRedo.WithdrawUndo();
			else
			{
				UpdateChangedObjects();

				General.Interface.DisplayStatus(StatusType.Action, "Arched between slope handles.");
			}
		}

		


		[BeginAction("applycamerarotationtothings")]
		public void ApplyCameraRotationToThings()
		{
			List<Thing> things = GetSelectedThings();

			if(things.Count == 0)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Can't apply camera rotation to things: no things selected.");
				return;
			}

			General.Map.UndoRedo.CreateUndo("Apply camera rotation to things");

			foreach (Thing t in things)
			{
				t.Rotate(General.Map.VisualCamera.AngleXY - Angle2D.PI);

				if (General.Map.UDMF)
					t.SetPitch((int)Angle2D.RadToDeg(General.Map.VisualCamera.AngleZ - Angle2D.PI));

				((BaseVisualThing)allthings[t]).Rebuild();

				General.Interface.DisplayStatus(StatusType.Action, $"Applied camera rotation and pitch to {things.Count} thing{(things.Count == 1 ? "" : "s")}.");
			}
		}

		[BeginAction("selectoppositeside")]
		public void SelectOppositeSide()
		{
			foreach (var o in selectedobjects.ToList())
			{
				IVisualEventReceiver otherObject = null;

				if (o is VisualFloor floor && floor.ExtraFloor == null)
					otherObject = floor.Sector.Ceiling;
				else if (o is VisualCeiling ceiling && ceiling.ExtraFloor == null)
					otherObject = ceiling.Sector.Floor;
				else if (o is VisualFloor extraFloor)
					otherObject = extraFloor.Sector.ExtraCeilings.Find(ec => ec.ExtraFloor == extraFloor.ExtraFloor);
				else if (o is VisualCeiling extraCeiling)
					otherObject = extraCeiling.Sector.ExtraFloors.Find(ef => ef.ExtraFloor == extraCeiling.ExtraFloor);
				else if (o is VisualMiddleDouble side)
				{
					BaseVisualSector otherSector = GetBaseVisualSector(side.Sidedef.Other.Sector);
					otherSector.PrepareSidedefGeometry(side.Sidedef.Other);
					otherObject = otherSector.GetSidedefParts(side.Sidedef.Other).middledouble;
				}
				else if (o is VisualSidedefSlope sideHandle && sideHandle.Sidedef.Other != null)
				{
					Sidedef otherSide = sideHandle.Sidedef.Other;
					BaseVisualSector visSector = GetBaseVisualSector(sideHandle.Sidedef.Sector);
					BaseVisualSector otherVisSector = GetBaseVisualSector(otherSide.Sector);

					otherObject = SidedefSlopeHandles[otherSide.Sector].Find(otherHandle => {
						if ((otherHandle as VisualSidedefSlope).Sidedef != otherSide)
							return false;

						var v1 = sideHandle.Sidedef.Line.Start.Position;
						var v2 = sideHandle.Sidedef.Line.End.Position;

						var p1 = sideHandle.Level.plane;
						var p2 = (otherHandle as VisualSidedefSlope).Level.plane;

						return Math.Abs(p1.GetZ(v1) - p2.GetZ(v1)) < 1.0 && Math.Abs(p1.GetZ(v2) - p2.GetZ(v2)) < 1.0;
					}) as VisualSidedefSlope;
				}

				if (otherObject != null && !otherObject.Selected)
				{
					otherObject.OnSelectBegin();
					otherObject.OnSelectEnd();
				}
			}
		}

		[BeginAction("selectgroup")]
		public void SelectGroup()
		{
			PickTargetUnlocked();

			if (HighlightedTarget == null)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "You must highlight an element to select a group.");
				return;
			}

			var selectablegroups = FindGroups3DWithObject(HighlightedTarget as IVisualEventReceiver);
			if (!selectablegroups.Any())
			{
				General.Interface.DisplayStatus(StatusType.Warning, "The highlighted element does not belong to any group.");
				return;
			}

			var selectedgroupindex = selectablegroups.IndexOf(SelectedGroup3D);
			var nextgroupindex = selectedgroupindex + 1;

			if (selectedgroupindex >= 0)
			{
				foreach (var e in selectablegroups[selectedgroupindex])
				{
					var o = GetObjectByMapElement3D(e);
					if (o != null && o.Selected)
					{
						o.OnSelectBegin();
						o.OnSelectEnd();
					}
				}
			}

			if (nextgroupindex < selectablegroups.Count)
			{
				SelectedGroup3D = selectablegroups[nextgroupindex];
				LastSelectedGroup3D = SelectedGroup3D;

				foreach (var e in SelectedGroup3D)
				{
					var o = GetObjectByMapElement3D(e);
					if (o != null && !o.Selected)
					{
						o.OnSelectBegin();
						o.OnSelectEnd();
					}
				}

				General.Interface.DisplayStatus(StatusType.Info, "Selected group " + (nextgroupindex + 1) + "/" + selectablegroups.Count + ".");
			}
			else
			{
				SelectedGroup3D = null;
				LastSelectedGroup3D = null;
				General.Interface.DisplayStatus(StatusType.Info, "Deselected group.");
			}
		}

		[BeginAction("creategroup")]
		public void CreateGroup()
		{
			General.Map.Map.CleanupGroups3D();

			if (FindSelectedGroup3D() != null) return;

			var group = new Group3D();

			foreach (var o in selectedobjects)
				if (o.AsMapElement3D != null)
					group.Add(o.AsMapElement3D);

			foreach (var e in group)
				General.Map.Map.GroupsByMapElement3D.Add(e, group);

			if (!group.Any())
			{
				General.Interface.DisplayStatus(StatusType.Warning, "You must select at least one element to create a group.");
				return;
			}

			General.Map.Map.Groups3D.Add(group);
			SelectedGroup3D = group;
			LastSelectedGroup3D = group;

			General.Interface.DisplayStatus(StatusType.Action, "Created a new group with " + group.Count + " elements.");
		}

		[BeginAction("updateordeletelastselectedgroup")]
		public void UpdateOrDeleteLastSelectedGroup()
		{
			General.Map.Map.CleanupGroups3D();

			if (LastSelectedGroup3D == null || !General.Map.Map.Groups3D.Contains(LastSelectedGroup3D))
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Select a group first.");
				return;
			}

			foreach (var e in LastSelectedGroup3D)
				if (!e.IsDisposed)
					General.Map.Map.GroupsByMapElement3D.Remove(e, LastSelectedGroup3D);
			LastSelectedGroup3D.Clear();

			foreach (var o in selectedobjects)
			{
				var e = o.AsMapElement3D;
				if (e != null)
				{
					LastSelectedGroup3D.Add(e);
					General.Map.Map.GroupsByMapElement3D.Add(e, LastSelectedGroup3D);
				}
			}

			if (LastSelectedGroup3D.Any())
			{
				General.Interface.DisplayStatus(StatusType.Action, "Updated a group.");
			}
			else
			{
				General.Map.Map.Groups3D.Remove(LastSelectedGroup3D);
				LastSelectedGroup3D = null;

				General.Interface.DisplayStatus(StatusType.Action, "Deleted a group.");
			}
		}

		#endregion

		#region ================== Texture Alignment

		internal HashSet<Sidedef> AutoAlignTextures(BaseVisualGeometrySidedef start, ImageData texture, bool alignx, bool aligny, bool resetsidemarks, bool checkSelectedSidedefParts)
		{
			HashSet<Sidedef> changes = new HashSet<Sidedef>();
			if(start == null || start.Sidedef == null || start.Sidedef.IsDisposed || texture == null
				|| start.Sidedef.Line == null || start.Sidedef.Line.IsDisposed) return changes;
			Linedef control = start.GeometryType == VisualGeometryType.WALL_MIDDLE_3D ? start.GetControlLinedef() : null;
			if(start.GeometryType == VisualGeometryType.WALL_MIDDLE_3D
				&& (control == null || control.IsDisposed || control.Front == null || control.Front.IsDisposed)) return changes;
			SidedefTextureAlignment edits = new SidedefTextureAlignment();
			if(General.Map.UDMF && General.Map.Config.UseLocalSidedefTextureOffsets)
			{
				string part = start.GeometryType == VisualGeometryType.WALL_UPPER ? "top"
					: start.GeometryType == VisualGeometryType.WALL_LOWER ? "bottom" : "mid";
				Sidedef source = start.GeometryType == VisualGeometryType.WALL_MIDDLE_3D
					? SRB2FOFOffsets.Source(start.Sidedef, control) : start.Sidedef;
				edits.Protect(source, "offsetx_" + part, "offsety_" + part, "scalex_" + part, "scaley_" + part);
				if(start.GeometryType == VisualGeometryType.WALL_MIDDLE_3D)
					edits.Protect(start.Sidedef, "offsetx_mid");
				AutoAlignTexturesUDMF(start, texture, alignx, aligny, resetsidemarks, checkSelectedSidedefParts, edits);
			}
			else
			{
				edits.ProtectGlobal(start.Sidedef, true, false);
				Sidedef source = start.GeometryType == VisualGeometryType.WALL_MIDDLE_3D
					? control.Front : start.Sidedef;
				edits.ProtectGlobal(source, false, true);
				AutoAlignTextures(start, texture, alignx, aligny, resetsidemarks, edits);
			}
			string axes = alignx && aligny ? "(X and Y)" : alignx ? "(X)" : "(Y)";
			changes.UnionWith(edits.Apply(() => CreateUndo("Auto-align textures " + axes)));

			return changes;
		}

		internal void RequestUsedTexturesUpdate()
		{
			if(textureeditbatchdepth > 0)
				usedtexturesupdatepending = true;
			else
				General.Map.Data.UpdateUsedTextures();
		}

		private void BeginTextureEditBatch()
		{
			textureeditbatchdepth++;
		}

		private void EndTextureEditBatch(bool redraw = true)
		{
			if(textureeditbatchdepth == 0) return;

			textureeditbatchdepth--;
			if(textureeditbatchdepth == 0 && usedtexturesupdatepending)
			{
				usedtexturesupdatepending = false;
				General.Map.Data.UpdateUsedTextures();
			}
			if(textureeditbatchdepth == 0 && batchedtexturesides.Count > 0)
			{
				Sidedef[] sides = batchedtexturesides.ToArray();
				bool priority = batchedtexturepriority;
				batchedtexturesides.Clear();
				batchedtexturepriority = false;
				UpdateAlignedSidedefs(sides, priority, redraw);
			}
		}

		private HashSet<Sidedef> GetTextureRefreshSidedefs(IEnumerable<Sidedef> changes)
		{
			HashSet<Sidedef> result = new HashSet<Sidedef>();
			if(changes == null) return result;
			HashSet<Linedef> lines = new HashSet<Linedef>();
			HashSet<Sector> sourcesectors = new HashSet<Sector>();
			foreach(Sidedef side in changes)
			{
				if(side == null || side.IsDisposed) continue;
				result.Add(side);
				if(side.Line != null && !side.Line.IsDisposed) lines.Add(side.Line);
				if(side.Sector != null && !side.Sector.IsDisposed) sourcesectors.Add(side.Sector);
				if(side.Other != null && !side.Other.IsDisposed) result.Add(side.Other);
			}
			if(result.Count == 0 || sectordata == null) return result;

			HashSet<Sector> dependentsectors = new HashSet<Sector>();
			foreach(Sector source in sourcesectors)
			{
				SectorData sourcedata;
				if(sectordata.TryGetValue(source, out sourcedata) && sourcedata.FofTextureTargets != null)
					dependentsectors.UnionWith(sourcedata.FofTextureTargets);
			}
			foreach(Sector dependent in dependentsectors)
			{
				SectorData data;
				if(dependent == null || dependent.IsDisposed || !sectordata.TryGetValue(dependent, out data) || data == null) continue;
				bool affected = false;
				foreach(Effect3DFloor floor in data.ExtraFloors)
				{
					Linedef control = floor.Linedef;
					if(control == null || control.IsDisposed || control.Front == null) continue;
					if(lines.Contains(control) || ((control.IsFlagSet("transfer") || control.IsFlagSet("32768"))
						&& sourcesectors.Contains(control.Front.Sector)))
					{
						affected = true;
						break;
					}
				}
				if(!affected) continue;
				foreach(Sidedef side in dependent.Sidedefs)
				{
					if(side == null || side.IsDisposed) continue;
					result.Add(side);
					if(side.Other != null && !side.Other.IsDisposed) result.Add(side.Other);
				}
			}
			return result;
		}

		private void AcknowledgeTextureOnlyChange()
		{
			if(textureeditbaseversion < 0) return;
			long current = General.Map.ChangeVersion;
			if(elementdatamapversion == textureeditbaseversion) elementdatamapversion = current;
			if(springtrajectorymapversion == textureeditbaseversion) springtrajectorymapversion = current;
			PreserveBlockMapForTextureChange(textureeditbaseversion);
			textureeditbaseversion = current;
		}

		internal void UpdateAlignedSidedefs(IEnumerable<Sidedef> changes, bool prioritizeVisible = false, bool redraw = true)
		{
			if(textureeditbatchdepth > 0)
			{
				if(changes != null) batchedtexturesides.UnionWith(changes);
				batchedtexturepriority |= prioritizeVisible;
				return;
			}
			AcknowledgeTextureOnlyChange();
			int queued = 0;
			int refreshed = 0;
			HashSet<VisualSector> refreshedsectors = new HashSet<VisualSector>();
			HashSet<Sidedef> candidates = GetTextureRefreshSidedefs(changes);

			if(prioritizeVisible && candidates.Count > 0)
			{
				Vector2D camera = General.Map.VisualCamera.Position;
				foreach(Sidedef sd in new List<Sidedef>(candidates))
				{
					if(!IsLineVisible(sd.Line) || !VisualSectorExists(sd.Sector)) continue;
					if((sd.Line.SideOfLine(camera) < 0.0) != sd.IsFront) continue;
					BaseVisualSector vs = GetBaseVisualSector(sd.Sector);
					if(!visiblesectors.Contains(vs)) continue;
					vs.RefreshSidedefGeometry(sd);
					refreshedsectors.Add(vs);
					candidates.Remove(sd);
					refreshed++;
				}
				RefreshVisibleSectorGeometry(refreshedsectors);
			}

			foreach(Sidedef sd in candidates) queued += QueueAlignedSidedef(sd);

			if(queued > 0 && !alignmentrefreshactive)
			{
				alignmentrefreshactive = true;
				alignmentrefreshstart = Clock.CurrentTime;
				General.WriteLogLine("Queued " + pendingalignedsidedefs.Count
					+ " Visual Mode sidedef refreshes after texture alignment");
			}

			if(!refreshingundo && pendingalignedsidedefs.Count <= 96)
				while(pendingalignedsidedefs.Count > 0) ProcessPendingAlignedSidedefs();

			if(refreshed > 0)
			{
				InvalidatePickTarget(true);
				if(redraw && !refreshingundo) General.Interface.RedrawDisplay();
			}
			else if(queued > 0) InvalidateSkyboxVisibility();
		}

		internal void UpdateAlignedSidedefsRealtime(IEnumerable<Sidedef> changes)
		{
			AcknowledgeTextureOnlyChange();
			HashSet<Sidedef> candidates = GetTextureRefreshSidedefs(changes);
			if(candidates.Count == 0) return;

			HashSet<VisualSector> refreshedsectors = new HashSet<VisualSector>();
			foreach(Sidedef sd in candidates)
			{
				if(!IsLineVisible(sd.Line) || !VisualSectorExists(sd.Sector)) continue;
				BaseVisualSector vs = GetBaseVisualSector(sd.Sector);
				if(!visiblesectors.Contains(vs)) continue;
				vs.RefreshSidedefGeometry(sd);
				refreshedsectors.Add(vs);
			}
			RefreshVisibleSectorGeometry(refreshedsectors);

			if(refreshedsectors.Count > 0) InvalidatePickTarget(true);
		}

		internal void UpdateChangedFlatSurfaces(IEnumerable<Sector> changes)
		{
			HashSet<Sector> changedcontrols = new HashSet<Sector>();
			foreach(Sector sector in changes)
			{
				if(sector != null && !sector.IsDisposed) changedcontrols.Add(sector);
			}
			if(changedcontrols.Count == 0) return;

			HashSet<BaseVisualGeometrySector> refreshed = new HashSet<BaseVisualGeometrySector>();
			foreach(VisualSector visualsector in allsectors.Values)
			{
				BaseVisualSector sector = visualsector as BaseVisualSector;
				if(sector == null) continue;

				RefreshChangedFlatSurface(sector.Floor, changedcontrols, refreshed);
				RefreshChangedFlatSurface(sector.Ceiling, changedcontrols, refreshed);
				foreach(VisualFloor floor in sector.ExtraFloors)
					RefreshChangedFlatSurface(floor, changedcontrols, refreshed);
				foreach(VisualCeiling ceiling in sector.ExtraCeilings)
					RefreshChangedFlatSurface(ceiling, changedcontrols, refreshed);
				foreach(VisualFloor floor in sector.ExtraBackFloors)
					RefreshChangedFlatSurface(floor, changedcontrols, refreshed);
				foreach(VisualCeiling ceiling in sector.ExtraBackCeilings)
					RefreshChangedFlatSurface(ceiling, changedcontrols, refreshed);
			}

			HashSet<Sidedef> refreshedwalls = new HashSet<Sidedef>();
			foreach(Sector changed in changedcontrols)
			{
				foreach(Sidedef side in changed.Sidedefs)
				{
					RefreshChangedFlatWall(side, refreshedwalls);
					if(side.Other != null) RefreshChangedFlatWall(side.Other, refreshedwalls);
				}
			}

			if(refreshed.Count > 0)
				General.WriteLogLine("Refreshed " + refreshed.Count
					+ " Visual Mode floor/ceiling surfaces after texture undo/redo");
		}

		private void RefreshChangedFlatWall(Sidedef side, HashSet<Sidedef> refreshed)
		{
			if(side == null || side.IsDisposed || side.Sector == null || side.Sector.IsDisposed
				|| !refreshed.Add(side) || !VisualSectorExists(side.Sector)) return;

			BaseVisualSector visualsector = GetBaseVisualSector(side.Sector);
			if(visualsector.SidedefGeometryReady(side))
				visualsector.GetSidedefParts(side).SetupAllParts();
		}

		private static void RefreshChangedFlatSurface(BaseVisualGeometrySector surface,
			HashSet<Sector> changedcontrols, HashSet<BaseVisualGeometrySector> refreshed)
		{
			if(surface == null || !changedcontrols.Contains(surface.GetControlSector())
				|| !refreshed.Add(surface)) return;

			surface.Setup(surface.Level, surface.ExtraFloor);
		}

		private int QueueAlignedSidedef(Sidedef sd)
		{
			if(sd == null || sd.IsDisposed || !VisualSectorExists(sd.Sector)) return 0;
			BaseVisualSector vs = GetBaseVisualSector(sd.Sector);
			if(!vs.SidedefGeometryReady(sd) || !pendingalignedsidedefset.Add(sd)) return 0;
			pendingalignedsidedefs.Enqueue(sd);
			return 1;
		}

		internal bool HasPendingSidedefRefresh(Sidedef side)
		{
			return pendingalignedsidedefset.Contains(side);
		}

		internal void CompleteSidedefRefresh(Sidedef side)
		{
			pendingalignedsidedefset.Remove(side);
		}

		private void ClearPendingRetainedVisuals()
		{
			pendingretainedsectors.Clear();
			pendingretainedsectorset.Clear();
			pendingretainedthings.Clear();
			pendingretainedthingset.Clear();
			retainedrefreshactive = false;
			retainedrefreshinitialsectors = 0;
			retainedrefreshinitialthings = 0;
		}

		private void RestorePendingSelection()
		{
			if(pendingselectionrestore.Count == 0) return;

			MapElement3D[] elements = pendingselectionrestore.ToArray();
			pendingselectionrestore.Clear();
			foreach(MapElement3D element in elements)
			{
				if(element == null || element.IsDisposed) continue;
				IVisualEventReceiver visualobject = GetObjectByMapElement3D(element);
				if(visualobject != null && !visualobject.Selected)
				{
					visualobject.OnSelectBegin();
					visualobject.OnSelectEnd();
				}
			}
		}

		private void ProcessPendingRetainedVisuals()
		{
			if(!retainedrefreshactive) return;

			long start = Clock.CurrentTime;
			int rebuiltsectors = 0;
			int rebuiltthings = 0;

			while(pendingretainedsectors.Count > 0
				&& rebuiltsectors < RETAINED_REFRESH_MAX_SECTORS_PER_FRAME
				&& (rebuiltsectors == 0 || Clock.CurrentTime - start < RETAINED_REFRESH_BUDGET_MS))
			{
				Sector sector = pendingretainedsectors.Dequeue();
				if(RebuildPendingRetainedSector(sector)) rebuiltsectors++;
			}

			while(pendingretainedsectors.Count == 0 && pendingretainedthings.Count > 0
				&& (rebuiltsectors + rebuiltthings == 0
					|| Clock.CurrentTime - start < RETAINED_REFRESH_BUDGET_MS))
			{
				Thing thing = pendingretainedthings.Dequeue();
				pendingretainedthingset.Remove(thing);
				if(thing == null || thing.IsDisposed) continue;

				VisualThing visualthing;
				if(!allthings.TryGetValue(thing, out visualthing) || !(visualthing is BaseVisualThing)) continue;
				((BaseVisualThing)visualthing).Rebuild();
				rebuiltthings++;
			}

			if(rebuiltsectors > 0 || rebuiltthings > 0)
				DoCulling();

			if(pendingretainedsectors.Count == 0 && pendingretainedthings.Count == 0)
			{
				renderer.SetEventLines(General.Map.GetVisualEventLines(blockmap));
				PickTarget();
				RestorePendingSelection();
				General.WriteLogLine("Visual Mode retained refresh completed "
					+ retainedrefreshinitialsectors + " sectors and "
					+ retainedrefreshinitialthings + " things in "
					+ (Clock.CurrentTime - retainedrefreshstart) + " ms without removing live geometry");
				ClearPendingRetainedVisuals();
			}
		}

		private void ProcessPendingAlignedSidedefs()
		{
			if(pendingalignedsidedefs.Count == 0 && !alignmentrefreshactive) return;

			long start = Clock.CurrentTime;
			int refreshed = 0;
			HashSet<VisualSector> refreshedsectors = new HashSet<VisualSector>();

			while(pendingalignedsidedefs.Count > 0
				&& (refreshed == 0 || Clock.CurrentTime - start < ALIGNMENT_REFRESH_BUDGET_MS))
			{
				Sidedef sd = pendingalignedsidedefs.Dequeue();
				if(!pendingalignedsidedefset.Remove(sd)) continue;
				if(sd == null || sd.IsDisposed || !VisualSectorExists(sd.Sector)) continue;

				BaseVisualSector vs = GetBaseVisualSector(sd.Sector);
				if(!vs.SidedefGeometryReady(sd)) continue;
				vs.RefreshSidedefGeometry(sd);
				refreshedsectors.Add(vs);
				refreshed++;
			}

			if(refreshed > 0)
			{
				RefreshVisibleSectorGeometry(refreshedsectors);
				InvalidatePickTarget(false);
			}

			if(pendingalignedsidedefs.Count == 0 && alignmentrefreshactive)
			{
				General.WriteLogLine("Visual Mode texture-alignment refresh completed in "
					+ (Clock.CurrentTime - alignmentrefreshstart) + " ms");
				alignmentrefreshactive = false;
			}
		}

		private void AutoAlignTextures(BaseVisualGeometrySidedef start, ImageData texture, bool alignx, bool aligny, bool resetsidemarks, SidedefTextureAlignment edits)
		{
			Stack<SidedefAlignJob> todo = new Stack<SidedefAlignJob>(50);
			double scalex = (General.Map.Config.ScaledTextureOffsets && !texture.WorldPanning) ? texture.Scale.x : 1.0f;
			double scaley = (General.Map.Config.ScaledTextureOffsets && !texture.WorldPanning) ? texture.Scale.y : 1.0f;

			if(resetsidemarks) General.Map.Map.ClearMarkedSidedefs(false);

			SidedefAlignJob first = new SidedefAlignJob();
			first.sidedef = start.Sidedef;
			first.offsetx = start.Sidedef.OffsetX;
			int ystartalign = start.Sidedef.OffsetY;

			if(start.GeometryType == VisualGeometryType.WALL_MIDDLE_3D) 
			{
				first.controlSide = start.GetControlLinedef().Front;
				ystartalign = first.controlSide.OffsetY;
			} 
			else 
			{
				first.controlSide = start.Sidedef;
			}

			HashSet<long> texturehashes = new HashSet<long> { texture.LongName };
			switch (start.GeometryType)
			{
				case VisualGeometryType.WALL_LOWER:
					texturehashes.Add(first.controlSide.LongLowTexture);
					break;

				case VisualGeometryType.WALL_MIDDLE:
				case VisualGeometryType.WALL_MIDDLE_3D:
					texturehashes.Add(first.controlSide.LongMiddleTexture);
					break;

				case VisualGeometryType.WALL_UPPER:
					texturehashes.Add(first.controlSide.LongHighTexture);
					break;
			}

			first.forward = true;
			todo.Push(first);

			while(todo.Count > 0) 
			{
				SidedefAlignJob j = todo.Pop();

				if (j.sidedef.Marked)
					continue;

				if(j.forward)
				{
					int newx = (int)j.offsetx;
					int newy = (int)Math.Round((first.ceilingHeight - j.ceilingHeight) / scaley) + ystartalign;
					int forwardoffset = (int)j.offsetx + (int)Math.Round(j.sidedef.Line.Length / scalex);
					int backwardoffset = (int)j.offsetx;

					j.sidedef.Marked = true;

					if(texture.IsImageLoaded && BuilderModesTools.SidedefTextureMatch(this, j.sidedef, texturehashes)) 
					{
						if(alignx) newx %= texture.Width;
						if(aligny) newy %= texture.Height;
					}
					if(alignx) edits.SetGlobalX(j.sidedef, newx, texture.IsImageLoaded ? texture.Width : 0);
					if(aligny) edits.SetGlobalY(j.controlSide, newy,
						texture.IsImageLoaded && j.controlSide != j.sidedef ? texture.Height : 0);

					Vertex v = j.sidedef.IsFront ? j.sidedef.Line.Start : j.sidedef.Line.End;
					AddSidedefsForAlignment(todo, v, false, backwardoffset, 1.0f, texturehashes, false, null);
					v = j.sidedef.IsFront ? j.sidedef.Line.End : j.sidedef.Line.Start;
					AddSidedefsForAlignment(todo, v, true, forwardoffset, 1.0f, texturehashes, false, null);
				}
				else
				{
					int newx = (int)j.offsetx - (int)Math.Round(j.sidedef.Line.Length / scalex);
					int newy = (int)Math.Round((first.ceilingHeight - j.ceilingHeight) / scaley) + ystartalign;
					int forwardoffset = (int)j.offsetx;
					int backwardoffset = (int)j.offsetx - (int)Math.Round(j.sidedef.Line.Length / scalex);

					j.sidedef.Marked = true;

					if(texture.IsImageLoaded && BuilderModesTools.SidedefTextureMatch(this, j.sidedef, texturehashes)) 
					{
						if(alignx) newx %= texture.Width;
						if(aligny) newy %= texture.Height;
					}
					if(alignx) edits.SetGlobalX(j.sidedef, newx, texture.IsImageLoaded ? texture.Width : 0);
					if(aligny) edits.SetGlobalY(j.controlSide, newy,
						texture.IsImageLoaded && j.controlSide != j.sidedef ? texture.Height : 0);

					Vertex v = j.sidedef.IsFront ? j.sidedef.Line.End : j.sidedef.Line.Start;
					AddSidedefsForAlignment(todo, v, true, forwardoffset, 1.0f, texturehashes, false, null);

					v = j.sidedef.IsFront ? j.sidedef.Line.Start : j.sidedef.Line.End;
					AddSidedefsForAlignment(todo, v, false, backwardoffset, 1.0f, texturehashes, false, null);
				}
			}
		}

		private void AutoAlignTexturesUDMF(BaseVisualGeometrySidedef start, ImageData texture, bool alignx, bool aligny, bool resetsidemarks, bool checkselectedsidedefparts, SidedefTextureAlignment edits)
		{
			HashSet<long> selectedVisualSideParts = new HashSet<long>();
			bool selectedordinary = false;
			bool selectedfof = false;
			if(checkselectedsidedefparts && !singleselection)
			{
				foreach(IVisualEventReceiver receiver in selectedobjects)
				{
					BaseVisualGeometrySidedef side = receiver as BaseVisualGeometrySidedef;
					if(side == null) continue;
					selectedVisualSideParts.Add(GetVisualSidePartKey(side));
					if(side.Texture == null || texture == null || side.Texture.LongName != texture.LongName) continue;

					if(side.GeometryType == VisualGeometryType.WALL_MIDDLE_3D)
						selectedfof = true;
					else
					{
						selectedordinary = true;
					}
				}
			}

			bool allowmixedselectedalignment = selectedordinary && selectedfof;

			HashSet<long> alignedsides = new HashSet<long>(100);
			if(resetsidemarks) General.Map.Map.ClearMarkedSidedefs(false);
			if(!texture.IsImageLoaded) return;

			bool srb2 = string.Equals(General.Map.Config.EngineName, "srb2", StringComparison.OrdinalIgnoreCase);
			bool worldpanning = !srb2 && (texture.WorldPanning || General.Map.Data.MapInfo.ForceWorldPanning);
			int offsetDecimals = srb2 ? 0 : General.Map.FormatInterface.VertexDecimals;
			double ReadOffset(Sidedef side, string field)
			{
				double value = side.Fields.GetValue(field, 0.0);
				return srb2 ? Math.Truncate(value) : value;
			}

			Stack<SidedefAlignJob> todo = new Stack<SidedefAlignJob>(50);
			double scalex = (General.Map.Config.ScaledTextureOffsets && !texture.WorldPanning) ? texture.Scale.x : 1.0f;
			double scaley = (General.Map.Config.ScaledTextureOffsets && !texture.WorldPanning) ? texture.Scale.y : 1.0f;

			SidedefAlignJob first = new SidedefAlignJob { sidedef = start.Sidedef, offsetx = start.Sidedef.OffsetX };
			first.controlSide = (start.GeometryType == VisualGeometryType.WALL_MIDDLE_3D ? start.GetControlLinedef().Front : start.Sidedef);
			bool aligning3dfloor = start.GeometryType == VisualGeometryType.WALL_MIDDLE_3D;
			Sidedef alignmentcontrolside = aligning3dfloor ? first.controlSide : null;
			Sidedef firstsource = aligning3dfloor ? SRB2FOFOffsets.Source(first.sidedef, first.controlSide.Line) : first.controlSide;

			HashSet<long> texturehashes = new HashSet<long> { texture.LongName };
			switch(start.GeometryType)
			{
				case VisualGeometryType.WALL_LOWER:
					texturehashes.Add(first.controlSide.LongLowTexture);
					break;

				case VisualGeometryType.WALL_MIDDLE:
				case VisualGeometryType.WALL_MIDDLE_3D:
					texturehashes.Add(first.controlSide.LongMiddleTexture);
					break;

				case VisualGeometryType.WALL_UPPER:
					texturehashes.Add(first.controlSide.LongHighTexture);
					break;
			}

			switch(start.GeometryType) 
			{
				case VisualGeometryType.WALL_UPPER:
					first.scaleX = start.Sidedef.Fields.GetValue("scalex_top", 1.0);
					first.scaleY = start.Sidedef.Fields.GetValue("scaley_top", 1.0);
					break;
				case VisualGeometryType.WALL_MIDDLE:
				case VisualGeometryType.WALL_MIDDLE_3D:
					first.scaleX = firstsource.Fields.GetValue("scalex_mid", 1.0);
					first.scaleY = firstsource.Fields.GetValue("scaley_mid", 1.0);
					break;
				case VisualGeometryType.WALL_LOWER:
					first.scaleX = start.Sidedef.Fields.GetValue("scalex_bottom", 1.0);
					first.scaleY = start.Sidedef.Fields.GetValue("scaley_bottom", 1.0);
					break;
			}
			double vwidth = worldpanning ? texture.ScaledWidth / first.scaleX : texture.Width;
			double vheight = worldpanning ? texture.ScaledHeight / first.scaleY : texture.Height;

			double ystartalign = start.Sidedef.OffsetY;
			switch(start.GeometryType) 
			{
				case VisualGeometryType.WALL_UPPER:
					ystartalign += Tools.GetSidedefTopOffsetY(start.Sidedef, ReadOffset(start.Sidedef, "offsety_top"), worldpanning ? 1.0 : first.scaleY / scaley, false);
					break;
				case VisualGeometryType.WALL_MIDDLE:
					ystartalign += Tools.GetSidedefMiddleOffsetY(start.Sidedef, ReadOffset(start.Sidedef, "offsety_mid"), worldpanning ? 1.0 : first.scaleY / scaley, false);
					break;
				case VisualGeometryType.WALL_MIDDLE_3D:
					ystartalign = firstsource.OffsetY + ReadOffset(firstsource, "offsety_mid")
						- (start.Sidedef.Sector.CeilHeight - first.ceilingHeight);
					break;
				case VisualGeometryType.WALL_LOWER:
					ystartalign += Tools.GetSidedefBottomOffsetY(start.Sidedef, ReadOffset(start.Sidedef, "offsety_bottom"), worldpanning ? 1.0 : first.scaleY / scaley, false);
					break;
			}

			switch(start.GeometryType) 
			{
				case VisualGeometryType.WALL_UPPER:
					first.offsetx += ReadOffset(start.Sidedef, "offsetx_top");
					break;
				case VisualGeometryType.WALL_MIDDLE:
					first.offsetx += ReadOffset(start.Sidedef, "offsetx_mid");
					break;
				case VisualGeometryType.WALL_MIDDLE_3D:
					first.offsetx += ReadOffset(start.Sidedef, "offsetx_mid") + ReadOffset(firstsource, "offsetx_mid");
					break;
				case VisualGeometryType.WALL_LOWER:
					first.offsetx += ReadOffset(start.Sidedef, "offsetx_bottom");
					break;
			}
			if(srb2 && first.scaleX < 0 && (start.GeometryType == VisualGeometryType.WALL_UPPER
				|| start.GeometryType == VisualGeometryType.WALL_LOWER)) first.offsetx = -first.offsetx;
			first.forward = true;
			todo.Push(first);

			if(allowmixedselectedalignment)
			{
				foreach(Sidedef controlside in GetControlSides(first.sidedef, true))
				{
					if(controlside == first.sidedef) continue;
					SidedefAlignJob alternate = new SidedefAlignJob();
					alternate.sidedef = first.sidedef;
					alternate.controlSide = controlside;
					alternate.offsetx = first.offsetx;
					alternate.scaleY = first.scaleY;
					alternate.forward = first.forward;
					todo.Push(alternate);
				}
			}

			while(todo.Count > 0) 
			{
				Vertex v;
				double forwardoffset, backwardoffset;
				bool matchtop = false;
				bool matchmid = false;
				bool matchbottom = false;

				SidedefAlignJob j = todo.Pop();
				bool jobis3dfloor = j.controlSide != j.sidedef;
				Sidedef jobsource = jobis3dfloor ? SRB2FOFOffsets.Source(j.sidedef, j.controlSide.Line) : j.controlSide;

				long checksum = (long)j.sidedef.Index << 32 | (long)j.controlSide.Index;
				if (alignedsides.Contains(checksum))
					continue;
				else
					alignedsides.Add(checksum);

				VisualSidedefParts parts = default(VisualSidedefParts);
				if (VisualSectorExists(j.sidedef.Sector))
				{
					BaseVisualSector visualsector = GetBaseVisualSector(j.sidedef.Sector);
					visualsector.PrepareSidedefGeometry(j.sidedef);
					parts = visualsector.GetSidedefParts(j.sidedef);

					matchtop = (!j.sidedef.Marked && (!singleselection || texturehashes.Contains(j.sidedef.LongHighTexture)) && (parts.upper != null && parts.upper.Triangles > 0));
					matchbottom = (!j.sidedef.Marked && (!singleselection || texturehashes.Contains(j.sidedef.LongLowTexture)) && (parts.lower != null && parts.lower.Triangles > 0));
					if(jobis3dfloor)
					{
						matchtop = false;
						matchbottom = false;

						if(parts.middle3d != null)
						{
							foreach(VisualMiddle3D vm3d in parts.middle3d)
							{
								Linedef controlline = vm3d.GetControlLinedef();
								if(controlline != null && controlline.Front == j.controlSide
									&& vm3d.Triangles > 0 && vm3d.Texture != null
									&& texturehashes.Contains(vm3d.Texture.LongName))
								{
									matchmid = true;
									break;
								}
							}
						}
					}
					else
					{
						matchmid = ((!singleselection || texturehashes.Contains(j.sidedef.LongMiddleTexture))
							&& ((parts.middledouble != null && parts.middledouble.Triangles > 0)
								|| (parts.middlesingle != null && parts.middlesingle.Triangles > 0)));
					}


					if(checkselectedsidedefparts && !singleselection)
					{
						if(matchtop) matchtop = parts.upper.Selected;
						if(matchbottom) matchbottom = parts.lower.Selected;
						if(matchmid)
						{
							if(jobis3dfloor)
								matchmid = selectedVisualSideParts.Contains(GetVisualSidePartKey(j.sidedef, VisualGeometryType.WALL_MIDDLE_3D, j.controlSide));
							else
								matchmid = ((parts.middledouble != null && parts.middledouble.Selected)
									|| (parts.middlesingle != null && parts.middlesingle.Selected));
						}
					}
				}

				if(!matchbottom && !matchtop && !matchmid) continue;

				if(singleselection && !jobis3dfloor && j.sidedef == start.Sidedef)
				{
					switch(start.GeometryType)
					{
						case VisualGeometryType.WALL_UPPER:
							matchmid = false;
							matchbottom = false;
							break;
						case VisualGeometryType.WALL_MIDDLE:
							matchtop = false;
							matchbottom = false;
							break;
						case VisualGeometryType.WALL_LOWER:
							matchtop = false;
							matchmid = false;
							break;
					}
				}

				if(matchtop) matchtop = (j.sidedef != start.Sidedef || start.GeometryType != VisualGeometryType.WALL_UPPER);
				if(matchmid)
				{
					bool startingpart = j.sidedef == start.Sidedef
						&& ((start.GeometryType == VisualGeometryType.WALL_MIDDLE_3D
							&& jobis3dfloor && j.controlSide == first.controlSide)
							|| (start.GeometryType != VisualGeometryType.WALL_MIDDLE_3D && !jobis3dfloor));
					matchmid = !startingpart;
				}
				if(matchbottom) matchbottom = (j.sidedef != start.Sidedef || start.GeometryType != VisualGeometryType.WALL_LOWER);
				bool localFofX = alignx && matchmid && jobis3dfloor && CanUseLocalFofOffsetX(j.sidedef);
				if(matchmid && jobis3dfloor)
				{
					if(aligning3dfloor && jobsource == firstsource)
					{
						if(localFofX && !(start is VisualMiddleBack))
							PlanSharedFofSideOffsetX(start.Sidedef, j.sidedef, parts, vwidth, edits);
						localFofX = false;
						matchmid = false;
					}
					else if(!edits.ClaimMiddle(jobsource)) matchmid = false;
				}

				if(matchtop)
				{
					if(alignx) edits.Set(j.sidedef, "scalex_top", first.scaleX);
					if(aligny) edits.Set(j.sidedef, "scaley_top", j.scaleY);
				}
				if(matchmid)
				{
					if(alignx) edits.Set(jobsource, "scalex_mid", first.scaleX);
					if(aligny) edits.Set(jobsource, "scaley_mid", j.scaleY);
				}
				if(matchbottom)
				{
					if(alignx) edits.Set(j.sidedef, "scalex_bottom", first.scaleX);
					if(aligny) edits.Set(j.sidedef, "scaley_bottom", j.scaleY);
				}

				double srb2span = srb2 ? j.sidedef.Line.Length / scalex * first.scaleX : 0.0;
				if(srb2 && alignx)
				{
					double phase = j.forward ? j.offsetx : j.offsetx - srb2span;
					double middle = phase - j.sidedef.OffsetX;
					double wall = (first.scaleX < 0 ? -phase : phase) - j.sidedef.OffsetX;
					if(matchtop) edits.Set(j.sidedef, "offsetx_top", Math.Round(wall % vwidth), vwidth);
					if(matchbottom) edits.Set(j.sidedef, "offsetx_bottom", Math.Round(wall % vwidth), vwidth);
					if(localFofX)
						edits.Set(j.sidedef, "offsetx_mid", Math.Round((middle - ReadOffset(jobsource, "offsetx_mid")) % vwidth), vwidth);
					else if(matchmid)
					{
						if(jobis3dfloor) middle -= ReadOffset(j.sidedef, "offsetx_mid");
						edits.Set(jobsource, "offsetx_mid", Math.Round(middle % vwidth), vwidth);
					}
				}

				if(j.forward) 
				{
					if(alignx && !srb2)
					{
						double offset = j.offsetx;
						offset -= j.sidedef.OffsetX;

						if(matchtop)
						{
							edits.Set(j.sidedef, "offsetx_top", Math.Round(offset % vwidth, General.Map.FormatInterface.VertexDecimals), vwidth);
						}
						if(matchbottom)
						{
							edits.Set(j.sidedef, "offsetx_bottom", Math.Round(offset % vwidth, General.Map.FormatInterface.VertexDecimals), vwidth);
						}
						if(localFofX)
							edits.Set(j.sidedef, "offsetx_mid", Math.Round((offset - jobsource.Fields.GetValue("offsetx_mid", 0.0))
								% vwidth, General.Map.FormatInterface.VertexDecimals), vwidth);
						else if(matchmid)
						{
							if(jobis3dfloor) offset -= j.sidedef.Fields.GetValue("offsetx_mid", 0.0);
							edits.Set(jobsource, "offsetx_mid", Math.Round(offset % vwidth, General.Map.FormatInterface.VertexDecimals), vwidth);
						}
					}

					if(aligny) 
					{
						double offset;

						if (!worldpanning)
							offset = ((start.Sidedef.Sector.CeilHeight - j.ceilingHeight) / scaley) * Math.Abs(j.scaleY)  + ystartalign - j.sidedef.OffsetY;
						else
							offset = (start.Sidedef.Sector.CeilHeight - j.ceilingHeight + ystartalign - j.sidedef.OffsetY);

						if (matchtop)
						{
							double scale = !worldpanning ? j.scaleY / scaley : 1.0f;

							edits.Set(j.sidedef, "offsety_top", Math.Round(Tools.GetSidedefTopOffsetY(j.sidedef, offset, scale, true) % vheight, offsetDecimals), vheight);

						}
						if (matchbottom)
						{
							double scale = !worldpanning ? j.scaleY / scaley : 1.0f;

							edits.Set(j.sidedef, "offsety_bottom", Math.Round(Tools.GetSidedefBottomOffsetY(j.sidedef, offset, scale, true) % vheight, offsetDecimals), vheight);
						}
						if(matchmid) 
						{
							if(jobis3dfloor)
							{
								double controloffset = offset + j.sidedef.OffsetY - jobsource.OffsetY;
								edits.Set(jobsource, "offsety_mid", Math.Round(controloffset % vheight, offsetDecimals), vheight);
							} 
							else
							{
								ImageData tex = General.Map.Data.GetTextureImage(j.sidedef.LongMiddleTexture);
								double scale = !worldpanning ? j.scaleY / scaley : 1.0f;
								offset = Tools.GetSidedefMiddleOffsetY(j.sidedef, offset, scale, true);

								if (tex != null && tex.IsImageLoaded)
								{
									bool startisnonwrappedmidtex = (start.Sidedef.Other != null && start.GeometryType == VisualGeometryType.WALL_MIDDLE && !start.Sidedef.IsFlagSet("wrapmidtex") && !start.Sidedef.Line.IsFlagSet("wrapmidtex"));
									bool cursideisnonwrappedmidtex = (j.sidedef.Other != null && !j.sidedef.IsFlagSet("wrapmidtex") && !j.sidedef.Line.IsFlagSet("wrapmidtex"));
									
									if(!cursideisnonwrappedmidtex) offset %= vheight;

									if(!startisnonwrappedmidtex && cursideisnonwrappedmidtex)
									{
										double curoffset = UniFields.GetFloat(j.sidedef.Fields, "offsety_mid") + j.sidedef.OffsetY;
										offset += vheight * Math.Round(curoffset / vheight - 0.5f * Math.Sign(j.scaleY));

										if(j.sidedef.Line.IsFlagSet(General.Map.Config.PegMidtextureFlag) || Math.Sign(j.scaleY) == -1)
										{
											if(offset < -vheight)
												offset += vheight;
											else if(offset > j.sidedef.GetMiddleHeight())
												offset -= vheight;
										}
										else
										{
											if(offset < -(j.sidedef.GetMiddleHeight() + vheight))
												offset += vheight;
											else if(offset > vheight)
												offset -= vheight;
										}
									}
								}

								edits.Set(j.sidedef, "offsety_mid", Math.Round(offset, offsetDecimals),
									j.sidedef.Other != null && !j.sidedef.IsFlagSet("wrapmidtex")
										&& !j.sidedef.Line.IsFlagSet("wrapmidtex") ? 0.0 : vheight);
							}
						}
					}

					backwardoffset = j.offsetx;

					if(srb2)
						forwardoffset = (j.offsetx + srb2span) % vwidth;
					else if (!worldpanning)
					{
						if (texture is HiResImage)
							forwardoffset = j.offsetx + Math.Round((j.sidedef.Line.Length / scalex) % vwidth, General.Map.FormatInterface.VertexDecimals);
						else
							forwardoffset = j.offsetx + Math.Round((j.sidedef.Line.Length / scalex * Math.Abs(first.scaleX)) % vwidth, General.Map.FormatInterface.VertexDecimals);
					}
					else
						forwardoffset = Math.Round((j.offsetx + j.sidedef.Line.Length) % vwidth, General.Map.FormatInterface.VertexDecimals);

					j.sidedef.Marked = true;

					v = j.sidedef.IsFront ? j.sidedef.Line.Start : j.sidedef.Line.End;
					AddSidedefsForAlignment(todo, v, false, backwardoffset, j.scaleY, texturehashes, true, alignmentcontrolside, allowmixedselectedalignment);

					v = j.sidedef.IsFront ? j.sidedef.Line.End : j.sidedef.Line.Start;
					AddSidedefsForAlignment(todo, v, true, forwardoffset, j.scaleY, texturehashes, true, alignmentcontrolside, allowmixedselectedalignment);
				} 
				else
				{
					if(alignx && !srb2) 
					{
						double offset;
						
						if(!worldpanning)
						{
							if (texture is HiResImage)
								offset = Math.Round((j.offsetx - j.sidedef.OffsetX - j.sidedef.Line.Length / scalex) % vwidth, General.Map.FormatInterface.VertexDecimals);
							else
								offset = Math.Round((j.offsetx - j.sidedef.OffsetX - j.sidedef.Line.Length / scalex * first.scaleX) % vwidth, General.Map.FormatInterface.VertexDecimals);
						}
						else
							offset = Math.Round((j.offsetx - j.sidedef.OffsetX - j.sidedef.Line.Length) % vwidth, General.Map.FormatInterface.VertexDecimals);

						if(matchtop)
						{
							edits.Set(j.sidedef, "offsetx_top", Math.Round(offset % vwidth, General.Map.FormatInterface.VertexDecimals), vwidth);
						}
						if(matchbottom)
						{
							edits.Set(j.sidedef, "offsetx_bottom", Math.Round(offset % vwidth, General.Map.FormatInterface.VertexDecimals), vwidth);
						}
						if(localFofX)
							edits.Set(j.sidedef, "offsetx_mid", Math.Round((offset - jobsource.Fields.GetValue("offsetx_mid", 0.0))
								% vwidth, General.Map.FormatInterface.VertexDecimals), vwidth);
						else if(matchmid)
						{
							if(jobis3dfloor) offset -= j.sidedef.Fields.GetValue("offsetx_mid", 0.0);
							edits.Set(jobsource, "offsetx_mid", Math.Round(offset % vwidth, General.Map.FormatInterface.VertexDecimals), vwidth);
						}
					}

					if(aligny) 
					{
						double offset = ((start.Sidedef.Sector.CeilHeight - j.ceilingHeight) / scaley) * Math.Abs(j.scaleY) + ystartalign;
						offset -= j.sidedef.OffsetY;

						if(matchtop)
						{
							double scale = !worldpanning ? j.scaleY / scaley : 1.0f;

							edits.Set(j.sidedef, "offsety_top", Math.Round(Tools.GetSidedefTopOffsetY(j.sidedef, offset, scale, true) % vheight, offsetDecimals), vheight);
						}
						if(matchbottom)
						{
							double scale = !worldpanning ? j.scaleY / scaley : 1.0f;

							edits.Set(j.sidedef, "offsety_bottom", Math.Round(Tools.GetSidedefBottomOffsetY(j.sidedef, offset, scale, true) % vheight, offsetDecimals), vheight);
						}
						if(matchmid) 
						{
							if(jobis3dfloor)
							{
								double controloffset = offset + j.sidedef.OffsetY - jobsource.OffsetY;
								edits.Set(jobsource, "offsety_mid", Math.Round(controloffset % vheight, offsetDecimals), vheight);
							} 
							else 
							{
								ImageData tex = General.Map.Data.GetTextureImage(j.sidedef.LongMiddleTexture);
								double scale = !worldpanning ? j.scaleY / scaley : 1.0;
								offset = Tools.GetSidedefMiddleOffsetY(j.sidedef, offset, scale, true);

								if(tex != null && tex.IsImageLoaded)
								{
									bool startisnonwrappedmidtex = (start.Sidedef.Other != null && start.GeometryType == VisualGeometryType.WALL_MIDDLE && !start.Sidedef.IsFlagSet("wrapmidtex") && !start.Sidedef.Line.IsFlagSet("wrapmidtex"));
									bool cursideisnonwrappedmidtex = (j.sidedef.Other != null && !j.sidedef.IsFlagSet("wrapmidtex") && !j.sidedef.Line.IsFlagSet("wrapmidtex"));
									
									if(!cursideisnonwrappedmidtex) offset %= vheight;

									if(!startisnonwrappedmidtex && cursideisnonwrappedmidtex)
									{
										double curoffset = UniFields.GetFloat(j.sidedef.Fields, "offsety_mid") + j.sidedef.OffsetY;
										offset += tex.Height * Math.Round(curoffset / vheight - 0.5f * Math.Sign(j.scaleY));

										if(j.sidedef.Line.IsFlagSet(General.Map.Config.PegMidtextureFlag) || Math.Sign(j.scaleY) == -1)
										{
											if(offset < -vheight)
												offset += vheight;
											else if(offset > j.sidedef.GetMiddleHeight())
												offset -= vheight;
										}
										else
										{
											if(offset < -(j.sidedef.GetMiddleHeight() + vheight))
												offset += vheight;
											else if(offset > vheight)
												offset -= vheight;
										}
									}
								}

								edits.Set(j.sidedef, "offsety_mid", Math.Round(offset, offsetDecimals),
									j.sidedef.Other != null && !j.sidedef.IsFlagSet("wrapmidtex")
										&& !j.sidedef.Line.IsFlagSet("wrapmidtex") ? 0.0 : vheight);
							}
						}
					}

					forwardoffset = j.offsetx;

					if(srb2)
						backwardoffset = (j.offsetx - srb2span) % vwidth;
					else if (!worldpanning)
					{
						if (texture is HiResImage)
							backwardoffset = Math.Round((j.offsetx - j.sidedef.Line.Length / scalex) % vwidth, General.Map.FormatInterface.VertexDecimals);
						else
							backwardoffset = Math.Round((j.offsetx - j.sidedef.Line.Length / scalex * Math.Abs(first.scaleX)) % vwidth, General.Map.FormatInterface.VertexDecimals);
					}
					else
						backwardoffset = Math.Round((j.offsetx - j.sidedef.Line.Length) % vwidth, General.Map.FormatInterface.VertexDecimals);

					j.sidedef.Marked = true;

					v = j.sidedef.IsFront ? j.sidedef.Line.End : j.sidedef.Line.Start;
					AddSidedefsForAlignment(todo, v, true, forwardoffset, j.scaleY, texturehashes, true, alignmentcontrolside, allowmixedselectedalignment);

					v = j.sidedef.IsFront ? j.sidedef.Line.Start : j.sidedef.Line.End;
					AddSidedefsForAlignment(todo, v, false, backwardoffset, j.scaleY, texturehashes, true, alignmentcontrolside, allowmixedselectedalignment);
				}
			}
		}

		internal bool CanUseLocalFofOffsetX(Sidedef side)
		{
			if(side == null || side.IsDisposed || side.Line == null || side.Other == null
				|| !string.Equals(General.Map.Config.EngineName, "srb2", StringComparison.OrdinalIgnoreCase)
				|| !General.Map.UDMF || !General.Map.Config.UseLocalSidedefTextureOffsets
				|| side.LongMiddleTexture != MapSet.EmptyLongName) return false;

			if(side.IsFront && side.Sector?.Sidedefs != null)
			{
				foreach(Sidedef control in side.Sector.Sidedefs)
				{
					if(control == null || control.IsDisposed || !control.IsFront || control.Line.Action == 0
						|| (control != side && !SRB2FOFOffsets.UsesTransferLine(control.Line))) continue;
					if(General.Map.Config.LinedefActions.TryGetValue(control.Line.Action, out LinedefActionInfo info)
						&& info.Id.StartsWith("srb2_fof", StringComparison.OrdinalIgnoreCase)) return false;
				}
			}
			return true;
		}

		private void PlanSharedFofSideOffsetX(Sidedef reference, Sidedef side, VisualSidedefParts parts,
			double texturewidth, SidedefTextureAlignment edits)
		{
			if(reference.Other == null || side.Other.Sector != reference.Other.Sector
				|| (parts.middleback != null && parts.middleback.Count > 0)) return;

			Vector2D referenceleft = (reference.IsFront ? reference.Line.Start : reference.Line.End).Position;
			Vector2D referenceright = (reference.IsFront ? reference.Line.End : reference.Line.Start).Position;
			Vector2D axis = (referenceright - referenceleft).GetNormal();
			Vector2D left = (side.IsFront ? side.Line.Start : side.Line.End).Position - referenceleft;
			Vector2D right = (side.IsFront ? side.Line.End : side.Line.Start).Position - referenceleft;
			double distance = Vector2D.DotProduct(left, axis);
			double enddistance = Vector2D.DotProduct(right, axis);
			if(enddistance <= distance || (left - distance * axis).GetLengthSq() > 0.000001
				|| (right - enddistance * axis).GetLengthSq() > 0.000001) return;

			double scale = 1.0;
			foreach(VisualMiddle3D layer in parts.middle3d)
			{
				Linedef control = layer.GetControlLinedef();
				if(control == null || control.Front == side || control.IsFlagSet("transfer") || control.IsFlagSet("32768")
					|| (layer.Triangles > 0 && (layer.Texture == null || layer.Texture.Scale.x != 1.0))) return;
				scale = control.Front.Fields.GetValue("scalex_mid", 1.0);
				if(parts.middle3d.Count > 1 && scale != 1.0) return;
			}

			double offset = Math.Round(reference.OffsetX + Math.Truncate(reference.Fields.GetValue("offsetx_mid", 0.0))
				+ distance * scale - side.OffsetX, MidpointRounding.AwayFromZero);
			if((offset < short.MinValue || offset > short.MaxValue) && parts.middle3d.Count == 1 && texturewidth > 0.0)
				offset %= texturewidth;
			if(offset < short.MinValue || offset > short.MaxValue
				|| SidedefTextureAlignment.Equivalent(side.Fields.GetValue("offsetx_mid", 0.0), offset, texturewidth)) return;

			edits.Set(side, "offsetx_mid", offset);
		}

		private void AddSidedefsForAlignment(Stack<SidedefAlignJob> stack, Vertex v, bool forward, double offsetx, double scaleY, HashSet<long> texturelongnames, bool udmf, Sidedef alignmentcontrolside, bool allowmixedselectedalignment = false)
		{
			foreach(Linedef ld in v.Linedefs)
			{
				Sidedef side1 = forward ? ld.Front : ld.Back;
				Sidedef side2 = forward ? ld.Back : ld.Front;

				if((side1 != null && side1.Marked) || (side2 != null && side2.Marked)) continue;

				if((ld.Start == v) && (side1 != null) && !side1.Marked)
				{
					List<Sidedef> controlSides = GetControlSides(side1, udmf);

					foreach(Sidedef s in controlSides)
					{
						bool correctpart = allowmixedselectedalignment
							|| (alignmentcontrolside == null ? s == side1 : s != side1);
						if(correctpart && (!singleselection || BuilderModesTools.SidedefTextureMatch(this, s, texturelongnames)))
						{
							SidedefAlignJob nj = new SidedefAlignJob();
							nj.forward = forward;
							nj.offsetx = offsetx;
							nj.scaleY = scaleY;
							nj.sidedef = side1;
							nj.controlSide = s;
							stack.Push(nj);
						}
					}
				} 
				else if((ld.End == v) && (side2 != null) && !side2.Marked) 
				{
					List<Sidedef> controlSides = GetControlSides(side2, udmf);

					foreach(Sidedef s in controlSides) 
					{
						bool correctpart = allowmixedselectedalignment
							|| (alignmentcontrolside == null ? s == side2 : s != side2);
						if(correctpart && (!singleselection || BuilderModesTools.SidedefTextureMatch(this, s, texturelongnames)))
						{
							SidedefAlignJob nj = new SidedefAlignJob();
							nj.forward = forward;
							nj.offsetx = offsetx;
							nj.scaleY = scaleY;
							nj.sidedef = side2;
							nj.controlSide = s;
							stack.Push(nj);
						}
					}
				}
			}
		}

		private static long GetVisualSidePartKey(BaseVisualGeometrySidedef side)
		{
			Sidedef controlside = null;
			if(side.GeometryType == VisualGeometryType.WALL_MIDDLE_3D)
			{
				Linedef controlline = side.GetControlLinedef();
				if(controlline != null) controlside = controlline.Front;
			}
			return GetVisualSidePartKey(side.Sidedef, side.GeometryType, controlside);
		}

		private static long GetVisualSidePartKey(Sidedef side, VisualGeometryType geoType, Sidedef controlside)
		{
			int part = (geoType == VisualGeometryType.WALL_MIDDLE_3D && controlside != null)
				? controlside.Index : ~((int)geoType);
			return ((long)side.Index << 32) | (uint)part;
		}

		private List<Sidedef> GetControlSides(Sidedef side, bool udmf) 
		{
			if(side.Other == null) return new List<Sidedef> { side };
			if(side.Other.Sector.Tag == 0) return new List<Sidedef> { side };

			SectorData data = GetSectorDataEx(side.Other.Sector);
			if(data == null || data.ExtraFloors.Count == 0) return new List<Sidedef> { side };

			List<Sidedef> sides = new List<Sidedef>();
			foreach(Effect3DFloor ef in data.ExtraFloors)
				sides.Add(ef.Linedef.Front);

			if(udmf)
				sides.Add(side);
			else
				sides.Insert(0, side);

			return sides;
		}

		#endregion
	}
}
