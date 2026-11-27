using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using CodeImp.DoomBuilder;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;

static class SlopeTextureUsageIntegration
{
	static int passed;
	static object Raw(Type type)
	{
		object value = FormatterServices.GetUninitializedObject(type);
		GC.SuppressFinalize(value);
		return value;
	}
	static void Set(object item, string name, object value)
	{
		Type type = item is Type ? (Type)item : item.GetType();
		for(; type != null; type = type.BaseType)
		{
			FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
			if(field == null) continue;
			field.SetValue(item is Type ? null : item, value);
			return;
		}
		throw new MissingFieldException(name);
	}
	static void Check(bool value, string description)
	{
		if(!value) throw new Exception(description);
		passed++;
		Console.WriteLine("PASS " + description);
	}
	static Sector Sector(int floor, int ceiling)
	{
		Sector sector = (Sector)Raw(typeof(Sector));
		Set(sector, "floorheight", floor);
		Set(sector, "ceilheight", ceiling);
		Set(sector, "tags", new List<int> { 0 });
		Set(sector, "floortexname", "FLOOR");
		Set(sector, "ceiltexname", "CEILING");
		Set(sector, "sidedefs", new LinkedList<Sidedef>());
		return sector;
	}
	static Vertex Vertex(double x, double y)
	{
		Vertex vertex = (Vertex)Raw(typeof(Vertex));
		Set(vertex, "pos", new Vector2D(x, y));
		Set(vertex, "zfloor", double.NaN);
		Set(vertex, "zceiling", double.NaN);
		return vertex;
	}
	static Sidedef Side(Linedef line, Sector sector, bool front)
	{
		Sidedef side = (Sidedef)Raw(typeof(Sidedef));
		Set(side, "linedef", line);
		Set(side, "sector", sector);
		Set(side, "texnamehigh", "WALL");
		Set(side, "texnamelow", "WALL");
		Set(side, "texnamemid", "-");
		Set(side, "longtexnamehigh", 1L);
		Set(side, "longtexnamelow", 1L);
		Set(line, front ? "front" : "back", side);
		((LinkedList<Sidedef>)sector.Sidedefs).AddLast(side);
		return side;
	}
	static Linedef Line(Vertex a, Vertex b, Sector front, Sector back)
	{
		Linedef line = (Linedef)Raw(typeof(Linedef));
		Set(line, "start", a);
		Set(line, "end", b);
		Set(line, "args", new int[10]);
		Set(line, "lengthsqinv", 1.0 / (b.Position - a.Position).GetLengthSq());
		Side(line, front, true);
		if(back != null) Side(line, back, false);
		return line;
	}
	static void Setup()
	{
		MapManager manager = (MapManager)Raw(typeof(MapManager));
		Set(typeof(General), "map", manager);
		Set(manager, "map", Raw(typeof(MapSet)));
		Set(manager, "maploading", true);
		GameConfiguration config = (GameConfiguration)Raw(typeof(GameConfiguration));
		Set(config, "universalmapformat", true);
		Set(config, "enginename", "srb2");
		Set(config, "skyflatname", "F_SKY1");
		Set(manager, "config", config);
		ProgramConfiguration settings = (ProgramConfiguration)Raw(typeof(ProgramConfiguration));
		Set(settings, "autoClearSideTextures", true);
		Set(typeof(General), "settings", settings);
	}
	static void Run()
	{
		Setup();
		Sector left = Sector(0, 128), right = Sector(32, 96);
		Vertex a = Vertex(128, 128), b = Vertex(128, 0);
		Linedef shared = Line(a, b, left, right);
		Line(Vertex(0, 0), Vertex(0, 128), left, null);
		Line(Vertex(256, 128), Vertex(256, 0), right, null);
		Check(shared.Front.LowRequired() && shared.Front.HighRequired(), "Flat steps require their lower and upper textures");
		Check(!shared.Back.LowRequired() && !shared.Back.HighRequired(), "The reverse side of a flat step has no exposed wall");

		Set(shared, "action", 700);
		shared.Args[0] = 1;
		shared.Args[1] = 1;
		Check(!shared.Front.LowRequired() && !shared.Front.HighRequired(), "Action 700 joins are evaluated from the slopes instead of base heights");
		Check(shared.Front.LowRequired(true) && shared.Back.LowRequired(true), "Both sides of a close floor join keep rounding protection");
		Check(shared.Front.HighRequired(true) && shared.Back.HighRequired(true), "Close ceiling joins keep rounding protection");

		shared.Front.RemoveUnneededTextures(false, true, false);
		Check(shared.Front.LowTexture == "WALL" && shared.Front.HighTexture == "WALL", "Forced cleanup preserves slope seam textures");

		Set(left, "floorslope", new Plane(new Vector3D(128, 0, 32), new Vector3D(128, 128, 31.5), new Vector3D(0, 0, 0), true).Normal);
		Plane floor = new Plane(new Vector3D(128, 0, 32), new Vector3D(128, 128, 31.5), new Vector3D(0, 0, 0), true);
		Set(left, "flooroffset", floor.Offset);
		Check(shared.Front.LowRequired(), "A half-unit strip on an Action 700 line requires a lower texture");

		Plane ceiling = new Plane(new Vector3D(128, 0, 96), new Vector3D(128, 128, 96.5), new Vector3D(0, 0, 128), false);
		Set(left, "ceilslope", ceiling.Normal);
		Set(left, "ceiloffset", ceiling.Offset);
		Check(shared.Front.HighRequired(), "A half-unit ceiling strip on an Action 700 line requires an upper texture");

		Set(left, "floorslope", new Vector3D(0, 0, 1));
		Set(left, "flooroffset", -32.0);
		Set(left, "ceilslope", new Vector3D(0, 0, -1));
		Set(left, "ceiloffset", 96.0);
		Check(!shared.Front.LowRequired() && !shared.Front.HighRequired(), "Matching equation slopes have no false base-height fallback");

		Set(shared, "action", 0);
		shared.Front.RemoveUnneededTextures(false, true, false);
		Check(shared.Front.LowTexture == "-" && shared.Front.HighTexture == "-", "Cleanup still removes genuinely unused textures");

		Set(right, "floorheight", 40);
		Check(shared.Front.LowRequired(), "A neighboring floor edit updates usage immediately");
		Set(right, "floorheight", 32);
		Check(!shared.Front.LowRequired(), "Restoring the floor immediately closes the wall again");
		Set(right, "ceiltexname", "F_SKY1");
		Set(right, "ceilheight", 64);
		Check(!shared.Front.HighRequired(), "The existing sky ceiling exception is preserved");

		Linedef single = Line(Vertex(0, 0), Vertex(64, 0), Sector(0, 128), null);
		Check(single.Front.MiddleRequired() && !single.Front.LowRequired() && !single.Front.HighRequired(), "Single-sided wall behavior is preserved");

		Check(single.Front.MiddleRequiredForWarning(), "A visible single-sided wall still requires a middle texture");
		Check(!shared.Front.MiddleRequiredForWarning(), "A two-sided line does not require a middle texture");

		Sector closed = Sector(-272, -272);
		Linedef closedwall = Line(Vertex(0, 0), Vertex(64, 0), closed, null);
		Check(!closedwall.Front.MiddleRequiredForWarning() && closedwall.Front.MiddleRequired(),
			"A zero-height sector skips only the missing-middle warning");
		Set(closed, "ceilheight", -264);
		Check(closedwall.Front.MiddleRequiredForWarning(), "Lifting the ceiling restores the missing-wall warning");
		Set(closed, "ceilheight", -272);
		Check(!closedwall.Front.MiddleRequiredForWarning(), "Closing the wall removes the warning again");

		Plane wedge = new Plane(new Vector3D(0, 0, -272), new Vector3D(64, 0, -264), new Vector3D(0, 64, -272), false);
		Set(closed, "ceilslope", wedge.Normal);
		Set(closed, "ceiloffset", wedge.Offset);
		Check(closedwall.Front.MiddleRequiredForWarning(), "A sloped opening at one endpoint still requires a texture");
		Set(closed, "ceilslope", new Vector3D());

		closed.Tags.Add(17);
		Check(closedwall.Front.MiddleRequiredForWarning(), "A tagged closed sector retains its warning");
		closed.Tags.Remove(17);
		Linedef control = Line(Vertex(0, 64), Vertex(0, 0), closed, null);
		Set(control, "action", 400);
		Check(closedwall.Front.MiddleRequiredForWarning(), "An action on another boundary keeps the closed sector warning");

		Sector closedstep = Sector(0, 0);
		Linedef lowerstep = Line(Vertex(0, 0), Vertex(64, 0), closedstep, Sector(2, 128));
		Linedef upperstep = Line(Vertex(64, 0), Vertex(64, 64), Sector(-128, -2), closedstep);
		Check(lowerstep.Front.LowRequired() && !lowerstep.Front.LowRequiredForWarning(),
			"A closed front sector does not show a missing lower texture");
		Check(upperstep.Back.HighRequired() && !upperstep.Back.HighRequiredForWarning(),
			"A closed back sector does not show a missing upper texture");
		Check(lowerstep.Back.HighRequiredForWarning() && upperstep.Front.LowRequiredForWarning(),
			"The open neighbors still warn about their exposed walls");
		Set(closedstep, "ceilheight", 1);
		Check(lowerstep.Front.LowRequiredForWarning(), "A one-unit opening restores the lower texture warning");
		Set(closedstep, "ceilheight", 0);
		Set(closedstep, "floorheight", -1);
		Check(upperstep.Back.HighRequiredForWarning(), "A one-unit opening restores the upper texture warning");
		Set(closedstep, "floorheight", 0);
		Plane slopedopening = new Plane(new Vector3D(0, 0, 0), new Vector3D(64, 0, 2), new Vector3D(0, 64, 0), false);
		Set(closedstep, "ceilslope", slopedopening.Normal);
		Set(closedstep, "ceiloffset", slopedopening.Offset);
		Check(lowerstep.Front.LowRequiredForWarning(), "Matching base heights still warn where a slope opens the wall");

		Sector flat = Sector(0, 128), neighbor = Sector(0, 128);
		Linedef flatcontrol = Line(Vertex(128, 128), Vertex(128, 0), flat, neighbor);
		Line(Vertex(0, 0), Vertex(0, 128), flat, null);
		Set(flatcontrol, "action", 700);
		flatcontrol.Args[0] = 1;
		flatcontrol.Args[1] = 1;
		Check(!flatcontrol.Front.LowRequired(true) && !flatcontrol.Front.HighRequired(true),
			"An Action 700 control with no height change still permits unused texture cleanup");
	}
	[STAThread]
	static int Main()
	{
		try { Run(); Console.WriteLine(passed + " slope texture checks passed."); return 0; }
		catch(Exception e) { Console.WriteLine(e); return 1; }
	}
}
