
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
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Geometry;
using System.Drawing;
using CodeImp.DoomBuilder.Rendering;
using System.Collections.ObjectModel;

#endregion

namespace CodeImp.DoomBuilder.Map
{
	public enum SectorFogMode
	{
		NONE,
		CLASSIC,
		FOGDENSITY,
		OUTSIDEFOGDENSITY,
		FADE
	}

	public sealed class Sector : SelectableElement, IMultiTaggedMapElement
	{
		#region ================== Variables

		private MapSet map;

		private LinkedListNode<Sector> selecteditem;

		private LinkedList<Sidedef> sidedefs;

		private int fixedindex;
		private int floorheight;
		private int ceilheight;
		private string floortexname;
		private string ceiltexname;
		private long longfloortexname;
		private long longceiltexname;
		private int effect;
		private List<int> tags;
		private int brightness;

		private Dictionary<string, bool> flags;

		private Sector clone;
		private int serializedindex;

		private bool updateneeded;
		private bool triangulationneeded;
		private RectangleF bbox;
		private Triangulation triangles;
		private FlatVertex[] flatvertices;
		private ReadOnlyCollection<LabelPositionInfo> labels;
		private readonly SurfaceEntryCollection surfaceentries;

		private Color4 fogcolor;
		private SectorFogMode fogmode;
        private int lastProcessed;

		private Vector3D floorslope;
		private double flooroffset;
		private Vector3D ceilslope;
		private double ceiloffset;

		#endregion

		#region ================== Properties

		public MapSet Map { get { return map; } }
		public ICollection<Sidedef> Sidedefs { get { return sidedefs; } }

		/// <summary>
		/// An unique index that does not change when other sectors are removed.
		/// </summary>
		public int FixedIndex { get { return fixedindex; } }
		public int FloorHeight { get { return floorheight; } set { BeforePropsChange(); floorheight = value; } }
		public int CeilHeight { get { return ceilheight; } set { BeforePropsChange(); ceilheight = value; } }
		public string FloorTexture { get { return floortexname; } }
		public string CeilTexture { get { return ceiltexname; } }
		public long LongFloorTexture { get { return longfloortexname; } }
		public long LongCeilTexture { get { return longceiltexname; } }
		public bool HasSkyCeiling { get { return ceiltexname == General.Map.Config.SkyFlatName; } }
		public bool HasSkyFloor { get { return floortexname == General.Map.Config.SkyFlatName; } }

		internal Dictionary<string, bool> Flags { get { return flags; } }
		public int Effect { get { return effect; } set { BeforePropsChange(); effect = value; } }
		public int Tag { get { return tags[0]; } set { BeforePropsChange(); tags[0] = value; if((value < General.Map.FormatInterface.MinTag) || (value > General.Map.FormatInterface.MaxTag)) throw new ArgumentOutOfRangeException("Tag", "Invalid tag number"); } }
		public List<int> Tags { get { return tags; } set { BeforePropsChange(); tags = value; } }
		public int Brightness { get { return brightness; } set { BeforePropsChange(); brightness = value; updateneeded = true; } }
		public bool UpdateNeeded { get { return updateneeded; } set { updateneeded |= value; triangulationneeded |= value; } }
		public RectangleF BBox { get { return bbox; } }
		internal Sector Clone { get { return clone; } set { clone = value; } }
		internal int SerializedIndex { get { return serializedindex; } set { serializedindex = value; } }
		public Triangulation Triangles { get { return triangles; } }
		public FlatVertex[] FlatVertices { get { return flatvertices; } }
		public ReadOnlyCollection<LabelPositionInfo> Labels { get { return labels; } }

		public Color4 FogColor { get { return fogcolor; } }
		public SectorFogMode FogMode { get { return fogmode; } }
        public double Desaturation
        {
            get
            {
                UniFields customfields = Fields;
                if(IsDisposed || customfields == null || General.Map == null || !General.Map.UDMF)
                    return 0.0;

                UniValue field;
                if(!customfields.TryGetValue("desaturation", out field) || field == null || field.Value == null)
                    return 0.0;

                if(field.Value is double) return (double)field.Value;
                if(field.Value is int) return (int)field.Value;
                return 0.0;
            }
        }

