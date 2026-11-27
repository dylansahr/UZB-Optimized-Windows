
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
using System.Security.Cryptography;

#endregion

namespace CodeImp.DoomBuilder.IO
{
	public class WAD : IDisposable
	{
		#region ================== Constants

		private const string TYPE_IWAD = "IWAD";
		private const string TYPE_PWAD = "PWAD";
		
		public static readonly Encoding ENCODING = Encoding.ASCII;

		private static readonly HashSet<string> IWAD_HASHES = new HashSet<string>
		{
			"df0040ccb29cc1622e74ceb3b7793a2304cca2c8",
			"b5f86a559642a2b3bdfb8a75e91c8da97f057fe6",
			"2e89b86859acd9fc1e552f587b710751efcffa8e",
			"2c8212631b37f21ad06d18b5638c733a75e179ff",
			"7742089b4468a736cadb659a7deca3320fe6dcbd",
			"e5ec79505530e151ff0e6f517f3ce1fd65969c46",
			"a89b39d91122882214c3088b8cd6b308713bd7c2",
			"117015379c529573510be08cf59810aa10bb934e",
			"f770111ca9eb6d49aead51fcbd398719b462e64b",
			"08ab2507e1d525c4c06b6df4f6d5862568a6b009",
			"2a8a1ce0f29497a2781b2902c76115fd60d8bbf8",
			"9b07b02ab3c275a6a7570c3f73cc20d63a0e3833",
			"37de4510216eb3ce9a835dd939109443375d10c5",
			"1d1d4f69fe14fa255228d8243470678b1b4efdc5",
			"997bae5e5a190c5bb3b1fb9e7e3e75b2da88cb27",
			"87651324502044f9a6eed403e48853aa16c93e49",

			"a4ce5128d57cb129fdd1441c12b58245be55c8ce",
			"6d559b7ceece4f5ad457415049711992370d520a",
			"70192b8d5aba65c7e633a7c7bcfe7e3e90640c97",
			"78009057420b792eacff482021db6fe13b370dcc",
			"79c283b18e61b9a989cfd3e0f19a42ea98fda551",
			"d510c877031bbd5f3d198581a2c8651e09b9861f",
			"7ec7652fcfce8ddc6e801839291f0e28ef1d5ae7",
			"a59548125f59f6aa1a41c22f615557d3dd2e85a9",
			"f1b6ba94352d53f646b67c01d2da88c5c40e3179",
			"ca8db908a7c9fbac764f34c148f0bcc78d18553e",
			"9b39107b5bcfd1f989bcfe46f68dbc1f49222922",
			"b723882122e90b61a1d92a11dcfcf9cbf95a407e",
			"9574851209c9dfbede56db0dee0660ecd51e6150",
			"55e445badd63d8841ebea887910c26c62c7f525e",
			"1c91d86cd8a2f3817227986503a6672a5e1613f0",
			"b7ba1c68631023ea1aab1d7b9f7f6e9afc508f39",
			"2cda310805397ae44059bbcaed3cd602f4864a82",
			"c745f04a6abc2e6d2a2d52382f45500dd2a260be",
			"2921cf667359fd3a80aba3c0cf62ab39297e7e9e",

			"90361e2a538d2388506657252ae41aceeb1ba360",
			"f131cbe1946d7fddb3caec4aa258c83399c21e60",
			"85c3517434135a5886111b324955f9288c01046c",
			"327f8c41ebd4138354e9fca63cebbbd1b9489749",
			"54e27b5791fbc5677bf7e83c1de3a92ea3ef935b",
			"20fd23ee410c466b263a741bbd53bbef573ab47d",
			"816c7c6b0098f66c299c9253f62bd908456efb63",

			"9fbc66aedef7fe3bae0986cdb9323d2b8db4c9d3",
			"4a65c8b960225505187c36040b41a40b152f8f3e",
			"5066833da047117241cdda05a708b009eb266c91",
			"139e26d801a64b404b8d898defca10227a61867b",
			"503271390606ebded04a2cfaa1a4e249c0313a9d",
			"ca0f0495a6c2813b49620202774c56560d6d7621",
			"9820e2a3035f0cdd87f69a7d57c59a7a267c9409",

			"b5a6cc79cde48d97905b44282e82c4c966a23a87",
			"a54c5d30629976a649119c5ce8babae2ddfb1a60",
			"f489d479371df32f6d280a0cb23b59a35ba2b833",

			"ae797f5fdce845be24a7a24dd5bfc3e762a17bbe",
			"ac129c4331bf26f0f080c4a56aaa40d64969c98a",
			"4b53832f0733c1e29e5f1de2428e5475e891af29",
			"4343fbe5aef905ef6d077a1517a50c919e5cc906",

			"eb0f3e157b35c34d5a598701f775e789ec85b4ae",
			"64c13b951a845ca7f8081f68138a6181557458d1",
		};                                                      
		
		#endregion

		#region ================== Structs (mxd)

		private struct LumpCopyData
		{
			public byte[] Data;
			public byte[] FixedName;
			public int Index;
		}

