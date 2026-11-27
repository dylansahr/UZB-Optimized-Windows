using System;
using System.Collections.Generic;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal sealed class SRB2TextureUsage
	{
		private const double HeightEpsilon = 0.000001;
		private const double SlopeSeamMargin = 1.0 / 64.0;
		private readonly MapSet map;
		private readonly Dictionary<Sector, Slope> floors = new Dictionary<Sector, Slope>();
		private readonly Dictionary<Sector, Slope> ceilings = new Dictionary<Sector, Slope>();
		private readonly Dictionary<int, List<Sector>> tags = new Dictionary<int, List<Sector>>();
		private readonly Dictionary<int, List<Thing>> anchors = new Dictionary<int, List<Thing>>();
		private readonly Dictionary<Thing, Vector3D> anchorpositions = new Dictionary<Thing, Vector3D>();
		private readonly HashSet<Sidedef> missingfoftextures = new HashSet<Sidedef>();
		private readonly HashSet<Sidedef> foftextures = new HashSet<Sidedef>();
		private readonly HashSet<Sector> movingsectors = new HashSet<Sector>();

		private sealed class Slope
		{
			public readonly Plane Plane;
			public readonly bool Dynamic;
			public Slope(Plane plane, bool dynamic)
			{
				Plane = plane;
				Dynamic = dynamic;
			}
		}

		private readonly struct EdgeHeights
		{
			public readonly double Start;
			public readonly double End;
			public bool Valid => !double.IsNaN(Start) && !double.IsNaN(End)
				&& !double.IsInfinity(Start) && !double.IsInfinity(End);

			public EdgeHeights(Plane plane, Linedef line)
			{
				Start = plane.GetZ(line.Start.Position);
				End = plane.GetZ(line.End.Position);
			}
		}

		public SRB2TextureUsage(MapSet map, bool checkFOFSides)
		{
			this.map = map;
			foreach(Sector sector in map.Sectors)
			{
				foreach(int tag in sector.Tags)
					if(tag != 0) Index(tags, tag, sector);

				AddAuthoredSlope(sector, true);
				AddAuthoredSlope(sector, false);
			}

			foreach(Thing thing in map.Things)
				if(thing.Type == 750) Index(anchors, thing.Tag, thing);

			foreach(Linedef line in map.Linedefs)
			{
				if(line.Action == 700)
				{
					AddLineSlope(line, true);
					AddLineSlope(line, false);
				}
				else if(line.Action == 704) AddVertexSlope(line);
				if(!checkFOFSides && line.Action != 0) IndexMovementTargets(line);
			}

			foreach(Linedef line in map.Linedefs)
				if(line.Action == 720) CopySlopes(line);

			foreach(Linedef line in map.Linedefs)
			{
				if(checkFOFSides) FindFOFTextures(line);
				else IndexFOFTextureReferences(line);
			}
		}

		private static void Index<T>(Dictionary<int, List<T>> index, int tag, T element)
		{
			List<T> list;
			if(!index.TryGetValue(tag, out list)) index[tag] = list = new List<T>();
			list.Add(element);
		}

		private void IndexMovementTargets(Linedef line)
		{
			string category = General.Map.Config.GetLinedefActionInfo(line.Action).Category;
			if(line.Action != 400 && category != "planemove" && category != "linedefexecplane") return;
			List<Sector> targets;
			if(tags.TryGetValue(line.Args[0], out targets)) movingsectors.UnionWith(targets);
		}

		private void AddAuthoredSlope(Sector sector, bool floor)
		{
			Vector3D normal = floor ? sector.FloorSlope : sector.CeilSlope;
			bool hasplane = normal.GetLengthSq() > 0.0;
			if(!hasplane && sector.Sidedefs.Count == 3)
			{
				foreach(Sidedef side in sector.Sidedefs)
				{
					Vertex vertex = side.IsFront ? side.Line.End : side.Line.Start;
					if(double.IsNaN(floor ? vertex.ZFloor : vertex.ZCeiling)) continue;
					hasplane = true;
					break;
				}
			}
			if(hasplane)
				(floor ? floors : ceilings)[sector] = new Slope(floor ? Sector.GetFloorPlane(sector) : Sector.GetCeilingPlane(sector), false);
		}

		private void AddLineSlope(Linedef line, bool floor)
		{
			int orientation = line.Args[floor ? 0 : 1];
			if(line.Front == null || line.Back == null || (orientation != 1 && orientation != 2)) return;

			Sidedef side = orientation == 1 ? line.Front : line.Back;
			Sector sector = side.Sector;
			Sector other = side.Other.Sector;
			Vector2D farthest = line.Start.Position;
			double extent = 0.0;
			foreach(Sidedef edge in sector.Sidedefs)
			{
				Vector2D point = (edge.IsFront ? edge.Line.Start : edge.Line.End).Position;
				double distance = line.DistanceToSq(point, false);
				if(distance <= extent) continue;
				extent = distance;
				farthest = point;
			}

			int edgeheight = floor ? other.FloorHeight : other.CeilHeight;
			int baseheight = floor ? sector.FloorHeight : sector.CeilHeight;
			Plane plane = new Plane(new Vector3D(line.Start.Position.x, line.Start.Position.y, edgeheight),
				new Vector3D(line.End.Position.x, line.End.Position.y, edgeheight),
				new Vector3D(farthest.x, farthest.y, baseheight), floor);
			Dictionary<Sector, Slope> slopes = floor ? floors : ceilings;
			slopes[sector] = new Slope(plane, (line.Args[2] & 2) != 0);
			if((line.Args[2] & 4) != 0) CopyPlane(other, sector, slopes);
		}

		private void AddVertexSlope(Linedef line)
		{
			if(line.Args[0] < 0 || line.Args[0] > 3) return;
			Sidedef side = line.Args[0] < 2 ? line.Front : line.Back;
			if(side == null) return;

			bool floor = (line.Args[0] & 1) == 0;
			var vertices = new Vector3D[3];
			var selected = new HashSet<Thing>();
			for(int i = 0; i < vertices.Length; i++)
			{
				List<Thing> candidates;
				if(!anchors.TryGetValue(line.Args[i + 1], out candidates)) break;
				Thing anchor = candidates.Find(selected.Add);
				if(anchor == null) break;
				if(!anchorpositions.TryGetValue(anchor, out vertices[i]))
				{
					vertices[i] = anchor.Position;
					if(anchor.Args[0] == 0)
					{
						Sector sector = map.GetSectorByCoordinates(anchor.Position);
						vertices[i].z = sector != null ? vertices[i].z + sector.FloorHeight : double.NaN;
					}
					anchorpositions[anchor] = vertices[i];
				}
			}

			Plane plane = selected.Count == 3 ? new Plane(vertices[0], vertices[1], vertices[2], floor) : default(Plane);
			(floor ? floors : ceilings)[side.Sector] = new Slope(plane, (line.Args[4] & 2) != 0);
		}

		private void CopySlopes(Linedef line)
		{
			Sector front = line.Front != null ? line.Front.Sector : null;
			Sector back = line.Back != null ? line.Back.Sector : null;
			CopyTaggedPlane(front, line.Args[0], floors);
			CopyTaggedPlane(front, line.Args[1], ceilings);
			CopyTaggedPlane(back, line.Args[2], floors);
			CopyTaggedPlane(back, line.Args[3], ceilings);
			if((line.Args[4] & 1) != 0) CopyPlane(back, front, floors);
			if((line.Args[4] & 2) != 0) CopyPlane(front, back, floors);
			if((line.Args[4] & 4) != 0) CopyPlane(back, front, ceilings);
			if((line.Args[4] & 8) != 0) CopyPlane(front, back, ceilings);
		}

		private void CopyTaggedPlane(Sector target, int tag, Dictionary<Sector, Slope> slopes)
		{
			List<Sector> sources;
			if(target == null || slopes.ContainsKey(target) || !tags.TryGetValue(tag, out sources)) return;
			foreach(Sector source in sources)
				if(CopyPlane(target, source, slopes)) return;
		}

		private static bool CopyPlane(Sector target, Sector source, Dictionary<Sector, Slope> slopes)
		{
			Slope slope;
			if(target == null || source == null || slopes.ContainsKey(target) || !slopes.TryGetValue(source, out slope))
				return false;
			slopes.Add(target, slope);
			return true;
		}

		private EdgeHeights Sample(Sector sector, Linedef line, bool floor)
		{
			Slope slope;
			Plane plane = (floor ? floors : ceilings).TryGetValue(sector, out slope) ? slope.Plane
				: new Plane(new Vector3D(0, 0, 1), -(double)(floor ? sector.FloorHeight : sector.CeilHeight));
			return new EdgeHeights(plane, line);
		}

		private static bool ClipGap(EdgeHeights top, EdgeHeights bottom, ref double first, ref double last)
		{
			if(!top.Valid || !bottom.Valid) return false;
			double start = top.Start - bottom.Start;
			double end = top.End - bottom.End;
			if(start <= HeightEpsilon && end <= HeightEpsilon) return false;
			if(start <= HeightEpsilon) first = Math.Max(first, (HeightEpsilon - start) / (end - start));
			if(end <= HeightEpsilon) last = Math.Min(last, (HeightEpsilon - start) / (end - start));
			return first < last;
		}

		public bool RequiresWallTexture(Sidedef side, bool lower, bool preserve)
		{
			Sidedef other = side.Other;
			Sector sector = side.Sector;
			if(other == null || other.Sector == sector) return false;

			bool neighborsky = lower ? other.Sector.HasSkyFloor : other.Sector.HasSkyCeiling;
			bool ownsky = lower ? sector.HasSkyFloor : sector.HasSkyCeiling;
			if(neighborsky && (!preserve || ownsky)) return false;

			EdgeHeights floor = Sample(sector, side.Line, true);
			EdgeHeights ceiling = Sample(sector, side.Line, false);
			EdgeHeights opposite = Sample(other.Sector, side.Line, lower);
			if(!floor.Valid || !ceiling.Valid || !opposite.Valid) return preserve;

			EdgeHeights top = lower ? opposite : ceiling;
			EdgeHeights bottom = lower ? floor : opposite;
			if(preserve)
			{
				if(movingsectors.Contains(sector) || movingsectors.Contains(other.Sector)) return true;
				Dictionary<Sector, Slope> slopes = lower ? floors : ceilings;
				Slope own, neighbor;
				slopes.TryGetValue(sector, out own);
				slopes.TryGetValue(other.Sector, out neighbor);
				if((own != null && own.Dynamic) || (neighbor != null && neighbor.Dynamic)) return true;
				if(own != neighbor && (Math.Abs(top.Start - bottom.Start) <= SlopeSeamMargin
					|| Math.Abs(top.End - bottom.End) <= SlopeSeamMargin)) return true;
			}

			if(Sidedef.HasExposedWall(ceiling.Start - floor.Start, ceiling.End - floor.End,
				top.Start - bottom.Start, top.End - bottom.End))
				return true;

			return preserve && (lower ? side.LowRequired(true) : side.HighRequired(true));
		}

		public bool MissingFOFMiddle(Sidedef side) => missingfoftextures.Contains(side);

		public bool IsUnusedMiddleTexture(Sidedef side)
		{
			Sector sector = side.Sector;
			Sector other = side.Other != null ? side.Other.Sector : null;
			if(sector.FloorHeight > sector.CeilHeight) return false;
			if(other == null)
			{
				if(sector.FloorHeight != sector.CeilHeight) return false;
			}
			else
			{
				if(other.FloorHeight > other.CeilHeight
					|| Math.Min(sector.CeilHeight, other.CeilHeight) > Math.Max(sector.FloorHeight, other.FloorHeight))
					return false;
			}

			return !foftextures.Contains(side) && IsStaticFlatSector(sector, other == null)
				&& (other == null || IsStaticFlatSector(other, false));
		}

		private bool IsStaticFlatSector(Sector sector, bool allowsky)
		{
			if(sector.Effect != 0 || (!allowsky && (sector.HasSkyFloor || sector.HasSkyCeiling)) || movingsectors.Contains(sector)
				|| floors.ContainsKey(sector) || ceilings.ContainsKey(sector)) return false;
			foreach(int tag in sector.Tags)
				if(tag != 0) return false;
			foreach(Sidedef edge in sector.Sidedefs)
			{
				if(edge.Line.Action != 0) return false;
				foreach(int tag in edge.Line.Tags)
					if(tag != 0) return false;
			}
			return true;
		}

		private void IndexFOFTextureReferences(Linedef control)
		{
			if(control.Front == null || control.Action == 0
				|| !General.Map.Config.GetLinedefActionInfo(control.Action).IsExtraFloor) return;

			foftextures.Add(control.Front);
			if(!control.IsFlagSet("transfer") && !control.IsFlagSet("32768")) return;

			List<Sector> targets;
			if(!tags.TryGetValue(control.Args[0], out targets)) return;
			foreach(Sector target in targets)
			{
				foreach(Sidedef edge in target.Sidedefs)
				{
					Sidedef source = SRB2FOFOffsets.Source(edge, control, target);
					if(source != null) foftextures.Add(source);
				}
			}
		}

		private static bool RendersFOFSides(Linedef line)
		{
			switch(line.Action)
			{
				case 100:
				case 190:
				case 220:
					return line.Args[1] > 0 && (line.Args[3] & 2) == 0;
				case 120:
					return line.Args[1] > 0 && (line.Args[3] & 1) == 0;
				case 170:
				case 254:
				case 258:
					return line.Args[1] > 0;
				case 150:
				case 160:
				case 251:
				case 257:
					return true;
				case 250:
					return (line.Args[1] & 2) == 0;
				case 259:
					return (line.Args[3] & 9) == 9 && line.Args[1] > 0;
				default:
					return false;
			}
		}

		private void FindFOFTextures(Linedef control)
		{
			List<Sector> targets;
			if(control.Front == null || !RendersFOFSides(control) || !tags.TryGetValue(control.Args[0], out targets))
				return;

			bool transfer = control.IsFlagSet("transfer") || control.IsFlagSet("32768");
			if(!transfer && control.Front.LongMiddleTexture != MapSet.EmptyLongName) return;
			Sector model = control.Front.Sector;
			foreach(Sector target in targets)
			{
				if(target == model) continue;
				foreach(Sidedef side in target.Sidedefs)
				{
					Sidedef other = side.Other;
					if(other == null || other.Sector == target || other.Sector.Tags.Contains(control.Args[0])) continue;
					if(!HasFOFOpening(side.Line, model, target, other.Sector)) continue;
					Sidedef texture = SRB2FOFOffsets.Source(side, control, target);
					if(texture != null && texture.LongMiddleTexture == MapSet.EmptyLongName) missingfoftextures.Add(texture);
					if(!transfer) return;
				}
			}
		}

		private bool HasFOFOpening(Linedef line, Sector model, Sector target, Sector neighbor)
		{
			EdgeHeights modeltop = Sample(model, line, false), modelbottom = Sample(model, line, true);
			EdgeHeights targettop = Sample(target, line, false), targetbottom = Sample(target, line, true);
			EdgeHeights neighbortop = Sample(neighbor, line, false), neighborbottom = Sample(neighbor, line, true);
			double first = 0.0, last = 1.0;
			return ClipGap(modeltop, modelbottom, ref first, ref last)
				&& ClipGap(modeltop, targetbottom, ref first, ref last)
				&& ClipGap(modeltop, neighborbottom, ref first, ref last)
				&& ClipGap(targettop, modelbottom, ref first, ref last)
				&& ClipGap(targettop, targetbottom, ref first, ref last)
				&& ClipGap(targettop, neighborbottom, ref first, ref last)
				&& ClipGap(neighbortop, modelbottom, ref first, ref last)
				&& ClipGap(neighbortop, targetbottom, ref first, ref last)
				&& ClipGap(neighbortop, neighborbottom, ref first, ref last);
		}
	}
}