		public Vector3D FloorSlope { get { return floorslope; } set { BeforePropsChange(); floorslope = value; updateneeded = true; } }
		public double FloorSlopeOffset { get { return flooroffset; } set { BeforePropsChange(); flooroffset = value; updateneeded = true; } }
		public Vector3D CeilSlope { get { return ceilslope; } set { BeforePropsChange(); ceilslope = value; updateneeded = true; } }
		public double CeilSlopeOffset { get { return ceiloffset; } set { BeforePropsChange(); ceiloffset = value; updateneeded = true; } }
        internal int LastProcessed { get { return lastProcessed; } set { lastProcessed = value; } }

		#endregion

		#region ================== Constructor / Disposer

		internal Sector(MapSet map, int listindex, int index)
		{
			this.elementtype = MapElementType.SECTOR;
			this.map = map;
			this.listindex = listindex;
			this.sidedefs = new LinkedList<Sidedef>();
			this.fixedindex = index;
			this.floortexname = "-";
			this.ceiltexname = "-";
			this.longfloortexname = MapSet.EmptyLongName;
			this.longceiltexname = MapSet.EmptyLongName;
			this.flags = new Dictionary<string, bool>(StringComparer.Ordinal);
			this.tags = new List<int> { 0 };
			this.updateneeded = true;
			this.triangulationneeded = true;
			this.triangles = new Triangulation();
			this.surfaceentries = new SurfaceEntryCollection();

			if(map == General.Map.Map)
				General.Map.UndoRedo.RecAddSector(this);

			GC.SuppressFinalize(this);
		}

		public override void Dispose()
		{
			if(!isdisposed)
			{
				isdisposed = true;

				if(map.AutoRemove)
					foreach(Sidedef sd in sidedefs) sd.Dispose();
				else
					foreach(Sidedef sd in sidedefs) sd.SetSectorP(null);

				if(map == General.Map.Map)
					General.Map.UndoRedo.RecRemSector(this);

				map.RemoveSector(listindex);

				map.AddSectorIndexHole(fixedindex);

				General.Map.CRenderer2D?.Surfaces.FreeSurfaces(surfaceentries);

				sidedefs = null;
				map = null;

				isdisposed = false;

				base.Dispose();
			}
		}

		#endregion

		#region ================== Management

		protected override void BeforePropsChange()
		{
			if(map == General.Map.Map)
				General.Map.UndoRedo.RecPrpSector(this);
		}

		new internal void ReadWrite(IReadWriteStream s)
		{
			if(!s.IsWriting)
			{
				BeforePropsChange();
				updateneeded = true;
			}

			base.ReadWrite(s);

			if(s.IsWriting)
			{
				s.wInt(flags.Count);

				foreach(KeyValuePair<string, bool> f in flags)
				{
					s.wString(f.Key);
					s.wBool(f.Value);
				}
			}
			else
			{
				int c; s.rInt(out c);

				flags = new Dictionary<string, bool>(c, StringComparer.Ordinal);
				for(int i = 0; i < c; i++)
				{
					string t; s.rString(out t);
					bool b; s.rBool(out b);
					flags.Add(t, b);
				}
			}

			s.rwInt(ref fixedindex);
			s.rwInt(ref floorheight);
			s.rwInt(ref ceilheight);
			s.rwString(ref floortexname);
			s.rwString(ref ceiltexname);
			s.rwLong(ref longfloortexname);
			s.rwLong(ref longceiltexname);
			s.rwInt(ref effect);
			s.rwInt(ref brightness);

			if(s.IsWriting)
			{
				s.wInt(tags.Count);
				foreach(int tag in tags) s.wInt(tag);
			}
			else
			{
				int c;
				s.rInt(out c);
				tags = new List<int>(c);
				for(int i = 0; i < c; i++)
				{
					int t;
					s.rInt(out t);
					tags.Add(t);
				}
			}

			s.rwDouble(ref flooroffset);
			s.rwVector3D(ref floorslope);
			s.rwDouble(ref ceiloffset);
			s.rwVector3D(ref ceilslope);
		}

		internal void PostDeserialize(MapSet map)
		{
			triangles.PostDeserialize(map);
			updateneeded = true;
			triangulationneeded = true;
		}

		public void CopyPropertiesTo(Sector s)
		{
			s.BeforePropsChange();

			s.ceilheight = ceilheight;
			s.ceiltexname = ceiltexname;
			s.longceiltexname = longceiltexname;
			s.floorheight = floorheight;
			s.floortexname = floortexname;
			s.longfloortexname = longfloortexname;
			s.effect = effect;
			s.tags = new List<int>(tags);
			s.flags = new Dictionary<string, bool>(flags);
			s.brightness = brightness;
			s.flooroffset = flooroffset;
			s.floorslope = floorslope;
			s.ceiloffset = ceiloffset;
			s.ceilslope = ceilslope;
			s.updateneeded = true;
			base.CopyPropertiesTo(s);
		}

