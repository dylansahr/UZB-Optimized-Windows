
#region ================== Copyright (c) 2007 Pascal vd Heiden

/*
 * Copyright (c) 2007 Pascal vd Heiden, www.codeimp.com
 * This program is released under GNU General Public License
 * 
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 * 
 */

#endregion

#region ================== Namespaces

using System;
using System.Collections.Generic;
using System.Text;
using System.IO;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Config;

#endregion

namespace CodeImp.DoomBuilder.IO
{
	internal class UniversalStreamWriter
	{
		#region ================== Constants

		private const string UDMF_CONFIG_NAME = "UDMF.cfg";

		#endregion

		#region ================== Variables

		private static readonly object configcachelock = new object();
		private static GameConfiguration cachedgameconfig;
		private static Configuration cachedmanagedfields;
		private readonly Configuration config;
		private readonly Dictionary<(string Element, string Name), bool> managedfields
			= new Dictionary<(string Element, string Name), bool>();
		private bool remembercustomtypes;
		private int omitthingflagsfortype = int.MinValue;
		
		#endregion

		#region ================== Properties

		public bool RememberCustomTypes { get { return remembercustomtypes; } set { remembercustomtypes = value; } }
		public int OmitThingFlagsForType { get { return omitthingflagsfortype; } set { omitthingflagsfortype = value; } }
		internal bool Compact { get; set; }

		#endregion

		#region ================== Constructor / Disposer

		public UniversalStreamWriter()
		{
			GameConfiguration gameconfig = General.Map.Config;
			lock(configcachelock)
			{
				if(cachedmanagedfields == null || !ReferenceEquals(cachedgameconfig, gameconfig))
				{
					cachedmanagedfields = CreateManagedFieldsConfiguration(gameconfig);
					cachedgameconfig = gameconfig;
				}

				config = cachedmanagedfields;
			}
		}

		private static Configuration CreateManagedFieldsConfiguration(GameConfiguration gameconfig)
		{
			Configuration result = new Configuration();

			string[] resnames = General.ThisAssembly.GetManifestResourceNames();
			foreach(string rn in resnames)
			{
				if(rn.EndsWith(UDMF_CONFIG_NAME, StringComparison.OrdinalIgnoreCase))
				{
					using(Stream udmfcfg = General.ThisAssembly.GetManifestResourceStream(rn))
					using(StreamReader udmfcfgreader = new StreamReader(udmfcfg, Encoding.ASCII))
						result.InputConfiguration(udmfcfgreader.ReadToEnd());


					foreach(KeyValuePair<string, string> flag in gameconfig.LinedefFlags)
						result.WriteSetting("managedfields.linedef." + flag.Key, true);

					foreach(LinedefActivateInfo activate in gameconfig.LinedefActivates)
						result.WriteSetting("managedfields.linedef." + activate.Key, true);

					foreach(KeyValuePair<string, string> flag in gameconfig.SidedefFlags)
						result.WriteSetting("managedfields.sidedef." + flag.Key, true);

					foreach(KeyValuePair<string, string> flag in gameconfig.SectorFlags)
						result.WriteSetting("managedfields.sector." + flag.Key, true);
					foreach(KeyValuePair<string, string> flag in gameconfig.CeilingPortalFlags)
						result.WriteSetting("managedfields.sector." + flag.Key, true);
					foreach(KeyValuePair<string, string> flag in gameconfig.FloorPortalFlags)
						result.WriteSetting("managedfields.sector." + flag.Key, true);

					foreach(KeyValuePair<string, string> flag in gameconfig.ThingFlags)
						result.WriteSetting("managedfields.thing." + flag.Key, true);

					break;
				}
			}

			return result;
		}

		#endregion

		#region ================== Writing

		public void Write(MapSet map, Stream stream, string writenamespace)
		{
			Write(map.Vertices, map.Linedefs, map.Sidedefs, map.Sectors, map.Things, map.UnknownUDMFData, stream, writenamespace);
		}

