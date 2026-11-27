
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
using System.Collections;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text;
using System.IO;
using System.Linq;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Types;

#endregion

namespace CodeImp.DoomBuilder.IO
{
	internal class UniversalStreamReader
	{
		#region ================== Constants

		private const string UDMF_CONFIG_NAME = "UDMF.cfg";
		internal const string CompactSRB2Namespace = "namespace=\"srb2\";";
		private static readonly string[] argumentnames = Enumerable.Range(0, Math.Max(Linedef.NUM_ARGS, Thing.NUM_ARGS))
			.Select(index => "arg" + index).ToArray();

		#endregion

		#region ================== Variables

		private static readonly object configcachelock = new object();
		private static GameConfiguration cachedgameconfig;
		private static Configuration cachedmanagedfields;
		private readonly Configuration config;
		private readonly IDictionary managedfields;
		private bool setknowncustomtypes;
		private bool strictchecking = true;
		private readonly Dictionary<MapElementType, Dictionary<string, UniversalType>> uifields;
		
		#endregion

		#region ================== Properties

		public bool SetKnownCustomTypes { get { return setknowncustomtypes; } set { setknowncustomtypes = value; } }
		public bool StrictChecking { get { return strictchecking; } set { strictchecking = value; } }
		internal bool RestoreSharedFOFOffsets { get; set; }
		internal bool RestoredSharedFOFOffsets { get; private set; }
		internal bool UsesCompactSRB2Textmap { get; private set; }
		internal string FOFRestoreError { get; private set; }
		
		#endregion

		#region ================== Constructor / Disposer

		public UniversalStreamReader(Dictionary<MapElementType, Dictionary<string, UniversalType>> uifields)
		{
			this.uifields = uifields;

			GameConfiguration gameconfig = General.Map.Config;
			lock(configcachelock)
			{
				if(cachedmanagedfields == null || !ReferenceEquals(cachedgameconfig, gameconfig))
				{
					cachedmanagedfields = CreateManagedFieldsConfiguration(gameconfig);
					cachedgameconfig = gameconfig;
				}

				config = cachedmanagedfields;
				managedfields = config.ReadSetting("managedfields", (IDictionary)null);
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
					
					foreach(FlagTranslation f in gameconfig.LinedefFlagsTranslation)
					{
						foreach(string fn in f.Fields)
							result.WriteSetting("managedfields.linedef." + fn, true);
					}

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

					foreach(FlagTranslation f in gameconfig.ThingFlagsTranslation)
					{
						foreach(string fn in f.Fields)
							result.WriteSetting("managedfields.thing." + fn, true);
					}
					break;
				}
			}

			return result;
		}

		#endregion

		#region ================== Reading

		public void Read(MapSet map, Stream stream)
		{
			StreamReader reader = new StreamReader(stream, Encoding.ASCII);
			UniversalParser textmap = new UniversalParser();
			Stopwatch loadwatch = Stopwatch.StartNew();
			textmap.StrictChecking = strictchecking;
			
			List<string> data = new List<string>(1000);
			for(string line = reader.ReadLine(); line != null; line = reader.ReadLine()) data.Add(line);
			UsesCompactSRB2Textmap = data.Count > 0 && data[0] == CompactSRB2Namespace;

			textmap.InputConfiguration(data.ToArray());
			long parsed = loadwatch.ElapsedMilliseconds;

			if(textmap.ErrorResult != 0)
			{
				throw new Exception("Error on line " + textmap.ErrorLine + " while parsing UDMF map data:\n" + textmap.ErrorDescription);
			}

			if(textmap.HasWarnings)
			{
				foreach (string warning in textmap.Warnings)
					General.ErrorLogger.Add(ErrorType.Warning, warning);
			}

			RestoredSharedFOFOffsets = false;
			FOFRestoreError = null;
			if(RestoreSharedFOFOffsets && data.Exists(SRB2FOFExportRollback.HasMarkers))
			{
				try { RestoredSharedFOFOffsets = SRB2FOFExportRollback.Restore(textmap); }
				catch(InvalidDataException e)
				{
					FOFRestoreError = e.Message;
					General.ErrorLogger.Add(ErrorType.Warning, e.Message);
				}
			}

			List<UniversalCollection> vertices = new List<UniversalCollection>();
			List<UniversalCollection> sectors = new List<UniversalCollection>();
			List<UniversalCollection> linedefs = new List<UniversalCollection>();
			List<UniversalCollection> sidedefs = new List<UniversalCollection>();
			List<UniversalCollection> things = new List<UniversalCollection>();
			List<UniversalEntry> unknown = new List<UniversalEntry>();
			ClassifyTopLevelEntries(textmap.Root, vertices, sectors, linedefs, sidedefs, things, unknown);

			Vertex[] vertexlink = ReadVertices(map, vertices);
			Sector[] sectorlink = ReadSectors(map, sectors);
			ReadLinedefs(map, linedefs, sidedefs, vertexlink, sectorlink);
			ReadThings(map, things);

			map.UnknownUDMFData = unknown;
			General.WriteLogLine("UDMF load timing: read and parse " + parsed + " ms, create map elements "
				+ (loadwatch.ElapsedMilliseconds - parsed) + " ms.");
		}

