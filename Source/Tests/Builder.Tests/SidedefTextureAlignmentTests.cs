using System.Reflection;
using System.Runtime.CompilerServices;
using CodeImp.DoomBuilder.BuilderModes;
using CodeImp.DoomBuilder.Map;

namespace Builder.Tests;

public class SidedefTextureAlignmentTests
{
	private static Sidedef Side()
	{
		Sidedef side = (Sidedef)RuntimeHelpers.GetUninitializedObject(typeof(Sidedef));
		typeof(MapElement).GetField("fields", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(side, new UniFields());
		return side;
	}

	[Fact]
	public void ProtectedFofSourceCannotBeMovedThroughAnotherFace()
	{
		Sidedef source = Side();
		UniFields.SetFloat(source.Fields, "offsetx_mid", 17.0);
		SidedefTextureAlignment edits = new();
		edits.Protect(source, "offsetx_mid", "offsety_mid", "scalex_mid");
		edits.Set(source, "offsetx_mid", 95.0, 128.0);
		edits.Set(source, "offsety_mid", 64.0, 128.0);
		edits.Set(source, "scalex_mid", 2.0);
		Assert.Empty(edits.Apply(() => throw new Exception("A reference-only operation must not create undo.")));
		Assert.Equal(17.0, UniFields.GetFloat(source.Fields, "offsetx_mid"));
	}

	[Theory]
	[InlineData(32.0, 32.0)]
	[InlineData(160.0, 32.0)]
	[InlineData(-96.0, 32.0)]
	public void AlreadyAlignedPeriodicOffsetsDoNotCreateUndo(double original, double desired)
	{
		Sidedef side = Side();
		UniFields.SetFloat(side.Fields, "offsetx_mid", original);
		SidedefTextureAlignment edits = new();
		edits.Set(side, "offsetx_mid", desired, 128.0);
		Assert.Empty(edits.Apply(() => throw new Exception("An unchanged texture must not create undo.")));
		Assert.Equal(original, UniFields.GetFloat(side.Fields, "offsetx_mid"));
	}

	[Fact]
	public void MultipleChangedFacesRecordOneUndoAndOnlyTouchedSides()
	{
		Sidedef first = Side(), second = Side(), unchanged = Side();
		SidedefTextureAlignment edits = new();
		edits.Set(first, "offsetx_mid", 33.0, 128.0);
		edits.Set(first, "offsety_mid", 9.0, 128.0);
		edits.Set(second, "offsetx_mid", 81.0, 128.0);
		edits.Set(unchanged, "offsetx_mid", 0.0, 128.0);
		int undos = 0;
		HashSet<Sidedef> changed = edits.Apply(() => undos++);
		Assert.Equal(1, undos);
		Assert.Equal(2, changed.Count);
		Assert.DoesNotContain(unchanged, changed);
		Assert.Equal(9.0, UniFields.GetFloat(first.Fields, "offsety_mid"));
		Assert.Empty(edits.Apply(() => throw new Exception("Reapplying alignment must be a no-op.")));
	}

	[Fact]
	public void PlanningDoesNotMutateOffsetsBeforeUndoIsRecorded()
	{
		Sidedef side = Side();
		SidedefTextureAlignment edits = new();
		edits.Set(side, "offsetx_mid", 96.0, 128.0);
		Assert.Empty(side.Fields);
		edits.Apply(() => Assert.Empty(side.Fields));
		Assert.Equal(96.0, UniFields.GetFloat(side.Fields, "offsetx_mid"));
	}

	[Fact]
	public void DefaultAndUnrequestedFieldsArePreserved()
	{
		Sidedef side = Side();
		UniFields.SetFloat(side.Fields, "offsetx_mid", 7.0);
		UniFields.SetFloat(side.Fields, "offsetx_bottom", 19.0);
		SidedefTextureAlignment edits = new();
		edits.Protect(side, "offsetx_mid");
		edits.Set(side, "offsetx_mid", 32.0, 128.0);
		edits.Set(side, "offsetx_top", 4.0, 128.0);
		edits.Set(side, "scalex_top", 1.0);
		edits.Apply(() => { });
		Assert.Equal(7.0, UniFields.GetFloat(side.Fields, "offsetx_mid"));
		Assert.Equal(19.0, UniFields.GetFloat(side.Fields, "offsetx_bottom"));
		Assert.False(side.Fields.ContainsKey("scalex_top"));
	}

	[Fact]
	public void ReturningToTheOriginalValueCancelsAPlannedWrite()
	{
		Sidedef side = Side();
		SidedefTextureAlignment edits = new();
		edits.Set(side, "offsetx_mid", 24.0, 128.0);
		edits.Set(side, "offsetx_mid", 0.0, 128.0);
		Assert.Empty(edits.Apply(() => throw new Exception("A cancelled change must not create undo.")));
	}

	[Fact]
	public void UnwrappedMidtexturePositionIsNotTreatedAsARepeatingOffset()
	{
		Sidedef side = Side();
		UniFields.SetFloat(side.Fields, "offsety_mid", 128.0);
		SidedefTextureAlignment edits = new();
		edits.Set(side, "offsety_mid", 0.0);
		int undos = 0;
		Assert.Contains(side, edits.Apply(() => undos++));
		Assert.Equal(1, undos);
		Assert.Equal(0.0, UniFields.GetFloat(side.Fields, "offsety_mid"));
	}

	[Fact]
	public void MirroredTextureOffsetsKeepTheSameRepeatPeriod()
	{
		Assert.True(SidedefTextureAlignment.Equivalent(160.0, 32.0, -128.0));
		Assert.False(SidedefTextureAlignment.Equivalent(161.0, 32.0, -128.0));
	}
}
