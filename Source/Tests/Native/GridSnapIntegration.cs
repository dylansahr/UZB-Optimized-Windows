using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using System.Windows.Forms;
using CodeImp.DoomBuilder;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Config;

class GridSnapIntegration
{
	static readonly Assembly Core = typeof(General).Assembly;
	static int passed;
	static object Raw(Type type) { object item = FormatterServices.GetUninitializedObject(type); GC.SuppressFinalize(item); return item; }
	static FieldInfo Field(Type type, string name)
	{
		for(; type != null; type = type.BaseType)
		{
			FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
			if(field != null) return field;
		}
		throw new MissingFieldException(name);
	}
	static void Set(object item, string name, object value) { Field(item.GetType(), name).SetValue(item, value); }
	static object Invoke(object item, string name, params object[] args)
	{
		return item.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(item, args);
	}
	static byte[] Finish(object undo)
	{
		Invoke(undo, "FinishRecording");
		return ((MemoryStream)Field(undo.GetType(), "stream").GetValue(undo)).ToArray();
	}
	static byte[] Replay(object undo, byte[] snapshot)
	{
		Invoke(undo, "StartRecording", "Grid integration playback");
		Invoke(undo, "PlaybackStream", new MemoryStream(snapshot));
		return Finish(undo);
	}
	static void Check(bool result, string message) { if(!result) throw new Exception(message); passed++; Console.WriteLine("PASS " + message); }
	static object Plan(MapSet map, double spacing)
	{
		return Core.GetType("CodeImp.DoomBuilder.Editing.GridSnapPlan").GetMethod("Create").Invoke(null,
			new object[] { map.Vertices, map.Things, spacing, 0.0, new Vector2D(), RectangleF.FromLTRB(-32768,-32768,32767,32767) });
	}
	static object Setup(MapSet map)
	{
		object manager = Raw(typeof(MapManager));
		Field(typeof(General), "map").SetValue(null, manager);
		Set(manager, "maploading", true);
		Set(manager, "map", map);
		object config = Raw(typeof(GameConfiguration));
		Set(manager, "config", config);
		Set(config, "universalmapformat", true);
		Set(config, "start3dmodethingtype", 3328);
		Set(config, "impassableflag", "blocking");
		object info = Raw(typeof(ConfigurationInfo));
		Set(info, "linedefColorPresets", Array.CreateInstance(Core.GetType("CodeImp.DoomBuilder.GZBuilder.Data.LinedefColorPreset"), 0));
		Set(manager, "configinfo", info);
		Set(manager, "io", Raw(Core.GetType("CodeImp.DoomBuilder.IO.UniversalMapSetIO")));
		Set(manager, "undoredo", Raw(Core.GetType("CodeImp.DoomBuilder.Editing.UndoManager")));
		Set(manager, "thingsfilter", Activator.CreateInstance(Core.GetType("CodeImp.DoomBuilder.Editing.NullThingsFilter"), true));
		object renderer = Raw(Core.GetType("CodeImp.DoomBuilder.Rendering.Renderer2D"));
		object surfaces = Raw(Core.GetType("CodeImp.DoomBuilder.Rendering.SurfaceManager"));
		Set(surfaces, "resourcesunloaded", true);
		Set(renderer, "surfaces", surfaces); Set(manager, "renderer2d", renderer);
		return manager;
	}
	[STAThread]
	static int Main(string[] args)
	{
		AppDomain.CurrentDomain.AssemblyResolve += (sender, e) =>
		{
			string path = Path.Combine(args[0], new AssemblyName(e.Name).Name + ".dll");
			return File.Exists(path) ? Assembly.LoadFrom(path) : null;
		};
		try { Run(args); Console.WriteLine(passed + " grid integration checks passed."); return 0; }
		catch(Exception error) { Console.WriteLine(error); return 1; }
	}
	static void Run(string[] args)
	{
		MapSet map = (MapSet)Activator.CreateInstance(typeof(MapSet), true);
		object manager = Setup(map);
		Vertex moving = map.CreateVertex(new Vector2D(3, 5));
		Vertex aligned = map.CreateVertex(new Vector2D(32, -16));
		Thing actor = map.CreateThing(); Set(actor, "type", 1); actor.Move(7, 9, 41.5);
		Thing alignedactor = map.CreateThing(); Set(alignedactor, "type", 1); alignedactor.Move(-8, 12, 16.25);
		object plan = Plan(map, 4);
		MethodInfo apply = typeof(MapManager).GetMethod("ApplyGridSnapPlan", BindingFlags.Instance | BindingFlags.NonPublic);
		object undo = Field(manager.GetType(), "undoredo").GetValue(manager);
		Invoke(undo, "StartRecording", "Snap map to 4 MP grid");
		apply.Invoke(manager, new[] { plan });
		byte[] snapshot = Finish(undo);
		Check(moving.Position == new Vector2D(4, 4) && actor.Position.x == 8 && actor.Position.y == 8,
			"The actual map operation snaps unselected vertices and objects");
		Check(aligned.Position == new Vector2D(32, -16) && alignedactor.Position == new Vector3D(-8, 12, 16.25),
			"Already aligned vertices and objects remain exactly unchanged");
		Check(actor.Position.z == 41.5 && !actor.Selected && !moving.Selected, "Object heights and selection flags are preserved");
		byte[] redo = Replay(undo, snapshot);
		Check(moving.Position == new Vector2D(3, 5) && actor.Position == new Vector3D(7, 9, 41.5),
			"One native undo snapshot restores both vertices and objects together");
		Replay(undo, redo);
		Check(moving.Position == new Vector2D(4, 4) && actor.Position == new Vector3D(8, 8, 41.5),
			"Native redo restores the whole snapping operation together");
		long version = General.Map.ChangeVersion;
		apply.Invoke(manager, new[] { Plan(map, 4) });
		Check(General.Map.ChangeVersion == version, "Repeated snapping of an aligned map performs no writes");
		Vertex collide = map.CreateVertex(new Vector2D(31, -15));
		Invoke(undo, "StartRecording", "Snap and merge vertex");
		apply.Invoke(manager, new[] { Plan(map, 4) });
		snapshot = Finish(undo);
		Check(collide.IsDisposed && !aligned.IsDisposed && aligned.Position == new Vector2D(32, -16),
			"A moved vertex merges into an existing aligned vertex without moving that vertex");
		redo = Replay(undo, snapshot);
		Check(map.Vertices.Count == 3 && map.Vertices.Any(v => v.Position == new Vector2D(31, -15))
			&& !aligned.IsDisposed && aligned.Position == new Vector2D(32, -16), "Undo also restores a vertex removed by merging");
		Replay(undo, redo);
		Check(map.Vertices.Count == 2 && !aligned.IsDisposed, "Redo repeats the merge and preserves the aligned vertex");

		object main = Raw(Core.GetType("CodeImp.DoomBuilder.Windows.MainForm"));
		ToolStripMenuItem edit = new ToolStripMenuItem("Edit"), selection = new ToolStripMenuItem("Snap Selection to Grid");
		edit.DropDownItems.Add(selection);
		Set(main, "menuedit", edit); Set(main, "itemdosnaptogrid", selection);
		main.GetType().GetMethod("AddSnapMapToGridMenu", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(main, null);
		ToolStripMenuItem root = (ToolStripMenuItem)Field(main.GetType(), "snapmaptogrid").GetValue(main);
		Check(root.Text == "Snap Map to Grid" && edit.DropDownItems.IndexOf(root) == 1,
			"The real Edit menu contains a distinct whole-map snapping command");
		int[] sizes = { 1, 2, 4, 8, 16, 32, 64, 128, 256, 512, 1024, 2048, 4096, 8192 };
		Check(root.DropDownItems.Count == sizes.Length + 3
			&& sizes.Select((size, i) => root.DropDownItems[i].Text.StartsWith(size + " MP")).All(x => x),
			"Whole-map menu offers every standard grid size from 1 to 8192 MP");
		ToolStripMenuItem vertices = (ToolStripMenuItem)root.DropDownItems[sizes.Length + 1];
		ToolStripMenuItem things = (ToolStripMenuItem)root.DropDownItems[sizes.Length + 2];
		Check(vertices.Text == "Vertices Only" && things.Text == "Objects Only"
			&& vertices.DropDownItems.Count == sizes.Length && things.DropDownItems.Count == sizes.Length
			&& sizes.Select((size, i) => vertices.DropDownItems[i].Text == size + " MP"
				&& things.DropDownItems[i].Text == size + " MP").All(x => x),
			"Both optional element-specific submenus offer the full size range");
		Check(selection.Tag == null, "Existing snap-selection menu entry is left untouched by the whole-map menu");

		using(ToolStripDropDownButton grid = new ToolStripDropDownButton())
		{
			ToolStripMenuItem customize = new ToolStripMenuItem("Customize...");
			grid.DropDownItems.Add(new ToolStripSeparator());
			grid.DropDownItems.Add(customize);
			Set(main, "buttongrid", grid);
			main.GetType().GetMethod("AddGridSizePresets", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(main, null);
			Check(grid.DropDownItems.Count == sizes.Length + 2 && sizes.Reverse().Select((size, i) =>
				grid.DropDownItems[i].Text == size + " mp" && (string)grid.DropDownItems[i].Tag == size.ToString()).All(x => x),
				"The status bar grid menu offers every standard grid size, largest first");
			Check(grid.DropDownItems[sizes.Length] is ToolStripSeparator && grid.DropDownItems[sizes.Length + 1] == customize,
				"The status bar grid menu keeps Customize below the presets");
		}

		Assembly plugin = Assembly.LoadFrom(Path.Combine(args[0], "Plugins", "BuilderModes.dll"));
		foreach(string name in new[] { "BaseVisualMode", "ThingsMode", "SectorsMode" })
			Check(plugin.GetType("CodeImp.DoomBuilder.BuilderModes." + name).GetMethod("OnMapElementsChanged").DeclaringType.Name == name,
				name + " provides an immediate map-change refresh hook");
	}
}