		internal LinkedListNode<Sidedef> AttachSidedefP(Sidedef sd)
		{
			updateneeded = true;
			triangulationneeded = true;
			return sidedefs.AddLast(sd);
		}

		internal void DetachSidedefP(LinkedListNode<Sidedef> l)
		{
			if(!isdisposed)
			{
				updateneeded = true;
				triangulationneeded = true;
				sidedefs.Remove(l);

				if((sidedefs.Count == 0) && map.AutoRemove)
				{
					this.Dispose();
				}
			}
		}

		internal void Triangulate()
		{
			if(updateneeded)
			{
				if(triangulationneeded || (triangles == null))
				{
					triangles = Triangulation.Create(this);
					triangulationneeded = false;
					updateneeded = true;

					labels = Array.AsReadOnly(Tools.FindLabelPositions(this).ToArray());

					if(triangles.Vertices.Count != surfaceentries.totalvertices)
						General.Map.CRenderer2D.Surfaces.FreeSurfaces(surfaceentries);
				}
			}
		}

		internal void CreateSurfaces()
		{
			if(updateneeded)
			{
				int brightint = General.Map.Renderer2D.CalculateBrightness(brightness);

				flatvertices = new FlatVertex[triangles.Vertices.Count];
				for(int i = 0; i < triangles.Vertices.Count; i++)
				{
					flatvertices[i].x = (float)triangles.Vertices[i].x;
					flatvertices[i].y = (float)triangles.Vertices[i].y;
					flatvertices[i].z = 1.0f;
					flatvertices[i].c = brightint;
                    flatvertices[i].u = flatvertices[i].x;
                    flatvertices[i].v = flatvertices[i].y;
                }

				bbox = CreateBBox();

				SurfaceUpdate updateinfo = new SurfaceUpdate(flatvertices.Length, true, true);
				flatvertices.CopyTo(updateinfo.floorvertices, 0);
				General.Plugins.OnSectorFloorSurfaceUpdate(this, ref updateinfo.floorvertices);
				flatvertices.CopyTo(updateinfo.ceilvertices, 0);
				General.Plugins.OnSectorCeilingSurfaceUpdate(this, ref updateinfo.ceilvertices);
				updateinfo.floortexture = longfloortexname;
				updateinfo.ceiltexture = longceiltexname;
				updateinfo.hidden = IsFlagSet("hidden");
				updateinfo.desaturation = this.Desaturation;

                General.Map.CRenderer2D.Surfaces.UpdateSurfaces(surfaceentries, updateinfo);

				updateneeded = false;
			}
		}

		public void UpdateFloorSurface()
		{
            if (flatvertices == null) return;

			SurfaceUpdate updateinfo = new SurfaceUpdate(flatvertices.Length, true, false);
			flatvertices.CopyTo(updateinfo.floorvertices, 0);
			General.Plugins.OnSectorFloorSurfaceUpdate(this, ref updateinfo.floorvertices);
			updateinfo.floortexture = longfloortexname;
			updateinfo.hidden = IsFlagSet("hidden");
			updateinfo.desaturation = this.Desaturation;

			General.Map.CRenderer2D.Surfaces.UpdateSurfaces(surfaceentries, updateinfo);
			General.Map.CRenderer2D.Surfaces.UnlockBuffers();
		}

		public void UpdateCeilingSurface()
		{
			if(flatvertices == null) return;

			SurfaceUpdate updateinfo = new SurfaceUpdate(flatvertices.Length, false, true);
			flatvertices.CopyTo(updateinfo.ceilvertices, 0);
			General.Plugins.OnSectorCeilingSurfaceUpdate(this, ref updateinfo.ceilvertices);
			updateinfo.ceiltexture = longceiltexname;
			updateinfo.hidden = IsFlagSet("hidden");
			updateinfo.desaturation = this.Desaturation;

			General.Map.CRenderer2D.Surfaces.UpdateSurfaces(surfaceentries, updateinfo);
			General.Map.CRenderer2D.Surfaces.UnlockBuffers();
		}

