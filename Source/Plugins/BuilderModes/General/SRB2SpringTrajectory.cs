using System;
using System.Collections.Generic;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal delegate bool SRB2SpringVolumeCollision(Sector sector, Vector3D from,
		Vector3D to, bool flipped, double playerheight, bool enteredsector,
		out Vector3D impact, out bool landing);

	internal enum SRB2SpringKind
	{
		Vertical,
		Diagonal,
		Horizontal
	}

	internal sealed class SRB2SpringTrajectoryResult
	{
		private Vector3D handletarget;
		private bool hashandletarget;

		public Thing Spring { get; private set; }
		public SRB2SpringKind Kind { get; private set; }
		public bool IsFlipped { get; private set; }
		public bool ReverseGravity { get; internal set; }
		public List<Vector3D> Points { get; private set; }
		public Vector3D Target { get; internal set; }
		public Vector3D Peak { get; internal set; }
		public Vector3D HeightTarget { get; internal set; }
		public bool Landed { get; internal set; }
		public bool Blocked { get; internal set; }
		public PixelColor Color { get; private set; }
		public double RenderZOffset { get; private set; }
		public Vector3D HandleTarget { get { return hashandletarget ? handletarget : Target; } }

		public bool HasDirectionHandle { get { return Kind != SRB2SpringKind.Vertical; } }
		public bool HasLandingHandle { get { return Kind == SRB2SpringKind.Diagonal; } }
		public bool HasHeightHandle { get { return Kind != SRB2SpringKind.Horizontal && IsFlipped == ReverseGravity; } }

		internal SRB2SpringTrajectoryResult(Thing spring, SRB2SpringKind kind,
			bool isflipped, PixelColor color, double renderzoffset)
		{
			Spring = spring;
			Kind = kind;
			IsFlipped = isflipped;
			Color = color;
			RenderZOffset = renderzoffset;
			Points = new List<Vector3D>(160);
		}

		internal void SetHandleTarget(Vector3D target)
		{
			handletarget = target;
			hashandletarget = true;
		}
	}

	// Editor-only SRB2 spring trajectory preview. Nothing from this helper is
	// serialized; only a deliberate handle drag changes the spring's normal angle
	// and its normal mobjscale field.
	internal static class SRB2SpringTrajectory
	{
		private const double BASE_GRAVITY = 0.5;
		private const double PLAYER_HEIGHT = 48.0;
		private const int MAX_SIMULATION_TICS = 256;
		private const double HORIZONTAL_GUIDE_TICS = 35.0;
		private const double MIN_MOBJ_SCALE = 0.05;
		private const double MAX_MOBJ_SCALE = 16.0;
		private const double EXTRA_DIAGONAL_ANGLE = Math.PI / 8.0;
		private const double LAUNCH_EPSILON = 1.0 / 65536.0;

		private struct SpringDefinition
		{
			public SRB2SpringKind Kind;
			public double VerticalSpeed;
			public double HorizontalSpeed;
			public PixelColor Color;
		}

		public static bool IsSpring(Thing thing)
		{
			SpringDefinition definition;
			return thing != null && !thing.IsDisposed && TryGetDefinition(thing.Type, out definition);
		}

		// ThingsFilter replaces its lists when updated. Compare membership only when
		// that list changes: equal counts can contain different springs, while an
		// unchanged filter need not discard all already simulated trajectories.
		public static bool UpdateVisibleThingsSnapshot(ref ICollection<Thing> previous, ICollection<Thing> current)
		{
			if(object.ReferenceEquals(previous, current)) return false;
			ICollection<Thing> old = previous;
			previous = current;
			if(old == null || current == null || old.Count != current.Count) return true;
			using(IEnumerator<Thing> oldthings = old.GetEnumerator())
			{
				foreach(Thing thing in current)
					if(!oldthings.MoveNext() || !object.ReferenceEquals(oldthings.Current, thing)) return true;
			}
			return false;
		}

		public static bool CanResetObjectScale(Thing spring)
		{
			return IsSpring(spring) && spring.Fields != null && spring.Fields.ContainsKey("mobjscale");
		}

		public static bool ResetObjectScale(Thing spring)
		{
			if(!CanResetObjectScale(spring)) return false;
			spring.Fields.BeforeFieldsChange();
			UniFields.SetFloat(spring.Fields, "mobjscale", 1.0, 1.0);
			return true;
		}

		public static Dictionary<Thing, int> GetRotationAngles(Thing spring, int targetangle,
			IEnumerable<Thing> selectedsprings = null)
		{
			Dictionary<Thing, int> rotations = new Dictionary<Thing, int>();
			if(!IsSpring(spring)) return rotations;
			int delta = General.ClampAngle(targetangle) - spring.AngleDoom;
			foreach(Thing selected in GetSpringGroup(spring, selectedsprings))
			{
				int angle = General.ClampAngle(selected.AngleDoom + delta);
				if(angle != selected.AngleDoom) rotations.Add(selected, angle);
			}
			return rotations;
		}

		public static Dictionary<Thing, double> GetObjectScales(Thing spring, double targetscale,
			IEnumerable<Thing> selectedsprings = null)
		{
			Dictionary<Thing, double> scales = new Dictionary<Thing, double>();
			if(!IsSpring(spring) || double.IsNaN(targetscale) || double.IsInfinity(targetscale)
				|| targetscale <= 0.0) return scales;
			double oldscale = UniFields.GetFloat(spring.Fields, "mobjscale", 1.0);
			if(oldscale <= 0.0 || double.IsNaN(oldscale) || double.IsInfinity(oldscale)) return scales;
			if(Math.Abs(targetscale - oldscale) < 0.0000005) return scales;
			double factor = targetscale / oldscale;
			foreach(Thing selected in GetSpringGroup(spring, selectedsprings))
			{
				double previous = UniFields.GetFloat(selected.Fields, "mobjscale", 1.0);
				double scale = Math.Round(Math.Max(MIN_MOBJ_SCALE,
					Math.Min(MAX_MOBJ_SCALE, previous * factor)), 6);
				if(!double.IsNaN(scale) && Math.Abs(scale - previous) >= 0.0000005)
					scales.Add(selected, scale);
			}
			return scales;
		}

		private static HashSet<Thing> GetSpringGroup(Thing spring, IEnumerable<Thing> selectedsprings)
		{
			HashSet<Thing> springs = new HashSet<Thing>();
			if(selectedsprings != null)
				foreach(Thing selected in selectedsprings)
					if(IsSpring(selected)) springs.Add(selected);
			if(!springs.Contains(spring))
			{
				springs.Clear();
				springs.Add(spring);
			}
			return springs;
		}

		public static bool TryBuild(Thing spring, Func<Vector2D, Sector> sectorlookup,
			out SRB2SpringTrajectoryResult result,
			SRB2SpringVolumeCollision volumecollision = null,
			Func<Sector, bool, Plane> planelookup = null,
			Func<Thing, double> contactlookup = null, bool reversegravity = false)
		{
			result = null;
			if(spring == null || spring.IsDisposed || sectorlookup == null) return false;

			SpringDefinition definition;
			if(!TryGetDefinition(spring.Type, out definition)) return false;

			// A trajectory visits the same sector for many simulation tics. Build each
			// pair of planes once, including action/copy slopes supplied by Visual Mode.
			Dictionary<Sector, Plane[]> planes = new Dictionary<Sector, Plane[]>();
			Func<Sector, bool, Plane> cachedplanes = (sector, ceiling) =>
			{
				Plane[] pair;
				if(!planes.TryGetValue(sector, out pair))
				{
					pair = new Plane[]
					{
						planelookup != null ? planelookup(sector, false) : Sector.GetFloorPlane(sector),
						planelookup != null ? planelookup(sector, true) : Sector.GetCeilingPlane(sector)
					};
					planes.Add(sector, pair);
				}
				return pair[ceiling ? 1 : 0];
			};

			Sector startsector = sectorlookup(spring.Position);
			double playerscale = Math.Max(0.001, General.Map.Data.MapInfo.ObjectScale);
			double springscale = Math.Max(0.001, spring.GetObjectScale());
			double speedscale = Math.Sqrt(playerscale * springscale);
			double playerheight = PLAYER_HEIGHT * playerscale;
			bool flipped = spring.IsFlipped;
			double launchz = GetLaunchZ(spring, definition, startsector,
				UniFields.GetFloat(spring.Fields, "mobjscale", 1.0), playerheight, cachedplanes);
			if(contactlookup != null)
			{
				double contact = contactlookup(spring);
				if(!double.IsNaN(contact) && !double.IsInfinity(contact))
					launchz = contact - (flipped && definition.Kind != SRB2SpringKind.Horizontal ? playerheight : 0.0)
						+ (definition.Kind == SRB2SpringKind.Horizontal ? 0.0 : (flipped ? -LAUNCH_EPSILON : LAUNCH_EPSILON));
			}
			double angle = GetEffectiveAngle(spring, definition);
			Vector2D direction = Vector2D.FromAngle(angle);
			Vector3D start = new Vector3D(spring.Position.x, spring.Position.y, launchz);

			// The simulation tracks the player's feet. For a flipped spring the visible
			// contact point is the player's head, so render the same physical path one
			// player-height higher without changing its collision calculations.
			result = new SRB2SpringTrajectoryResult(spring, definition.Kind, flipped,
				definition.Color,
				flipped && definition.Kind != SRB2SpringKind.Horizontal ? playerheight : 0.0);
			result.ReverseGravity = reversegravity;
			result.Points.Add(start);
			result.Peak = start;
			double peaktics = result.HasHeightHandle ? GetApexTics(definition.VerticalSpeed * speedscale,
				BASE_GRAVITY * playerscale * GetGravityFactor(startsector)) : 0.0;
			result.HeightTarget = start + new Vector3D(direction.x * definition.HorizontalSpeed * speedscale * peaktics,
				direction.y * definition.HorizontalSpeed * speedscale * peaktics,
				(result.HasHeightHandle ? GetApexRise(definition.VerticalSpeed * speedscale,
					BASE_GRAVITY * playerscale * GetGravityFactor(startsector)) * (flipped ? -1.0 : 1.0) : 0.0));

			if(definition.Kind == SRB2SpringKind.Horizontal)
			{
				Vector3D horizontalposition = start;
				Vector3D horizontalvelocity = new Vector3D(direction.x * definition.HorizontalSpeed * speedscale,
					direction.y * definition.HorizontalSpeed * speedscale, 0.0);
				Sector horizontalsector = startsector;
				for(int tic = 0; tic < (int)HORIZONTAL_GUIDE_TICS; tic++)
				{
					Vector3D previous = horizontalposition;
					horizontalposition += horizontalvelocity;
					Sector nextsector = sectorlookup(horizontalposition);

					Vector3D impact;
					if(nextsector != horizontalsector
						&& TryGetBlockingWall(horizontalsector, previous, horizontalposition, playerheight, out impact, cachedplanes))
					{
						result.Points.Add(impact);
						result.Target = impact;
						result.SetHandleTarget(start + horizontalvelocity * HORIZONTAL_GUIDE_TICS);
						result.Blocked = true;
						return true;
					}

					if(nextsector == null) break;

					bool boundarylanding;
					bool hitboundary = TryGetSectorPlaneCollision(nextsector, previous, horizontalposition,
						reversegravity, playerheight, cachedplanes, out impact, out boundarylanding);
					Vector3D volumeimpact;
					bool volumelanding;
					if(volumecollision != null
						&& volumecollision(nextsector, previous, horizontalposition,
							reversegravity, playerheight, nextsector != horizontalsector,
							out volumeimpact, out volumelanding)
						&& (!hitboundary || (volumeimpact - previous).GetLengthSq() < (impact - previous).GetLengthSq()))
					{
						impact = volumeimpact;
						boundarylanding = volumelanding;
						hitboundary = true;
					}
					if(hitboundary)
					{
						result.Points.Add(impact);
						result.Target = impact;
						result.SetHandleTarget(start + horizontalvelocity * HORIZONTAL_GUIDE_TICS);
						result.Landed = boundarylanding;
						result.Blocked = !boundarylanding;
						return true;
					}

					horizontalsector = nextsector;
				}

				result.Points.Add(horizontalposition);
				result.Target = horizontalposition;
				return true;
			}

			Vector3D position = start;
			Vector3D velocity = new Vector3D(direction.x * definition.HorizontalSpeed * speedscale,
				direction.y * definition.HorizontalSpeed * speedscale,
				definition.VerticalSpeed * speedscale * (flipped ? -1.0 : 1.0));
			Vector3D initialvelocity = velocity;
			Sector currentsector = startsector;

			for(int tic = 0; tic < MAX_SIMULATION_TICS; tic++)
			{
				Vector3D previous = position;
				position += velocity;
				Sector sector = sectorlookup(position);

				Vector3D impact;
				if(sector != currentsector
					&& TryGetBlockingWall(currentsector, previous, position, playerheight, out impact, cachedplanes))
				{
					result.Points.Add(impact);
					result.Target = impact;
					result.SetHandleTarget(GetUnobstructedTarget(start, initialvelocity,
						startsector, sectorlookup, reversegravity, playerheight, playerscale, cachedplanes));
					result.Blocked = true;
					return true;
				}

				if(sector == null) break;

				bool boundarylanding;
				bool hitboundary = TryGetSectorPlaneCollision(sector, previous, position,
					reversegravity, playerheight, cachedplanes, out impact, out boundarylanding);
				Vector3D volumeimpact;
				bool volumelanding;
				if(volumecollision != null && volumecollision(sector, previous, position, reversegravity,
					playerheight, sector != currentsector, out volumeimpact, out volumelanding)
					&& (!hitboundary || (volumeimpact - previous).GetLengthSq() < (impact - previous).GetLengthSq()))
				{
					impact = volumeimpact;
					boundarylanding = volumelanding;
					hitboundary = true;
				}
				if(hitboundary)
				{
					result.Points.Add(impact);
					result.Target = impact;
					if(!boundarylanding && definition.Kind == SRB2SpringKind.Diagonal)
						result.SetHandleTarget(GetUnobstructedTarget(start, initialvelocity,
							startsector, sectorlookup, reversegravity, playerheight, playerscale, cachedplanes));
					result.Landed = boundarylanding;
					result.Blocked = !boundarylanding;
					return true;
				}

				result.Points.Add(position);
				if((!flipped && position.z > result.Peak.z)
					|| (flipped && position.z < result.Peak.z)) result.Peak = position;
				currentsector = sector;
				double nextvelocityz = velocity.z + (reversegravity ? 1.0 : -1.0)
					* BASE_GRAVITY * playerscale * GetGravityFactor(sector);

				// A straight-up spring is a height guide, not a full jump arc. Stop at
				// the first discrete apex instead of drawing the fall back into the spring.
				if(definition.Kind == SRB2SpringKind.Vertical && result.HasHeightHandle
					&& ((!flipped && nextvelocityz <= 0.0) || (flipped && nextvelocityz >= 0.0)))
				{
					result.Target = position;
					result.Peak = position;
					return true;
				}

				velocity.z = nextvelocityz;
			}

			result.Target = result.Points[result.Points.Count - 1];
			return true;
		}

		public static List<Line3D> Create3DLines(SRB2SpringTrajectoryResult trajectory,
			int maxsegments = 24, PixelColor? handlecolor = null)
		{
			List<Line3D> lines = new List<Line3D>();
			if(trajectory == null || trajectory.Points.Count < 2) return lines;

			maxsegments = Math.Max(1, maxsegments);
			int pointsperline = Math.Max(1, (int)Math.Ceiling(
				(trajectory.Points.Count - 1) / (double)maxsegments));
			int previousindex = 0;
			for(int i = pointsperline; i < trajectory.Points.Count; i += pointsperline)
			{
				lines.Add(new Line3D(GetRenderPoint(trajectory, trajectory.Points[previousindex]),
					GetRenderPoint(trajectory, trajectory.Points[i]),
					trajectory.Color, false));
				previousindex = i;
			}
			if(previousindex != trajectory.Points.Count - 1)
				lines.Add(new Line3D(GetRenderPoint(trajectory, trajectory.Points[previousindex]),
					GetRenderPoint(trajectory, trajectory.Points[trajectory.Points.Count - 1]),
					trajectory.Color, false));

			if(trajectory.Blocked)
			{
				Vector3D impact = GetRenderPoint(trajectory, trajectory.Target);
				PixelColor impactcolor = new PixelColor(255, 255, 80, 80);
				lines.Add(new Line3D(impact + new Vector3D(-6.0, 0.0, -6.0),
					impact + new Vector3D(6.0, 0.0, 6.0), impactcolor, false));
				lines.Add(new Line3D(impact + new Vector3D(-6.0, 0.0, 6.0),
					impact + new Vector3D(6.0, 0.0, -6.0), impactcolor, false));
			}

			Vector3D target = GetRenderPoint(trajectory, trajectory.Kind == SRB2SpringKind.Vertical
				? trajectory.HeightTarget : trajectory.HandleTarget);
			double radius = 12.0;
			PixelColor markercolor = handlecolor ?? new PixelColor(255, 255, 255, 255);
			if(trajectory.Kind == SRB2SpringKind.Vertical)
			{
				lines.AddRange(CreateHeightHandleLines(trajectory, markercolor));
				return lines;
			}
			lines.Add(new Line3D(new Vector3D(target.x - radius, target.y, target.z + 1.0),
				new Vector3D(target.x, target.y + radius, target.z + 1.0), markercolor, false));
			lines.Add(new Line3D(new Vector3D(target.x, target.y + radius, target.z + 1.0),
				new Vector3D(target.x + radius, target.y, target.z + 1.0), markercolor, false));
			lines.Add(new Line3D(new Vector3D(target.x + radius, target.y, target.z + 1.0),
				new Vector3D(target.x, target.y - radius, target.z + 1.0), markercolor, false));
			lines.Add(new Line3D(new Vector3D(target.x, target.y - radius, target.z + 1.0),
				new Vector3D(target.x - radius, target.y, target.z + 1.0), markercolor, false));
			if(!trajectory.Blocked && trajectory.Kind != SRB2SpringKind.Vertical)
			{
				double markerdirection = trajectory.ReverseGravity ? -1.0 : 1.0;
				lines.Add(new Line3D(new Vector3D(target.x, target.y, target.z + markerdirection),
					new Vector3D(target.x, target.y, target.z + markerdirection * 25.0),
					markercolor, false));
			}
			return lines;
		}

		public static List<Line3D> CreateHeightHandleLines(SRB2SpringTrajectoryResult trajectory, PixelColor color)
		{
			List<Line3D> lines = new List<Line3D>(6);
			if(trajectory == null || !trajectory.HasHeightHandle) return lines;
			Vector3D target = GetRenderPoint(trajectory, trajectory.HeightTarget);
			double sign = trajectory.IsFlipped ? -1.0 : 1.0;
			Vector3D tip = target + new Vector3D(0.0, 0.0, sign * 12.0);
			Vector3D left = target + new Vector3D(-12.0, 0.0, -sign * 12.0);
			Vector3D right = target + new Vector3D(12.0, 0.0, -sign * 12.0);
			Vector3D front = target + new Vector3D(0.0, -12.0, -sign * 12.0);
			Vector3D back = target + new Vector3D(0.0, 12.0, -sign * 12.0);
			lines.Add(new Line3D(tip, left, color, false));
			lines.Add(new Line3D(left, right, color, false));
			lines.Add(new Line3D(right, tip, color, false));
			lines.Add(new Line3D(tip, front, color, false));
			lines.Add(new Line3D(front, back, color, false));
			lines.Add(new Line3D(back, tip, color, false));
			return lines;
		}

		private static Vector3D GetRenderPoint(SRB2SpringTrajectoryResult trajectory,
			Vector3D point)
		{
			return new Vector3D(point.x, point.y, point.z + trajectory.RenderZOffset);
		}

		public static bool TryGetHandleAdjustment(Thing spring, Vector2D target,
			Func<Vector2D, Sector> sectorlookup,
			out int angle, out double mobjscale, Func<Sector, bool, Plane> planes = null,
			bool allowscaling = false, bool reversegravity = false)
		{
			angle = 0;
			mobjscale = double.NaN;
			SpringDefinition definition;
			if(spring == null || spring.IsDisposed
				|| !TryGetDefinition(spring.Type, out definition)
				|| definition.Kind == SRB2SpringKind.Vertical) return false;

			Vector2D delta = target - new Vector2D(spring.Position.x, spring.Position.y);
			double distance = delta.GetLength();
			if(distance < 1.0) return false;

			double effectiveangle = delta.GetAngle();
			if(definition.Kind == SRB2SpringKind.Diagonal && (spring.Args[0] & 2) != 0)
				effectiveangle -= EXTRA_DIAGONAL_ANGLE;
			angle = General.ClampAngle(Angle2D.RealToDoom(effectiveangle));
			if(!allowscaling || sectorlookup == null) return true;

			if(definition.Kind == SRB2SpringKind.Horizontal)
			{
				// Horizontal springs do not have a natural landing time, so their
				// marker represents one second (35 tics) of travel. Scaling the
				// spring changes the real SRB2 launch speed and keeps that guide on
				// the point the user dragged to.
				double mapscale = Math.Max(0.001, General.Map.Data.MapInfo.ObjectScale);
				double required = distance / (definition.HorizontalSpeed * HORIZONTAL_GUIDE_TICS * mapscale);
				mobjscale = Math.Round(Math.Max(MIN_MOBJ_SCALE,
					Math.Min(MAX_MOBJ_SCALE, required * required)), 6);
				return true;
			}

			Sector targetsector = sectorlookup(target);
			Sector startsector = sectorlookup(spring.Position);
			if(targetsector == null || startsector == null) return true;

			double playerscale = Math.Max(0.001, General.Map.Data.MapInfo.ObjectScale);
			double playerheight = PLAYER_HEIGHT * playerscale;
			bool flipped = spring.IsFlipped;
			double targetsupport = GetSupportZ(targetsector, new Vector3D(target),
				reversegravity, playerheight, spring.Position.z, planes);
			double gravity = BASE_GRAVITY * playerscale * GetGravityFactor(startsector);
			if(gravity <= 0.0001 || definition.HorizontalSpeed <= 0.0) return true;

			// The SRB2 movement order is position += momentum, then gravity is
			// applied. Solve the corresponding t * (t - 1) flight equation by
			// binary search. Including the scaled spring height keeps the dragged
			// marker close to the actual landing point instead of merely matching a
			// flat, zero-height projectile formula.
			double gravityframe = reversegravity ? -1.0 : 1.0;
			Func<double, double> landinggap = candidate =>
			{
				double springscale = playerscale * candidate;
				double speedscale = Math.Sqrt(playerscale * springscale);
				double time = distance / (definition.HorizontalSpeed * speedscale);
				double z = GetLaunchZ(spring, definition, startsector,
					candidate, playerheight, planes)
					+ (flipped ? -1.0 : 1.0) * definition.VerticalSpeed * speedscale * time
					- gravityframe * gravity * time * (time - 1.0) * 0.5;
				return gravityframe * (z - targetsupport);
			};

			if(flipped != reversegravity)
			{
				mobjscale = FindScaleForLanding(landinggap, UniFields.GetFloat(spring.Fields, "mobjscale", 1.0));
				return true;
			}

			double low = MIN_MOBJ_SCALE;
			double high = MAX_MOBJ_SCALE;
			for(int i = 0; i < 24; i++)
			{
				double candidate = (low + high) * 0.5;
				if(landinggap(candidate) < 0.0) low = candidate;
				else high = candidate;
			}
			mobjscale = Math.Round((low + high) * 0.5, 6);
			return true;
		}

		internal static double FindScaleForLanding(Func<double, double> gap, double currentscale)
		{
			currentscale = Math.Max(MIN_MOBJ_SCALE, Math.Min(MAX_MOBJ_SCALE, currentscale));
			double bestscale = currentscale;
			double besterror = Math.Abs(gap(currentscale));
			double rootdistance = double.MaxValue;
			double previous = MIN_MOBJ_SCALE;
			double previousgap = gap(previous);
			for(int i = 0; i <= 32; i++)
			{
				double candidate = MIN_MOBJ_SCALE * Math.Pow(MAX_MOBJ_SCALE / MIN_MOBJ_SCALE, i / 32.0);
				double value = gap(candidate);
				if(rootdistance == double.MaxValue && Math.Abs(value) < besterror)
				{
					bestscale = candidate;
					besterror = Math.Abs(value);
				}
				if(value == 0.0 || (value < 0.0 && previousgap > 0.0) || (value > 0.0 && previousgap < 0.0))
				{
					double low = previous;
					double high = candidate;
					for(int step = 0; step < 24 && value != 0.0; step++)
					{
						double mid = (low + high) * 0.5;
						if((gap(mid) < 0.0) == (previousgap < 0.0)) low = mid;
						else high = mid;
					}
					double root = value == 0.0 ? candidate : (low + high) * 0.5;
					double distance = Math.Abs(Math.Log(root / currentscale));
					if(distance < rootdistance)
					{
						rootdistance = distance;
						bestscale = root;
					}
				}
				previous = candidate;
				previousgap = value;
			}
			return Math.Round(bestscale, 6);
		}

		// Keep the editor handle usable when the physical preview hits a wall or an
		// FOF. The rendered path still ends at the real impact, while this second,
		// collision-free pass finds the landing point implied by the spring's angle
		// and scale. Otherwise the draggable handle jumps back onto the obstacle and
		// makes it unnecessarily difficult to increase the spring enough to clear it.
		private static Vector3D GetUnobstructedTarget(Vector3D start,
			Vector3D initialvelocity, Sector startsector,
			Func<Vector2D, Sector> sectorlookup, bool reversegravity,
			double playerheight, double playerscale, Func<Sector, bool, Plane> planes)
		{
			Vector3D position = start;
			Vector3D velocity = initialvelocity;
			double previoussupport = GetSupportZ(startsector, position,
				reversegravity, playerheight, start.z, planes);

			for(int tic = 0; tic < MAX_SIMULATION_TICS; tic++)
			{
				Vector3D previous = position;
				position += velocity;
				Sector sector = sectorlookup(position);
				if(sector == null) return position;

				double support = GetSupportZ(sector, position, reversegravity,
					playerheight, previoussupport, planes);
				double previousgap = reversegravity ? previoussupport - previous.z : previous.z - previoussupport;
				double currentgap = reversegravity ? support - position.z : position.z - support;
				bool movingtowardsupport = reversegravity ? velocity.z >= 0.0 : velocity.z <= 0.0;
				if(movingtowardsupport && currentgap <= 0.0 && previousgap >= 0.0)
				{
					double gapchange = previousgap - currentgap;
					double fraction = (Math.Abs(gapchange) > 0.0001
						? previousgap / gapchange : 1.0);
					fraction = Math.Max(0.0, Math.Min(1.0, fraction));
					position = previous + (position - previous) * fraction;
					position.z = previoussupport + (support - previoussupport) * fraction;
					return position;
				}

				previoussupport = support;
				velocity.z += (reversegravity ? 1.0 : -1.0) * BASE_GRAVITY
					* playerscale * GetGravityFactor(sector);
			}

			return position;
		}

		private static bool TryGetDefinition(int type, out SpringDefinition definition)
		{
			definition = new SpringDefinition();
			switch(type)
			{
				case 550: definition.Kind = SRB2SpringKind.Vertical; definition.VerticalSpeed = 20.0; definition.Color = new PixelColor(255, 255, 218, 32); return true;
				case 551: definition.Kind = SRB2SpringKind.Vertical; definition.VerticalSpeed = 32.0; definition.Color = new PixelColor(255, 255, 64, 64); return true;
				case 552: definition.Kind = SRB2SpringKind.Vertical; definition.VerticalSpeed = 11.0; definition.Color = new PixelColor(255, 72, 150, 255); return true;
				case 555: definition.Kind = SRB2SpringKind.Diagonal; definition.VerticalSpeed = 20.0; definition.HorizontalSpeed = 20.0; definition.Color = new PixelColor(255, 255, 218, 32); return true;
				case 556: definition.Kind = SRB2SpringKind.Diagonal; definition.VerticalSpeed = 32.0; definition.HorizontalSpeed = 32.0; definition.Color = new PixelColor(255, 255, 64, 64); return true;
				case 557: definition.Kind = SRB2SpringKind.Diagonal; definition.VerticalSpeed = 11.0; definition.HorizontalSpeed = 11.0; definition.Color = new PixelColor(255, 72, 150, 255); return true;
				case 558: definition.Kind = SRB2SpringKind.Horizontal; definition.HorizontalSpeed = 36.0; definition.Color = new PixelColor(255, 255, 218, 32); return true;
				case 559: definition.Kind = SRB2SpringKind.Horizontal; definition.HorizontalSpeed = 72.0; definition.Color = new PixelColor(255, 255, 64, 64); return true;
				case 560: definition.Kind = SRB2SpringKind.Horizontal; definition.HorizontalSpeed = 11.0; definition.Color = new PixelColor(255, 72, 150, 255); return true;
				case 1133: definition.Kind = SRB2SpringKind.Vertical; definition.VerticalSpeed = 11.0; definition.Color = new PixelColor(255, 72, 150, 255); return true;
				case 1134: definition.Kind = SRB2SpringKind.Vertical; definition.VerticalSpeed = 20.0; definition.Color = new PixelColor(255, 255, 218, 32); return true;
				case 1135: definition.Kind = SRB2SpringKind.Vertical; definition.VerticalSpeed = 32.0; definition.Color = new PixelColor(255, 255, 64, 64); return true;
				default: return false;
			}
		}

		private static double GetEffectiveAngle(Thing spring, SpringDefinition definition)
		{
			double angle = spring.Angle;
			if(definition.Kind == SRB2SpringKind.Diagonal && (spring.Args[0] & 2) != 0)
				angle += EXTRA_DIAGONAL_ANGLE;
			return angle;
		}

		private static double GetLaunchZ(Thing spring, SpringDefinition definition,
			Sector sector, double localmobjscale, double playerheight, Func<Sector, bool, Plane> planes = null)
		{
			ThingTypeInfo info = General.Map.Data.GetThingInfo(spring.Type);
			double floor = GetFloorZ(sector, spring.Position, 0.0, planes);
			double ceiling = GetCeilingZ(sector, spring.Position, floor + 1024.0, planes);
			double currenteffectivescale = Math.Max(0.001, spring.GetEffectiveObjectScale());
			double unscaledheight = spring.Height / currenteffectivescale;
			double desiredscale = Math.Max(0.001, General.Map.Data.MapInfo.ObjectScale)
				* localmobjscale * spring.ActionScale;
			double springheight = unscaledheight * desiredscale;
			bool absolutez = spring.AbsoluteZ || (info != null && info.AbsoluteZ);
			double z;
			if(absolutez)
				z = spring.Position.z - (spring.IsFlipped ? springheight : 0.0);
			else if(spring.IsFlipped)
				z = ceiling - spring.Position.z - springheight;
			else
				z = floor + spring.Position.z;

			if(definition.Kind != SRB2SpringKind.Horizontal)
			{
				z += spring.IsFlipped ? -playerheight - LAUNCH_EPSILON : springheight + LAUNCH_EPSILON;
			}
			else
			{
				z += springheight * 0.5;
			}
			return z;
		}

		private static bool TryGetBlockingWall(Sector sector, Vector3D from,
			Vector3D to, double playerheight, out Vector3D impact, Func<Sector, bool, Plane> planes)
		{
			impact = new Vector3D();
			if(sector == null || sector.IsDisposed
				|| (Math.Abs(to.x - from.x) < 0.0001 && Math.Abs(to.y - from.y) < 0.0001))
				return false;

			Line2D movement = new Line2D(new Vector2D(from), new Vector2D(to));
			double bestfraction = double.MaxValue;
			foreach(Sidedef side in sector.Sidedefs)
			{
				if(side == null || side.IsDisposed || side.Line == null || side.Line.IsDisposed) continue;

				double movementfraction;
				double boundaryfraction;
				if(!side.Line.Line.GetIntersection(movement, out movementfraction, out boundaryfraction)
					|| movementfraction <= 0.00001 || movementfraction > 1.0
					|| movementfraction >= bestfraction) continue;

				Vector3D candidate = from + (to - from) * movementfraction;
				Sidedef other = side.Other;
				bool blocked = side.Line.IsFlagSet(General.Map.Config.ImpassableFlag) || other == null
					|| other.IsDisposed || other.Sector == null || other.Sector.IsDisposed;
				if(!blocked)
				{
					double openingbottom = Math.Max(GetFloorZ(sector, candidate, candidate.z, planes),
						GetFloorZ(other.Sector, candidate, candidate.z, planes));
					double openingtop = Math.Min(GetCeilingZ(sector, candidate, candidate.z + playerheight, planes),
						GetCeilingZ(other.Sector, candidate, candidate.z + playerheight, planes));
					blocked = candidate.z < openingbottom - 0.01
						|| candidate.z + playerheight > openingtop + 0.01;
				}

				if(blocked)
				{
					bestfraction = movementfraction;
					impact = candidate;
				}
			}

			return bestfraction != double.MaxValue;
		}

		private static double GetFloorZ(Sector sector, Vector3D position, double fallback, Func<Sector, bool, Plane> planes = null)
		{
			if(sector == null || sector.IsDisposed) return fallback;
			return (planes != null ? planes(sector, false) : Sector.GetFloorPlane(sector)).GetZ(position);
		}

		private static double GetCeilingZ(Sector sector, Vector3D position, double fallback, Func<Sector, bool, Plane> planes = null)
		{
			if(sector == null || sector.IsDisposed) return fallback;
			return (planes != null ? planes(sector, true) : Sector.GetCeilingPlane(sector)).GetZ(position);
		}

		private static double GetSupportZ(Sector sector, Vector3D position,
			bool flipped, double playerheight, double fallback, Func<Sector, bool, Plane> planes = null)
		{
			return flipped ? GetCeilingZ(sector, position, fallback + playerheight, planes) - playerheight
				: GetFloorZ(sector, position, fallback, planes);
		}

		internal static double GetApexTics(double speed, double gravity)
		{
			return gravity > 0.0001 ? Math.Min(MAX_SIMULATION_TICS, Math.Ceiling(speed / gravity)) : MAX_SIMULATION_TICS;
		}

		internal static double GetApexRise(double speed, double gravity)
		{
			double tics = GetApexTics(speed, gravity);
			return tics * speed - gravity * tics * (tics - 1.0) * 0.5;
		}

		internal static bool TryGetPlaneCrossing(double fromgap, double togap, out double fraction)
		{
			fraction = 0.0;
			if(fromgap < -0.01 || togap > 0.0 || togap >= fromgap) return false;
			fraction = Math.Max(0.0, Math.Min(1.0, fromgap / (fromgap - togap)));
			return true;
		}

		internal static bool TryGetSectorPlaneCollision(Sector sector, Vector3D from, Vector3D to,
			bool flipped, double playerheight, Func<Sector, bool, Plane> planes,
			out Vector3D impact, out bool landing)
		{
			impact = new Vector3D();
			landing = false;
			double floorfrom = planes(sector, false).GetZ(from);
			double floorto = planes(sector, false).GetZ(to);
			double ceilingfrom = planes(sector, true).GetZ(from);
			double ceilingto = planes(sector, true).GetZ(to);
			double fraction;
			double best = double.MaxValue;
			if(TryGetPlaneCrossing(from.z - floorfrom, to.z - floorto, out fraction))
			{
				best = fraction;
				impact = from + (to - from) * fraction;
				impact.z = floorfrom + (floorto - floorfrom) * fraction;
				landing = !flipped;
			}
			if(TryGetPlaneCrossing(ceilingfrom - from.z - playerheight,
				ceilingto - to.z - playerheight, out fraction) && fraction < best)
			{
				best = fraction;
				impact = from + (to - from) * fraction;
				impact.z = ceilingfrom + (ceilingto - ceilingfrom) * fraction - playerheight;
				landing = flipped;
			}
			return best != double.MaxValue;
		}

		public static bool TryGetHeightAdjustment(Thing spring, double targetz,
			Func<Vector2D, Sector> sectorlookup, double contactz, out double mobjscale, bool reversegravity = false)
		{
			mobjscale = double.NaN;
			SpringDefinition definition;
			if(!IsSpring(spring) || !TryGetDefinition(spring.Type, out definition)
				|| definition.Kind == SRB2SpringKind.Horizontal || double.IsNaN(targetz)
				|| spring.IsFlipped != reversegravity) return false;
			double playerscale = Math.Max(0.001, General.Map.Data.MapInfo.ObjectScale);
			double localheight = spring.Height / Math.Max(0.001, spring.GetObjectScale());
			double currentmobjscale = UniFields.GetFloat(spring.Fields, "mobjscale", 1.0);
			double sign = spring.IsFlipped ? -1.0 : 1.0;
			double anchor = contactz - sign * localheight * playerscale * currentmobjscale;
			double gravity = BASE_GRAVITY * playerscale * GetGravityFactor(sectorlookup(spring.Position));
			mobjscale = FindScaleForHeight(anchor, localheight * playerscale,
				definition.VerticalSpeed * playerscale, gravity, spring.IsFlipped, targetz);
			return true;
		}

		internal static double FindScaleForHeight(double anchor, double heightperscale,
			double launchspeed, double gravity, bool flipped, double targetz)
		{
			double sign = flipped ? -1.0 : 1.0;
			double low = MIN_MOBJ_SCALE;
			double high = MAX_MOBJ_SCALE;
			for(int i = 0; i < 28; i++)
			{
				double candidate = (low + high) * 0.5;
				double speed = launchspeed * Math.Sqrt(candidate);
				double peak = sign * anchor + heightperscale * candidate + GetApexRise(speed, gravity);
				if(peak < sign * targetz) low = candidate;
				else high = candidate;
			}
			return Math.Round((low + high) * 0.5, 6);
		}

		private static double GetGravityFactor(Sector sector)
		{
			if(sector == null || sector.IsDisposed) return 1.0;
			double factor = UniFields.GetFloat(sector.Fields, "gravity", 1.0);
			return Math.Max(0.0, Math.Abs(factor));
		}
	}
}
