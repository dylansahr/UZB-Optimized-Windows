using System.Runtime.CompilerServices;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.Map;

namespace Builder.Tests;

public class ThingsFilterVersionTests
{
	private sealed class Filter : ThingsFilter
	{
		public void Apply(Dictionary<Thing, bool> states)
		{
			Dictionary<Thing, bool> previous = thingsvisiblestate;
			thingsvisiblestate = states;
			UpdateVisibilityVersion(previous);
		}
	}

	private static Thing Thing() => (Thing)RuntimeHelpers.GetUninitializedObject(typeof(Thing));

	[Fact]
	public void EqualVisibleCountsDoNotHideChangedFilterMembership()
	{
		Thing first = Thing(), second = Thing();
		Filter filter = new();
		filter.Apply(new() { { first, true }, { second, false } });
		long before = filter.VisibilityVersion;
		filter.Apply(new() { { first, false }, { second, true } });
		Assert.NotEqual(before, filter.VisibilityVersion);
	}

	[Fact]
	public void ReapplyingUnchangedVisibilityDoesNotInvalidateTheScene()
	{
		Thing first = Thing(), second = Thing();
		Filter filter = new();
		filter.Apply(new() { { first, true }, { second, false } });
		long before = filter.VisibilityVersion;
		filter.Apply(new() { { second, false }, { first, true } });
		Assert.Equal(before, filter.VisibilityVersion);
	}

	[Fact]
	public void ReplacedThingsInvalidateTheVisibilityCacheEvenAtTheSameIndex()
	{
		Thing original = Thing(), restored = Thing();
		Assert.Equal(original.Index, restored.Index);
		Filter filter = new();
		filter.Apply(new() { { original, true } });
		long before = filter.VisibilityVersion;
		filter.Apply(new() { { restored, true } });
		Assert.NotEqual(before, filter.VisibilityVersion);
	}

	[Fact]
	public void HidingAllThingsInvalidatesTheSceneOnce()
	{
		Filter filter = new();
		filter.Apply(new() { { Thing(), true } });
		long before = filter.VisibilityVersion;
		filter.Apply(new());
		Assert.NotEqual(before, filter.VisibilityVersion);
		before = filter.VisibilityVersion;
		filter.Apply(new());
		Assert.Equal(before, filter.VisibilityVersion);
	}
}
