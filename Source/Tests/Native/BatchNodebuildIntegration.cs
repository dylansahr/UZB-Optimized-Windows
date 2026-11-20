using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using CodeImp.DoomBuilder;
using CodeImp.DoomBuilder.IO;

internal static class BatchNodebuildIntegration
{
	private const BindingFlags Internal = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic;
	private static readonly Assembly Builder = typeof(WAD).Assembly;
	private static readonly Type Engine = Find("BatchNodebuildEngine");
	private static readonly Type Package = Find("BatchNodebuildPackage");
	private static readonly Type Request = Find("BatchNodebuildRequest");
	private static readonly Type Tool = Find("BatchNodebuildTool");
	private static int checks;

	private static Type Find(string name) { return Builder.GetType("CodeImp.DoomBuilder.Windows." + name, true); }
	private static object Get(object instance, string name) { return instance.GetType().GetField(name, Internal).GetValue(instance); }
	private static object New(Type type, params object[] arguments) { return Activator.CreateInstance(type, Internal, null, arguments, null); }
	private static object Call(Type type, string name, params object[] arguments) { return type.GetMethod(name, Internal).Invoke(null, arguments); }

	private static void Check(bool passed, string label)
	{
		if(!passed) throw new InvalidOperationException(label);
		checks++;
		Console.WriteLine("PASS " + label);
	}

	private static string TestMap(bool legacy)
	{
		var text = new StringBuilder("namespace = \"srb2\";\n");
		text.AppendLine("vertex { x = 0.0; y = 0.0; }");
		text.AppendLine("vertex { x = 0.0; y = 128.0; }");
		text.AppendLine("vertex { x = 128.0; y = 128.0; }");
		text.AppendLine("vertex { x = 128.0; y = 0.0; }");
		text.Append("sector { heightceiling = 128; texturefloor = \"GFZFLR01\"; textureceiling = \"GFZFLR01\"; id = 7; yscalefloor = 1.5; ");
		if(legacy) text.Append("moreids = \"18 91\"; user_uzb_facebank_tags = \"91,\"; ");
		text.AppendLine("}");
		for(int i = 0; i < 4; i++)
		{
			text.AppendLine("sidedef { sector = 0; texturemiddle = \"GFZROCK\"; offsetx_mid = 12.0; }");
			text.AppendFormat("linedef {{ v1 = {0}; v2 = {1}; sidefront = {0}; blocking = true; ", i, (i + 1) % 4);
			if(legacy && i == 0)
				text.Append("user_uzb_fof_id = \"test\"; user_uzb_facebank_action = 100; user_uzb_facebank_target = 7; user_uzb_facebank_owner = \"test\"; ");
			if(i == 1) text.Append("special = 100; arg0 = 18; transfer = true; ");
			text.AppendLine("}");
		}
		text.AppendLine("thing { x = 32.0; y = 32.0; type = 1; user_testfield = \"retain this\"; }");
		if(legacy)
		{
			text.AppendLine("sector { heightfloor = 16; heightceiling = 32; texturefloor = \"GFZFLR01\"; textureceiling = \"GFZFLR01\"; user_uzb_facebank = \"test\"; }");
			for(int i = 0; i < 40; i++)
			{
				text.AppendFormat("vertex {{ x = 512.0; y = {0}.0; user_uzb_facebank = \"test\"; }}\n", 2 * i);
				text.Append("sidedef { sector = 1; texturemiddle = \"GFZROCK\"; ");
				if(i == 0) text.Append("offsetx_mid = 32.0; user_uzb_facebank = \"test\"; user_uzb_facebank_edge = \"edge\"; ");
				if(i == 1) text.Append("offsetx_mid = 16.0; ");
				if(i == 2 || i == 3)
					text.AppendFormat("offsetx_mid = 24.0; user_uzb_facebank = \"test\"; user_uzb_facebank_edge = \"tail_{0}\"; ", i);
				text.AppendLine("}");
				text.AppendFormat("linedef {{ v1 = {0}; v2 = {1}; sidefront = {0}; user_uzb_facebank = \"test\"; ", i + 4, (i + 1) % 40 + 4);
				if(i == 0) text.Append("special = 100; transfer = true; arg0 = 91; arg1 = 255; ");
				if(i == 1) text.Append("special = 720; arg0 = 8; arg1 = 8; ");
				text.AppendLine("}");
			}
		}
		return text.ToString();
	}