		private void ReadThings(MapSet map, List<UniversalCollection> collections)
		{
			map.SetCapacity(0, 0, 0, 0, map.Things.Count + collections.Count);
			for(int i = 0; i < collections.Count; i++)
			{
				UniversalCollection c = collections[i];
				int[] args = new int[Thing.NUM_ARGS];
				string where = "thing " + i;
				double x = GetCollectionEntry(c, "x", true, 0.0, where);
				double y = GetCollectionEntry(c, "y", true, 0.0, where);
				double height = GetCollectionEntry(c, "height", false, 0.0, where);
				int tag = GetCollectionEntry(c, "id", false, 0, where);
				int angledeg = GetCollectionEntry(c, "angle", false, 0, where);
				int pitch = GetCollectionEntry(c, "pitch", false, 0, where);
				int roll = GetCollectionEntry(c, "roll", false, 0, where);
				double scaleX = GetCollectionEntry(c, "scalex", false, 1.0, where);
				double scaleY = GetCollectionEntry(c, "scaley", false, 1.0, where);
				double scale = GetCollectionEntry(c, "scale", false, 0.0, where);
				int type = GetCollectionEntry(c, "type", true, 0, where);
				int special = GetCollectionEntry(c, "special", false, 0, where);
				for (int j = 0; j < args.Length; j++)
					args[j] = GetCollectionEntry(c, argumentnames[j], false, 0, where);

				if(scale != 0)
				{
					scaleX = scale;
					scaleY = scale;
				}

				Dictionary<string, bool> stringflags = new Dictionary<string, bool>(StringComparer.Ordinal);
				foreach(KeyValuePair<string, string> flag in General.Map.Config.ThingFlags)
					stringflags[flag.Key] = GetCollectionEntry(c, flag.Key, false, false, where);
				foreach(FlagTranslation ft in General.Map.Config.ThingFlagsTranslation)
				{
					foreach(string field in ft.Fields)
						stringflags[field] = GetCollectionEntry(c, field, false, false, where);
				}

				Thing t = map.CreateThing();
				if(t != null)
				{
					t.Update(type, x, y, height, angledeg, pitch, roll, scaleX, scaleY, stringflags, 0, tag, special, args);

					ReadCustomFields(c, t, "thing");
				}
			}
		}