		#endregion

		#region ================== Variables

		private string filename;
		private FileStream file;
		private BinaryReader reader;
		private BinaryWriter writer;
		
		private int numlumps;
		private int lumpsoffset;
		private bool isiwad;
		private bool isofficialiwad;
		
		private List<Lump> lumps;
		
		private bool isreadonly;
		private bool isdisposed;

		#endregion

		#region ================== Properties

		public string Filename { get { return filename; } }
		public Encoding Encoding { get { return ENCODING; } }
		public bool IsReadOnly { get { return isreadonly; } }
		public bool IsDisposed { get { return isdisposed; } }
		public bool IsIWAD { get { return isiwad; } set { isiwad = value; } }
		public bool IsOfficialIWAD { get { return isofficialiwad; } }
		public List<Lump> Lumps { get { return lumps; } }

		#endregion

		#region ================== Constructor / Disposer

		public WAD(string pathfilename)
		{
			this.isreadonly = false;
			this.Open(pathfilename);
		}

		public WAD(string pathfilename, bool openreadonly)
		{
			this.isreadonly = openreadonly;
			this.Open(pathfilename);
		}

		
		public void Dispose()
		{
			if(!isdisposed)
			{
				if(!isreadonly)
				{
					if(writer != null) writer.Flush();
					if(file != null) file.Flush();
				}
				
				if(lumps != null) foreach(Lump l in lumps) l.Dispose();
				if(writer != null) writer.Close();
				if(reader != null) reader.Close();
				if(file != null) file.Dispose();
				
				isdisposed = true;
				GC.SuppressFinalize(this);
			}
		}

		#endregion

		#region ================== IO

		private void Open(string pathfilename)
		{
			FileAccess access;
			FileShare share;

			filename = pathfilename;

			CheckHash();
			
			if(isreadonly)
			{
				access = FileAccess.Read;
				share = FileShare.ReadWrite;
			}
			else
			{
				access = FileAccess.ReadWrite;
				share = FileShare.Read;
			}
			
			file = File.Open(pathfilename, FileMode.OpenOrCreate, access, share);

			reader = new BinaryReader(file, ENCODING);
			if(!isreadonly) writer = new BinaryWriter(file, ENCODING);

			if(file.Length < 4)
			{
				CreateHeaders();
			}
			else
			{
				ReadHeaders();
			}
		}

		private void CreateHeaders()
		{
			isiwad = false;
			isofficialiwad = false;
			lumpsoffset = 12;

			lumps = new List<Lump>(numlumps);
			
			if(!isreadonly) WriteHeaders();
		}
		
		private void ReadHeaders()
		{
			if(!isreadonly) writer.Flush();

			file.Seek(0, SeekOrigin.Begin);

			isiwad = (ENCODING.GetString(reader.ReadBytes(4)) == TYPE_IWAD);
			
			numlumps = reader.ReadInt32();
			if(numlumps < 0) throw new IOException("Invalid number of lumps in wad file.");

			lumpsoffset = reader.ReadInt32();
			if(lumpsoffset < 0) throw new IOException("Invalid lumps offset in wad file.");

			file.Seek(lumpsoffset, SeekOrigin.Begin);
			
			if(lumps != null) foreach(Lump l in lumps) l.Dispose();
			lumps = new List<Lump>(numlumps);

			for(int i = 0; i < numlumps; i++)
			{
				int offset = reader.ReadInt32();
				int length = reader.ReadInt32();
				byte[] fixedname = reader.ReadBytes(8);

				lumps.Add(new Lump(file, this, fixedname, offset, length));
			}
		}

		public void WriteHeaders()
		{
            if (isreadonly) return;

            file.Seek(0, SeekOrigin.Begin);

			writer.Write(ENCODING.GetBytes(isiwad ? TYPE_IWAD : TYPE_PWAD));

			writer.Write(numlumps);

			writer.Write(lumpsoffset);

			file.Seek(lumpsoffset, SeekOrigin.Begin);

			for(int i = 0; i < lumps.Count; i++)
			{
				writer.Write(lumps[i].Offset);
				writer.Write(lumps[i].Length);
				writer.Write(lumps[i].FixedName);
			}
		}

		private void CheckHash()
		{
			FileStream fs = File.Open(filename, FileMode.OpenOrCreate, FileAccess.Read, FileShare.ReadWrite);
			
			if(fs.Length > 4)
			{
				BinaryReader r = new BinaryReader(fs, ENCODING);

				if(ENCODING.GetString(r.ReadBytes(4)) == TYPE_IWAD)
				{
					r.BaseStream.Position = 0;
					isofficialiwad = IWAD_HASHES.Contains(Hasher<SHA1>.Get(r.BaseStream));
					if (!isreadonly && isofficialiwad) isreadonly = true;
				}

				r.Close();
			}
			else
			{
				fs.Dispose();
			}
		}