	private static string PreviousCompactExport()
	{
		string[] lines = TestMap(true).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
		Func<string, bool> islookup = line => line.StartsWith("linedef ", StringComparison.Ordinal) && line.Contains("user_uzb_facebank = ");
		string geometry = string.Join("\n", lines.Where(line => !islookup(line))) + "\n";
		string lookup = string.Join("\n", lines.Where(islookup)) + "\n";
		byte[] bytes = Encoding.ASCII.GetBytes(lookup);
		using(SHA256 sha = SHA256.Create())
			return geometry + lookup + "// UZB FOF slots v1 " + bytes.Length + " "
				+ BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "") + "\n\n";
	}

	private static void Add(WAD wad, string name, string contents)
	{
		byte[] bytes = Encoding.ASCII.GetBytes(contents);
		LumpStream(wad.Insert(name, wad.Lumps.Count, bytes.Length)).Write(bytes, 0, bytes.Length);
	}

	private static void AddMap(WAD wad, string name, bool legacy)
	{
		Add(wad, name, "");
		Add(wad, "TEXTMAP", TestMap(legacy));
		Add(wad, "ENDMAP", "");
	}

	private static byte[] ReadMap(string file, string name)
	{
		using(var wad = new WAD(file, true)) return ReadLump(wad.Lumps[wad.FindLumpIndex(name) + 1]);
	}

	private static Stream LumpStream(Lump lump)
	{
		return (Stream)typeof(Lump).GetProperty("Stream", Internal).GetValue(lump, null);
	}

	private static byte[] ReadLump(Lump lump)
	{
		Stream stream = LumpStream(lump);
		stream.Position = 0;
		using(MemoryStream bytes = new MemoryStream())
		{
			stream.CopyTo(bytes);
			return bytes.ToArray();
		}
	}

	private static object Build(object maps, string compiler)
	{
		object tool = New(Tool, compiler, "-c -X -o%FO %FI");
		object request = New(Request, maps, true, tool, tool);
		return Call(Engine, "Run", request, null);
	}

	private static void RequireSuccess(object result, int restored)
	{
		Console.WriteLine(result.GetType().GetProperty("Summary", Internal).GetValue(result, null));
		Check((int)Get(result, "FilesFailed") == 0 && (int)Get(result, "MapsRestored") == restored, "Batch completed with the expected number of FOF migrations");
	}

	private static void TestWadPacking(string directory)
	{
		string path = Path.Combine(directory, "packing.wad");
		var compress = typeof(WAD).GetMethod("Compress", Internal);
		using(var wad = new WAD(path))
		{
			Add(wad, "FIRST", "abc");
			Add(wad, "REMOVED", new string('X', 1024));
			Add(wad, "LAST", "def");
			Lump first = wad.Lumps[0];
			compress.Invoke(wad, null);
			Check(ReferenceEquals(first, wad.Lumps[0]), "An already packed WAD keeps its existing lump data");

			wad.RemoveAt(1);
			compress.Invoke(wad, null);
			Check(Encoding.ASCII.GetString(ReadLump(wad.Lumps[0])) == "abc"
				&& Encoding.ASCII.GetString(ReadLump(wad.Lumps[1])) == "def",
				"Packing after removing a lump preserves both remaining payloads");
		}
		Check(new FileInfo(path).Length == 12 + 6 + 2 * 16, "Packing removes unused space and leaves a complete WAD directory");
	}

	private static void TestWad(string directory, string compiler)
	{
		string path = Path.Combine(directory, "Maps.wad");
		using(var wad = new WAD(path))
		{
			AddMap(wad, "MAP01", true);
			AddMap(wad, "MAP02", false);
			Add(wad, "ASSET", "unrelated WAD data");
		}
		byte[] before = File.ReadAllBytes(path);
		byte[] unselected = ReadMap(path, "MAP02");
		IList maps = (IList)Call(Engine, "DiscoverMaps", path, true);
		maps.RemoveAt(1);
		RequireSuccess(Build(maps, compiler), 1);
		byte[] text = ReadMap(path, "MAP01");
		string output = Encoding.ASCII.GetString(text);
		Check(output.Split('\n').Count(line => line.StartsWith("linedef{", StringComparison.Ordinal)) == 4
			&& !output.Contains("user_uzb_facebank") && !output.Contains("user_uzb_fof_id") && !output.Contains("offsetx_mid=32.0"),
			"Rollback removes all generated lines, metadata and per-face offsets");
		Check(output.Contains("special=100;arg0=7;") && output.Contains("offsetx_mid=12.0")
			&& output.Contains("moreids=\"18\"") && output.Contains("user_testfield=\"retain this\"") && output.Contains("yscalefloor=1.5"),
			"Original FOF action, target, offsets, other tags and custom fields survive");
		Check(output.Contains("special=100;arg0=18;transfer=true;"), "A mapper-authored Transfer Line survives the rollback");
		Check(ReadMap(path, "MAP02").SequenceEqual(unselected), "Unselected TEXTMAP is byte-for-byte identical");
		using(var wad = new WAD(path, true))
			Check(wad.FindLumpIndex("ZNODES") > 0 && Encoding.ASCII.GetString(ReadLump(wad.FindLump("ASSET"))) == "unrelated WAD data",
				"Nodes were built and unrelated WAD data survived");
		string backup = Directory.GetFiles(directory, "Maps.wad.before-batch-nodes-*.bak").Single();
		Check(File.ReadAllBytes(backup).SequenceEqual(before), "Backup contains the original WAD");
		TestNodeValidation(directory, path);
		RequireSuccess(Build(maps, compiler), 0);
		Check(ReadMap(path, "MAP01").SequenceEqual(text),
			"Rebuilding a restored map keeps its compact TEXTMAP byte-for-byte");
	}

	private static void TestNodeValidation(string directory, string path)
	{
		string invalid = Path.Combine(directory, "Invalid-nodes.wad");
		File.Copy(path, invalid);
		using(var wad = new WAD(invalid))
		{
			Type input = Builder.GetType("CodeImp.DoomBuilder.IO.UdmfNodeInput", true);
			object plan = Call(input, "Capture", wad, "MAP01");
			Stream stream = LumpStream(wad.FindLump("ZNODES"));
			stream.Position = 0;
			using(var reader = new BinaryReader(stream, Encoding.ASCII, true))
			using(var writer = new BinaryWriter(stream, Encoding.ASCII, true))
			{
				string format = Encoding.ASCII.GetString(reader.ReadBytes(4));
				reader.ReadUInt32();
				uint addedVertices = reader.ReadUInt32();
				stream.Position += addedVertices * 8L;
				uint subsectors = reader.ReadUInt32();
				stream.Position += subsectors * 4L;
				Check(reader.ReadUInt32() > 0, "The restored map's node fixture has segments");
				stream.Position += 8;
				if(format == "XGLN") writer.Write((ushort)4);
				else writer.Write(4u);
			}
			bool rejected = false;
			try { input.GetMethod("ValidateAndFixNodes", Internal).Invoke(plan, new object[] { wad, "MAP01" }); }
			catch(TargetInvocationException e)
			{
				rejected = e.InnerException is InvalidDataException && e.InnerException.Message.Contains("outside the map geometry");
			}
			Check(rejected, "Node validation rejects segments pointing to removed FOF lines");
		}
	}

	private static byte[] Entry(ZipArchive package, string name)
	{
		using(Stream stream = package.GetEntry(name).Open())
		using(MemoryStream bytes = new MemoryStream())
		{
			stream.CopyTo(bytes);
			return bytes.ToArray();
		}
	}

	private static void Put(ZipArchive package, string name, byte[] bytes)
	{
		using(Stream stream = package.CreateEntry(name).Open()) stream.Write(bytes, 0, bytes.Length);
	}

	private static void TestPackage(string directory, string compiler)
	{
		string wadpath = Path.Combine(directory, "Embedded.wad");
		using(var wad = new WAD(wadpath))
		{
			Add(wad, "MAP03", "");
			Add(wad, "TEXTMAP", PreviousCompactExport());
			Add(wad, "ENDMAP", "");
		}
		byte[] originalwad = File.ReadAllBytes(wadpath);
		byte[] asset = Encoding.ASCII.GetBytes("lua, textures, music");
		const string entry = "Maps/Hangout Room/MAP03.wad";
		const string other = "Maps/Extra/MAP03.wad";
		string path = Path.Combine(directory, "Test Mod.pk3");
		using(FileStream stream = File.Create(path))
		using(ZipArchive package = new ZipArchive(stream, ZipArchiveMode.Create))
		{
			Put(package, entry, originalwad);
			Put(package, "Assets/data.txt", asset);
			Put(package, other, originalwad);
		}
		byte[] before = File.ReadAllBytes(path);
		IList maps = (IList)Call(Package, "DiscoverMaps", path);
		Check(maps.Count == 2 && (string)Get(maps[0], "ArchiveEntry") == entry
			&& (string)Get(maps[1], "ArchiveEntry") == other, "PK3 discovery lists nested WADs separately");
		maps.RemoveAt(1);
		RequireSuccess(Build(maps, compiler), 1);
		using(FileStream stream = File.OpenRead(path))
		using(ZipArchive package = new ZipArchive(stream, ZipArchiveMode.Read))
		{
			Check(package.Entries.Select(item => item.FullName).SequenceEqual(new[] { entry, "Assets/data.txt", other }), "PK3 entry order and names are preserved");
			Check(Entry(package, "Assets/data.txt").SequenceEqual(asset) && Entry(package, other).SequenceEqual(originalwad),
				"PK3 assets and unchecked WADs are byte-for-byte identical");
			File.WriteAllBytes(wadpath, Entry(package, entry));
		}
		string restored = Encoding.ASCII.GetString(ReadMap(wadpath, "MAP03"));
		Check(restored.Contains("special=100;arg0=7;") && !restored.Contains("user_uzb_facebank"),
			"An earlier compact export is restored to the original control inside the PK3");
		Check(File.ReadAllBytes(Directory.GetFiles(directory, "Test Mod.pk3.before-batch-nodes-*.bak").Single()).SequenceEqual(before),
			"PK3 backup contains the original archive");

		string broken = Path.Combine(directory, "Broken.wad");
		using(var wad = new WAD(broken))
		{
			Add(wad, "MAP04", "");
			Add(wad, "TEXTMAP", TestMap(true).Replace("owner = \"test\"", "owner = \"missing\""));
			Add(wad, "ENDMAP", "");
		}
		using(FileStream stream = File.Open(path, FileMode.Open, FileAccess.ReadWrite))
		using(ZipArchive package = new ZipArchive(stream, ZipArchiveMode.Update))
			Put(package, "Maps/Broken/MAP04.wad", File.ReadAllBytes(broken));
		before = File.ReadAllBytes(path);
		maps = (IList)Call(Package, "DiscoverMaps", path);
		object failure = Build(maps, compiler);
		Check((int)Get(failure, "FilesFailed") == 1 && (int)Get(failure, "MapsRestored") == 0 && File.ReadAllBytes(path).SequenceEqual(before),
			"A failed map leaves the entire PK3 intact even after another entry was staged");
	}

	private static void TestCleanup(string directory)
	{
		string mod = Path.Combine(directory, "cleanup");
		string nested = Directory.CreateDirectory(Path.Combine(mod, "Maps", "Hangout")).FullName;
		foreach(string name in new[] { "MAP01.wad", "MAP01.wad.backup1", "MAP01.bak", "Other.wad.before-batch-edit-20261109-120000.bak",
			"Mod.pk3.before-batch-nodes-20261109-120000-2.bak", "MAP01.dbs", "MAP02.dbs", "notes.bak", "random.dps", "Mod.pk3" })
			File.WriteAllText(Path.Combine(nested, name), name);
		Type cleanup = Find("MapFileCleanup");
		var backups = (List<string>)Call(cleanup, "FindFiles", mod, false, null);
		var settings = (List<string>)Call(cleanup, "FindFiles", mod, true, Path.Combine(nested, "MAP01.wad"));
		Check(backups.Select(Path.GetFileName).SequenceEqual(new[] { "MAP01.bak", "MAP01.wad.backup1", "Mod.pk3.before-batch-nodes-20261109-120000-2.bak", "Other.wad.before-batch-edit-20261109-120000.bak" }),
			"Cleanup finds map backups in the chosen mod, excluding arbitrary .bak files");
		Check(settings.Select(Path.GetFileName).SequenceEqual(new[] { "MAP02.dbs" }), "Settings cleanup only finds .dbs and skips the open map");
		Check(!(bool)Call(cleanup, "IsOrdinaryFileInFolder", mod, Path.Combine(directory, "Maps.wad")),
			"Cleanup rejects paths outside the chosen mod folder");
	}

	private static void Main(string[] args)
	{
		string directory = Directory.CreateDirectory(args[0]).FullName;
		string log = Path.Combine(directory, "batch.log");
		typeof(General).GetField("logfile", Internal).SetValue(null, log);
		string compiler = args[1];
		try
		{
			TestWadPacking(directory);
			TestWad(directory, compiler);
			TestPackage(directory, compiler);
			TestCleanup(directory);
		}
		catch
		{
			if(File.Exists(log)) Console.Error.WriteLine(File.ReadAllText(log));
			throw;
		}
		Console.WriteLine(checks + " batch integration checks passed.");
	}
}
