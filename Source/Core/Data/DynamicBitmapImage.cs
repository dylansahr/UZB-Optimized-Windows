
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
using System.Drawing.Imaging;
using CodeImp.DoomBuilder.Rendering;

#endregion

namespace CodeImp.DoomBuilder.Data
{
	public class DynamicBitmapImage : BitmapImage, IRenderResource
	{
		#region ================== Variables

		#endregion

		#region ================== Constructor / Disposer

		public DynamicBitmapImage(Bitmap img, string name) : base(img, name)
		{
			if (img.PixelFormat != PixelFormat.Format32bppArgb)
				throw new Exception("Dynamic images must be in 32 bits ARGB format.");

			this.UseColorCorrection = false;
			this.dynamictexture = true;

			General.Map.Graphics.RegisterResource(this);
		}

		public override void Dispose()
		{
			if(!isdisposed)
			{
				General.Map.Graphics.UnregisterResource(this);

				base.Dispose();
			}
		}

		#endregion

		#region ================== Methods

		public void UnloadResource()
		{
			ReleaseTexture();
		}

		public void ReloadResource()
		{
		}

		#endregion
	}
}
