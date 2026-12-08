using System.Linq;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Remoting.Proxies;
using System.Runtime.Remoting.Messaging;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.VisualModes;

internal static class FOFAlignmentAudit
{
    private static Assembly plugin;
    private static int passed, failed;
    private sealed class Renderer : RealProxy
    {
        public Renderer() : base(typeof(IRenderer3D)) { }
        public override IMessage Invoke(IMessage message)
        {
            IMethodCallMessage call = (IMethodCallMessage)message;
            System.Type type = ((MethodInfo)call.MethodBase).ReturnType;
            object value = type == typeof(void) ? null : type == typeof(int) ? (object)(-1)
                : type.IsValueType ? Activator.CreateInstance(type) : null;
            return new ReturnMessage(value, null, 0, call.LogicalCallContext, call);
        }
    }
    private static Type Type(string name) { return plugin.GetType("CodeImp.DoomBuilder.BuilderModes." + name, true); }
    private static object Raw(System.Type type) { object v = FormatterServices.GetUninitializedObject(type); GC.SuppressFinalize(v); return v; }
    private static FieldInfo Field(System.Type type, string name)
    {
        while(type != null)
        {
            FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if(field != null) return field;
            type = type.BaseType;
        }
        throw new MissingFieldException(name);
    }
    private static void Set(object o, string name, object value) { Field(o.GetType(), name).SetValue(o, value); }
    private static object Get(object o, string name) { return Field(o.GetType(), name).GetValue(o); }
    private static void Check(bool ok, string text) { if(ok) passed++; else failed++; Console.WriteLine((ok ? "PASS: " : "FAIL: ") + text); }
    private static Sector Sector(int index)
    {
        Sector sector = (Sector)Raw(typeof(Sector));
        Set(sector, "listindex", index); Set(sector, "fields", new UniFields());
        Set(sector, "tags", new List<int> { index + 1 }); Set(sector, "ceilheight", 256);
        Set(sector, "sidedefs", new LinkedList<Sidedef>());
        return sector;
    }
    private static Vertex Vertex(double x)
    {
        Vertex vertex = (Vertex)Raw(typeof(Vertex)); Set(vertex, "pos", new Vector2D(x, 0));
        Set(vertex, "linedefs", new LinkedList<Linedef>()); return vertex;
    }
    private static Sidedef Side(Linedef line, Sector sector, int index)
    {
        Sidedef side = (Sidedef)Raw(typeof(Sidedef));
        Set(side, "linedef", line); Set(side, "sector", sector); Set(side, "listindex", index);
        Set(side, "fields", new UniFields()); Set(side, "flags", new Dictionary<string, bool>());
        Set(side, "longtexnamemid", 123L); Set(side, "texnamemid", "AUDIT");
        ((LinkedList<Sidedef>)Get(sector, "sidedefs")).AddLast(side);
        return side;
    }
    private static Linedef Line(Vertex left, Vertex right, int index)
    {
        Linedef line = (Linedef)Raw(typeof(Linedef));
        Set(line, "start", left); Set(line, "end", right); Set(line, "listindex", index);
        Set(line, "length", (right.Position - left.Position).GetLength());
        Set(line, "args", new int[10]); Set(line, "flags", new Dictionary<string, bool>());
        Set(line, "fields", new UniFields());
        ((LinkedList<Linedef>)Get(left, "linedefs")).AddLast(line);
        ((LinkedList<Linedef>)Get(right, "linedefs")).AddLast(line);
        return line;
    }
    private sealed class Fixture
    {
        public object Mode;
        public ImageData Texture;
        public Sidedef[] Sides;
        public Sidedef[] Controls;
        public object[] Walls;
        public bool CheckSelection;
        public HashSet<Sidedef> Align(bool y = false)
        {
            return (HashSet<Sidedef>)Type("BaseVisualMode").GetMethod("AutoAlignTextures", BindingFlags.Instance | BindingFlags.NonPublic,
                null, new[] { Type("BaseVisualGeometrySidedef"), typeof(ImageData), typeof(bool), typeof(bool), typeof(bool), typeof(bool) }, null)
                .Invoke(Mode, new object[] { Walls[0], Texture, !y, y, true, CheckSelection });
        }
    }
    private static Fixture Create(bool shared)
    {
        Assembly core = typeof(General).Assembly;
        object manager = Raw(core.GetType("CodeImp.DoomBuilder.MapManager", true));
        Field(typeof(General), "map").SetValue(null, manager);
        object config = Raw(typeof(GameConfiguration));
        Set(config, "universalmapformat", true); Set(config, "localsidedeftextureoffsets", true);
        Set(manager, "config", config); Set(manager, "maploading", true);
        Set(manager, "io", Raw(core.GetType("CodeImp.DoomBuilder.IO.UniversalMapSetIO", true)));
        MapSet map = (MapSet)Activator.CreateInstance(typeof(MapSet), true); Set(manager, "map", map);
        object data = Raw(typeof(DataManager)); Set(manager, "data", data);
        object info = Activator.CreateInstance(core.GetType("CodeImp.DoomBuilder.GZBuilder.Data.MapInfo", true)); Set(data, "mapinfo", info);
        ImageData texture = (ImageData)Raw(typeof(FileImage)); Set(texture, "longname", 123L);
        Set(texture, "width", 128); Set(texture, "height", 128); Set(texture, "scale", new Vector2D(1, 1));
        Set(texture, "imagestate", Enum.Parse(Field(typeof(ImageData), "imagestate").FieldType, "Ready"));
        Set(data, "textures", new Dictionary<long, ImageData> { { 123L, texture } });
        Sector outside = Sector(0), target = Sector(1), controlSector = Sector(2);
        Vertex[] vertices = { Vertex(0), Vertex(100), Vertex(180), Vertex(240) };
        Sidedef[] sides = new Sidedef[3], controls = new Sidedef[3];
        object[] floors = new object[3], walls = new object[3];
        object mode = Raw(Type("BaseVisualMode")); Set(mode, "singleselection", true); Set(mode, "undocreated", true);
        Set(mode, "selectedobjects", Activator.CreateInstance(typeof(List<>).MakeGenericType(Type("IVisualEventReceiver"))));
        Set(mode, "pendingalignedsidedefs", new Queue<Sidedef>());
        Set(mode, "pendingalignedsidedefset", new HashSet<Sidedef>());
        IDictionary sectorData = (IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(Sector), Type("SectorData")));
        object visual = Raw(Type("BaseVisualSector")); Set(visual, "sector", outside);
        Set(visual, "mode", mode);
        IDictionary parts = (IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(Sidedef), Type("VisualSidedefParts")));
        Set(visual, "sides", parts);
        Set(mode, "allsectors", new Dictionary<Sector, VisualSector> { { outside, (VisualSector)visual } });
        for(int i = 0; i < 3; i++)
        {
            Linedef edge = Line(vertices[i], vertices[i + 1], i);
            sides[i] = Side(edge, outside, i * 2); Set(edge, "front", sides[i]); Set(edge, "back", Side(edge, target, i * 2 + 1));
            Linedef controlLine = shared && i > 0 ? controls[0].Line : Line(Vertex(1000 + i * 64), Vertex(1032 + i * 64), 10 + i);
            controls[i] = shared && i > 0 ? controls[0] : Side(controlLine, controlSector, 20 + i);
            Set(controlLine, "front", controls[i]);
            Set(controlLine,"action",100); ((int[])Get(controlLine,"args"))[0] = target.Tag; ((int[])Get(controlLine, "args"))[1] = 255;
            floors[i] = Raw(Type("Effect3DFloor")); Set(floors[i], "linedef", controlLine);
            walls[i] = Raw(Type("VisualMiddle3D")); Set(walls[i], "extrafloor", floors[i]);
            Set(walls[i], "sidedef", sides[i]); Set(walls[i], "sector", visual); Set(walls[i], "texture", texture);
            Set(walls[i], "triangles", 2); Set(walls[i], "geometrytype", VisualGeometryType.WALL_MIDDLE_3D);
            object sidedefParts = Activator.CreateInstance(Type("VisualSidedefParts"));
            IList middle = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(Type("VisualMiddle3D"))); middle.Add(walls[i]);
            Set(sidedefParts, "middle3d", middle); parts.Add(sides[i], sidedefParts);
        }
        object targetData = Raw(Type("SectorData")); IList extra = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(Type("Effect3DFloor")));
        foreach(object floor in floors) extra.Add(floor); Set(targetData, "extrafloors", extra);
        sectorData.Add(target, targetData);
        object sourceData = Raw(Type("SectorData"));
        Set(sourceData, "updatesectors", new Dictionary<Sector, bool>());
        Set(sourceData, "foftexturetargets", new HashSet<Sector> { target });
        Set(sourceData, "extrafloors", Activator.CreateInstance(typeof(List<>).MakeGenericType(Type("Effect3DFloor"))));
        sectorData.Add(controlSector, sourceData);
        Set(mode, "sectordata", sectorData);
        Set(map, "sectors", new[] { outside, target, controlSector }); Set(map, "numsectors", 3);
        Set(map, "sidedefs", new[] { sides[0], sides[1], sides[2], controls[0], controls[1], controls[2] }); Set(map, "numsidedefs", 6);
        return new Fixture { Mode = mode, Texture = texture, Sides = sides, Controls = controls, Walls = walls };
    }
    private static double FX(Fixture fixture, int index) { Linedef master=(Linedef)Get(Get(fixture.Walls[index],"extrafloor"),"linedef"); return SRB2FOFOffsets.Get(fixture.Sides[index],master).x; }
    private static double X(Sidedef side) { return UniFields.GetFloat(side.Fields, "offsetx_mid", 0.0); }
    private static object Level(Sector sector, bool ceiling, double height)
    {
        object level = Raw(Type("SectorLevel")); Set(level, "sector", sector);
        Set(level, "plane", new Plane(new Vector3D(0, 0, ceiling ? -1 : 1), ceiling ? height : -height));
        Set(level, "brightnessbelow", 255); Set(level, "colorbelow", new PixelColor(255, 255, 255, 255));
        return level;
    }
    private static object RenderData(Sector sector, object mode)
    {
        object data = Raw(Type("SectorData")); Set(data, "sector", sector); Set(data, "mode", mode);
        Set(data, "updated", true); Set(data, "floor", Level(sector, false, 0)); Set(data, "ceiling", Level(sector, true, 256));
        Set(data, "extrafloors", Activator.CreateInstance(typeof(List<>).MakeGenericType(Type("Effect3DFloor"))));
        Set(data, "lightlevels", Activator.CreateInstance(typeof(List<>).MakeGenericType(Type("SectorLevel"))));
        return data;
    }
    private static void VerifyRestoredUVs()
    {
        Fixture fixture = Create(false);
        object manager = Field(typeof(General), "map").GetValue(null);
        object config = Get(manager, "config");
        Set(config, "lowerunpeggedflag", "dontpegbottom"); Set(config, "slopeskewflag", "skewtd");
        Set(config, "upperunpeggedflag", "dontpegtop"); Set(config, "doublesidedflag", "twosided");
        foreach(FieldInfo flag in typeof(GameConfiguration).GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
            if(flag.FieldType == typeof(string) && flag.Name.EndsWith("flag") && flag.GetValue(config) == null)
                flag.SetValue(config, flag.Name);
        foreach(Sidedef side in fixture.Sides) ((Dictionary<string, bool>)Get(side.Line, "flags"))["twosided"] = true;
        Set(fixture.Mode, "renderer", new Renderer().GetTransparentProxy());
        object visual = Get(fixture.Walls[0], "sector");
        Set(fixture.Walls[0], "mode", fixture.Mode);
        foreach(object wall in fixture.Walls) Set(wall, "mode", fixture.Mode);
        Set(visual, "mode", fixture.Mode);
        Set(visual, "allgeometry", new List<VisualGeometry>());
        Set(visual, "fixedgeometry", new List<VisualGeometry>());
        Set(visual, "sidedefgeometry", new Dictionary<Sidedef, List<VisualGeometry>>());
        Sector outer = fixture.Sides[0].Sector, target = fixture.Sides[0].Other.Sector;
        IDictionary data = (IDictionary)Get(fixture.Mode, "sectordata");
        data[outer] = RenderData(outer, fixture.Mode);
        data[target] = RenderData(target, fixture.Mode);
        object effect = Get(fixture.Walls[0], "extrafloor");
        Set(effect, "floor", Level(fixture.Controls[0].Sector, false, 128));
        Set(effect, "ceiling", Level(fixture.Controls[0].Sector, true, 64)); Set(effect, "alpha", 255); Set(effect, "rendersides", true);
        ((IList)Get(data[target], "extrafloors")).Add(effect);
        Set(fixture.Controls[0].Sector, "floorheight", 64); Set(fixture.Controls[0].Sector, "ceilheight", 128);
        MethodInfo setup = Type("VisualMiddle3D").GetMethod("Setup", new[] { Type("Effect3DFloor") });
        Check((bool)setup.Invoke(fixture.Walls[0], new[] { effect }), "The native FOF wall builds textured vertices without a GPU");
        float original = ((VisualGeometry)fixture.Walls[0]).Vertices[0].u;
        UniFields.SetFloat(fixture.Controls[0].Fields, "offsetx_mid", 32.0);
        setup.Invoke(fixture.Walls[0], new[] { effect });
        float aligned = ((VisualGeometry)fixture.Walls[0]).Vertices[0].u;
        UniFields.SetFloat(fixture.Controls[0].Fields, "offsetx_mid", 0.0);
        setup.Invoke(fixture.Walls[0], new[] { effect });
        float restored = ((VisualGeometry)fixture.Walls[0]).Vertices[0].u;
        UniFields.SetFloat(fixture.Controls[0].Fields, "offsetx_mid", 32.0);
        setup.Invoke(fixture.Walls[0], new[] { effect });
        Check(Math.Abs(aligned - original - 0.25) < 0.00001 && restored == original
            && ((VisualGeometry)fixture.Walls[0]).Vertices[0].u == aligned,
            "Refreshing the same FOF wall immediately follows restored alignment values for undo and redo");
        MethodInfo refresh = Type("BaseVisualSector").GetMethod("RefreshSidedefGeometry");
        refresh.Invoke(visual, new object[] { fixture.Sides[0] });
        Check(((VisualSector)visual).GetSidedefGeometry(fixture.Sides[0]).Contains((VisualGeometry)fixture.Walls[0])
            && ((VisualGeometry)fixture.Walls[0]).Vertices[0].u == aligned,
            "The production wall-refresh path re-registers the retained FOF with its current UVs");
        Set(fixture.Mode, "pendingalignedsidedefs", new Queue<Sidedef>());
        Set(fixture.Mode, "pendingalignedsidedefset", new HashSet<Sidedef>());
        Set(fixture.Mode, "visiblelines", new List<Linedef> { fixture.Sides[0].Line, fixture.Sides[1].Line, fixture.Sides[2].Line });
        Set(fixture.Mode, "visiblesectors", new List<VisualSector> { (VisualSector)visual });
        Set(fixture.Mode, "visiblegeometry", new List<VisualGeometry>());
        Set(manager, "visualcamera", Raw(typeof(VisualCamera)));
        MethodInfo update = Type("BaseVisualMode").GetMethod("UpdateAlignedSidedefs", BindingFlags.Instance | BindingFlags.NonPublic);
        UniFields.SetFloat(fixture.Controls[0].Fields, "offsetx_mid", 0.0);
        update.Invoke(fixture.Mode, new object[] { new[] { fixture.Controls[0] }, false, false });
        Check(((VisualGeometry)fixture.Walls[0]).Vertices[0].u == original,
            "The real control-to-target refresh queue immediately restores FOF UVs after an undo value is restored");
        UniFields.SetFloat(fixture.Controls[0].Fields, "offsetx_mid", 32.0);
        update.Invoke(fixture.Mode, new object[] { new[] { fixture.Controls[0] }, false, false });
        Check(((VisualGeometry)fixture.Walls[0]).Vertices[0].u == aligned
            && ((ICollection)Get(fixture.Mode, "pendingalignedsidedefs")).Count == 0,
            "Redo values reach the rendered FOF through the same completed wall queue without rebuilding sector planes");
        Set(fixture.Mode,"batchedtexturesides",new HashSet<Sidedef>());
        MethodInfo begin=Type("BaseVisualMode").GetMethod("BeginTextureEditBatch",BindingFlags.Instance|BindingFlags.NonPublic);
        MethodInfo end=Type("BaseVisualMode").GetMethod("EndTextureEditBatch",BindingFlags.Instance|BindingFlags.NonPublic);
        begin.Invoke(fixture.Mode,null);
        UniFields.SetFloat(fixture.Controls[0].Fields, "offsetx_mid", 64);
        update.Invoke(fixture.Mode, new object[] { new[] { fixture.Controls[0] }, false, false });
        UniFields.SetFloat(fixture.Controls[0].Fields, "offsetx_mid", 96);
        update.Invoke(fixture.Mode, new object[] { new[] { fixture.Controls[0] }, false, false });
        Check(((VisualGeometry)fixture.Walls[0]).Vertices[0].u == aligned && ((HashSet<Sidedef>)Get(fixture.Mode, "batchedtexturesides")).Count == 1,
            "Changes to the shared offset coalesce before geometry refresh");
        end.Invoke(fixture.Mode, new object[] { false });
        float finalOffset = ((VisualGeometry)fixture.Walls[0]).Vertices[0].u;
        Check(Math.Abs(finalOffset - original - 0.75) < 0.00001 && ((HashSet<Sidedef>)Get(fixture.Mode, "batchedtexturesides")).Count == 0,
            "The completed texture batch immediately renders the final shared UV value");
        Set(fixture.Mode, "refreshingundo", true);
        UniFields.SetFloat(fixture.Controls[0].Fields, "offsetx_mid", 0.0);
        update.Invoke(fixture.Mode, new object[] { new[] { fixture.Controls[0] }, false, false });
        var visualSector = (VisualSector)visual;
        Check(!visualSector.SidedefGeometryReady(fixture.Sides[0])
            && ((VisualGeometry)fixture.Walls[0]).Vertices[0].u == finalOffset,
            "An offscreen FOF with a pending undo refresh is marked for rebuilding");
        visualSector.PrepareSidedefGeometry(fixture.Sides[0]);
        Check(visualSector.SidedefGeometryReady(fixture.Sides[0])
            && ((VisualGeometry)fixture.Walls[0]).Vertices[0].u == original,
            "Entering view restores the FOF before drawing it without waiting for the queue");
    }
    [STAThread] public static int Main(string[] args)
    {
        string buildDirectory = System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(args[0]));
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender, ResolveEventArgs requested) {
            string name = new AssemblyName(requested.Name).Name;
            string file = System.IO.Path.Combine(buildDirectory, name == "Builder" ? "Builder.exe" : name + ".dll");
            return System.IO.File.Exists(file) ? Assembly.LoadFrom(file) : null;
        };
        try { if(args.Length > 1 && args[1] == "bench") { plugin=Assembly.LoadFrom(args[0]); MeasureDependencyRefresh(); return 0; } return Run(args[0]); } catch(Exception ex) { Console.WriteLine(ex); return 2; }
    }
    private static void MeasureDependencyRefresh()
    {
        Fixture fixture=Create(false);
        IDictionary data=(IDictionary)Get(fixture.Mode,"sectordata");
        for(int i=0;i<5000;i++) {
            Sector sector=Sector(100+i); Set(sector,"hashcode",1000+i);
            object entry=Raw(Type("SectorData"));
            IList floors=(IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(Type("Effect3DFloor")));
            floors.Add(Get(fixture.Walls[2],"extrafloor")); Set(entry,"extrafloors",floors); data.Add(sector,entry);
        }
        MethodInfo method=Type("BaseVisualMode").GetMethod("GetTextureRefreshSidedefs",BindingFlags.Instance|BindingFlags.NonPublic);
        object[] input={new[]{fixture.Controls[1]}};
        for(int i=0;i<10;i++) method.Invoke(fixture.Mode,input);
        var watch=System.Diagnostics.Stopwatch.StartNew(); int total=0;
        for(int i=0;i<1000;i++) total+=((HashSet<Sidedef>)method.Invoke(fixture.Mode,input)).Count;
        watch.Stop();
        Console.WriteLine("BENCHMARK: 1000 refresh collections with 5000 unrelated FOF sectors: "+watch.Elapsed.TotalMilliseconds.ToString("F3")+" ms; returned walls "+total);
    }
    private static void VerifyCacheRevisions()
    {
        Fixture fixture=Create(true);
        object manager=Field(typeof(General),"map").GetValue(null);
        Set(manager,"changeversion",42L); Set(fixture.Mode,"textureeditbaseversion",41L);
        Set(fixture.Mode,"elementdatamapversion",41L); Set(fixture.Mode,"springtrajectorymapversion",41L);
        Set(fixture.Mode,"blockmapiscurrent",true); Set(fixture.Mode,"blockmapchangeversion",41L);
        MethodInfo acknowledge=Type("BaseVisualMode").GetMethod("AcknowledgeTextureOnlyChange",BindingFlags.Instance|BindingFlags.NonPublic);
        acknowledge.Invoke(fixture.Mode,null);
        Check((long)Get(fixture.Mode,"elementdatamapversion")==42 && (long)Get(fixture.Mode,"springtrajectorymapversion")==42
            && (long)Get(fixture.Mode,"blockmapchangeversion")==42,"Texture-only edits preserve current effect, spring and blockmap caches across the map revision");
        Set(manager,"changeversion",44L); Set(fixture.Mode,"textureeditbaseversion",43L);
        Set(fixture.Mode,"elementdatamapversion",40L); Set(fixture.Mode,"springtrajectorymapversion",-1L);
        Set(fixture.Mode,"blockmapchangeversion",40L);
        acknowledge.Invoke(fixture.Mode,null);
        Check((long)Get(fixture.Mode,"elementdatamapversion")==40 && (long)Get(fixture.Mode,"springtrajectorymapversion")==-1
            && (long)Get(fixture.Mode,"blockmapchangeversion")==40,"Texture refresh never marks an already-stale slope, spring or spatial cache as current");
        IList selection=(IList)Get(fixture.Mode,"selectedobjects");
        foreach(object wall in fixture.Walls) selection.Add(wall);
        object reverse=Raw(Type("VisualMiddleBack")); Set(reverse,"sidedef",fixture.Sides[0].Other);
        Set(reverse,"extrafloor",Get(fixture.Walls[0],"extrafloor")); selection.Add(reverse);
        IEnumerable unique=(IEnumerable)Type("BaseVisualMode").GetMethod("RemoveDuplicateSidedefs",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{selection});
        int count=0; foreach(object wall in unique) count++;
        Check(count==3,"Offset editing keeps three selected FOF faces and deduplicates their inside/outside copies");
    }
    private static int Run(string path)
    {
        plugin = Assembly.LoadFrom(path);
        Fixture shared = Create(true);
        double reference = X(shared.Controls[0]);
        shared.Align();
        Check(X(shared.Controls[0]) == reference, "Aligning other faces sharing a control cannot move the crosshair FOF reference");
        Check(FX(shared, 1) == reference && FX(shared, 2) == reference,
            "All faces keep the protected shared offset");
        double aligned = X(shared.Controls[0]);
        HashSet<Sidedef> repeated = shared.Align();
        Check(X(shared.Controls[0]) == aligned && repeated.Count == 0, "Repeated A against a shared-control FOF is stable and reports no phantom changes");
        Fixture straight = Create(true);
        object straightManager = Field(typeof(General), "map").GetValue(null);
        Set(Get(straightManager, "config"), "enginename", "srb2");
        foreach(Sidedef side in straight.Sides)
        {
            Set(side, "longtexnamemid", MapSet.EmptyLongName);
            Set(side, "texnamemid", "-");
        }
        Check(straight.Align().SetEquals(new[] { straight.Sides[1], straight.Sides[2] })
            && X(straight.Sides[1]) == 100 && X(straight.Sides[2]) == 180 && X(straight.Controls[0]) == 0,
            "A straight SRB2 FOF run uses local wall offsets when the reference control is shared");
        Check(straight.Align().Count == 0, "A locally aligned FOF run does not change again");
        Set(straight.Sides[1], "longtexnamemid", 123L);
        UniFields.SetFloat(straight.Sides[1].Fields, "offsetx_mid", 0.0);
        UniFields.SetFloat(straight.Controls[0].Fields, "scalex_mid", 0.5);
        UniFields.SetFloat(straight.Sides[2].Fields, "offsetx_mid", 0.0);
        Check(straight.Align().SetEquals(new[] { straight.Sides[2] })
            && X(straight.Sides[1]) == 0 && X(straight.Sides[2]) == 90 && X(straight.Controls[0]) == 0,
            "A scaled single-layer FOF aligns locally without changing its control or a normal middle texture");

        Fixture separate = Create(false);
        separate.Align();
        Check(FX(separate,0) == 0 && FX(separate,1) == 100 && FX(separate,2) == 52,
            "Connected FOFs with separate controls align to the fixed reference");
        Check(separate.Align().Count == 0, "Already aligned FOFs do not record another change");
        Check(X(separate.Sides[0]) == 0 && X(separate.Sides[1]) == 0 && X(separate.Sides[2]) == 0,
            "FOF alignment preserves ordinary middle-texture offsets");
        UniFields.SetFloat(separate.Controls[1].Fields, "scaley_mid", 2.0);
        Check(separate.Align().Count == 0 && UniFields.GetFloat(separate.Controls[1].Fields, "scaley_mid") == 2.0,
            "X-only alignment leaves an already aligned face's vertical scale unchanged");
        Fixture shifted = Create(false);
        UniFields.SetFloat(shifted.Controls[0].Fields, "offsetx_mid", 17.0);
        UniFields.SetFloat(shifted.Sides[0].Fields, "offsetx_mid", 23.0);
        UniFields.SetFloat(shifted.Sides[1].Fields, "offsetx_mid", 11.0);
        UniFields.SetFloat(shifted.Sides[2].Fields, "offsetx_mid", 7.0);
        shifted.Align();
        Check(X(shifted.Controls[0]) == 17 && X(shifted.Sides[0]) == 23
            && FX(shifted,1) == 12 && FX(shifted,2) == 92,
            "Alignment uses a snapshot of the complete FOF reference offset without moving its normal midtexture");
        Check(shifted.Align().Count == 0, "Nonzero control and target offsets remain stable across repeated alignment");
        Fixture vertical = Create(false);
        Sector higher = Sector(3), lower = Sector(4);
        Set(higher, "ceilheight", 320); Set(lower, "ceilheight", 192);
        Set(vertical.Controls[1], "sector", higher); Set(vertical.Controls[2], "sector", lower);
        Set(vertical.Controls[0], "offsety", 13); Set(vertical.Controls[1], "offsety", 7);
        UniFields.SetFloat(vertical.Controls[0].Fields, "offsety_mid", 5.0);
        UniFields.SetFloat(vertical.Controls[1].Fields, "offsetx_mid", 33.0);
        vertical.Align(true);
        Check(UniFields.GetFloat(vertical.Controls[0].Fields, "offsety_mid") == 5
            && SRB2FOFOffsets.Get(vertical.Sides[1],vertical.Controls[1].Line).y == -46
            && SRB2FOFOffsets.Get(vertical.Sides[2],vertical.Controls[2].Line).y == 82,
            "Y alignment preserves the reference and aligns FOFs at different heights");
        Check(X(vertical.Controls[1]) == 33 && vertical.Align(true).Count == 0,
            "Y-only alignment preserves X offsets and is repeatable");
        Fixture sharedOther = Create(false);
        Set(Get(sharedOther.Walls[2], "extrafloor"), "linedef", sharedOther.Controls[1].Line);
        sharedOther.Align();
        Check(FX(sharedOther, 1) != 0 && FX(sharedOther, 1) == FX(sharedOther, 2) && sharedOther.Align().Count == 0,
            "Another shared control takes one stable offset for its two connected faces");
        Fixture mixed = Create(false);
        object ordinary = Raw(Type("VisualMiddleSingle"));
        Set(ordinary, "sidedef", mixed.Sides[2]); Set(ordinary, "sector", Get(mixed.Walls[2], "sector"));
        Set(ordinary, "texture", mixed.Texture); Set(ordinary, "triangles", 2);
        Set(ordinary, "geometrytype", VisualGeometryType.WALL_MIDDLE);
        IDictionary mixedParts = (IDictionary)Get(Get(mixed.Walls[2], "sector"), "sides");
        object mixedPartValue = mixedParts[mixed.Sides[2]];
        Set(mixedPartValue, "middlesingle", ordinary); mixedParts[mixed.Sides[2]] = mixedPartValue;
        IList selected = (IList)Get(mixed.Mode, "selectedobjects");
        foreach(object wall in new[] { mixed.Walls[0], mixed.Walls[1], ordinary }) { selected.Add(wall); Set(wall, "selected", true); }
        Set(mixed.Mode, "singleselection", false); mixed.CheckSelection = true;
        mixed.Align();
        Check(FX(mixed,0) == 0 && FX(mixed,1) == 100 && X(mixed.Sides[2]) == 52,
            "Mixed ordinary-wall and FOF selections align to the crosshair FOF without moving it");
        Check(X(mixed.Controls[2]) == 0 && mixed.Align().Count == 0,
            "Unselected stacked FOF controls remain unchanged and mixed alignment is repeatable");
        Fixture binary = Create(false);
        object binaryManager = Field(typeof(General), "map").GetValue(null);
        Set(Get(binaryManager, "config"), "universalmapformat", false);
        Set(Get(binaryManager, "config"), "localsidedeftextureoffsets", false);
        Set(binary.Sides[0], "offsetx", 160);
        binary.Align();
        Check(binary.Sides[0].OffsetX == 160 && binary.Sides[1].OffsetX == 4 && binary.Sides[2].OffsetX == 84,
            "Classic offsets align connected walls without normalizing or moving the reference");
        Check(binary.Align().Count == 0, "Classic-format alignment also avoids no-op changes");
        MethodInfo dependencies = Type("BaseVisualMode").GetMethod("GetTextureRefreshSidedefs", BindingFlags.Instance | BindingFlags.NonPublic);
        if(dependencies != null)
        {
            HashSet<Sidedef> targets = (HashSet<Sidedef>)dependencies.Invoke(separate.Mode, new object[] { new[] { separate.Controls[1] } });
            Check(targets.Contains(separate.Controls[1]) && targets.Contains(separate.Sides[0])
                && targets.Contains(separate.Sides[1]) && targets.Contains(separate.Sides[2]),
                "Control-offset undo/redo refresh includes FOF boundary walls before the control sector's effects update");
            HashSet<Sidedef> normal = (HashSet<Sidedef>)dependencies.Invoke(separate.Mode, new object[] { new[] { separate.Sides[1] } });
            Check(normal.Count == 2 && normal.Contains(separate.Sides[1]),
                "An unrelated normal-wall offset edit does not refresh every FOF sector");
            HashSet<Sidedef> none = (HashSet<Sidedef>)dependencies.Invoke(separate.Mode, new object[] { new Sidedef[0] });
            Check(none.Count == 0, "No-op alignment queues no dependent geometry refresh");
        }
        VerifyRestoredUVs(); VerifyCacheRevisions();
        Fixture repeatedFixture = Create(false);
        repeatedFixture.Align();
        int unnecessaryChanges = 0;
        for(int i = 0; i < 1000; i++) unnecessaryChanges += repeatedFixture.Align().Count;
        Console.WriteLine("MEASURE: 1000 already-aligned A operations reported " + unnecessaryChanges + " changed-sidedef refresh requests.");
        Console.WriteLine(passed + " checks passed; " + failed + " failed.");
        return failed == 0 ? 0 : 1;
    }
}
