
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
using System.Windows.Forms;
using CodeImp.DoomBuilder.Actions;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.VisualModes;
using CodeImp.DoomBuilder.Windows;

#endregion

namespace CodeImp.DoomBuilder.Editing
{
	/// <summary>
	/// Provides specialized functionality for a classic (2D) Doom Builder editing mode.
	/// </summary>
	public abstract class ClassicMode : EditMode
	{
		#region ================== Constants

		private const float SCALE_MAX = 120f;
		private const float SCALE_MIN = 0.005f;
		private const float SELECTION_BORDER_SIZE = 2f;
		private const int SELECTION_ALPHA = 200;
		private const float CENTER_VIEW_PADDING = 0.06f;
		private const float AUTOPAN_BORDER_SIZE = 100.0f;

		#endregion

		#region ================== Variables

		protected bool cancelled;

		protected IRenderer2D renderer;
		private Renderer2D renderer2d;
		
		protected Vector2D mousepos;
		protected Vector2D mouselastpos;
		protected Vector2D mousemappos;
		protected Vector2D mousedownpos;
		protected Vector2D mousedownmappos;
		protected MouseButtons mousebuttons;
		protected bool mouseinside;
		protected MouseButtons mousedragging = MouseButtons.None;
		
		protected bool selecting;
		protected bool selectpressed;
		protected bool editpressed;
		protected Vector2D selectstart;
		protected RectangleF selectionrect;
		protected MarqueSelectionMode marqueSelectionMode;

		protected bool panning;
		private bool autopanenabled;

		private Thing playerStart;
		private Vector3D playerStartPosition;
		private bool playerStartIsTempThing;
		private bool mapWasChangedBeforeTest;
		
		#endregion

		#region ================== Properties
		
		public virtual bool AlwaysShowVertices { get { return false;  } }
		
		public Vector2D MousePos { get { return mousepos; } }
		public Vector2D MouseLastPos { get { return mouselastpos; } }
		public Vector2D MouseMapPos { get { return mousemappos; } }
		public Vector2D MouseDownPos { get { return mousedownpos; } }
		public Vector2D MouseDownMapPos { get { return mousedownmappos; } }
		public MouseButtons MouseButtons { get { return mousebuttons; } }
		public bool IsMouseInside { get { return mouseinside; } }
		public MouseButtons MouseDragging { get { return mousedragging; } }
		protected bool EditReleaseInterrupted { get; private set; }

		public bool Cancelled { get { return cancelled; } }

		public bool IsSelecting { get { return selecting; } }
		public Vector2D SelectionStart { get { return selectstart; } }
		public RectangleF SelectionRect { get { return selectionrect; } }
		
		public bool IsPanning { get { return panning; } }

		public IRenderer2D Renderer { get { return renderer; } }

		#endregion

		#region ================== Constructor / Disposer

		/// <summary>
		/// Provides specialized functionality for a classic (2D) Doom Builder editing mode.
		/// </summary>
		protected ClassicMode()
		{
			this.renderer = General.Map.Renderer2D;
			this.renderer2d = (Renderer2D)General.Map.Renderer2D;

			ClassicMode oldmode = General.Editing.Mode as ClassicMode;
			if(oldmode != null)
			{
				mousepos = oldmode.mousepos;
				mousemappos = oldmode.mousemappos;
				mousedownpos = oldmode.mousedownpos;
				mousedownmappos = oldmode.mousedownmappos;
				mousebuttons = oldmode.mousebuttons;
				mouseinside = oldmode.mouseinside;
				mousedragging = oldmode.mousedragging;
			}
		}

		public override void Dispose()
		{
			if(!isdisposed)
			{

				base.Dispose();
			}
		}

		#endregion

		#region ================== Scroll / Zoom

		[BeginAction("scrollnorth", BaseAction = true)]
		public virtual void ScrollNorth()
		{
			ScrollBy(0f, 100f / renderer2d.Scale);
		}

		[BeginAction("scrollsouth", BaseAction = true)]
		public virtual void ScrollSouth()
		{
			ScrollBy(0f, -100f / renderer2d.Scale);
		}

