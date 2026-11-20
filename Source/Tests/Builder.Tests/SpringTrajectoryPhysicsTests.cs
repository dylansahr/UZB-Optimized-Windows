using System.Reflection;
using System.Runtime.CompilerServices;
using CodeImp.DoomBuilder;
using CodeImp.DoomBuilder.BuilderModes;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;

namespace Builder.Tests;

public class SpringTrajectoryPhysicsTests
{
	private static Plane FlatFloor(double height) => new(new Vector3D(0, 0, 1), -height);
	private static Plane FlatCeiling(double height) => new(new Vector3D(0, 0, -1), height);

	[Fact]
	public void ShiftDoesNotInterruptVisualModeRightDrag()
	{
		Assembly core = typeof(General).Assembly;
		string resource = core.GetManifestResourceNames().Single(name => name.EndsWith(".Actions.cfg"));
		using StreamReader reader = new(core.GetManifestResourceStream(resource)!);
		Configuration config = new();
		Assert.True(config.InputConfiguration(reader.ReadToEnd()));
		CodeImp.DoomBuilder.Actions.Action edit = new(config, "builder_visualedit", "visualedit", 2);
		Assert.True(edit.KeyMatches(2));
		Assert.True(edit.KeyMatches(2 | 65536));
		Assert.False(edit.KeyMatches(2 | 131072));
	}

