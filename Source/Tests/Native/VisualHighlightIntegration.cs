using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using System.Text;
using System.Windows.Forms;
using CodeImp.DoomBuilder;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.VisualModes;

internal static class VisualHighlightIntegration
{
    private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
    private static readonly string Report = Path.Combine(Root, "highlight-report.txt");
    private const BindingFlags Members = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static int checks;

    private static FieldInfo Field(Type type, string name)
    {
        for(; type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(name, Members | BindingFlags.DeclaredOnly);
            if(field != null) return field;
        }
        throw new MissingFieldException(name);
    }

    private static object Get(object target, string name) { return Field(target.GetType(), name).GetValue(target); }
    private static void Set(object target, string name, object value) { Field(target.GetType(), name).SetValue(target, value); }
    private static void Log(string message) { File.AppendAllText(Report, message + Environment.NewLine); }

    private static void Check(bool ok, string description)
    {
        Log((ok ? "PASS " : "FAIL ") + description);
        if(!ok) throw new InvalidOperationException(description);
        checks++;
    }

    private static void AddLump(WAD wad, string name, byte[] bytes)
    {
        var lump = wad.Insert(name, wad.Lumps.Count, bytes.Length);
        var stream = (Stream)typeof(Lump).GetProperty("Stream", Members).GetValue(lump, null);
        stream.Write(bytes, 0, bytes.Length);
    }

    private static void AddRoom(StringBuilder text, int sector, int x, int y)
    {
        int first = 4 * sector;
        foreach(var point in new[] { new Point(x,y), new Point(x,y+256), new Point(x+256,y+256), new Point(x+256,y) })
            text.AppendFormat("vertex {{ x = {0}.0; y = {1}.0; }}\n", point.X, point.Y);
        text.AppendLine("sector { heightfloor = 0; heightceiling = 128; texturefloor = \"PICKTEX\"; textureceiling = \"PICKTEX\"; }");
        for(int i = 0; i < 4; i++)
        {
            text.AppendFormat("sidedef {{ sector = {0}; texturemiddle = \"PICKTEX\"; }}\n", sector);
            text.AppendFormat("linedef {{ v1 = {0}; v2 = {1}; sidefront = {0}; blocking = true; }}\n", first+i, first+(i+1)%4);
        }
    }

    private static void AddRoomsWithDivider(StringBuilder text)
    {
        foreach(var point in new[] {
            new Point(-8192, -8192), new Point(-8192, -7936), new Point(-7936, -7936),
            new Point(-7936, -8192), new Point(-7680, -7936), new Point(-7680, -8192)
        })
            text.AppendFormat("vertex {{ x = {0}.0; y = {1}.0; }}\n", point.X, point.Y);

        for(int i = 0; i < 2; i++)
            text.AppendFormat("sector {{ heightfloor = {0}; heightceiling = 128; texturefloor = \"PICKTEX\"; textureceiling = \"PICKTEX\"; }}\n", i * 32);
        for(int i = 0; i < 8; i++)
            text.AppendFormat("sidedef {{ sector = {0}; texturemiddle = \"PICKTEX\"; }}\n", i < 4 ? 3 : 4);

        text.AppendLine("linedef { v1 = 12; v2 = 13; sidefront = 12; blocking = true; }");
        text.AppendLine("linedef { v1 = 13; v2 = 14; sidefront = 13; blocking = true; }");
        text.AppendLine("linedef { v1 = 14; v2 = 15; sidefront = 14; sideback = 16; twosided = true; special = 700; arg0 = 1; }");
        text.AppendLine("linedef { v1 = 15; v2 = 12; sidefront = 15; blocking = true; }");
        text.AppendLine("linedef { v1 = 14; v2 = 16; sidefront = 17; blocking = true; }");
        text.AppendLine("linedef { v1 = 16; v2 = 17; sidefront = 18; blocking = true; }");
        text.AppendLine("linedef { v1 = 17; v2 = 15; sidefront = 19; blocking = true; }");
    }