		[BeginAction("scrollwest", BaseAction = true)]
		public virtual void ScrollWest()
		{
			ScrollBy(-100f / renderer2d.Scale, 0f);
		}

		[BeginAction("scrolleast", BaseAction = true)]
		public virtual void ScrollEast()
		{
			ScrollBy(100f / renderer2d.Scale, 0f);
		}

		[BeginAction("zoomin", BaseAction = true)]
		public virtual void ZoomIn()
		{
			float z = 1.0f + General.Settings.ZoomFactor * 0.1f;

			ZoomBy(z);
		}

		[BeginAction("zoomout", BaseAction = true)]
		public virtual void ZoomOut()
		{
			float z = 1.0f + General.Settings.ZoomFactor * 0.1f;

			ZoomBy(1.0f / z);
		}

		private void ScrollBy(double deltax, double deltay)
		{
			Vector2D offset = ClampViewOffset(renderer2d.OffsetX + deltax, renderer2d.OffsetY + deltay);

			renderer2d.PositionView((float)offset.x, (float)offset.y);
			this.OnViewChanged();
			
			General.MainWindow.RedrawDisplay();

			mousemappos = renderer2d.DisplayToMap(mousepos);
			General.MainWindow.UpdateCoordinates(mousemappos, true);
		}


		private void ZoomBy(float deltaz)
		{
			Vector2D zoompos;

			float newscale = renderer2d.Scale * deltaz;

			if(newscale > SCALE_MAX) newscale = SCALE_MAX;
			if(newscale < SCALE_MIN) newscale = SCALE_MIN;
			
			Vector2D clientsize = new Vector2D(General.Map.Graphics.RenderTarget.ClientSize.Width,
			                                   General.Map.Graphics.RenderTarget.ClientSize.Height);
			
			if(mouseinside)
			{
				zoompos = (mousepos / clientsize) - new Vector2D(0.5f, 0.5f);
			}
			else
			{
				zoompos = new Vector2D(0f, 0f);
			}

			Vector2D diff = ((clientsize / newscale) - (clientsize / renderer2d.Scale)) * zoompos;
			Vector2D offset = ClampViewOffset(renderer2d.OffsetX - diff.x, renderer2d.OffsetY + diff.y);

			renderer2d.PositionView((float)offset.x, (float)offset.y);
			renderer2d.ScaleView(newscale);
			this.OnViewChanged();

			MatchGridSizeToDisplayScale();

			General.MainWindow.RedrawDisplay();
			
			if(mouseinside) OnMouseMove(new MouseEventArgs(mousebuttons, 0, (int)mousepos.x, (int)mousepos.y, 0));
		}

		private static Vector2D ClampViewOffset(double x, double y)
		{
			Vector2D diff = new Vector2D(x, y);
			Vector2D safediff = new Vector2D(General.Clamp(diff.x, General.Map.Config.LeftBoundary, General.Map.Config.RightBoundary),
											 General.Clamp(diff.y, General.Map.Config.BottomBoundary, General.Map.Config.TopBoundary));
			return diff - (diff - safediff);
		}

		internal void MatchGridSizeToDisplayScale()
		{
			if(!General.Settings.DynamicGridSize) return;

			Vector2D clientsize = new Vector2D(General.Map.Graphics.RenderTarget.ClientSize.Width,
											   General.Map.Graphics.RenderTarget.ClientSize.Height);

			Vector2D clientscale = clientsize / renderer2d.Scale;

			int targetsize = Math.Max(1, (int)Math.Ceiling(Math.Min(clientscale.x, clientscale.y) / 32.0));

			targetsize--;
			targetsize |= targetsize >> 1;
			targetsize |= targetsize >> 2;
			targetsize |= targetsize >> 4;
			targetsize |= targetsize >> 8;
			targetsize |= targetsize >> 16;
			targetsize++;

			General.Map.Grid.SetGridSize(targetsize);
		}

		public void SetZoom(float newscale)
		{
			renderer2d.ScaleView(newscale);
			this.OnViewChanged();

			MatchGridSizeToDisplayScale();

			General.MainWindow.RedrawDisplay();

			if(mouseinside) OnMouseMove(new MouseEventArgs(mousebuttons, 0, (int)mousepos.x, (int)mousepos.y, 0));
		}
		