		private void ReadLinedefs(MapSet map, List<UniversalCollection> linescolls,
			List<UniversalCollection> sidescolls,
			Vertex[] vertexlink, Sector[] sectorlink)
		{
			int sidecapacity = Math.Max(sidescolls.Count, linescolls.Count * 2);
			map.SetCapacity(0, map.Linedefs.Count + linescolls.Count, map.Sidedefs.Count + sidecapacity, 0, 0);
			var gameconfig = General.Map.Config;
			var linedefflags = gameconfig.LinedefFlags;
			var translatedflags = gameconfig.LinedefFlagsTranslation;
			var activations = gameconfig.LinedefActivates;
			int flagcapacity = linedefflags.Count + activations.Count;
			foreach(FlagTranslation translation in translatedflags) flagcapacity += translation.Fields.Count;
			char[] splitter = { ' ' };
			for(int i = 0; i < linescolls.Count; i++)
			{
				UniversalCollection lc = linescolls[i];
				int[] args = new int[Linedef.NUM_ARGS];
				string where = "linedef " + i;
				int v1 = GetCollectionEntry(lc, "v1", true, 0, where);
				int v2 = GetCollectionEntry(lc, "v2", true, 0, where);

				if((uint)v1 >= (uint)vertexlink.Length || (uint)v2 >= (uint)vertexlink.Length
					|| vertexlink[v1] == null || vertexlink[v2] == null)
				{
					General.ErrorLogger.Add(ErrorType.Warning, "Linedef " + i + " references one or more invalid vertices. Linedef has been removed.");
					continue;
				}
				Vertex start = vertexlink[v1];
				Vertex end = vertexlink[v2];

				int tag = GetCollectionEntry(lc, "id", false, 0, where);
				int special = GetCollectionEntry(lc, "special", false, 0, where);
				for (int j = 0; j < args.Length; j++)
					args[j] = GetCollectionEntry(lc, argumentnames[j], false, 0, where);
				int s1 = GetCollectionEntry(lc, "sidefront", false, -1, where);
				int s2 = GetCollectionEntry(lc, "sideback", false, -1, where);

				List<int> tags = new List<int> { tag };
				string moreids = GetCollectionEntry(lc, "moreids", false, string.Empty, where);
				if(!string.IsNullOrEmpty(moreids))
				{
					string[] moreidscol = moreids.Split(splitter, StringSplitOptions.RemoveEmptyEntries);
					foreach(string sid in moreidscol)
					{
						int id;
						if(int.TryParse(sid.Trim(), out id) && id != 0 && !tags.Contains(id))
						{
							tags.Add(id);
						}
					}
				}
				if(tag == 0 && tags.Count > 1) tags.RemoveAt(0);

				Dictionary<string, bool> stringflags = new Dictionary<string, bool>(flagcapacity, StringComparer.Ordinal);
				foreach(KeyValuePair<string, string> flag in linedefflags)
					stringflags[flag.Key] = GetCollectionEntry(lc, flag.Key, false, false, where);
				foreach(FlagTranslation ft in translatedflags)
				{
					foreach(string field in ft.Fields)
						stringflags[field] = GetCollectionEntry(lc, field, false, false, where);
				}
				
				foreach(LinedefActivateInfo activate in activations)
					stringflags[activate.Key] = GetCollectionEntry(lc, activate.Key, false, false, where);

				if(Vector2D.ManhattanDistance(start.Position, end.Position) > 0.0001f)
				{
					Linedef l = map.CreateLinedef(start, end);
					if(l != null)
					{
						l.Update(stringflags, 0, 0,tags, special, args);
						l.UpdateCache();

						ReadCustomFields(lc, l, "linedef");

						if(s1 > -1)
						{
							if(s1 < sidescolls.Count) 
								ReadSidedef(map, sidescolls[s1], l, true, sectorlink, s1);
							else
								General.ErrorLogger.Add(ErrorType.Warning, "Linedef " + i + " references invalid front sidedef " + s1 + ". Sidedef has been removed.");
						}

						if(s2 > -1)
						{
							if(s2 < sidescolls.Count) 
								ReadSidedef(map, sidescolls[s2], l, false, sectorlink, s2);
							else
								General.ErrorLogger.Add(ErrorType.Warning, "Linedef " + i + " references invalid back sidedef " + s1 + ". Sidedef has been removed.");
						}
					}
				} 
				else 
				{
					General.ErrorLogger.Add(ErrorType.Warning, "Linedef " + i + " is zero-length. Linedef has been removed.");
				}
			}
		}

		private void ReadSidedef(MapSet map, UniversalCollection sc, Linedef ld,
								 bool front, Sector[] sectorlink, int index)
		{
			string where = "linedef " + ld.Index + (front ? " front sidedef " : " back sidedef ") + index;
			int offsetx = GetCollectionEntry(sc, "offsetx", false, 0, where);
			int offsety = GetCollectionEntry(sc, "offsety", false, 0, where);
			string thigh = GetCollectionEntry(sc, "texturetop", false, "-", where);
			string tlow = GetCollectionEntry(sc, "texturebottom", false, "-", where);
			string tmid = GetCollectionEntry(sc, "texturemiddle", false, "-", where);
			int sector = GetCollectionEntry(sc, "sector", true, 0, where);

			var sidedefFlags = General.Map.Config.SidedefFlags;
			Dictionary<string, bool> stringflags = new Dictionary<string, bool>(sidedefFlags.Count, StringComparer.Ordinal);
			foreach(KeyValuePair<string, string> flag in sidedefFlags)
				stringflags[flag.Key] = GetCollectionEntry(sc, flag.Key, false, false, where);

			if((uint)sector < (uint)sectorlink.Length && sectorlink[sector] != null)
			{
				Sidedef s = map.CreateSidedef(ld, front, sectorlink[sector]);
				if(s != null)
				{
					s.Update(offsetx, offsety, thigh, tmid, tlow, stringflags);

					ReadCustomFields(sc, s, "sidedef");
				}
			}
			else
			{
				General.ErrorLogger.Add(ErrorType.Warning, "Sidedef references invalid sector " + sector + ". Sidedef has been removed.");
			}
		}

