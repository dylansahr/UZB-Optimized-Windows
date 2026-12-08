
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
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CodeImp.DoomBuilder.Compilers;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data.Scripting;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.ZDoom;

#endregion

namespace CodeImp.DoomBuilder.Data
{
	internal sealed class WADReader : DataReader
	{
		#region ================== Constants

		private const int TX_WORLDPANNING = 0x8000;

		private const string spriteFrameAndRotation = @"[A-Za-z0-9!@\[\]\\][0-9A-Ga-g]";
		private static readonly Regex sprite6 = new Regex(@"^\S{4}" + spriteFrameAndRotation + "$");
		private static readonly Regex sprite8 = new Regex(@"^\S{4}" + spriteFrameAndRotation + spriteFrameAndRotation + "$");

		private static readonly Regex voxel = new Regex(@"^\S{4}(([A-Za-z][0-9]){0,2}|[A-Za-z]{0,1})$");

		#endregion

		#region ================== Structures

		private struct LumpRange
		{
			public int start;
			public int end;
		}

		#endregion

		#region ================== Variables

		public bool Silent = false;

		private readonly GameConfiguration configuration;
		private WAD file;
		private List<Lump> suspendeddirectory;
		private bool is_iwad;
		private bool strictpatches;
		
		private List<LumpRange> flatranges;
		private List<LumpRange> invertedflatranges;
		private List<LumpRange> patchranges;
		private List<LumpRange> spriteranges;
		private List<LumpRange> textureranges;
		private List<LumpRange> hiresranges;
		private List<LumpRange> colormapranges;
		private List<LumpRange> voxelranges;
		
		#endregion

		#region ================== Properties

		public bool IsIWAD { get { return is_iwad; } }
		internal WAD WadFile { get { return file; } }
		internal PK3StructuredReader ParentResource;

		#endregion

		#region ================== Constructor / Disposer

		public WADReader(DataLocation dl, GameConfiguration config, bool asreadonly) : base(dl, asreadonly)
		{
			General.WriteLogLine("Opening WAD resource \"" + location.location + "\"");

			if(!File.Exists(location.location))
				throw new FileNotFoundException("Could not find the file \"" + location.location + "\"", location.location);

			file = new WAD(location.location, asreadonly);
			configuration = config;
			strictpatches = dl.option1;
			Initialize(config);

			GC.SuppressFinalize(this);
		}

		internal WADReader(DataLocation dl, GameConfiguration config, bool asreadonly, bool create) : base(dl, asreadonly)
		{
			if(!create)
			{
				General.WriteLogLine("Opening WAD resource \"" + location.location + "\"");

				if(!File.Exists(location.location))
					throw new FileNotFoundException("Could not find the file \"" + location.location + "\"", location.location);
			}

			file = new WAD(location.location, asreadonly);
			configuration = config;
			strictpatches = dl.option1;
			Initialize(config);

			GC.SuppressFinalize(this);
		}

		private void Initialize(GameConfiguration config)
		{
			is_iwad = file.IsIWAD;
			isreadonly |= file.IsReadOnly;
			
			patchranges = new List<LumpRange>();
			spriteranges = new List<LumpRange>();
			flatranges = new List<LumpRange>();
			textureranges = new List<LumpRange>();
			hiresranges = new List<LumpRange>();
			colormapranges = new List<LumpRange>();
			voxelranges = new List<LumpRange>();
			
			FindRanges(config, patchranges, config.PatchRanges, "patches", "Patch");
			FindRanges(config, spriteranges, config.SpriteRanges, "sprites", "Sprite");
			FindRanges(config, flatranges, config.FlatRanges, "flats", "Flat");
			FindRanges(config, textureranges, config.TextureRanges, "textures", "Texture");
			FindRanges(config, hiresranges, config.HiResRanges, "hires", "HiRes texture");
			FindRanges(config, colormapranges, config.ColormapRanges, "colormaps", "Colormap");
			FindRanges(config, voxelranges, config.VoxelRanges, "voxels", "Voxel");

			invertedflatranges = new List<LumpRange>();

			if(flatranges.Count > 0) 
			{
				if(flatranges[0].start > 0) 
				{
					LumpRange range = new LumpRange {start = 0, end = flatranges[0].start - 1};
					invertedflatranges.Add(range);
				}

				for(int i = 1; i < flatranges.Count; i++) 
				{
					LumpRange range = new LumpRange { start = flatranges[i - 1].end + 1, end = flatranges[i].start - 1 };
					invertedflatranges.Add(range);
				}

				if(flatranges[flatranges.Count - 1].end < file.Lumps.Count - 1) 
				{
					LumpRange range = new LumpRange { start = flatranges[flatranges.Count - 1].end + 1, end = file.Lumps.Count - 1 };
					invertedflatranges.Add(range);
				}
			} 
			else
			{ 
				LumpRange range = new LumpRange {start = 0, end = file.Lumps.Count - 1};
				invertedflatranges.Add(range);
			}
		}