		[BeginAction("centerinscreen", BaseAction = true)]
		public void CenterInScreen()
		{
			double left = double.MaxValue;
			double top = double.MaxValue;
			double right = double.MinValue;
			double bottom = double.MinValue;
			bool anything = false;
			
			foreach(Vertex v in General.Map.Map.Vertices)
			{
				if(v.Linedefs.Count > 0)
				{
					if(v.Position.x < left) left = v.Position.x;
					if(v.Position.x > right) right = v.Position.x;
					if(v.Position.y < top) top = v.Position.y;
					if(v.Position.y > bottom) bottom = v.Position.y;
					anything = true;
				}
			}

			if(!anything)
			{
				foreach(Thing t in General.Map.Map.Things)
				{
					if(t.Position.x < left) left = t.Position.x;
					if(t.Position.x > right) right = t.Position.x;
					if(t.Position.y < top) top = t.Position.y;
					if(t.Position.y > bottom) bottom = t.Position.y;
					anything = true;
				}
			}
			
			if(anything)
			{
				RectangleF area = new RectangleF((float)left, (float)top, (float)(right - left), (float)(bottom - top));
				CenterOnArea(area, CENTER_VIEW_PADDING);
			}
			else
			{
				SetDefaultZoom();
			}
		}
		
		public void CenterOnArea(RectangleF area, float padding)
		{
			area.Inflate(area.Width * padding, area.Height * padding);
			
			float scalew = General.Map.Graphics.RenderTarget.ClientSize.Width / area.Width;
			float scaleh = General.Map.Graphics.RenderTarget.ClientSize.Height / area.Height;
			float scale = scalew < scaleh ? scalew : scaleh;
			
			CenterOnCoordinates(new Vector2D(area.Left + area.Width * 0.5f, area.Top + area.Height * 0.5f), scale);
		}

		public void CenterOnCoordinates(Vector2D offset, float scale)
		{
			renderer2d.ScaleView(scale);
			renderer2d.PositionView((float)offset.x, (float)offset.y);
			this.OnViewChanged();

			MatchGridSizeToDisplayScale();
			
			General.MainWindow.RedrawDisplay();
			
			if(mouseinside) OnMouseMove(new MouseEventArgs(mousebuttons, 0, (int)mousepos.x, (int)mousepos.y, 0));
		}
		
		public void SetDefaultZoom()
		{
			renderer2d.ScaleView(0.5f);
			renderer2d.PositionView(0.0f, 0.0f);
			this.OnViewChanged();

			MatchGridSizeToDisplayScale();
			
			General.MainWindow.RedrawDisplay();

			if(mouseinside) OnMouseMove(new MouseEventArgs(mousebuttons, 0, (int)mousepos.x, (int)mousepos.y, 0));
		}
		
		/// <summary>
		/// This is called when the view changes (scroll/zoom), before the display is redrawn.
		/// </summary>
		protected virtual void OnViewChanged()
		{
		}
		
		protected void EnableAutoPanning()
		{
			if(General.Settings.AutoScrollSpeed > 0)
			{
				if(!autopanenabled)
				{
					autopanenabled = true;
					General.MainWindow.EnableProcessing();
				}
			}
		}

		protected void DisableAutoPanning()
		{
			if(autopanenabled)
			{
				autopanenabled = false;
				General.MainWindow.DisableProcessing();
			}
		}
		
		#endregion

		#region ================== Processing

