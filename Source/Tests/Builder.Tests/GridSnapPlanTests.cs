using System.Drawing;
using System.Reflection;
using System.Runtime.CompilerServices;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;

namespace Builder.Tests;

public class GridSnapPlanTests
{
	private static readonly RectangleF Bounds = RectangleF.FromLTRB(-32768, -32768, 32767, 32767);
	private static void Field(object item, string name, object value)
	{
		for(Type? type = item.GetType(); type != null; type = type.BaseType)
		{
			FieldInfo? field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
			if(field != null) { field.SetValue(item, value); return; }
		}
		throw new MissingFieldException(name);
	}
	private static Vertex Vertex(double x, double y)
	{
		Vertex vertex = (Vertex)RuntimeHelpers.GetUninitializedObject(typeof(Vertex));
		GC.SuppressFinalize(vertex); Field(vertex, "pos", new Vector2D(x, y)); return vertex;
	}
	private static Thing Thing(double x, double y, double z)
	{
		Thing thing = (Thing)RuntimeHelpers.GetUninitializedObject(typeof(Thing));
		GC.SuppressFinalize(thing); Field(thing, "pos", new Vector3D(x, y, z)); return thing;
	}
	[Fact]
	public void PresetsIncludeEveryStandardPowerOfTwoThroughTheMaximum()
	{
		Assert.Equal(new[] { 1, 2, 4, 8, 16, 32, 64, 128, 256, 512, 1024, 2048, 4096, 8192 }, GridSetup.StandardSizes);
		Assert.Equal(GridSetup.MAXIMUM_STANDARD_GRID_SIZE, GridSetup.StandardSizes.Last());
	}
	[Theory]
	[InlineData(3, 5, 4, 4, 4)]
	[InlineData(-3, -7, 4, -4, -8)]
	[InlineData(31, 17, 16, 32, 16)]
	[InlineData(51, -87, 32, 64, -96)]
	[InlineData(1535, -1535, 1024, 1024, -1024)]
	public void OffGridCoordinatesMoveToTheNearestRequestedGrid(double x, double y, double size, double expectedx, double expectedy)
	{
		Vector2D result = GridSnapPlan.Nearest(new Vector2D(x, y), size, 0, new Vector2D(), Bounds);
		Assert.Equal(expectedx, result.x); Assert.Equal(expectedy, result.y);
	}
	[Fact]
	public void EntireMapPlanIncludesUnselectedElementsAndLeavesAlignedElementsAlone()
	{
		Vertex off = Vertex(3, 5), aligned = Vertex(32, -16);
		Thing actor = Thing(7, 9, 41.5), alignedactor = Thing(-8, 12, 16);
		GridSnapPlan plan = GridSnapPlan.Create(new[] { off, aligned }, new[] { actor, alignedactor }, 4, 0, new Vector2D(), Bounds);
		Assert.Single(plan.Vertices); Assert.Single(plan.Things);
		Assert.Equal(new Vector2D(4, 4), plan.Vertices[off]);
		Assert.Equal(new Vector2D(8, 8), plan.Things[actor]);
		Assert.DoesNotContain(aligned, plan.Vertices.Keys); Assert.DoesNotContain(alignedactor, plan.Things.Keys);
		Assert.False(off.Selected); Assert.False(actor.Selected);
		Assert.Equal(new Vector2D(3, 5), off.Position);
		Assert.Equal(new Vector3D(7, 9, 41.5), actor.Position);
	}
	[Fact]
	public void AlreadyAlignedWholeMapProducesNoEdits()
	{
		GridSnapPlan plan = GridSnapPlan.Create(new[] { Vertex(32, -64) }, new[] { Thing(96, 128, 23.75) }, 32, 0, new Vector2D(), Bounds);
		Assert.False(plan.HasChanges);
	}
	[Fact]
	public void TransformedGridIsRespectedWithoutMovingAnAlreadyAlignedPoint()
	{
		double rotation = Math.PI / 4;
		Vector2D origin = new(5.5, -3.2);
		Vector2D exact = new Vector2D(8, 12).GetRotated(rotation) + origin;
		Assert.Equal(exact, GridSnapPlan.Nearest(exact, 4, rotation, origin, Bounds));
		Vector2D input = new Vector2D(7.9, 12.1).GetRotated(rotation) + origin;
		Vector2D result = GridSnapPlan.Nearest(input, 4, rotation, origin, Bounds);
		Assert.True(Vector2D.DistanceSq(exact, result) < 0.000000001);
	}
	[Fact]
	public void BoundaryPointsSnapToAnActualGridPointInsideTheMap()
	{
		Vector2D result = GridSnapPlan.Nearest(new Vector2D(32767, -32768), 32, 0, new Vector2D(), Bounds);
		Assert.Equal(new Vector2D(32736, -32768), result);
		Assert.Equal(0, result.x % 32); Assert.Equal(0, result.y % 32);
	}
	[Fact]
	public void RotatedBoundarySnapStaysOnTheGridAndInsideTheMap()
	{
		double rotation = Math.PI / 4;
		Vector2D point = GridSnapPlan.Nearest(new Vector2D(32767, 32767), 32, rotation, new Vector2D(), Bounds);
		Assert.InRange(point.x, -32768, 32767); Assert.InRange(point.y, -32768, 32767);
		Vector2D local = point.GetRotated(-rotation) / 32;
		Assert.True(Math.Abs(local.x - Math.Round(local.x)) < 0.00000001);
		Assert.True(Math.Abs(local.y - Math.Round(local.y)) < 0.00000001);
	}
	[Theory]
	[InlineData(0)] [InlineData(0.5)] [InlineData(double.NaN)] [InlineData(double.PositiveInfinity)]
	public void InvalidSpacingCannotCreateAPartialEdit(double size)
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => GridSnapPlan.Nearest(new Vector2D(3, 5), size, 0, new Vector2D(), Bounds));
	}
}
