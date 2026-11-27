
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
using System.IO;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.ZDoom;

#endregion

namespace CodeImp.DoomBuilder.Data
{
	internal abstract class PK3StructuredReader : DataReader
	{
		#region ================== Constants

		protected const string PATCHES_DIR = "patches";
		protected const string TEXTURES_DIR = "textures";
		protected const string FLATS_DIR = "flats";
		protected const string HIRES_DIR = "hires";
		protected const string SPRITES_DIR = "sprites";
		protected const string COLORMAPS_DIR = "colormaps";
		protected const string GRAPHICS_DIR = "graphics";
		protected const string VOXELS_DIR = "voxels";

		#endregion

		#region ================== Variables

		public bool Silent = false;

		protected readonly bool roottextures;
		protected readonly bool rootflats;
		
		protected List<WADReader> wads;
		
		#endregion

		#region ================== Properties

		protected readonly string[] PatchLocations = { PATCHES_DIR, TEXTURES_DIR, FLATS_DIR, SPRITES_DIR, GRAPHICS_DIR };
		internal List<WADReader> Wads { get { return wads; } }

		#endregion

		#region ================== Constructor / Disposer
		
		protected PK3StructuredReader(DataLocation dl, bool asreadonly) : base(dl, asreadonly)
		{
			this.roottextures = dl.option1;
			this.rootflats = dl.option2;
		}
		
		protected virtual void Initialize(GameConfiguration config)
		{
            if (wads != null) foreach (WADReader wr in wads) wr.Dispose();
            string[] wadfiles = GetWadFiles();
			wads = new List<WADReader>(wadfiles.Length);
			foreach(string w in wadfiles)
			{
				string tempfile = CreateTempFile(w);
				DataLocation wdl = new DataLocation(DataLocation.RESOURCE_WAD, tempfile, Path.Combine(location.GetDisplayName(), Path.GetFileName(w)), false, false, true, new List<string>());
				wads.Add(new WADReader(wdl, config, location.type != DataLocation.RESOURCE_DIRECTORY) { ParentResource = this } );
			}
		}
		
		public override void Dispose()
		{
			if(!isdisposed)
			{
				foreach(WADReader wr in wads) wr.Dispose();
				
				base.Dispose();
			}
		}
		
		#endregion
		
		#region ================== Management
		
		public override void Suspend()
		{
			foreach(WADReader wr in wads) wr.Suspend();
			base.Suspend();
		}
		
		public override void Resume()
		{
			foreach(WADReader wr in wads) wr.Resume();
			base.Resume();
		}

        #endregion

        #region ================== Palette

        public override Playpal LoadPalette()
		{
			if(issuspended) throw new Exception("Data reader is suspended");
			
			Playpal palette = null;
			foreach(WADReader wr in wads)
			{
				Playpal wadpalette = wr.LoadPalette();
				if(wadpalette != null) return wadpalette;
			}
			
			string foundfile = FindFirstFile("PLAYPAL", false);
			if((foundfile != null) && FileExists(foundfile))
			{
				MemoryStream stream = LoadFile(foundfile);

				if(stream.Length > 767)
					palette = new Playpal(stream);
				else
					if (!Silent) General.ErrorLogger.Add(ErrorType.Warning, "Warning: invalid palette \"" + foundfile + "\"");
				stream.Dispose();
			}
			
			return palette;
		}
        
        public override ColorMap LoadMainColorMap(Playpal palette)
        {
	        if(issuspended) throw new Exception("Data reader is suspended");
			
	        ColorMap colormap = null;
	        foreach(WADReader wr in wads)
	        {
		        ColorMap wadcolormap = wr.LoadMainColorMap(palette);
		        if(wadcolormap != null) return wadcolormap;
	        }
			
	        string foundfile = FindFirstFile("COLORMAP", false);
	        if((foundfile != null) && FileExists(foundfile))
	        {
		        MemoryStream stream = LoadFile(foundfile);

		        if(stream.Length >= 256)
			        colormap = new ColorMap(stream, palette);
		        else
					if (!Silent) General.ErrorLogger.Add(ErrorType.Warning, "Warning: invalid colormap \"" + foundfile + "\"");
		        stream.Dispose();
	        }
			
	        return colormap;
        }

