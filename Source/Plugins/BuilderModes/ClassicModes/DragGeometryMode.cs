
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
using System.Windows.Forms;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Types;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	public abstract class DragGeometryMode : BaseClassicMode
	{
		#region ================== Constants

		#endregion

		#region ================== Variables
		
		private Vector2D dragstartmappos;

		private Vector2D dragstartoffset;

		protected Vertex dragitem;
		private Vector2D dragitemposition;

		private List<Vector2D> oldpositions;
		private List<Vector2D> oldthingpositions;

		protected ICollection<Vertex> selectedverts;
		protected ICollection<Thing> selectedthings;

		protected ICollection<Vertex> unselectedverts;
		protected ICollection<Thing> unselectedthings;

		protected ICollection<Thing> thingstodrag;

		private List<Sector> selectedsectors;

		protected ICollection<Linedef> unstablelines;
		
		protected ICollection<Linedef> snaptolines;
		
		protected LineLengthLabel[] labels;

		protected string undodescription = "Drag geometry";
		
		private float lastoffsetx;
		private float lastoffsety;
		private float lastscale;
		
		private bool snaptogrid;
		private bool snaptonearest;
		private bool snaptogridincrement;
		private bool snaptocardinaldirection;
		private int lastdragupdatetime;
		private const int DRAG_UPDATE_INTERVAL = 12;

		#endregion

		#region ================== Properties

		public override string EditModeButtonName { get { return General.Editing.PreviousStableMode.Name; } }
		
		#endregion

		#region ================== Constructor / Disposer

		public override void Dispose()
		{
			if(!isdisposed)
			{
				if(labels != null)
					foreach(LineLengthLabel l in labels) l.Dispose();
				
				base.Dispose();
			}
		}

		#endregion

		#region ================== Methods

		protected void StartDrag(Vector2D dragstartmappos)
		{
			this.dragstartmappos = dragstartmappos;
			
			Cursor.Current = Cursors.AppStarting;
			
			General.Map.UndoRedo.IgnorePropChanges = true;

			selectedverts = General.Map.Map.GetMarkedVertices(true);
			selectedthings = General.Map.Map.GetSelectedThings(true);

			if(thingstodrag == null)
				thingstodrag = (BuilderPlug.Me.SyncronizeThingEdit ? selectedthings : new List<Thing>());

			unselectedverts = General.Map.Map.GetMarkedVertices(false);
			unselectedthings = new List<Thing>();
			foreach(Thing t in General.Map.ThingsFilter.VisibleThings) if(!t.Selected) unselectedthings.Add(t);

			dragitem = MapSet.NearestVertex(selectedverts, dragstartmappos);

			dragstartoffset = General.Map.Grid.SnappedToGrid(dragitem.Position) - dragitem.Position;
			
			snaptolines = General.Map.Map.LinedefsFromMarkedVertices(true, false, false);
			
			oldpositions = new List<Vector2D>(selectedverts.Count);
			foreach(Vertex v in selectedverts) oldpositions.Add(v.Position);

			oldthingpositions = new List<Vector2D>(thingstodrag.Count);
			foreach(Thing t in thingstodrag) oldthingpositions.Add(t.Position);

			dragitemposition = dragitem.Position;

			lastoffsetx = renderer.OffsetX;
			lastoffsety = renderer.OffsetY;
			lastscale = renderer.Scale;

			unstablelines = MapSet.UnstableLinedefsFromVertices(selectedverts);

			if(General.Map.UDMF) 
			{
				ICollection<Linedef> selectedLines = General.Map.Map.LinedefsFromMarkedVertices(false, true, false);
				List<Sector> affectedSectors = new List<Sector>();
				foreach(Linedef l in selectedLines) 
				{
					if(l.Front != null && l.Front.Sector != null && !affectedSectors.Contains(l.Front.Sector))
						affectedSectors.Add(l.Front.Sector);
					if(l.Back != null && l.Back.Sector != null && !affectedSectors.Contains(l.Back.Sector))
						affectedSectors.Add(l.Back.Sector);
				}

				selectedsectors = new List<Sector>();
				foreach(Sector s in affectedSectors) 
				{
					bool selected = true;
					foreach(Sidedef side in s.Sidedefs) 
					{
						if(!selectedLines.Contains(side.Line)) 
						{
							selected = false;
							break;
						}
					}

					if(selected) selectedsectors.Add(s);
				}
			}

			labels = new LineLengthLabel[unstablelines.Count];
			int index = 0;
			foreach(Linedef l in unstablelines)
				labels[index++] = new LineLengthLabel(l.Start.Position, l.End.Position);
			
			Cursor.Current = Cursors.Default;
		}

		private bool MoveGeometryRelative(Vector2D offset, bool snapgrid, bool snapgridincrement, bool snapnearest, bool snapcardinal)
		{
			if(snapcardinal)
			{
				double angle = Angle2D.DegToRad((General.ClampAngle((int)Angle2D.RadToDeg(offset.GetAngle()) + 44)) / 90 * 90);
				offset = new Vector2D(0, -offset.GetLength()).GetRotated(angle);
				snapgridincrement = true;
			}
			
			Vector2D oldpos = dragitem.Position;
			Vector2D anchorpos = dragitemposition + offset;
			Vector2D tl, br;

			if(!offset.IsFinite()) return false;

			tl = br = oldpositions[0];
			for(int i = 0; i < oldpositions.Count; i++)
			{
				if(oldpositions[i].x < tl.x) tl.x = (int)oldpositions[i].x;
				if(oldpositions[i].x > br.x) br.x = (int)oldpositions[i].x;
				if(oldpositions[i].y > tl.y) tl.y = (int)oldpositions[i].y;
				if(oldpositions[i].y < br.y) br.y = (int)oldpositions[i].y;
			}
			
			if(snapnearest)
			{
				Vertex nv = MapSet.NearestVertexSquareRange(unselectedverts, anchorpos, BuilderPlug.Me.StitchRange / renderer.Scale);
				if(nv != null)
				{
					dragitem.Move(nv.Position);

					offset = nv.Position - dragitemposition;

					snapgrid = false;
					snaptogridincrement = false;
				}
				else
				{
					Linedef nl = MapSet.NearestLinedefRange(snaptolines, anchorpos, BuilderPlug.Me.StitchRange / renderer.Scale);
					if(nl != null)
					{
						if(snapgrid || snapgridincrement)
						{
							List<Vector2D> coords = nl.GetGridIntersections(snapgridincrement ? dragstartoffset : new Vector2D(),
								General.Map.Grid.GridRotate, General.Map.Grid.GridOriginX, General.Map.Grid.GridOriginY);

							if(coords.Count > 0) 
							{
								double found_distance = double.MaxValue;
								Vector2D found_coord = new Vector2D();

								foreach(Vector2D v in coords) 
								{
									Vector2D delta = anchorpos - v;
									if(delta.GetLengthSq() < found_distance) 
									{
										found_distance = delta.GetLengthSq();
										found_coord = v;
									}
								}

								dragitem.Move(found_coord);

								offset = found_coord - dragitemposition;

								snapgrid = false;
								snapgridincrement = false;
							}
						}
						else
						{
							dragitem.Move(nl.NearestOnLine(anchorpos));

							offset = nl.NearestOnLine(anchorpos) - dragitemposition;
						}
					}
				}
			}

			if(snapgrid || snapgridincrement)
			{
				dragitem.Move(anchorpos);

				if(snapgridincrement)
				{
					dragitem.Move(General.Map.Grid.SnappedToGrid(dragitem.Position) - dragstartoffset);
				}
				else
				{
					dragitem.SnapToGrid();
				}

				offset += dragitem.Position - anchorpos;
			}

			if(offset.x + tl.x < General.Map.Config.LeftBoundary) offset.x = General.Map.Config.LeftBoundary - tl.x;
			if(offset.x + br.x > General.Map.Config.RightBoundary) offset.x = General.Map.Config.RightBoundary - br.x;
			if(offset.y + tl.y > General.Map.Config.TopBoundary) offset.y = General.Map.Config.TopBoundary - tl.y;
			if(offset.y + br.y < General.Map.Config.BottomBoundary) offset.y = General.Map.Config.BottomBoundary - br.y;

			if(oldpos == dragitemposition + offset) return false;

			if((!snapgrid && !snapgridincrement) || (dragitem.Position != oldpos))
			{
				int i = 0;

				foreach(Vertex v in selectedverts)
				{
					v.Move(oldpositions[i++] + offset);
				}

				i = 0;
				foreach(Thing t in thingstodrag) 
				{
					t.Move(oldthingpositions[i++] + offset);
				}

				int index = 0;
				foreach(Linedef l in unstablelines)
					labels[index++].Move(l.Start.Position, l.End.Position);

				return true;
			}

			return false;
		}

		public override void OnCancel()
		{
			MoveGeometryRelative(new Vector2D(0f, 0f), false, false, false, false);
			
			General.Map.UndoRedo.IgnorePropChanges = false;

			if(selectedverts.Count == 1) General.Map.Map.ClearSelectedVertices();
			
			General.Map.Map.Update();
			
			base.OnCancel();
			
			General.Editing.ChangeMode(General.Editing.PreviousStableMode.Name);
		}

		public override void OnEngage()
		{
			base.OnEngage();
			EnableAutoPanning();
			renderer.SetPresentation(Presentation.Standard);
		}
		
		public override void OnDisengage()
		{
			base.OnDisengage();
			DisableAutoPanning();
			
			if(!cancelled)
			{
				Cursor.Current = Cursors.AppStarting;
				
				MoveGeometryRelative(new Vector2D(0f, 0f), false, false, false, false);

				General.Map.UndoRedo.IgnorePropChanges = false;

				General.Map.UndoRedo.CreateUndo(undodescription);

				MoveGeometryRelative(mousemappos - dragstartmappos, snaptogrid, snaptogridincrement, snaptonearest, snaptocardinaldirection);

				if(snaptonearest) General.Map.Map.StitchGeometry(General.Settings.MergeGeometryMode);
				
				General.Map.Map.SnapAllToAccuracy();

				if (General.Map.UDMF)
				{
					Vector2D offset = dragitem.Position - dragitemposition;

					HashSet<Sector> draggedsectors = new HashSet<Sector>(General.Map.Map.GetMarkedSectors(true));
					foreach (Sector ss in selectedsectors) if (!ss.IsDisposed) draggedsectors.Add(ss);

					HashSet<Sector> updatesectors = new HashSet<Sector>(draggedsectors);

					HashSet<Sector> controlsectors = new HashSet<Sector>();
					HashSet<Sector> addcontrolsectors = new HashSet<Sector>();

					foreach (Linedef ld in General.Map.Map.Linedefs)
					{
						if (ld.Action < 100 || ld.Action >= 300)
							continue;

						if (ld.Args[0] == 0)
							continue;

						if (ld.Front == null)
							continue;

						controlsectors.Add(ld.Front.Sector);

						foreach (Sector s in draggedsectors)
						{
							if (!s.Tags.Contains(ld.Args[0]))
								continue;

							updatesectors.Add(ld.Front.Sector);
							addcontrolsectors.Add(ld.Front.Sector);
						}
					}

					foreach (Sector s in updatesectors)
					{
						bool updateoffsets = (draggedsectors.Contains(s) && BuilderPlug.Me.LockSectorTextureOffsetsWhileDragging) || (!draggedsectors.Contains(s) && BuilderPlug.Me.Lock3DFloorSectorTextureOffsetsWhileDragging);
						bool updateslopes = !((controlsectors.Contains(s) ^ addcontrolsectors.Contains(s)) && draggedsectors.Contains(s));

						if (updateoffsets)
						{
							s.Fields.BeforeFieldsChange();

							if (s.LongCeilTexture != MapSet.EmptyLongName)
							{
								ImageData texture = General.Map.Data.GetFlatImage(s.CeilTexture);

								if (texture != null)
								{
									double scalex = s.Fields.GetValue("xscaleceiling", 1.0);
									double scaley = s.Fields.GetValue("yscaleceiling", 1.0);

									if (scalex != 0 && scaley != 0)
									{
										Vector2D ceiloffset = new Vector2D(-offset.x, offset.y).GetRotated(-Angle2D.DegToRad((int)s.Fields.GetValue("rotationceiling", 0.0)));
										ceiloffset.x += s.Fields.GetValue("xpanningceiling", 0.0);
										ceiloffset.y += s.Fields.GetValue("ypanningceiling", 0.0);

										int texturewidth = (int)Math.Round(texture.Width / scalex);
										int textureheight = (int)Math.Round(texture.Height / scaley);

										if (!s.Fields.ContainsKey("xpanningceiling")) s.Fields.Add("xpanningceiling", new UniValue(UniversalType.Float, ceiloffset.x % texturewidth));
										else s.Fields["xpanningceiling"].Value = ceiloffset.x % texturewidth;

										if (!s.Fields.ContainsKey("ypanningceiling")) s.Fields.Add("ypanningceiling", new UniValue(UniversalType.Float, ceiloffset.y % textureheight));
										else s.Fields["ypanningceiling"].Value = ceiloffset.y % textureheight;
									}
								}
							}

							if (s.LongFloorTexture != MapSet.EmptyLongName)
							{
								ImageData texture = General.Map.Data.GetFlatImage(s.FloorTexture);
								if (texture != null)
								{
									double scalex = s.Fields.GetValue("xscalefloor", 1.0);
									double scaley = s.Fields.GetValue("yscalefloor", 1.0);

									if (scalex != 0 && scaley != 0)
									{
										Vector2D flooroffset = new Vector2D(-offset.x, offset.y).GetRotated(-Angle2D.DegToRad((int)s.Fields.GetValue("rotationfloor", 0.0)));
										flooroffset.x += s.Fields.GetValue("xpanningfloor", 0.0);
										flooroffset.y += s.Fields.GetValue("ypanningfloor", 0.0);

										int texturewidth = (int)Math.Round(texture.Width / scalex);
										int textureheight = (int)Math.Round(texture.Height / scaley);

										if (!s.Fields.ContainsKey("xpanningfloor")) s.Fields.Add("xpanningfloor", new UniValue(UniversalType.Float, flooroffset.x % texturewidth));
										else s.Fields["xpanningfloor"].Value = flooroffset.x % texturewidth;

										if (!s.Fields.ContainsKey("ypanningfloor")) s.Fields.Add("ypanningfloor", new UniValue(UniversalType.Float, flooroffset.y % textureheight));
										else s.Fields["ypanningfloor"].Value = flooroffset.y % textureheight;
									}
								}
							}
						}

						if (updateslopes)
						{
							if (s.FloorSlope.GetLengthSq() > 0 && !double.IsNaN(s.FloorSlopeOffset / s.FloorSlope.z))
							{
								Plane floor = new Plane(s.FloorSlope, s.FloorSlopeOffset);
								Vector2D center = new Vector2D(s.BBox.X + s.BBox.Width / 2, s.BBox.Y + s.BBox.Height / 2);
								s.FloorSlopeOffset = -Vector3D.DotProduct(s.FloorSlope, new Vector3D(center + offset, floor.GetZ(center)));
							}

							if (s.CeilSlope.GetLengthSq() > 0 && !double.IsNaN(s.CeilSlopeOffset / s.CeilSlope.z))
							{
								Plane ceiling = new Plane(s.CeilSlope, s.CeilSlopeOffset);
								Vector2D center = new Vector2D(s.BBox.X + s.BBox.Width / 2, s.BBox.Y + s.BBox.Height / 2);
								s.CeilSlopeOffset = -Vector3D.DotProduct(s.CeilSlope, new Vector3D(center + offset, ceiling.GetZ(center)));
							}
						}
					}
				}

				General.Map.Map.Update();

				General.Editing.AcceptMode();

				Cursor.Current = Cursors.Default;
				General.Map.IsChanged = true;
			}
		}

		protected bool CheckViewChanged()
		{
			bool viewchanged = (renderer.OffsetX != lastoffsetx || renderer.OffsetY != lastoffsety || renderer.Scale != lastscale);

			lastoffsetx = renderer.OffsetX;
			lastoffsety = renderer.OffsetY;
			lastscale = renderer.Scale;

			return viewchanged;
		}

		private void Update()
		{
			int now = Environment.TickCount;
			int elapsed = unchecked(now - lastdragupdatetime);
			if(lastdragupdatetime != 0 && elapsed >= 0 && elapsed < DRAG_UPDATE_INTERVAL) return;
			lastdragupdatetime = now;

			snaptocardinaldirection = (General.Interface.ShiftState && General.Interface.AltState);
			snaptogrid = (snaptocardinaldirection || General.Interface.ShiftState ^ General.Interface.SnapToGrid);
			snaptonearest = General.Interface.CtrlState ^ General.Interface.AutoMerge;
			snaptogridincrement = (!snaptocardinaldirection && General.Interface.AltState);
			
			if(MoveGeometryRelative(mousemappos - dragstartmappos, snaptogrid, snaptogridincrement, snaptonearest, snaptocardinaldirection))
			{
				General.Map.Map.Update(true, false);

				UpdateRedraw();
				renderer.Present();
			}
		}

		protected virtual void UpdateRedraw() { }

		protected override void OnEditEnd()
		{
			General.Editing.ChangeMode(General.Editing.PreviousStableMode.Name);

			base.OnEditEnd();
		}
		
		public override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);

			if(panning)
			{
				int index = 0;
				foreach(Linedef l in unstablelines)
					labels[index++].Move(l.Start.Position, l.End.Position);
			}
			else
			{
				Update();
			}
		}
		public override void OnKeyUp(KeyEventArgs e)
		{
			base.OnKeyUp(e);
			if((snaptogrid != (General.Interface.ShiftState ^ General.Interface.SnapToGrid)) ||
			   (snaptonearest != (General.Interface.CtrlState ^ General.Interface.AutoMerge)) ||
			   (snaptogridincrement != General.Interface.AltState) ||
			   (snaptocardinaldirection != (General.Interface.AltState && General.Interface.ShiftState))) Update();
		}

		public override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if((snaptogrid != (General.Interface.ShiftState ^ General.Interface.SnapToGrid)) ||
			   (snaptonearest != (General.Interface.CtrlState ^ General.Interface.AutoMerge)) ||
			   (snaptogridincrement != General.Interface.AltState) ||
			   (snaptocardinaldirection != (General.Interface.AltState && General.Interface.ShiftState))) Update();
		}
		
		#endregion
	}
}