	private static Thing DirectionalSpring(int type = 555, int flags = 0)
	{
		Thing spring = (Thing)RuntimeHelpers.GetUninitializedObject(typeof(Thing));
		void Set(string field, object value) => typeof(Thing)
			.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(spring, value);
		Set("type", type);
		Set("pos", new Vector3D(128, 256, 0));
		Set("args", new[] { flags, 0, 0, 0, 0, 0, 0, 0, 0, 0 });
		UniFields fields = new();
		UniFields.SetFloat(fields, "mobjscale", 1.75, 1.0);
		typeof(MapElement).GetField("fields", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(spring, fields);
		return spring;
	}

	[Theory]
	[InlineData(350, 20, 10, 40)]
	[InlineData(10, 270, 350, 250)]
	[InlineData(90, 180, 135, 225)]
	public void SelectedSpringsRotateByTheSameAmountAcrossAngleWrap(int sourceAngle, int otherAngle,
		int targetAngle, int expectedOtherAngle)
	{
		Thing source = DirectionalSpring();
		Thing other = DirectionalSpring(556);
		typeof(Thing).GetField("angledoom", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(source, sourceAngle);
		typeof(Thing).GetField("angledoom", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(other, otherAngle);
		UniFields.SetFloat(other.Fields, "mobjscale", 0.5, 1.0);
		Dictionary<Thing, int> rotations = SRB2SpringTrajectory.GetRotationAngles(source, targetAngle, new[] { source, other });
		Assert.Equal(2, rotations.Count);
		Assert.Equal(targetAngle, rotations[source]);
		Assert.Equal(expectedOtherAngle, rotations[other]);
		Assert.Equal(1.75, UniFields.GetFloat(source.Fields, "mobjscale", 1.0));
		Assert.Equal(0.5, UniFields.GetFloat(other.Fields, "mobjscale", 1.0));
	}

	[Fact]
	public void GroupRotationIgnoresDuplicateHandlesAndUnrelatedThings()
	{
		Thing source = DirectionalSpring();
		Thing other = DirectionalSpring(558);
		Thing unrelated = DirectionalSpring(1);
		Dictionary<Thing, int> rotations = SRB2SpringTrajectory.GetRotationAngles(source, 90,
			new[] { source, other, other, unrelated });
		Assert.Equal(2, rotations.Count);
		Assert.Equal(90, rotations[source]);
		Assert.Equal(90, rotations[other]);
		Assert.False(rotations.ContainsKey(unrelated));
	}

	[Fact]
	public void DraggingAnUnselectedSpringDoesNotRotateTheExistingSelection()
	{
		Thing source = DirectionalSpring();
		Thing other = DirectionalSpring(556);
		Dictionary<Thing, int> rotations = SRB2SpringTrajectory.GetRotationAngles(source, 90, new[] { other });
		Assert.Equal(90, Assert.Single(rotations).Value);
		Assert.True(rotations.ContainsKey(source));
	}

	[Fact]
	public void StationaryGroupRotationDoesNotProposeAnyChanges()
	{
		Thing source = DirectionalSpring();
		Thing other = DirectionalSpring(556);
		Assert.Empty(SRB2SpringTrajectory.GetRotationAngles(source, 0, new[] { source, other }));
	}

	[Theory]
	[InlineData(550, 0.125)]
	[InlineData(555, 2.75)]
	[InlineData(558, 1.0)]
	[InlineData(1133, 16.0)]
	public void GroupScalingPreservesEachSpringsSizeRatio(int type, double originalScale)
	{
		Thing source = DirectionalSpring();
		Thing other = DirectionalSpring(type);
		UniFields.SetFloat(other.Fields, "mobjscale", originalScale);
		Dictionary<Thing, double> scales = SRB2SpringTrajectory.GetObjectScales(source, 0.875,
			new[] { source, other, other });
		Assert.Equal(2, scales.Count);
		Assert.Equal(0.875, scales[source]);
		Assert.Equal(originalScale * 0.5, scales[other]);
		Assert.Equal(originalScale, UniFields.GetFloat(other.Fields, "mobjscale", 1.0));
	}

	[Fact]
	public void ShiftDragProposesGroupRotationAndScalingWithoutMovingTheSprings()
	{
		Thing source = DirectionalSpring();
		Thing other = DirectionalSpring(556);
		Thing unrelated = DirectionalSpring(1);
		UniFields.SetFloat(other.Fields, "mobjscale", 0.5);
		typeof(Thing).GetField("angledoom", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(source, 350);
		typeof(Thing).GetField("angledoom", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(other, 20);
		Thing[] selected = { source, other, unrelated };
		Dictionary<Thing, int> angles = SRB2SpringTrajectory.GetRotationAngles(source, 10, selected);
		Dictionary<Thing, double> scales = SRB2SpringTrajectory.GetObjectScales(source, 3.5, selected);
		Assert.Equal(10, angles[source]);
		Assert.Equal(40, angles[other]);
		Assert.Equal(3.5, scales[source]);
		Assert.Equal(1.0, scales[other]);
		Assert.False(scales.ContainsKey(unrelated));
		Assert.Equal(new Vector3D(128, 256, 0), source.Position);
		Assert.Equal(source.Position, other.Position);
	}

	[Fact]
	public void ScalingAnUnselectedHandleLeavesTheExistingSelectionAlone()
	{
		Thing source = DirectionalSpring();
		Thing other = DirectionalSpring(556);
		Dictionary<Thing, double> scales = SRB2SpringTrajectory.GetObjectScales(source, 3.5, new[] { other });
		Assert.Equal(3.5, Assert.Single(scales).Value);
		Assert.True(scales.ContainsKey(source));
	}

	[Theory]
	[InlineData(double.NaN)]
	[InlineData(double.PositiveInfinity)]
	[InlineData(0.0)]
	[InlineData(-1.0)]
	public void RotationOnlyOrInvalidScaleDoesNotResizeTheGroup(double scale)
	{
		Thing source = DirectionalSpring();
		Assert.Empty(SRB2SpringTrajectory.GetObjectScales(source, scale, new[] { source, DirectionalSpring() }));
	}

	[Fact]
	public void GroupScalingHonorsSpringSizeLimits()
	{
		Thing source = DirectionalSpring();
		Thing large = DirectionalSpring(556);
		UniFields.SetFloat(large.Fields, "mobjscale", 12.0);
		Assert.Equal(16.0, SRB2SpringTrajectory.GetObjectScales(source, 3.5, new[] { source, large })[large]);
		Thing small = DirectionalSpring(557);
		UniFields.SetFloat(small.Fields, "mobjscale", 0.075);
		Assert.Equal(0.05, SRB2SpringTrajectory.GetObjectScales(source, 0.875, new[] { source, small })[small]);
		Assert.Empty(SRB2SpringTrajectory.GetObjectScales(source, 1.75, new[] { source, large }));
	}

	[Theory]
	[InlineData(550, 0.125)]
	[InlineData(555, 2.75)]
	[InlineData(558, 1.0)]
	[InlineData(1133, 16.0)]
	public void ResetRestoresDefaultSpringScaleWithoutChangingOtherProperties(int type, double scale)
	{
		Thing spring = DirectionalSpring(type);
		UniFields.SetFloat(spring.Fields, "mobjscale", scale);
		UniFields.SetInteger(spring.Fields, "customvalue", 42);
		typeof(Thing).GetField("angledoom", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(spring, 135);
		Vector3D position = spring.Position;
		Assert.True(SRB2SpringTrajectory.ResetObjectScale(spring));
		Assert.Equal(1.0, UniFields.GetFloat(spring.Fields, "mobjscale", 1.0));
		Assert.False(spring.Fields.ContainsKey("mobjscale"));
		Assert.Equal(42, spring.Fields.GetValue("customvalue", 0));
		Assert.Equal(135, spring.AngleDoom);
		Assert.Equal(position, spring.Position);
		Assert.False(SRB2SpringTrajectory.CanResetObjectScale(spring));
		Assert.False(SRB2SpringTrajectory.ResetObjectScale(spring));
	}

	[Fact]
	public void SpringScaleResetLeavesOtherThingTypesUntouched()
	{
		Thing other = DirectionalSpring(1);
		Assert.False(SRB2SpringTrajectory.CanResetObjectScale(other));
		Assert.False(SRB2SpringTrajectory.ResetObjectScale(other));
		Assert.Equal(1.75, UniFields.GetFloat(other.Fields, "mobjscale", 1.0));
	}

	private sealed class FieldChangeObserver : MapElement
	{
		public System.Action? BeforeChange;
		protected override void BeforePropsChange() => BeforeChange?.Invoke();
	}

	[Fact]
	public void ResetNotifiesTheUndoOwnerBeforeRemovingTheScaleField()
	{
		Thing spring = DirectionalSpring();
		int notifications = 0;
		FieldChangeObserver observer = new()
		{
			BeforeChange = () =>
			{
				notifications++;
				Assert.Equal(1.75, UniFields.GetFloat(spring.Fields, "mobjscale", 1.0));
			}
		};
		typeof(MapElement).GetField("fields", BindingFlags.Instance | BindingFlags.NonPublic)!
			.SetValue(spring, new UniFields(observer, spring.Fields));
		Assert.True(SRB2SpringTrajectory.ResetObjectScale(spring));
		Assert.Equal(1, notifications);
		Assert.False(spring.Fields.ContainsKey("mobjscale"));
	}

	[Theory]
	[InlineData(555)]
	[InlineData(556)]
	[InlineData(557)]
	[InlineData(558)]
	[InlineData(559)]
	[InlineData(560)]
	public void LandingDragDefaultsToRotationWithoutResizing(int type)
	{
		Thing spring = DirectionalSpring(type);
		Assert.True(SRB2SpringTrajectory.TryGetHandleAdjustment(spring, new Vector2D(128, 1256),
			_ => throw new InvalidOperationException("Rotation must not run the scale solver."),
			out int angle, out double scale));
		Assert.Equal(90, angle);
		Assert.True(double.IsNaN(scale));
		Assert.Equal(1.75, UniFields.GetFloat(spring.Fields, "mobjscale", 1.0));
		Assert.Single(spring.Fields);
	}

	[Theory]
	[InlineData(2)]
	[InlineData(1000000)]
	public void RotationDoesNotDependOnTargetDistance(double distance)
	{
		Assert.True(SRB2SpringTrajectory.TryGetHandleAdjustment(DirectionalSpring(),
			new Vector2D(128, 256 + distance), null!, out int angle, out double scale));
		Assert.Equal(90, angle);
		Assert.True(double.IsNaN(scale));
	}

	[Fact]
	public void RotationPreservesExtraDiagonalLaunchAngle()
	{
		double extra = Math.PI / 8.0;
		Vector2D target = new(128 + Math.Cos(extra) * 1000, 256 + Math.Sin(extra) * 1000);
		Assert.True(SRB2SpringTrajectory.TryGetHandleAdjustment(DirectionalSpring(flags: 2), target,
			null!, out int angle, out double scale));
		Assert.Equal(0, angle);
		Assert.True(double.IsNaN(scale));
	}

	[Fact]
	public void ScaleSolverOnlyRunsWhenExplicitlyEnabled()
	{
		int lookups = 0;
		Sector Lookup(Vector2D _) { lookups++; return null!; }
		Thing spring = DirectionalSpring();
		Vector2D target = new(128, 1256);
		Assert.True(SRB2SpringTrajectory.TryGetHandleAdjustment(spring, target, Lookup, out _, out _));
		Assert.Equal(0, lookups);
		Assert.True(SRB2SpringTrajectory.TryGetHandleAdjustment(spring, target, Lookup,
			out int angle, out _, allowscaling: true));
		Assert.Equal(90, angle);
		Assert.Equal(2, lookups);
	}

	[Fact]
	public void DraggingToTheSpringOriginDoesNotProposeAResize()
	{
		Assert.False(SRB2SpringTrajectory.TryGetHandleAdjustment(DirectionalSpring(),
			new Vector2D(128, 256), null!, out _, out double scale));
		Assert.True(double.IsNaN(scale));
	}

	[Theory]
	[InlineData(false, true)]
	[InlineData(true, false)]
	public void BothGravityDirectionsStopAtTheFloor(bool flipped, bool expectedLanding)
	{
		bool hit = SRB2SpringTrajectory.TryGetSectorPlaneCollision(null!,
			new Vector3D(0, 0, 12), new Vector3D(16, 0, -4), flipped, 48,
			(_, ceiling) => ceiling ? FlatCeiling(1024) : FlatFloor(0),
			out Vector3D impact, out bool landing);
		Assert.True(hit);
		Assert.Equal(0, impact.z, 8);
		Assert.Equal(12, impact.x, 8);
		Assert.Equal(expectedLanding, landing);
	}

	[Theory]
	[InlineData(false, false)]
	[InlineData(true, true)]
	public void BothGravityDirectionsStopPlayerHeadAtTheCeiling(bool flipped, bool expectedLanding)
	{
		bool hit = SRB2SpringTrajectory.TryGetSectorPlaneCollision(null!,
			new Vector3D(0, 0, 940), new Vector3D(50, 0, 990), flipped, 48,
			(_, ceiling) => ceiling ? FlatCeiling(1024) : FlatFloor(0),
			out Vector3D impact, out bool landing);
		Assert.True(hit);
		Assert.Equal(976, impact.z, 8);
		Assert.Equal(36, impact.x, 8);
		Assert.Equal(expectedLanding, landing);
	}

	[Fact]
	public void SlopeCanCatchAHorizontalTrajectory()
	{
		Plane slope = new(new Vector3D(0, 0, 0), new Vector3D(32, 0, 32), new Vector3D(0, 32, 0), true);
		Assert.True(SRB2SpringTrajectory.TryGetSectorPlaneCollision(null!,
			new Vector3D(0, 0, 16), new Vector3D(32, 0, 16), true, 48,
			(_, ceiling) => ceiling ? FlatCeiling(1024) : slope,
			out Vector3D impact, out bool landing));
		Assert.Equal(16, impact.x, 8);
		Assert.Equal(16, impact.z, 8);
		Assert.False(landing);
	}

	[Fact]
	public void MovingAwayFromFloorOrCeilingDoesNotBlockLaunch()
	{
		Assert.False(SRB2SpringTrajectory.TryGetSectorPlaneCollision(null!,
			new Vector3D(0, 0, 0), new Vector3D(0, 0, 20), false, 48,
			(_, ceiling) => ceiling ? FlatCeiling(1024) : FlatFloor(0), out _, out _));
		Assert.False(SRB2SpringTrajectory.TryGetSectorPlaneCollision(null!,
			new Vector3D(0, 0, 976), new Vector3D(0, 0, 956), true, 48,
			(_, ceiling) => ceiling ? FlatCeiling(1024) : FlatFloor(0), out _, out _));
	}

	[Theory]
	[InlineData(11, 126.5)]
	[InlineData(20, 410)]
	[InlineData(32, 1040)]
	public void PeakMatchesDiscreteSrb2MovementOrder(double speed, double expected)
	{
		Assert.Equal(expected, SRB2SpringTrajectory.GetApexRise(speed, 0.5), 8);
	}

	[Theory]
	[InlineData(false, 0, 800)]
	[InlineData(true, 1024, 224)]
	public void HeightSolverScalesNormalAndFlippedSpringsSymmetrically(bool flipped, double anchor, double target)
	{
		double scale = SRB2SpringTrajectory.FindScaleForHeight(anchor, 32, 20, 0.5, flipped, target);
		double rise = 32 * scale + SRB2SpringTrajectory.GetApexRise(20 * Math.Sqrt(scale), 0.5);
		double predicted = anchor + (flipped ? -rise : rise);
		Assert.InRange(Math.Abs(predicted - target), 0, 0.001);
		Assert.True(scale > 1);
	}

	[Fact]
	public void HeightSolverHonorsSpringScaleLimits()
	{
		Assert.Equal(0.05, SRB2SpringTrajectory.FindScaleForHeight(0, 32, 20, 0.5, false, -10), 6);
		Assert.Equal(16, SRB2SpringTrajectory.FindScaleForHeight(0, 32, 20, 0.5, false, 1000000), 6);
	}

	[Theory]
	[InlineData(false, 0)]
	[InlineData(true, 48)]
	public void RenderedGuideStartsAtTheDisplayedSpringContact(bool flipped, double renderOffset)
	{
		PixelColor color = new(255, 255, 218, 32);
		SRB2SpringTrajectoryResult trajectory = new(null!, SRB2SpringKind.Vertical, flipped, color, renderOffset);
		trajectory.Points.Add(new Vector3D(100, 200, 512 - renderOffset));
		trajectory.Points.Add(new Vector3D(100, 200, flipped ? 444 : 532));
		trajectory.HeightTarget = trajectory.Points[1];
		List<Line3D> lines = SRB2SpringTrajectory.Create3DLines(trajectory);
		Assert.Equal(512, lines[0].Start.z, 8);
		Assert.Equal(100, lines[0].Start.x, 8);
		Assert.Equal(200, lines[0].Start.y, 8);
	}

	[Fact]
	public void BlockedArcKeepsLandingHandleBeyondTheWallAndMarksActualImpact()
	{
		PixelColor pathColor = new(255, 255, 218, 32);
		PixelColor handleColor = new(255, 255, 255, 255);
		SRB2SpringTrajectoryResult trajectory = new(null!, SRB2SpringKind.Diagonal, false, pathColor, 0);
		trajectory.Points.Add(new Vector3D(0, 0, 32));
		trajectory.Points.Add(new Vector3D(128, 0, 96));
		trajectory.Target = trajectory.Points[1];
		trajectory.Blocked = true;
		trajectory.SetHandleTarget(new Vector3D(800, 0, 0));
		List<Line3D> lines = SRB2SpringTrajectory.Create3DLines(trajectory, 24, handleColor);
		Line3D[] handle = lines.Where(line => line.Color.Equals(handleColor)).ToArray();
		Assert.NotEmpty(handle);
		Assert.All(handle, line => Assert.InRange(line.Start.x, 788, 812));
		Assert.Equal(128, lines[0].End.x, 8);
		Assert.Contains(lines, line => line.Color.r == 255 && line.Color.g == 80 && line.Color.b == 80
			&& Math.Abs(line.Start.x - trajectory.Target.x) <= 6);
	}

	[Theory]
	[InlineData(false, false, true)]
	[InlineData(true, false, false)]
	[InlineData(false, true, false)]
	[InlineData(true, true, true)]
	public void PeakMarkersExistOnlyWhenTheSpringLaunchesAgainstPlayerGravity(bool springFlipped, bool reverseGravity, bool hasPeak)
	{
		SRB2SpringTrajectoryResult trajectory = new(null!, SRB2SpringKind.Diagonal, springFlipped,
			new PixelColor(255, 255, 218, 32), 0) { ReverseGravity = reverseGravity };
		Assert.Equal(hasPeak, trajectory.HasHeightHandle);
		Assert.Equal(hasPeak, SRB2SpringTrajectory.CreateHeightHandleLines(trajectory, trajectory.Color).Count > 0);
	}

	[Theory]
	[InlineData(0.3, 0.25)]
	[InlineData(3.0, 4.0)]
	public void LandingScaleSolverKeepsTheNearestValidSizeWhenTwoSizesReachTheTarget(double current, double expected)
	{
		double scale = SRB2SpringTrajectory.FindScaleForLanding(s => (s - 0.25) * (s - 4.0), current);
		Assert.Equal(expected, scale, 5);
	}

	[Theory]
	[InlineData(0.3, 0.05)]
	[InlineData(50.0, 16.0)]
	public void UnreachableLandingTargetsChooseTheClosestLegalSpringSize(double target, double expected)
	{
		double scale = SRB2SpringTrajectory.FindScaleForLanding(s => s + 1.0 - target, 1.0);
		Assert.Equal(expected, scale, 5);
	}
}
