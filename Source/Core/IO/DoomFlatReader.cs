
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
	internal unsafe class DoomFlatReader : IImageReader
	{
		#region ================== Variables

		private readonly Playpal palette;

		#endregion

		#region ================== Constructor / Disposer

		public DoomFlatReader(Playpal palette)
		{
			this.palette = palette;

			GC.SuppressFinalize(this);
		}

		#endregion

		#region ================== Methods

		public bool Validate(Stream stream)
		{
			float sqrlength = (float)Math.Sqrt(stream.Length);
			if(sqrlength == (float)Math.Truncate(sqrlength))
			{
				return ((int)sqrlength > 0);
			}
			return stream.Length > 4096;
		}

		public Bitmap ReadAsBitmap(Stream stream, out int offsetx, out int offsety)
		{
			offsetx = int.MinValue;
			offsety = int.MinValue;

			int width, height;
			Bitmap bmp;

			PixelColor[] pixeldata = ReadAsPixelData(stream, out width, out height);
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
					General.ErrorLogger.Add(ErrorType.Error, "Unable to make Doom flat data. " + e.GetType().Name + ": " + e.Message);
					return null;
				}
			}
			else
			{
				bmp = null;
			}

			return bmp;
		}

		private PixelColor[] ReadAsPixelData(Stream stream, out int width, out int height)
		{
			float sqrlength = (float)Math.Sqrt(stream.Length);
			if(sqrlength == (float)Math.Truncate(sqrlength))
			{
				width = (int)sqrlength;
				height = (int)sqrlength;
			}
			else if(stream.Length > 4096)
			{
				width = 64;
				height = 64;
			}
			else
			{
				width = 0;
				height = 0;
				return null;
			}

			#if !DEBUG
			try
			{
			#endif
			
			if((width <= 0) || (height <= 0)) return null;

			PixelColor[] pixeldata = new PixelColor[width * height];

			byte[] bytes = new byte[width * height];
			stream.Read(bytes, 0, width * height);

			for(uint i = 0; i < width * height; i++) pixeldata[i] = palette[bytes[i]];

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
