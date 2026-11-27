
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
using System.Linq;
using System.Windows.Forms;
using CodeImp.DoomBuilder.BuilderModes.Interface;
using CodeImp.DoomBuilder.Windows;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.Actions;
using System.Drawing;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	[EditMode(DisplayName = "Vertices Mode",
			  SwitchAction = "verticesmode",
			  ButtonImage = "VerticesMode.png",
			  ButtonOrder = int.MinValue,
			  ButtonGroup = "000_editing",
			  UseByDefault = true,
			  SafeStartMode = true)]

	public class VerticesMode : BaseClassicMode
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		private Vertex highlighted;
		private Vector2D insertpreview = new Vector2D(float.NaN, float.NaN);

		new private bool editpressed;

		ICollection<Vertex> editvertices;

		private bool allowautosave;

		#endregion

		#region ================== Properties

		public override object HighlightedObject { get { return highlighted; } }

		public override bool AlwaysShowVertices { get { return true;  } }

		#endregion

		#region ================== Constructor / Disposer

		#endregion

		#region ================== Methods

		public override void OnHelp()
		{
			General.ShowHelp("e_vertices.html");
		}

		public override void OnCancel()
		{
			base.OnCancel();
			
			General.Editing.ChangeMode(new VerticesMode());
		}

		public override void OnEngage()
		{
			base.OnEngage();
			renderer.SetPresentation(Presentation.Standard);

			if(General.Map.UDMF) 
			{
				General.Interface.BeginToolbarUpdate();
				General.Interface.AddButton(BuilderPlug.Me.MenusForm.CopyProperties);
				General.Interface.AddButton(BuilderPlug.Me.MenusForm.PasteProperties);
				General.Interface.AddButton(BuilderPlug.Me.MenusForm.PastePropertiesOptions);
				General.Interface.AddButton(BuilderPlug.Me.MenusForm.TextureOffsetLock, ToolbarSection.Geometry);
				General.Interface.AddButton(BuilderPlug.Me.MenusForm.TextureOffset3DFloorLock, ToolbarSection.Geometry);
				General.Interface.EndToolbarUpdate();
			}

			General.Map.Map.ConvertSelection(SelectionType.Vertices);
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
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.TextureOffsetLock);
			General.Interface.RemoveButton(BuilderPlug.Me.MenusForm.TextureOffset3DFloorLock);
			General.Interface.EndToolbarUpdate();

			EditSelectionMode mode = General.Editing.NewMode as EditSelectionMode;
			if(mode != null)
			{
				if(!mode.Pasting)
				{
					if((General.Map.Map.GetSelectedVertices(true).Count == 0) && (highlighted != null))
					{
						highlighted.Selected = true;
					}
				}
			}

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
					renderer.PlotVertex(highlighted, ColorCollection.HIGHLIGHT);
				renderer.Finish();
			}

			if(renderer.StartThings(true))
			{
				renderer.RenderThingSet(General.Map.ThingsFilter.HiddenThings, General.Settings.HiddenThingsAlpha);
				renderer.RenderThingSet(General.Map.ThingsFilter.VisibleThings, General.Settings.ActiveThingsAlpha);
				renderer.RenderSRB2Extras();
				renderer.Finish();
			}

			if(selecting && renderer.StartOverlay(true)) 
			{
				RenderMultiSelection();
				renderer.Finish();
			}

			renderer.Present();
		}
		
		private void Highlight(Vertex v)
		{
			if(renderer.StartPlotter(false))
			{
				if(highlighted != null && !highlighted.IsDisposed)
					renderer.PlotVertex(highlighted, renderer.DetermineVertexColor(highlighted));

				highlighted = v;

				if(highlighted != null && !highlighted.IsDisposed)
					renderer.PlotVertex(highlighted, ColorCollection.HIGHLIGHT);
				
				renderer.Finish();
				renderer.Present();
			}

			if((highlighted != null) && !highlighted.IsDisposed)
				General.Interface.ShowVertexInfo(highlighted);
			else
				General.Interface.HideInfo();
		}
		
		protected override void OnSelectBegin()
		{
			if((highlighted != null) && !highlighted.IsDisposed)
			{
				if(renderer.StartPlotter(false))
				{
					renderer.PlotVertex(highlighted, renderer.DetermineVertexColor(highlighted));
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
					
					if(renderer.StartPlotter(false))
					{
						renderer.PlotVertex(highlighted, ColorCollection.HIGHLIGHT);
						renderer.Finish();
						renderer.Present();
					}
				} 
				else if(BuilderPlug.Me.AutoClearSelection && General.Map.Map.SelectedVerticessCount > 0) 
				{
					General.Map.Map.ClearSelectedVertices();
					General.Interface.RedrawDisplay();
				}

				UpdateSelectionInfo();
			}

			base.OnSelectEnd();
		}
		
		protected override void OnEditBegin()
		{
			if(mouseinside)
			{
				Vertex target = General.Map.Map.NearestVertexSquareRange(mousemappos, BuilderPlug.Me.HighlightRange / renderer.Scale);
				if(target != highlighted) Highlight(target);
			}

			bool snaptogrid = General.Interface.ShiftState ^ General.Interface.SnapToGrid;
			bool snaptonearest = General.Interface.CtrlState ^ General.Interface.AutoMerge;
			
			if(General.Map.Map.GetSelectedThings(true).Count != 0)
			{
				editpressed = true;
				editvertices = new List<Vertex> { highlighted };
			}
			else if ((highlighted != null) && !highlighted.IsDisposed)
			{
				editpressed = true;

				General.Map.Map.ClearMarkedVertices(false);

				if(!highlighted.Selected)
				{
					General.Map.Map.ClearSelectedVertices();

					editvertices = new List<Vertex> { highlighted };

					UpdateSelectionInfo();
					General.Interface.RedrawDisplay();
				}
				else
				{
					editvertices = General.Map.Map.GetSelectedVertices(true);
				}

				if(renderer.StartPlotter(false))
				{
					renderer.PlotVertex(highlighted, ColorCollection.HIGHLIGHT);
					renderer.Finish();
					renderer.Present();
				}
			}
			else if(!selecting)
			{
				Linedef l = General.Map.Map.NearestLinedefRange(mousemappos, BuilderPlug.Me.SplitLinedefsRange / renderer.Scale);
				if(l != null)
				{
					General.Map.UndoRedo.CreateUndo("Split linedef");

					Vector2D insertpos;

					if(snaptogrid)
					{
						List<Vector2D> points = l.GetGridIntersections(General.Map.Grid.GridRotate, General.Map.Grid.GridOriginX, General.Map.Grid.GridOriginY);
						insertpos = mousemappos;
						double distance = double.MaxValue;
						foreach(Vector2D p in points)
						{
							double pdist = Vector2D.DistanceSq(p, mousemappos);
							if(pdist < distance)
							{
								insertpos = p;
								distance = pdist;
							}
						}
					}
					else
					{
						insertpos = l.NearestOnLine(mousemappos);
					}

					Vertex v = General.Map.Map.CreateVertex(insertpos);
					if(v == null)
					{
						General.Map.UndoRedo.WithdrawUndo();
						return;
					}
					
					v.SnapToAccuracy();

					Linedef sld = l.Split(v);
					if(sld == null)
					{
						General.Map.UndoRedo.WithdrawUndo();
						return;
					}

					General.Map.Map.Update();

					Highlight(v);

					General.Interface.RedrawDisplay();
				}
				else if(BuilderPlug.Me.AutoDrawOnEdit)
				{
					DrawGeometryMode drawmode = new DrawGeometryMode();
					DrawnVertex v = DrawGeometryMode.GetCurrentPosition(mousemappos, snaptonearest, snaptogrid, false, false, renderer, new List<DrawnVertex>());

					if(drawmode.DrawPointAt(v))
						General.Editing.ChangeMode(drawmode);
					else
						General.Interface.DisplayStatus(StatusType.Warning, "Failed to draw point: outside of map boundaries.");
				}
			}
			
			base.OnEditBegin();
		}
		
		protected override void OnEditEnd()
		{
			if(editpressed && !EditReleaseInterrupted)
			{
				if(editvertices?.Count > 0)
				{
					if(General.Interface.IsActiveWindow)
					{
						allowautosave = false;

						General.Interface.OnEditFormValuesChanged += vertexEditForm_OnValuesChanged;
						DialogResult result = General.Interface.ShowEditVertices(editvertices);
						General.Interface.OnEditFormValuesChanged -= vertexEditForm_OnValuesChanged;

						allowautosave = true;

						UpdateSelectionInfo();
						General.Interface.RedrawDisplay();
					}
				}
			}

			editpressed = false;
			editvertices = null;
			base.OnEditEnd();
		}

		private void vertexEditForm_OnValuesChanged(object sender, EventArgs e) 
		{
			General.Map.Map.Update();
			General.Interface.RedrawDisplay();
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
				Vertex v = General.Map.Map.NearestVertexSquareRange(mousemappos, BuilderPlug.Me.HighlightRange / renderer.Scale);

				if(v != null) 
				{
					if(v != highlighted) 
					{
						if(General.Interface.ShiftState ^ BuilderPlug.Me.AdditivePaintSelect)
							v.Selected = true;
						else if(General.Interface.CtrlState)
							v.Selected = false;
						else
							v.Selected = !v.Selected;
						highlighted = v;

						UpdateSelectionInfo();

						General.Interface.RedrawDisplay();
					}
				} 
				else if(highlighted != null) 
				{
					highlighted = null;
					Highlight(null);

					General.Interface.RedrawDisplay();
				}
			}
			else if(e.Button == MouseButtons.None)
			{
				Linedef l = General.Map.Map.NearestLinedefRange(mousemappos, BuilderPlug.Me.SplitLinedefsRange / renderer.Scale);

				if(l != null) 
				{
					if(General.Interface.ShiftState ^ General.Interface.SnapToGrid) 
					{
						List<Vector2D> points = l.GetGridIntersections(General.Map.Grid.GridRotate, General.Map.Grid.GridOriginX, General.Map.Grid.GridOriginY);

						if(points.Count == 0) 
						{
							insertpreview = l.NearestOnLine(mousemappos);
						} 
						else 
						{
							insertpreview = mousemappos;
							double distance = double.MaxValue;
							foreach(Vector2D p in points) 
							{
								double pdist = Vector2D.DistanceSq(p, mousemappos);
								if(pdist < distance) 
								{
									insertpreview = p;
									distance = pdist;
								}
							}
						}
					} 
					else 
					{
						insertpreview = l.NearestOnLine(mousemappos);
					}

					if(renderer.StartOverlay(true)) 
					{
						double dist = Math.Min(Vector2D.Distance(mousemappos, insertpreview), BuilderPlug.Me.SplitLinedefsRange);
						byte alpha = (byte)(255 - (dist / BuilderPlug.Me.SplitLinedefsRange) * 128);
						float vsize = (renderer.VertexSize + 1.0f) / renderer.Scale;
						renderer.RenderRectangleFilled(new RectangleF((float)(insertpreview.x - vsize), (float)(insertpreview.y - vsize), vsize * 2.0f, vsize * 2.0f), General.Colors.InfoLine.WithAlpha(alpha), true);
						renderer.Finish();
						renderer.Present();
					}
				} 
				else if(insertpreview.IsFinite()) 
				{
					insertpreview.x = float.NaN;

					if(renderer.StartOverlay(true)) 
					{
						renderer.Finish();
						renderer.Present();
					}
				}
				
				Vertex v = General.Map.Map.NearestVertexSquareRange(mousemappos, BuilderPlug.Me.HighlightRange / renderer.Scale);

				if(v != highlighted) Highlight(v);
			} 
		}

		public override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			
			Highlight(null);
		}

		public override void OnUndoEnd()
		{
			base.OnUndoEnd();

			if (BuilderPlug.Me.SelectChangedafterUndoRedo)
			{
				General.Map.Map.SelectMarkedGeometry(true, true);
				General.Map.Map.ConvertSelection(SelectionType.Vertices);
			}
		}

		public override void OnRedoEnd()
		{
			base.OnRedoEnd();

			if (BuilderPlug.Me.SelectChangedafterUndoRedo)
			{
				General.Map.Map.SelectMarkedGeometry(true, true);
				General.Map.Map.ConvertSelection(SelectionType.Vertices);
			}
		}

		public override void OnScriptRunEnd()
		{
			base.OnScriptRunEnd();

			General.Interface.RedrawDisplay();
		}

		protected override void BeginViewPan() 
		{
			if(insertpreview.IsFinite()) 
			{
				insertpreview.x = float.NaN;

				if(renderer.StartOverlay(true)) 
				{
					renderer.Finish();
					renderer.Present();
				}
			}

			base.BeginViewPan();
		}

		protected override void OnPaintSelectBegin() 
		{
			highlighted = null;
			base.OnPaintSelectBegin();
		}

		protected override void OnDragStart(MouseEventArgs e)
		{
			base.OnDragStart(e);

			if(editpressed || General.Actions.CheckActionActive(null, "classicedit"))
			{
				if((highlighted != null) && !highlighted.IsDisposed)
				{
					ICollection<Vertex> dragvertices;

					if(!highlighted.Selected)
					{
						General.Map.Map.ClearSelectedVertices();
						dragvertices = new List<Vertex> { highlighted };
					}
					else
					{
						dragvertices = General.Map.Map.GetSelectedVertices(true);
					}

					if(!BuilderPlug.Me.DontMoveGeometryOutsideMapBoundary || CanDrag(dragvertices))
						General.Editing.ChangeMode(new DragVerticesMode(mousedownmappos, dragvertices));
				}
			}
		}

		public override bool OnAutoSaveBegin()
		{
			return allowautosave;
		}

		private static bool CanDrag(ICollection<Vertex> dragvertices)
		{
			int unaffectedCount = 0;

			foreach(Vertex v in dragvertices) 
			{
				if(v.Position.x < General.Map.Config.LeftBoundary || v.Position.x > General.Map.Config.RightBoundary
					|| v.Position.y > General.Map.Config.TopBoundary || v.Position.y < General.Map.Config.BottomBoundary) 
				{
					unaffectedCount++;
				}
			}

			if (unaffectedCount == dragvertices.Count)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Unable to drag selection: " + (dragvertices.Count == 1 ? "selected vertex is" : "all of selected vertices are") + " outside of map boundary!");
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
						foreach(Vertex v in General.Map.Map.Vertices)
							v.Selected = selectionrect.Contains((float)v.Position.x, (float)v.Position.y);
						break;

					case MarqueSelectionMode.ADD:
						foreach(Vertex v in General.Map.Map.Vertices)
							v.Selected |= selectionrect.Contains((float)v.Position.x, (float)v.Position.y);
						break;

					case MarqueSelectionMode.SUBTRACT:
						foreach(Vertex v in General.Map.Map.Vertices)
							if(selectionrect.Contains((float)v.Position.x, (float)v.Position.y)) v.Selected = false;
						break;

					default:
						foreach(Vertex v in General.Map.Map.Vertices)
							if(!selectionrect.Contains((float)v.Position.x, (float)v.Position.y)) v.Selected = false;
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
				RenderMultiSelection();
				renderer.Finish();
				renderer.Present();
			}
		}
		
		public override bool OnCopyBegin()
		{
			if((General.Map.Map.GetSelectedVertices(true).Count == 0) && (highlighted != null))
			{
				highlighted.Selected = true;

				bool result = base.OnCopyBegin(); 
				highlighted.Selected = false;
				return result;
			}
			
			return base.OnCopyBegin();
		}

		#endregion

		#region ================== Actions

		[BeginAction("classiccopyproperties")]
		public void CopyProperties()
		{
			ICollection<Vertex> sel = null;
			if(General.Map.Map.SelectedVerticessCount > 0) sel = General.Map.Map.GetSelectedVertices(true);
			else if(highlighted != null) sel = new List<Vertex> { highlighted };

			if(sel != null)
			{
				BuilderPlug.Me.CopiedVertexProps = new VertexProperties(General.GetByIndex(sel, 0));
				General.Interface.DisplayStatus(StatusType.Action, "Copied vertex properties.");
			}
			else
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action requires highlight or selection!");
			}
		}

		[BeginAction("classicpasteproperties")]
		public void PasteProperties()
		{
			if(BuilderPlug.Me.CopiedVertexProps != null)
			{
				ICollection<Vertex> sel = null;
				if(General.Map.Map.SelectedVerticessCount > 0) sel = General.Map.Map.GetSelectedVertices(true);
				else if(highlighted != null) sel = new List<Vertex> { highlighted };

				if(sel != null)
				{
					string rest = (sel.Count == 1 ? "a single vertex" : sel.Count + " vertices");
					General.Map.UndoRedo.CreateUndo("Paste properties to " + rest);
					BuilderPlug.Me.CopiedVertexProps.Apply(sel, false);
					General.Interface.DisplayStatus(StatusType.Action, "Pasted properties to " + rest + ".");

					General.Map.IsChanged = true;
					General.Interface.RefreshInfo();
					General.Interface.RedrawDisplay();
				}
				else
				{
					General.Interface.DisplayStatus(StatusType.Warning, "This action requires highlight or selection!");
				}
			}
			else
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Copy vertex properties first!");
			}
		}

		[BeginAction("classicpastepropertieswithoptions")]
		public void PastePropertiesWithOptions()
		{
			if(BuilderPlug.Me.CopiedVertexProps != null)
			{
				ICollection<Vertex> sel = null;
				if(General.Map.Map.SelectedVerticessCount > 0) sel = General.Map.Map.GetSelectedVertices(true);
				else if(highlighted != null) sel = new List<Vertex> { highlighted };

				if(sel != null)
				{
					PastePropertiesOptionsForm form = new PastePropertiesOptionsForm();
					if(form.Setup(MapElementType.VERTEX) && form.ShowDialog(General.Interface) == DialogResult.OK)
					{
						string rest = (sel.Count == 1 ? "a single vertex" : sel.Count + " vertices");
						General.Map.UndoRedo.CreateUndo("Paste properties with options to " + rest);
						BuilderPlug.Me.CopiedVertexProps.Apply(sel, true);
						General.Interface.DisplayStatus(StatusType.Action, "Pasted properties with options to " + rest + ".");

						General.Map.IsChanged = true;
						General.Interface.RefreshInfo();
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
				General.Interface.DisplayStatus(StatusType.Warning, "Copy vertex properties first!");
			}
		}

		[BeginAction("clearselection", BaseAction = true)]
		public void ClearSelection()
		{
			General.Map.Map.ClearAllSelected();

			General.Interface.DisplayStatus(StatusType.Selection, string.Empty);

			General.Interface.RedrawDisplay();
		}
		
		[BeginAction("insertitem", BaseAction = true)]
		private void InsertVertex()
		{
			bool snaptogrid = General.Interface.ShiftState ^ General.Interface.SnapToGrid;
			bool snaptonearest = General.Interface.CtrlState ^ General.Interface.AutoMerge;

			if(General.Interface.MouseInDisplay)
			{
				Vector2D insertpos;

				General.Map.UndoRedo.CreateUndo("Insert vertex");

				Linedef l = General.Map.Map.NearestLinedefRange(mousemappos, BuilderPlug.Me.SplitLinedefsRange / renderer.Scale);
				if(snaptonearest && (l != null))
				{
					if(snaptogrid)
					{
						List<Vector2D> points = l.GetGridIntersections(General.Map.Grid.GridRotate, General.Map.Grid.GridOriginX, General.Map.Grid.GridOriginY);
						if (points.Count == 0) 
						{
							insertpos = l.NearestOnLine(mousemappos);
						} 
						else 
						{
							insertpos = mousemappos;
							double distance = double.MaxValue;
							foreach(Vector2D p in points) 
							{
								double pdist = Vector2D.DistanceSq(p, mousemappos);
								if(pdist < distance) 
								{
									insertpos = p;
									distance = pdist;
								}
							}
						}
					}
					else
					{
						insertpos = l.NearestOnLine(mousemappos);
					}
				}
				else if(snaptogrid)
				{
					insertpos = General.Map.Grid.SnappedToGrid(mousemappos);
				}
				else
				{
					insertpos = mousemappos;
				}

				Vertex v = General.Map.Map.CreateVertex(insertpos);
				if(v == null)
				{
					General.Map.UndoRedo.WithdrawUndo();
					return;
				}

				v.SnapToAccuracy();

				if(snaptonearest)
				{
					l = General.Map.Map.NearestLinedefRange(v.Position, BuilderPlug.Me.SplitLinedefsRange / renderer.Scale);
					
					if(l != null) 
					{
						if(v.Position == l.Start.Position || v.Position == l.End.Position) 
						{
							General.Interface.DisplayStatus(StatusType.Info, "There's already a vertex here.");
							General.Map.UndoRedo.WithdrawUndo();
							return;
						}
						
						General.Interface.DisplayStatus(StatusType.Action, "Split a linedef.");
						Linedef sld = l.Split(v);
						if(sld == null) 
						{
							General.Map.UndoRedo.WithdrawUndo(); 
							return;
						}
					}
				}
				else
				{
					General.Interface.DisplayStatus(StatusType.Action, "Inserted a vertex.");
				}

				General.Map.Map.Update();

				General.Interface.RedrawDisplay();
			}
		}

		[BeginAction("deleteitem", BaseAction = true)]
		public void DeleteItem() 
		{
			ICollection<Vertex> selected = General.Map.Map.GetSelectedVertices(true);
			if((selected.Count == 0) && (highlighted != null) && !highlighted.IsDisposed) selected.Add(highlighted);
			if(selected.Count == 0) return;

			if(selected.Count > 1) 
			{
				General.Map.UndoRedo.CreateUndo("Delete " + selected.Count + " vertices");
				General.Interface.DisplayStatus(StatusType.Action, "Deleted " + selected.Count + " vertices.");
			} 
			else 
			{
				General.Map.UndoRedo.CreateUndo("Delete vertex");
				General.Interface.DisplayStatus(StatusType.Action, "Deleted a vertex.");
			}

			foreach(Vertex v in selected) 
			{
				if(!v.IsDisposed) 
				{
					if(v.Linedefs.Count == 2) 
					{
						Linedef ld1 = General.GetByIndex(v.Linedefs, 0);
						Linedef ld2 = General.GetByIndex(v.Linedefs, 1);
						Vertex v2 = (ld2.Start == v) ? ld2.End : ld2.Start;
						if(ld1.Start == v) ld1.SetStartVertex(v2); else ld1.SetEndVertex(v2);
						ld2.Dispose();
					}

					v.Dispose();
				}
			}

			General.Map.IsChanged = true;
			General.Map.Map.Update();

			MouseEventArgs e = new MouseEventArgs(MouseButtons.None, 0, (int)mousepos.x, (int)mousepos.y, 0);
			OnMouseMove(e);

			UpdateSelectionInfo();
			General.Map.Renderer2D.UpdateExtraFloorFlag();
			General.Interface.RedrawDisplay();
		}

		[BeginAction("dissolveitem", BaseAction = true)]
		public void DissolveItem() 
		{
			ICollection<Vertex> selected = General.Map.Map.GetSelectedVertices(true);
			if(selected.Count == 0) 
			{
				if(highlighted == null || highlighted.IsDisposed) return;
				selected.Add(highlighted);
			}

			if(selected.Count > 1) 
			{
				General.Map.UndoRedo.CreateUndo("Dissolve " + selected.Count + " vertices");
				General.Interface.DisplayStatus(StatusType.Action, "Dissolved " + selected.Count + " vertices.");
			} 
			else 
			{
				General.Map.UndoRedo.CreateUndo("Dissolve vertex");
				General.Interface.DisplayStatus(StatusType.Action, "Dissolved a vertex.");
			}

			Dictionary<Vertex, int> linesPerVertex = new Dictionary<Vertex, int>();
			foreach(Vertex v in selected) 
			{
				linesPerVertex.Add(v, v.Linedefs.Count);
			}

			foreach(Vertex v in selected) 
			{
				if(!v.IsDisposed) 
				{
					if(linesPerVertex[v] == 2) 
					{
						Linedef ld1 = General.GetByIndex(v.Linedefs, 0);
						Linedef ld2 = General.GetByIndex(v.Linedefs, 1);
						Vertex v1 = (ld1.Start == v) ? ld1.End : ld1.Start;
						Vertex v2 = (ld2.Start == v) ? ld2.End : ld2.Start;

						bool dontMerge = false;
						foreach(Linedef l in v1.Linedefs) 
						{
							if(l == ld2) continue;
							if(l.Start == v2 || l.End == v2) 
							{
								TryJoinSectors(l);
								dontMerge = true;
								break;
							}
						}

						if(!dontMerge) MergeLines(selected, ld1, ld2, v);
					}

					v.Dispose();
				}
			}

			General.Map.Map.Update();
			General.Map.IsChanged = true;

			MouseEventArgs e = new MouseEventArgs(MouseButtons.None, 0, (int)mousepos.x, (int)mousepos.y, 0);
			OnMouseMove(e);

			UpdateSelectionInfo();
			General.Map.Renderer2D.UpdateExtraFloorFlag();
			General.Interface.RedrawDisplay();
		}

		[BeginAction("placethings")]
		public void PlaceThings() 
		{
			ICollection<Vertex> selected = General.Map.Map.GetSelectedVertices(true);
			if(selected.Count == 0) 
			{
				if(highlighted != null && !highlighted.IsDisposed)
				{
					selected.Add(highlighted);
				} 
				else 
				{
					General.Interface.DisplayStatus(StatusType.Warning, "This action requires selection of some description!");
					return;
				}
			}

			List<Vector2D> positions = new List<Vector2D>(selected.Count);
			foreach(Vertex v in selected)
				if(!positions.Contains(v.Position)) positions.Add(v.Position);
			PlaceThingsAtPositions(positions);
		}

		[BeginAction("selectsimilar")]
		public void SelectSimilar() 
		{
			ICollection<Vertex> selection = General.Map.Map.GetSelectedVertices(true);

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
			if (General.Map.Map.SelectedVerticessCount > 1)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Either nothing or exactly one vertex must be selected");
				General.Interface.MessageBeep(MessageBeepType.Warning);
				return;
			}

			Vertex vertex = null;

			if (General.Map.Map.SelectedVerticessCount == 1)
				vertex = General.Map.Map.GetSelectedVertices(true).First();
			else if (highlighted != null)
				vertex = highlighted;

			if (vertex != null)
			{
				General.Map.Grid.SetGridOrigin(vertex.Position.x, vertex.Position.y);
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
			List<Vertex> selected = General.Map.Map.GetSelectedVertices(true).ToList();
			if ((selected.Count == 0) && (highlighted != null) && !highlighted.IsDisposed) selected.Add(highlighted);
			if (selected.Count != 1)
			{
				General.ToastManager.ShowToast(ToastMessages.CHANGEMAPELEMENTINDEX, ToastType.WARNING, "Changing vertex index failed", "You need to select or highlight exactly 1 vertex.");
				return;
			}

			ChangeMapElementIndexForm f = new ChangeMapElementIndexForm("vertex", selected[0].Index, General.Map.Map.Vertices.Count - 1);
			if (f.ShowDialog() == DialogResult.OK)
			{
				int newindex = f.GetNewIndex();
				int oldindex = selected[0].Index;
				General.Map.UndoRedo.CreateUndo("Change vertex index");

				selected[0].ChangeIndex(newindex);

				General.ToastManager.ShowToast(ToastMessages.CHANGEMAPELEMENTINDEX, ToastType.INFO, "Successfully change vertex index", $"Changed index of vertex {oldindex} to {newindex}.");
			}
		}

		#endregion

		#region ================== Action assist (mxd)

		private static void MergeLines(ICollection<Vertex> selected, Linedef ld1, Linedef ld2, Vertex v) 
		{
			Vertex v1 = (ld1.Start == v) ? ld1.End : ld1.Start;
			Vertex v2 = (ld2.Start == v) ? ld2.End : ld2.Start;

			if(ld1.Start == v) ld1.SetStartVertex(v2);
			else ld1.SetEndVertex(v2);
			ld2.Dispose();
			bool redraw = true;

			if(!v2.IsDisposed && selected.Contains(v2) && v2.Linedefs.Count == 2) 
			{
				Linedef[] lines = new Linedef[2];
				v2.Linedefs.CopyTo(lines, 0);
				Linedef other = lines[0] == ld2 ? lines[1] :lines[0];

				MergeLines(selected, ld1, other, v2);
				v2.Dispose();
				redraw = false;
			}

			if(!v1.IsDisposed && selected.Contains(v1) && v1.Linedefs.Count == 2) 
			{
				Linedef[] lines = new Linedef[2];
				v1.Linedefs.CopyTo(lines, 0);
				Linedef other = lines[0] == ld1 ? lines[1] : lines[0];

				MergeLines(selected, other, ld1, v1);
				v1.Dispose();
				redraw = false;
			}

			if(redraw && ld1.Start != null && ld1.End != null) 
			{
				Vector2D start = ld1.Start.Position;
				Vector2D end = ld1.End.Position;
				ld1.Dispose();
				DrawLine(start, end);
			} 
			else 
			{
				ld1.Dispose();
			}
		}

		private static void DrawLine(Vector2D start, Vector2D end) 
		{
			DrawnVertex dv1 = new DrawnVertex();
			DrawnVertex dv2 = new DrawnVertex();
			dv1.stitchline = true;
			dv2.stitchline = true;
			dv1.stitch = true;
			dv2.stitch = true;
			dv1.pos = start;
			dv2.pos = end;
			Tools.DrawLines(new List<DrawnVertex> { dv1, dv2 }, false, false);

			General.Map.Map.Update();
			General.Map.IsChanged = true;
		}

		private static void TryJoinSectors(Linedef ld) 
		{
			if(ld.IsDisposed) return;

			if(ld.Front != null && ld.Front.Sector != null && ld.Back != null 
				&& ld.Back.Sector != null && ld.Front.Sector.Index != ld.Back.Sector.Index) 
			{
				if(ld.Front.Sector.BBox.Width * ld.Front.Sector.BBox.Height > ld.Back.Sector.BBox.Width * ld.Back.Sector.BBox.Height)
					ld.Back.Sector.Join(ld.Front.Sector);
				else
					ld.Front.Sector.Join(ld.Back.Sector);
			}
		}
		
		#endregion
	}
}