		#endregion
		
		#region ================== Textures

		public override IEnumerable<ImageData> LoadTextures(PatchNames pnames, Dictionary<string, TexturesParser> cachedparsers)
		{
			if(issuspended) throw new Exception("Data reader is suspended");

			Dictionary<long, ImageData> images = new Dictionary<long, ImageData>();
			IEnumerable<ImageData> collection;
			
			for(int i = wads.Count - 1; i >= 0; i--)
			{
				PatchNames wadpnames = wads[i].LoadPatchNames();
				collection = wads[i].LoadTextures((wadpnames != null && wadpnames.Length > 0) ? wadpnames : pnames, cachedparsers);
				AddImagesToList(images, collection);
			}
			
			if(roottextures)
			{
				collection = LoadDirectoryImages("", ImageDataFormat.DOOMPICTURE, false);
				AddImagesToList(images, collection);
			}
			
			List<ImageData> imgset = new List<ImageData>();
			string texture1file = FindFirstFile("TEXTURE1", false);
			if((texture1file != null) && FileExists(texture1file))
			{
				MemoryStream filedata = LoadFile(texture1file);
				WADReader.LoadTextureSet("TEXTURE1", filedata, ref imgset, pnames, Silent);
				filedata.Dispose();
			}

			string texture2file = FindFirstFile("TEXTURE2", false);
			if((texture2file != null) && FileExists(texture2file))
			{
				MemoryStream filedata = LoadFile(texture2file);
				WADReader.LoadTextureSet("TEXTURE2", filedata, ref imgset, pnames, Silent);
				filedata.Dispose();
			}
			
			AddImagesToList(images, imgset);
			
			imgset.Clear();
			string[] alltexturefiles = GetAllFilesWhichTitleStartsWith("", "TEXTURES", false);
			foreach(string texturesfile in alltexturefiles)
			{
				string fullpath = Path.Combine(this.location.location, texturesfile);
				if(cachedparsers.ContainsKey(fullpath))
				{
					foreach(TextureStructure t in cachedparsers[fullpath].Textures)
						imgset.Add(t.MakeImage());

					foreach (TextureStructure t in cachedparsers[fullpath].WallTextures)
						imgset.Add(t.MakeImage());
				}
				else
				{
					MemoryStream filedata = LoadFile(texturesfile);
					TextResourceData data = new TextResourceData(this, filedata, texturesfile, true);
					cachedparsers.Add(fullpath, WADReader.LoadTEXTURESTextures(data, ref imgset));
					filedata.Dispose();
				}
			}
			
			AddImagesToList(images, imgset);

			collection = LoadDirectoryImages(TEXTURES_DIR, ImageDataFormat.DOOMPICTURE, true);
			AddImagesToList(images, collection);
			
			foreach(ImageData img in images.Values) textureset.AddTexture(img);
			
			return new List<ImageData>(images.Values);
		}

		public override IEnumerable<HiResImage> LoadHiResTextures()
		{
			string[] files = GetAllFiles(HIRES_DIR, true);
			List<HiResImage> result = new List<HiResImage>(files.Length);
			foreach(string f in files)
			{
				if(string.IsNullOrEmpty(Path.GetFileNameWithoutExtension(f)))
				{
					if (!Silent) General.ErrorLogger.Add(ErrorType.Error, "Can't load an unnamed HiRes texture from \"" + Path.Combine(this.location.GetDisplayName(), HIRES_DIR) + "\". Please consider giving names to your resources.");
				}
				else
				{
					result.Add(new HiResImage(f));
				}
			}

			return result;
		}

		public override PatchNames LoadPatchNames()
		{
			PatchNames pnames;
			
			if(issuspended) throw new Exception("Data reader is suspended");
			
			for(int i = wads.Count - 1; i >= 0; i--)
			{
				pnames = wads[i].LoadPatchNames();
				if(pnames != null) return pnames;
			}
			
			string pnamesfile = FindFirstFile("PNAMES", false);
			if((pnamesfile != null) && FileExists(pnamesfile))
			{
				MemoryStream pnamesdata = LoadFile(pnamesfile);
				pnames = new PatchNames(pnamesdata);
				pnamesdata.Dispose();
				return pnames;
			}
			
			return null;
		}
		
