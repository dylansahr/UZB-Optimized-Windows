using System.Reflection;
using System.Runtime.CompilerServices;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.VisualModes;

namespace Builder.Tests;

public class VisualGeometryRegistrationTests
{
	private sealed class Surface : VisualGeometry
	{
		public Surface(VisualSector sector, Sidedef? side = null) : base(sector, side) { }
		public override void PerformAutoSelection() { }
	}

	// The registration logic is independent of a GPU. Supply its empty collections
	// directly, avoiding a graphics device or editor window in the regression test.
	private static VisualSector EmptySector()
	{
		VisualSector sector = (VisualSector)RuntimeHelpers.GetUninitializedObject(typeof(VisualSector));
		void Set(string field, object value) => typeof(VisualSector)
			.GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(sector, value);
		Set("allgeometry", new List<VisualGeometry>());
		Set("fixedgeometry", new List<VisualGeometry>());
		Set("sidedefgeometry", new Dictionary<Sidedef, List<VisualGeometry>>());
		return sector;
	}

	[Fact]
	public void TextureCompletionCanRestoreAClippedWallWithoutDuplicatingIt()
	{
		VisualSector sector = EmptySector();
		Sidedef side = (Sidedef)RuntimeHelpers.GetUninitializedObject(typeof(Sidedef));
		Surface wall = new(sector, side);
		sector.SetGeometryPresent(wall, true);
		sector.SetGeometryPresent(wall, true);
		Assert.Same(wall, Assert.Single(sector.GetSidedefGeometry(side)));
		Assert.Same(wall, Assert.Single(sector.AllGeometry));
		sector.SetGeometryPresent(wall, false);
		Assert.Empty(sector.GetSidedefGeometry(side));
		Assert.Empty(sector.AllGeometry);
		sector.SetGeometryPresent(wall, true);
		Assert.Same(wall, Assert.Single(sector.GetSidedefGeometry(side)));
	}

	[Fact]
	public void RefreshingOneSurfacePreservesOtherWallsAndPlanes()
	{
		VisualSector sector = EmptySector();
		Sidedef side = (Sidedef)RuntimeHelpers.GetUninitializedObject(typeof(Sidedef));
		Surface floor = new(sector);
		Surface wall = new(sector, side);
		Surface fof = new(sector, side);
		sector.AddGeometry(floor);
		sector.AddGeometry(wall);
		sector.AddGeometry(fof);
		sector.SetGeometryPresent(fof, false);
		Assert.Same(floor, Assert.Single(sector.FixedGeometry));
		Assert.Same(wall, Assert.Single(sector.GetSidedefGeometry(side)));
		Assert.Equal(2, sector.AllGeometry.Count);
		sector.SetGeometryPresent(fof, true);
		Assert.Equal(2, sector.GetSidedefGeometry(side).Count);
	}

	[Fact]
	public void SurfaceCannotBeAddedToAnotherSectorsDrawList()
	{
		VisualSector owner = EmptySector();
		VisualSector other = EmptySector();
		Surface floor = new(owner);
		other.SetGeometryPresent(floor, true);
		Assert.Empty(other.AllGeometry);
		Assert.Empty(other.FixedGeometry);
	}
}