		public void UpdateCache()
		{
			if(updateneeded)
			{
				Triangulate();

				CreateSurfaces();

				General.Map.CRenderer2D.Surfaces.UnlockBuffers();
			}
		}

		protected override void DoSelect()
		{
			base.DoSelect();
			selecteditem = map.SelectedSectors.AddLast(this);
		}

		protected override void DoUnselect()
		{
			base.DoUnselect();
			if(selecteditem.List != null) selecteditem.List.Remove(selecteditem);
			selecteditem = null;
		}

		internal void TranslateFromUDMF()
		{
			bool isvirtual = this.Fields.ContainsKey(MapSet.VirtualSectorField);
			this.Fields.Clear();
			if(isvirtual) this.Fields.Add(MapSet.VirtualSectorField, MapSet.VirtualSectorValue);
			this.Flags.Clear();
			this.fogmode = SectorFogMode.NONE;

			floorslope = new Vector3D();
			flooroffset = 0;
			ceilslope = new Vector3D();
			ceiloffset = 0;
		}

		#endregion

		#region ================== Methods

		public bool IsFlagSet(string flagname)
		{
			return flags.ContainsKey(flagname) && flags[flagname];
		}

		public void SetFlag(string flagname, bool value)
		{
			if(!flags.ContainsKey(flagname) || (IsFlagSet(flagname) != value))
			{
				BeforePropsChange();

				flags[flagname] = value;

				if(flagname == "hidden")
					updateneeded = true;
			}
		}

		public Dictionary<string, bool> GetFlags()
		{
			return new Dictionary<string, bool>(flags);
		}

		public HashSet<string> GetEnabledFlags()
		{
			HashSet<string> result = new HashSet<string>();
			foreach(KeyValuePair<string, bool> group in flags)
				if(group.Value) result.Add(group.Key);
			return result;
		}

		public void ClearFlags()
		{
			BeforePropsChange();
			flags.Clear();
		}

		public bool Intersect(Vector2D p) { return Intersect(p, true); }
		public bool Intersect(Vector2D p, bool countontopastrue)
		{
			if(p.x < bbox.Left || p.x > bbox.Right || p.y < bbox.Top || p.y > bbox.Bottom) return false;

			uint c = 0;
			Vector2D v1, v2;
			bool selfreferencing = true;

			foreach(Sidedef sd in sidedefs)
			{
				v1 = sd.Line.Start.Position;
				v2 = sd.Line.End.Position;

				if(p == v1 || p == v2) return countontopastrue;

				if (sd.Other == null || (sd.Other != null && sd.Other.Sector != this))
					selfreferencing = false;

				if(v1.y != v2.y
				  && p.y >  (v1.y < v2.y ? v1.y : v2.y)
				  && p.y <= (v1.y > v2.y ? v1.y : v2.y)
				  && (p.x < (v1.x < v2.x ? v1.x : v2.x) || (p.x <= (v1.x > v2.x ? v1.x : v2.x)
						&& (v1.x == v2.x || p.x <= ((p.y - v1.y) * (v2.x - v1.x) / (v2.y - v1.y) + v1.x)))))
					c++;
			}

			if (!selfreferencing)
				return (c % 2 != 0);
			else
				return (c % 2 == 0);
		}

		private RectangleF CreateBBox()
		{
			if(sidedefs.Count == 0) return new RectangleF();

			double left = double.MaxValue;
			double top = double.MaxValue;
			double right = double.MinValue;
			double bottom = double.MinValue;

			HashSet<Vertex> processed = new HashSet<Vertex>();

			foreach(Sidedef s in sidedefs)
			{
				if(!processed.Contains(s.Line.Start))
				{
					if(s.Line.Start.Position.x < left) left = s.Line.Start.Position.x;
					if(s.Line.Start.Position.x > right) right = s.Line.Start.Position.x;
					if(s.Line.Start.Position.y < top) top = s.Line.Start.Position.y;
					if(s.Line.Start.Position.y > bottom) bottom = s.Line.Start.Position.y;
					processed.Add(s.Line.Start);
				}

				if(!processed.Contains(s.Line.End))
				{
					if(s.Line.End.Position.x < left) left = s.Line.End.Position.x;
					if(s.Line.End.Position.x > right) right = s.Line.End.Position.x;
					if(s.Line.End.Position.y < top) top = s.Line.End.Position.y;
					if(s.Line.End.Position.y > bottom) bottom = s.Line.End.Position.y;
					processed.Add(s.Line.End);
				}
			}

			return new RectangleF((float)left, (float)top, (float)(right - left), (float)(bottom - top));
		}