		public override void OnProcess(long deltatime)
		{
			base.OnProcess(deltatime);

			if(autopanenabled)
			{
				Vector2D panamount = new Vector2D();
				
				if(mousepos.x < AUTOPAN_BORDER_SIZE)
					panamount.x = -AUTOPAN_BORDER_SIZE + mousepos.x;
				else if(mousepos.x > (General.MainWindow.Display.ClientSize.Width - AUTOPAN_BORDER_SIZE))
					panamount.x = mousepos.x - (General.MainWindow.Display.ClientSize.Width - AUTOPAN_BORDER_SIZE);

				if(mousepos.y < AUTOPAN_BORDER_SIZE)
					panamount.y = AUTOPAN_BORDER_SIZE - mousepos.y;
				else if(mousepos.y > (General.MainWindow.Display.ClientSize.Height - AUTOPAN_BORDER_SIZE))
					panamount.y = -(mousepos.y - (General.MainWindow.Display.ClientSize.Height - AUTOPAN_BORDER_SIZE));

				if(panamount.GetManhattanLength() > 0.0f)
				{
					Vector2D pansign = panamount.GetSign();
					panamount = (panamount * panamount) * pansign * 0.0001f * General.Settings.AutoScrollSpeed / renderer.Scale;
					
					panamount.x *= deltatime;
					panamount.y *= deltatime;

					ScrollBy(panamount.x, panamount.y);
				}
			}
		}

		#endregion

		#region ================== Input

		public override void OnMouseLeave(EventArgs e)
		{
			mouseinside = false;
			Vector2D outside = new Vector2D(double.NaN, double.NaN);
			if(mousedragging == MouseButtons.None)
			{
				mousepos = outside;
				mousemappos = outside;
				mousebuttons = MouseButtons.None;
			}
			General.MainWindow.UpdateCoordinates(outside, true);
			
			base.OnMouseLeave(e);
		}

		public override void OnMouseMove(MouseEventArgs e)
		{
			mouseinside = true;
			mouselastpos = mousepos;
			mousepos = new Vector2D(e.X, e.Y);
			mousemappos = renderer2d.DisplayToMap(mousepos);
			mousebuttons = e.Button;
			
			General.MainWindow.UpdateCoordinates(mousemappos, true);
			
			if(e.Button != MouseButtons.None)
			{
				if(mousedragging == MouseButtons.None)
				{
					if(IsPastDragThreshold(mousepos.x, mousepos.y))
					{
						mousedragging = e.Button;
						OnDragStart(e);
					}
				}
			}
			
			if(selecting) OnUpdateMultiSelection();

			if(panning) OnUpdateViewPanning();
			
			base.OnMouseMove(e);
		}

		internal void PrepareMouseDown(MouseEventArgs e)
		{
			mouseinside = true;
			mouselastpos = mousepos;
			mousepos = new Vector2D(e.X, e.Y);
			mousemappos = renderer2d.DisplayToMap(mousepos);
			mousebuttons |= e.Button;
			mousedownpos = mousepos;
			mousedownmappos = mousemappos;
			General.MainWindow.UpdateCoordinates(mousemappos, true);

			mousedragging &= ~e.Button;
		}

		internal void UpdateEditReleasePosition(MouseEventArgs e)
		{
			if(mousepos.x == e.X && mousepos.y == e.Y) return;

			if((mousedragging & e.Button) != 0 || IsPastDragThreshold(e.X, e.Y))
				OnMouseMove(new MouseEventArgs(e.Button, 0, e.X, e.Y, 0));
		}

		internal void CancelMouseEdit(MouseButtons button)
		{
			EditReleaseInterrupted = true;
			editpressed = false;
			mousebuttons &= ~button;
			mousedragging &= ~button;
		}

		private bool IsPastDragThreshold(double x, double y)
		{
			return Math.Abs(mousedownpos.x - x) > DRAG_START_MOVE_PIXELS
				|| Math.Abs(mousedownpos.y - y) > DRAG_START_MOVE_PIXELS;
		}

		public override void OnMouseUp(MouseEventArgs e)
		{
			mousebuttons &= ~e.Button;
			if((mousedragging & e.Button) != 0)
			{
				mousedragging &= ~e.Button;
				if(mousedragging == MouseButtons.None) OnDragStop(e);
			}
			
			base.OnMouseUp(e);
		}

		public override void OnKeyDown(KeyEventArgs e)
		{
			if(selecting && (e.Control || e.Shift) && marqueSelectionMode != GetMultiSelectionMode())
				OnUpdateMultiSelection();

			base.OnKeyDown(e);
		}

		public override void OnKeyUp(KeyEventArgs e)
		{
			if(selecting && (!e.Control || !e.Shift) && marqueSelectionMode != GetMultiSelectionMode())
				OnUpdateMultiSelection();

			base.OnKeyUp(e);
		}