		#endregion

		#region ================== Flats
		
		public override IEnumerable<ImageData> LoadFlats(Dictionary<string, TexturesParser> cachedparsers)
		{
			Dictionary<long, ImageData> images = new Dictionary<long, ImageData>();
			IEnumerable<ImageData> collection;
			List<ImageData> imgset = new List<ImageData>();
			
			if(issuspended) throw new Exception("Data reader is suspended");
			
			for(int i = wads.Count - 1; i >= 0; i--)
			{
				collection = wads[i].LoadFlats(cachedparsers);
				AddImagesToList(images, collection);
			}
			
			if(rootflats)
			{
				collection = LoadDirectoryImages("", ImageDataFormat.DOOMFLAT, false);
				AddImagesToList(images, collection);
			}

			collection = LoadDirectoryImages(FLATS_DIR, ImageDataFormat.DOOMFLAT, true);
			AddImagesToList(images, collection);

			string[] alltexturefiles = GetAllFilesWhichTitleStartsWith("", "TEXTURES", false);
			foreach(string texturesfile in alltexturefiles)
			{
				string fullpath = Path.Combine(this.location.location, texturesfile);
				if(cachedparsers.ContainsKey(fullpath))
				{
					foreach(TextureStructure t in cachedparsers[fullpath].Flats)
						imgset.Add(t.MakeImage());
				}
				else
				{
					MemoryStream filedata = LoadFile(texturesfile);
					TextResourceData data = new TextResourceData(this, filedata, texturesfile, true);
					cachedparsers.Add(fullpath, WADReader.LoadTEXTURESFlats(data, ref imgset));
					filedata.Dispose();
				}
			}

			AddImagesToList(images, imgset);

			foreach(ImageData img in images.Values) 
				textureset.AddFlat(img);
			
			return new List<ImageData>(images.Values);
		}

		public override Stream GetFlatData(string pname, bool longname, ref string flatlocation) 
		{
			if(issuspended) throw new Exception("Data reader is suspended");

			if(!longname)
			{
				for(int i = wads.Count - 1; i > -1; i--)
				{
					Stream data = wads[i].GetFlatData(pname, false, ref flatlocation);
					if(data != null) return data;
				}
			}

			return null;
		}
		
		#endregion

		#region ================== Sprites

		public override IEnumerable<ImageData> LoadSprites(Dictionary<string, TexturesParser> cachedparsers)
		{
			if(issuspended) throw new Exception("Data reader is suspended");

			Dictionary<long, ImageData> images = new Dictionary<long, ImageData>();
			List<ImageData> imgset = new List<ImageData>();
			
			for(int i = wads.Count - 1; i >= 0; i--)
			{
				IEnumerable<ImageData> collection = wads[i].LoadSprites(cachedparsers);
				AddImagesToList(images, collection);
			}
			
			imgset.Clear();
			string[] alltexturefiles = GetAllFilesWhichTitleStartsWith("", "TEXTURES", false);
			foreach(string texturesfile in alltexturefiles)
			{
				string fullpath = Path.Combine(this.location.location, texturesfile);
				if(cachedparsers.ContainsKey(fullpath))
				{
					foreach(TextureStructure t in cachedparsers[fullpath].Sprites)
						imgset.Add(t.MakeImage());
				}
				else
				{
					MemoryStream filedata = LoadFile(texturesfile);
					TextResourceData data = new TextResourceData(this, filedata, texturesfile, true);
					cachedparsers.Add(fullpath, WADReader.LoadTEXTURESSprites(data, ref imgset));
					filedata.Dispose();
				}
			}
			
			AddImagesToList(images, imgset);
			
			return new List<ImageData>(images.Values);
		}

		public override HashSet<string> GetSpriteNames()
		{
			if(issuspended) throw new Exception("Data reader is suspended");

			HashSet<string> result = new HashSet<string>();

			for(int i = wads.Count - 1; i >= 0; i--)
			{
				result.UnionWith(wads[i].GetSpriteNames());
			}

			string[] files = GetAllFiles(SPRITES_DIR, true);
			foreach(string file in files)
			{
				string spritename = Path.GetFileNameWithoutExtension(file).ToUpperInvariant();
				if(WADReader.IsValidSpriteName(spritename)) result.Add(spritename); 
			}

			return result;
		}