    private static string MakeFixture()
    {
        string path = Path.Combine(Root, "highlight-fixture.wad");
        if(File.Exists(path)) File.Delete(path);
        using(var wad = new WAD(path))
        {
            var text = new StringBuilder("namespace = \"srb2\";\n");
            AddRoom(text, 0, -2304, -2304);
            AddRoom(text, 1, -2304, 8192);
            AddRoom(text, 2, -2040, 8192);
            AddRoomsWithDivider(text);
            text.AppendLine("thing { x = -2240.0; y = -2176.0; type = 3328; }");
            for(int i = 0; i < 2; i++)
            {
                AddLump(wad, "MAP01", new byte[0]);
                AddLump(wad, "TEXTMAP", Encoding.ASCII.GetBytes(text.ToString()));
                AddLump(wad, "ENDMAP", new byte[0]);
            }
            AddLump(wad, "TX_START", new byte[0]);
            using(var bitmap = new Bitmap(32, 48))
            using(var graphics = Graphics.FromImage(bitmap))
            using(var png = new MemoryStream())
            {
                graphics.Clear(Color.RoyalBlue);
                bitmap.Save(png, ImageFormat.Png);
                AddLump(wad, "LATETEX", png.ToArray());
            }
            using(var bitmap = new Bitmap(64,64))
            using(var graphics = Graphics.FromImage(bitmap))
            using(var png = new MemoryStream())
            {
                graphics.Clear(Color.Sienna);
                bitmap.Save(png, ImageFormat.Png);
                AddLump(wad, "PICKTEX", png.ToArray());
            }
            AddLump(wad, "TX_END", new byte[0]);
        }
        return path;
    }

    private sealed class FrameObserver : RealProxy
    {
        private readonly IRenderer3D renderer;
        internal IVisualPickable Highlight;
        internal int Frames;
        internal readonly HashSet<VisualGeometry> SubmittedGeometry = new HashSet<VisualGeometry>();

        internal FrameObserver(IRenderer3D renderer) : base(typeof(IRenderer3D)) { this.renderer = renderer; }

        public override IMessage Invoke(IMessage message)
        {
            var call = (IMethodCallMessage)message;
            if(call.MethodName == "SetHighlightedObject") Highlight = (IVisualPickable)call.Args[0];
            if(call.MethodName == "StartGeometry") SubmittedGeometry.Clear();
            if(call.MethodName == "AddSectorGeometry") SubmittedGeometry.Add((VisualGeometry)call.Args[0]);
            if(call.MethodName == "Finish") Frames++;
            object result = ((MethodInfo)call.MethodBase).Invoke(renderer, call.Args);
            return new ReturnMessage(result, null, 0, call.LogicalCallContext, call);
        }
    }

    private static void SetCamera(Vector3D position, double angleXY, double angleZ = Math.PI)
    {
        var camera = General.Map.VisualCamera;
        camera.Position = position;
        camera.AngleXY = angleXY;
        camera.AngleZ = angleZ;
    }

    private static IVisualPickable Target(VisualMode mode) { return ((VisualPickResult)Get(mode,"target")).picked; }

    private static int PickedLine(IVisualPickable item)
    {
        var surface = item as VisualGeometry;
        return surface == null || surface.Sidedef == null ? -1 : surface.Sidedef.Line.Index;
    }

    private static void Frame(VisualMode mode)
    {
        Set(mode, "lastpicktime", -1000000000L);
        mode.OnProcess(0);
    }

    private static bool DrawsSide(IEnumerable<VisualGeometry> geometry, Sidedef side)
    {
        return geometry.Any(g => g.Sidedef == side && g.Triangles > 0 && g.Texture != null);
    }

