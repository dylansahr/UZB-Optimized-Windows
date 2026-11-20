using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using System.Runtime.Serialization;
using CodeImp.DoomBuilder;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Types;
using CodeImp.DoomBuilder.VisualModes;

static class SlopeRefreshIntegration
{
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    static Assembly plugin;
    static int passed, nextSector;
    static Type PluginType(string name) { return plugin.GetType("CodeImp.DoomBuilder.BuilderModes." + name, true); }
    static object Raw(Type type) { object value = FormatterServices.GetUninitializedObject(type); GC.SuppressFinalize(value); return value; }
    static FieldInfo Field(Type type, string name)
    {
        for(; type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(name, Flags | BindingFlags.DeclaredOnly);
            if(field != null) return field;
        }
        throw new MissingFieldException(name);
    }
    static void Set(object item, string name, object value)
    {
        Field(item is Type ? (Type)item : item.GetType(), name).SetValue(item is Type ? null : item, value);
    }
    static object Get(object item, string name) { return Field(item.GetType(), name).GetValue(item); }
    static object Call(object item, string name, params object[] arguments)
    {
        return item.GetType().GetMethod(name, Flags).Invoke(item, arguments);
    }
    static void Check(bool value, string description)
    {
        if(!value) throw new Exception(description);
        passed++;
        Console.WriteLine("PASS " + description);
    }
    sealed class Renderer : RealProxy
    {
        public Renderer() : base(typeof(IRenderer3D)) { }
        public override IMessage Invoke(IMessage message)
        {
            IMethodCallMessage call = (IMethodCallMessage)message;
            Type result = ((MethodInfo)call.MethodBase).ReturnType;
            object value = result == typeof(void) ? null : result.IsValueType ? Activator.CreateInstance(result) : null;
            if(call.MethodName == "CalculateBrightness") value = Math.Max(0, Math.Min(255, (int)call.Args[0]));
            return new ReturnMessage(value, null, 0, call.LogicalCallContext, call);
        }
    }
    static object Mode()
    {
        object mode = Raw(PluginType("BaseVisualMode"));
        Set(mode, "allsectors", new Dictionary<Sector, VisualSector>());
        Set(mode, "allthings", new Dictionary<Thing, VisualThing>());
        Set(mode, "renderer", new Renderer().GetTransparentProxy());
        Set(mode, "sectordata", Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(Sector), PluginType("SectorData"))));
        return mode;
    }
    static Sector Sector(int floor = 0, int ceiling = 512)
    {
        Sector sector = (Sector)Raw(typeof(Sector));
        Set(sector, "listindex", nextSector++);
        Set(sector, "floorheight", floor); Set(sector, "ceilheight", ceiling);
        Set(sector, "sidedefs", new LinkedList<Sidedef>());
        Set(sector, "tags", new List<int>());
        var fields = new UniFields();
        fields["floorglowcolor"] = new UniValue((int)UniversalType.Integer, -1);
        fields["ceilingglowcolor"] = new UniValue((int)UniversalType.Integer, -1);
        Set(sector, "fields", fields);
        return sector;
    }
    static Vertex Vertex(double x, double y)
    {
        Vertex vertex = (Vertex)Raw(typeof(Vertex)); Set(vertex, "pos", new Vector2D(x, y));
        Set(vertex, "zfloor", double.NaN); Set(vertex, "zceiling", double.NaN);
        return vertex;
    }
    static Linedef Line(Sector front, Sector back = null)
    {
        Linedef line = (Linedef)Raw(typeof(Linedef));
        Vertex a = Vertex(128, 128), b = Vertex(128, 0);
        Set(line, "start", a); Set(line, "end", b); Set(line, "lengthsqinv", 1.0 / 16384.0);
        Set(line, "args", new int[10]);
        if(front != null) Side(line, front, true);
        if(back != null) Side(line, back, false);
        return line;
    }
    static void Side(Linedef line, Sector sector, bool front)
    {
        Sidedef side = (Sidedef)Raw(typeof(Sidedef));
        Set(side, "linedef", line); Set(side, "sector", sector);
        Set(line, front ? "front" : "back", side);
        ((LinkedList<Sidedef>)sector.Sidedefs).AddLast(side);
    }
    static object Data(object mode, Sector sector) { return Call(mode, "GetSectorData", sector); }
    static Plane PlaneOf(object data, bool ceiling = false) { return (Plane)Get(Get(data, ceiling ? "ceiling" : "floor"), "plane"); }
    static bool Updated(object data) { return (bool)Get(data, "updated"); }
    static void Copy(object mode, Linedef line, Dictionary<int, List<Sector>> tags,
        Dictionary<Sector, Sector> floors, Dictionary<Sector, Sector> ceilings)
    {
        Call(mode, "AddSRB2CopySlopes", line, tags, floors, ceilings);
    }
    static void VerifyCopyRules()
    {
        object mode = Mode();
        Sector flat = Sector(), source = Sector(), otherSource = Sector(), target = Sector(), back = Sector();
        Plane floor = new Plane(new Vector3D(0, 0, 0), new Vector3D(128, 0, 64), new Vector3D(0, 128, 0), true);
        Plane ceiling = new Plane(new Vector3D(0, 0, 512), new Vector3D(128, 0, 480), new Vector3D(0, 128, 512), false);
        Set(source, "floorslope", floor.Normal); Set(source, "flooroffset", floor.Offset);
        Set(source, "ceilslope", ceiling.Normal); Set(source, "ceiloffset", ceiling.Offset);
        var floors = new Dictionary<Sector, Sector> { { source, source }, { otherSource, otherSource } };
        var ceilings = new Dictionary<Sector, Sector> { { source, source } };
        var tags = new Dictionary<int, List<Sector>> { { 7, new List<Sector> { flat, target, source } } };
        Linedef copy = Line(target, back); copy.Args[0] = 7; copy.Args[1] = 7; copy.Args[4] = 15;
        Copy(mode, copy, tags, floors, ceilings);
        Check(floors[target] == source && ceilings[target] == source, "Tagged copies skip flat and unresolved self references");
        Check(floors[back] == source && ceilings[back] == source, "Both-direction share flags preserve the assigned source for each surface");
        object data = Data(mode, back); Call(data, "Update");
        Check(PlaneOf(data) == floor && PlaneOf(data, true) == ceiling, "Copied floor and ceiling planes are ready on their first update");
        Linedef keep = Line(otherSource); keep.Args[0] = 7; Copy(mode, keep, tags, floors, ceilings);
        Check(floors[otherSource] == otherSource, "Copy actions preserve an existing slope, including a level slope");
        Sector chain = Sector(); tags[8] = new List<Sector> { back };
        Linedef next = Line(chain); next.Args[0] = 8; Copy(mode, next, tags, floors, ceilings);
        Check(floors[chain] == source, "Chained copies retain the original source instead of a recursive cached plane");
        Sector missing = Sector(); Linedef noSource = Line(missing); noSource.Args[0] = 99;
        Copy(mode, noSource, tags, floors, ceilings);
        Check(!floors.ContainsKey(missing), "A missing source tag leaves the destination unchanged");
        Sector ceilingOnly = Sector(); Linedef separate = Line(ceilingOnly); separate.Args[1] = 7;
        Copy(mode, separate, tags, floors, ceilings);
        Check(!floors.ContainsKey(ceilingOnly) && ceilings[ceilingOnly] == source, "Floor and ceiling copy ownership remain independent");
    }
    static void VerifyRefresh()
    {
        object mode = Mode();
        Sector slope = Sector(), neighbour = Sector(64), copied = Sector(), unrelated = Sector();
        Linedef control = Line(slope, neighbour); Set(control, "action", 700); control.Args[0] = 1;
        Linedef far = Line(slope); Set(far, "start", Vertex(0, 0)); Set(far, "end", Vertex(0, 128));
        object root = Data(mode, slope), copy = Data(mode, copied), neighbourData = Data(mode, neighbour), untouched = Data(mode, unrelated);
        Call(root, "Update");
        Check(Updated(root), "The fixture starts with already evaluated flat data");
        Call(root, "AddEffectLineSlope", control);
        Check(!Updated(root), "Registering a later slope invalidates data evaluated during graph assembly");
        Call(copy, "AddEffectSRB2CopySlope", slope, null);

        // The source owns an FOF driven by its copy, creating a real effect cycle.
        // Slopes must run before that FOF can inspect the in-progress source data.
        Linedef fof = Line(copied); Set(fof, "action", 100); fof.Args[1] = 255;
        Call(root, "AddEffect3DFloor", fof);
        IList effects = (IList)Get(root, "alleffects");
        object last = effects[effects.Count - 1]; effects.RemoveAt(effects.Count - 1); effects.Insert(0, last);
        Call(root, "Update");
        Plane expected = PlaneOf(root);
        Check(Math.Abs(expected.GetZ(new Vector2D(128, 0)) - 64) < 0.000001, "A line slope uses the opposite sector height on its first evaluation");
        Check(PlaneOf(copy) == expected, "A copy involved in an FOF cycle receives the finished source slope");
        object extrafloor = ((IList)Get(root, "extrafloors"))[0];
        Check((Plane)Get(Get(extrafloor, "ceiling"), "plane") == expected.GetInverted(), "FOFs cannot cache an unfinished flat source plane");
        Call(untouched, "Update");
        Thing standing = (Thing)Raw(typeof(Thing)), elsewhere = (Thing)Raw(typeof(Thing));
        Set(standing, "sector", copied); Set(elsewhere, "sector", unrelated);
        VisualThing visible = (VisualThing)Raw(PluginType("BaseVisualThing")); Set(visible, "thing", standing);
        VisualThing hidden = (VisualThing)Raw(PluginType("BaseVisualThing")); Set(hidden, "thing", elsewhere);
        Set(mode, "allthings", new Dictionary<Thing, VisualThing> { { standing, visible }, { elsewhere, hidden } });
        Set(neighbour, "floorheight", 96); Call(neighbourData, "Reset", true);
        Check(!Updated(root) && !Updated(copy), "Editing an unseen opposite sector invalidates the slope and its remote copies");
        Check(Updated(untouched), "A local slope edit keeps unrelated sector data current");
        Check((bool)Get(visible, "changed") && !(bool)Get(hidden, "changed"), "Dependent object heights refresh while unrelated visual objects stay untouched");
        Call(root, "Update"); Call(copy, "Update");
        Check(Math.Abs(PlaneOf(copy).GetZ(new Vector2D(128, 0)) - 96) < 0.000001, "A dependent copy immediately reflects the source-height edit");
        Set(neighbour, "floorheight", 64); Call(neighbourData, "Reset", true); Call(root, "Update"); Call(copy, "Update");
        Check(PlaneOf(root) == expected && PlaneOf(copy) == expected, "Restoring source properties restores both slopes in one refresh");
        foreach(string name in new[] { "SectorData", "ThingData", "VertexData" })
        {
            object dependency = name == "SectorData" ? root : Raw(PluginType(name));
            if(name != "SectorData") Set(dependency, "updatesectors", new Dictionary<Sector, bool>());
            Call(dependency, "AddUpdateSector", copied, true); Call(dependency, "AddUpdateSector", copied, false);
            Check(((Dictionary<Sector, bool>)Get(dependency, "updatesectors"))[copied], name + " preserves the stronger dependent-refresh requirement");
        }
    }
    static void Setup()
    {
        object manager = Raw(typeof(MapManager)); Set(typeof(General), "map", manager);
        Set(manager, "maploading", true); Set(manager, "map", Raw(typeof(MapSet)));
        var config = (GameConfiguration)Raw(typeof(GameConfiguration)); Set(config, "universalmapformat", true);
        var action = (LinedefActionInfo)Raw(typeof(LinedefActionInfo)); Set(action, "id", "srb2_fofsolid");
        Set(config, "linedefactions", new Dictionary<int, LinedefActionInfo> { { 100, action } });
        Set(manager, "config", config);
        Set(typeof(General), "settings", Raw(typeof(ProgramConfiguration)));
    }
    static int Main(string[] args)
    {
        try
        {
            plugin = Assembly.LoadFrom(args[0]); Setup(); VerifyCopyRules(); VerifyRefresh();
            Console.WriteLine(passed + " slope refresh checks passed."); return 0;
        }
        catch(Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}
