using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Drawing;
using System.Drawing.Imaging;
using CodeImp.DoomBuilder;
using CodeImp.DoomBuilder.IO;

static class MapPackageIntegration
{
	const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
	static readonly Assembly Core = typeof(General).Assembly;
	static readonly Type Session = Core.GetType("CodeImp.DoomBuilder.IO.MapPackageSession", true);
	static int checks;
	static object New(params object[] args) { return Activator.CreateInstance(Session, Flags, null, args, null); }
	static object Call(object target, string name, params object[] args)
	{
		Type type = target is Type ? (Type)target : target.GetType();
		return type.GetMethod(name, Flags).Invoke(target is Type ? null : target, args);
	}
	static string Property(object target, string name) { return (string)target.GetType().GetProperty(name, Flags).GetValue(target, null); }
	static void Check(bool ok, string text) { if(!ok) throw new Exception(text); checks++; Console.WriteLine("PASS " + text); }
	static void Add(WAD wad, string name, string contents)
	{
		byte[] bytes = Encoding.ASCII.GetBytes(contents);
		Stream stream = (Stream)typeof(Lump).GetProperty("Stream", Flags).GetValue(wad.Insert(name, wad.Lumps.Count, bytes.Length), null);
		stream.Write(bytes, 0, bytes.Length);
	}
	static void AddMap(WAD wad, string name, int height)
	{
		Add(wad, name, "");
		var text = new StringBuilder("namespace = \"srb2\";\n");
		text.AppendLine("vertex { x = 0.0; y = 0.0; } vertex { x = 0.0; y = 128.0; } vertex { x = 128.0; y = 128.0; } vertex { x = 128.0; y = 0.0; }");
		text.AppendLine("sector { heightfloor = " + height + "; heightceiling = 256; texturefloor = \"PKGTEST\"; textureceiling = \"PKGTEST\"; }");
		for(int i = 0; i < 4; i++) {
			text.AppendLine("sidedef { sector = 0; texturemiddle = \"PKGTEST\"; }");
			text.AppendFormat("linedef {{ v1 = {0}; v2 = {1}; sidefront = {0}; blocking = true; }}\n", i, (i + 1) % 4);
		}
		text.AppendLine("thing { x = 64.0; y = 64.0; type = 1; }");
		Add(wad, "TEXTMAP", text.ToString()); Add(wad, "ENDMAP", "");
	}
	static byte[] WadBytes(string path, int height)
	{
		if(File.Exists(path)) File.Delete(path);
		using(var wad = new WAD(path)) { AddMap(wad, "MAP01", height); AddMap(wad, "MAP03", 20); Add(wad, "KEEPDATA", "unrelated WAD lump"); }
		return File.ReadAllBytes(path);
	}
	static void Put(ZipArchive archive, string name, byte[] bytes)
	{
		ZipArchiveEntry entry = archive.GetEntry(name) ?? archive.CreateEntry(name);
		using(Stream stream = entry.Open()) { stream.SetLength(0); stream.Write(bytes, 0, bytes.Length); }
	}
	static Dictionary<string, byte[]> Entries(string path)
	{
		using(var stream = File.OpenRead(path)) using(var archive = new ZipArchive(stream, ZipArchiveMode.Read))
			return archive.Entries.ToDictionary(e => e.FullName, e => { using(var input = e.Open()) using(var bytes = new MemoryStream()) { input.CopyTo(bytes); return bytes.ToArray(); } });
	}
	static string Fixture(string root)
	{
		Directory.CreateDirectory(root);
		byte[] wad = WadBytes(Path.Combine(root, "fixture.wad"), 10);
		string path = Path.Combine(root, "Test Mod.pk3");
		using(var file = File.Create(path)) using(var archive = new ZipArchive(file, ZipArchiveMode.Update)) {
			Put(archive, "Maps/First/MAP01.wad", wad);
			Put(archive, "Maps/Second/MAP01.wad", wad);
			Put(archive, "Lua/sentinel.lua", Encoding.ASCII.GetBytes("-- preserve this asset exactly"));
			using(var bitmap = new Bitmap(8, 8)) using(var graphics = Graphics.FromImage(bitmap)) using(var png = new MemoryStream()) {
				graphics.Clear(Color.Orange); bitmap.Save(png, ImageFormat.Png); Put(archive, "textures/PKGTEST.png", png.ToArray());
			}
		}
		return path;
	}
	static void TestSession(string root)
	{
		string package = Fixture(root), entry = "Maps/First/MAP01.wad";
		var original = Entries(package); byte[] originalArchive = File.ReadAllBytes(package);
		object session = New(package, entry, root);
		string work = Path.GetDirectoryName(Property(session, "WadPath"));
		try {
			Check(File.ReadAllBytes(Property(session, "WadPath")).SequenceEqual(original[entry]), "Opening a PK3 creates an exact WAD working copy");
			Check(File.ReadAllBytes(package).SequenceEqual(originalArchive), "Opening leaves the original archive unchanged");
			string firstSettings = Property(session, "SettingsPath");
			string secondSettings = (string)Call(Session, "GetSettingsPath", package, "Maps/Second/MAP01.wad");
			Check(firstSettings != secondSettings && Path.GetDirectoryName(firstSettings) == Path.GetDirectoryName(package), "Same-named embedded WADs have separate settings beside the PK3");
			string firstAutosave = (string)Call(session, "GetAutosavePath", "MAP01");
			using(var second = (IDisposable)New(package, "Maps/Second/MAP01.wad", root))
				Check(firstAutosave != (string)Call(second, "GetAutosavePath", "MAP01"), "Autosaves for duplicate map slots in different WADs cannot overwrite each other");
			byte[] replacement = WadBytes(Path.Combine(root, "replacement.wad"), 48);
			File.WriteAllBytes(Property(session, "WadPath"), replacement); Call(session, "Commit");
			var after = Entries(package);
			Check(after.Keys.SequenceEqual(original.Keys), "Saving preserves archive entry names and order");
			Check(after[entry].SequenceEqual(replacement), "Saving replaces the selected embedded WAD");
			Check(original.Where(e => e.Key != entry).All(e => after[e.Key].SequenceEqual(e.Value)), "All other maps, scripts and textures remain byte-for-byte unchanged");
			Check(File.ReadAllBytes(package + ".backup1").SequenceEqual(originalArchive), "Saving keeps an exact backup of the previous PK3");
			using(var reopened = (IDisposable)New(package, entry, root))
				Check(File.GetLastWriteTimeUtc(Property(reopened, "WadPath")) == File.GetLastWriteTimeUtc(Property(session, "WadPath")), "Saved working-copy timestamps match extraction for crash recovery");
			Call(session, "Commit");
			Check(Entries(package)[entry].SequenceEqual(replacement) && File.Exists(package + ".backup2"), "A second save uses the current entry and rotates backups");
			using(var file = File.Open(package, FileMode.Open, FileAccess.ReadWrite)) using(var zip = new ZipArchive(file, ZipArchiveMode.Update)) Put(zip, "Other/new.txt", new byte[] { 1, 2, 3 });
			Call(session, "Commit");
			Check(Entries(package)["Other/new.txt"].SequenceEqual(new byte[] { 1, 2, 3 }), "An unrelated external asset addition survives a later map save");
			FileAttributes attributes = File.GetAttributes(package);
			bool readOnly = false;
			try {
				File.SetAttributes(package, attributes | FileAttributes.ReadOnly);
				try { Call(session, "Commit"); } catch(TargetInvocationException e) { readOnly = e.InnerException is IOException && e.InnerException.Message.Contains("read-only"); }
			} finally { File.SetAttributes(package, attributes); }
			Check(readOnly, "Read-only packages reject replacement while keeping the working copy");
			using(var file = File.Open(package, FileMode.Open, FileAccess.ReadWrite)) using(var zip = new ZipArchive(file, ZipArchiveMode.Update)) Put(zip, entry, original[entry]);
			byte[] conflicting = File.ReadAllBytes(package);
			bool rejected = false;
			try { Call(session, "Commit"); } catch(TargetInvocationException e) { rejected = e.InnerException is IOException; }
			Check(rejected && File.ReadAllBytes(package).SequenceEqual(conflicting), "Conflicting external map edits reject the save without overwriting the PK3");
			Check(File.ReadAllBytes(Property(session, "WadPath")).SequenceEqual(replacement), "Rejected saves preserve the edited working WAD");
			Check(Directory.GetFiles(root, ".uzb-map-*.tmp").Length == 0, "Successful and rejected saves leave no staging archive behind");
		} finally { ((IDisposable)session).Dispose(); }
		Check(!Directory.Exists(work), "Closing removes only the session's owned temporary directory");
		using(var file = File.Open(package, FileMode.Open, FileAccess.ReadWrite)) using(var zip = new ZipArchive(file, ZipArchiveMode.Update)) Put(zip, "maps/first/map01.WAD", original[entry]);
		bool duplicate = false;
		try { ((IDisposable)New(package, entry, root)).Dispose(); } catch(TargetInvocationException e) { duplicate = e.InnerException is InvalidDataException; }
		Check(duplicate, "Ambiguous case-insensitive WAD names are rejected");
	}
	static void TestCombinedCleanup(string root)
	{
		string folder = Directory.CreateDirectory(Path.Combine(root, "cleanup")).FullName;
		foreach(string name in new[] { "Map.wad", "Map.wad.backup1", "Mod.pk3.backup1", "Map.dbs", "Other.dbs", "notes.bak", "keep.txt" }) File.WriteAllText(Path.Combine(folder, name), name);
		Type cleanup = Core.GetType("CodeImp.DoomBuilder.Windows.MapFileCleanup", true);
		Type kinds = cleanup.GetNestedType("FileKinds", BindingFlags.NonPublic);
		object both = Enum.Parse(kinds, "Both"); string open = Path.Combine(folder, "Map.dbs");
		var files = (List<string>)Call(cleanup, "FindMatchingFiles", folder, both, open);
		Check(files.Select(Path.GetFileName).SequenceEqual(new[] { "Map.wad.backup1", "Mod.pk3.backup1", "Other.dbs" }), "Combined cleanup finds WAD/PK3 backups and DBS files together, skipping active settings");
		var backups = (List<string>)Call(cleanup, "FindFiles", folder, false, open);
		var settings = (List<string>)Call(cleanup, "FindFiles", folder, true, open);
		Check(files.SequenceEqual(backups.Concat(settings).Distinct().OrderBy(p => p, StringComparer.OrdinalIgnoreCase)), "The combined scan matches the separate scans without duplicate candidates");
		Check(!files.Any(p => p.EndsWith("notes.bak") || p.EndsWith("keep.txt")), "Combined cleanup preserves unrelated files");
	}
	static int Main(string[] args)
	{
		try {
			if(args.Length > 1 && args[0] == "--fixture") { Console.WriteLine(Fixture(args[1])); return 0; }
			Directory.CreateDirectory(args[0]);
			typeof(General).GetField("logfile", Flags).SetValue(null, Path.Combine(args[0], "tests.log"));
			TestSession(args[0]); TestCombinedCleanup(args[0]); Console.WriteLine(checks + " package/cleanup checks passed."); return 0;
		} catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
	}
}
