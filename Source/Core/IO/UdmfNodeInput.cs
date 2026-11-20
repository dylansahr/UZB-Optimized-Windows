using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace CodeImp.DoomBuilder.IO
{
	// Keep the saved TEXTMAP and the compiled nodes in the same index order.
	internal sealed class UdmfNodeInput
	{
		private static readonly byte[] CompactSRB2Header = Encoding.ASCII.GetBytes(UniversalStreamReader.CompactSRB2Namespace);
		private readonly byte[] fulltext;

		private UdmfNodeInput(byte[] text, bool restoredSharedFOFs = false)
		{
			fulltext = text;
			RestoredSharedFOFs = restoredSharedFOFs;
		}

		internal bool RestoredSharedFOFs { get; private set; }

		internal static UdmfNodeInput Capture(WAD wad, string mapname)
		{
			int index = FindTextmap(wad, mapname);
			return index < 0 ? null : new UdmfNodeInput(wad.Lumps[index].Stream.ReadAllBytes());
		}

		internal static UdmfNodeInput PrepareBatch(WAD wad, string mapname)
		{
			int index = FindTextmap(wad, mapname);
			if(index < 0) return null;
			byte[] text = wad.Lumps[index].Stream.ReadAllBytes();
			byte[] restored = SRB2FOFExportRollback.RemoveFromTextmap(text);
			if(restored != null)
			{
				ReplaceTextmap(wad, index, restored);
				return new UdmfNodeInput(restored, true);
			}

			// A second rebuild of an already restored map must keep its compact
			// TEXTMAP. ZDBSP expands it and may renumber vertices when it does so.
			return text.Take(CompactSRB2Header.Length).SequenceEqual(CompactSRB2Header) ? new UdmfNodeInput(text) : null;
		}

		internal void ValidateAndFixNodes(WAD wad, string mapname)
		{
			int index = FindTextmap(wad, mapname);
			if(index < 0) throw new InvalidDataException("The node builder did not return TEXTMAP.");
			ClippedStream text = wad.Lumps[index].Stream;
			text.Position = 0;
			byte[] result = text.ReadAllBytes();
			UniversalCollection before = Parse(fulltext);
			UniversalCollection after = Parse(result);
			var inputvertices = Blocks(before, "vertex");
			var outputvertices = Blocks(after, "vertex");
			var inputlines = Blocks(before, "linedef");
			var outputlines = Blocks(after, "linedef");
			if(inputlines.Length != outputlines.Length)
				throw new InvalidDataException("The node builder changed the number of map linedefs.");

			int[] vertexmap = Enumerable.Repeat(-1, outputvertices.Length).ToArray();
			for(int i = 0; i < inputlines.Length; i++)
			{
				MatchVertex(inputvertices, outputvertices, vertexmap, inputlines[i], outputlines[i], "v1");
				MatchVertex(inputvertices, outputvertices, vertexmap, inputlines[i], outputlines[i], "v2");
			}
			for(int i = 0; i < Math.Min(inputvertices.Length, outputvertices.Length); i++)
				if(vertexmap[i] < 0 && SamePosition(inputvertices[i], outputvertices[i])) vertexmap[i] = i;
			bool remap = inputvertices.Length != outputvertices.Length
				|| vertexmap.Select((vertex, i) => vertex >= 0 && vertex != i).Any(changed => changed);
			CheckNodeSegments(wad, index, inputlines.Length, inputvertices.Length, vertexmap, remap);
		}

		internal void Restore(WAD wad, string mapname)
		{
			ValidateAndFixNodes(wad, mapname);
			ReplaceTextmap(wad, FindTextmap(wad, mapname), fulltext);
		}

		internal byte[] GetTextmapHash()
		{
			using(SHA256 sha = SHA256.Create()) return sha.ComputeHash(fulltext);
		}

		internal int TextmapLength { get { return fulltext.Length; } }

		private static int FindTextmap(WAD wad, string mapname)
		{
			int index = wad.FindLumpIndex(mapname) + 1;
			return index > 0 && index < wad.Lumps.Count && wad.Lumps[index].Name == "TEXTMAP" ? index : -1;
		}

		private static void ReplaceTextmap(WAD wad, int index, byte[] data)
		{
			wad.RemoveAt(index, false);
			Lump lump = wad.Insert("TEXTMAP", index, data.Length);
			lump.Stream.Write(data, 0, data.Length);
		}

		private static UniversalCollection Parse(byte[] bytes)
		{
			UniversalParser parser = new UniversalParser();
			if(!parser.InputConfiguration(Encoding.UTF8.GetString(bytes).Split('\n')))
				throw new InvalidDataException("Could not check the node builder's UDMF geometry: " + parser.ErrorDescription);
			return parser.Root;
		}

		private static UniversalCollection[] Blocks(UniversalCollection data, string type)
		{
			return data.Where(entry => entry.Key == type).Select(entry => (UniversalCollection)entry.Value).ToArray();
		}

		private static void MatchVertex(UniversalCollection[] input, UniversalCollection[] output, int[] vertexmap,
			UniversalCollection inputline, UniversalCollection outputline, string field)
		{
			int a = (int)Number(inputline, field);
			int b = (int)Number(outputline, field);
			if(a < 0 || a >= input.Length || b < 0 || b >= output.Length
				|| !SamePosition(input[a], output[b]))
				throw new InvalidDataException("The node builder changed the order or geometry of the map linedefs.");
			if(vertexmap[b] < 0) vertexmap[b] = a;
		}

		private static bool SamePosition(UniversalCollection a, UniversalCollection b)
		{
			const double tolerance = 1.0 / 65536;
			return Math.Abs(Number(a, "x") - Number(b, "x")) <= tolerance
				&& Math.Abs(Number(a, "y") - Number(b, "y")) <= tolerance;
		}

		// ZDBSP may renumber original vertices or drop unused ones. Rewrite the
		// seg indices to the saved TEXTMAP order while keeping the split vertices.
		private static void CheckNodeSegments(WAD wad, int textmap, int linecount, int vertexcount, int[] vertexmap, bool remap)
		{
			int index = textmap + 1;
			while(index < wad.Lumps.Count && wad.Lumps[index].Name != "ZNODES" && wad.Lumps[index].Name != "ENDMAP")
				index++;
			if(index >= wad.Lumps.Count || wad.Lumps[index].Name != "ZNODES")
				throw new InvalidDataException("The node builder did not return ZNODES.");
			byte[] nodes = wad.Lumps[index].Stream.ReadAllBytes();
			using(MemoryStream stream = new MemoryStream(nodes, true))
			using(BinaryReader reader = new BinaryReader(stream, Encoding.ASCII, true))
			using(BinaryWriter writer = new BinaryWriter(stream, Encoding.ASCII, true))
			{
				string format = Encoding.ASCII.GetString(reader.ReadBytes(4));
				bool normal = format == "XNOD";
				bool widelines = format == "XGL2" || format == "XGL3";
				if(!normal && format != "XGLN" && !widelines)
					throw new InvalidDataException("Use an uncompressed UDMF node builder so UZB can preserve the map's vertex indices.");
				uint original = reader.ReadUInt32();
				uint added = reader.ReadUInt32();
				if(original != vertexmap.Length)
					throw new InvalidDataException("The ZNODES vertex table does not match the node builder's TEXTMAP.");
				stream.Position += added * 8L;
				uint subsectors = reader.ReadUInt32();
				stream.Position += subsectors * 4L;
				uint segs = reader.ReadUInt32();
				int stride = widelines ? 13 : 11;
				if(stream.Position + segs * (long)stride > stream.Length)
					throw new InvalidDataException("The node builder returned an incomplete ZNODES segment table.");
				for(uint i = 0; i < segs; i++)
				{
					CheckVertex(reader, writer, vertexcount, vertexmap, added, remap);
					if(normal) CheckVertex(reader, writer, vertexcount, vertexmap, added, remap);
					else stream.Position += 4; // Partner segment.
					uint line = widelines ? reader.ReadUInt32() : reader.ReadUInt16();
					uint miniseg = widelines ? uint.MaxValue : ushort.MaxValue;
					byte side = reader.ReadByte();
					if(line != miniseg && (line >= linecount || side > 1))
						throw new InvalidDataException("A node segment refers to a linedef outside the map geometry.");
				}
				if(!remap) return;
				stream.Position = 4;
				writer.Write(vertexcount);
			}
			wad.RemoveAt(index, false);
			wad.Insert("ZNODES", index, nodes.Length).Stream.Write(nodes, 0, nodes.Length);
		}

		private static void CheckVertex(BinaryReader reader, BinaryWriter writer, int vertexcount, int[] vertexmap, uint added, bool remap)
		{
			uint index = reader.ReadUInt32();
			int mapped;
			if(index < vertexmap.Length)
				mapped = vertexmap[index];
			else if(index - vertexmap.Length < added)
				mapped = checked((int)(index - vertexmap.Length) + vertexcount);
			else
				mapped = -1;
			if(mapped < 0) throw new InvalidDataException("A node segment refers to an unknown map vertex.");
			if(!remap) return;
			reader.BaseStream.Position -= 4;
			writer.Write(mapped);
		}

		private static double Number(UniversalCollection data, string key)
		{
			UniversalEntry entry = data.FirstOrDefault(field => field.Key == key);
			return entry == null ? 0 : Convert.ToDouble(entry.Value, CultureInfo.InvariantCulture);
		}
	}
}
