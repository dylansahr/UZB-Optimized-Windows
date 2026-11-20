using System.Reflection;
using System.Runtime.CompilerServices;
using CodeImp.DoomBuilder.BuilderModes;
using CodeImp.DoomBuilder.Map;

namespace Builder.Tests;

public class FOFFaceOffsetTests
{
	private static void Field(object item, string name, object value)
	{
		for(Type? type = item.GetType(); type != null; type = type.BaseType)
		{
			FieldInfo? field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
			if(field != null) { field.SetValue(item, value); return; }
		}
		throw new MissingFieldException(name);
	}
	private static T Raw<T>() where T : MapElement
	{
		T item = (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
		GC.SuppressFinalize(item);
		Field(item, "fields", new UniFields());
		return item;
	}
	private static Sector Sector(int tag)
	{
		Sector sector = Raw<Sector>(); Field(sector, "tags", new List<int> { tag }); return sector;
	}
	private static (Sidedef outside, Sidedef owner) Face(Sector target)
	{
		Linedef line = Raw<Linedef>();
		Sidedef outside = Raw<Sidedef>(), owner = Raw<Sidedef>();
		Field(outside, "linedef", line); Field(owner, "linedef", line);
		Field(outside, "sector", Sector(0)); Field(owner, "sector", target);
		Field(line, "front", outside); Field(line, "back", owner);
		return (outside, owner);
	}
	private static Linedef Control()
	{
		Linedef line = Raw<Linedef>(); Sidedef source = Raw<Sidedef>();
		Field(source, "linedef", line); Field(source, "sector", Sector(0));
		Field(line, "front", source); Field(line, "action", 100);
		Field(line, "flags", new Dictionary<string, bool>());
		Field(line, "args", new[] { 7, 255, 0, 0, 0, 0, 0, 0, 0, 0 });
		return line;
	}

	[Fact]
	public void BoundaryFacesUseTheSameControlOffsets()
	{
		Sector target = Sector(7);
		var first = Face(target); var second = Face(target);
		Linedef control = Control();
		UniFields.SetFloat(control.Front.Fields, "offsetx_mid", 32);
		UniFields.SetFloat(control.Front.Fields, "offsety_mid", 16);
		Assert.Equal(32, SRB2FOFOffsets.Get(first.outside, control).x);
		Assert.Equal(16, SRB2FOFOffsets.Get(first.outside, control).y);
		Assert.Equal(32, SRB2FOFOffsets.Get(second.outside, control).x);
		Assert.Equal(16, SRB2FOFOffsets.Get(second.outside, control).y);
	}

	[Fact]
	public void DifferentControlsKeepTheirOwnOffsets()
	{
		var face = Face(Sector(7));
		Linedef first = Control(), second = Control();
		UniFields.SetFloat(face.outside.Fields, "offsetx_mid", 23);
		UniFields.SetFloat(face.outside.Fields, "offsety_mid", 41);
		UniFields.SetFloat(first.Front.Fields, "offsetx_mid", 32);
		UniFields.SetFloat(first.Front.Fields, "offsety_mid", 16);
		UniFields.SetFloat(second.Front.Fields, "offsetx_mid", 96);
		UniFields.SetFloat(second.Front.Fields, "offsety_mid", 48);
		Assert.Equal(55, SRB2FOFOffsets.Get(face.outside, first).x);
		Assert.Equal(16, SRB2FOFOffsets.Get(face.outside, first).y);
		Assert.Equal(119, SRB2FOFOffsets.Get(face.outside, second).x);
		Assert.Equal(48, SRB2FOFOffsets.Get(face.outside, second).y);
		Assert.Equal(41, UniFields.GetFloat(face.outside.Fields, "offsety_mid"));
		Assert.Equal(23, UniFields.GetFloat(face.outside.Fields, "offsetx_mid"));
	}

	[Fact]
	public void BothVisualCopiesReadTheCurrentControlFields()
	{
		var face = Face(Sector(7)); Linedef control = Control();
		UniFields.SetFloat(control.Front.Fields, "offsetx_mid", 33.125);
		UniFields.SetFloat(control.Front.Fields, "offsety_mid", 18.75);
		Assert.Equal(33.125, SRB2FOFOffsets.Get(face.owner, control).x);
		Assert.Equal(18.75, SRB2FOFOffsets.Get(face.owner, control).y);
		UniFields saved = new(control.Front.Fields);
		control.Front.Fields.Clear();
		Assert.Equal(0, SRB2FOFOffsets.Get(face.outside, control).x);
		Field(control.Front, "fields", saved);
		Assert.Equal(33.125, SRB2FOFOffsets.Get(face.outside, control).x);
	}

	[Fact]
	public void AligningSharedControlFacesKeepsTheReference()
	{
		Sector target = Sector(7); Linedef control = Control();
		var first = Face(target); var second = Face(target);
		UniFields.SetFloat(control.Front.Fields, "offsetx_mid", 12);
		SidedefTextureAlignment edits = new();
		edits.Protect(SRB2FOFOffsets.Source(first.outside, control), "offsetx_mid");
		edits.Set(SRB2FOFOffsets.Source(second.outside, control), "offsetx_mid", 32, 128);
		Assert.Empty(edits.Apply(() => throw new Exception("The shared reference cannot be changed.")));
		Assert.Equal(12, SRB2FOFOffsets.Get(first.outside, control).x);
		Assert.Equal(12, SRB2FOFOffsets.Get(second.outside, control).x);
	}

	[Fact]
	public void PeriodicallyEquivalentControlOffsetDoesNotCreateUndo()
	{
		var face = Face(Sector(7)); Linedef control = Control();
		UniFields.SetFloat(control.Front.Fields, "offsetx_mid", 160);
		UniFields.SetFloat(control.Front.Fields, "offsety_mid", -96);
		SidedefTextureAlignment edits = new();
		edits.Set(control.Front, "offsetx_mid", 32, 128);
		edits.Set(control.Front, "offsety_mid", 32, 128);
		Assert.Empty(edits.Apply(() => throw new Exception("Already aligned face must be left unchanged.")));
		Assert.Equal(160, SRB2FOFOffsets.Get(face.outside, control).x);
	}
}