		public override void Dispose()
		{
			if(!isdisposed)
			{
				General.WriteLogLine("Closing WAD resource \"" + location.location + "\"");

                if (file != null)
				    file.Dispose();
				
				base.Dispose();
			}
		}

		#endregion

		#region ================== Management

		public override string GetTitle()
		{
			return Path.GetFileName(location.location);
		}

		public override void Suspend()
		{
			suspendeddirectory = file.Lumps;
			file.Dispose();
            file = null;
			base.Suspend();
		}

		public override void Resume()
		{
			base.Resume();
            file = new WAD(location.location, IsReadOnly);

			if(!HasSameLumpDirectory()) Initialize(configuration);
			suspendeddirectory = null;
        }

		private bool HasSameLumpDirectory()
		{
			List<Lump> lumps = file.Lumps;
			if(suspendeddirectory.Count != lumps.Count) return false;
			for(int i = 0; i < lumps.Count; i++)
				if(suspendeddirectory[i].LongName != lumps[i].LongName) return false;
			return true;
		}

        private void FindRanges(GameConfiguration config, List<LumpRange> ranges, IDictionary rangeinfos, string rangename, string elementname)
		{
			Dictionary<LumpRange, KeyValuePair<string, string>> failedranges = new Dictionary<LumpRange, KeyValuePair<string, string>>();
			Dictionary<int, bool> successfulrangestarts = new Dictionary<int, bool>();
			Dictionary<int, bool> failedrangestarts = new Dictionary<int, bool>();
			
			foreach(DictionaryEntry r in rangeinfos)
			{
				string rangestart = config.ReadSetting(rangename + "." + r.Key + ".start", "");
				string rangeend = config.ReadSetting(rangename + "." + r.Key + ".end", "");
				if((rangestart.Length > 0) && (rangeend.Length > 0))
				{
					int startindex = file.FindLumpIndex(rangestart);
					while(startindex > -1)
					{
						LumpRange range = new LumpRange { start = startindex, end = file.FindLumpIndex(rangeend, startindex) };
						if(range.end > -1)
						{
							if(!successfulrangestarts.ContainsKey(startindex)) successfulrangestarts.Add(startindex, false);
							ranges.Add(range);
							startindex = file.FindLumpIndex(rangestart, range.end);
						}
						else
						{
							if(!failedrangestarts.ContainsKey(startindex))
							{
								failedranges.Add(range, new KeyValuePair<string, string>(rangestart, rangeend));
								failedrangestarts.Add(startindex, false);
							}
							
							startindex = -1;
						}
					}
				}
			}

			if(!file.IsOfficialIWAD)
			{
				foreach(KeyValuePair<LumpRange, KeyValuePair<string, string>> group in failedranges)
				{
					if(successfulrangestarts.ContainsKey(group.Key.start)) continue;
					if (!Silent) General.ErrorLogger.Add(ErrorType.Warning, "\"" + group.Value.Key + "\" range at index " + group.Key.start + " is not closed in resource \"" + location.GetDisplayName() + "\" (\"" + group.Value.Value + "\" marker is missing).");
				}

				foreach(LumpRange range in ranges)
				{
					HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
					for(int i = range.start + 1; i < range.end; i++)
					{
						if (names.Contains(file.Lumps[i].Name))
						{
							if (!Silent) General.ErrorLogger.Add(ErrorType.Warning, elementname + " \"" + file.Lumps[i].Name + "\", index " + i + " is double defined in resource \"" + location.GetDisplayName() + "\".");
						}
						else
							names.Add(file.Lumps[i].Name);
					}
				}
			}
		}
		
		#endregion

		#region ================== Palette

		public override Playpal LoadPalette()
		{
			if(issuspended) throw new Exception("Data reader is suspended");
			
			Lump lump = file.FindLump("PLAYPAL");
            if (lump != null)
            {
                using (Stream s = lump.GetSafeStream())
                    return new Playpal(s);
            }
			return null;
		}

		public override ColorMap LoadMainColorMap(Playpal palette)
		{
			if(issuspended) throw new Exception("Data reader is suspended");
			
			Lump lump = file.FindLump("COLORMAP");
			if (lump != null) 
			{
				using (Stream s = lump.GetSafeStream())
					return new ColorMap(s, palette);
			}
			return null;
		}

		#endregion

		#region ================== Colormaps

		public override ICollection<ImageData> LoadColormaps()
		{
			List<ImageData> images = new List<ImageData>();

			if(issuspended) throw new Exception("Data reader is suspended");

			foreach(DictionaryEntry r in General.Map.Config.ColormapRanges)
			{
				string rangestart = General.Map.Config.ReadSetting("colormaps." + r.Key + ".start", "");
				string rangeend = General.Map.Config.ReadSetting("colormaps." + r.Key + ".end", "");
				if((rangestart.Length > 0) && (rangeend.Length > 0))
				{
					LoadColormapsRange(rangestart, rangeend, ref images);
				}
			}

			foreach(ImageData img in images) textureset.AddFlat(img);

			return images;
		}

