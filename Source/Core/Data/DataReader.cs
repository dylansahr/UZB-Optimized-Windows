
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
using CodeImp.DoomBuilder.Compilers;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.ZDoom;

#endregion

namespace CodeImp.DoomBuilder.Data
{
	public class TextResourceData
	{
		private Stream stream;
		private DataReader source;
		private DataLocation sourcelocation;
		private string filename;
		private int lumpindex;
		private bool trackable;

		internal Stream Stream { get { return stream; } }
		internal DataReader Source { get { return source; } }
		internal DataLocation SourceLocation { get { return sourcelocation; } }
		internal string Filename { get { return filename; } }
		internal int LumpIndex { get { return lumpindex; } }
		internal bool Trackable { get { return trackable; } }


		internal TextResourceData(DataReader source, Stream stream, string filename, bool trackable)
		{
			this.source = source;
			this.sourcelocation = source.Location;
			this.stream = stream;
			this.filename = filename;
			this.trackable = trackable;

			WADReader reader = source as WADReader;
			if(reader != null)
				this.lumpindex = reader.WadFile.FindLumpIndex(filename);
			else
				this.lumpindex = -1;
		}

		internal TextResourceData(DataReader source, Stream stream, string filename, int lumpindex, bool trackable)
		{
			this.source = source;
			this.sourcelocation = source.Location;
			this.stream = stream;
			this.filename = filename;
			this.lumpindex = lumpindex;
			this.trackable = trackable;
		}

		internal TextResourceData(Stream stream, DataLocation location, string filename)
		{
			this.source = null;
			this.sourcelocation = location;
			this.stream = stream;
			this.filename = filename;
			this.lumpindex = -1;
			this.trackable = false;
		}
	}
	
	internal abstract class DataReader : IDisposable
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		protected DataLocation location;
		protected bool issuspended;
		protected bool isdisposed;
		protected bool isreadonly;
        protected bool wasreadonly;
		protected ResourceTextureSet textureset;

		#endregion

		#region ================== Properties

		public DataLocation Location { get { return location; } }
		public bool IsDisposed { get { return isdisposed; } }
		public bool IsSuspended { get { return issuspended; } }
		public bool IsReadOnly { get { return (issuspended?wasreadonly:isreadonly); } }
		public ResourceTextureSet TextureSet { get { return textureset; } }

		#endregion

		#region ================== Constructor / Disposer

		protected DataReader(DataLocation dl, bool asreadonly)
		{
			location = dl;
			isreadonly = asreadonly;
			textureset = new ResourceTextureSet(GetTitle(), dl);
		}

		public virtual void Dispose()
		{
			if(!isdisposed)
			{
				textureset = null;
				isdisposed = true;
			}
		}

		#endregion

		#region ================== Management

		public abstract string GetTitle();

		public virtual void Suspend()
		{
            if (issuspended) throw new Exception("Tried to suspend already suspended resource!");
			issuspended = true;
            wasreadonly = isreadonly;
            isreadonly = true;
		}

		public virtual void Resume()
		{
            if (!issuspended) throw new Exception("Tried to resume already resumed resource!");
            issuspended = false;
            isreadonly = wasreadonly;
		}

		#endregion

		#region ================== Palette

		public virtual Playpal LoadPalette() { return null; }

		public virtual ColorMap LoadMainColorMap(Playpal palette) { return null; }
		
		#endregion

		#region ================== Colormaps

		public virtual ICollection<ImageData> LoadColormaps() { return null; }

		public virtual Stream GetColormapData(string pname) { return null; }

		#endregion

		#region ================== Textures

		public abstract PatchNames LoadPatchNames();

		public abstract Stream GetPatchData(string pname, bool longname, ref string patchlocation);

		public abstract Stream GetTextureData(string pname, bool longname, ref string texturelocation);

		public abstract IEnumerable<ImageData> LoadTextures(PatchNames pnames, Dictionary<string, TexturesParser> cachedparsers);

		public abstract Stream GetHiResTextureData(string pname, ref string hireslocation);

		public abstract IEnumerable<HiResImage> LoadHiResTextures();
		
		#endregion

		#region ================== Flats
		
		public abstract IEnumerable<ImageData> LoadFlats(Dictionary<string, TexturesParser> cachedparsers);

		public abstract Stream GetFlatData(string pname, bool longname, ref string flatlocation);
		
		#endregion
		
		#region ================== Sprites

		public abstract IEnumerable<ImageData> LoadSprites(Dictionary<string, TexturesParser> cachedparsers);
		
		public abstract Stream GetSpriteData(string pname, ref string spritelocation);

		public abstract bool GetSpriteExists(string pname);

		public abstract HashSet<string> GetSpriteNames();

		#endregion

		#region ================== Decorate, Modeldef, Mapinfo, Gldefs, etc...

		public abstract IEnumerable<TextResourceData> GetDehackedData();

		public abstract IEnumerable<TextResourceData> GetDecorateData(string pname, bool exactmatch);

        public abstract IEnumerable<TextResourceData> GetZScriptData(string pname, bool exactmatch);

        public abstract IEnumerable<TextResourceData> GetModeldefData(string pname);

        public abstract IEnumerable<TextResourceData> GetMapinfoData();

		public abstract IEnumerable<TextResourceData> GetGldefsData(string basegame);

		public abstract IEnumerable<TextResourceData> GetTextLumpData(ScriptType scripttype, bool singular, bool partialtitlematch);

		public abstract HashSet<string> GetVoxelNames();

		public abstract Stream GetVoxelData(string name, ref string voxellocation);

		public abstract List<IWadInfo> GetIWadInfos();

		public abstract IEnumerable<TextResourceData> GetLuaData();

		public abstract IEnumerable<TextResourceData> GetSOCData();

		#endregion

		#region ================== Load/Save (mxd)

		internal abstract MemoryStream LoadFile(string name);
		internal abstract MemoryStream LoadFile(string name, int lumpindex);
		internal abstract bool SaveFile(MemoryStream stream, string name);
		internal abstract bool SaveFile(MemoryStream stream, string name, int lumpindex);
		internal abstract bool FileExists(string filename);
		internal abstract bool FileExists(string filename, int lumpindex);

		#endregion

		#region ================== Compiling (mxd)

		internal abstract bool CompileLump(string lumpname, ScriptConfiguration scriptconfig, List<CompilerError> errors);
		internal abstract bool CompileLump(string lumpname, int lumpindex, ScriptConfiguration scriptconfig, List<CompilerError> errors);

		#endregion
	}
}