		internal void Compress()
		{
			if(isreadonly || HasPackedLumps()) return;
			
			int totaldatalength = 0;
			List<LumpCopyData> copydata = new List<LumpCopyData>(lumps.Count);
			for(int i = 0; i < lumps.Count; i++)
			{
				LumpCopyData lcd = new LumpCopyData();
				Lump l = lumps[i];

				lcd.FixedName = l.FixedName;
				lcd.Index = i;
				lcd.Data = l.Stream.ReadAllBytes();

				copydata.Add(lcd);

				totaldatalength += l.Length;

				l.Dispose();
			}

			file.SetLength(12L + totaldatalength + lumps.Count * 16L);

			lumpsoffset = 12;

			lumps = new List<Lump>(copydata.Count);
			numlumps = copydata.Count;

			foreach(LumpCopyData lcd in copydata)
			{
				Lump l = new Lump(file, this, lcd.FixedName, lumpsoffset, lcd.Data.Length);
				l.Stream.Write(lcd.Data, 0, lcd.Data.Length);
				l.Stream.Seek(0, SeekOrigin.Begin);
				lumps.Insert(lcd.Index, l);

				lumpsoffset += lcd.Data.Length;
			}

			WriteHeaders();
		}

		private bool HasPackedLumps()
		{
			long nextoffset = 12;
			foreach(Lump lump in lumps)
			{
				if(lump.Offset != nextoffset) return false;
				nextoffset += lump.Length;
			}
			return nextoffset == lumpsoffset && file.Length == nextoffset + lumps.Count * 16L;
		}
		
		public void Flush()
		{
			if(!isreadonly)
			{
				if(writer != null) writer.Flush();
				if(file != null) file.Flush();
			}
		}
		
		#endregion
		
		#region ================== Lumps

        public Lump Insert(string name, int position, int datalength, bool writeheaders = true)
		{
            if (isreadonly) return null;

            numlumps++;
			
			file.SetLength(file.Length + datalength + 16);
			
			Lump lump = new Lump(file, this, Lump.MakeFixedName(name, ENCODING), lumpsoffset, datalength);
			lumps.Insert(position, lump);
			
			lumpsoffset += datalength;

			if(writeheaders) WriteHeaders();

			return lump;
		}

		public void RemoveAt(int index, bool writeheaders = true)
		{
            if (isreadonly) return;

            Lump l = lumps[index];
			lumps.RemoveAt(index);
			l.Dispose();
			numlumps--;
			
			if (writeheaders) WriteHeaders();
		}
		
		public void Remove(Lump lump)
		{
            if (isreadonly) return;

            lumps.Remove(lump);
			lump.Dispose();
			numlumps--;
			
			WriteHeaders();
		}
		
		public Lump FindLump(string name)
		{
			int index = FindLumpIndex(name);
			return (index == -1 ? null : lumps[index]);
		}

		public Lump FindLump(string name, int start)
		{
			int index = FindLumpIndex(name, start);
			return (index == -1 ? null : lumps[index]);
		}

		public Lump FindLump(string name, int start, int end)
		{
			int index = FindLumpIndex(name, start, end);
			return (index == -1 ? null : lumps[index]);
		}

		public int FindLumpIndex(string name)
		{
			return FindLumpIndex(name, 0, lumps.Count - 1);
		}

		public int FindLumpIndex(string name, int start)
		{
			return FindLumpIndex(name, start, lumps.Count - 1);
		}
		
		public int FindLumpIndex(string name, int start, int end)
		{
			if(name.Length > 8 || lumps.Count == 0 || start > lumps.Count - 1) return -1;
			
			long longname = Lump.MakeLongName(name);
			
			start = Math.Max(start, 0);
			end = General.Clamp(end, 0, lumps.Count - 1);

			for(int i = start; i < end + 1; i++)
			{
				if(lumps[i].LongName == longname)
				{
					return i;
				}
			}

			return -1;
		}


		public Lump FindLastLump(string name)
		{
			int index = FindLastLumpIndex(name);
			return (index == -1 ? null : lumps[index]);
		}

		public Lump FindLastLump(string name, int start)
		{
			int index = FindLastLumpIndex(name, start);
			return (index == -1 ? null : lumps[index]);
		}

		public Lump FindLastLump(string name, int start, int end)
		{
			int index = FindLastLumpIndex(name, start, end);
			return (index == -1 ? null : lumps[index]);
		}

		public int FindLastLumpIndex(string name)
		{
			return FindLastLumpIndex(name, 0, lumps.Count - 1);
		}

		public int FindLastLumpIndex(string name, int start)
		{
			return FindLastLumpIndex(name, start, lumps.Count - 1);
		}

		public int FindLastLumpIndex(string name, int start, int end)
		{
			if(name.Length > 8 || lumps.Count == 0 || start > lumps.Count - 1) return -1;

			long longname = Lump.MakeLongName(name);

			start = Math.Max(start, 0);
			end = General.Clamp(end, 0, lumps.Count - 1);

			for(int i = end; i > start - 1; i--)
			{
				if(lumps[i].LongName == longname)
				{
					return i;
				}
			}

			return -1;
		}

		#endregion
	}
}