		public void UpdateBBox()
		{
			bbox = CreateBBox();
		}

		public void Join(Sector other)
		{
			if(sidedefs.Count > 0)
			{
				while(sidedefs != null)
					sidedefs.First.Value.SetSector(other);
			}
			else
			{
				this.Dispose();
			}

			General.Map.IsChanged = true;
		}

		public static Geometry.Plane GetFloorPlane(Sector s)
		{
			if(General.Map.UDMF)
			{
				if(s.FloorSlope.GetLengthSq() > 0 && !double.IsNaN(s.FloorSlopeOffset / s.FloorSlope.z))
					return new Geometry.Plane(s.FloorSlope, s.FloorSlopeOffset);

				if(s.sidedefs.Count == 3)
				{
					Geometry.Plane floor = new Geometry.Plane(new Vector3D(0, 0, 1), -s.FloorHeight);
					Vector3D[] verts = new Vector3D[3];
					bool sloped = false;
					int index = 0;

					foreach(Sidedef sd in s.Sidedefs)
					{
						Vertex v = sd.IsFront ? sd.Line.End : sd.Line.Start;

						verts[index] = new Vector3D(v.Position);

						if(!double.IsNaN(v.ZFloor))
						{
							verts[index].z = v.ZFloor;
							sloped = true;
						}
						else
						{
							verts[index].z = floor.GetZ(v.Position);
						}

						index++;
					}

					if(sloped)
						return new Geometry.Plane(verts[0], verts[1], verts[2], true);
				}
			}

			foreach(Sidedef side in s.sidedefs)
			{
				if(side.Line.Action == 700 && side.Line.Args[0] == (side.IsFront ? 1 : 2) && side.Other != null)
				{
					Linedef l = side.Line;

					Vertex foundv = null;
					double founddist = -1.0f;
					foreach(Sidedef sd in s.Sidedefs)
					{
						Vertex v = sd.IsFront ? sd.Line.Start : sd.Line.End;
						double d = l.DistanceToSq(v.Position, false);
						if(d > founddist)
						{
							foundv = v;
							founddist = d;
						}
					}

					Vector3D v1 = new Vector3D(l.Start.Position.x, l.Start.Position.y, side.Other.Sector.FloorHeight);
					Vector3D v2 = new Vector3D(l.End.Position.x, l.End.Position.y, side.Other.Sector.FloorHeight);
					Vector3D v3 = new Vector3D(foundv.Position.x, foundv.Position.y, s.FloorHeight);

					return (l.SideOfLine(v3) < 0.0f ? new Geometry.Plane(v1, v2, v3, true) : new Geometry.Plane(v2, v1, v3, true));
				}
			}


			return new Geometry.Plane(new Vector3D(0, 0, 1), -s.FloorHeight);
		}

		public static Geometry.Plane GetCeilingPlane(Sector s)
		{
			if(General.Map.UDMF)
			{
				if(s.CeilSlope.GetLengthSq() > 0 && !double.IsNaN(s.CeilSlopeOffset / s.CeilSlope.z))
					return new Geometry.Plane(s.CeilSlope, s.CeilSlopeOffset);

				if(s.sidedefs.Count == 3)
				{
					Geometry.Plane ceiling = new Geometry.Plane(new Vector3D(0, 0, -1), s.CeilHeight);
					Vector3D[] verts = new Vector3D[3];
					bool sloped = false;
					int index = 0;

					foreach(Sidedef sd in s.Sidedefs)
					{
						Vertex v = sd.IsFront ? sd.Line.End : sd.Line.Start;

						verts[index] = new Vector3D(v.Position);

						if(!double.IsNaN(v.ZCeiling))
						{
							verts[index].z = v.ZCeiling;
							sloped = true;
						}
						else
						{
							verts[index].z = ceiling.GetZ(v.Position);
						}

						index++;
					}

					if(sloped)
						return new Geometry.Plane(verts[0], verts[2], verts[1], false);
				}
			}

			foreach(Sidedef side in s.sidedefs)
			{
				if(side.Line.Action == 700 && side.Line.Args[1] == (side.IsFront ? 1 : 2) && side.Other != null)
				{
					Linedef l = side.Line;

					Vertex foundv = null;
					double founddist = -1.0f;
					foreach(Sidedef sd in s.Sidedefs)
					{
						Vertex v = sd.IsFront ? sd.Line.Start : sd.Line.End;
						double d = l.DistanceToSq(v.Position, false);
						if(d > founddist)
						{
							foundv = v;
							founddist = d;
						}
					}

					Vector3D v1 = new Vector3D(l.Start.Position.x, l.Start.Position.y, side.Other.Sector.CeilHeight);
					Vector3D v2 = new Vector3D(l.End.Position.x, l.End.Position.y, side.Other.Sector.CeilHeight);
					Vector3D v3 = new Vector3D(foundv.Position.x, foundv.Position.y, s.CeilHeight);

					return (l.SideOfLine(v3) > 0.0f ? new Geometry.Plane(v1, v2, v3, false) : new Geometry.Plane(v2, v1, v3, false));
				}
			}


			return new Geometry.Plane(new Vector3D(0, 0, -1), s.CeilHeight);
		}