		private void LoadColormapsRange(string startlump, string endlump, ref List<ImageData> images)
		{
			int startindex = file.FindLumpIndex(startlump);
			while(startindex > -1)
			{
				int endindex = file.FindLumpIndex(endlump, startindex + 1);
				if(endindex > -1)
				{
					for(int i = startindex + 1; i < endindex; i++)
					{
						if(file.Lumps[i].Length > 0)
						{
							ColormapImage image = new ColormapImage(file.Lumps[i].Name);

							images.Add(image);
						}
					}
				}

				startindex = file.FindLumpIndex(startlump, startindex + 1);
			}
		}

		public override Stream GetColormapData(string pname)
		{
			if(issuspended) throw new Exception("Data reader is suspended");

			if(strictpatches)
			{
				foreach(LumpRange range in colormapranges)
				{
					Lump lump = file.FindLump(pname, range.start, range.end);
					if(lump != null) return lump.GetSafeStream();
				}
			}
			else
			{
				Lump lump = file.FindLump(pname);
				if(lump != null) return lump.GetSafeStream();
			}

			return null;
		}

		#endregion

		#region ================== Textures

		public override IEnumerable<ImageData> LoadTextures(PatchNames pnames, Dictionary<string, TexturesParser> cachedparsers)
		{
			if(issuspended) throw new Exception("Data reader is suspended");

			List<ImageData> images = new List<ImageData>();
			float defaultscale = General.Map.Config.DefaultTextureScale;

			Lump lump = file.FindLump("TEXTURE1");
			if(lump != null) 
			{
				LoadTextureSet("TEXTURE1", lump.GetSafeStream(), ref images, pnames, Silent);
				if(images.Count > 0) images.RemoveAt(0);
			}
			lump = file.FindLump("TEXTURE2");
			if(lump != null) LoadTextureSet("TEXTURE2", lump.GetSafeStream(), ref images, pnames, Silent);
			
			foreach(LumpRange range in textureranges)
			{
				for(int i = range.start + 1; i < range.end; i++) 
				{
					if(file.Lumps[i].Length > 0) 
					{
						SimpleTextureImage image = new SimpleTextureImage(file.Lumps[i].Name, file.Lumps[i].Name, defaultscale, defaultscale);

						images.Add(image);
					} 
					else 
					{
						if (!Silent) General.ErrorLogger.Add(ErrorType.Error, "Can't load texture \"" + file.Lumps[i].Name + "\" from \"" + location.GetDisplayName() + "\" because it doesn't contain any data.");
					}
				}
			}
			
			int lumpindex = file.FindLumpIndex("TEXTURES");
			while(lumpindex > -1)
			{
				string fullpath = Path.Combine(this.location.location, "TEXTURES#" + lumpindex);
				if(cachedparsers.ContainsKey(fullpath))
				{
					foreach(TextureStructure t in cachedparsers[fullpath].Textures)
						images.Add(t.MakeImage());

					foreach (TextureStructure t in cachedparsers[fullpath].WallTextures)
						images.Add(t.MakeImage());
				}
				else
				{
                    Stream filedata = file.Lumps[lumpindex].GetSafeStream();
                    cachedparsers.Add(fullpath, LoadTEXTURESTextures(new TextResourceData(this, filedata, "TEXTURES", lumpindex, true), ref images));
					filedata.Dispose();
				}

				lumpindex = file.FindLumpIndex("TEXTURES", lumpindex + 1);
			}
			
			foreach(ImageData img in images) textureset.AddTexture(img);

			return images;
		}

		public override IEnumerable<HiResImage> LoadHiResTextures()
		{
			List<HiResImage> images = new List<HiResImage>();
			
			foreach(LumpRange range in hiresranges)
			{
				for(int i = range.start + 1; i < range.end; i++)
				{
					if(file.Lumps[i].Length > 0)
					{
						images.Add(new HiResImage(file.Lumps[i].Name));
					}
					else
					{
						if (!Silent) General.ErrorLogger.Add(ErrorType.Error, "Can't load HiRes texture \"" + file.Lumps[i].Name + "\" from \"" + location.GetDisplayName() + "\" because it doesn't contain any data.");
					}
				}
			}

			return images;
		}

		public static TexturesParser LoadTEXTURESTextures(TextResourceData data, ref List<ImageData> images)
		{
			TexturesParser parser = new TexturesParser();
			parser.Parse(data, false);
			if(parser.HasError) parser.LogError();

			foreach (TextureStructure t in parser.Textures)
				images.Add(t.MakeImage());

			foreach (TextureStructure t in parser.WallTextures)
				images.Add(t.MakeImage());

			if(!General.Map.Data.ScriptResources.ContainsKey(parser.ScriptType))
				General.Map.Data.ScriptResources[parser.ScriptType] = new HashSet<ScriptResource>();

			foreach(KeyValuePair<string, ScriptResource> group in parser.ScriptResources)
				General.Map.Data.ScriptResources[parser.ScriptType].Add(group.Value);

			return parser;
		}
		
