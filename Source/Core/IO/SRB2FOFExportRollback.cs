using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace CodeImp.DoomBuilder.IO
{
	// Recognize the records written by the retired per-face export. Original
	// FOF controls, ordinary sidedefs and their texture offsets stay in the map.
	internal static class SRB2FOFExportRollback
	{
		private const string Marker = "user_uzb_facebank";
		private const string Owner = "user_uzb_facebank_owner";
		private const string Action = "user_uzb_facebank_action";
		private const string Target = "user_uzb_facebank_target";
		private const string Tags = "user_uzb_facebank_tags";
		private const string ControlId = "user_uzb_fof_id";
		private const string XPrefix = "user_uzb_fof_x_";
		private const string YPrefix = "user_uzb_fof_y_";

		internal static bool HasMarkers(string text)
		{
			return text.IndexOf(Marker, StringComparison.OrdinalIgnoreCase) >= 0
				|| text.IndexOf(ControlId, StringComparison.OrdinalIgnoreCase) >= 0
				|| text.IndexOf(XPrefix, StringComparison.OrdinalIgnoreCase) >= 0
				|| text.IndexOf(YPrefix, StringComparison.OrdinalIgnoreCase) >= 0;
		}

		internal static byte[] RemoveFromTextmap(byte[] bytes)
		{
			string text = Encoding.UTF8.GetString(bytes);
			if(!HasMarkers(text)) return null;
			UniversalParser parser = new UniversalParser();
			if(!parser.InputConfiguration(text.Split('\n')))
				throw new InvalidDataException("Could not read the old FOF export. " + parser.ErrorDescription);
			if(!Restore(parser)) return null;
			using(MemoryStream buffer = new MemoryStream())
			using(StreamWriter writer = new StreamWriter(buffer, new UTF8Encoding(false)))
			{
				parser.WriteCompactConfiguration(writer);
				writer.Flush();
				return buffer.ToArray();
			}
		}

		internal static bool Restore(UniversalParser parser)
		{
			UniversalCollection original = parser.Root;
			if(!string.Equals(Field(original, "namespace", ""), "srb2", StringComparison.OrdinalIgnoreCase)) return false;

			var blocks = original.Where(entry => entry.Value is UniversalCollection)
				.ToLookup(entry => entry.Key, entry => (UniversalCollection)entry.Value);
			UniversalCollection[] vertices = blocks["vertex"].ToArray();
			UniversalCollection[] lines = blocks["linedef"].ToArray();
			UniversalCollection[] sides = blocks["sidedef"].ToArray();
			UniversalCollection[] sectors = blocks["sector"].ToArray();
			var owners = new HashSet<string>(StringComparer.Ordinal);
			foreach(UniversalCollection line in lines)
			{
				if(!HasField(line, Owner) && !HasField(line, Action) && !HasField(line, Target)) continue;
				string token = Field(line, Owner, "");
				int action = Field(line, Action, -1);
				if(token.Length == 0 || !owners.Add(token) || action < 100 || action >= 300 || !HasField(line, Target))
					throw IncompleteExport();
			}

			string[] sectorowners = sectors.Select(sector => Field(sector, Marker, "")).ToArray();
			bool[] helpersectors = sectorowners.Select(token => IsOwned(token, owners)).ToArray();
			string[] sideowners = sides.Select(side => sectorowners[Reference(side, "sector", sectors.Length)]).ToArray();
			bool[] helpersides = sideowners.Select(token => token.Length > 0).ToArray();
			bool[] helperlines = new bool[lines.Length];
			bool[] helpervertices = new bool[vertices.Length];
			bool[] mapvertices = new bool[vertices.Length];
			for(int i = 0; i < lines.Length; i++)
			{
				UniversalCollection line = lines[i];
				int front = Reference(line, "sidefront", sides.Length, true);
				int back = Reference(line, "sideback", sides.Length, true);
				string token = Field(line, Marker, "");
				string sectorowner = front >= 0 ? sideowners[front] : "";
				helperlines[i] = sectorowner.Length > 0;
				if((back >= 0 && (helperlines[i] || helpersides[back])) || (token.Length > 0 && token != sectorowner)
					|| (helperlines[i] && HasField(line, Owner)))
					throw IncompleteExport();
				bool[] used = helperlines[i] ? helpervertices : mapvertices;
				used[Reference(line, "v1", vertices.Length)] = true;
				used[Reference(line, "v2", vertices.Length)] = true;
			}

			// These exports appended their helpers. If another editor has mixed
			// authored geometry into those indices, leave the WAD for manual review.
			CheckAppended(helperlines);
			CheckAppended(helpersides);
			CheckAppended(helpersectors);
			for(int i = 0; i < vertices.Length; i++)
			{
				bool generated = IsOwned(Field(vertices[i], Marker, ""), owners);
				helpervertices[i] = !mapvertices[i] && (helpervertices[i] || generated);
			}
			int firsthelpervertex = Array.IndexOf(helpervertices, true);
			if(firsthelpervertex >= 0 && mapvertices.Skip(firsthelpervertex).Any(used => used))
				throw IncompleteExport();

			var restored = new UniversalCollection();
			bool changed = false;
			int v = 0, l = 0, s = 0, sec = 0;
			foreach(UniversalEntry entry in original)
			{
				UniversalCollection block = entry.Value as UniversalCollection;
				bool helper;
				if(block == null) { restored.Add(entry); continue; }
				switch(entry.Key)
				{
					case "vertex": helper = helpervertices[v++]; break;
					case "linedef": helper = helperlines[l++]; break;
					case "sidedef": helper = helpersides[s++]; break;
					case "sector": helper = helpersectors[sec++]; break;
					default: restored.Add(entry); continue;
				}
				if(helper) { changed = true; continue; }
				UniversalCollection cleaned = RestoreBlock(entry.Key, block);
				changed |= !ReferenceEquals(block, cleaned);
				restored.Add(entry.Key, cleaned);
			}

			if(!changed) return false;
			parser.NewConfiguration();
			foreach(UniversalEntry entry in restored) parser.Root.Add(entry);
			return true;
		}

		private static UniversalCollection RestoreBlock(string kind, UniversalCollection block)
		{
			if(!block.Any(entry => IsExportField(entry.Key))) return block;
			bool control = kind == "linedef" && HasField(block, Owner);
			bool tagged = kind == "sector" && HasField(block, Tags);
			UniversalCollection result = new UniversalCollection { Comment = block.Comment };
			foreach(UniversalEntry entry in block)
			{
				if(IsExportField(entry.Key)) continue;
				if(control && (entry.Key == "special" || entry.Key == "arg0")) continue;
				if(tagged && (entry.Key == "id" || entry.Key == "moreids")) continue;
				result.Add(entry);
			}
			if(control)
			{
				result.Add("special", Field(block, Action, 0));
				int target = Field(block, Target, 0);
				if(target != 0) result.Add("arg0", target);
			}
			if(tagged)
			{
				var exported = new HashSet<int>(ReadTags(Field(block, Tags, ""), ','));
				if(exported.Count == 0 || exported.Contains(0)) throw IncompleteExport();
				int id = Field(block, "id", 0);
				if(id != 0 && !exported.Contains(id)) result.Add("id", id);
				int[] moreids = ReadTags(Field(block, "moreids", ""), ' ').Where(tag => !exported.Contains(tag)).ToArray();
				if(moreids.Length > 0) result.Add("moreids", string.Join(" ", moreids.Select(tag => tag.ToString(CultureInfo.InvariantCulture))));
			}
			return result;
		}

		private static IEnumerable<int> ReadTags(string value, char separator)
		{
			foreach(string part in value.Split(new[] { separator }, StringSplitOptions.RemoveEmptyEntries))
			{
				int tag;
				if(!int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out tag)) throw IncompleteExport();
				yield return tag;
			}
		}

		private static bool IsExportField(string key)
		{
			return key == Marker || key.StartsWith(Marker + "_", StringComparison.Ordinal) || key == ControlId
				|| key.StartsWith(XPrefix, StringComparison.Ordinal) || key.StartsWith(YPrefix, StringComparison.Ordinal);
		}

		private static bool IsOwned(string token, HashSet<string> owners)
		{
			if(token.Length == 0) return false;
			if(!owners.Contains(token)) throw IncompleteExport();
			return true;
		}

		private static void CheckAppended(bool[] helpers)
		{
			int first = Array.IndexOf(helpers, true);
			if(first >= 0 && Array.IndexOf(helpers, false, first) >= 0) throw IncompleteExport();
		}

		private static bool HasField(UniversalCollection block, string key)
		{
			UniversalEntry entry;
			return block.TryGetEntry(key, out entry);
		}

		private static T Field<T>(UniversalCollection block, string key, T fallback)
		{
			UniversalEntry entry;
			if(!block.TryGetEntry(key, out entry)) return fallback;
			if(!(entry.Value is T)) throw IncompleteExport();
			return (T)entry.Value;
		}

		private static int Reference(UniversalCollection block, string key, int count, bool optional = false)
		{
			int index = Field(block, key, -1);
			if((optional && index == -1) || (index >= 0 && index < count)) return index;
			throw IncompleteExport();
		}

		private static InvalidDataException IncompleteExport()
		{
			return new InvalidDataException("The old FOF export has missing or moved control data. UZB could not safely restore shared offsets for this map.");
		}
	}
}