    private static bool HasSlopedFloor(VisualMode mode, Sector sector)
    {
        var surfaces = (List<VisualGeometry>)Get(mode.GetVisualSector(sector), "fixedgeometry");
        var floor = surfaces.Single(g => g.GeometryType == VisualGeometryType.FLOOR);
        return floor.Vertices.Min(v => v.z) == 0 && floor.Vertices.Max(v => v.z) == 32;
    }

    private static void CheckVisibilityAfterSaving(VisualMode mode, FrameObserver observer)
    {
        Linedef divider = General.Map.Map.Linedefs.Single(line => line.Index == 14);
        var west = new Vector3D(-8000, -8064, 96);
        var east = new Vector3D(-7872, -8064, 96);
        long changeVersion = General.Map.ChangeVersion;
        Check(HasSlopedFloor(mode, divider.Front.Sector), "The floor slope has its expected height range on the first build");
        Check(General.Map.RebuildNodes(General.Map.ConfigSettings.NodebuilderSave, false, true),
            "The fixture's map nodes rebuild successfully while Visual Mode is active");
        Check(HasSlopedFloor(mode, divider.Front.Sector), "Rebuilding nodes keeps the live floor slope");

        SetCamera(west, Math.PI * 3 / 2);
        Set(mode, "lastculltime", -1000000000L);
        Frame(mode);
        Check(DrawsSide(observer.SubmittedGeometry, divider.Front) && !DrawsSide(observer.SubmittedGeometry, divider.Back),
            "Before saving, the frame draws the divider's front side");

        var skyboxCull = typeof(VisualMode).GetMethod("UpdateSkyboxVisibility", Members);
        skyboxCull.Invoke(mode, new object[] { west });
        var skyboxScene = (List<VisualGeometry>)Get(mode, "skyboxvisiblegeometry");
        Check(DrawsSide(skyboxScene, divider.Front) && !DrawsSide(skyboxScene, divider.Back),
            "The skybox also culls the divider from the original side");

        var frontSector = mode.GetVisualSector(divider.Front.Sector);
        var backSector = mode.GetVisualSector(divider.Back.Sector);
        long frontViewTime = Math.Min((long)Get(mode, "lastculltime"), (long)Get(mode, "lastskyboxvisibilitytime"));
        long visibleVersion = (long)Get(mode, "visiblegeometryversion");
        ImageData lateTexture = General.Map.Data.GetTextureImage("LATETEX");
        Check(lateTexture.ImageState == ImageLoadState.None, "The fixture's late texture is still undecoded");
        Check((bool)typeof(General).GetMethod("SaveMap", Members).Invoke(null, null), "The map saves successfully with rebuilt nodes");
        Check(General.Editing.Mode == mode && General.Map.ChangeVersion == changeVersion && Clock.CurrentTime < frontViewTime,
            "Saving resets the editor clock while leaving the editable geometry and Visual Mode active");

        mode.OnProcess(0);
        Check((long)Get(mode, "visiblegeometryversion") == visibleVersion && DrawsSide(observer.SubmittedGeometry, divider.Front),
            "An unchanged view can still draw the same wall immediately after saving");
        Check(HasSlopedFloor(mode, divider.Front.Sector), "Saving keeps the live floor slope without another edit");
        lateTexture.LoadImageNow();
        Check(lateTexture.ImageState == ImageLoadState.Ready && !lateTexture.LoadFailed && lateTexture.Width == 32 && lateTexture.Height == 48,
            "A texture first decoded after saving is read from the rewritten WAD directory");

        SetCamera(east, Math.PI / 2);
        mode.OnProcess(0);
        bool visibleBack = DrawsSide(observer.SubmittedGeometry, divider.Back);
        Log("After save: previous cull=" + frontViewTime + " ms, current clock=" + Clock.CurrentTime
            + " ms, back drawn=" + visibleBack);
        Check(visibleBack && !DrawsSide(observer.SubmittedGeometry, divider.Front),
            "Crossing the divider after saving draws its newly visible back side");
        var target = Target(mode) as VisualGeometry;
        Check(target != null && target.Sidedef == divider.Back && observer.SubmittedGeometry.Contains(target)
            && ReferenceEquals(observer.Highlight, target), "The highlight and selection target match the wall drawn after saving");
        Check(mode.GetVisualSector(divider.Front.Sector) == frontSector && mode.GetVisualSector(divider.Back.Sector) == backSector,
            "The visibility refresh reuses the two visual sectors");

        skyboxCull.Invoke(mode, new object[] { east });
        skyboxScene = (List<VisualGeometry>)Get(mode, "skyboxvisiblegeometry");
        Check(DrawsSide(skyboxScene, divider.Back) && !DrawsSide(skyboxScene, divider.Front),
            "The skybox cull can also reveal its opposite face after saving");
    }

