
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
using System.IO;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.VisualModes;
using CodeImp.DoomBuilder.Windows;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal abstract class BaseVisualGeometrySector : VisualGeometry, IVisualEventReceiver
	{
		#region ================== Constants

		private const float DRAG_ANGLE_TOLERANCE = 0.06f;

		#endregion

		#region ================== Variables

		protected readonly BaseVisualMode mode;
		private long pendingloadedtexture;
		protected long setuponloadedtexture
		{
			get { return pendingloadedtexture; }
			set
			{
				pendingloadedtexture = value;
				if(value != 0) mode.TrackPendingTexture(this);
			}
		}
		internal bool TextureLoadPending { get { return pendingloadedtexture != 0; } }

        protected bool changed;

		protected SectorLevel level;
		protected Effect3DFloor extrafloor;
		
		private int undoticket;
		
		private double dragstartanglexy;
		private double dragstartanglez;
		private Vector3D dragorigin;
		private int startoffsetx;
		private int startoffsety;
		protected bool uvdragging;
		private int prevoffsetx;
		private int prevoffsety;

		private List<Sector> editedsectors;

		#endregion

		#region ================== Properties
		
		new public BaseVisualSector Sector { get { return (BaseVisualSector)base.Sector; } }
		public bool Changed
		{
			get { return changed; }
			set
			{
				changed = value;
				if(value) mode.RegisterChangedVisualSurface(this);
			}
		}
		public SectorLevel Level { get { return level; } }
		public Effect3DFloor ExtraFloor { get { return extrafloor; } }
		public abstract MapElement3D AsMapElement3D { get; }

		#endregion

		#region ================== Constructor / Destructor

		protected BaseVisualGeometrySector(BaseVisualMode mode, VisualSector vs) : base(vs)
		{
			this.mode = mode;
		}

		#endregion

		#region ================== Methods

		protected abstract void ChangeHeight(int amount);
		protected abstract void ChangeTextureScale(int incrementX, int incrementY);
		public virtual void SelectNeighbours(bool select, bool withSameTexture, bool withSameHeight, bool stopatselected) { }

		override public void PerformAutoSelection()
		{
			if(selected || Triangles <= 0 || !mode.UseSelectionFromClassicMode || Sector == null || !Sector.Sector.Selected)
				return;

			ViewMode view = General.Map.ViewMode;
			ViewMode surfaceview = geometrytype == VisualGeometryType.FLOOR ? ViewMode.FloorTextures : ViewMode.CeilingTextures;
			if(view != ViewMode.Normal && view != surfaceview) return;

			selected = true;
			mode.AddSelectedObject(this);
		}

		protected static void SwapTriangleVertices(WorldVertex[] verts)
		{
			for(int i = 0; i < verts.Length; i += 3)
			{
				WorldVertex v = verts[i];
				verts[i] = verts[i + 1];
				verts[i + 1] = v;
			}
		}

		protected virtual void UpdateDragUV()
		{
			double u_ray = 1.0f;

			this.Level.plane.GetIntersection(General.Map.VisualCamera.Position, General.Map.VisualCamera.Position + mode.PickingDir, ref u_ray);
			Vector3D intersect = General.Map.VisualCamera.Position + mode.PickingDir * u_ray;

			Vector3D dragdelta = intersect - dragorigin;
			double offsetx = dragdelta.x;
			double offsety = dragdelta.y;

			bool lockX = General.Interface.CtrlState && !General.Interface.ShiftState;
			bool lockY = !General.Interface.CtrlState && General.Interface.ShiftState;

			if(lockX || lockY) 
			{
				double camAngle = Angle2D.RadToDeg(mode.PickingDir.GetAngleXY());
				
				if(camAngle > 315 || camAngle < 46) 
				{
					if(lockX) offsetx = 0;
					if(lockY) offsety = 0;
				} 
				else if(camAngle > 225) 
				{
					if(lockX) offsety = 0;
					if(lockY) offsetx = 0;
				} 
				else if(camAngle > 135) 
				{
					if(lockX) offsetx = 0;
					if(lockY) offsety = 0;
				} 
				else 
				{
					if(lockX) offsety = 0;
					if(lockY) offsetx = 0;
				}
			}

			double angle;

			if(GeometryType == VisualGeometryType.CEILING)
				angle = Angle2D.DegToRad(level.sector.Fields.GetValue("rotationceiling", 0.0));
			else
				angle = Angle2D.DegToRad(level.sector.Fields.GetValue("rotationfloor", 0.0));

			Vector2D v = new Vector2D(offsetx, offsety).GetRotated(angle);

			offsetx = (int)Math.Round(v.x);
			offsety = (int)Math.Round(v.y);

			int deltax, deltay;
			if(General.Interface.CtrlState && General.Interface.ShiftState) 
			{ 
				int newoffsetx = startoffsetx - (int)Math.Round(offsetx);
				int newoffsety = startoffsety + (int)Math.Round(offsety);
				deltax = prevoffsetx - newoffsetx;
				deltay = prevoffsety - newoffsety;

				if(Math.Abs(deltax) >= General.Map.Grid.GridSize) 
				{
					deltax = General.Map.Grid.GridSize * Math.Sign(deltax);
					prevoffsetx = newoffsetx;
				} 
				else 
				{
					deltax = 0;
				}

				if(Math.Abs(deltay) >= General.Map.Grid.GridSize) 
				{
					deltay = General.Map.Grid.GridSize * Math.Sign(deltay);
					prevoffsety = newoffsety;
				} 
				else 
				{
					deltay = 0;
				}
			} 
			else 
			{
				int newoffsetx = startoffsetx - (int)Math.Round(offsetx);
				int newoffsety = startoffsety + (int)Math.Round(offsety);

				deltax = prevoffsetx - newoffsetx;
				deltay = prevoffsety - newoffsety;

				prevoffsetx = newoffsetx;
				prevoffsety = newoffsety;
			}

			if(deltax != 0 || deltay != 0) mode.ApplyFlatOffsetChange(deltax, deltay);
			mode.ShowTargetInfo();
		}

		public override Sector GetControlSector() { return level.sector; }

		protected void AlignTextureToClosestLine(bool alignx, bool aligny) 
		{
			if(!(mode.HighlightedObject is BaseVisualSector)) return;

			double scaleX, scaleY;
			bool isFloor = (geometrytype == VisualGeometryType.FLOOR);

			if(mode.HighlightedTarget is VisualFloor) 
			{
				Sector target;
				VisualFloor vf = (VisualFloor)mode.HighlightedTarget;

				if (vf.ExtraFloor == null)
					target = vf.Sector.Sector;
				else
					target = vf.GetControlSector();

				if(target.FloorTexture != (isFloor ? Sector.Sector.FloorTexture : Sector.Sector.CeilTexture))	return;

				scaleX = target.Fields.GetValue("xscalefloor", 1.0);
				scaleY = target.Fields.GetValue("yscalefloor", 1.0);
			} 
			else 
			{
				Sector target;
				VisualCeiling vc = (VisualCeiling)mode.HighlightedTarget;

				if (vc.ExtraFloor == null)
					target = vc.Sector.Sector;
				else
					target = vc.GetControlSector();

				if(target.CeilTexture != (isFloor ? Sector.Sector.FloorTexture : Sector.Sector.CeilTexture)) return;

				scaleX = target.Fields.GetValue("xscaleceiling", 1.0);
				scaleY = target.Fields.GetValue("yscaleceiling", 1.0);
			}

			Vector2D hitpos = mode.GetHitPosition();
			if(!hitpos.IsFinite()) return;

			Sector highlightedSector = ((BaseVisualSector)mode.HighlightedObject).Sector;
			List<Linedef> lines = new List<Linedef>();
			foreach(Sidedef side in highlightedSector.Sidedefs)	lines.Add(side.Line);

			Linedef targetLine = MapSet.NearestLinedef(lines, hitpos);
			if(targetLine == null) return;

			Sector.Sector.Fields.BeforeFieldsChange();

			double sourceAngle = Math.Round(General.ClampAngle(-Angle2D.RadToDeg(targetLine.Angle)), 1);

			UniFields.SetFloat(Sector.Sector.Fields, (isFloor ? "rotationfloor" : "rotationceiling"), sourceAngle, 0.0);

			if (level.plane.Normal.z != 1.0 && BuilderPlug.Me.ScaleTexturesOnSlopes != 2)
			{
				Vector2D basescale = new Vector2D(1.0, 1.0);

				if(BuilderPlug.Me.ScaleTexturesOnSlopes == 1)
				{
					basescale.x = scaleX;
					basescale.y = scaleY;
				}

				Vector3D targetlinevector = new Line3D(new Vector3D(targetLine.Start.Position, level.plane.GetZ(targetLine.Start.Position)), new Vector3D(targetLine.End.Position, level.plane.GetZ(targetLine.End.Position))).GetDelta().GetNormal();

				Vector3D targetlineperpendicular = Vector3D.CrossProduct(targetlinevector, level.plane.Normal);

				if (alignx)
					scaleX = Math.Abs(basescale.x * (1.0 / Math.Cos(targetlinevector.GetAngleZ())));

				if (aligny)
					scaleY = Math.Abs(basescale.y * (1.0 / Math.Cos(targetlineperpendicular.GetAngleZ())));

			}

			UniFields.SetFloat(Sector.Sector.Fields, (isFloor ? "xscalefloor" : "xscaleceiling"), scaleX, 1.0);
			UniFields.SetFloat(Sector.Sector.Fields, (isFloor ? "yscalefloor" : "yscaleceiling"), scaleY, 1.0);

			double distToStart = Vector2D.Distance(hitpos, targetLine.Start.Position);
			double distToEnd = Vector2D.Distance(hitpos, targetLine.End.Position);
			Vector2D offset = (distToStart < distToEnd ? targetLine.Start.Position : targetLine.End.Position).GetRotated(Angle2D.DegToRad(sourceAngle));
			bool scaledoffsets = General.Map.Config.ScaledFlatOffsets;

			if(scaledoffsets)
			{
				offset.x *= scaleX;
				offset.y *= scaleY;
			}

			if(alignx)
			{
				if(Texture != null && Texture.IsImageLoaded)
					offset.x %= (scaledoffsets ? Texture.ScaledWidth : Texture.ScaledWidth / scaleX);
				UniFields.SetFloat(Sector.Sector.Fields, (isFloor ? "xpanningfloor" : "xpanningceiling"), Math.Round(-offset.x, 6), 0.0);
			}

			if(aligny || alignx)
			{
				if(Texture != null && Texture.IsImageLoaded)
					offset.y %= (scaledoffsets ? Texture.ScaledHeight : Texture.ScaledHeight / scaleY);
				UniFields.SetFloat(Sector.Sector.Fields, (isFloor ? "ypanningfloor" : "ypanningceiling"), Math.Round(offset.y, 6), 0.0);
			}

			Sector.UpdateSectorGeometry(false);
		}

		protected void ClearFields(IEnumerable<string> keys, string undodescription, string resultdescription) 
		{
			if(!General.Map.UDMF) return;

			mode.CreateUndo(undodescription);
			mode.SetActionResult(resultdescription);
			level.sector.Fields.BeforeFieldsChange();

			foreach(string key in keys)
			{
				if(level.sector.Fields.ContainsKey(key))
				{
					level.sector.Fields.Remove(key);
					level.sector.UpdateNeeded = true;
				}
			}

			if(level.sector.UpdateNeeded)
			{
				if(level.sector != Sector.Sector && mode.VisualSectorExists(level.sector))
				{
					BaseVisualSector vs = (BaseVisualSector) mode.GetVisualSector(level.sector);
					vs.UpdateSectorGeometry(false);
				}
				else
				{
					Sector.UpdateSectorGeometry(false);
				}
			}
		}
		
		#endregion

		#region ================== Events

		public virtual void OnEditBegin() { }
		public virtual void OnTextureFit(FitTextureOptions options) { }
		public virtual void OnToggleUpperUnpegged() { }
		public virtual void OnToggleLowerUnpegged() { }
		public virtual void OnTogglePegMidtexture() { }
		public virtual void OnToggleSlopeSkew()
		{
			if(extrafloor != null)
			{
				mode.SetActionResult("Slope Skew affects an FOF's side wall texture, not its floor/ceiling or a separate fence midtexture. Aim at the FOF side wall to toggle it.");
			}
			else
			{
				mode.SetActionResult("Slope Skew is a wall-texture flag. Aim at an upper, lower, middle, or FOF side wall; it does not change a floor or ceiling surface.");
			}
		}
		public virtual void OnResetTextureOffset() { }
		public virtual void OnResetLocalTextureOffset() { }
		public virtual void OnCopyTextureOffsets() { }
		public virtual void OnPasteTextureOffsets() { }
		public virtual void OnInsert() { }
		protected virtual void SetTexture(string texturename) { }
		public virtual void ApplyUpperUnpegged(bool set) { }
		public virtual void ApplyLowerUnpegged(bool set) { }
		public virtual void ApplyLineFlag(string flag, string name) { }
		protected abstract void MoveTextureOffset(int offsetx, int offsety);
		protected abstract Point GetTextureOffset();
		public virtual void OnPaintSelectEnd() { }

		public bool Setup() { return this.Setup(this.level, this.extrafloor); }
		public virtual bool Setup(SectorLevel level, Effect3DFloor extrafloor)
		{
			setuponloadedtexture = 0;
			this.level = level;
			this.extrafloor = extrafloor;
			return false;
		}

		public virtual void OnSelectBegin()
		{
			mode.LockTarget();
			dragstartanglexy = mode.PickingDir.GetAngleXY();
			dragstartanglez = mode.PickingDir.GetAngleZ();
			dragorigin = pickintersect;
			startoffsetx = GetTextureOffset().X;
			startoffsety = GetTextureOffset().Y;
			prevoffsetx = GetTextureOffset().X;
			prevoffsety = GetTextureOffset().Y;
		}
		
		public virtual void OnSelectEnd()
		{
			mode.UnlockTarget();
			
			if(uvdragging)
			{
				uvdragging = false;
			}
			else
			{
				if(this.selected)
				{
					this.selected = false;
					mode.RemoveSelectedObject(this);
				}
				else
				{
					this.selected = true;
					mode.AddSelectedObject(this);
				}
			}
		}

		public virtual void OnMouseMove(MouseEventArgs e)
		{
			if(mode.PaintSelectPressed)
			{
				if (mode.PaintSelectType == this.GetType().BaseType && mode.Highlighted != this)
				{
					if (General.Interface.ShiftState ^ BuilderPlug.Me.AdditivePaintSelect)
					{
						if (!selected)
						{
							selected = true;
							mode.AddSelectedObject(this);
						}
					}
					else if (General.Interface.CtrlState)
					{
						if (selected)
						{
							selected = false;
							mode.RemoveSelectedObject(this);
						}
					}
					else
					{
						if (selected)
							mode.RemoveSelectedObject(this);
						else
							mode.AddSelectedObject(this);

						selected = !selected;
					}
				}

				return;
			}

			if(!General.Map.UDMF) return;
			
			if(uvdragging)
			{
				UpdateDragUV();
			}
			else
			{
				if(General.Actions.CheckActionActive(General.ThisAssembly, "visualselect"))
				{
					double deltaxy = mode.PickingDir.GetAngleXY() - dragstartanglexy;
					double deltaz = mode.PickingDir.GetAngleZ() - dragstartanglez;
					if((Math.Abs(deltaxy) + Math.Abs(deltaz)) > DRAG_ANGLE_TOLERANCE)
					{
						mode.PreAction(UndoGroup.TextureOffsetChange);
						mode.CreateUndo("Change texture offsets");

						uvdragging = true;
						mode.Renderer.ShowSelection = false;
						mode.Renderer.ShowHighlight = false;
						UpdateDragUV();
					}
				}
			}
		}

		public virtual void OnDelete() 
		{
			mode.CreateUndo("Delete texture");
			mode.SetActionResult("Deleted a texture.");
			SetTexture("-");

			if(mode.VisualSectorExists(level.sector))
			{
				BaseVisualSector vs = (BaseVisualSector)mode.GetVisualSector(level.sector);
				vs.UpdateSectorGeometry(false);
			}
		}
		
		public virtual void OnProcess(long deltatime)
		{
			if(!TextureLoadPending) return;
			ImageData image = General.Map.Data.GetFlatImage(setuponloadedtexture);
			if(image == null || image is UnknownImage)
			{
				setuponloadedtexture = 0;
				return;
			}
			if(!image.IsImageLoaded) return;

			setuponloadedtexture = 0;
			mode.RefreshLoadedTextureGeometry(this, Setup());
		}

		public virtual void OnTextureFloodfill()
		{
			if(BuilderPlug.Me.CopiedFlat != null)
			{
				string oldtexture = GetTextureName();
				string newtexture = BuilderPlug.Me.CopiedFlat;
				if(newtexture != oldtexture)
				{
					ImageData newtextureimage = General.Map.Data.GetFlatImage(newtexture);
					if(newtextureimage != null)
					{
						bool fillceilings = (this is VisualCeiling);
						
						if(fillceilings)
						{
							mode.CreateUndo("Flood-fill ceilings with " + newtexture);
							mode.SetActionResult("Flood-filled ceilings with " + newtexture + ".");
						}
						else
						{
							mode.CreateUndo("Flood-fill floors with " + newtexture);
							mode.SetActionResult("Flood-filled floors with " + newtexture + ".");
						}

						mode.Renderer.SetCrosshairBusy(true);
						General.Interface.RedrawDisplay();

						if(mode.IsSingleSelection)
						{
							General.Map.Map.ClearMarkedSectors(false);
						}
						else
						{
							General.Map.Map.ClearMarkedSectors(true);
							List<Sector> sectors = mode.GetSelectedSectors();
							foreach(Sector s in sectors) s.Marked = false;
						}

						HashSet<long> oldtexturehashes = new HashSet<long> { Texture.LongName, Lump.MakeLongName(oldtexture) };
						
						Tools.FloodfillFlats(this.Sector.Sector, fillceilings, oldtexturehashes, newtexture, false);

						List<Sector> changes = General.Map.Map.GetMarkedSectors(true);
						foreach(Sector s in changes)
						{
							if(mode.VisualSectorExists(s))
							{
								BaseVisualSector vs = (BaseVisualSector)mode.GetVisualSector(s);
								if(fillceilings) vs.Ceiling.Setup();
								else vs.Floor.Setup();
							}
						}

						General.Map.Data.UpdateUsedTextures();
						mode.Renderer.SetCrosshairBusy(false);
						mode.ShowTargetInfo();
					}
				}
			}
		}

		public virtual void OnTextureAlign(bool alignx, bool aligny) 
		{
			if(!General.Map.UDMF) return;

			string rest;
			if(alignx && aligny) rest = "(X and Y)";
			else if(alignx)	rest = "(X)";
			else rest = "(Y)";

			mode.CreateUndo("Auto-align textures " + rest);
			mode.SetActionResult("Auto-aligned textures " + rest + ".");

			List<VisualGeometry> selection = mode.GetSelectedSurfaces();

			foreach(VisualGeometry vg in selection) 
			{
				if(vg.GeometryType == VisualGeometryType.FLOOR || vg.GeometryType == VisualGeometryType.CEILING) 
				{
					VisualGeometry realvg;

					if (vg.GeometryType == VisualGeometryType.FLOOR)
					{
						if (((VisualFloor)vg).ExtraFloor == null)
							realvg = vg;
						else
						{
							Sector s = ((VisualFloor)vg).GetControlSector();
							BaseVisualSector vs = (BaseVisualSector)mode.GetVisualSector(s);
							realvg = vs.Floor;
						}
					}
					else
					{
						if (((VisualCeiling)vg).ExtraFloor == null)
							realvg = vg;
						else
						{
							Sector s = ((VisualCeiling)vg).GetControlSector();
							BaseVisualSector vs = (BaseVisualSector)mode.GetVisualSector(s);
							realvg = vs.Ceiling;
						}
					}

					if(realvg.GeometryType == VisualGeometryType.FLOOR)
							((VisualFloor)realvg).AlignTexture(alignx, aligny);
					else
							((VisualCeiling)realvg).AlignTexture(alignx, aligny);

					realvg.Sector.Sector.UpdateNeeded = true;
					realvg.Sector.Sector.UpdateCache();
				}
			}

			General.Map.Map.Update();
			General.Map.IsChanged = true;
			General.Interface.RefreshInfo();
		}
		
		public virtual void OnCopyProperties()
		{
			BuilderPlug.Me.CopiedSectorProps = new SectorProperties(level.sector);
			mode.SetActionResult("Copied sector properties.");
		}
		
		public virtual void OnPasteProperties(bool usecopysettings)
		{
			if(BuilderPlug.Me.CopiedSectorProps != null)
			{
				mode.CreateUndo("Paste sector properties");
				mode.SetActionResult("Pasted sector properties.");

				BuilderPlug.Me.CopiedSectorProps.Apply(new List<Sector> { level.sector }, usecopysettings);

				if(mode.VisualSectorExists(level.sector))
				{
					BaseVisualSector vs = (BaseVisualSector)mode.GetVisualSector(level.sector);
					vs.UpdateSectorGeometry(true);
				}

				mode.ShowTargetInfo();
			}
		}
		
		public virtual void OnSelectTexture()
		{
			if(General.Interface.IsActiveWindow)
			{
				string oldtexture = GetTextureName();
				string newtexture = General.Interface.BrowseFlat(General.Interface, oldtexture);
				if(newtexture != oldtexture)
				{
					mode.ApplySelectTexture(newtexture, true);
				}
			}
		}

		public virtual void ApplyTexture(string texture)
		{
			mode.CreateUndo("Change flat \"" + texture + "\"");
			SetTexture(texture);

			mode.UpdateChangedFlatSurfaces(new[] { level.sector });
		}
		
		public virtual void OnCopyTexture()
		{
			string texturename = ((General.Map.Options.UseLongTextureNames && Texture != null && Texture.UsedInMap 
				&& Path.GetFileNameWithoutExtension(Texture.Name).Length > DataManager.CLASIC_IMAGE_NAME_LENGTH) 
				? Texture.Name : GetTextureName());

			BuilderPlug.Me.CopiedFlat = texturename;
			if(General.Map.Config.MixTexturesFlats) BuilderPlug.Me.CopiedTexture = texturename;
			mode.SetActionResult("Copied flat \"" + texturename + "\".");
		}
		
		public virtual void OnPasteTexture() { }

		public virtual string GetTextureName() { return ""; }
		
		public virtual void OnEditEnd()
		{
			if(General.Interface.IsActiveWindow)
			{
				editedsectors = mode.GetSelectedSectors();

				DialogResult result = DialogResult.Cancel;
				try
				{
					General.Interface.OnEditFormValuesChanged += Interface_OnEditFormValuesChanged;
					result = General.Interface.ShowEditSectors(editedsectors);
				}
				finally
				{
					General.Interface.OnEditFormValuesChanged -= Interface_OnEditFormValuesChanged;
					editedsectors = null;
				}

				if(result == DialogResult.OK) mode.RebuildElementData();
			}
		}

		private void Interface_OnEditFormValuesChanged(object sender, EventArgs e)
		{
			if(editedsectors == null) return;
			foreach(Sector sector in editedsectors)
			{
				if(mode.VisualSectorExists(sector))
					mode.GetBaseVisualSector(sector).UpdateSectorGeometry(true);
				else
					mode.GetSectorDataEx(sector)?.Reset(true);
			}
			mode.RefreshChangedGeometryImmediately();
		}

		public virtual void OnChangeTargetHeight(int amount)
		{
			Changed = true;

			ChangeHeight(amount);

			BaseVisualSector vs;
			if(mode.VisualSectorExists(level.sector)) 
			{
				vs = (BaseVisualSector)mode.GetVisualSector(level.sector);
			} 
			else 
			{
				vs = mode.CreateBaseVisualSector(level.sector);
			}

			if(vs != null) vs.UpdateSectorGeometry(true);

			if (General.Map.UDMF)
			{
				if (mode.AllSlopeHandles.ContainsKey(level.sector))
					foreach (VisualSlope handle in mode.AllSlopeHandles[level.sector])
						handle.Changed = true;
			}
		}

		public virtual void OnChangeTargetBrightness(bool up, bool local)
		{
			mode.CreateUndo("Change sector brightness", UndoGroup.SectorBrightnessChange, Sector.Sector.FixedIndex);
			
			if(up)
				Sector.Sector.Brightness = General.Map.Config.BrightnessLevels.GetNextHigher(Sector.Sector.Brightness);
			else
				Sector.Sector.Brightness = General.Map.Config.BrightnessLevels.GetNextLower(Sector.Sector.Brightness);
			
			mode.SetActionResult("Changed sector brightness to " + Sector.Sector.Brightness + ".");

			Sector.Sector.UpdateCache();

			Sector.UpdateSectorGeometry(false);
		}

		public virtual bool OnChangeTextureOffset(int horizontal, int vertical, bool doSurfaceAngleCorrection)
		{
			if(horizontal == 0 && vertical == 0) return false;
			
			if(!General.Map.UDMF) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Floor/ceiling texture offsets cannot be changed in this map format!");
				return false;
			}

			if((General.Map.UndoRedo.NextUndo == null) || (General.Map.UndoRedo.NextUndo.TicketID != undoticket))
				undoticket = mode.CreateUndo("Change texture offsets");

			Changed = true;

			if(doSurfaceAngleCorrection)
			{
				Point p = new Point(horizontal, vertical);
				double angle = Angle2D.RadToDeg(mode.PickingDir.GetAngleXY());
				if(GeometryType == VisualGeometryType.CEILING) 
					angle += level.sector.Fields.GetValue("rotationceiling", 0.0);
				else
					angle += level.sector.Fields.GetValue("rotationfloor", 0.0);

				angle = General.ClampAngle(angle);

				if(angle > 315 || angle < 46) 
				{
				} 
				else if(angle > 225) 
				{
					vertical = p.X;
					horizontal = -p.Y;
				} 
				else if(angle > 135) 
				{
					horizontal = -p.X;
					vertical = -p.Y;
				} 
				else 
				{
					vertical = -p.X;
					horizontal = p.Y;
				}
			}

			MoveTextureOffset(-horizontal, -vertical);

			BaseVisualSector vs;
			if(mode.VisualSectorExists(level.sector))
			{
				vs = (BaseVisualSector)mode.GetVisualSector(level.sector);
			}
			else
			{
				vs = mode.CreateBaseVisualSector(level.sector);
			}

			if(vs != null) vs.UpdateSectorGeometry(false);

			return true;
		}

		public virtual void OnChangeTextureRotation(double angle) 
		{
			if(!General.Map.UDMF) return;

			if((General.Map.UndoRedo.NextUndo == null) || (General.Map.UndoRedo.NextUndo.TicketID != undoticket))
				undoticket = mode.CreateUndo("Change texture rotation");

			string key = (GeometryType == VisualGeometryType.FLOOR ? "rotationfloor" : "rotationceiling");
			mode.SetActionResult( (GeometryType == VisualGeometryType.FLOOR ? "Floor" : "Ceiling") + " rotation changed to " + angle);

			Sector s = GetControlSector();
			s.Fields.BeforeFieldsChange();
			UniFields.SetFloat(s.Fields, key, angle, 0.0);

			Changed = true;

			BaseVisualSector vs;
			if(mode.VisualSectorExists(level.sector))
			{
				vs = (BaseVisualSector)mode.GetVisualSector(level.sector);
			}
			else
			{
				vs = mode.CreateBaseVisualSector(level.sector);
			}

			if(vs != null) vs.UpdateSectorGeometry(false);
		}

		public virtual void OnChangeScale(int incrementX, int incrementY) 
		{
			if(!General.Map.UDMF || !Texture.IsImageLoaded) return;

			Changed = true;

			if((General.Map.UndoRedo.NextUndo == null) || (General.Map.UndoRedo.NextUndo.TicketID != undoticket))
				undoticket = mode.CreateUndo("Change texture scale");

			double angle = Angle2D.RadToDeg(mode.PickingDir.GetAngleXY());
			if(GeometryType == VisualGeometryType.CEILING) angle += level.sector.Fields.GetValue("rotationceiling", 0.0);
			else angle += level.sector.Fields.GetValue("rotationfloor", 0.0);
			angle = General.ClampAngle(angle);

			if(angle > 315 || angle < 46)
			{
				ChangeTextureScale(incrementX, incrementY);
			}
			else if(angle > 225)
			{
				ChangeTextureScale(incrementY, incrementX);
			}
			else if(angle > 135)
			{
				ChangeTextureScale(incrementX, incrementY);
			}
			else
			{
				ChangeTextureScale(incrementY, incrementX);
			}

			BaseVisualSector vs;
			if(mode.VisualSectorExists(level.sector))
			{
				vs = (BaseVisualSector)mode.GetVisualSector(level.sector);
			}
			else
			{
				vs = mode.CreateBaseVisualSector(level.sector);
			}

			if(vs != null) vs.UpdateSectorGeometry(false);
		}

		public virtual void OnPaintSelectBegin()
		{
			mode.PaintSelectType = this.GetType().BaseType;

			if (General.Interface.ShiftState ^ BuilderPlug.Me.AdditivePaintSelect)
			{
				if (!selected)
				{
					selected = true;
					mode.AddSelectedObject(this);
				}
			}
			else if (General.Interface.CtrlState)
			{
				if (selected)
				{
					selected = false;
					mode.RemoveSelectedObject(this);
				}
			}
			else
			{
				if (selected)
					mode.RemoveSelectedObject(this);
				else
					mode.AddSelectedObject(this);

				selected = !selected;
			}
		}
		
		#endregion
	}
}