		public void Write(ICollection<Vertex> vertices, ICollection<Linedef> linedefs,
						  ICollection<Sidedef> sidedefs, ICollection<Sector> sectors,
						  ICollection<Thing> things, ICollection<UniversalEntry> unknowndata, Stream stream, string writenamespace)
		{
			UniversalParser textmap = new UniversalParser();

			if(writenamespace != null) textmap.Root.Add("namespace", writenamespace);

			WriteUnknownData(unknowndata, textmap);

			Dictionary<Vertex, int> vertexids = new Dictionary<Vertex, int>(vertices.Count);
			Dictionary<Sidedef, int> sidedefids = new Dictionary<Sidedef, int>(sidedefs.Count);
			Dictionary<Sector, int> sectorids = new Dictionary<Sector, int>(sectors.Count);

			int counter = 0;
			foreach(Vertex v in vertices) vertexids.Add(v, counter++);
			counter = 0;
			foreach(Sidedef side in sidedefs) sidedefids.Add(side, counter++);
			counter = 0;
			foreach(Sector s in sectors) sectorids.Add(s, counter++);

			if(remembercustomtypes) General.Map.Options.ForgetUniversalFieldTypes();

			StreamWriter writer = new StreamWriter(stream, Encoding.ASCII);
			WriteGroup(textmap, writer);
			WriteVertices(vertices, textmap);
			WriteGroup(textmap, writer);
			WriteLinedefs(linedefs, textmap, sidedefids, vertexids);
			WriteGroup(textmap, writer);
			WriteSidedefs(sidedefs, textmap, sectorids);
			WriteGroup(textmap, writer);
			WriteSectors(sectors, textmap);
			WriteGroup(textmap, writer);
			WriteThings(things, textmap);
			WriteGroup(textmap, writer);
			writer.Flush();
		}

		private void WriteGroup(UniversalParser textmap, StreamWriter writer)
		{
			if(Compact) textmap.WriteCompactConfiguration(writer);
			else textmap.WriteConfiguration(writer, "\r\n", true);
			textmap.Root.Clear();
		}

		private void WriteVertices(ICollection<Vertex> vertices, UniversalParser textmap)
		{
			foreach(Vertex v in vertices)
			{
				UniversalCollection coll = new UniversalCollection();
				coll.Add("x", v.Position.x);
				coll.Add("y", v.Position.y);
				if(!double.IsNaN(v.ZCeiling)) coll.Add("zceiling", v.ZCeiling);
				if(!double.IsNaN(v.ZFloor)) coll.Add("zfloor", v.ZFloor);
				coll.Comment = v.Index.ToString();

				AddCustomFields(v, "vertex", coll);

				textmap.Root.Add("vertex", coll);
			}
		}

		private void WriteLinedefs(IEnumerable<Linedef> linedefs, UniversalParser textmap,
			IDictionary<Sidedef, int> sidedefids, IDictionary<Vertex, int> vertexids)
		{
			foreach(Linedef l in linedefs)
			{
				UniversalCollection coll = new UniversalCollection();
				if(l.Tag != 0) coll.Add("id", l.Tag);
				coll.Add("v1", vertexids[l.Start]);
				coll.Add("v2", vertexids[l.End]);
				coll.Comment = l.Index.ToString();

				if(l.Tags.Count > 1)
				{
					string[] moreidscol = new string[l.Tags.Count - 1];
					for(int i = 1; i < l.Tags.Count; i++)
					{
						moreidscol[i - 1] = l.Tags[i].ToString();
					}
					coll.Add("moreids", string.Join(" ", moreidscol));
				}
				
				if(l.Front != null && sidedefids.TryGetValue(l.Front, out int front))
					coll.Add("sidefront", front);
				else
					coll.Add("sidefront", -1);
				
				if(l.Back != null && sidedefids.TryGetValue(l.Back, out int back))
					coll.Add("sideback", back);
				else if(!Compact)
					coll.Add("sideback", -1);
				
				if(l.Action != 0) coll.Add("special", l.Action);
				for (int i = 0; i < l.Args.Length; i++)
				{
					if (l.Args[i] != 0) coll.Add("arg" + i, l.Args[i]);
				}

				foreach(KeyValuePair<string, bool> flag in l.Flags)
					if(flag.Value) coll.Add(flag.Key, flag.Value);

				AddCustomFields(l, "linedef", coll);

				textmap.Root.Add("linedef", coll);
			}
		}

		private void WriteSidedefs(ICollection<Sidedef> sidedefs, UniversalParser textmap, IDictionary<Sector, int> sectorids)
		{
			foreach(Sidedef s in sidedefs)
			{
				UniversalCollection coll = new UniversalCollection();
				if(s.OffsetX != 0) coll.Add("offsetx", s.OffsetX);
				if(s.OffsetY != 0) coll.Add("offsety", s.OffsetY);
				if(s.LongHighTexture != MapSet.EmptyLongName) coll.Add("texturetop", s.HighTexture);
				if(s.LongLowTexture != MapSet.EmptyLongName) coll.Add("texturebottom", s.LowTexture);
				if(s.LongMiddleTexture != MapSet.EmptyLongName) coll.Add("texturemiddle", s.MiddleTexture);
				coll.Add("sector", sectorids[s.Sector]);
				coll.Comment = s.Index.ToString();

				foreach(KeyValuePair<string, bool> flag in s.Flags)
					if(flag.Value) coll.Add(flag.Key, flag.Value);
				
				AddCustomFields(s, "sidedef", coll);

				textmap.Root.Add("sidedef", coll);
			}
		}

