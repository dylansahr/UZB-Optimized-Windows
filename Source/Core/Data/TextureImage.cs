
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
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using CodeImp.DoomBuilder.Rendering;
using System.IO;
using System.Linq;

#endregion

namespace CodeImp.DoomBuilder.Data
{
	internal sealed unsafe class TextureImage : ImageData
	{
		#region ================== Variables

		private List<TexturePatch> patches;
		
		#endregion

		#region ================== Constructor / Disposer

		public TextureImage(string group, string name, int width, int height, float scalex, float scaley, bool worldpanning)
		{
			this.width = width;
			this.height = height;
			this.scale.x = scalex;
			this.scale.y = scaley;
			this.worldpanning = worldpanning;
			this.texturenamespace = TextureNamespace.WALLTEXTURE;
			this.patches = new List<TexturePatch>();
			SetName(name);
			virtualname = "[" + group + "]/" + this.name;
			
			GC.SuppressFinalize(this);
		}

		#endregion

		#region ================== Methods

		public void AddPatch(TexturePatch patch)
		{
			patches.Add(patch);

			if(patch.LumpName == Name) hasPatchWithSameName = true;
		}
		
		protected override LocalLoadResult LocalLoadImage()
		{
			if(width == 0 || height == 0) return new LocalLoadResult(null);

			BitmapData bitmapdata = null;
			PixelColor* pixels = (PixelColor*)0;

            Bitmap bitmap = null;
            List<LogMessage> messages = new List<LogMessage>();
			int[] columnumpatches = new int[width];
			BitArray columnmasked = new BitArray(width, false);
			Dictionary<TexturePatch, Bitmap> patchbmps = new Dictionary<TexturePatch, Bitmap>();

			bool fixnegativeoffsets = General.Map.Config.Compatibility.FixNegativePatchOffsets;
			bool fixmaskedoffsets = General.Map.Config.Compatibility.FixMaskedPatchOffsets;

			try
			{
				if(bitmap != null) bitmap.Dispose();
				bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
				bitmapdata = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
				pixels = (PixelColor*)bitmapdata.Scan0.ToPointer();
				General.ZeroPixels(pixels, width * height);
			}
			catch(Exception e)
			{
				messages.Add(new LogMessage(ErrorType.Error, "Unable to load texture image \"" + this.Name + "\". " + e.GetType().Name + ": " + e.Message));
			}

			int missingpatches = 0;

			if(!messages.Any(x => x.Type == ErrorType.Error))
			{
				foreach (TexturePatch p in patches)
				{
					string patchlocation = string.Empty;
					Stream patchdata = General.Map.Data.GetPatchData(p.LumpName, p.HasLongName, ref patchlocation);
					if (patchdata != null)
					{
						Bitmap patchbmp = ImageDataFormat.TryLoadImage(patchdata, ImageDataFormat.DOOMPICTURE, General.Map.Data.Palette);
						if (patchbmp == null)
						{
							if (General.Map.Config.MixTexturesFlats)
							{
								patchbmp = ImageDataFormat.TryLoadImage(patchdata, ImageDataFormat.DOOMFLAT, General.Map.Data.Palette);
							}
							if (patchbmp == null)
							{
								messages.Add(new LogMessage(ErrorType.Error, "Patch lump \"" + Path.Combine(patchlocation, p.LumpName) + "\" data format could not be read, while loading texture \"" + this.Name + "\". Does this lump contain valid picture data at all?"));
								missingpatches++;
							}
						}

						patchbmps[p] = patchbmp;

						patchdata.Dispose();
					}
					else
					{
						messages.Add(new LogMessage(ErrorType.Error, "Missing patch lump \"" + p.LumpName + "\" while loading texture \"" + this.Name + "\". Did you forget to include required resources?"));
						missingpatches++;
					}
				}

				if (!fixnegativeoffsets || !fixmaskedoffsets)
				{
					foreach(TexturePatch p in patches)
					{
						if (!patchbmps.ContainsKey(p) || patchbmps[p] == null) continue;

						bool ismaked = BitmapIsMasked(patchbmps[p]);

						for (int x = 0; x < patchbmps[p].Width; x++)
						{
							int ox = p.X + x;
							if (ox >= 0 && ox < columnumpatches.Length)
							{
								if(!fixnegativeoffsets)
									columnumpatches[ox]++;

								if (!fixmaskedoffsets && ismaked)
									columnmasked[ox] = true;
							}
						}
					}
				}

				foreach(TexturePatch p in patches)
				{
					if(patchbmps.ContainsKey(p) && patchbmps[p] != null)
					{
						DrawToPixelData(patchbmps[p], pixels, width, height, p.X, p.Y, fixnegativeoffsets, fixmaskedoffsets, columnumpatches, columnmasked);
					}
				}

				foreach (Bitmap bmp in patchbmps.Values)
					bmp?.Dispose();

				bitmap.UnlockBits(bitmapdata);
			}
				
			if((bitmap != null) && (messages.Any(x => x.Type == ErrorType.Error) || missingpatches >= patches.Count))
			{
				bitmap.Dispose();
				bitmap = null;
			}

            return new LocalLoadResult(bitmap, messages);
		}

        static unsafe void DrawToPixelData(Bitmap bmp, PixelColor* target, int targetwidth, int targetheight, int x, int y, bool fixnegativeoffsets, bool fixmaskedoffsets, int[] columnumpatches, BitArray columnmasked)
        {
            int width = bmp.Size.Width;
            int height = bmp.Size.Height;
			int patchy = y;

            BitmapData bmpdata = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            PixelColor* pixels = (PixelColor*)bmpdata.Scan0.ToPointer();

            for (int ox = 0; ox < width; ox++)
            {
				int tx = x + ox;
				int drawheight = height;

				if ((patchy < 0 && !fixnegativeoffsets && tx < width && tx >= 0 && tx < columnumpatches.Length && columnumpatches[tx] > 1) && !(!fixmaskedoffsets && tx >= 0 && tx < columnmasked.Length && columnmasked[tx] == true))
					drawheight = height + patchy;

				for (int oy = 0; oy < drawheight; oy++)
                {
                    if (pixels[oy * width + ox].a > 0.5f)
                    {
						int realy = y;

						if (!fixmaskedoffsets && tx >= 0 && tx < columnmasked.Length && columnmasked[tx] == true)
						{
							if (tx >= 0 && tx < columnumpatches.Length && columnumpatches[tx] == 1)
								realy = 0;
						}
						else if (y < 0 && !fixnegativeoffsets)
							realy = 0;

                        int ty = realy + oy;
                        if ((tx >= 0) && (tx < targetwidth) && (ty >= 0) && (ty < targetheight))
                            target[ty * targetwidth + tx] = pixels[oy * width + ox];
                    }
                }
            }

            bmp.UnlockBits(bmpdata);
        }

		/// <summary>
		/// Checks if the given bitmap has masked pixels
		/// </summary>
		/// <param name="bmp">Bitmap to check</param>
		/// <returns>true if masked, false if not masked</returns>
		internal static unsafe bool BitmapIsMasked(Bitmap bmp)
		{
			int width = bmp.Size.Width;
			int height = bmp.Size.Height;

			BitmapData bmpdata = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
			PixelColor* pixels = (PixelColor*)bmpdata.Scan0.ToPointer();

			for (int ox = 0; ox < width; ox++)
			{
				for (int oy = 0; oy < height; oy++)
				{
					if (pixels[oy * width + ox].a <= 0.5f)
					{
						bmp.UnlockBits(bmpdata);
						return true;
					}
				}
			}

			bmp.UnlockBits(bmpdata);
			return false;
		}

        #endregion
    }
}
