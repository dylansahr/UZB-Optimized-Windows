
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

#endregion

namespace CodeImp.DoomBuilder.IO
{
	internal class ClippedStream : Stream
	{
		#region ================== Variables

		private Stream basestream;

		private int offset;
		private int length;
		private long position;

		private bool isdisposed;
		
		#endregion

		#region ================== Properties

        public Stream BaseStream { get { return basestream; } }
		public override long Length { get { return length; } }
		public override long Position { get { return position; } set { this.Seek(value, SeekOrigin.Begin); } }
		public override bool CanRead { get { return basestream.CanRead; } }
		public override bool CanSeek { get { return basestream.CanSeek; } }
		public override bool CanWrite { get { return basestream.CanWrite; }	}
		public bool IsDisposed { get { return isdisposed; } }

		#endregion

		#region ================== Constructor / Disposer

		public ClippedStream(Stream basestream, int offset, int length)
		{
			if(!basestream.CanSeek) throw new ArgumentException("ClippedStream can only be created with a Stream that allows Seeking.");

			this.basestream = basestream;
			this.position = 0;
			this.offset = offset;
			this.length = length;

			GC.SuppressFinalize(this);
		}

		public new void Dispose()
		{
			if(!isdisposed)
			{
				isdisposed = true;
				
				basestream = null;
				
				base.Dispose();
			}
		}

		#endregion

		#region ================== Methods

		public override void Flush()
		{
			basestream.Flush();
		}

		public override int Read(byte[] buffer, int offset, int count)
		{
			if((this.position + count) > (this.length + 1))
			{
				count = this.length - (int)this.position;
			}

			if(count > 0)
			{
				if(basestream.Position != (this.offset + this.position))
					basestream.Seek(this.offset + this.position, SeekOrigin.Begin);

				int read = basestream.Read(buffer, offset, count);
				position += read;
				return read;
			}
			else
			{
				return 0;
			}
		}

		public override void Write(byte[] buffer, int offset, int count)
		{
			if((this.position + count) > (this.length + 1))
				throw new ArgumentException("Attempted to write outside the range of the stream.");

			if(basestream.Position != (this.offset + this.position))
				basestream.Seek(this.offset + this.position, SeekOrigin.Begin);

			position += count;
			basestream.Write(buffer, offset, count);
		}
		
		public override long Seek(long offset, SeekOrigin origin)
		{
			if(origin == SeekOrigin.Begin)
			{
				if((offset > this.length) || (offset < 0))
					throw new ArgumentException("Attempted to seek outside the range of the stream.");
				
				position = basestream.Seek(this.offset + offset, SeekOrigin.Begin) - this.offset;
			}
			else if(origin == SeekOrigin.Current)
			{
				if((this.position + offset > this.length) || (this.position + offset < 0))
					throw new ArgumentException("Attempted to seek outside the range of the stream.");

				position = basestream.Seek(this.offset + this.position + offset, SeekOrigin.Begin) - this.offset;
			}
			else
			{
				if((offset > 0) || (this.length + offset < 0))
					throw new ArgumentException("Attempted to seek outside the range of the stream.");

				position = basestream.Seek(this.offset + this.length + offset, SeekOrigin.Begin) - this.offset;
			}

			return position;
		}

		public override void SetLength(long value)
		{
			throw new NotSupportedException("This operation is not supported.");
		}

		public override IAsyncResult BeginRead(byte[] buffer, int offset, int count, AsyncCallback callback, object state)
		{
			if((this.position + count) > (this.length + 1))
				throw new ArgumentException("Attempted to read outside the range of the stream.");

			if(basestream.Position != (this.offset + this.position))
				basestream.Seek(this.offset + this.position, SeekOrigin.Begin);
			
			position += count;
			return base.BeginRead(buffer, offset, count, callback, state);
		}

		public override IAsyncResult BeginWrite(byte[] buffer, int offset, int count, AsyncCallback callback, object state)
		{
			if((this.position + count) > (this.length + 1))
				throw new ArgumentException("Attempted to write outside the range of the stream.");

			if(basestream.Position != (this.offset + this.position))
				basestream.Seek(this.offset + this.position, SeekOrigin.Begin);
			
			position += count;
			return base.BeginWrite(buffer, offset, count, callback, state);
		}

		public override void Close()
		{
			basestream = null;
			base.Close();
		}
		
		public override int ReadByte()
		{
			if((this.position + 1) > (this.length + 1))
				throw new ArgumentException("Attempted to read outside the range of the stream.");

			if(basestream.Position != (this.offset + this.position))
				basestream.Seek(this.offset + this.position, SeekOrigin.Begin);

			position++;
			return basestream.ReadByte();
		}

		public override void WriteByte(byte value)
		{
			if((this.position + 1) > (this.length + 1))
				throw new ArgumentException("Attempted to write outside the range of the stream.");

			if(basestream.Position != (this.offset + this.position))
				basestream.Seek(this.offset + this.position, SeekOrigin.Begin);

			position++;
			basestream.WriteByte(value);
		}
		
		public byte[] ReadAllBytes()
		{
			byte[] bytes = new byte[length];
			Seek(0, SeekOrigin.Begin);
			Read(bytes, 0, length);
			return bytes;
		}
		
		#endregion
	}
}
