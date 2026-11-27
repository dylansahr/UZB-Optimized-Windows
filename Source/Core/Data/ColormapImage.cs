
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
using System.Drawing;
using System.IO;

#endregion

namespace CodeImp.DoomBuilder.Data
{
	internal sealed class ColormapImage : ImageData
	{
		#region ================== Constructor / Disposer

		public ColormapImage(string name)
		{
			SetName(name);
			virtualname = "[Colormaps]/" + this.name;

			GC.SuppressFinalize(this);
		}

		#endregion

		#region ================== Methods

		protected override LocalLoadResult LocalLoadImage()
		{
            Bitmap bitmap = null;
            string error = null;

			Stream lumpdata = General.Map.Data.GetColormapData(Name);
			if(lumpdata != null)
			{
				lumpdata.Seek(0, SeekOrigin.Begin);
				byte[] membytes = new byte[(int)lumpdata.Length];
				lumpdata.Read(membytes, 0, (int)lumpdata.Length);
				MemoryStream mem = new MemoryStream(membytes);
				mem.Seek(0, SeekOrigin.Begin);

				bitmap = ImageDataFormat.TryLoadImage(mem, ImageDataFormat.DOOMCOLORMAP, General.Map.Data.Palette);
				if(bitmap == null)
				{
					error = "Colormap lump \"" + Name + "\" data format could not be read. Does this lump contain valid colormap data at all?";
				}

				mem.Dispose();
			}
			else
			{
				error = "Missing colormap lump \"" + Name + "\". Did you forget to include required resources?";
			}

            return new LocalLoadResult(bitmap, error, () =>
            {
                scale.x = General.Map.Config.DefaultFlatScale;
                scale.y = General.Map.Config.DefaultFlatScale;
            });
		}

		#endregion
	}
}
