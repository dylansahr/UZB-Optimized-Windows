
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

#endregion

namespace CodeImp.DoomBuilder.Data
{
	public class BitmapImage : ImageData
	{
		#region ================== Variables

		private Bitmap img;

		#endregion

		#region ================== Constructor / Disposer

		public BitmapImage(Bitmap img, string name)
		{
			this.img = new Bitmap(img);
			this.AllowUnload = false;
			SetName(name);

			width = img.Size.Width;
			height = img.Size.Height;
			scale.x = 1.0f;
			scale.y = 1.0f;

			GC.SuppressFinalize(this);
		}

		#endregion

		#region ================== Methods

		protected override LocalLoadResult LocalLoadImage()
		{

			return new LocalLoadResult(new Bitmap(img));
		}

		#endregion
	}
}
