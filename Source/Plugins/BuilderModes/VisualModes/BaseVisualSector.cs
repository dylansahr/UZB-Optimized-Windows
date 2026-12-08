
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
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.VisualModes;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal class BaseVisualSector : VisualSector
	{
		#region ================== Constants

		#endregion

		#region ================== Variables
		
		private readonly BaseVisualMode mode;

		private VisualFloor floor;
		private VisualCeiling ceiling;
		private List<VisualFloor> extrafloors;
		private List<VisualCeiling> extraceilings;
		private readonly List<VisualFloor> extrabackfloors;
		private readonly List<VisualCeiling> extrabackceilings;
		private Dictionary<Sidedef, VisualSidedefParts> sides;
		
		private bool changed;
		private long scriptgeometryversion;
		
		private bool isupdating;

		#endregion

		#region ================== Properties
		
		public VisualFloor Floor { get { return floor; } }
		public VisualCeiling Ceiling { get { return ceiling; } }
		public List<VisualFloor> ExtraFloors { get { return extrafloors; } }
		public List<VisualCeiling> ExtraCeilings { get { return extraceilings; } }
		public List<VisualFloor> ExtraBackFloors { get { return extrabackfloors; } }
		public List<VisualCeiling> ExtraBackCeilings { get { return extrabackceilings; } }
		public Dictionary<Sidedef, VisualSidedefParts> Sides { get { return sides; } }
		public bool Changed { get { return changed; } set { changed |= value; } }
		
		#endregion

		#region ================== Constructor / Disposer

		public BaseVisualSector(BaseVisualMode mode, Sector s) : base(s)
		{
			this.mode = mode;
			this.extrafloors = new List<VisualFloor>(2);
			this.extraceilings = new List<VisualCeiling>(2);
			this.extrabackfloors = new List<VisualFloor>(2);
			this.extrabackceilings = new List<VisualCeiling>(2);
			this.sides = new Dictionary<Sidedef, VisualSidedefParts>(s.Sidedefs.Count);
			
			Rebuild();
			
			GC.SuppressFinalize(this);
		}

		public override void Dispose()
		{
			if(!IsDisposed)
			{
				sides = null;
				floor = null;
				ceiling = null;
				extrafloors = null;
				extraceilings = null;
				
				base.Dispose();
			}
		}

		#endregion

		#region ================== Methods
		
		public SectorData GetSectorData()
		{
			return mode.GetSectorData(this.Sector);
		}
		
		override public void UpdateSectorGeometry(bool includeneighbours)
		{
			if(isupdating) return;
				
			isupdating = true;
			changed = true;
			
			SectorData data = mode.GetSectorDataEx(this.Sector);
			if(data != null)
			{
				data.Reset(false);

				foreach(KeyValuePair<Sector, bool> s in data.UpdateAlso)
				{
					SectorData other = mode.GetSectorDataEx(s.Key);
					if(other != null) other.Reset(s.Value);
				}
			}
			
			mode.UpdateVisualThingsInSector(this.Sector, false);

			if(includeneighbours)
			{
				foreach(Sidedef sd in this.Sector.Sidedefs)
				{
					if(sd.Other != null)
					{
						if(mode.VisualSectorExists(sd.Other.Sector))
						{
							BaseVisualSector vs = (BaseVisualSector)mode.GetVisualSector(sd.Other.Sector);
							SectorData other = mode.GetSectorDataEx(sd.Other.Sector);

							if(other != null)
							{
								other.Reset(other.UpdateAlso.Count > 0 ? true : false);
							}

							vs.Changed = true;
						}
					}
				}
			}

			Sector.UpdateFogColor();
			isupdating = false;
		}

		override public void UpdateSectorData() 
		{
			SectorData data = GetSectorData();
			data.UpdateForced();

			Rebuild();

			mode.UpdateVisualThingsInSector(this.Sector, true);
		}
		
		internal void RefreshAfterScript()
		{
			if(scriptgeometryversion != mode.ScriptGeometryVersion) Rebuild();
		}

		public void Rebuild()
		{
			long rebuildstart = Clock.CurrentTime;
			Dictionary<Sidedef, VisualSidedefParts> oldsides = sides ?? new Dictionary<Sidedef, VisualSidedefParts>(1);

			base.ClearGeometry();
			
			SectorData data = GetSectorData();
			if(!data.Updated) data.Update();
			long dataready = Clock.CurrentTime;
			
			floor = (floor ?? new VisualFloor(mode, this));
			if(floor.Setup(data.Floor, null)) AddGeometry(floor);
			
			ceiling = (ceiling ?? new VisualCeiling(mode, this));
			if(ceiling.Setup(data.Ceiling, null)) AddGeometry(ceiling);
			long planesready = Clock.CurrentTime;
			
			for(int i = 0; i < data.ExtraFloors.Count; i++)
			{
				Effect3DFloor ef = data.ExtraFloors[i];
				bool floorRequired = ef.VavoomType;
				bool ceilingRequired = ef.VavoomType;

				if(ef.VavoomType || !ef.IgnoreBottomHeight) 
				{
					if(!ef.VavoomType) 
					{
						if(ef.Ceiling.plane.GetInverted().Normal != floor.Level.plane.Normal
							|| ef.Ceiling.plane.Normal != ceiling.Level.plane.Normal) 
						{
							floorRequired = Check3dFloorPlane(floor.Vertices, ceiling.Vertices, ef.Ceiling.plane);
						
						} 
						else if(-floor.Level.plane.Offset < ef.Ceiling.plane.Offset
							&& ceiling.Level.plane.Offset > ef.Ceiling.plane.Offset) 
						{
							floorRequired = true;
						}
					}

					if(floorRequired && ef.Ceiling.sector.IsDisposed == false) 
					{
						VisualFloor vf = (i < extrafloors.Count) ? extrafloors[i] : new VisualFloor(mode, this);
						if(vf.Setup(ef.Ceiling, ef)) 
						{
							base.AddGeometry(vf);

							if(!ef.VavoomType && ef.RenderInside) 
							{
								VisualFloor vfb = (i < extrabackfloors.Count) ? extrabackfloors[i] : new VisualFloor(mode, this);
								if(vfb.Setup(ef.Ceiling, ef, true)) base.AddGeometry(vfb);
								if(i >= extrabackfloors.Count) extrabackfloors.Add(vfb);
							}
						}
						if(i >= extrafloors.Count) extrafloors.Add(vf);
					}
				}

				if(!ef.VavoomType) 
				{
					if(ef.Floor.plane.GetInverted().Normal != ceiling.Level.plane.Normal
						|| ef.Floor.plane.Normal != floor.Level.plane.Normal) 
					{
						ceilingRequired = Check3dFloorPlane(floor.Vertices, ceiling.Vertices, ef.Floor.plane);
					
					}
					else if(ceiling.Level.plane.Offset > -ef.Floor.plane.Offset
						&& floor.Level.plane.Offset > ef.Floor.plane.Offset) 
					{
						ceilingRequired = true;
					}
				}

				if(ceilingRequired && ef.Floor.sector.IsDisposed == false) 
				{
					VisualCeiling vc = (i < extraceilings.Count) ? extraceilings[i] : new VisualCeiling(mode, this);
					if(vc.Setup(ef.Floor, ef)) 
					{
						base.AddGeometry(vc);

						if(!ef.VavoomType && (ef.RenderInside || ef.IgnoreBottomHeight)) 
						{
							VisualCeiling vcb = (i < extrabackceilings.Count) ? extrabackceilings[i] : new VisualCeiling(mode, this);
							if(vcb.Setup(ef.Floor, ef, true)) base.AddGeometry(vcb);
							if(i >= extrabackceilings.Count) extrabackceilings.Add(vcb);
						}
					}
					if(i >= extraceilings.Count) extraceilings.Add(vc);
				}
			}
			long extrafloorsready = Clock.CurrentTime;

			sides = new Dictionary<Sidedef, VisualSidedefParts>(base.Sector.Sidedefs.Count);
			foreach(Sidedef sd in base.Sector.Sidedefs)
			{
				VisualSidedefParts parts;
				if(!oldsides.TryGetValue(sd, out parts)) parts = new VisualSidedefParts();
				BuildSidedefGeometry(sd, parts, data);
			}
			
			changed = false;
			scriptgeometryversion = mode.ScriptGeometryVersion;

			long total = Clock.CurrentTime - rebuildstart;
			if(total >= 50)
			{
				General.WriteLogLine("Slow visual sector details: sector " + Sector.Index + ", data "
					+ (dataready - rebuildstart) + " ms, floor/ceiling " + (planesready - dataready)
					+ " ms, 3D floors " + (extrafloorsready - planesready) + " ms, built sides "
					+ (Clock.CurrentTime - extrafloorsready) + " ms; " + sides.Count
					+ " built of " + Sector.Sidedefs.Count + " sides, "
					+ data.ExtraFloors.Count + " 3D floors");
			}
		}

		private void BuildSidedefGeometry(Sidedef sd, VisualSidedefParts parts, SectorData data)
		{
			if(sd.Other != null && sd.Line.IsFlagSet(General.Map.Config.DoubleSidedFlag))
			{
				VisualUpper vu = parts.upper ?? new VisualUpper(mode, this, sd);
				if(vu.Setup()) base.AddGeometry(vu);

				VisualLower vl = parts.lower ?? new VisualLower(mode, this, sd);
				if(vl.Setup()) base.AddGeometry(vl);

				VisualMiddleDouble vm = parts.middledouble ?? new VisualMiddleDouble(mode, this, sd);
				if(vm.Setup()) base.AddGeometry(vm);

				VisualFogBoundary vb = parts.fogboundary ?? new VisualFogBoundary(mode, this, sd);
				if(vb.Setup())
				{
					vm.FogFactor = 0;
					base.AddGeometry(vb);
				}

				SectorData osd = mode.GetSectorData(sd.Other.Sector);
				if(!osd.Updated) osd.Update();
				List<VisualMiddle3D> middles = parts.middle3d ?? new List<VisualMiddle3D>(osd.ExtraFloors.Count);
				for(int i = 0; i < osd.ExtraFloors.Count; i++)
				{
					Effect3DFloor ef = osd.ExtraFloors[i];
					if(!ef.VavoomType && ef.IgnoreBottomHeight) continue;

					VisualMiddle3D vm3 = (i < middles.Count) ? middles[i] : new VisualMiddle3D(mode, this, sd);
					if(vm3.Setup(ef)) base.AddGeometry(vm3);
					if(i >= middles.Count) middles.Add(vm3);
				}

				List<VisualMiddleBack> middlebacks = parts.middleback ?? new List<VisualMiddleBack>();
				middlebacks.Clear();
				for(int i = 0; i < data.ExtraFloors.Count; i++)
				{
					Effect3DFloor ef = data.ExtraFloors[i];
					if(!ef.VavoomType && ef.RenderInside && !ef.IgnoreBottomHeight)
					{
						VisualMiddleBack vms = new VisualMiddleBack(mode, this, sd);
						if(vms.Setup(ef)) base.AddGeometry(vms);
						middlebacks.Add(vms);
					}
				}

				sides.Add(sd, new VisualSidedefParts(vu, vl, vm, vb, middles, middlebacks));
			}
			else
			{
				VisualMiddleSingle vm = parts.middlesingle ?? new VisualMiddleSingle(mode, this, sd);
				if(vm.Setup()) base.AddGeometry(vm);
				sides.Add(sd, new VisualSidedefParts(vm));
			}
			mode.CompleteSidedefRefresh(sd);
		}

		public override bool SidedefGeometryReady(Sidedef sd)
		{
			return sides != null && sd != null && sides.ContainsKey(sd) && !mode.HasPendingSidedefRefresh(sd);
		}

		public override void PrepareSidedefGeometry(Sidedef sd)
		{
			if(IsDisposed || sd == null || sd.IsDisposed || sd.Sector != Sector || SidedefGeometryReady(sd)) return;
			if(sides.ContainsKey(sd))
			{
				RefreshSidedefGeometry(sd);
				return;
			}

			long start = Clock.CurrentTime;
			SectorData data = GetSectorData();
			if(!data.Updated) data.Update();
			long dataready = Clock.CurrentTime;
			BuildSidedefGeometry(sd, new VisualSidedefParts(), data);
			long elapsed = Clock.CurrentTime - start;
			if(elapsed >= 25)
				General.WriteLogLine("Slow Visual Mode sidedef build: sidedef " + sd.Index + " in sector "
					+ Sector.Index + " took " + elapsed + " ms (sector data " + (dataready - start)
					+ " ms, wall parts " + (Clock.CurrentTime - dataready) + " ms, two-sided "
					+ (sd.Other != null) + ", local 3D floors " + data.ExtraFloors.Count + ")");
		}

		internal bool IsCurrentTextureSurface(VisualGeometry geometry)
		{
			if(IsDisposed || geometry == null) return false;
			BaseVisualGeometrySector flat = geometry as BaseVisualGeometrySector;
			if(flat != null)
			{
				if(flat.ExtraFloor != null && !GetSectorData().ExtraFloors.Contains(flat.ExtraFloor)) return false;
				return object.ReferenceEquals(flat, floor) || object.ReferenceEquals(flat, ceiling)
					|| (flat is VisualFloor && (extrafloors.Contains((VisualFloor)flat) || extrabackfloors.Contains((VisualFloor)flat)))
					|| (flat is VisualCeiling && (extraceilings.Contains((VisualCeiling)flat) || extrabackceilings.Contains((VisualCeiling)flat)));
			}

			if(geometry.Sidedef == null || geometry.Sidedef.IsDisposed) return false;
			VisualSidedefParts parts;
			if(!sides.TryGetValue(geometry.Sidedef, out parts)) return false;
			VisualMiddle3D fof = geometry as VisualMiddle3D;
			if(fof != null)
			{
				Sector effectsector = fof is VisualMiddleBack ? Sector : geometry.Sidedef.Other?.Sector;
				if(effectsector == null || !mode.GetSectorData(effectsector).ExtraFloors.Contains(fof.ExtraFloor)) return false;
				return (fof is VisualMiddleBack && parts.middleback != null && parts.middleback.Contains((VisualMiddleBack)fof))
					|| (parts.middle3d != null && parts.middle3d.Contains(fof));
			}
			return object.ReferenceEquals(geometry, parts.upper) || object.ReferenceEquals(geometry, parts.lower)
				|| object.ReferenceEquals(geometry, parts.middledouble) || object.ReferenceEquals(geometry, parts.middlesingle);
		}

		public void RefreshSidedefGeometry(Sidedef sd)
		{
			if(IsDisposed || sd == null || sd.IsDisposed || sd.Sector != Sector) return;

			VisualSidedefParts parts;
			if(!sides.TryGetValue(sd, out parts))
			{
				PrepareSidedefGeometry(sd);
				return;
			}

			base.RemoveSidedefGeometry(sd);
			sides.Remove(sd);
			SectorData data = GetSectorData();
			if(!data.Updated) data.Update();
			BuildSidedefGeometry(sd, parts, data);
		}

		public void PrepareAllSidedefGeometry()
		{
			foreach(Sidedef sd in Sector.Sidedefs) PrepareSidedefGeometry(sd);
		}
		
		public VisualSidedefParts GetSidedefParts(Sidedef sd)
		{
			return (sides.ContainsKey(sd) ? sides[sd] : new VisualSidedefParts());
		}

		private static bool Check3dFloorPlane(WorldVertex[] floorverts, WorldVertex[] ceilingverts, Plane plane) 
		{
			bool show = false;

			for(int c = 0; c < floorverts.Length; c++) 
			{
				if(plane.GetZ(new Vector2D(floorverts[c].x, floorverts[c].y)) > Math.Round(floorverts[c].z, 3)) 
				{
					show = true;
					break;
				}
			}

			if(!show) return false;

			for(int c = 0; c < ceilingverts.Length; c++) 
			{
				if(plane.GetZ(new Vector2D(ceilingverts[c].x, ceilingverts[c].y)) < Math.Round(ceilingverts[c].z, 3))
					return true;
			}

			return false;
		}
		
		#endregion
	}
}