		/// <summary>
		/// Automatically called when dragging operation starts.
		/// </summary>
		protected virtual void OnDragStart(MouseEventArgs e)
		{
		}

		/// <summary>
		/// Automatically called when dragging operation stops.
		/// </summary>
		protected virtual void OnDragStop(MouseEventArgs e)
		{
		}
		
		#endregion

		#region ================== Display

		public override void OnPresentDisplay()
		{
			renderer2d.Present();
		}

		internal static void SetViewMode(ViewMode mode)
		{
			General.Map.CRenderer2D.SetViewMode(mode);
			General.MainWindow.UpdateInterface();
			General.MainWindow.RedrawDisplay();
		}
		
		#endregion

		#region ================== Methods

		/// <summary>
		/// Automatically called by the core when this editing mode is engaged.
		/// </summary>
		public override void OnEngage()
		{
			if(renderer.StartOverlay(true))
			{
				if(General.Settings.GZSynchCameras && !General.Interface.CtrlState 
					&& General.Editing.PreviousMode != null && General.Editing.PreviousMode.IsSubclassOf(typeof(VisualMode)))
				{
					Vector2D campos = ClampViewOffset(General.Map.VisualCamera.Position.x, General.Map.VisualCamera.Position.y);
					renderer2d.PositionView((float)campos.x, (float)campos.y);
				}

				renderer.Finish();
			}
			
			renderer.DrawMapCenter = true;

			base.OnEngage();
		}

		/// <summary>
		/// Called when the user requests to cancel this editing mode.
		/// </summary>
		public override void OnCancel()
		{
			cancelled = true;
			base.OnCancel();
		}

		public override bool OnMapTestBegin(bool testFromCurrentPosition) 
		{
			if(testFromCurrentPosition) 
			{
				bool oldignorepropchanges = General.Map.UndoRedo.IgnorePropChanges;

				if (!mouseinside)
				{
					General.MainWindow.DisplayStatus(StatusType.Warning, "Can't test from current position: mouse is outside editing window!");
					return false;
				}

				Sector s = General.Map.Map.GetSectorByCoordinates(mousemappos);

				if (s == null)
				{
					General.MainWindow.DisplayStatus(StatusType.Warning, "Can't test from current position: mouse cursor must be inside a sector!");
					return false;
				}

				int playerheight = General.Map.Config.ReadSetting("thingtypes.players.height", 56);
				if (s.CeilHeight - s.FloorHeight < playerheight)
				{
					General.MainWindow.DisplayStatus(StatusType.Warning, "Can't test from current position: sector is too low!");
					return false;
				}

				mapWasChangedBeforeTest = General.Map.IsChanged;

				Thing start = null;
				
				foreach(Thing t in General.Map.Map.Things) 
				{
					if(t.Type == 1) 
					{
						if ((General.Map.HEXEN || General.Map.UDMF) && t.Args[0] != 0)
							continue;

						if(start == null) 
						{
							start = t;
						} 
						else if(t.Index > start.Index) 
						{
							start = t;
						}
					}
				}

				if(start == null)
				{
					playerStartIsTempThing = true;

					start = General.Map.Map.CreateTempThing();

					if (start != null)
					{
						General.Map.UndoRedo.IgnorePropChanges = true;
						General.Settings.ApplyCleanThingSettings(start, 1);
					}
					else
					{
						General.MainWindow.DisplayStatus(StatusType.Warning, "Can't test from current position: couldn't create player start!");
						return false;
					}
				}
				else
				{
					playerStartIsTempThing = false;
				}
				
				playerStart = start;
				playerStartPosition = start.Position;

				start.Move(new Vector3D(mousemappos.x, mousemappos.y, 0));

				General.Map.UndoRedo.IgnorePropChanges = oldignorepropchanges;
			}

			return true;
		}

		public override void OnMapTestEnd(bool testFromCurrentPosition) 
		{
			if(testFromCurrentPosition) 
			{
				if (playerStartIsTempThing)
				{
					General.Map.Map.RemoveThing(playerStart.Index);
				}
				else
				{
					playerStart.Move(playerStartPosition);
				}

				playerStart = null;

				if (!mapWasChangedBeforeTest)
				{
					General.Map.ForceMapIsChangedFalse();
				}
			}
		}