    private static void CheckSaveAsWithCachedVisualMode(VisualMode previousMode)
    {
        object modeInfo = General.Editing.GetType().GetMethod("GetEditModeInfo", Members, null, new[] { typeof(string) }, null)
            .Invoke(General.Editing, new object[] { "BaseVisualMode" });
        var toggle = modeInfo.GetType().GetMethod("UserSwitchToMode", Members);
        toggle.Invoke(modeInfo, null);
        Check(ReferenceEquals(previousMode, General.Editing.Mode), "An unchanged 2D and 3D round-trip reuses Visual Mode");
        toggle.Invoke(modeInfo, null);

        Linedef divider = General.Map.Map.Linedefs.Single(line => line.Index == 14);
        ImageData previousImage = General.Map.Data.GetTextureImage("PICKTEX");
        var previousFloor = ((List<VisualGeometry>)Get(previousMode.GetVisualSector(divider.Front.Sector), "fixedgeometry"))
            .Single(g => g.GeometryType == VisualGeometryType.FLOOR);
        long version = General.Map.ChangeVersion;
        var saveMap = typeof(MapManager).GetMethod("SaveMap", Members);
        Check((bool)saveMap.Invoke(General.Map, new object[] { Path.Combine(Root, "highlight-save-as.wad"), SavePurpose.AsNewFile }),
            "Save As succeeds while the previous Visual Mode is cached in 2D");
        Check(previousImage.IsDisposed && General.Map.ChangeVersion == version,
            "Save As replaces the resources even though the map edit version is unchanged");

        toggle.Invoke(modeInfo, null);
        var mode = (VisualMode)General.Editing.Mode;
        SetCamera(new Vector3D(-8000, -8064, 96), Math.PI * 3 / 2);
        Set(mode, "lastculltime", -1000000000L);
        Frame(mode);
        var dividerWall = mode.GetVisualSector(divider.Front.Sector).GetSidedefGeometry(divider.Front)
            .Single(g => g.GeometryType == VisualGeometryType.WALL_MIDDLE);
        var floor = ((List<VisualGeometry>)Get(mode.GetVisualSector(divider.Front.Sector), "fixedgeometry"))
            .Single(g => g.GeometryType == VisualGeometryType.FLOOR);
        Check(!ReferenceEquals(floor, previousFloor) && ReferenceEquals(floor.Texture, General.Map.Data.GetFlatImage("PICKTEX"))
            && !floor.Texture.IsDisposed, "The first visible floor uses the current flat after Save As");
        Check(previousMode.IsDisposed, "Save As releases the discarded Visual Mode render cache");
        Check(ReferenceEquals(dividerWall.Texture, General.Map.Data.GetTextureImage("PICKTEX")) && !dividerWall.Texture.IsDisposed,
            "The wall immediately uses the current texture instance after Save As");
        Check(HasSlopedFloor(mode, divider.Front.Sector), "The slope is present on the first frame after reopening Visual Mode");
        General.Editing.ChangeMode("VerticesMode");
    }