		public static void LoadTextureSet(string sourcename, Stream texturedata, ref List<ImageData> images, PatchNames pnames, bool silent)
		{
			if(texturedata.Length == 0) return;
			BinaryReader reader = new BinaryReader(texturedata);

			float defaultscale = General.Map.Config.DefaultTextureScale;
			
			texturedata.Seek(0, SeekOrigin.Begin);
			uint numtextures = reader.ReadUInt32();
			
			texturedata.Seek(4 * numtextures, SeekOrigin.Current);

			for(uint i = 0; i < numtextures; i++)
			{
				byte[] namebytes = reader.ReadBytes(8);
				int flags = reader.ReadUInt16();
				bool worldpanning = (flags & TX_WORLDPANNING) != 0;
				byte scalebytex = reader.ReadByte();
				byte scalebytey = reader.ReadByte();
				int width = reader.ReadInt16();
				int height = reader.ReadInt16();
				int patches = reader.ReadInt16();
				
				bool strifedata;
				if(patches == 0)
				{
					texturedata.Seek(2, SeekOrigin.Current);
					patches = reader.ReadInt16();
					strifedata = false;
				}
				else
				{
					strifedata = true;
				}

				float scalex = (scalebytex == 0 ? defaultscale : 1f / (scalebytex / 8f));
				float scaley = (scalebytey == 0 ? defaultscale : 1f / (scalebytey / 8f));
				
				if((width > 0) && (height > 0) && (patches > 0) && (scalex != 0) || (scaley != 0))
				{
					string texname = Lump.MakeNormalName(namebytes, WAD.ENCODING);
					TextureImage image = null;
					if(texname.Length > 0)
					{
						image = new TextureImage(sourcename, Lump.MakeNormalName(namebytes, WAD.ENCODING),
												 width, height, scalex, scaley, worldpanning);
					}
					else
					{
						if (!silent) General.ErrorLogger.Add(ErrorType.Error, "Can't load an unnamed texture from \"" + sourcename + "\". Please consider giving names to your resources.");
					}
					
					for(int p = 0; p < patches; p++)
					{
						int px = reader.ReadInt16();
						int py = reader.ReadInt16();
						int pi = reader.ReadUInt16();
						if(!strifedata) texturedata.Seek(4, SeekOrigin.Current);
						
						if((pi >= 0) && (pi < pnames.Length))
						{
							if(pnames[pi].Length > 0)
							{
								if(image != null) image.AddPatch(new TexturePatch(pnames[pi], px, py));
							}
							else
							{
								if (!silent) General.ErrorLogger.Add(ErrorType.Error, "Can't use an unnamed patch referenced in \"" + sourcename + "\". Please consider giving names to your resources.");
							}
						}
					}
					
					if(image != null) images.Add(image);
				}
				else
				{
					texturedata.Seek(6 * patches, SeekOrigin.Current);
					if(!strifedata) texturedata.Seek(4 * patches, SeekOrigin.Current);
				}
			}
		}

		public override PatchNames LoadPatchNames()
		{
			if(issuspended) throw new Exception("Data reader is suspended");

			Lump lump = file.FindLump("PNAMES");
            if (lump != null)
            {
                using (Stream s = lump.GetSafeStream())
                    return new PatchNames(s);
            }
			return null;
		}

		public override Stream GetPatchData(string pname, bool longname, ref string patchlocation)
		{
			if(issuspended) throw new Exception("Data reader is suspended");
			if(longname) return null;
			Lump lump;

			foreach(LumpRange range in patchranges) 
			{
				lump = file.FindLump(pname, range.start, range.end);
				if(lump != null) return lump.GetSafeStream();
			}
			
			if(!strictpatches) 
			{
				foreach(LumpRange range in invertedflatranges) 
				{
					lump = file.FindLump(pname, range.start, range.end);
					if(lump != null)
					{
						patchlocation = location.GetDisplayName();
						return lump.GetSafeStream();
					}
				}

				foreach(LumpRange range in flatranges) 
				{
					lump = file.FindLump(pname, range.start, range.end);
					if(lump != null)
					{
						patchlocation = location.GetDisplayName();
						return lump.GetSafeStream();
					}
				}
			}
			
			return null;
		}

		public override Stream GetTextureData(string pname, bool longname, ref string texturelocation)
		{
			if(issuspended) throw new Exception("Data reader is suspended");
			if(longname) return null;

			foreach(LumpRange range in textureranges)
			{
				Lump lump = file.FindLump(pname, range.start, range.end);
				if(lump != null)
				{
					texturelocation = location.GetDisplayName();
					return lump.GetSafeStream();
				}
			}

			return null;
		}