		/// <summary>
		/// This is called automatically when the Edit button is pressed.
		/// (in Doom Builder 1, this was always the right mousebutton)
		/// </summary>
		[BeginAction("classicedit", BaseAction = true)]
		protected virtual void OnEditBegin()
		{
			EditReleaseInterrupted = false;
			editpressed = true;
		}

		/// <summary>
		/// This is called automatically when the Edit button is released.
		/// (in Doom Builder 1, this was always the right mousebutton)
		/// </summary>
		[EndAction("classicedit", BaseAction = true)]
		protected virtual void OnEditEnd()
		{
			EditReleaseInterrupted = false;
			editpressed = false;
		}

		/// <summary>
		/// This is called automatically when the Select button is pressed.
		/// (in Doom Builder 1, this was always the left mousebutton)
		/// </summary>
		[BeginAction("classicselect", BaseAction = true)]
		protected virtual void OnSelectBegin()
		{
			selectpressed = true;
		}

		/// <summary>
		/// This is called automatically when the Select button is released.
		/// (in Doom Builder 1, this was always the left mousebutton)
		/// </summary>
		[EndAction("classicselect", BaseAction = true)]
		protected virtual void OnSelectEnd()
		{
			selectpressed = false;
			if(selecting) OnEndMultiSelection();
		}

		/// <summary>
		/// This is called automatically when a rectangular multi-selection ends.
		/// </summary>
		protected virtual void OnEndMultiSelection()
		{
			selecting = false;
			General.Hints.ShowHints(this.GetType(), HintsManager.GENERAL);
		}

		/// <summary>
		/// Call this to initiate a rectangular multi-selection.
		/// </summary>
		protected virtual void StartMultiSelection()
		{
			selecting = true;
			selectstart = mousedownmappos;
			selectionrect = new RectangleF((float)selectstart.x, (float)selectstart.y, 0, 0);

			General.Hints.ShowHints(this.GetType(), HintsManager.MULTISELECTION);
		}

		/// <summary>
		/// This is called automatically when a multi-selection is updated.
		/// </summary>
		protected virtual void OnUpdateMultiSelection()
		{
			marqueSelectionMode = GetMultiSelectionMode();
			
			selectionrect.X = (float)selectstart.x;
			selectionrect.Y = (float)selectstart.y;
			selectionrect.Width = (float)(mousemappos.x - selectstart.x);
			selectionrect.Height = (float)(mousemappos.y - selectstart.y);
			
			if(selectionrect.Width < 0f)
			{
				selectionrect.Width = -selectionrect.Width;
				selectionrect.X -= selectionrect.Width;
			}
			
			if(selectionrect.Height < 0f)
			{
				selectionrect.Height = -selectionrect.Height;
				selectionrect.Y -= selectionrect.Height;
			}
		}

		protected virtual MarqueSelectionMode GetMultiSelectionMode()
		{
			return MarqueSelectionMode.SELECT;
		}

		/// <summary>
		/// Call this to draw the selection on the overlay layer.
		/// Must call renderer.StartOverlay first!
		/// </summary>
		protected virtual void RenderMultiSelection()
		{
			PixelColor marqueColor;

			switch(marqueSelectionMode) 
			{
				case MarqueSelectionMode.SELECT:
					marqueColor = General.Colors.Selection.WithAlpha(SELECTION_ALPHA);
					break;

				case MarqueSelectionMode.ADD:
					marqueColor = General.Colors.Highlight.WithAlpha(SELECTION_ALPHA);
					break;

				case MarqueSelectionMode.SUBTRACT:
					marqueColor = General.Colors.Selection.WithAlpha(SELECTION_ALPHA).InverseKeepAlpha();
					break;

				default:
					marqueColor = General.Colors.Highlight.WithAlpha(SELECTION_ALPHA).InverseKeepAlpha();
					break;
			}
						
			renderer.RenderRectangle(selectionrect, SELECTION_BORDER_SIZE, marqueColor, true);
		}