		private Sector[] ReadSectors(MapSet map, List<UniversalCollection> collections)
		{
			Sector[] link = new Sector[collections.Count];

			map.SetCapacity(0, 0, 0, map.Sectors.Count + collections.Count, 0);
			char[] splitter = new[] { ' ' };
			for(int i = 0; i < collections.Count; i++)
			{
				UniversalCollection c = collections[i];
				string where = "sector " + i;
				int hfloor = GetCollectionEntry(c, "heightfloor", false, 0, where);
				int hceil = GetCollectionEntry(c, "heightceiling", false, 0, where);
				string tfloor = GetCollectionEntry(c, "texturefloor", true, "-", where);
				string tceil = GetCollectionEntry(c, "textureceiling", true, "-", where);
				int bright = GetCollectionEntry(c, "lightlevel", false, 160, where);
				int special = GetCollectionEntry(c, "special", false, 0, where);
				int tag = GetCollectionEntry(c, "id", false, 0, where);

				List<int> tags = new List<int> { tag };
				string moreids = GetCollectionEntry(c, "moreids", false, string.Empty, where);
				if(!string.IsNullOrEmpty(moreids)) 
				{
					string[] moreidscol = moreids.Split(splitter, StringSplitOptions.RemoveEmptyEntries);
					foreach(string sid in moreidscol)
					{
						int id;
						if(int.TryParse(sid.Trim(), out id) && id != 0 && !tags.Contains(id)) 
						{
							tags.Add(id);
						}
					}
				}
				if(tag == 0 && tags.Count > 1) tags.RemoveAt(0);

				double fslopex = GetCollectionEntry(c, "floorplane_a", false, 0.0, where);
				double fslopey = GetCollectionEntry(c, "floorplane_b", false, 0.0, where);
				double fslopez = GetCollectionEntry(c, "floorplane_c", false, 0.0, where);
				double foffset = GetCollectionEntry(c, "floorplane_d", false, double.NaN, where);

				double cslopex = GetCollectionEntry(c, "ceilingplane_a", false, 0.0, where);
				double cslopey = GetCollectionEntry(c, "ceilingplane_b", false, 0.0, where);
				double cslopez = GetCollectionEntry(c, "ceilingplane_c", false, 0.0, where);
				double coffset = GetCollectionEntry(c, "ceilingplane_d", false, double.NaN, where);

				Dictionary<string, bool> stringflags = new Dictionary<string, bool>(StringComparer.Ordinal);
				foreach(KeyValuePair<string, string> flag in General.Map.Config.SectorFlags)
					stringflags[flag.Key] = GetCollectionEntry(c, flag.Key, false, false, where);
				foreach(KeyValuePair<string, string> flag in General.Map.Config.CeilingPortalFlags)
					stringflags[flag.Key] = GetCollectionEntry(c, flag.Key, false, false, where);
				foreach(KeyValuePair<string, string> flag in General.Map.Config.FloorPortalFlags)
					stringflags[flag.Key] = GetCollectionEntry(c, flag.Key, false, false, where);

				Sector s = map.CreateSector();
				if(s != null)
				{
					s.Update(hfloor, hceil, tfloor, tceil, special, stringflags, tags, bright, foffset, new Vector3D(fslopex, fslopey, fslopez).GetNormal(), coffset, new Vector3D(cslopex, cslopey, cslopez).GetNormal());

					ReadCustomFields(c, s, "sector");

					link[i] = s;
				}
			}

			return link;
		}

		private Vertex[] ReadVertices(MapSet map, List<UniversalCollection> collections)
		{
			Vertex[] link = new Vertex[collections.Count];

			map.SetCapacity(map.Vertices.Count + collections.Count, 0, 0, 0, 0);
			for(int i = 0; i < collections.Count; i++)
			{
				UniversalCollection c = collections[i];
				string where = "vertex " + i;
				double x = GetCollectionEntry(c, "x", true, 0.0, where);
				double y = GetCollectionEntry(c, "y", true, 0.0, where);

                if (double.IsNaN(x) || double.IsNaN(y))
                {
                    x = y = 0.0;
                    General.ErrorLogger.Add(ErrorType.Warning, string.Format("Vertex {0} has NaN coordinates, resetting to 0,0", i));
                }

				Vertex v = map.CreateVertex(new Vector2D(x, y));
				if(v != null)
				{
					v.ZCeiling = GetCollectionEntry(c, "zceiling", false, double.NaN, where);
					v.ZFloor = GetCollectionEntry(c, "zfloor", false, double.NaN, where);
					
					ReadCustomFields(c, v, "vertex");

					link[i] = v;
				}
			}

			return link;
		}