		public override Stream GetHiResTextureData(string name, ref string hireslocation)
		{
			if(issuspended) throw new Exception("Data reader is suspended");

			foreach(LumpRange range in hiresranges)
			{
				Lump lump = file.FindLump(name, range.start, range.end);
				if(lump != null)
				{
					hireslocation = location.GetDisplayName();
					return lump.GetSafeStream();
				}
			}

			return null;
		}

		#endregion
		
		#region ================== Flats

		public override IEnumerable<ImageData> LoadFlats(Dictionary<string, TexturesParser> cachedparsers) 
		{
			if(issuspended) throw new Exception("Data reader is suspended");

			List<ImageData> images = new List<ImageData>();
			foreach(LumpRange range in flatranges)
			{
				if(range.end < range.start + 2) continue;

				for(int i = range.start + 1; i < range.end; i++) 
				{
					if(file.Lumps[i].Length > 0)
					{
						FlatImage image = new FlatImage(file.Lumps[i].Name);

						images.Add(image);
					}
				}
			}

			int lumpindex = file.FindLumpIndex("TEXTURES");
			while(lumpindex > -1) 
			{
				string fullpath = Path.Combine(this.location.location, "TEXTURES#" + lumpindex);
				if(cachedparsers.ContainsKey(fullpath))
				{
					foreach(TextureStructure t in cachedparsers[fullpath].Flats)
						images.Add(t.MakeImage());
				}
				else
				{
                    Stream filedata = file.Lumps[lumpindex].GetSafeStream();
					cachedparsers.Add(fullpath, LoadTEXTURESFlats(new TextResourceData(this, filedata, "TEXTURES", lumpindex, true), ref images));
					filedata.Dispose();
				}

				lumpindex = file.FindLumpIndex("TEXTURES", lumpindex + 1);
			}

			foreach(ImageData img in images) textureset.AddFlat(img);

			return images;
		}

		public static TexturesParser LoadTEXTURESFlats(TextResourceData data, ref List<ImageData> images)
		{
			TexturesParser parser = new TexturesParser();
			parser.Parse(data, false);
			if(parser.HasError) parser.LogError();

			foreach(TextureStructure t in parser.Flats)
			{
				images.Add(t.MakeImage());
			}

			if(!General.Map.Data.ScriptResources.ContainsKey(parser.ScriptType))
				General.Map.Data.ScriptResources[parser.ScriptType] = new HashSet<ScriptResource>();

			foreach(KeyValuePair<string, ScriptResource> group in parser.ScriptResources)
				General.Map.Data.ScriptResources[parser.ScriptType].Add(group.Value);

			return parser;
		}
		
		public override Stream GetFlatData(string pname, bool longname, ref string flatlocation)
		{
			if(issuspended) throw new Exception("Data reader is suspended");
			if(longname) return null;

			foreach(LumpRange range in flatranges)
			{
				Lump lump = file.FindLump(pname, range.start, range.end);
				if(lump != null)
				{
					flatlocation = location.GetDisplayName();
                    return lump.GetSafeStream();
				}
			}
			
			return null;
		}
		
		#endregion

		#region ================== Sprites

		public override IEnumerable<ImageData> LoadSprites(Dictionary<string, TexturesParser> cachedparsers)
		{
			if(issuspended) throw new Exception("Data reader is suspended");

			List<ImageData> images = new List<ImageData>();
			
			int lumpindex = file.FindLumpIndex("TEXTURES");
			while(lumpindex > -1)
			{
				string fullpath = Path.Combine(this.location.location, "TEXTURES#" + lumpindex);
				if(cachedparsers.ContainsKey(fullpath))
				{
					foreach(TextureStructure t in cachedparsers[fullpath].Sprites)
						images.Add(t.MakeImage());
				}
				else
				{
                    Stream filedata = file.Lumps[lumpindex].GetSafeStream();
                    cachedparsers.Add(fullpath, LoadTEXTURESSprites(new TextResourceData(this, filedata, "TEXTURES", lumpindex, true), ref images));
					filedata.Dispose();
				}

				lumpindex = file.FindLumpIndex("TEXTURES", lumpindex + 1);
			}
			
			return images;
		}

		public static TexturesParser LoadTEXTURESSprites(TextResourceData data, ref List<ImageData> images)
		{
			TexturesParser parser = new TexturesParser();
			parser.Parse(data, false);
			if(parser.HasError) parser.LogError();
			
			foreach(TextureStructure t in parser.Sprites)
			{
				images.Add(t.MakeImage());
			}

			if(!General.Map.Data.ScriptResources.ContainsKey(parser.ScriptType))
				General.Map.Data.ScriptResources[parser.ScriptType] = new HashSet<ScriptResource>();

			foreach(KeyValuePair<string, ScriptResource> group in parser.ScriptResources)
				General.Map.Data.ScriptResources[parser.ScriptType].Add(group.Value);

			return parser;
		}
		