		#endregion

		#region ================== Colormaps

		public override ICollection<ImageData> LoadColormaps()
		{
			if(issuspended) throw new Exception("Data reader is suspended");

			Dictionary<long, ImageData> images = new Dictionary<long, ImageData>();
			ICollection<ImageData> collection;

			for(int i = wads.Count - 1; i >= 0; i--)
			{
				collection = wads[i].LoadColormaps();
				AddImagesToList(images, collection);
			}

			collection = LoadDirectoryImages(COLORMAPS_DIR, ImageDataFormat.DOOMCOLORMAP, true);
			AddImagesToList(images, collection);

			foreach(ImageData img in images.Values) textureset.AddFlat(img);

			return new List<ImageData>(images.Values);
		}

		#endregion

		#region ================== DEHACKED

		public override IEnumerable<TextResourceData> GetDehackedData()
		{
			if (issuspended) throw new Exception("Data reader is suspended");

			List<TextResourceData> result = new List<TextResourceData>();

			List<string> files = new List<string>();

			files.AddRange(GetAllFilesWhichTitleStartsWith("", "DEHACKED", false));

			foreach (string s in files)
				result.Add(new TextResourceData(this, LoadFile(s), s, true));

			foreach (WADReader wr in wads) result.AddRange(wr.GetDehackedData());

			return result;
		}

		#endregion

		#region ================== IWADINFO

		public override List<IWadInfo> GetIWadInfos()
		{
			IWadInfoParser parser = new IWadInfoParser();

			List<string> files = new List<string>();

			files.AddRange(GetAllFilesWhichTitleStartsWith("", "IWADINFO", false));

			foreach(string s in files)
			{
				parser.Parse(new TextResourceData(this, LoadFile(s), s, true), false);
				if (parser.HasError) parser.LogError();
			}

			return parser.IWads;
		}

		#endregion

		#region ================== DECORATE

		public override IEnumerable<TextResourceData> GetDecorateData(string pname, bool exactmatch)
		{
			if(issuspended) throw new Exception("Data reader is suspended");

			List<TextResourceData> result = new List<TextResourceData>();
			string[] allfilenames;
			
			string filename = Path.GetFileName(pname);
			string pathname = Path.GetDirectoryName(pname);
			
			if(exactmatch)
			{
                allfilenames = GetFileAtPath(filename, pathname, "DECORATE");
			}
			else
				allfilenames = GetAllFilesWithTitle(pathname, filename, false);

			foreach(string foundfile in allfilenames)
				result.Add(new TextResourceData(this, LoadFile(foundfile), foundfile, true));
			
			for(int i = wads.Count - 1; i >= 0; i--)
				result.AddRange(wads[i].GetDecorateData(pname, false));

			return result;
		}

        #endregion

        #region ================== ZSCRIPT

        public override IEnumerable<TextResourceData> GetZScriptData(string pname, bool exactmatch)
        {
            if (issuspended) throw new Exception("Data reader is suspended");

            List<TextResourceData> result = new List<TextResourceData>();
            string[] allfilenames;

            string filename = Path.GetFileName(pname);
            string pathname = Path.GetDirectoryName(pname);

            if (exactmatch)
            {
                allfilenames = GetFileAtPath(filename, pathname, "ZSCRIPT");
            }
            else
                allfilenames = GetAllFilesWithTitle(pathname, filename, false);

            foreach (string foundfile in allfilenames)
                result.Add(new TextResourceData(this, LoadFile(foundfile), foundfile, true));

            for (int i = wads.Count - 1; i >= 0; i--)
                result.AddRange(wads[i].GetZScriptData(pname, false));

            return result;
        }

        #endregion

        #region ================== MODELDEF

