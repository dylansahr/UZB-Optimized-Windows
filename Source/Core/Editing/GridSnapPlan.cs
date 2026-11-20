using System;
using System.Collections.Generic;
using System.Drawing;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;

namespace CodeImp.DoomBuilder.Editing
{
	internal sealed class GridSnapPlan
	{
		public readonly Dictionary<Vertex, Vector2D> Vertices = new Dictionary<Vertex, Vector2D>();
		public readonly Dictionary<Thing, Vector2D> Things = new Dictionary<Thing, Vector2D>();
		public bool HasChanges { get { return Vertices.Count > 0 || Things.Count > 0; } }

		public static GridSnapPlan Create(IEnumerable<Vertex> vertices, IEnumerable<Thing> things,
			double spacing, double rotation, Vector2D origin, RectangleF bounds)
		{
			GridSnapPlan plan = new GridSnapPlan();
			foreach(Vertex vertex in vertices)
			{
				if(vertex == null || vertex.IsDisposed) continue;
				Vector2D point = Nearest(vertex.Position, spacing, rotation, origin, bounds);
				if(point != vertex.Position) plan.Vertices[vertex] = point;
			}
			foreach(Thing thing in things)
			{
				if(thing == null || thing.IsDisposed) continue;
				Vector2D position = thing.Position;
				Vector2D point = Nearest(position, spacing, rotation, origin, bounds);
				if(point != position) plan.Things[thing] = point;
			}
			return plan;
		}

		internal static Vector2D Nearest(Vector2D position, double spacing, double rotation, Vector2D origin, RectangleF bounds)
		{
			if(spacing < 1 || double.IsNaN(spacing) || double.IsInfinity(spacing)) throw new ArgumentOutOfRangeException("spacing");
			Vector2D local = (position - origin).GetRotated(-rotation);
			double x = Math.Round(local.x / spacing), y = Math.Round(local.y / spacing);
			Vector2D snapped = new Vector2D(x * spacing, y * spacing).GetRotated(rotation) + origin;
			if(Inside(snapped, bounds)) return PreserveExact(position, snapped);
			if(Math.Abs(rotation) < 0.0000000001)
			{
				// Clamp lattice indices rather than coordinates: 32767 is inside the
				// SRB2 map, but is not a valid point on a 32 MP grid.
				double minx = Math.Ceiling((bounds.Left - origin.x) / spacing), maxx = Math.Floor((bounds.Right - origin.x) / spacing);
				double miny = Math.Ceiling((bounds.Top - origin.y) / spacing), maxy = Math.Floor((bounds.Bottom - origin.y) / spacing);
				if(minx > maxx || miny > maxy) throw new InvalidOperationException("This grid has no points within the map boundaries.");
				x = Math.Max(minx, Math.Min(maxx, x)); y = Math.Max(miny, Math.Min(maxy, y));
				return PreserveExact(position, new Vector2D(x * spacing + origin.x, y * spacing + origin.y));
			}
			Vector2D clamped = new Vector2D(Math.Max(bounds.Left, Math.Min(bounds.Right, position.x)),
				Math.Max(bounds.Top, Math.Min(bounds.Bottom, position.y)));
			local = (clamped - origin).GetRotated(-rotation);
			x = Math.Round(local.x / spacing); y = Math.Round(local.y / spacing);
			double best = double.MaxValue;
			Vector2D result = position;
			for(int dx = -2; dx <= 2; dx++)
				for(int dy = -2; dy <= 2; dy++)
				{
					Vector2D candidate = new Vector2D((x + dx) * spacing, (y + dy) * spacing).GetRotated(rotation) + origin;
					if(!Inside(candidate, bounds)) continue;
					double distance = Vector2D.DistanceSq(position, candidate);
					if(distance < best) { best = distance; result = candidate; }
				}
			if(best == double.MaxValue) throw new InvalidOperationException("No nearby grid point fits within the map boundaries.");
			return PreserveExact(position, result);
		}

		private static bool Inside(Vector2D point, RectangleF bounds)
		{
			return point.x >= bounds.Left && point.x <= bounds.Right && point.y >= bounds.Top && point.y <= bounds.Bottom;
		}
		private static Vector2D PreserveExact(Vector2D original, Vector2D snapped)
		{
			return Math.Abs(original.x - snapped.x) < 0.000000001 && Math.Abs(original.y - snapped.y) < 0.000000001 ? original : snapped;
		}
	}
}
