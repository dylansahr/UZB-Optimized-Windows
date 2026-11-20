using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Windows;

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal sealed class SRB2Spring2DPreview : IDisposable
	{
		private readonly List<SRB2SpringTrajectoryResult> previews = new List<SRB2SpringTrajectoryResult>();
		private readonly Queue<Thing> pending = new Queue<Thing>();
		private readonly List<Line3D> lines = new List<Line3D>();
		private readonly List<Sector> sectors = new List<Sector>(2);
		private readonly HashSet<Linedef> linedefs = new HashSet<Linedef>();
		private BlockMap<BlockEntry> blockmap;
		private MapSet map;
		private long version = -1;
		private bool reversegravity;
		private ICollection<Thing> visiblethings;

		public void Dispose()
		{
			if(blockmap != null) blockmap.Dispose();
			blockmap = null;
			map = null;
			visiblethings = null;
			previews.Clear();
			pending.Clear();
			lines.Clear();
			version = -1;
		}

		private Sector GetSector(Vector2D point)
		{
			BlockEntry block = blockmap.GetBlockAt(point);
			if(block == null) return null;
			sectors.Clear();
			foreach(Sector sector in block.Sectors)
				if(!sector.IsDisposed && sector.Intersect(point)) sectors.Add(sector);
			if(sectors.Count == 0) return null;
			if(sectors.Count == 1) return sectors[0];
			linedefs.Clear();
			foreach(Sector sector in sectors)
				foreach(Sidedef side in sector.Sidedefs) linedefs.Add(side.Line);
			Linedef nearest = MapSet.NearestLinedef(linedefs, point);
			if(nearest == null) return sectors[0];
			return nearest.SideOfLine(point) <= 0.0 && nearest.Front != null
				? nearest.Front.Sector : (nearest.Back != null ? nearest.Back.Sector : null);
		}

		public void Render()
		{
			if(!BuilderPlug.Me.ShowSpringGuides) return;
			if(General.Map == null || General.Map.Map.Sectors.Count == 0) return;
			bool mapchanged = map != General.Map.Map || version != General.Map.ChangeVersion;
			bool visibilitychanged = SRB2SpringTrajectory.UpdateVisibleThingsSnapshot(ref visiblethings,
				General.Map.ThingsFilter.VisibleThings);
			if(mapchanged
				|| reversegravity != BuilderPlug.Me.SpringGuideReverseGravity
				|| visibilitychanged)
			{
				previews.Clear();
				pending.Clear();
				lines.Clear();
				// Filtering and preview gravity affect paths, not sector bounds. Retain
				// the spatial lookup for those changes, but rebuild it after map edits.
				if(mapchanged && blockmap != null)
				{
					blockmap.Dispose();
					blockmap = null;
				}
				map = General.Map.Map;
				version = General.Map.ChangeVersion;
				reversegravity = BuilderPlug.Me.SpringGuideReverseGravity;
				foreach(Thing thing in visiblethings)
					if(SRB2SpringTrajectory.IsSpring(thing)) pending.Enqueue(thing);
			}
			if(pending.Count > 0 && blockmap == null)
			{
				RectangleF area = MapSet.CreateArea(map.Vertices);
				area = new RectangleF(area.Left - 64.0f, area.Top - 64.0f,
					Math.Max(1.0f, area.Width) + 128.0f, Math.Max(1.0f, area.Height) + 128.0f);
				blockmap = new BlockMap<BlockEntry>(area, 512);
				blockmap.AddSectorsSet(map.Sectors);
			}

			long start = Stopwatch.GetTimestamp();
			for(int built = 0; pending.Count > 0 && built < 2; built++)
			{
				Thing spring = pending.Dequeue();
				SRB2SpringTrajectoryResult trajectory;
				if(SRB2SpringTrajectory.TryBuild(spring, GetSector, out trajectory,
					reversegravity: BuilderPlug.Me.SpringGuideReverseGravity)) previews.Add(trajectory);
				if((Stopwatch.GetTimestamp() - start) * 1000L >= Stopwatch.Frequency * 2L) break;
			}
			if(pending.Count > 0) ((MainForm)General.Interface).DelayedRedraw();
			if(previews.Count == 0) return;

			IRenderer2D renderer = General.Map.Renderer2D;
			double radius = 9.0 / renderer.Scale;
			lines.Clear();
			foreach(SRB2SpringTrajectoryResult preview in previews)
			{
				if(preview.Spring.IsDisposed) continue;
				Vector3D target = preview.Kind == SRB2SpringKind.Vertical
					? preview.HeightTarget : preview.HandleTarget;
				PixelColor color = preview.Color;
				lines.Add(new Line3D(preview.Points[0], target, color, false));
				if(preview.HasDirectionHandle)
				{
					Vector3D north = target + new Vector3D(0.0, radius, 0.0);
					Vector3D east = target + new Vector3D(radius, 0.0, 0.0);
					Vector3D south = target + new Vector3D(0.0, -radius, 0.0);
					Vector3D west = target + new Vector3D(-radius, 0.0, 0.0);
					lines.Add(new Line3D(north, east, color, false));
					lines.Add(new Line3D(east, south, color, false));
					lines.Add(new Line3D(south, west, color, false));
					lines.Add(new Line3D(west, north, color, false));
				}
				if(preview.HasHeightHandle)
				{
					Vector3D peak = preview.HeightTarget;
					PixelColor peakcolor = new PixelColor(255, 80, 225, 255);
					Vector3D tip = peak + new Vector3D(0.0, radius, 0.0);
					Vector3D left = peak + new Vector3D(-radius, -radius, 0.0);
					Vector3D right = peak + new Vector3D(radius, -radius, 0.0);
					lines.Add(new Line3D(tip, left, peakcolor, false));
					lines.Add(new Line3D(left, right, peakcolor, false));
					lines.Add(new Line3D(right, tip, peakcolor, false));
				}
			}
			if(renderer.StartHelperOverlay())
			{
				renderer.RenderArrows(lines, true, false);
				renderer.Finish();
			}
		}
	}
}