		public override Stream GetSpriteData(string pname, ref string spritelocation)
		{
			if(issuspended) throw new Exception("Data reader is suspended");

			foreach(LumpRange range in spriteranges)
			{
				Lump lump = file.FindLump(pname, range.start, range.end);
				if(lump != null)
				{
					spritelocation = location.GetDisplayName();
					return lump.GetSafeStream();
				}
			}

			return null;
		}
		
		public override bool GetSpriteExists(string pname)
		{
			if(issuspended) throw new Exception("Data reader is suspended");

			foreach(LumpRange range in spriteranges)
			{
				Lump lump = file.FindLump(pname, range.start, range.end);
				if(lump != null) return true;
			}

			return false;
		}

		public override HashSet<string> GetSpriteNames()
		{
			if(issuspended) throw new Exception("Data reader is suspended");

			HashSet<string> result = new HashSet<string>();
			foreach(LumpRange range in spriteranges)
			{
				for(int i = range.start; i < range.end + 1; i++)
					if(IsValidSpriteName(file.Lumps[i].Name)) result.Add(file.Lumps[i].Name);
			}

			return result;
		}

		internal static bool IsValidSpriteName(string name)
		{
			return (name.Length == 6 && sprite6.IsMatch(name)) || (name.Length == 8 && sprite8.IsMatch(name));
		}

		#endregion

		#region ================== Voxels (mxd)

		public override HashSet<string> GetVoxelNames() 
		{
			if(issuspended) throw new Exception("Data reader is suspended");

			HashSet<string> result = new HashSet<string>();
			foreach(LumpRange range in voxelranges) 
			{
				if(range.start == range.end) continue;

				for(int i = range.start + 1; i < range.end; i++) 
				{
					if(IsValidVoxelName(file.Lumps[i].Name)) result.Add(file.Lumps[i].Name);
				}
			}

			return result;
		}

		public override Stream GetVoxelData(string name, ref string voxellocation) 
		{
			if(issuspended) throw new Exception("Data reader is suspended");

			foreach(LumpRange range in voxelranges) 
			{
				if(range.start == range.end) continue;
				Lump lump = file.FindLump(name, range.start, range.end);
				if(lump != null)
				{
					voxellocation = location.GetDisplayName();

                    return lump.GetSafeStream();
				}
			}

			return null;
		}

		internal static bool IsValidVoxelName(string name)
		{
			return (name.Length > 3 && name.Length < 7) && voxel.IsMatch(name);
		}

		#endregion

		#region ================== Decorate, Gldefs, Mapinfo, etc...

		public override IEnumerable<TextResourceData> GetDehackedData()
		{
			if (issuspended) throw new Exception("Data reader is suspended");

			return GetAllLumpsData("DEHACKED");
		}

		#region ================== IWADINFO

		public override List<IWadInfo> GetIWadInfos()
		{
			IWadInfoParser parser = new IWadInfoParser();

			foreach (TextResourceData trd in GetAllLumpsData("IWADINFO"))
			{
				parser.Parse(trd, false);
				if (parser.HasError) parser.LogError();
			}

			return parser.IWads;
		}

		#endregion

		public override IEnumerable<TextResourceData> GetDecorateData(string pname, bool exactmatch)
		{
			if(issuspended) throw new Exception("Data reader is suspended");
			List<TextResourceData> result = GetAllLumpsData(pname);

			if(result.Count == 0 || string.Compare(pname, "DECORATE", StringComparison.OrdinalIgnoreCase) == 0)
				return result;

			return new List<TextResourceData> {result[result.Count - 1]};
		}

        public override IEnumerable<TextResourceData> GetZScriptData(string pname, bool exactmatch)
        {
            if (issuspended) throw new Exception("Data reader is suspended");
            List<TextResourceData> result = GetAllLumpsData(pname);

            if (result.Count == 0 || string.Compare(pname, "ZSCRIPT", StringComparison.OrdinalIgnoreCase) == 0)
                return result;

            return new List<TextResourceData> { result[result.Count - 1] };
        }

        public override IEnumerable<TextResourceData> GetModeldefData(string pname)
        {
            if (issuspended) throw new Exception("Data reader is suspended");
            List<TextResourceData> result = GetAllLumpsData(pname);

            if (result.Count == 0 || string.Compare(pname, "MODELDEF", StringComparison.OrdinalIgnoreCase) == 0)
                return result;

            return new List<TextResourceData> { result[result.Count - 1] };
        }

        public override IEnumerable<TextResourceData> GetMapinfoData() 
		{
			if(issuspended) throw new Exception("Data reader is suspended");
			
			List<TextResourceData> result = new List<TextResourceData>();
			result.AddRange(GetLastLumpData("ZMAPINFO"));

			if(result.Count == 0) result.AddRange(GetLastLumpData("MAPINFO"));
			return result;
		}

