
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
using System.IO;
using CodeImp.DoomBuilder.GZBuilder.Data;

#endregion

namespace CodeImp.DoomBuilder.Editing
{
	public class UndoSnapshot : IDisposable
	{
		#region ================== Variables

		private MemoryStream recstream;
		private string filename;
		private string description;
		private readonly int ticketid;
		private volatile bool storeondisk;
		private volatile bool isondisk;
		private bool isdisposed;
		
		#endregion

		#region ================== Properties

		public string Description { get { return description; } set { description = value; } }
		public int TicketID { get { return ticketid; } }
		internal bool StoreOnDisk { get { return storeondisk; } set { storeondisk = value; } }
		public bool IsOnDisk { get { return isondisk; } }
		
		#endregion

		#region ================== Constructor / Disposer

		internal UndoSnapshot(string description, MemoryStream recstream, int ticketid)
		{
			if(recstream == null) General.Fail("Argument cannot be null!");
			this.ticketid = ticketid;
			this.description = description;
			this.recstream = recstream;
			this.filename = null;
		}

		internal UndoSnapshot(UndoSnapshot info, MemoryStream recstream)
		{
			if(recstream == null) General.Fail("Argument cannot be null!");
			this.ticketid = info.ticketid;
			this.description = info.description;
			this.recstream = recstream;
			this.filename = null;
		}

		public void Dispose()
		{
			lock(this)
			{
				isdisposed = true;
				if(recstream != null) recstream.Dispose();
				recstream = null;
				if(isondisk) File.Delete(filename);
				isondisk = false;
			}
		}

		#endregion
		
		#region ================== Methods

		internal MemoryStream GetStream()
		{
			lock(this)
			{
				if(isondisk) RestoreFromFile();
				
				return recstream;
			}
		}
		
		internal void WriteToFile()
		{
			lock(this)
			{
				if(isdisposed) return;
				if(isondisk) return;
				isondisk = true;
				
				recstream.Seek(0, SeekOrigin.Begin);
				MemoryStream outstream = SharpCompressHelper.CompressStream(recstream);

				filename = General.MakeTempFilename(General.Map.TempPath, "snapshot");

				File.WriteAllBytes(filename, outstream.ToArray());

				recstream.Dispose();
				recstream = null;
				outstream.Dispose();
			}
		}

		internal void RestoreFromFile()
		{
			lock(this)
			{
				if(isdisposed) return;
				if(!isondisk) return;
				isondisk = false;

				MemoryStream instream = new MemoryStream(File.ReadAllBytes(filename));
				
				MemoryStream outstream = SharpCompressHelper.DecompressStream(instream);
				recstream = new MemoryStream(outstream.ToArray());
				
				instream.Dispose();
				File.Delete(filename);
				filename = null;
				outstream.Dispose();
			}
		}
		
		#endregion
	}
}
