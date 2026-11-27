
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
using System.Text;
using System.IO;
using CodeImp.DoomBuilder.Data;

#endregion

namespace CodeImp.DoomBuilder.IO
{
	public class Lump : IDisposable
	{
		#region ================== Methods

		internal const string MAP_LUMP_NAME_CHARS = "ABCDEFGHIJKLMNOPQRSTUVWXYZ1234567890_";

		#endregion

		#region ================== Variables

		private WAD owner;
		
		private readonly ClippedStream stream;
		
		private string name;
		private long longname;
		private byte[] fixedname;
		private readonly int offset;
		private readonly int length;

		private bool isdisposed;

		#endregion

		#region ================== Properties

		internal WAD Owner { get { return owner; } }
		internal string Name { get { return name; } }
		internal long LongName { get { return longname; } }
		internal byte[] FixedName { get { return fixedname; } }
		internal int Offset { get { return offset; } }
		internal int Length { get { return length; } }
		internal ClippedStream Stream { get { return stream; } }
		internal bool IsDisposed { get { return isdisposed; } }


		#endregion

		#region ================== Constructor / Disposer

		internal Lump(Stream data, WAD owner, byte[] fixedname, int offset, int length)
		{
			this.stream = new ClippedStream(data, offset, length);
			this.owner = owner;
			this.fixedname = fixedname;
			this.offset = offset;
			this.length = length;

			this.name = MakeNormalName(fixedname, WAD.ENCODING).ToUpperInvariant();
			this.fixedname = MakeFixedName(name, WAD.ENCODING);
			this.longname = MakeLongName(name, false);
			
			GC.SuppressFinalize(this);
		}

		public void Dispose()
		{
			if(!isdisposed)
			{
				stream.Dispose();
				owner = null;

				isdisposed = true;
			}
		}

		#endregion

		#region ================== Methods


		public static long MakeLongName(string name)
		{
			return MakeLongName(name, General.Map != null && General.Map.Config != null &&  General.Map.Config.UseLongTextureNames);
		}

		public static long MakeLongName(string name, bool uselongnames)
		{
			name = name.ToUpper();
			if (!uselongnames && name.Length > DataManager.CLASIC_IMAGE_NAME_LENGTH)
			{
				name = name.Substring(0, DataManager.CLASIC_IMAGE_NAME_LENGTH);
			}
			return MurmurHash2.Hash(name);
		}
		
		public static string MakeNormalName(byte[] fixedname, Encoding encoding)
		{
			int length = 0;
			
			while((length < fixedname.Length) && (fixedname[length] != 0)) length++;
			
			return encoding.GetString(fixedname, 0, length).Trim().ToUpper();
		}

		public static byte[] MakeFixedName(string name, Encoding encoding)
		{
			string uppername = name.Trim().ToUpper();
			int bytes = encoding.GetByteCount(uppername);
			if(bytes < 8) bytes = 8;
			
			byte[] fixedname = new byte[bytes];

			encoding.GetBytes(uppername, 0, uppername.Length, fixedname, 0);

			return fixedname;
		}

		internal void CopyTo(Lump lump)
		{
			stream.Seek(0, SeekOrigin.Begin);
			if(length == 0) return;

			long destinationStart = lump.Offset + lump.Stream.Position;
			if(owner == lump.owner && destinationStart < (long)offset + length
				&& destinationStart + length > offset)
			{
				byte[] contents = new BinaryReader(stream).ReadBytes(length);
				lump.Stream.Write(contents, 0, length);
				return;
			}

			byte[] buffer = new byte[Math.Min(length, 64 * 1024)];
			int remaining = length;
			while(remaining > 0)
			{
				int read = stream.Read(buffer, 0, Math.Min(buffer.Length, remaining));
				if(read == 0) throw new EndOfStreamException("The WAD lump ended while copying " + Name + ".");
				lump.Stream.Write(buffer, 0, read);
				remaining -= read;
			}
		}
		
		public override string ToString()
		{
			return name;
		}
		
		internal void Rename(string newname)
		{
			this.fixedname = MakeFixedName(newname, WAD.ENCODING);
			this.name = MakeNormalName(this.fixedname, WAD.ENCODING).ToUpperInvariant();
			this.longname = MakeLongName(newname);

			owner.WriteHeaders();
		}

        public Stream GetSafeStream()
        {
            if (stream == null || stream.BaseStream == null)
                return null;

            byte[] data;
            lock (stream.BaseStream)
            {
                stream.Position = 0;
                data = stream.ReadAllBytes();
            }

            MemoryStream ms = new MemoryStream(data);
            ms.Position = 0;
            return ms;
        }
		
		#endregion
	}
}
