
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
using CodeImp.DoomBuilder.Windows;
using CodeImp.DoomBuilder.Data;

#endregion

namespace CodeImp.DoomBuilder.Controls
{
	public class FlatSelectorControl : ImageSelectorControl
	{
		public override void Initialize()
		{
			base.Initialize();
			
			name.AutoCompleteCustomSource.AddRange(General.Map.Data.FlatNames.ToArray());
		}
		
		protected override Image FindImage(string imagename)
		{
			timer.Stop();

			if(string.IsNullOrEmpty(imagename))
			{
				DisplayImageSize(0, 0);
				UpdateToggleImageNameButton(null);
				
				return multipletextures ? Properties.Resources.ImageStack : Properties.Resources.MissingTexture;
			} 
			else if(imagename == "-")
			{
				DisplayImageSize(0, 0);
				UpdateToggleImageNameButton(null);

				return Properties.Resources.MissingTexture;
			}
			else
			{
				ImageData texture = General.Map.Data.GetFlatImage(imagename);
				UpdateToggleImageNameButton(texture);

				if(string.IsNullOrEmpty(texture.FilePathName) || texture is UnknownImage) DisplayImageSize(0, 0);
				else DisplayImageSize(texture.ScaledWidth, texture.ScaledHeight);
				if(!texture.IsPreviewLoaded) timer.Start();
				
				return texture.GetPreview();
			}
		}

		protected override ImageData GetImageData(string imagename)
		{
			return General.Map.Data.GetFlatImage(imagename);
		}

		protected override string BrowseImage(string imagename)
		{
			string result = TextureBrowserForm.Browse(this.ParentForm, imagename, true);
			if(result != null) return result; else return imagename;
		}
	}
}