        public override IEnumerable<TextResourceData> GetModeldefData(string pname)
        {
            if (issuspended) throw new Exception("Data reader is suspended");

            List<TextResourceData> result = new List<TextResourceData>();
            string[] allfilenames;

            string filename = Path.GetFileName(pname);
            string pathname = Path.GetDirectoryName(pname);

            if (filename.IndexOf('.') > -1)
            {
                allfilenames = GetFileAtPath(filename, pathname, "MODELDEF");
            }
            else
                allfilenames = GetAllFilesWithTitle(pathname, filename, false);

            foreach (string foundfile in allfilenames)
                result.Add(new TextResourceData(this, LoadFile(foundfile), foundfile, true));

            for (int i = wads.Count - 1; i >= 0; i--)
                result.AddRange(wads[i].GetModeldefData(pname));

            return result;
        }

        #endregion

        #region ================== VOXELDEF (mxd)

        public override HashSet<string> GetVoxelNames() 
		{
			if(issuspended) throw new Exception("Data reader is suspended");

			HashSet<string> result = new HashSet<string>();

			for(int i = wads.Count - 1; i >= 0; i--)
			{
				result.UnionWith(wads[i].GetVoxelNames());
			}

			string[] files = GetAllFiles("voxels", false);
			foreach(string t in files)
			{
				string s = Path.GetFileNameWithoutExtension(t).ToUpperInvariant();
				if(WADReader.IsValidVoxelName(s)) result.Add(s);
			}

			return result;
		}

		#endregion

		#region ================== (Z)MAPINFO (mxd)

		public override IEnumerable<TextResourceData> GetMapinfoData() 
		{
			if(issuspended) throw new Exception("Data reader is suspended");

			List<TextResourceData> result = new List<TextResourceData>();

			string[] files = GetAllFilesWithTitle("", "ZMAPINFO", false);
			if(files.Length == 0) files = GetAllFilesWithTitle("", "MAPINFO", false);

			foreach(string s in files)
				result.Add(new TextResourceData(this, LoadFile(s), s, true));

			foreach(WADReader wr in wads) result.AddRange(wr.GetMapinfoData());

			return result;
		}

		#endregion

		#region ================== GLDEFS (mxd)

		public override IEnumerable<TextResourceData> GetGldefsData(string basegame) 
		{
			if(issuspended) throw new Exception("Data reader is suspended");

			List<TextResourceData> result = new List<TextResourceData>();

			List<string> files = new List<string>();

			if(basegame != GameType.UNKNOWN)
			{
				string lumpname = GameType.GldefsLumpsPerGame[basegame];
				files.AddRange(GetAllFilesWhichTitleStartsWith("", lumpname, false));
			}

			files.AddRange(GetAllFilesWhichTitleStartsWith("", "GLDEFS", false));

			foreach(string s in files)
				result.Add(new TextResourceData(this, LoadFile(s), s, true));

			foreach(WADReader wr in wads) result.AddRange(wr.GetGldefsData(basegame));

			return result;
		}

		#endregion

		#region ================== Lua/SOC

		public override IEnumerable<TextResourceData> GetLuaData()
		{
			if (issuspended) throw new Exception("Data reader is suspended");

			List<TextResourceData> result = new List<TextResourceData>();

			List<string> files = new List<string>();

			files.AddRange(GetAllFiles("lua", true));

			foreach (string s in files)
				result.Add(new TextResourceData(this, LoadFile(s), s, true));

			foreach (WADReader wr in wads) result.AddRange(wr.GetLuaData());

			return result;
		}
		public override IEnumerable<TextResourceData> GetSOCData()
		{
			if (issuspended) throw new Exception("Data reader is suspended");

			List<TextResourceData> result = new List<TextResourceData>();

			List<string> files = new List<string>();

			files.AddRange(GetAllFiles("soc", true));

			foreach (string s in files)
				result.Add(new TextResourceData(this, LoadFile(s), s, true));

			foreach (WADReader wr in wads) result.AddRange(wr.GetSOCData());

			return result;
		}

		#endregion


		#region ================== Generic text lumps loading (mxd)