		/// <summary>
		/// Changes the sector's index to a new index.
		/// </summary>
		/// <param name="newindex">The new index to set</param>
		public void ChangeIndex(int newindex)
		{
			General.Map.UndoRedo.RecIndexSector(Index, newindex);
			map?.ChangeSectorIndex(Index, newindex);
		}

		public override string ToString()
		{
#if DEBUG
			return "Sector " + listindex + (marked ? " (marked)" : "");
#else
			return "Sector " + listindex;
#endif
		}

		#endregion

		#region ================== Changes

		public void Update(int hfloor, int hceil, string tfloor, string tceil, int effect, int tag, int brightness)
		{
			Update(hfloor, hceil, tfloor, tceil, effect, new Dictionary<string, bool>(StringComparer.Ordinal), new List<int> { tag }, brightness, 0, new Vector3D(), 0, new Vector3D());
		}

		public void Update(int hfloor, int hceil, string tfloor, string tceil, int effect, Dictionary<string, bool> flags, List<int> tags, int brightness, double flooroffset, Vector3D floorslope, double ceiloffset, Vector3D ceilslope)
		{
			BeforePropsChange();

			this.floorheight = hfloor;
			this.ceilheight = hceil;
			this.effect = effect;
			this.tags = new List<int>(tags);
			this.flags = new Dictionary<string, bool>(flags);
			this.brightness = brightness;
			this.flooroffset = flooroffset;
			this.floorslope = floorslope;
			this.ceiloffset = ceiloffset;
			this.ceilslope = ceilslope;

			if(string.IsNullOrEmpty(tceil)) tceil = "-";
			ceiltexname = tceil;
			longceiltexname = Lump.MakeLongName(ceiltexname);

			if(string.IsNullOrEmpty(tfloor)) tfloor = "-";
			floortexname = tfloor;
			longfloortexname = Lump.MakeLongName(tfloor);

			General.Map.IsChanged = true;
			updateneeded = true;
		}

		public void SetFloorTexture(string name)
		{
			BeforePropsChange();

			if(string.IsNullOrEmpty(name)) name = "-";
			floortexname = name;
			longfloortexname = Lump.MakeLongName(name);
			updateneeded = true;
			General.Map.IsChanged = true;
		}

		public void SetCeilTexture(string name)
		{
			BeforePropsChange();

			if(string.IsNullOrEmpty(name)) name = "-";
			ceiltexname = name;
			longceiltexname = Lump.MakeLongName(name);
			updateneeded = true;
			General.Map.IsChanged = true;
		}

		public void UpdateFogColor()
		{
			if(General.Map.UDMF && Fields.ContainsKey("fadecolor"))
			{
				fogcolor = new Color4((int)Fields["fadecolor"].Value);
				fogmode = SectorFogMode.FADE;
			}
			else if(General.Map.Data.MapInfo.HasOutsideFogColor &&
				(HasSkyCeiling || (effect == 87 && General.Map.Config.SectorEffects.ContainsKey(effect))))
			{
				fogcolor = General.Map.Data.MapInfo.OutsideFogColor;
				fogmode = SectorFogMode.OUTSIDEFOGDENSITY;
			}
			else if(General.Map.Data.MapInfo.HasFadeColor)
			{
				fogcolor = General.Map.Data.MapInfo.FadeColor;
				fogmode = SectorFogMode.FOGDENSITY;
			}
			else
			{
				fogcolor = new Color4();
				fogmode = (brightness < 248 ? SectorFogMode.CLASSIC : SectorFogMode.NONE);
			}
		}

		#endregion
	}
}