		private void WriteSectors(ICollection<Sector> sectors, UniversalParser textmap)
		{
			foreach(Sector s in sectors)
			{
				UniversalCollection coll = new UniversalCollection();
				coll.Add("heightfloor", s.FloorHeight);
				coll.Add("heightceiling", s.CeilHeight);
				coll.Add("texturefloor", s.FloorTexture);
				coll.Add("textureceiling", s.CeilTexture);
				coll.Add("lightlevel", s.Brightness);
				if(s.Effect != 0) coll.Add("special", s.Effect);
				if(s.Tag != 0) coll.Add("id", s.Tag);
				coll.Comment = s.Index.ToString();

				if(s.Tags.Count > 1)
				{
					string[] moreidscol = new string[s.Tags.Count - 1];
					for(int i = 1; i < s.Tags.Count; i++) 
					{
						moreidscol[i - 1] = s.Tags[i].ToString();
					}
					coll.Add("moreids", string.Join(" ", moreidscol));
				}

				if(s.FloorSlope.GetLengthSq() > 0) 
				{
					coll.Add("floorplane_a", s.FloorSlope.x);
					coll.Add("floorplane_b", s.FloorSlope.y);
					coll.Add("floorplane_c", s.FloorSlope.z);
					coll.Add("floorplane_d", double.IsNaN(s.FloorSlopeOffset) ? 0.0 : s.FloorSlopeOffset);
				}

				if (s.CeilSlope.GetLengthSq() > 0) 
				{
					coll.Add("ceilingplane_a", s.CeilSlope.x);
					coll.Add("ceilingplane_b", s.CeilSlope.y);
					coll.Add("ceilingplane_c", s.CeilSlope.z);
					coll.Add("ceilingplane_d", double.IsNaN(s.CeilSlopeOffset) ? 0.0 : s.CeilSlopeOffset);
				}

				foreach(KeyValuePair<string, bool> flag in s.Flags)
					if(flag.Value) coll.Add(flag.Key, flag.Value);

				AddCustomFields(s, "sector", coll);

				textmap.Root.Add("sector", coll);
			}
		}

		private void WriteThings(ICollection<Thing> things, UniversalParser textmap)
		{
			foreach(Thing t in things)
			{
				UniversalCollection coll = new UniversalCollection();
				if(t.Tag != 0) coll.Add("id", t.Tag);
				coll.Add("x", t.Position.x);
				coll.Add("y", t.Position.y);
				if(t.Position.z != 0.0f) coll.Add("height", t.Position.z);
				coll.Add("angle", t.AngleDoom);
				if(t.Pitch != 0) coll.Add("pitch", t.Pitch);
				if(t.Roll != 0) coll.Add("roll", t.Roll);
				if(t.ScaleX != 0 && t.ScaleX != 1.0f) coll.Add("scalex", t.ScaleX);
				if(t.ScaleY != 0 && t.ScaleY != 1.0f) coll.Add("scaley", t.ScaleY);
				coll.Add("type", t.Type);
				if(t.Action != 0) coll.Add("special", t.Action);
				for (int i = 0; i < t.Args.Length; i++)
				{
					if (t.Args[i] != 0) coll.Add("arg" + i, t.Args[i]);
				}
				coll.Comment = t.Index.ToString();

				if(t.Type != omitthingflagsfortype)
				{
					foreach(KeyValuePair<string, bool> flag in t.Flags)
						if(flag.Value) coll.Add(flag.Key, flag.Value);
				}

				AddCustomFields(t, "thing", coll);

				textmap.Root.Add("thing", coll);
			}
		}

		/// <summary>
		/// This writes UDMF data UDB doesn't know about to the map.
		/// </summary>
		/// <param name="data">Collection of universal entries.</param>
		/// <param name="textmap">The map</param>
		private void WriteUnknownData(ICollection<UniversalEntry> data, UniversalParser textmap)
		{
			foreach (UniversalEntry e in data)
			{
				if (e.Value is UniversalCollection)
				{
					UniversalCollection coll = new UniversalCollection();

					foreach (UniversalEntry ie in (UniversalCollection)e.Value)
						coll.Add(ie.Key, ie.Value);

					textmap.Root.Add(e.Key, coll);
				}
				else
				{
					textmap.Root.Add(e);
				}
			}
		}

		private void AddCustomFields(MapElement element, string elementname, UniversalCollection collection)
		{
			foreach(KeyValuePair<string, UniValue> f in element.Fields)
			{
				var lookup = (elementname, f.Key);
				if(!managedfields.TryGetValue(lookup, out bool managed))
				{
					managed = config.SettingExists("managedfields." + elementname + "." + f.Key);
					managedfields.Add(lookup, managed);
				}
				if(!managed)
				{
					if(remembercustomtypes)
						General.Map.Options.SetUniversalFieldType(elementname, f.Key, f.Value.Type);

					collection.Add(f.Key, f.Value.Value);
				}
			}
		}

		#endregion
	}
}