		/// <summary>
		/// This is called automatically when the mouse is moved while panning
		/// </summary>
		protected virtual void OnUpdateViewPanning()
		{
			if(mouseinside && !double.IsNaN(mouselastpos.x) && !double.IsNaN(mouselastpos.y))
			{
				Vector2D lastmappos = renderer2d.DisplayToMap(mouselastpos);
				
				ScrollBy(lastmappos.x - mousemappos.x, lastmappos.y - mousemappos.y);
			}
		}

		/// <summary>
		/// This selects given map element (mxd)
		/// </summary>
		public virtual void SelectMapElement(SelectableElement element) 
		{
			element.Selected = true;
		}
		
		#endregion
		
		#region ================== Actions

		[BeginAction("gridsetup", BaseAction = true)]
		protected void ShowGridSetup()
		{
			GridSetup.ShowGridSetup();
		}
		
		[BeginAction("pan_view", BaseAction = true)]
		protected virtual void BeginViewPan()
		{
			panning = true;
		}

		[EndAction("pan_view", BaseAction = true)]
		protected virtual void EndViewPan()
		{
			panning = false;
		}

		[BeginAction("viewmodenormal", BaseAction = true)]
		protected virtual void ViewModeNormal()
		{
			SetViewMode(ViewMode.Normal);
		}

		[BeginAction("viewmodebrightness", BaseAction = true)]
		protected virtual void ViewModeBrightness()
		{
			SetViewMode(ViewMode.Brightness);
		}

		[BeginAction("viewmodefloors", BaseAction = true)]
		protected virtual void ViewModeFloors()
		{
			SetViewMode(ViewMode.FloorTextures);
		}

		[BeginAction("viewmodeceilings", BaseAction = true)]
		protected virtual void ViewModeCeilings()
		{
			SetViewMode(ViewMode.CeilingTextures);
		}

		[BeginAction("nextviewmode", BaseAction = true)]
		protected virtual void NextViewMode()
		{
			List<ViewMode> vmodes = new List<ViewMode>(Enum.GetValues(typeof(ViewMode)).Cast<ViewMode>());
			int curmode = vmodes.IndexOf(General.Map.Renderer2D.ViewMode);
			curmode = (curmode == vmodes.Count - 1 ? 0 : ++curmode);

			SetViewMode(vmodes[curmode]);
		}

		[BeginAction("previousviewmode", BaseAction = true)]
		protected virtual void PreviousViewMode()
		{
			List<ViewMode> vmodes = new List<ViewMode>(Enum.GetValues(typeof(ViewMode)).Cast<ViewMode>());
			int curmode = vmodes.IndexOf(General.Map.Renderer2D.ViewMode);
			curmode = (curmode == 0 ? vmodes.Count - 1 : --curmode);

			SetViewMode(vmodes[curmode]);
		}

		[BeginAction("centeroncoordinates", BaseAction = true)]
		protected virtual void CenterOnCoordinates() 
		{
			CenterOnCoordinatesForm form = new CenterOnCoordinatesForm();
			if(form.ShowDialog() == DialogResult.OK) 
			{
				renderer2d.PositionView((float)form.Coordinates.x, (float)form.Coordinates.y);
				General.Interface.RedrawDisplay();
			}
		}

		[BeginAction("togglehighlight", BaseAction = true)]
		protected virtual void ToggleHighlight()
		{
			General.Settings.UseHighlight = !General.Settings.UseHighlight;

			string shortmessage = "Highlight is now " + (General.Settings.UseHighlight ? "ON" : "OFF") + ".";
			string message = "Highlight is now " + (General.Settings.UseHighlight ? "ON" : "OFF") + ".";
			string key = Actions.Action.GetShortcutKeyDesc(General.Actions.Current.ShortcutKey);

			if (!string.IsNullOrEmpty(key))
				message += $" Press '{key}' to toggle.";

			General.ToastManager.ShowToast("togglehighlight", ToastType.INFO, "Changed highlight", message, new StatusInfo(StatusType.Action, shortmessage));

			General.Interface.RedrawDisplay();
		}

		#endregion
	}

	public enum MarqueSelectionMode
	{
		SELECT,
		ADD,
		SUBTRACT,
		INTERSECT,
	}
}