    private static void CheckSelectionSync()
    {
        General.Editing.ChangeMode("VerticesMode");
        object modeInfo = General.Editing.GetType().GetMethod("GetEditModeInfo", Members, null, new[] { typeof(string) }, null)
            .Invoke(General.Editing, new object[] { "BaseVisualMode" });
        var toggle = modeInfo.GetType().GetMethod("UserSwitchToMode", Members);
        toggle.Invoke(modeInfo, null);
        var mode = (VisualMode)General.Editing.Mode;
        var plugin = mode.GetType().Assembly.GetType("CodeImp.DoomBuilder.BuilderModes.BuilderPlug", true);
        var plug = plugin.GetProperty("Me", Members).GetValue(null, null);
        plug.GetType().GetProperty("SyncSelection").SetValue(plug, true, null);

        Linedef divider = General.Map.Map.Linedefs.Single(line => line.Index == 14);
        Sector slope = divider.Front.Sector;
        VisualSector cached = mode.GetVisualSector(slope);
        var floor = (VisualGeometry)Get(cached, "floor");
        var ceiling = (VisualGeometry)Get(cached, "ceiling");
        cached.PrepareSidedefGeometry(divider.Front);
        VisualGeometry wall = cached.GetSidedefGeometry(divider.Front).Single(g => g.GeometryType == VisualGeometryType.WALL_MIDDLE);
        Check(HasSlopedFloor(mode, slope), "The fixture has a line-aligned floor slope");

        long version = General.Map.ChangeVersion;
        var renderer = General.Map.Renderer2D;
        var setView = renderer.GetType().GetMethod("SetViewMode", Members);
        toggle.Invoke(modeInfo, null);
        foreach(ViewMode view in new[] { ViewMode.Normal, ViewMode.CeilingTextures, ViewMode.FloorTextures })
        {
            General.Map.Map.ClearAllSelected();
            setView.Invoke(renderer, new object[] { view });
            slope.Selected = true;
            divider.Selected = true;
            toggle.Invoke(modeInfo, null);

            Check(ReferenceEquals(mode, General.Editing.Mode) && ReferenceEquals(cached, mode.GetVisualSector(slope))
                && HasSlopedFloor(mode, slope), "Visual Mode reuses the selected sloped sector from " + view);
            Check(floor.Selected == (view == ViewMode.Normal || view == ViewMode.FloorTextures)
                && ceiling.Selected == (view == ViewMode.Normal || view == ViewMode.CeilingTextures),
                "Floor and ceiling selections follow the Classic view " + view);
            Check(wall.Selected, "Linedef selection reaches the cached wall in " + view);
            toggle.Invoke(modeInfo, null);
        }
        Check(General.Map.ChangeVersion == version, "Synchronizing selections leaves the map geometry unchanged");
    }