		private void ReadCustomFields(UniversalCollection collection, MapElement element, string elementname)
		{
			element.Fields.BeforeFieldsChange();
			IDictionary managed = (IDictionary)managedfields?[elementname];
			Dictionary<string, UniversalType> editorfields;
			uifields.TryGetValue(element.ElementType, out editorfields);
			
			foreach(UniversalEntry e in collection)
			{
				UniversalType fieldtype;
				if(editorfields != null && editorfields.TryGetValue(e.Key, out fieldtype))
				{
					int type = (int)fieldtype;

					object value = e.Value;

					if(type == (int)UniversalType.Float && e.Value is int) 
					{
						value = (double)(int)e.Value;
					} 
					else if(!e.IsValidType(e.Value.GetType())) 
					{
						General.ErrorLogger.Add(ErrorType.Warning, element + ": the value of entry \"" + e.Key + "\" is of incompatible type (expected " + e.GetType().Name + ", but got " + e.Value.GetType().Name + "). If you save the map, this value will be ignored.");
						continue;
					}

					element.Fields[e.Key] = new UniValue(type, value);

				}
				else if(e.Key.IndexOf('.') >= 0 ? !config.SettingExists("managedfields." + elementname + "." + e.Key)
					: managed == null || !managed.Contains(e.Key))
				{
					int type = (int)UniversalType.Integer;

					if(setknowncustomtypes) 
					{
						type = General.Map.Options.GetUniversalFieldType(elementname, e.Key, -1);

						if(type != -1) 
						{
							object value = e.Value;

							if(type == (int)UniversalType.Float && e.Value is int) 
							{
								value = (float)(int)e.Value;
							} 
							else if(!e.IsValidType(e.Value.GetType())) 
							{
								General.ErrorLogger.Add(ErrorType.Warning, element + ": the value of entry \"" + e.Key + "\" is of incompatible type (expected " + e.GetType().Name + ", but got " + e.Value.GetType().Name + "). If you save the map, this value will be ignored.");
								continue;
							}

							element.Fields[e.Key] = new UniValue(type, value);
							continue;
						}
					}

					if(e.Value is int) type = (int)UniversalType.Integer;
					else if(e.Value is double) type = (int)UniversalType.Float;
					else if(e.Value is bool) type = (int)UniversalType.Boolean;
					else if(e.Value is string) type = (int)UniversalType.String;

					element.Fields[e.Key] = new UniValue(type, e.Value);
				}
			}
		}

		private static T GetCollectionEntry<T>(UniversalCollection c, string entryname, bool required, T defaultvalue, string where)
		{
			UniversalEntry e;
			if(c.TryGetEntry(entryname, out e))
			{
				if((typeof(T) == typeof(double)) && (e.Value is int))
				{
					object fvalue = (double)(int)e.Value;
					return (T)fvalue;
				}

				e.ValidateType(typeof(T));
				return (T)e.Value;
			}

			if(required)
				General.ErrorLogger.Add(ErrorType.Error, "Error while reading UDMF map data: Missing required field \"" + entryname + "\" at " + where + ".");
			return defaultvalue;
		}

		private static void ClassifyTopLevelEntries(UniversalCollection collection,
			List<UniversalCollection> vertices, List<UniversalCollection> sectors,
			List<UniversalCollection> linedefs, List<UniversalCollection> sidedefs,
			List<UniversalCollection> things, List<UniversalEntry> unknown)
		{
			foreach(UniversalEntry e in collection)
			{
				UniversalCollection uc = e.Value as UniversalCollection;
				switch(e.Key)
				{
					case "vertex": if(uc != null) vertices.Add(uc); break;
					case "sector": if(uc != null) sectors.Add(uc); break;
					case "linedef": if(uc != null) linedefs.Add(uc); break;
					case "sidedef": if(uc != null) sidedefs.Add(uc); break;
					case "thing": if(uc != null) things.Add(uc); break;
					case "namespace": break;
					default: unknown.Add(e); break;
				}
			}
		}

		#endregion
	}
}