		public override IEnumerable<TextResourceData> GetGldefsData(string basegame) 
		{
			if(issuspended) throw new Exception("Data reader is suspended");

			List<TextResourceData> result = new List<TextResourceData>();

			if(basegame != GameType.UNKNOWN)
			{
				string lumpname = GameType.GldefsLumpsPerGame[basegame];
				result.AddRange(GetAllLumpsData(lumpname));
			}

			result.AddRange(GetAllLumpsData("GLDEFS"));
			return result;
		}

		public override IEnumerable<TextResourceData> GetLuaData()
		{
			if (issuspended) throw new Exception("Data reader is suspended");

			return GetAllPrefixedLumps("LUA_");
		}

		public override IEnumerable<TextResourceData> GetSOCData()
		{
			if (issuspended) throw new Exception("Data reader is suspended");

			List<TextResourceData> soc = new List<TextResourceData>();
			List<TextResourceData> maincfg = new List<TextResourceData>();
			List<TextResourceData> objectcfg = new List<TextResourceData>();
			for(int i = 0; i < file.Lumps.Count - 1; i++)
			{
				string name = file.Lumps[i].Name;
				List<TextResourceData> target = null;
				if(name.StartsWith("SOC_")) target = soc;
				else if(name.StartsWith("MAINCFG")) target = maincfg;
				else if(name.StartsWith("OBJCTCFG")) target = objectcfg;

				if(target != null) target.Add(new TextResourceData(this, file.Lumps[i].GetSafeStream(), name, i, true));
			}

			List<TextResourceData> soclumps = new List<TextResourceData>(soc.Count + maincfg.Count + objectcfg.Count);
			soclumps.AddRange(soc);
			soclumps.AddRange(maincfg);
			soclumps.AddRange(objectcfg);

			return soclumps;
		}

		public override IEnumerable<TextResourceData> GetTextLumpData(ScriptType scripttype, bool singular, bool ignored)
		{
			if(issuspended) throw new Exception("Data reader is suspended");
			string lumpname = Enum.GetName(typeof(ScriptType), scripttype).ToUpperInvariant();
			return (singular ? GetLastLumpData(lumpname) : GetAllLumpsData(lumpname));
		}

		private IEnumerable<TextResourceData> GetFirstLumpData(string name)
		{
			List<TextResourceData> result = new List<TextResourceData>();
			int lumpindex = file.FindLumpIndex(name);
			if(lumpindex != -1)
				result.Add(new TextResourceData(this, file.Lumps[lumpindex].GetSafeStream(), name, lumpindex, true));

			return result;
		}

		private IEnumerable<TextResourceData> GetLastLumpData(string name)
		{
			List<TextResourceData> result = new List<TextResourceData>();
			int lumpindex = file.FindLastLumpIndex(name);
			if(lumpindex != -1)
				result.Add(new TextResourceData(this, file.Lumps[lumpindex].GetSafeStream(), name, lumpindex, true));

			return result;
		}

		private List<TextResourceData> GetAllLumpsData(string name)
		{
			List<TextResourceData> result = new List<TextResourceData>();

			int lumpindex = file.FindLumpIndex(name);
			while(lumpindex > -1)
			{
				result.Add(new TextResourceData(this, file.Lumps[lumpindex].GetSafeStream(), name, lumpindex, true));

				lumpindex = file.FindLumpIndex(name, lumpindex + 1);
			}

			return result;
		}

		private List<TextResourceData> GetAllPrefixedLumps(string prefix)
		{
			List<TextResourceData> result = new List<TextResourceData>();

			for (int i = 0; i < file.Lumps.Count - 1; i++)
			{
				if (file.Lumps[i].Name.StartsWith(prefix))
				{
					result.Add(new TextResourceData(this, file.Lumps[i].GetSafeStream(), file.Lumps[i].Name, i, true));
				}
			}

			return result;
		}

		#endregion

		#region ================== IO (mxd)

		internal override MemoryStream LoadFile(string name) 
		{
			Lump l = file.FindLump(name);

			if(l != null) 
                return (MemoryStream)l.GetSafeStream();

			return null;
		}

		internal override MemoryStream LoadFile(string name, int lumpindex)
		{
			if(lumpindex < 0 || file.Lumps.Count <= lumpindex || file.Lumps[lumpindex].Name != name.ToUpperInvariant())
				return null;

			Lump l = file.Lumps[lumpindex];
            if (l != null)
                return (MemoryStream)l.GetSafeStream();

            return null;
		}

		internal override bool SaveFile(MemoryStream lumpdata, string lumpname)
		{
			if(isreadonly) return false;
			int insertindex = file.Lumps.Count;

			int li = file.FindLumpIndex(lumpname);
			if(li > -1)
			{
				insertindex = li;
				file.RemoveAt(li);
			}

			Lump l = file.Insert(lumpname, insertindex, (int)lumpdata.Length);
			l.Stream.Seek(0, SeekOrigin.Begin);
			lumpdata.WriteTo(l.Stream);

			file.WriteHeaders();

			return true;
		}

