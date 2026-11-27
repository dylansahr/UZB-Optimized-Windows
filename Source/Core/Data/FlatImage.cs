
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
	internal sealed class FlatImage : ImageData
	{
		#region ================== Constructor / Disposer

		public FlatImage(string name)
		{
			SetName(name);
			virtualname = "[Flats]/" + this.name;
			texturenamespace = TextureNamespace.FLAT;
			
			GC.SuppressFinalize(this);
		}

		#endregion

		#region ================== Methods

		protected override LocalLoadResult LocalLoadImage()
		{
            Bitmap bitmap = null;
            string error = null;

			string flatlocation = string.Empty;
			Stream lumpdata = General.Map.Data.GetFlatData(Name, hasLongName, ref flatlocation);
			if(lumpdata != null)
			{
				byte[] membytes = new byte[(int)lumpdata.Length];

				lock(lumpdata)
				{
					lumpdata.Seek(0, SeekOrigin.Begin);
					lumpdata.Read(membytes, 0, (int)lumpdata.Length);
				}
					
				MemoryStream mem = new MemoryStream(membytes);
				mem.Seek(0, SeekOrigin.Begin);

				bitmap = ImageDataFormat.TryLoadImage(mem, ImageDataFormat.DOOMFLAT, General.Map.Data.Palette);
				if(bitmap == null)
				{
					error = "Flat lump \"" + Path.Combine(flatlocation, Name) + "\" data format could not be read. Does this lump contain valid picture data at all?";
				}

				mem.Dispose();
			}
			else
			{
				error = "Missing flat lump \"" + Name + "\". Did you forget to include required resources?";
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