		public override IEnumerable<TextResourceData> GetTextLumpData(ScriptType scripttype, bool singular, bool partialtitlematch)
		{
			if(issuspended) throw new Exception("Data reader is suspended");

			List<TextResourceData> result = new List<TextResourceData>();
			List<string> files = new List<string>();
			string lumpname = Enum.GetName(typeof(ScriptType), scripttype).ToUpperInvariant();

			if(singular)
			{
				string file = FindFirstFile(lumpname, false);
				if(!string.IsNullOrEmpty(file)) files.Add(file);
			}
			else
			{
				files = new List<string>(partialtitlematch ? 
					GetAllFilesWhichTitleStartsWith("", lumpname, false) : 
					GetAllFilesWithTitle("", lumpname, false));
			}

			foreach(string s in files)
				result.Add(new TextResourceData(this, LoadFile(s), s, true));

			foreach(WADReader wr in wads)
				result.AddRange(wr.GetTextLumpData(scripttype, singular, partialtitlematch));

			return result;
		}

		#endregion

		#region ================== Methods

		private ICollection<ImageData> LoadDirectoryImages(string path, int imagetype, bool includesubdirs)
		{
			List<ImageData> images = new List<ImageData>();
			
			string[] files = GetAllFiles(path, includesubdirs);
			foreach(string f in files)
			{
				if(string.IsNullOrEmpty(Path.GetFileNameWithoutExtension(f))) 
				{
					if (!Silent) General.ErrorLogger.Add(ErrorType.Error, "Can't load an unnamed texture from \"" + path + "\". Please consider giving names to your resources.");
				} 
				else 
				{
					images.Add(CreateImage(f, imagetype));
				}
			}
			
			return images;
		}

		/// <summary>
		/// Gets a correctly cased file from a path/file. This is required for case sensitive file systems.
		/// </summary>
		/// <param name="filename">File name without path</param>
		/// <param name="pathname">Path to the file</param>
		/// <param name="type">Type of file (i.e. everything before the first dot)</param>
		/// <returns>Array with one element on success, array with no elements on failure</returns>
		protected string[] GetFileAtPath(string filename, string pathname, string type)
		{
			string fullname = Path.Combine(pathname, filename);

			if (FileExists(fullname))
			{
				return new string[1] { fullname };
			}
			else
			{
				if (!Silent) General.ErrorLogger.Add(ErrorType.Warning, "Unable to load " + type + " file \"" + fullname + "\"");
				return new string[0];
			}
		}

		private static void AddImagesToList(Dictionary<long, ImageData> targetlist, IEnumerable<ImageData> sourcelist)
		{
			foreach(ImageData src in sourcelist)
			{
				if(!targetlist.ContainsKey(src.LongName))
					targetlist.Add(src.LongName, src);
			}
		}
		
		protected abstract ImageData CreateImage(string filename, int imagetype);

		protected abstract string[] GetAllFiles(string path, bool subfolders);

		protected abstract string[] GetAllFilesWithTitle(string path, string title, bool subfolders);

		protected abstract string[] GetAllFilesWhichTitleStartsWith(string path, string title, bool subfolders);

		internal abstract string[] GetFilesWithExt(string path, string extension, bool subfolders);

		protected abstract string[] GetWadFiles();

		internal abstract string FindFirstFile(string beginswith, bool subfolders);

		protected abstract string FindFirstFile(string path, string beginswith, bool subfolders);

		protected abstract string FindFirstFileWithExt(string path, string beginswith, bool subfolders);
	
		protected abstract string CreateTempFile(string filename);

		protected virtual string MakeRelativePath(string anypath)
		{
			if(Path.IsPathRooted(anypath))
			{
				string lowpath = anypath.ToLowerInvariant();
				string lowlocation = location.location.ToLowerInvariant();
				if((lowpath.Length > (lowlocation.Length + 1)) && lowpath.StartsWith(lowlocation))
					return anypath.Substring(lowlocation.Length + 1);
				else
					return anypath;
			}
			else
			{
				return anypath;
			}
		}

		/// <summary>
		/// Returns the correctly cased file from a path/file. This is required for case sensitive file systems. For PK3s the input will already have the correct case.
		/// </summary>
		/// <param name="filepathname">File name get the the correctly cased name from</param>
		/// <returns></returns>
		protected virtual string GetCorrectCaseForFile(string filepathname)
		{
			return filepathname;
		}

		internal override MemoryStream LoadFile(string name, int unused)
		{
			return LoadFile(name);
		}
		
		#endregion
	}
}
