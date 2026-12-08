using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using CodeImp.DoomBuilder;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.VisualModes;
using System.Collections.Generic;
using System.Runtime.Serialization;

static class AssetLoadingIntegration
{
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
    static readonly string Report = Path.Combine(Root, "asset-load-report.txt");
    static readonly string BaseArchive = Path.Combine(Root, "fixture", "srb2.pk3");
    static bool expectFixed;
    static int passed;
    static object Get(object item, string name) { return item.GetType().GetField(name,Flags).GetValue(item); }
    static object Call(object item, string name, params object[] args) {
        Type type=item is Type?(Type)item:item.GetType();
        return type.GetMethods(Flags).Single(m=>m.Name==name&&m.GetParameters().Length==args.Length).Invoke(item is Type?null:item,args);
    }
    static object Window { get { return typeof(General).GetField("mainwindow",Flags).GetValue(null); } }
    static void Log(string message) { File.AppendAllText(Report,message+Environment.NewLine); }
    static void Check(bool value,string message) { Log((value?"PASS ":"FAIL ")+message);if(!value)throw new Exception(message);passed++; }
    static void WaitFor(Func<bool> condition) {
        var timer=Stopwatch.StartNew();
        while(!condition()) { if(timer.ElapsedMilliseconds>4000)throw new TimeoutException();Thread.Sleep(1); }
    }
    static int QueueCount() {
        object sync=Get(Window,"syncobject");
        lock(sync)return ((System.Collections.ICollection)Get(Window,"queuedActions")).Count+((System.Collections.ICollection)Get(Window,"queuedPriorityActions")).Count;
    }
    static void Pump() { for(int i=0;i<100&&QueueCount()>0;i++)Call(Window,"ProcessQueuedUIActions"); }
    static void AwaitWorker(ImageData image,int decodeCount) {
        WaitFor(()=>((CountingImage)image).Decodes>=decodeCount && QueueCount()>0);
        Thread.Sleep(25);
    }
    sealed class CountingImage : ImageData {
        internal int Decodes, Applied;
        internal bool ThrowDecode;
        internal bool ReturnNull;
        private LocalLoadResult LastResult;
        internal CountingImage(string name) { SetName(name);scale=new Vector2D(1,1);UseColorCorrection=false; }
        protected override LocalLoadResult LocalLoadImage() {
            Interlocked.Increment(ref Decodes);
            if(ThrowDecode)throw new InvalidDataException("Expected fixture decode failure");
            var bitmap=ReturnNull?null:new Bitmap(64,64,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            if(bitmap!=null)using(var g=Graphics.FromImage(bitmap))g.Clear(Color.Orange);
            LastResult=new LocalLoadResult(bitmap,(string)null,()=>Applied++);
            return LastResult;
        }
        internal void Indexed() { wantIndexed=true; }
        internal bool AllResultsDisposed() { return Disposed(LastResult.bitmap)&&Disposed(LastResult.uncorrected)&&Disposed(LastResult.preview); }
        static bool Disposed(Bitmap bitmap) { if(bitmap==null)return true;try{int width=bitmap.Width;return false;}catch(ArgumentException){return true;} }
    }
    static void Run() {
        Pump();
        if(expectFixed) TestOptInBaseArchive();
        var data=General.Map.Data;
        using(var image=new CountingImage("DUPTEST")) {
            Call(data,"QueueLoadImage",image);AwaitWorker(image,1);
            if(expectFixed)Check(data.IsLoading,"Loading status includes a decoded image still awaiting its UI completion");
            Call(data,"QueueLoadImmediateImage",image);
            if(expectFixed)Check(((System.Collections.ICollection)Get(Window,"queuedPriorityActions")).Count>0,"A priority request promotes the already-decoded callback");
            Thread.Sleep(50);
            Log("MEASURE queued-completion promotions decoded "+image.Decodes+" times");
            Check(expectFixed?image.Decodes==1:image.Decodes>1,"A promoted asset decodes "+(expectFixed?"once":"repeatedly before the existing fix"));
            Pump();
            Check(image.ImageState==ImageLoadState.Ready&&image.Applied==1,"Exactly one decoded image becomes ready");
        }
        using(var image=new CountingImage("PROMOTET")) {
            Call(data,"QueueLoadPreview",image);AwaitWorker(image,1);
            Call(data,"QueueLoadImmediateImage",image);
            Thread.Sleep(30);Pump();
            if(image.ImageState!=ImageLoadState.Ready) { AwaitWorker(image,2);Pump(); }
            Check(image.ImageState==ImageLoadState.Ready&&image.Applied==1,"Promoting a preview to a full texture cannot leave it stuck loading");
        }
        var disposed=new CountingImage("OLDDATA");disposed.Indexed();
        Call(data,"QueueLoadImage",disposed);AwaitWorker(disposed,1);disposed.Dispose();Pump();
        Log("MEASURE disposed completion released every bitmap: "+disposed.AllResultsDisposed());
        Check(expectFixed?disposed.AllResultsDisposed():!disposed.AllResultsDisposed(),"Obsolete completion "+(expectFixed?"releases all bitmaps":"retains an uncorrected bitmap before the existing fix"));
        Check(disposed.Applied==0&&disposed.ImageState==ImageLoadState.None,"A disposed asset never installs an old image result");
        if(expectFixed) {
            var burst=Enumerable.Range(0,256).Select(i=>new CountingImage("BURST"+i)).ToArray();
            foreach(var image in burst)Call(data,"QueueLoadImage",image);
            WaitFor(()=>burst.All(image=>image.Decodes>=1));Thread.Sleep(30);
            for(int i=0;i<2048;i++)Call(data,"QueueLoadImmediateImage",burst[i%burst.Length]);
            Thread.Sleep(30);
            Check(burst.Sum(image=>image.Decodes)==256,"Repeated priority requests for 256 assets still decode each asset once");
            Pump();
            Check(burst.All(image=>image.ImageState==ImageLoadState.Ready)&&((HashSet<ImageData>)Get(data,"activelyloadingimages")).Count==0,"All burst completions finish and release their active markers");
            foreach(var image in burst)image.Dispose();
            using(var image=new CountingImage("SAVELOAD")) {
                Call(data,"QueueLoadImage",image);AwaitWorker(image,1);
                Call(data,"Suspend");Call(data,"Resume");
                Call(data,"QueueLoadImmediateImage",image);Thread.Sleep(40);
                Check(image.Decodes==1,"Saving/resuming retains an existing decoded result without decoding it again");
                Pump();Check(image.ImageState==ImageLoadState.Ready,"Pending assets finish after save/resume");
            }
            foreach(bool nullResult in new[]{false,true})using(var image=new CountingImage(nullResult?"NULLDATA":"BADDATA")) {
                image.ThrowDecode=!nullResult;image.ReturnNull=nullResult;
                Call(data,"QueueLoadImage",image);AwaitWorker(image,1);Pump();
                Check(image.LoadFailed&&image.ImageState==ImageLoadState.Ready&&image.Width>0,"A "+(nullResult?"null image":"decoder exception")+" becomes a failed asset with valid dimensions");
                using(var preview=image.GetPreview())Check(preview.Width>0,"The failed asset has a usable preview");
            }
            using(var image=new CountingImage("AFTERBAD")) {
                Call(data,"QueueLoadImage",image);AwaitWorker(image,1);Pump();
                Check(image.ImageState==ImageLoadState.Ready,"Workers continue loading healthy assets after a failed image");
            }
            var obsolete=new CountingImage("RELOADME");
            ((Dictionary<long,ImageData>)Get(data,"textures")).Add(obsolete.LongName,obsolete);
            Call(data,"QueueLoadImage",obsolete);AwaitWorker(obsolete,1);
            Call(General.Map,"ReloadResources",true,false);Pump();
            Check(obsolete.IsDisposed&&obsolete.Applied==0&&obsolete.AllResultsDisposed(),"Reload Resources rejects and releases the previous resource's queued result");
        }
        TestPendingGeometry();BenchmarkGeometry();
        Log("DONE "+passed+" checks");
    }

