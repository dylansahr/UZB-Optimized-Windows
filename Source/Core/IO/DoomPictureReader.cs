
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
using System.Drawing;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Rendering;
using System.Drawing.Imaging;

#endregion

namespace CodeImp.DoomBuilder.IO
{
	internal unsafe class DoomPictureReader : IImageReader
	{
		#region ================== Variables

		private readonly Playpal palette;
		
		#endregion

		#region ================== Constructor / Disposer

		public DoomPictureReader(Playpal palette)
		{
			this.palette = palette;
			
			GC.SuppressFinalize(this);
		}

		#endregion

		#region ================== Methods
		
		public bool Validate(Stream stream)
		{
			BinaryReader reader = new BinaryReader(stream);

			int datalength = (int)stream.Length - (int)stream.Position;

			if(datalength < 4) return false;

			int width = reader.ReadInt16();
			int height = reader.ReadInt16();
			reader.ReadInt16();
			reader.ReadInt16();

			if(width < 1 || height < 1) return false;
			
			for(int x = 0; x < width; x++)
			{
				int columnaddr = reader.ReadInt32();

				if((columnaddr < (8 + width * 4)) || (columnaddr >= datalength)) return false;
			}

			return true;
		}
		
		public Bitmap ReadAsBitmap(Stream stream, out int offsetx, out int offsety)
		{
			int width, height;
			Bitmap bmp;

			PixelColor[] pixeldata = ReadAsPixelData(stream, out width, out height, out offsetx, out offsety);
			if(pixeldata != null)
			{
				try
				{
					bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
					BitmapData bitmapdata = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
					PixelColor* targetdata = (PixelColor*)bitmapdata.Scan0.ToPointer();

					int size = pixeldata.Length - 1;
					for(PixelColor* cp = targetdata + size; cp >= targetdata; cp--)
						*cp = pixeldata[size--];

					bmp.UnlockBits(bitmapdata);
				}
				catch(Exception e)
				{
					General.ErrorLogger.Add(ErrorType.Error, "Unable to make Doom picture data. " + e.GetType().Name + ": " + e.Message);
					return null;
				}
			}
			else
			{
				bmp = null;
			}

			return bmp;
		}
		
		private PixelColor[] ReadAsPixelData(Stream stream, out int width, out int height, out int offsetx, out int offsety)
		{
			BinaryReader reader = new BinaryReader(stream);

			width = 0;
			height = 0;
			offsetx = 0;
			offsety = 0;
			int dataoffset = (int)stream.Position;

			if((stream.Length - stream.Position) < 4) return null;
			
			#if !DEBUG
			try
			{
			#endif
			
			width = reader.ReadInt16();
			height = reader.ReadInt16();
			offsetx = reader.ReadInt16();
			offsety = reader.ReadInt16();
			
			if((width <= 0) || (height <= 0)) return null;
			
			int[] columns = new int[width];
			for(int x = 0; x < width; x++) columns[x] = reader.ReadInt32();
			
			PixelColor[] pixeldata = new PixelColor[width * height];
			
			for(int x = 0; x < width; x++)
			{
				stream.Seek(dataoffset + columns[x], SeekOrigin.Begin);
				
				int y = reader.ReadByte();
				int read_y = y;
				
				while(read_y < 255)
				{
					int count = reader.ReadByte();

					stream.Seek(1, SeekOrigin.Current);

					for(int yo = 0; yo < count; yo++)
					{
						int p = reader.ReadByte();

						int offset = (y + yo) * width + x;
						if(offset > pixeldata.Length - 1) return null;

						pixeldata[offset] = palette[p];
					}

					stream.Seek(1, SeekOrigin.Current);

					read_y = reader.ReadByte();
					if(read_y < y || (height > 256 && read_y == y)) y += read_y; else y = read_y;
				}
			}

			return pixeldata;
			
			#if !DEBUG
			}
			catch(Exception)
			{
				return null;
			}
			#endif
		}
		
		#endregion
	}
}
