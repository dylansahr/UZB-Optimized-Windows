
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
	internal class DoomColormapReader : IImageReader
	{
		#region ================== Variables

		private readonly Playpal palette;

		#endregion

		#region ================== Constructor / Disposer

		public DoomColormapReader(Playpal palette)
		{
			this.palette = palette;

			GC.SuppressFinalize(this);
		}

		#endregion

		#region ================== Methods

		public bool Validate(Stream stream)
		{
			int remainder = (int)stream.Length % 256;
			if(remainder == 0)
			{
				return (stream.Length > 0);
			}
			
			return false;
		}

		public unsafe Bitmap ReadAsBitmap(Stream stream, out int offsetx, out int offsety)
		{
			offsetx = int.MinValue;
			offsety = int.MinValue;

			int width, height;

			PixelColor[] pixeldata = ReadAsPixelData(stream, out width, out height);
			if(pixeldata != null)
			{
				try
				{
					Bitmap bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
					BitmapData bitmapdata = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
					PixelColor* targetdata = (PixelColor*)bitmapdata.Scan0.ToPointer();

					int size = pixeldata.Length - 1;
					for(PixelColor* cp = targetdata + size; cp >= targetdata; cp--)
						*cp = pixeldata[size--];

					bmp.UnlockBits(bitmapdata);
					return bmp;
				}
				catch(Exception e)
				{
					General.ErrorLogger.Add(ErrorType.Error, "Unable to make Doom flat data. " + e.GetType().Name + ": " + e.Message);
					return null;
				}
			}
			else
			{
				return null;
			}
		}

		private PixelColor[] ReadAsPixelData(Stream stream, out int width, out int height)
		{
			width = 128;
			height = 128;

#if !DEBUG
			try
			{
#endif

			PixelColor[] pixeldata = new PixelColor[width * height];

			byte[] bytes = new byte[width * height];
			stream.Read(bytes, 0, width * height);

			uint i = 0;
			for(int by = 0; by < 16; by++)
			{
				for(int bx = 0; bx < 16; bx++)
				{
					PixelColor bc = palette[bytes[i++]];
					PixelColor bc1 = General.Colors.CreateBrightVariant(palette[bytes[i++]]);
					PixelColor bc2 = General.Colors.CreateDarkVariant(palette[bytes[i++]]);
					for(int py = 0; py < 8; py++)
					{
						for(int px = 0; px < 8; px++)
						{
							int p = ((by * 8) + py) * width + (bx * 8) + px;
							
							if((py == 0) || (px == 0))
								pixeldata[p] = bc1;
							else if((py == 7) || (px  == 7))
								pixeldata[p] = bc2;
							else
								pixeldata[p] = bc;
						}
					}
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