    private static void Run()
    {
        General.Map.Data.GetTextureImage("PICKTEX").LoadImageNow(false);
        General.Map.Data.GetFlatImage("PICKTEX").LoadImageNow(false);
        var positionA = new Vector3D(-2240, -2176, 48);
        var positionB = new Vector3D(-2240, 8320, 48);
        object editing = General.Editing;
        editing.GetType().GetMethod("ChangeMode", new[] { typeof(string), typeof(object[]) })
            .Invoke(editing, new object[] { "BaseVisualMode", new object[0] });
        var mode = (VisualMode)General.Editing.Mode;
        var plugin = mode.GetType().Assembly.GetType("CodeImp.DoomBuilder.BuilderModes.BuilderPlug", true);
        object plug = plugin.GetProperty("Me", Members).GetValue(null, null);
        plug.GetType().GetProperty("UseGravity").SetValue(plug, false, null);
        var original = mode.Renderer;
        var observer = new FrameObserver(original);
        Set(mode, "renderer", observer.GetTransparentProxy());
        try
        {
            SetCamera(positionA, Math.PI / 2);
            Frame(mode);
            Check(PickedLine(Target(mode)) == 0, "Looking west picks the first room's west wall");

            SetCamera(positionA, Math.PI * 3 / 2);
            Set(mode, "lastculltime", -1000000000L);
            int previousFrames = observer.Frames;
            Frame(mode);
            Check(PickedLine(Target(mode)) == 2, "Turning east picks the first room's east wall");
            Check(observer.Frames == previousFrames+1, "One process tick presents one frame");
            Check(PickedLine(observer.Highlight) == 2, "The same frame highlights the newly aimed wall");

            var roomB = General.Map.Map.Sectors.Single(sector => sector.Index == 1);
            var farRoom = General.Map.Map.Sectors.Single(sector => sector.Index == 2);
            var visualSectors = (Dictionary<Sector, VisualSector>)Get(mode, "allsectors");
            Check(!visualSectors.ContainsKey(roomB), "The distant room is still waiting for its first visible cull");
            mode.GetVisualSector(farRoom);

            SetCamera(positionB, Math.PI * 3 / 2, Math.PI + Math.Atan(0.2));
            Set(mode, "lastcullcost", 50L);
            Set(mode, "lastculltime", Clock.CurrentTime);
            Frame(mode);
            var oldFloor = Target(mode) as VisualGeometry;
            Check(oldFloor != null && oldFloor.GeometryType == VisualGeometryType.FLOOR
                && oldFloor.Sector.Sector == farRoom && !visualSectors.ContainsKey(roomB),
                "Before the cull, the aim ray reaches the already cached floor behind the unbuilt wall");

            Set(mode, "lastculltime", -1000000000L);
            Set(mode, "lastpicktime", long.MaxValue / 2);
            mode.OnProcess(0);
            var start = General.Map.VisualCamera.Position;
            var fresh = mode.PickObject(start, start + mode.PickingDir.GetFixedLength(1024));
            var visible = (List<VisualGeometry>)Get(mode, "visiblegeometry");
            Check(PickedLine(fresh.picked) == 6 && visible.Contains((VisualGeometry)fresh.picked),
                "The new wall is visible and a fresh aim ray hits it");
            Check(PickedLine(Target(mode)) == 6 && PickedLine(observer.Highlight) == 6,
                "The delayed cull refreshes the stationary highlight before drawing");
            Check(ReferenceEquals(Get(General.Interface, "lastinfoobject"), ((VisualGeometry)observer.Highlight).Sidedef.Line),
                "The information panel updates to the same wall");

            Set(mode, "lastpicktime", -1000000000L);
            for(int frame = 0; frame < 4; frame++) mode.OnProcess(0);
            Check(PickedLine(Target(mode)) == 6, "The stationary camera keeps highlighting the wall");
            Check((long)Get(mode, "lastpicktime") == -1000000000L, "An unchanged aim and visible scene do not trigger repeated picks");

            mode.GetType().GetMethod("BeginSelect").Invoke(mode, null);
            mode.GetType().GetMethod("EndSelect").Invoke(mode, null);
            Check(Target(mode).Selected && PickedLine(Target(mode)) == 6, "Normal selection acts on the highlighted wall");

            mode.GetType().GetMethod("BeginSelect").Invoke(mode, null);
            Check((bool)Get(mode, "locktarget"), "The mouse press locks its current target");
            SetCamera(positionB, Math.PI * 3 / 2, Math.PI + Math.Atan(0.8));
            typeof(VisualCamera).GetMethod("ProcessMovement", Members).Invoke(General.Map.VisualCamera, new object[] { new Vector3D() });
            Set(mode, "lastpicktime", -1000000000L);
            mode.OnRedrawDisplay();
            Check(PickedLine(observer.Highlight) == 6, "Drawing does not change a target locked by a mouse gesture");
            mode.GetType().GetMethod("EndSelect").Invoke(mode, null);
            Frame(mode);
            var floor = Target(mode) as VisualGeometry;
            Check(floor != null && floor.GeometryType == VisualGeometryType.FLOOR && floor.Sector.Sector == roomB
                && ReferenceEquals(floor, observer.Highlight), "After release, looking down highlights the floor under the crosshair");
            CheckVisibilityAfterSaving(mode, observer);
        }
        finally
        {
            Set(mode, "renderer", original);
            editing.GetType().GetMethod("ChangeMode", new[] { typeof(string), typeof(object[]) })
                .Invoke(editing, new object[] { "VerticesMode", new object[0] });
        }
        CheckSaveAsWithCachedVisualMode(mode);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

    private static void CheckThemeSwitch()
    {
        const int mouseMove = 0x0200;
        var appearance = typeof(General).Assembly.GetType("CodeImp.DoomBuilder.Windows.EditorAppearance", true);
        var isDark = appearance.GetProperty("IsDark", Members);
        var display = General.Interface.Display;
        IntPtr canvas = display.Handle;
        Check((bool)isDark.GetValue(null, null), "The editor creates its viewport with Dark selected at startup");

        int moves = 0;
        display.MouseMove += (sender, args) => moves++;
        SendMessage(canvas, mouseMove, IntPtr.Zero, new IntPtr(120 | (80 << 16)));
        Check(moves == 1, "The Dark startup viewport receives mouse movement");

        var view = (ToolStripMenuItem)Get(General.Interface, "menuview");
        var theme = (ToolStripMenuItem)view.DropDownItems["menutheme"];
        theme.DropDownItems.Cast<ToolStripMenuItem>().Single(item => item.Text == "Light").PerformClick();
        Application.DoEvents();
        Check(!(bool)isDark.GetValue(null, null), "The menu applies Light");

        int before = moves;
        SendMessage(canvas, mouseMove, IntPtr.Zero, new IntPtr(215 | (100 << 16)));
        Check(display.Handle == canvas && moves == before + 1,
            "The same viewport still delivers mouse movement to Pan View after switching to Light");
    }

    [STAThread]
    private static void Main(string[] args)
    {
        File.WriteAllText(Report, "");
        try
        {
            bool checkThemeSwitch = args.Contains("theme-switch");
            if(checkThemeSwitch && SystemInformation.HighContrast)
            {
                Log("SKIP Dark theme is unavailable while Windows High Contrast is enabled.");
                return;
            }
            var configPath = Path.Combine(Root, "UZBuilder.default.cfg");
            var settings = new Configuration(configPath, true);
            settings.WriteSetting("discord.enabled", false);
            settings.WriteSetting("discord.applicationid", "");
            settings.WriteSetting("configurations.srb2_22udmf.enabled", true);
            settings.WriteSetting("gzsynchcameras", false);
            settings.WriteSetting("viewdistance", 16384f);
            settings.WriteSetting("visualmodevsync", false);
            settings.WriteSetting("usehighlight", true);
            if(checkThemeSwitch) settings.WriteSetting("interfacetheme", "Dark");
            settings.SaveConfiguration(configPath);

            var timer = new Timer { Interval = 250 };
            timer.Tick += delegate
            {
                if(!Application.MessageLoop || General.Map == null) return;
                timer.Stop();
                try
                {
                    if(checkThemeSwitch) CheckThemeSwitch();
                    else if(args.Contains("selection-sync")) CheckSelectionSync();
                    else Run();
                    Log("DONE " + checks + " checks");
                }
                catch(Exception ex) { Log(ex.ToString()); }
                Process.GetCurrentProcess().Kill();
            };
            EventHandler idle = null;
            idle = delegate { Application.Idle -= idle; timer.Start(); };
            Application.Idle += idle;
            var startup = new List<string> { "-portable", "-nosettings", "-map", "MAP01", "-cfg", "SRB2_22UDMF.cfg" };
            if(!checkThemeSwitch) startup.Add("-delaywindow");
            startup.Add(MakeFixture());
            typeof(General).GetMethod("Main", Members).Invoke(null, new object[] { startup.ToArray() });
        }
        catch(Exception ex) { Log(ex.ToString()); Process.GetCurrentProcess().Kill(); }
    }
}
