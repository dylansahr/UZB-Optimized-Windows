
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

using System.Reflection;
using System.Drawing;
using System.IO;

#endregion

namespace CodeImp.DoomBuilder.Data
{
	public class ResourceImage : ImageData
	{
		#region ================== Variables

		private readonly Assembly assembly;
		private readonly string resourcename;

		#endregion

		#region ================== Constructor / Disposer

		public ResourceImage(string resourcename)
		{
			this.assembly = Assembly.GetCallingAssembly();
			this.resourcename = resourcename;
			this.AllowUnload = false;
			SetName(resourcename);

			Stream bitmapdata = assembly.GetManifestResourceStream(resourcename); 
			Bitmap bmp = (Bitmap)Image.FromStream(bitmapdata);

			width = bmp.Size.Width;
			height = bmp.Size.Height;
			scale.x = 1.0f;
			scale.y = 1.0f;
			
			bmp.Dispose();
			bitmapdata.Dispose();

            LoadImageNow();
        }

		#endregion

		#region ================== Methods

		protected override LocalLoadResult LocalLoadImage()
		{
				
			Stream bitmapdata = assembly.GetManifestResourceStream(resourcename);
			var bitmap = (Bitmap)Image.FromStream(bitmapdata);
			bitmapdata.Dispose();

            return new LocalLoadResult(bitmap);
        }

        public override Image GetPreview() 
		{
            Stream bitmapdata = assembly.GetManifestResourceStream(resourcename);
            return Image.FromStream(bitmapdata);
		}
		
		#endregion
	}
}
