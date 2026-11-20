using System.Collections;
using System.Runtime.CompilerServices;
using CodeImp.DoomBuilder.BuilderModes;
using CodeImp.DoomBuilder.Map;

namespace Builder.Tests;

public class SpringPreviewVisibilityTests
{
	private static Thing Thing() => (Thing)RuntimeHelpers.GetUninitializedObject(typeof(Thing));

	[Fact]
	public void EqualCountFiltersWithDifferentThingsInvalidateGuides()
	{
		Thing first = Thing(), second = Thing();
		ICollection<Thing> snapshot = new[] { first };
		Assert.True(SRB2SpringTrajectory.UpdateVisibleThingsSnapshot(ref snapshot, new[] { second }));
		Assert.Same(second, Assert.Single(snapshot));
	}

	[Fact]
	public void RefreshingAnEquivalentFilterPreservesSimulatedGuides()
	{
		Thing first = Thing(), second = Thing();
		ICollection<Thing> snapshot = new[] { first, second };
		ICollection<Thing> refreshed = new List<Thing> { first, second };
		Assert.False(SRB2SpringTrajectory.UpdateVisibleThingsSnapshot(ref snapshot, refreshed));
		Assert.Same(refreshed, snapshot);
		Assert.True(SRB2SpringTrajectory.UpdateVisibleThingsSnapshot(ref snapshot, new[] { second }));
	}

	[Fact]
	public void ClearingAndRestoringAFilterInvalidatesGuides()
	{
		Thing spring = Thing();
		ICollection<Thing> snapshot = new[] { spring };
		Assert.True(SRB2SpringTrajectory.UpdateVisibleThingsSnapshot(ref snapshot, Array.Empty<Thing>()));
		Assert.True(SRB2SpringTrajectory.UpdateVisibleThingsSnapshot(ref snapshot, new[] { spring }));
	}

	[Fact]
	public void ReplacingAThingWithTheSameIndexInvalidatesGuides()
	{
		Thing original = Thing(), restored = Thing();
		Assert.Equal(original.Index, restored.Index);
		ICollection<Thing> snapshot = new[] { original };
		Assert.True(SRB2SpringTrajectory.UpdateVisibleThingsSnapshot(ref snapshot, new[] { restored }));
	}

	[Fact]
	public void FirstVisibleSetInvalidatesAnEmptyCache()
	{
		ICollection<Thing> snapshot = null!;
		Assert.True(SRB2SpringTrajectory.UpdateVisibleThingsSnapshot(ref snapshot, new[] { Thing() }));
	}

	private sealed class NonEnumerableThings : ICollection<Thing>
	{
		public int Count => throw new InvalidOperationException("An unchanged frame must not scan the map.");
		public bool IsReadOnly => true;
		public IEnumerator<Thing> GetEnumerator() => throw new InvalidOperationException("An unchanged frame must not enumerate things.");
		IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
		public void Add(Thing item) => throw new NotSupportedException();
		public void Clear() => throw new NotSupportedException();
		public bool Contains(Thing item) => throw new NotSupportedException();
		public void CopyTo(Thing[] array, int arrayIndex) => throw new NotSupportedException();
		public bool Remove(Thing item) => throw new NotSupportedException();
	}

	[Fact]
	public void OrdinaryRedrawDoesNotRescanTheThingsFilter()
	{
		ICollection<Thing> things = new NonEnumerableThings();
		ICollection<Thing> snapshot = things;
		Assert.False(SRB2SpringTrajectory.UpdateVisibleThingsSnapshot(ref snapshot, things));
	}
}
