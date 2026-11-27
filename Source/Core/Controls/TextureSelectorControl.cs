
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
	public class TextureSelectorControl : ImageSelectorControl
	{
		private bool required;
		
		public bool Required { get { return required; } set { required = value; } }

		public override void Initialize()
		{
			base.Initialize();
			
			name.AutoCompleteCustomSource.AddRange(General.Map.Data.TextureNames.ToArray());

			if(required) Refresh();
		}
		
		protected override Image FindImage(string imagename)
		{
			timer.Stop();
			
			if(string.IsNullOrEmpty(imagename)) 
			{
				DisplayImageSize(0, 0);
				UpdateToggleImageNameButton(null);
				
				if(multipletextures) return Properties.Resources.ImageStack;
				return (required ? Properties.Resources.MissingTexture : null);
			} 
			else if(imagename == "-")
			{
				DisplayImageSize(0, 0);
				UpdateToggleImageNameButton(null);
				
				return (required ? Properties.Resources.MissingTexture : null);
			} 
			else
			{
				ImageData texture = General.Map.Data.GetTextureImage(imagename);
				UpdateToggleImageNameButton(texture);

				if(string.IsNullOrEmpty(texture.FilePathName) || texture is UnknownImage) DisplayImageSize(0, 0);
				else DisplayImageSize(texture.ScaledWidth, texture.ScaledHeight);

				if(!texture.IsPreviewLoaded) timer.Start();

				return texture.GetPreview();
			}
		}

		protected override ImageData GetImageData(string imagename)
		{
			return General.Map.Data.GetTextureImage(imagename);
		}

		protected override string BrowseImage(string imagename) 
		{
			string result = TextureBrowserForm.Browse(this.ParentForm, imagename, false);
			return result ?? imagename;
		}
	}
}
