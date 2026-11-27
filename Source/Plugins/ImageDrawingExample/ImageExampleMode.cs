
#region ================== Copyright (c) 2009 Pascal vd Heiden

/*
 * Copyright (c) 2009 Pascal vd Heiden, www.codeimp.com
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
using System.Globalization;
using System.Text;
using System.IO;
using System.Reflection;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Windows;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.Actions;
using CodeImp.DoomBuilder.Types;
using CodeImp.DoomBuilder.Config;

#endregion

namespace CodeImp.DoomBuilder.Statistics
{
	

	[EditMode(DisplayName = "Image Example",
			  SwitchAction = "imageexamplemode",
			  ButtonImage = "ImageIcon.png",
			  ButtonOrder = 300,
			  ButtonGroup = "002_tools",
			  UseByDefault = true)]
	
	public class ImageExampleMode : ClassicMode
	{
		private ImageData exampleimage;

		public override void OnEngage()
		{
			base.OnEngage();
			
			exampleimage = new ResourceImage("CodeImp.DoomBuilder.Plugins.ImageDrawingExample.exampleimage.png");

			exampleimage.LoadImage();
			if(exampleimage.LoadFailed) throw new Exception("Unable to load the exampleimage.png resource!");

			exampleimage.CreateTexture();
			
			CustomPresentation p = new CustomPresentation();
			p.AddLayer(new PresentLayer(RendererLayer.Overlay, BlendingMode.None, 1.0f, false));
			renderer.SetPresentation(p);
		}
		
		public override void OnDisengage()
		{
			exampleimage.Dispose();
			
			base.OnDisengage();
		}

		public override void OnCancel()
		{
			base.OnCancel();

			General.Editing.ChangeMode(General.Editing.PreviousStableMode.Name);
		}
		
		public override void OnRedrawDisplay()
		{
			base.OnRedrawDisplay();
			

			if(renderer.StartOverlay(true))
			{
				RectangleF r = new RectangleF(20.0f, 20.0f, 428.0f, 332.0f);
				
				renderer.RenderRectangleFilled(r, PixelColor.FromColor(Color.White), false, exampleimage);
				
				renderer.Finish();
			}
			
			renderer.Present();
		}
	}
}
