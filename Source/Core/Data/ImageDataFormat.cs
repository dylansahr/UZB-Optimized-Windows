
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

using System.Drawing;
using System.IO;
using CodeImp.DoomBuilder.IO;

#endregion

namespace CodeImp.DoomBuilder.Data
{
	internal static class ImageDataFormat
	{
		public const int UNKNOWN = 0;
		public const int DOOMPICTURE = 1;
		public const int DOOMFLAT = 2;
		public const int DOOMCOLORMAP = 3;
		
		private static readonly int[] PNG_SIGNATURE = new[] { 137, 80, 78, 71, 13, 10, 26, 10 };
		private static readonly int[] GIF_SIGNATURE = new[] { 71, 73, 70 };
		private static readonly int[] BMP_SIGNATURE = new[] { 66, 77 }; 
		private static readonly int[] DDS_SIGNATURE = new[] { 68, 68, 83, 32 };
		private static readonly int[] JPG_SIGNATURE = new[] { 255, 216, 255 };
		private static readonly int[] PCX_SIGNATURE = new[] { 10, 5, 1, 8 };

        public static Bitmap TryLoadImage(Stream data, int guessformat = UNKNOWN, Playpal palette = null)
        {
            int offsetx, offsety;
            return TryLoadImage(data, guessformat, palette, out offsetx, out offsety);
        }

        public static Bitmap TryLoadImage(Stream data, int guessformat, Playpal palette, out int offsetx, out int offsety)
        {
            offsetx = int.MinValue;
            offsety = int.MinValue;
            try
            {
                if (data == null) return null;

                if (data.Length > 10)
                {
                    IImageReader loader = null;
                    if (CheckSignature(data, PNG_SIGNATURE))
                        loader = new FrameworkImageReader(true);
                    else if (CheckSignature(data, JPG_SIGNATURE))
                        loader = new FrameworkImageReader(false);
                    else if (CheckSignature(data, PCX_SIGNATURE))
                        loader = new PcxImageReader();
                    else if (CheckTgaSignature(data))
                        loader = new TgaImageReader();

                    if (loader != null)
                    {
                        data.Seek(0, SeekOrigin.Begin);
                        try
                        {
                            Bitmap image = loader.ReadAsBitmap(data, out offsetx, out offsety);
                            if (image != null)
                                return image;
                        }
                        catch
                        {
                        }
                    }
                }

                IImageReader doomloader = null;

                switch (guessformat)
                {
                    case DOOMPICTURE:
                        data.Seek(0, SeekOrigin.Begin);
                        DoomPictureReader picreader = new DoomPictureReader(palette);
                        if (picreader.Validate(data)) doomloader = picreader;
                        break;

                    case DOOMFLAT:
                        data.Seek(0, SeekOrigin.Begin);
                        DoomFlatReader flatreader = new DoomFlatReader(palette);
                        if (flatreader.Validate(data)) doomloader = flatreader;
                        break;

                    case DOOMCOLORMAP:
                        data.Seek(0, SeekOrigin.Begin);
                        DoomColormapReader colormapreader = new DoomColormapReader(palette);
                        if (colormapreader.Validate(data)) doomloader = colormapreader;
                        break;
                }

                if (doomloader != null)
                {
                    data.Seek(0, SeekOrigin.Begin);
                    Bitmap image = doomloader.ReadAsBitmap(data, out offsetx, out offsety);
                    if (image != null)
                        return image;
                }

                return null;
            }
            catch
            {
                return null;
            }
		}

		private static bool CheckSignature(Stream data, int[] sig)
		{
			data.Seek(0, SeekOrigin.Begin);
			
			foreach(int s in sig)
			{
				if(data.ReadByte() != s) return false;
			}

			return true;
		}

		private static bool CheckTgaSignature(Stream data)
		{
			if(data.Length < 18) return false;
			
			data.Seek(0, SeekOrigin.Begin);

			int idlength = data.ReadByte();
			int colormap = data.ReadByte();
			if(colormap != 0 && colormap != 1) return false;

			int imagetype = data.ReadByte();
			if((imagetype > 3 && imagetype < 9) || imagetype > 11) return false;

			data.Position += 9;

			int width = data.ReadByte() + (data.ReadByte() << 8);
			if(width <= 0 || width > 8192) return false;

			int height = data.ReadByte() + (data.ReadByte() << 8);
			if(height <= 0 || height > 8192) return false;

			int bitsperpixel = data.ReadByte();
			return (bitsperpixel == 8 || bitsperpixel == 16 || bitsperpixel == 24 || bitsperpixel == 32);
		}
	}
}
