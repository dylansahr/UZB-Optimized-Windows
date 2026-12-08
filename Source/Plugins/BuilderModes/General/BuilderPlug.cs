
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
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Actions;
using CodeImp.DoomBuilder.BuilderModes.Interface;
using CodeImp.DoomBuilder.BuilderModes.IO;
using CodeImp.DoomBuilder.Controls;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Plugins;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Windows;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal class ToastMessages
	{
		public static readonly string VISUALSLOPING = "visualsloping";
		public static readonly string CHANGEMAPELEMENTINDEX = "changemapelementindex";
	}

	public class BuilderPlug : Plug
	{
		#region ================== API Declarations

		[DllImport("user32.dll")]
		internal static extern int GetWindowLong(IntPtr hWnd, int nIndex);
		
		#endregion
		
		#region ================== Constants

		internal const int WS_HSCROLL = 0x100000;
		internal const int WS_VSCROLL = 0x200000;
		internal const int GWL_STYLE = -16;
		
		#endregion

		#region ================== Structs (mxd)

		public struct MakeDoorSettings
		{
			public readonly string DoorTexture;
			public readonly string TrackTexture;
			public readonly string CeilingTexture;
			public readonly bool ResetOffsets;
			public readonly bool ApplyActionSpecials;
			public readonly bool ApplyTag;

			public MakeDoorSettings(string doortexture, string tracktexture, string ceilingtexture, bool resetoffsets, bool applyactionspecials, bool applytag)
			{
				DoorTexture = doortexture;
				TrackTexture = tracktexture;
				CeilingTexture = ceilingtexture;
				ResetOffsets = resetoffsets;
				ApplyActionSpecials = applyactionspecials;
				ApplyTag = applytag;
			}
		}

		#endregion

		#region ================== Variables

		private static BuilderPlug me;
		private readonly SRB2Spring2DPreview springpreview2d = new SRB2Spring2DPreview();
		
		private MenusForm menusform;
		private FindReplaceForm findreplaceform;
		private ErrorCheckForm errorcheckform;
		private PreferencesForm preferencesform;
		
		private UndoRedoPanel undoredopanel;
		private Docker undoredodocker;
		private SectorDrawingOptionsPanel drawingOverridesPanel;
		private Docker drawingOverridesDocker;
		
		private int showvisualthings;
		private bool usegravity;
		private int changeheightbysidedef;
		private bool editnewthing;
		private bool editnewsector;
		private bool additiveselect;
		private bool additivepaintselect;
		private bool autoclearselection;
		private bool visualmodeclearselection;
		private string copiedtexture;
		private string copiedflat;
		private Point copiedoffsets;
		private VertexProperties copiedvertexprops;
		private SectorProperties copiedsectorprops;
		private SidedefProperties copiedsidedefprops;
		private LinedefProperties copiedlinedefprops;
		private ThingProperties copiedthingprops;
		private bool viewselectionnumbers;
		private bool viewselectioneffects;
		private float stitchrange;
		private float highlightrange;
		private float highlightthingsrange;
		private float splitlinedefsrange;
		private float mouseselectionthreshold;
		private bool autodragonpaste;
		private bool autoAlignTextureOffsetsOnCreate;
		private bool dontMoveGeometryOutsideMapBoundary;
		private bool autoDrawOnEdit;
		private bool marqueSelectTouching;
		private bool syncSelection;
		private bool lockSectorTextureOffsetsWhileDragging;
		private bool lock3DFloorSectorTextureOffsetsWhileDragging;
		private bool syncthingedit;
		private bool alphabasedtexturehighlighting;
		private bool showlightradii;
		private bool showsoundradii;
		private bool showspringguides;
		private bool springguidereversegravity;
		private int scaletexturesonslopes;
		private int eventlinelabelvisibility;
		private int eventlinelabelstyle;
		private bool eventlinedistinctcolors;
		private bool useoppositesmartpivothandle;
		private bool selectchangedafterundoredo;
		private bool selectadjacentvisualvertexslopehandles;
		private bool usebuggyfloodselect;

		#endregion

		#region ================== Properties

		public override string Name { get { return "Ultimate Zone Builder"; } }
		public static BuilderPlug Me { get { return me; } }

		public override bool StrictRevisionMatching { get { return true; } }
		public override int MinimumRevision { get { return Assembly.GetExecutingAssembly().GetName().Version.Revision; } }
		
		public MenusForm MenusForm { get { return menusform; } }
		public FindReplaceForm FindReplaceForm { get { return findreplaceform ?? (findreplaceform = new FindReplaceForm()); } }
		public ErrorCheckForm ErrorCheckForm { get { return errorcheckform ?? (errorcheckform = new ErrorCheckForm()); } }
		public PreferencesForm PreferencesForm { get { return preferencesform; } }

		public int ShowVisualThings { get { return showvisualthings; } set { showvisualthings = value; } }
		public bool UseGravity { get { return usegravity; } set { usegravity = value; } }
		public int ChangeHeightBySidedef { get { return changeheightbysidedef; } }
		public bool EditNewThing { get { return editnewthing; } }
		public bool EditNewSector { get { return editnewsector; } }
		public bool AdditiveSelect { get { return additiveselect; } }
		public bool AdditivePaintSelect { get { return additivepaintselect; } }
		public bool AutoClearSelection { get { return autoclearselection; } }
		public bool VisualModeClearSelection { get { return visualmodeclearselection; } }
		public string CopiedTexture { get { return copiedtexture; } set { copiedtexture = value; } }
		public string CopiedFlat { get { return copiedflat; } set { copiedflat = value; } }
		public Point CopiedOffsets { get { return copiedoffsets; } set { copiedoffsets = value; } }
		public VertexProperties CopiedVertexProps { get { return copiedvertexprops; } set { copiedvertexprops = value; } }
		public SectorProperties CopiedSectorProps { get { return copiedsectorprops; } set { copiedsectorprops = value; } }
		public SidedefProperties CopiedSidedefProps { get { return copiedsidedefprops; } set { copiedsidedefprops = value; } }
		public LinedefProperties CopiedLinedefProps { get { return copiedlinedefprops; } set { copiedlinedefprops = value; } }
		public ThingProperties CopiedThingProps { get { return copiedthingprops; } set { copiedthingprops = value; } }
		public bool ViewSelectionNumbers { get { return viewselectionnumbers; } set { viewselectionnumbers = value; } }
		public bool ViewSelectionEffects { get { return viewselectioneffects; } set { viewselectioneffects = value; } }
		public float StitchRange { get { return stitchrange; } internal set { stitchrange = value; } }
		public float HighlightRange { get { return highlightrange; } }
		public float HighlightThingsRange { get { return highlightthingsrange; } }
		public float SplitLinedefsRange { get { return splitlinedefsrange; } }
		public float MouseSelectionThreshold { get { return mouseselectionthreshold; } }
		public bool AutoDragOnPaste { get { return autodragonpaste; } set { autodragonpaste = value; } }
		public bool AutoDrawOnEdit { get { return autoDrawOnEdit; } set { autoDrawOnEdit = value; } }
		public bool AutoAlignTextureOffsetsOnCreate { get { return autoAlignTextureOffsetsOnCreate; } set { autoAlignTextureOffsetsOnCreate = value; } }
		public bool DontMoveGeometryOutsideMapBoundary { get { return dontMoveGeometryOutsideMapBoundary; } set { DontMoveGeometryOutsideMapBoundary = value; } }
		public bool MarqueSelectTouching { get { return marqueSelectTouching; } set { marqueSelectTouching = value; } }
		public bool SyncSelection { get { return syncSelection; } set { syncSelection = value; } }
		public bool LockSectorTextureOffsetsWhileDragging { get { return lockSectorTextureOffsetsWhileDragging; } internal set { lockSectorTextureOffsetsWhileDragging = value; } }
		public bool Lock3DFloorSectorTextureOffsetsWhileDragging { get { return lock3DFloorSectorTextureOffsetsWhileDragging; } internal set { lock3DFloorSectorTextureOffsetsWhileDragging = value; } }
		public bool SyncronizeThingEdit { get { return syncthingedit; } internal set { syncthingedit = value; } }
		public bool AlphaBasedTextureHighlighting { get { return alphabasedtexturehighlighting; } internal set { alphabasedtexturehighlighting = value; } }
		public bool ShowLightRadii { get { return showlightradii; } internal set { showlightradii = value; } }
		public bool ShowSoundRadii { get { return showsoundradii; } internal set { showsoundradii = value; } }
		public bool ShowSpringGuides { get { return showspringguides; } }
		public bool SpringGuideReverseGravity { get { return springguidereversegravity; } }
		public int ScaleTexturesOnSlopes { get { return scaletexturesonslopes; } internal set { scaletexturesonslopes = value; } }
		public int EventLineLabelVisibility { get { return eventlinelabelvisibility; } internal set { eventlinelabelvisibility = value; } }
		public int EventLineLabelStyle { get { return eventlinelabelstyle; } internal set { eventlinelabelstyle = value; } }
		public bool EventLineDistinctColors { get { return eventlinedistinctcolors; } internal set { eventlinedistinctcolors = value; } }
		public bool UseOppositeSmartPivotHandle { get { return useoppositesmartpivothandle; } internal set { useoppositesmartpivothandle = value; } }
		public bool SelectChangedafterUndoRedo { get { return selectchangedafterundoredo; } internal set { selectchangedafterundoredo = value; } }
		public bool SelectAdjacentVisualVertexSlopeHandles { get { return selectadjacentvisualvertexslopehandles; } internal set { selectadjacentvisualvertexslopehandles = value; } }
		public bool UseBuggyFloodSelect { get { return usebuggyfloodselect; } internal set { usebuggyfloodselect = value; } }

		internal MakeDoorSettings MakeDoor;

		#endregion

		#region ================== Initialize / Dispose

		public override void OnInitialize()
		{
			me = this;

			showvisualthings = 2;
			usegravity = false;
			LoadSettings();
			LoadUISettings();
			
			menusform = new MenusForm();
			menusform.Register();
			menusform.TextureOffsetLock.Checked = lockSectorTextureOffsetsWhileDragging;
			menusform.TextureOffset3DFloorLock.Checked = lock3DFloorSectorTextureOffsetsWhileDragging;
			menusform.SyncronizeThingEditButton.Checked = syncthingedit;
			menusform.SyncronizeThingEditSectorsItem.Checked = syncthingedit;
			menusform.SyncronizeThingEditLinedefsItem.Checked = syncthingedit;
			menusform.ItemLightRadii.Checked = showlightradii;
			menusform.ButtonLightRadii.Checked = showlightradii;
			menusform.ItemSoundRadii.Checked = showsoundradii;
			menusform.ButtonSoundRadii.Checked = showsoundradii;
			
			undoredopanel = new UndoRedoPanel();
			undoredodocker = new Docker("undoredo", "Undo / Redo", undoredopanel);
			General.Interface.AddDocker(undoredodocker);

			drawingOverridesPanel = new SectorDrawingOptionsPanel();
			drawingOverridesDocker = new Docker("drawingoverrides", "Draw Settings", drawingOverridesPanel);

			General.Actions.BindMethods(this);

			General.ToastManager.RegisterToast(ToastMessages.VISUALSLOPING, "Visual sloping", "Toasts related to visual sloping");
			General.ToastManager.RegisterToast(ToastMessages.CHANGEMAPELEMENTINDEX, "Change map element index", "Toasts related to changing the index of map elements");
		}

		public override void Dispose()
		{
			if(!IsDisposed)
			{
				General.Interface.RemoveDocker(undoredodocker);

				undoredopanel.Dispose();
				drawingOverridesPanel.Dispose();
				menusform.Unregister();
				menusform.Dispose();
				menusform = null;

				if(findreplaceform != null)
				{
					findreplaceform.Dispose();
					findreplaceform = null;
				}
				if(errorcheckform != null)
				{
					errorcheckform.Dispose();
					errorcheckform = null;
				}
				
				me = null;
				base.Dispose();
			}
		}

		#endregion

		#region ================== Methods

		private void LoadSettings()
		{
			changeheightbysidedef = General.Settings.ReadPluginSetting("changeheightbysidedef", 0);
			editnewthing = General.Settings.ReadPluginSetting("editnewthing", true);
			editnewsector = General.Settings.ReadPluginSetting("editnewsector", false);
			additiveselect = General.Settings.ReadPluginSetting("additiveselect", false);
			additivepaintselect = General.Settings.ReadPluginSetting("additivepaintselect", additiveselect);
			autoclearselection = General.Settings.ReadPluginSetting("autoclearselection", false);
			visualmodeclearselection = General.Settings.ReadPluginSetting("visualmodeclearselection", false);
			stitchrange = General.Settings.ReadPluginSetting("stitchrange", 20);
			highlightrange = General.Settings.ReadPluginSetting("highlightrange", 20);
			highlightthingsrange = General.Settings.ReadPluginSetting("highlightthingsrange", 10);
			splitlinedefsrange = General.Settings.ReadPluginSetting("splitlinedefsrange", 10);
			mouseselectionthreshold = General.Settings.ReadPluginSetting("mouseselectionthreshold", 2);
			autodragonpaste = General.Settings.ReadPluginSetting("autodragonpaste", false);
			autoDrawOnEdit = General.Settings.ReadPluginSetting("autodrawonedit", true);
			autoAlignTextureOffsetsOnCreate = General.Settings.ReadPluginSetting("autoaligntextureoffsetsoncreate", false);
			dontMoveGeometryOutsideMapBoundary = General.Settings.ReadPluginSetting("dontmovegeometryoutsidemapboundary", false);
			syncSelection = General.Settings.ReadPluginSetting("syncselection", false);
			scaletexturesonslopes = General.Settings.ReadPluginSetting("scaletexturesonslopes", 0);
			eventlinelabelvisibility = General.Settings.ReadPluginSetting("eventlinelabelvisibility", 3);
			eventlinelabelstyle = General.Settings.ReadPluginSetting("eventlinelabelstyle", 2);
			eventlinedistinctcolors = General.Settings.ReadPluginSetting("eventlinedistinctcolors", true);
			useoppositesmartpivothandle = General.Settings.ReadPluginSetting("useoppositesmartpivothandle", true);
			selectchangedafterundoredo = General.Settings.ReadPluginSetting("selectchangedafterundoredo", false);
			usebuggyfloodselect = General.Settings.ReadPluginSetting("usebuggyfloodselect", false);
		}

		private void LoadUISettings()
		{
			lockSectorTextureOffsetsWhileDragging = General.Settings.ReadPluginSetting("locktextureoffsets", false);
			lock3DFloorSectorTextureOffsetsWhileDragging = General.Settings.ReadPluginSetting("lock3dfloortextureoffsets", false);
			viewselectionnumbers = General.Settings.ReadPluginSetting("viewselectionnumbers", true);
			viewselectioneffects = General.Settings.ReadPluginSetting("viewselectioneffects", true);
			syncthingedit = General.Settings.ReadPluginSetting("syncthingedit", true);
			bool fullsurfacepickingapplied = General.Settings.ReadPluginSetting("fullsurfacepickingpreview23", false);
			if(!fullsurfacepickingapplied)
			{
				alphabasedtexturehighlighting = false;
				General.Settings.WritePluginSetting("alphabasedtexturehighlighting", false);
				General.Settings.WritePluginSetting("fullsurfacepickingpreview23", true);
			}
			else
			{
				alphabasedtexturehighlighting = General.Settings.ReadPluginSetting("alphabasedtexturehighlighting", false);
			}
			showlightradii = General.Settings.ReadPluginSetting("showlightradii", true);
			showsoundradii = General.Settings.ReadPluginSetting("showsoundradii", true);
			showspringguides = General.Settings.ReadPluginSetting("showspringguides", false);
			springguidereversegravity = General.Settings.ReadPluginSetting("springguidereversegravity", false);
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		private void SaveUISettings() 
		{
			General.Settings.WritePluginSetting("locktextureoffsets", lockSectorTextureOffsetsWhileDragging);
			General.Settings.WritePluginSetting("lock3dfloortextureoffsets", lock3DFloorSectorTextureOffsetsWhileDragging);
			General.Settings.WritePluginSetting("viewselectionnumbers", viewselectionnumbers);
			General.Settings.WritePluginSetting("viewselectioneffects", viewselectioneffects);
			General.Settings.WritePluginSetting("syncthingedit", syncthingedit);
			General.Settings.WritePluginSetting("alphabasedtexturehighlighting", alphabasedtexturehighlighting);
			General.Settings.WritePluginSetting("showlightradii", showlightradii);
			General.Settings.WritePluginSetting("showsoundradii", showsoundradii);
			General.Settings.WritePluginSetting("showspringguides", showspringguides);
			General.Settings.WritePluginSetting("springguidereversegravity", springguidereversegravity);
		}

		internal void SetSpringGuideGravity(bool reversed)
		{
			if(springguidereversegravity == reversed) return;
			springguidereversegravity = reversed;
			General.Settings.WritePluginSetting("springguidereversegravity", reversed);
			menusform.UpdateSpringGuidesMenu();
			springpreview2d.Dispose();
			BaseVisualMode visualmode = General.Editing.Mode as BaseVisualMode;
			if(visualmode != null) visualmode.OnSpringGuideGravityChanged();
			ThingsMode thingsmode = General.Editing.Mode as ThingsMode;
			if(thingsmode != null) thingsmode.OnSpringGuidesVisibilityChanged();
			General.Interface.DisplayStatus(StatusType.Info, "Spring guide gravity: "
				+ (reversed ? "reversed (up)." : "normal (down)."));
			General.Interface.RedrawDisplay();
		}

		[BeginAction("togglespringguides")]
		private void ToggleSpringGuides()
		{
			showspringguides = !showspringguides;
			General.Settings.WritePluginSetting("showspringguides", showspringguides);
			menusform.UpdateSpringGuidesMenu();

			BaseVisualMode visualmode = General.Editing.Mode as BaseVisualMode;
			if(visualmode != null) visualmode.OnSpringGuidesVisibilityChanged();
			ThingsMode thingsmode = General.Editing.Mode as ThingsMode;
			if(thingsmode != null) thingsmode.OnSpringGuidesVisibilityChanged();

			General.Interface.DisplayStatus(StatusType.Info,
				"Spring guides are " + (showspringguides ? "SHOWN" : "HIDDEN") + ".");
			General.Interface.RedrawDisplay();
		}

		[BeginAction("resetspringscale")]
		private void ResetSpringScale()
		{
			if(General.Map == null) return;
			BaseVisualMode visualmode = General.Editing.Mode as BaseVisualMode;
			if(visualmode != null)
			{
				visualmode.ResetSpringScales();
				return;
			}
			if(!(General.Editing.Mode is BaseClassicMode)) return;

			List<Thing> springs = new List<Thing>();
			foreach(Thing thing in General.Map.Map.GetSelectedThings(true))
				if(SRB2SpringTrajectory.IsSpring(thing)) springs.Add(thing);
			ThingsMode thingsmode = General.Editing.Mode as ThingsMode;
			if(springs.Count == 0 && thingsmode != null)
			{
				Thing spring = thingsmode.GetSpringScaleTarget();
				if(SRB2SpringTrajectory.IsSpring(spring)) springs.Add(spring);
			}
			if(springs.Count == 0)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Select or highlight a spring to reset its scale.");
				return;
			}
			springs.RemoveAll(spring => !SRB2SpringTrajectory.CanResetObjectScale(spring));
			if(springs.Count == 0)
			{
				General.Interface.DisplayStatus(StatusType.Info, "Spring scale is already at its default (100%).");
				return;
			}

			General.Map.UndoRedo.CreateUndo("Reset spring scale");
			foreach(Thing spring in springs) SRB2SpringTrajectory.ResetObjectScale(spring);
			General.Map.IsChanged = true;
			General.Map.ThingsFilter.Update();
			if(thingsmode != null) thingsmode.RefreshSpringScales(springs);
			springpreview2d.Dispose();
			General.Interface.RefreshInfo();
			General.Interface.DisplayStatus(StatusType.Action, "Reset " + springs.Count
				+ (springs.Count == 1 ? " spring" : " springs") + " to default scale (100%).");
			General.Interface.RedrawDisplay();
		}

		private void ResetCopyProperties()
		{
			copiedvertexprops = null;
			copiedthingprops = null;
			copiedlinedefprops = null;
			copiedsidedefprops = null;
			copiedsectorprops = null;
		}

		#endregion

		#region ================== Events

		public override void OnSectorFloorSurfaceUpdate(Sector s, ref FlatVertex[] vertices)
		{
			ImageData img = General.Map.Data.GetFlatImage(s.LongFloorTexture);
			if((img != null) && img.IsImageLoaded)
			{
				if(General.Map.UDMF) 
				{
					Vector2D offset = new Vector2D(s.Fields.GetValue("xpanningfloor", 0.0),
												   s.Fields.GetValue("ypanningfloor", 0.0));
					Vector2D scale = new Vector2D(s.Fields.GetValue("xscalefloor", 1.0),
												  s.Fields.GetValue("yscalefloor", 1.0));
					double rotate = s.Fields.GetValue("rotationfloor", 0.0);
					int color, light;
					bool absolute;

					if (General.Map.Config.ScaledFlatOffsets)
						offset /= scale;

					if(General.Map.Data.GlowingFlats.ContainsKey(s.LongFloorTexture) 
						&& General.Map.Data.GlowingFlats[s.LongFloorTexture].Fullbright)
					{
						color = -1;
						light = 255;
						absolute = true;
					}
					else
					{
                        color = PixelColor.Modulate(PixelColor.FromInt(s.Fields.GetValue("lightcolor", -1)), PixelColor.FromInt(s.Fields.GetValue("color_floor", -1))).ToInt();
						light = s.Fields.GetValue("lightfloor", 0);
						absolute = s.Fields.GetValue("lightfloorabsolute", false);
					}

					SetupSurfaceVertices(vertices, s, img, offset, scale, rotate, color, light, absolute);
				} 
				else 
				{
					float sw = 1.0f / img.ScaledWidth;
					float sh = 1.0f / img.ScaledHeight;

					for(int i = 0; i < vertices.Length; i++) 
					{
						vertices[i].u = vertices[i].u * sw;
						vertices[i].v = -vertices[i].v * sh;
					}
				}
			}
            else
            {
                for (int i = 0; i < vertices.Length; i++)
                {
                    vertices[i].u = vertices[i].u / 64;
                    vertices[i].v = -vertices[i].v / 64;
                }
            }
		}

		public override void OnSectorCeilingSurfaceUpdate(Sector s, ref FlatVertex[] vertices)
		{
			ImageData img = General.Map.Data.GetFlatImage(s.LongCeilTexture);
			if((img != null) && img.IsImageLoaded)
			{
				if(General.Map.UDMF) 
				{
					Vector2D offset = new Vector2D(s.Fields.GetValue("xpanningceiling", 0.0),
												   s.Fields.GetValue("ypanningceiling", 0.0));
					Vector2D scale = new Vector2D(s.Fields.GetValue("xscaleceiling", 1.0),
												  s.Fields.GetValue("yscaleceiling", 1.0));
					double rotate = s.Fields.GetValue("rotationceiling", 0.0);
					int color, light;
					bool absolute;

					if (General.Map.Config.ScaledFlatOffsets)
						offset /= scale;

					if (General.Map.Data.GlowingFlats.ContainsKey(s.LongCeilTexture)
						&& General.Map.Data.GlowingFlats[s.LongCeilTexture].Fullbright)
					{
						color = -1;
						light = 255;
						absolute = true;
					} 
					else 
					{
                        color = PixelColor.Modulate(PixelColor.FromInt(s.Fields.GetValue("lightcolor", -1)), PixelColor.FromInt(s.Fields.GetValue("color_ceiling", -1))).ToInt();
                        light = s.Fields.GetValue("lightceiling", 0);
						absolute = s.Fields.GetValue("lightceilingabsolute", false);
					}

					SetupSurfaceVertices(vertices, s, img, offset, scale, rotate, color, light, absolute);
				} 
				else 
				{
					float sw = 1.0f / img.ScaledWidth;
					float sh = 1.0f / img.ScaledHeight;

					for(int i = 0; i < vertices.Length; i++) 
					{
						vertices[i].u = vertices[i].u * sw;
						vertices[i].v = -vertices[i].v * sh;
					}
				}
			}
            else
            {
                for (int i = 0; i < vertices.Length; i++)
                {
                    vertices[i].u = vertices[i].u / 64;
                    vertices[i].v = -vertices[i].v / 64;
                }
            }
        }

		public override bool OnModeChange(EditMode oldmode, EditMode newmode)
		{
			menusform.ShowEditingModeMenu(newmode);
			
			return base.OnModeChange(oldmode, newmode);
		}

		public override void OnShowPreferences(PreferencesController controller)
		{
			base.OnShowPreferences(controller);

			preferencesform = new PreferencesForm();
			preferencesform.Setup(controller);
		}

		public override void OnClosePreferences(PreferencesController controller)
		{
			base.OnClosePreferences(controller);

			LoadSettings();
			
			preferencesform.Dispose();
			preferencesform = null;
		}
		
		public override void OnMapNewEnd()
		{
			base.OnMapNewEnd();
			undoredopanel.SetBeginDescription("New Map");
			undoredopanel.UpdateList();

			General.Interface.AddDocker(drawingOverridesDocker);
			drawingOverridesPanel.Setup();
			MakeDoor = new MakeDoorSettings(General.Map.Config.MakeDoorDoor, General.Map.Config.MakeDoorTrack, General.Map.Config.MakeDoorCeiling, MakeDoor.ResetOffsets, MakeDoor.ApplyActionSpecials, MakeDoor.ApplyTag);
			ResetCopyProperties();
		}
		
		public override void OnMapOpenEnd()
		{
			base.OnMapOpenEnd();
			undoredopanel.SetBeginDescription("Opened Map");
			undoredopanel.UpdateList();

			General.Interface.AddDocker(drawingOverridesDocker);
			drawingOverridesPanel.Setup();
			General.Map.Renderer2D.UpdateExtraFloorFlag();
			MakeDoor = new MakeDoorSettings(General.Map.Config.MakeDoorDoor, General.Map.Config.MakeDoorTrack, General.Map.Config.MakeDoorCeiling, MakeDoor.ResetOffsets, MakeDoor.ApplyActionSpecials, MakeDoor.ApplyTag);
			ResetCopyProperties();
		}

		public override int OnBatchMapCheck(System.Action<string, string> reportIssue, System.Action<string, string> reportFailure)
		{
			var checkers = new List<ErrorChecker>();
			foreach(var option in ErrorChecker.Options)
			{
				if(!ErrorChecker.IsEnabled(option.Key)) continue;
				try
				{
					var checker = (ErrorChecker)Activator.CreateInstance(option.Key);
					if(!checker.SkipCheck) checkers.Add(checker);
				}
				catch(Exception ex) { reportFailure(option.Value.DisplayName, ex.GetBaseException().Message); }
			}

			if(checkers.Count == 0) return 0;
			checkers.Sort();
			BlockMap<BlockEntry> blockmap = ErrorChecker.CreateBlockMap(General.Map.Map);
			var issues = new List<(string Title, string Detail)>[checkers.Count];
			var failures = new string[checkers.Count];
			try
			{
				Parallel.For(0, checkers.Count, new ParallelOptions { MaxDegreeOfParallelism = ErrorChecker.MaxConcurrentChecks }, index =>
				{
					var found = new List<(string Title, string Detail)>();
					issues[index] = found;
					try
					{
						checkers[index].RunForBatch(blockmap, result =>
						{
							if(!result.IsHidden) found.Add((result.ToString(), result.Description));
						});
					}
					catch(Exception ex) { failures[index] = ex.GetBaseException().Message; }
				});
			}
			finally { blockmap.Dispose(); }
			for(int i = 0; i < checkers.Count; i++)
			{
				foreach(var issue in issues[i]) reportIssue(issue.Title, issue.Detail);
				if(failures[i] != null) reportFailure(checkers[i].GetType().Name, failures[i]);
			}
			return checkers.Count;
		}

		public override bool OnShowBatchMapCheckOptions(IWin32Window owner)
		{
			using(var options = new MapAnalysisOptionsForm())
			{
				if(options.ShowDialog(owner) == DialogResult.OK)
				{
					options.SaveChecks();
					errorcheckform?.ReloadCheckOptions();
				}
			}
			return true;
		}

		public override void OnMapCloseBegin()
		{
			springpreview2d.Dispose();
			drawingOverridesPanel.Terminate();
			General.Interface.RemoveDocker(drawingOverridesDocker);
		}

		public override void OnPresentDisplayBegin()
		{
			if(General.Editing.Mode is BaseClassicMode && !(General.Editing.Mode is ThingsMode))
				springpreview2d.Render();
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		public override void OnMapCloseEnd()
		{
			base.OnMapCloseEnd();
			undoredopanel.UpdateList();
			errorcheckform = null;

			SaveUISettings();
		}

		public override void OnMapReconfigure()
		{
			errorcheckform = null;
		}
		
		public override void OnRedoEnd()
		{
			base.OnRedoEnd();
			undoredopanel.UpdateList();
		}
		
		public override void OnUndoEnd()
		{
			base.OnUndoEnd();
			undoredopanel.UpdateList();
		}
		
		public override void OnUndoCreated()
		{
			base.OnUndoCreated();
			undoredopanel.UpdateList();
		}
		
		public override void OnUndoWithdrawn()
		{
			base.OnUndoWithdrawn();
			undoredopanel.UpdateList();
		}
		
		#endregion
		
		#region ================== Tools

		private static void SetupSurfaceVertices(FlatVertex[] vertices, Sector s, ImageData img, Vector2D offset,
										  Vector2D scale, double rotate, int color, int light, bool absolute) 
		{
			rotate = Angle2D.DegToRad(rotate);
			Vector2D texscale = new Vector2D(1.0f / img.ScaledWidth, 1.0f / img.ScaledHeight);
			if(!absolute) light = s.Brightness + light;
			PixelColor lightcolor = PixelColor.FromInt(color);
			PixelColor brightness = PixelColor.FromInt(General.Map.Renderer2D.CalculateBrightness(light));
			PixelColor finalcolor = PixelColor.Modulate(lightcolor, brightness);
            color = finalcolor.WithAlpha(255).ToInt();

			for(int i = 0; i < vertices.Length; i++) 
			{
				Vector2D pos = new Vector2D(vertices[i].x, vertices[i].y);
				pos = pos.GetRotated(rotate);
				pos.y = -pos.y;
				pos = (pos + offset) * scale * texscale;
				vertices[i].u = (float)pos.x;
				vertices[i].v = (float)pos.y;
				vertices[i].c = color;
			}
		}
		
		public Type[] FindClasses(Type t)
		{
			List<Type> found = new List<Type>();

			Type[] types = Assembly.GetExecutingAssembly().GetTypes();
			foreach(Type it in types)
			{
				if(t.IsAssignableFrom(it)) found.Add(it);
			}

			return found.ToArray();
		}

		#endregion

		#region ================== Actions (mxd)

		[BeginAction("exporttoidstudio")]
		private void ExportToidStudio()
		{
			idStudioExporterForm form = new idStudioExporterForm();
			if(form.ShowDialog() == DialogResult.OK)
			{
				idStudioExporter exporter = new idStudioExporter();
				exporter.Export(form);
				MessageBox.Show("Map exported successfully", "idStudio Exporter", MessageBoxButtons.OK, MessageBoxIcon.Information,
					MessageBoxDefaultButton.Button1);
			}
		}

		[BeginAction("exporttoobj")]
		private void ExportToObj() 
		{
			General.Map.Map.ConvertSelection(SelectionType.Sectors);
			
			ICollection<Sector> sectors = General.Map.Map.SelectedSectorsCount == 0 ? General.Map.Map.Sectors : General.Map.Map.GetSelectedSectors(true);
			if(sectors.Count == 0) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "OBJ export failed. Map has no sectors!");
				return;
			}

			WavefrontSettingsForm form = new WavefrontSettingsForm(General.Map.Map.SelectedSectorsCount == 0 ? -1 : sectors.Count);
			if(form.ShowDialog() == DialogResult.OK) 
			{
				WavefrontExportSettings data = new WavefrontExportSettings(form);
				WavefrontExporter e = new WavefrontExporter();
				e.Export(sectors, data);
			}
		}

		[BeginAction("exporttoimage")]
		private void ExportToImage()
		{
			ICollection<Sector> sectors = General.Map.Map.SelectedSectorsCount == 0 ? General.Map.Map.Sectors : General.Map.Map.GetSelectedSectors(true);
			if (sectors.Count == 0)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Image export failed. Map has no sectors!");
				return;
			}

			ImageExportSettingsForm form = new ImageExportSettingsForm();
			form.ShowDialog();
		}

		#endregion
	}
}