    static void TestOptInBaseArchive()
    {
        var containers = (System.Collections.IEnumerable)typeof(DataManager).GetProperty("Containers", Flags).GetValue(General.Map.Data, null);
        Check(!containers.Cast<object>().Any(reader =>
            ((DataLocation)reader.GetType().GetProperty("Location", Flags).GetValue(reader, null)).location == BaseArchive),
            "A discoverable SRB2 base archive is not loaded at startup");

        Type configType = typeof(General).Assembly.GetType("CodeImp.DoomBuilder.Windows.ConfigForm", true);
        using(var config = (Form)Activator.CreateInstance(configType))
        {
            config.Show((Form)Window);
            var resourceEditor = (Control)Get(config, "configdata");
            var find = (Button)Get(resourceEditor, "findsrb2");
            var remove = (Button)Get(resourceEditor, "deleteresources");
            Check(find.Visible && ((ListView)Get(resourceEditor, "resourceitems")).Items.Count == 0,
                "Game Configurations offers Find srb2.pk3 with an empty resource list");

            find.PerformClick();
            var resources = (DataLocationList)Call(resourceEditor, "GetResources");
            Check(resources.Count == 1 && resources[0].location == BaseArchive && resources[0].notfortesting && remove.Enabled,
                "Find adds a removable base archive excluded from testing");
            find.PerformClick();
            Check(((DataLocationList)Call(resourceEditor, "GetResources")).Count == 1,
                "Finding an already-added base archive leaves a single entry");
            remove.PerformClick();
            Check(((ListView)Get(resourceEditor, "resourceitems")).Items.Count == 0,
                "Removing the archive keeps the resource list empty");
            find.PerformClick();
            Check(((DataLocationList)Call(resourceEditor, "GetResources")).Count == 1,
                "The archive can be added again immediately after removal");
        }
    }
    sealed class TestGeometry : VisualGeometry {
        internal TestGeometry(VisualSector sector):base(sector){}
        public override void PerformAutoSelection(){}
    }
    static void TestPendingGeometry() {
        Type type=AppDomain.CurrentDomain.GetAssemblies().First(a=>a.GetName().Name=="BuilderModes").GetType("CodeImp.DoomBuilder.BuilderModes.BaseVisualMode",true);
        object mode=Activator.CreateInstance(type);Call(mode,"FillBlockMap");Call(mode,"RebuildElementData");
        using(var image=new CountingImage("PKGTEST")) {
            var data=General.Map.Data;
            ((Dictionary<long,ImageData>)Get(data,"textures"))[image.LongName]=image;
            ((Dictionary<long,ImageData>)Get(data,"flats"))[image.LongName]=image;
            var track=(Action<VisualGeometry>)Delegate.CreateDelegate(typeof(Action<VisualGeometry>),mode,type.GetMethod("TrackPendingTexture",Flags));
            for(int i=0;i<10000;i++)track(new TestGeometry(null));
            var sector=(VisualSector)Call(mode,"GetVisualSector",General.Map.Map.Sectors.First());
            Call(sector,"PrepareAllSidedefGeometry");AwaitWorker(image,1);Pump();
            var queue=(Queue<VisualGeometry>)Get(mode,"pendingtexturegeometry");int cycles=0;
            while(queue.Count>0&&cycles<250) {
                type.GetField("lasttexturecompletionpolltime",Flags).SetValue(mode,-1000000000L);
                Call(mode,"ProcessPendingTextureGeometry",0L);cycles++;
            }
            Log("MEASURE completed texture behind 10000 obsolete surfaces: "+cycles+" refresh cycles");
            Check(queue.Count==0&&(expectFixed?cycles<=32:cycles>100),"Old queued surfaces "+(expectFixed?"clear promptly before current textures refresh":"previously delay fresh texture updates"));
            var geometry=(List<VisualGeometry>)typeof(VisualSector).GetField("allgeometry",Flags).GetValue(sector);
            Check(geometry.Count>0&&geometry.Where(g=>g.Vertices!=null).SelectMany(g=>g.Vertices).All(v=>!float.IsNaN(v.u)&&!float.IsInfinity(v.u)&&!float.IsNaN(v.v)&&!float.IsInfinity(v.v)),"Completed surfaces have finite texture coordinates after the pending refresh");
            if(expectFixed)using(var waiting=new CountingImage("PKGTEST")) {
                Call(data,"StopBackgroundLoader",true);
                try {
                    ((Dictionary<long,ImageData>)Get(data,"textures"))[waiting.LongName]=waiting;
                    ((Dictionary<long,ImageData>)Get(data,"flats"))[waiting.LongName]=waiting;
                    typeof(ImageData).GetProperty("ImageState",Flags).SetValue(waiting,ImageLoadState.Loading,null);
                    typeof(ImageData).GetProperty("PreviewState",Flags).SetValue(waiting,ImageLoadState.Loading,null);
                    foreach(var face in geometry.ToArray())Call(face,"Setup");
                    type.GetField("lasttexturecompletionpolltime",Flags).SetValue(mode,-1000000000L);
                    Call(mode,"ProcessPendingTextureGeometry",0L);
                    type.GetField("lasttexturecompletionpolltime",Flags).SetValue(mode,-1000000000L);
                    type.GetField("lasttexturegeometryscantime",Flags).SetValue(mode,long.MaxValue/2);
                    Call(mode,"ProcessPendingTextureGeometry",0L);
                    Check(queue.Count>0&&(long)Get(mode,"lasttexturecompletionpolltime")==-1000000000L,"Waiting textures do not trigger repeated geometry scans without new image completions");
                    long version=data.ImageLoadCompletionVersion;waiting.LoadImageNow(false);
                    type.GetField("lasttexturegeometryscantime",Flags).SetValue(mode,-1000000000L);
                    Call(mode,"ProcessPendingTextureGeometry",0L);
                    Check(queue.Count==0&&data.ImageLoadCompletionVersion==version,"Synchronous image loads that suppress notification still refresh through the fallback pass");
                } finally { Call(data,"StartBackgroundLoader"); }
            }
        }
        Call(mode,"Dispose");
    }
    static void BenchmarkGeometry() {
        Type type=typeof(General).Assembly.GetType("CodeImp.DoomBuilder.Rendering.Renderer3D",true);
        object renderer=FormatterServices.GetUninitializedObject(type);GC.SuppressFinalize(renderer);
        var prepared=new HashSet<VisualSector>();type.GetField("preparedgeometrysectors",Flags).SetValue(renderer,prepared);
        var prepare=(Action<Dictionary<ImageData,List<VisualGeometry>>>)Delegate.CreateDelegate(typeof(Action<Dictionary<ImageData,List<VisualGeometry>>>),renderer,type.GetMethod("PrepareGeometryGroups",Flags));
        var sectors=Enumerable.Range(0,64).Select(i=>new VisualSector(General.Map.Map.Sectors.First())).ToArray();
        using(var image=new CountingImage("BENCHMAT")) {
            var faces=Enumerable.Range(0,10000).Select(i=>(VisualGeometry)new TestGeometry(sectors[i%64])).ToList();
            var groups=new Dictionary<ImageData,List<VisualGeometry>>{{image,faces}};
            for(int i=0;i<10;i++){prepared.Clear();prepare(groups);}
            var timings=new List<double>();
            for(int sample=0;sample<7;sample++) {
                var clock=Stopwatch.StartNew();
                for(int frame=0;frame<250;frame++){prepared.Clear();prepare(groups);}
                timings.Add(clock.Elapsed.TotalMilliseconds/250.0);
            }
            timings.Sort();Log("MEASURE 10000 unchanged faces: median "+timings[3].ToString("F4")+" ms/frame; bookkeeping entries "+prepared.Count);
            Check(expectFixed?prepared.Count==0:prepared.Count==64,"Unchanged geometry "+(expectFixed?"avoids":"previously repeats")+" sector-buffer bookkeeping");
            prepared.Clear();typeof(VisualSector).GetField("updategeo",Flags).SetValue(sectors[0],true);prepare(groups);
            Check(!(bool)typeof(VisualSector).GetField("updategeo",Flags).GetValue(sectors[0]),"Dirty sector geometry still updates on the next frame");
            sectors[1].Dispose();prepared.Clear();typeof(VisualSector).GetField("updategeo",Flags).SetValue(sectors[1],true);prepare(groups);
            Check((bool)typeof(VisualSector).GetField("updategeo",Flags).GetValue(sectors[1]),"Disposed sectors remain excluded from rendering updates");
        }
        foreach(var sector in sectors)sector.Dispose();
    }
    [STAThread]static void Main(string[] args) {
        expectFixed=args.Contains("--expect-fixed");File.WriteAllText(Report,"");
        if(expectFixed)
        {
            using(var file = File.Create(BaseArchive))
            using(var archive = new ZipArchive(file, ZipArchiveMode.Create))
            {
                using(var palette = archive.CreateEntry("PLAYPAL").Open()) palette.Write(new byte[768], 0, 768);
                using(var colormap = archive.CreateEntry("COLORMAP").Open()) colormap.Write(new byte[8704], 0, 8704);
            }
            Environment.SetEnvironmentVariable("SRB2WADDIR", Path.GetDirectoryName(BaseArchive));
        }
        var settings=new Configuration(Path.Combine(Root,"UZBuilder.default.cfg"),true);
        settings.WriteSetting("discord.enabled",false);
        settings.WriteSetting("discord.applicationid","");
        settings.WriteSetting("configurations.srb2_22udmf.enabled",true);
        settings.WriteSetting("mainwindow.windowstate",0);
        settings.SaveConfiguration(Path.Combine(Root,"UZBuilder.default.cfg"));
        AppDomain.CurrentDomain.AssemblyResolve+=delegate(object s,ResolveEventArgs e){string name=new AssemblyName(e.Name).Name;return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a=>a.GetName().Name==name);};
        var run=new System.Windows.Forms.Timer{Interval=250};var timeout=new System.Windows.Forms.Timer{Interval=45000};
        timeout.Tick+=delegate{Log("FAIL timed out");Process.GetCurrentProcess().Kill();};
        run.Tick+=delegate{if(General.Map==null)return;run.Stop();try{Run();}catch(Exception e){Log(e.ToString());}Process.GetCurrentProcess().Kill();};
        EventHandler idle=null;idle=delegate{Application.Idle-=idle;run.Start();timeout.Start();};Application.Idle+=idle;
        try{typeof(General).GetMethod("Main",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{new[]{"-portable","-nosettings","-delaywindow","-map","MAP01","-cfg","SRB2_22UDMF.cfg",Path.Combine(Root,"fixture/fixture.wad")}});}
        catch(Exception e){Log(e.ToString());Process.GetCurrentProcess().Kill();}
    }
}