		internal override bool SaveFile(MemoryStream lumpdata, string lumpname, int lumpindex)
		{
			if(isreadonly || lumpindex < 0 || file.Lumps.Count <= lumpindex || file.Lumps[lumpindex].Name != lumpname.ToUpperInvariant())
				return false;

            file.RemoveAt(lumpindex);

            Lump l = file.Insert(lumpname, lumpindex, (int)lumpdata.Length);
            l.Stream.Seek(0, SeekOrigin.Begin);
            lumpdata.WriteTo(l.Stream);

            file.WriteHeaders();

			return true;
		}

		internal override bool FileExists(string lumpname) 
		{
			return file.FindLumpIndex(lumpname) != -1;
		}

		internal override bool FileExists(string lumpname, int lumpindex)
		{
			return file.FindLumpIndex(lumpname) == lumpindex;
		}

		#endregion

		#region ================== Compiling (mxd)

		internal override bool CompileLump(string lumpname, ScriptConfiguration scriptconfig, List<CompilerError> errors)
		{
			int index = file.FindLumpIndex(lumpname);
			if(index == -1)
			{
				errors.Add(new CompilerError("Lump \"" + lumpname + "\" does not exist", location.GetDisplayName()));
				return false;
			}

			return CompileLump(lumpname, index, scriptconfig, errors);
		}

		internal override bool CompileLump(string lumpname, int lumpindex, ScriptConfiguration scriptconfig, List<CompilerError> errors)
		{
			if(scriptconfig.Compiler == null) return true;

			string inputfile;
			Compiler compiler;
			string reallumpname = lumpname;

			if(lumpname == MapManager.CONFIG_MAP_HEADER) reallumpname = MapManager.TEMP_MAP_HEADER;
			Lump lump = file.FindLump(reallumpname, lumpindex, lumpindex);
			if(lump == null)
				throw new Exception("Unable to find lump \"" + reallumpname + "\" to compile in \"" + location.GetDisplayName() + "\".");

			string sourcefile = (General.Map.FilePathName.Length > 0 ? General.Map.FilePathName : file.Filename);

			try
			{
				compiler = scriptconfig.Compiler.Create();
			}
			catch(Exception e)
			{
				errors.Add(new CompilerError("Unable to initialize compiler. " + e.GetType().Name + ": " + e.Message));
				return false;
			}

			if(scriptconfig.ScriptType == ScriptType.ACS)
			{
				AccCompiler acccompiler = compiler as AccCompiler;
				if(acccompiler == null)
				{
					errors.Add(new CompilerError("Unexpected ACS compiler: " + compiler));
					return false;
				}
				
				if(lumpname == "SCRIPTS" && this == General.Map.TemporaryMapFile)
				{
					acccompiler.SourceIsMapScriptsLump = true;
				}
				else
				{
					errors.Add(new CompilerError("Compilation of ACS libraries is not supported yet..."));
					return false;
				}
			}

			try
			{
				inputfile = General.MakeTempFilename(compiler.Location, "tmp");
				lump.Stream.Seek(0, SeekOrigin.Begin);
				BinaryReader reader = new BinaryReader(lump.Stream);
				File.WriteAllBytes(inputfile, reader.ReadBytes((int)lump.Stream.Length));
			}
			catch(Exception e)
			{
				compiler.Dispose();
				errors.Add(new CompilerError("Unable to write script to working file. " + e.GetType().Name + ": " + e.Message));
				return false;
			}

			string outputfile = General.MakeTempFilename(compiler.Location, "tmp");

			compiler.Parameters = scriptconfig.Parameters;
			compiler.InputFile = Path.GetFileName(inputfile);
			compiler.OutputFile = Path.GetFileName(outputfile);
			compiler.SourceFile = sourcefile;
			compiler.WorkingDirectory = Path.GetDirectoryName(inputfile);

			if(compiler.Run())
			{
				foreach(CompilerError e in compiler.Errors)
				{
					CompilerError newerror = e;

					if(string.Compare(e.filename, inputfile, true) == 0) newerror.filename = "?" + reallumpname;

					errors.Add(newerror);
				}

				if(compiler.Errors.Length == 0)
				{
					if(File.Exists(outputfile))
					{
						if(!string.IsNullOrEmpty(scriptconfig.ResultLump))
						{
							byte[] filedata;

							try
							{
								filedata = File.ReadAllBytes(outputfile);
							}
							catch(Exception e)
							{
								compiler.Dispose();
								errors.Add(new CompilerError("Unable to read compiler output file. " + e.GetType().Name + ": " + e.Message));
								return false;
							}

							SaveFile(new MemoryStream(filedata), scriptconfig.ResultLump);
						}
					}
				}

				compiler.Dispose();

				return true;
			}

			compiler.Dispose();
			return false;
		}

		#endregion
	}
}
