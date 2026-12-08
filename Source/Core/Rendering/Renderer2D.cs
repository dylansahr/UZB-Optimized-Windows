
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
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.GZBuilder.Data;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.GZBuilder;
using System.Linq;


#endregion

namespace CodeImp.DoomBuilder.Rendering
{


	internal sealed class Renderer2D : Renderer, IRenderer2D
	{
		#region ================== Constants

		private const float FSAA_FACTOR = 0.6f;
		private const int MAP_CENTER_SIZE = 16;
		private const float THING_ARROW_SIZE = 1.4f;
		private const float THING_SPRITE_SHRINK = 2f;
		private const int THING_BUFFER_SIZE = 100;
		private const float MINIMUM_THING_RADIUS = 0.5f;
		private const float MINIMUM_SPRITE_RADIUS = 2.0f;
		internal const float FIXED_THING_SIZE = 16.0f;

		internal const int NUM_VIEW_MODES = 4;
		
		#endregion

		#region ================== Variables

		private Plotter gridplotter;
        private Plotter plotter;
        private Texture thingstex;
		private List<Texture> overlaytex;
		private bool presenthelperoverlay;
		private Texture surfacetex;

		private Size windowsize;

		private VertexBuffer screenverts;
		private FlatVertex[] backimageverts;
		
		private VertexBuffer thingsvertices;
		private readonly FlatVertex[] thingvertexdata = new FlatVertex[THING_BUFFER_SIZE * 6];
		
		private int vertexsize;
		private RenderLayers renderlayer = RenderLayers.None;
		
		private SurfaceManager surfaces;
		
		private ViewMode viewmode;
		private float scale;
		private float scaleinv;
		private float offsetx;
		private float offsety;
		private float translatex;
		private float translatey;
		private float linenormalsize;
		private float minlinelength;
		private float minlinenormallength;
		private bool drawmapcenter = true;
		private bool lastdrawmapcenter = true;
		private float lastgridscale = -1f;
		private float lastgridsize;
		private float lastgridx;
		private float lastgridy;
		private RectangleF viewport;
		private RectangleF yviewport;

        Matrix viewmatrix = Matrix.Identity;
        Matrix worldmatrix = Matrix.Identity;

        private Presentation present;

		#endregion

		#region ================== Properties

		public float OffsetX { get { return offsetx; } }
		public float OffsetY { get { return offsety; } }
		public float TranslateX { get { return translatex; } }
		public float TranslateY { get { return translatey; } }
		public float Scale { get { return scale; } }
		public int VertexSize { get { return vertexsize; } }
		public bool DrawMapCenter { get { return drawmapcenter; } set { drawmapcenter = value; } }
		public ViewMode ViewMode { get { return viewmode; } }
		public SurfaceManager Surfaces { get { return surfaces; } }
		public RectangleF Viewport { get { return viewport; } }

		private bool ShouldRenderVertices
		{
			get
			{
				if (!(General.Editing.Mode is ClassicMode mode))
				{
					return true;
				}
				return mode.AlwaysShowVertices || General.Settings.AlwaysShowVertices;
			}
		}

		#endregion

		#region ================== Constructor / Disposer

		internal Renderer2D(RenderDevice graphics) : base(graphics)
		{
			surfaces = new SurfaceManager();

			CreateRendertargets();

			GC.SuppressFinalize(this);
		}

		public override void Dispose()
		{
			if(!isdisposed)
			{
				DestroyRendertargets();
				
				surfaces.Dispose();
				
				base.Dispose();
			}
		}

		#endregion

		#region ================== Presenting

		public void SetPresentation(Presentation present)
		{
			this.present = new Presentation(present);

			int numoverlaylayers = present.layers.Count(l => l.layer == RendererLayer.Overlay);
			if(numoverlaylayers > overlaytex.Count)
			{
				Texture t = new Texture(windowsize.Width, windowsize.Height, TextureFormat.Rgba8);
				graphics.ClearTexture(General.Colors.Background.WithAlpha(0).ToColorValue(), t);
				overlaytex.Add(t);
			}
		}
		
		public void Present()
		{
			int currentoverlaylayer = 0;
			presenthelperoverlay = false;

			General.Plugins.OnPresentDisplayBegin();

            graphics.StartRendering(true, General.Colors.Background.ToColorValue());

			graphics.SetCullMode(Cull.None);
			graphics.SetZEnable(false);
			graphics.SetVertexBuffer(screenverts);
			worldmatrix = Matrix.Identity;

			int layercount = present.layers.Count + (presenthelperoverlay ? 1 : 0);
			for(int layerindex = 0; layerindex < layercount; layerindex++)
			{
				PresentLayer layer = layerindex < present.layers.Count ? present.layers[layerindex]
					: new PresentLayer(RendererLayer.Overlay, BlendingMode.Alpha, 1f, true);
				ShaderName aapass;

				switch(layer.blending)
				{
					case BlendingMode.None:
						graphics.SetAlphaBlendEnable(false);
						graphics.SetAlphaTestEnable(false);
                        break;

					case BlendingMode.Mask:
						graphics.SetAlphaBlendEnable(false);
						graphics.SetAlphaTestEnable(true);
                        break;

					case BlendingMode.Alpha:
						graphics.SetAlphaBlendEnable(true);
						graphics.SetAlphaTestEnable(false);
						graphics.SetSourceBlend(Blend.SourceAlpha);
						graphics.SetDestinationBlend(Blend.InverseSourceAlpha);
						break;

					case BlendingMode.Additive:
						graphics.SetAlphaBlendEnable(true);
						graphics.SetAlphaTestEnable(false);
						graphics.SetSourceBlend(Blend.SourceAlpha);
						graphics.SetDestinationBlend(Blend.One);
						break;
				}

				if(layer.antialiasing && General.Settings.QualityDisplay) aapass = ShaderName.display2d_fsaa; else aapass = ShaderName.display2d_normal;

				switch(layer.layer)
				{
					case RendererLayer.Background:
						if((backimageverts == null) || (General.Map.Grid.Background.Texture == null)) break;
                        graphics.SetShader(aapass);
                        graphics.SetTexture(General.Map.Grid.Background.Texture);
						graphics.SetSamplerState(TextureAddress.Wrap);
						SetDisplay2DSettings(1f / windowsize.Width, 1f / windowsize.Height, FSAA_FACTOR, layer.alpha, false, true);
						graphics.Draw(PrimitiveType.TriangleStrip, 0, 2, backimageverts);
						graphics.SetVertexBuffer(screenverts);
						break;

					case RendererLayer.Grid:
                        graphics.SetShader(aapass);
                        graphics.SetTexture(gridplotter.Texture);
						graphics.SetSamplerState(TextureAddress.Wrap);
						SetDisplay2DSettings(1f / gridplotter.Width, 1f / gridplotter.Height, FSAA_FACTOR, layer.alpha, false, true);
						graphics.Draw(PrimitiveType.TriangleStrip, 0, 2);
						break;

					case RendererLayer.Geometry:
                        graphics.SetShader(aapass);
                        graphics.SetTexture(plotter.Texture);
						graphics.SetSamplerState(TextureAddress.Wrap);
						SetDisplay2DSettings(1f / plotter.Width, 1f / plotter.Height, FSAA_FACTOR, layer.alpha, false, false);
						graphics.Draw(PrimitiveType.TriangleStrip, 0, 2);
						break;

					case RendererLayer.Things:
                        graphics.SetShader(aapass);
                        graphics.SetTexture(thingstex);
						graphics.SetSamplerState(TextureAddress.Clamp);
						SetDisplay2DSettings(1f / thingstex.Width, 1f / thingstex.Height, FSAA_FACTOR, layer.alpha, false, true);
						graphics.Draw(PrimitiveType.TriangleStrip, 0, 2);
						break;

					case RendererLayer.Overlay:
                        graphics.SetShader(aapass);
                        graphics.SetTexture(overlaytex[currentoverlaylayer]);
						graphics.SetSamplerState(TextureAddress.Wrap);
						SetDisplay2DSettings(1f / overlaytex[currentoverlaylayer].Width, 1f / overlaytex[currentoverlaylayer].Height, FSAA_FACTOR, layer.alpha, false, true);
						graphics.Draw(PrimitiveType.TriangleStrip, 0, 2);
						currentoverlaylayer++;
						break;

					case RendererLayer.Surface:
                        graphics.SetShader(aapass);
                        graphics.SetTexture(surfacetex);
						graphics.SetSamplerState(TextureAddress.Wrap);
						SetDisplay2DSettings(1f / surfacetex.Width, 1f / surfacetex.Height, FSAA_FACTOR, layer.alpha, false, true);
						graphics.Draw(PrimitiveType.TriangleStrip, 0, 2);
						break;
				}
			}

			graphics.FinishRendering();
			graphics.Present();

			graphics.SetTexture(null);
			graphics.SetVertexBuffer(null);
		}
		
		#endregion

		#region ================== Management

		public override void UnloadResource()
		{
			DestroyRendertargets();
		}
		
		public override void ReloadResource()
		{
			CreateRendertargets();
		}


		public void DestroyRendertargets()
		{
			if (plotter != null) plotter.Dispose();
			if (thingstex != null) thingstex.Dispose();
			if (overlaytex != null) for(int i=0; i < overlaytex.Count; i++) { overlaytex[i].Dispose(); overlaytex[i] = null; } ;
			if (surfacetex != null) surfacetex.Dispose();
			if (gridplotter != null) gridplotter.Dispose();
			if (screenverts != null) screenverts.Dispose();
			thingstex = null;
            gridplotter = null;
			screenverts = null;
			overlaytex = null;
			surfacetex = null;
			
			if(thingsvertices != null) thingsvertices.Dispose();
			thingsvertices = null;
			lastgridscale = -1f;
			lastgridsize = 0.0f;
		}
		
		public void CreateRendertargets()
		{
			DestroyRendertargets();

			windowsize.Width = graphics.RenderTarget.ClientSize.Width;
			windowsize.Height = graphics.RenderTarget.ClientSize.Height;

			plotter = new Plotter(windowsize.Width, windowsize.Height);
            gridplotter = new Plotter(windowsize.Width, windowsize.Height);
            thingstex = new Texture(windowsize.Width, windowsize.Height, TextureFormat.Rgba8);
			surfacetex = new Texture(windowsize.Width, windowsize.Height, TextureFormat.Rgba8);

			if (present == null)
			{
				overlaytex = new List<Texture>() { new Texture(windowsize.Width, windowsize.Height, TextureFormat.Rgba8) };
			}
			else
			{
				overlaytex = new List<Texture>();
				for (int i = 0; i < present.layers.Count(l => l.layer == RendererLayer.Overlay); i++)
					overlaytex.Add(new Texture(windowsize.Width, windowsize.Height, TextureFormat.Rgba8));
			}

			graphics.ClearTexture(General.Colors.Background.WithAlpha(0).ToColorValue(), thingstex);
			foreach(Texture t in overlaytex) graphics.ClearTexture(General.Colors.Background.WithAlpha(0).ToColorValue(), t);

			screenverts = new VertexBuffer();
			thingsvertices = new VertexBuffer();
            graphics.SetBufferData(thingsvertices, THING_BUFFER_SIZE * 12, VertexFormat.Flat);

			FlatVertex[] verts = CreateScreenVerts(new Size(windowsize.Width, windowsize.Height));
            graphics.SetBufferData(screenverts, verts);
			
			lastgridscale = -1f;
			lastgridsize = 0.0f;
			lastgridx = 0.0f;
			lastgridy = 0.0f;
			UpdateTransformations();

            if (General.Map != null && General.Map.Config != null)
            {
                plotter.Clear();
                gridplotter.Clear();
                RenderBackgroundGrid();
                SetupBackground();
                gridplotter.DrawContents(graphics);
                plotter.DrawContents(graphics);
            }
		}

		private static FlatVertex[] CreateScreenVerts(Size texturesize)
		{
			FlatVertex[] screenverts = new FlatVertex[4];
            screenverts[0].x = 0.0f;
            screenverts[0].y = 0.0f;
            screenverts[0].c = -1;
            screenverts[0].u = 0.0f;
            screenverts[0].v = 0.0f;
            screenverts[1].x = texturesize.Width;
            screenverts[1].y = 0.0f;
            screenverts[1].c = -1;
            screenverts[1].u = 1.0f;
            screenverts[1].v = 0.0f;
            screenverts[2].x = 0.0f;
            screenverts[2].y = texturesize.Height;
            screenverts[2].c = -1;
            screenverts[2].u = 0.0f;
            screenverts[2].v = 1.0f;
            screenverts[3].x = texturesize.Width;
            screenverts[3].y = texturesize.Height;
            screenverts[3].c = -1;
            screenverts[3].u = 1.0f;
            screenverts[3].v = 1.0f;
            return screenverts;
		}

		#endregion
		
		#region ================== View

		public void SetViewMode(ViewMode mode)
		{
			viewmode = mode;
		}
		
		public void PositionView(float x, float y)
		{
			offsetx = x;
			offsety = y;
			UpdateTransformations();
		}
		
		public void ScaleView(float scale)
		{
			this.scale = scale;
			UpdateTransformations();
			
			General.MainWindow.UpdateZoom(scale);
		}

		private void UpdateTransformations()
		{
			scaleinv = 1f / scale;
			translatex = -offsetx + (windowsize.Width * 0.5f) * scaleinv;
			translatey = -offsety - (windowsize.Height * 0.5f) * scaleinv;
			linenormalsize = 10f * scaleinv;
			minlinelength = linenormalsize * 0.0625f;
			minlinenormallength = linenormalsize * 2f;

			vertexsize = (int)(1.7f * General.Settings.GZVertexScale2D * scale + 0.5f);
			if(vertexsize < 0) vertexsize = 0;
			if(vertexsize > 4) vertexsize = 4;

            viewmatrix = Matrix.Scaling(2.0f / windowsize.Width, -2.0f / windowsize.Height, 1.0f) * Matrix.Translation(-1.0f, 1.0f, 0.0f);
			Vector2D lt = DisplayToMap(new Vector2D(0.0f, 0.0f));
			Vector2D rb = DisplayToMap(new Vector2D(windowsize.Width, windowsize.Height));
			viewport = new RectangleF((float)lt.x, (float)lt.y, (float)(rb.x - lt.x), (float)(rb.y - lt.y));
			yviewport = new RectangleF((float)lt.x, (float)rb.y, (float)(rb.x - lt.x), (float)(lt.y - rb.y));
		}

		private void SetWorldTransformation(bool transform)
		{
			if(transform)
			{
				Matrix translate = Matrix.Translation(translatex, translatey, 0f);
				Matrix scaling = Matrix.Scaling(scale, -scale, 1f);
				worldmatrix = translate * scaling;
			}
			else
			{
				worldmatrix = Matrix.Identity;
			}
		}

        private void SetDisplay2DSettings(float texelx, float texely, float fsaafactor, float alpha, bool bilinear, bool flipY = false)
        {
            Vector4f values = new Vector4f(texelx, texely, fsaafactor, alpha);
            graphics.SetUniform(UniformName.rendersettings, values);
            if (flipY)
                graphics.SetUniform(UniformName.projection, worldmatrix * viewmatrix * Matrix.Scaling(1f, -1f, 1f));
            else
                graphics.SetUniform(UniformName.projection, worldmatrix * viewmatrix);
            graphics.SetSamplerFilter(bilinear ? TextureFilter.Linear : TextureFilter.Nearest);
        }

        private void SetThings2DSettings(float alpha)
        {
            Vector4f values = new Vector4f(0.0f, 0.0f, 1.0f, alpha);
            graphics.SetUniform(UniformName.rendersettings, values);
            graphics.SetUniform(UniformName.projection, worldmatrix * viewmatrix);
        }

        private void SetThings2DTransformSettings(Matrix world)
        {
            graphics.SetUniform(UniformName.projection, world * viewmatrix);
        }

        /// <summary>
        /// This unprojects display coordinates (screen space) to map coordinates
        /// </summary>
        public Vector2D DisplayToMap(Vector2D mousepos)
		{
			return mousepos.GetInvTransformed(-translatex, -translatey, scaleinv, -scaleinv);
		}
		
		/// <summary>
		/// This projects map coordinates to display coordinates (screen space)
		/// </summary>
		public Vector2D MapToDisplay(Vector2D mappos)
		{
			return mappos.GetTransformed(translatex, translatey, scale, -scale);
		}
		
		#endregion

		#region ================== Colors

		public PixelColor DetermineThingColor(Thing t)
		{
			if(t.Selected) return General.Colors.Selection;
			
			if(t.DynamicLightType != null)
			{
				if (t.DynamicLightType.LightDef == GZGeneral.LightDef.VAVOOM_GENERIC)
					return new PixelColor(255, 255, 255, 255);
				if (t.DynamicLightType.LightDef == GZGeneral.LightDef.VAVOOM_COLORED)
					return new PixelColor(255, (byte)t.Args[1], (byte)t.Args[2], (byte)t.Args[3]);
				if (t.DynamicLightType.LightType == GZGeneral.LightType.SPOT)
				{
					PixelColor color;

					if (t.Fields.ContainsKey("arg0str"))
					{
						
						ZDoom.ZDTextParser.GetColorFromString(t.Fields["arg0str"].Value.ToString(), out color);
						color.a = 255;
						
					}
					else 
						color = new PixelColor(255, (byte)((t.Args[0] & 0xFF0000) >> 16), (byte)((t.Args[0] & 0x00FF00) >> 8), (byte)((t.Args[0] & 0x0000FF)));

					if (t.DynamicLightType.LightDef == GZGeneral.LightDef.SPOT_LIGHTMAP)
					{
						double intensity = t.Fields.GetValue("alpha", 1.0);
						if (intensity != 1.0)
						{
							byte r = (byte)General.Clamp(color.r * intensity, 0.0, 255.0);
							byte g = (byte)General.Clamp(color.g * intensity, 0.0, 255.0);
							byte b = (byte)General.Clamp(color.b * intensity, 0.0, 255.0);
							color = new PixelColor(255, r, g, b);
						}
					}

					return color;
				}

				if (t.DynamicLightType.LightDef == GZGeneral.LightDef.POINT_LIGHTMAP)
				{
					double intensity = t.Fields.GetValue("alpha", 1.0);
					byte r = (byte)General.Clamp(t.Args[0] * intensity, 0.0, 255.0);
					byte g = (byte)General.Clamp(t.Args[1] * intensity, 0.0, 255.0);
					byte b = (byte)General.Clamp(t.Args[2] * intensity, 0.0, 255.0);
					return new PixelColor(255, r, g, b);
				}
				else
					return new PixelColor(255, (byte)t.Args[0], (byte)t.Args[1], (byte)t.Args[2]);
			}

			return t.Color;
		}

		public int DetermineVertexColor(Vertex v)
		{
			if(v.Selected) return ColorCollection.SELECTION;
			return ColorCollection.VERTICES;
		}

		public PixelColor DetermineLinedefColor(Linedef l)
		{
			if(l.Selected) return General.Colors.Selection;

			if(l.ImpassableFlag) 
			{
				if(l.ColorPresetIndex != -1)
					return General.Map.ConfigSettings.LinedefColorPresets[l.ColorPresetIndex].Color;
				return General.Colors.Linedefs;
			}

			if(l.ColorPresetIndex != -1)
				return General.Map.ConfigSettings.LinedefColorPresets[l.ColorPresetIndex].Color.WithAlpha(General.Settings.DoubleSidedAlphaByte);
			return General.Colors.Linedefs.WithAlpha(General.Settings.DoubleSidedAlphaByte);
		}

		public void UpdateExtraFloorFlag() 
		{
			HashSet<int> tags = new HashSet<int>();
			
			foreach(Linedef l in General.Map.Map.Linedefs)
			{
				if(l.Action >= 100 && l.Action < 300) 
				{
					int sectortag = (General.Map.UDMF || (l.Args[1] & 8) != 0) ? l.Args[0] : l.Args[0] + (l.Args[4] << 8);
					if(sectortag != 0 && !tags.Contains(sectortag)) tags.Add(sectortag);
				}
			}

			foreach(Linedef l in General.Map.Map.Linedefs) 
			{
				if(l.Front != null && l.Front.Sector != null && l.Front.Sector.Tag != 0 && tags.Overlaps(l.Front.Sector.Tags)) 
				{
					l.ExtraFloorFlag = true;
					continue;
				}
				if(l.Back != null && l.Back.Sector != null && l.Back.Sector.Tag != 0 && tags.Overlaps(l.Back.Sector.Tags)) 
				{
					l.ExtraFloorFlag = true;
					continue;
				}

				l.ExtraFloorFlag = false;
			}
		}

		#endregion

		#region ================== Start / Finish

		public bool StartPlotter(bool clear)
		{
			if(renderlayer != RenderLayers.None)
			{
#if DEBUG
				throw new InvalidOperationException("Renderer starting called before finished previous layer. Call Finish() first!");
#else
				return false;
#endif
			}

			renderlayer = RenderLayers.Plotter;
			
			if(plotter != null)
			{
				if(clear)
				{
					plotter.Clear();
					RenderBackgroundGrid();
					SetupBackground();
				}
				
				UpdateTransformations();
				return true;
			}

			Finish();
			return false;
		}

		public bool StartThings(bool clear)
		{
			if(renderlayer != RenderLayers.None)
			{
#if DEBUG
				throw new InvalidOperationException("Renderer starting called before finished previous layer. Call Finish() first!");
#else
				return false;
#endif
			}

			renderlayer = RenderLayers.Things;
			
			if(thingstex != null)
			{
                graphics.StartRendering(clear, General.Colors.Background.WithAlpha(0).ToColorValue(), thingstex, false);

				UpdateTransformations();
				return true;
			}

			Finish();
			return false;
		}

		public bool StartHelperOverlay()
		{
			if(present == null || overlaytex == null || renderlayer != RenderLayers.None) return false;
			int layernum = present.layers.Count(layer => layer.layer == RendererLayer.Overlay);
			while(overlaytex.Count <= layernum)
				overlaytex.Add(new Texture(windowsize.Width, windowsize.Height, TextureFormat.Rgba8));
			if(!StartOverlay(true, layernum)) return false;
			presenthelperoverlay = true;
			return true;
		}

		public bool StartOverlay(bool clear, int layernum = 0)
		{
			if(renderlayer != RenderLayers.None)
			{
#if DEBUG
				throw new InvalidOperationException("Renderer starting called before finished previous layer. Call Finish() first!");
#else
				return false;
#endif
			}

			renderlayer = RenderLayers.Overlay;
			
			if(overlaytex != null && layernum >= 0 && layernum < overlaytex.Count)
			{
                graphics.StartRendering(clear, General.Colors.Background.WithAlpha(0).ToColorValue(), overlaytex[layernum], false);

				UpdateTransformations();
				return true;
			}

			Finish();
			return false;
		}

		public void Finish()
		{
			if(renderlayer == RenderLayers.Plotter)
			{
				plotter.DrawContents(graphics);
			}
			
			if((renderlayer == RenderLayers.Things) || (renderlayer == RenderLayers.Overlay) || (renderlayer == RenderLayers.Surface))
			{
				graphics.FinishRendering();
			}
			
			renderlayer = RenderLayers.None;
		}

		#endregion

		#region ================== Background

		private void SetupBackground()
		{
			if((General.Map.Grid.Background != null) && !(General.Map.Grid.Background is UnknownImage))
			{
				Vector2D backoffset = new Vector2D(General.Map.Grid.BackgroundX, General.Map.Grid.BackgroundY);
				Vector2D backimagesize = new Vector2D(General.Map.Grid.Background.ScaledWidth, General.Map.Grid.Background.ScaledHeight);
				Vector2D backimagescale = new Vector2D(General.Map.Grid.BackgroundScaleX, General.Map.Grid.BackgroundScaleY);

				backimagesize *= backimagescale;
				
				backimageverts = CreateScreenVerts(windowsize);

				Vector2D lbpos = DisplayToMap(new Vector2D(0f, windowsize.Height));
				Vector2D rtpos = DisplayToMap(new Vector2D(windowsize.Width, 0));

				lbpos -= backoffset;
				rtpos -= backoffset;
			
				backimageverts[0].u = (float)(lbpos.x / backimagesize.x);
				backimageverts[0].v = (float)(lbpos.y / -backimagesize.y);
				backimageverts[1].u = (float)(rtpos.x / backimagesize.x);
				backimageverts[1].v = (float)(lbpos.y / -backimagesize.y);
				backimageverts[2].u = (float)(lbpos.x / backimagesize.x);
				backimageverts[2].v = (float)(rtpos.y / -backimagesize.y);
				backimageverts[3].u = (float)(rtpos.x / backimagesize.x);
				backimageverts[3].v = (float)(rtpos.y / -backimagesize.y);
			}
			else
			{
				backimageverts = null;
			}
		}

		private void RenderBackgroundGrid()
		{
			if(lastgridsize != General.Map.Grid.GridSizeF || lastgridscale != scale ||
			   lastgridx != offsetx || lastgridy != offsety || drawmapcenter != lastdrawmapcenter)
			{
				gridplotter.Clear();

				if(General.Settings.RenderGrid)
				{
					bool transformed = Math.Abs(General.Map.Grid.GridOriginX) > 1e-4 || Math.Abs(General.Map.Grid.GridOriginY) > 1e-4 || Math.Abs(General.Map.Grid.GridRotate) > 1e-4;

					if (transformed)
					{
						RenderGridTransformed(General.Map.Grid.GridSizeF, General.Map.Grid.GridRotate,
							General.Map.Grid.GridOriginX, General.Map.Grid.GridOriginY, General.Colors.Grid, gridplotter);

						if(General.Map.Grid.GridSizeF <= 64)
						{
							RenderGridTransformed(64f, General.Map.Grid.GridRotate,
								General.Map.Grid.GridOriginX, General.Map.Grid.GridOriginY, General.Colors.Grid64, gridplotter);
						}
					} 
					else
					{
						RenderGrid((float)General.Map.Grid.GridSizeF, General.Colors.Grid, gridplotter);

						if(General.Map.Grid.GridSizeF <= 64) RenderGrid(64f, General.Colors.Grid64, gridplotter);
					}
					
				}
				else
				{
					Vector2D tl = new Vector2D(General.Map.Config.LeftBoundary, General.Map.Config.TopBoundary).GetTransformed(translatex, translatey, scale, -scale);
					Vector2D rb = new Vector2D(General.Map.Config.RightBoundary, General.Map.Config.BottomBoundary).GetTransformed(translatex, translatey, scale, -scale);
					PixelColor g = General.Colors.Grid64;
					gridplotter.DrawGridLineH((int)tl.y, (int)tl.x, (int)rb.x, ref g);
					gridplotter.DrawGridLineH((int)rb.y, (int)tl.x, (int)rb.x, ref g);
					gridplotter.DrawGridLineV((int)tl.x, (int)tl.y, (int)rb.y, ref g);
					gridplotter.DrawGridLineV((int)rb.x, (int)tl.y, (int)rb.y, ref g);
				}

				if(drawmapcenter)
				{
					Vector2D center = new Vector2D(0, 0).GetTransformed(translatex, translatey, scale, -scale);
					int cx = (int)center.x;
					int cy = (int)center.y;
					PixelColor c = General.Colors.Highlight;
					gridplotter.DrawLineSolid(cx, cy + MAP_CENTER_SIZE, cx, cy - MAP_CENTER_SIZE, ref c);
					gridplotter.DrawLineSolid(cx - MAP_CENTER_SIZE, cy, cx + MAP_CENTER_SIZE, cy, ref c);
				}

                gridplotter.DrawContents(graphics);
				lastgridscale = scale;
				lastgridsize = (float)General.Map.Grid.GridSizeF;
				lastgridx = offsetx;
				lastgridy = offsety;
				lastdrawmapcenter = drawmapcenter;
			}
		}
		
		private void RenderGridTransformed(double size, double angle, double originx, double originy, PixelColor c, Plotter gridplotter)
		{
            uint mask = 0x55555555;

			if(!General.Settings.DynamicGridSize && size * scale <= 6f)
				do { size *= 2; } while(size * scale <= 6f);
			double sizeinv = 1f / size;

			if (double.IsInfinity(size) || size < 1e-10)
			{
				return;
			}

			Vector2D ltview = DisplayToMap(new Vector2D(0, 0));
			Vector2D rbview = DisplayToMap(new Vector2D(windowsize.Width, windowsize.Height));
			Vector2D mapsize = rbview - ltview;

			Vector2D ltbound = new Vector2D(General.Map.Config.LeftBoundary, General.Map.Config.TopBoundary);
			Vector2D rbbound = new Vector2D(General.Map.Config.RightBoundary, General.Map.Config.BottomBoundary);

			Vector2D tlb = ltbound.GetTransformed(translatex, translatey, scale, -scale);
			Vector2D rbb = rbbound.GetTransformed(translatex, translatey, scale, -scale);

			Vector2D center = GridSetup.SnappedToGrid(0.5f * (ltview + rbview), size, sizeinv, angle, originx, originy);

			Vector2D dx = new Vector2D(Math.Cos(angle), Math.Sin(angle));
			Vector2D dy = new Vector2D(-Math.Sin(angle), Math.Cos(angle));

			double maxextent = Math.Max(mapsize.x, mapsize.y);
			RectangleF bounds = new RectangleF((float)tlb.x, (float)tlb.y, (float)(rbb.x - tlb.x), (float)(rbb.y - tlb.y));
			bounds.Intersect(new RectangleF(0, 0, windowsize.Width, windowsize.Height));

			bool xminintersect = true, xmaxintersect = true, yminintersect = true, ymaxintersect = true;

			int num = 0;            
			while (xminintersect || xmaxintersect || yminintersect || ymaxintersect) {
				if (num > 1e6)
				{
					break;
				}

				Vector2D xminstart = center - num * size * dy;
				Vector2D xmaxstart = center + num * size * dy;
				Vector2D yminstart = center - num * size * dx;
				Vector2D ymaxstart = center + num * size * dx;

				Line2D xminscanline = new Line2D(xminstart - dx * maxextent, xminstart + dx * maxextent);
				Line2D xmaxscanline = new Line2D(xmaxstart - dx * maxextent, xmaxstart + dx * maxextent);
				Line2D yminscanline = new Line2D(yminstart - dy * maxextent, yminstart + dy * maxextent);
				Line2D ymaxscanline = new Line2D(ymaxstart - dy * maxextent, ymaxstart + dy * maxextent);

				Line2D xminplotline = xminscanline.GetTransformed(translatex, translatey, scale, -scale);
				Line2D xmaxplotline = xmaxscanline.GetTransformed(translatex, translatey, scale, -scale);
				Line2D yminplotline = yminscanline.GetTransformed(translatex, translatey, scale, -scale);
				Line2D ymaxplotline = ymaxscanline.GetTransformed(translatex, translatey, scale, -scale);
				xminplotline = Line2D.ClipToRectangle(xminplotline, bounds, out xminintersect);
				xmaxplotline = Line2D.ClipToRectangle(xmaxplotline, bounds, out xmaxintersect);
				yminplotline = Line2D.ClipToRectangle(yminplotline, bounds, out yminintersect);
				ymaxplotline = Line2D.ClipToRectangle(ymaxplotline, bounds, out ymaxintersect);

				if (xminintersect)
				{
					gridplotter.DrawLineSolid((int)xminplotline.v1.x, (int)Math.Round(xminplotline.v1.y + 0.499999), (int)xminplotline.v2.x, (int)Math.Round(xminplotline.v2.y + 0.499999), ref c, mask);
				}
				if (xmaxintersect)
				{
					gridplotter.DrawLineSolid((int)xmaxplotline.v1.x, (int)Math.Round(xmaxplotline.v1.y + 0.499999), (int)xmaxplotline.v2.x, (int)Math.Round(xmaxplotline.v2.y + 0.499999), ref c, mask);
				}
				if (yminintersect)
				{
					gridplotter.DrawLineSolid((int)yminplotline.v1.x, (int)Math.Round(yminplotline.v1.y + 0.499999), (int)yminplotline.v2.x, (int)Math.Round(yminplotline.v2.y + 0.499999), ref c, mask);
				}
				if (ymaxintersect)
				{
					gridplotter.DrawLineSolid((int)ymaxplotline.v1.x, (int)Math.Round(ymaxplotline.v1.y + 0.499999), (int)ymaxplotline.v2.x, (int)Math.Round(ymaxplotline.v2.y + 0.499999), ref c, mask);
				}

				num++;
			}
		}

		private void RenderGrid(float size, PixelColor c, Plotter gridplotter)
		{
			Vector2D pos = new Vector2D();

			if(!General.Settings.DynamicGridSize && size * scale <= 6f)
				do { size *= 2; } while(size * scale <= 6f);
			float sizeinv = 1f / size;

			Vector2D ltpos = DisplayToMap(new Vector2D(0, 0));
			Vector2D rbpos = DisplayToMap(new Vector2D(windowsize.Width, windowsize.Height));

			ltpos = GridSetup.SnappedToGrid(ltpos, size, sizeinv);
			rbpos = GridSetup.SnappedToGrid(rbpos, size, sizeinv);

			Vector2D tlb = new Vector2D(General.Map.Config.LeftBoundary, General.Map.Config.TopBoundary).GetTransformed(translatex, translatey, scale, -scale);
			Vector2D rbb = new Vector2D(General.Map.Config.RightBoundary, General.Map.Config.BottomBoundary).GetTransformed(translatex, translatey, scale, -scale);

			float ystart = (float)(rbpos.y > General.Map.Config.BottomBoundary ? rbpos.y : General.Map.Config.BottomBoundary);
			float yend = (float)(ltpos.y < General.Map.Config.TopBoundary ? ltpos.y : General.Map.Config.TopBoundary);

			for(float y = ystart; y < yend + size; y += size) 
			{
				if(y > General.Map.Config.TopBoundary) y = General.Map.Config.TopBoundary;
				else if(y < General.Map.Config.BottomBoundary) y = General.Map.Config.BottomBoundary;

				float from = (float)(tlb.x < 0 ? 0 : tlb.x);
				float to = (float)(rbb.x > windowsize.Width ? windowsize.Width : rbb.x);

				pos.y = y;
				pos = pos.GetTransformed(translatex, translatey, scale, -scale);

                gridplotter.DrawGridLineH((int)Math.Round(pos.y + 0.49999f), (int)from, (int)to, ref c);
            }

			float xstart = (float)(ltpos.x > General.Map.Config.LeftBoundary ? ltpos.x : General.Map.Config.LeftBoundary);
			float xend = (float)(rbpos.x < General.Map.Config.RightBoundary ? rbpos.x : General.Map.Config.RightBoundary);

			for(float x = xstart; x < xend + size; x += size) 
			{
				if(x > General.Map.Config.RightBoundary) x = General.Map.Config.RightBoundary;
				else if(x < General.Map.Config.LeftBoundary) x = General.Map.Config.LeftBoundary;

				float from = (float)(tlb.y < 0 ? 0 : tlb.y);
				float to = (float)(rbb.y > windowsize.Height ? windowsize.Height : rbb.y);

				pos.x = x;
				pos = pos.GetTransformed(translatex, translatey, scale, -scale);

                gridplotter.DrawGridLineV((int)pos.x, (int)Math.Round(from + 0.49999f), (int)Math.Round(to + 0.49999f), ref c);
            }
		}

		internal void GridVisibilityChanged()
		{
			lastgridscale = -1;
		}

		#endregion

		#region ================== Things

		private bool CreateThingBoxVerts(Thing t, FlatVertex[] verts, List<Line3D> bboxes, Dictionary<Thing, Vector3D> thingsByPosition, int offset, PixelColor c, byte bboxalpha)
		{
			if(!General.Settings.FixedThingsScale && t.Size * scale < MINIMUM_THING_RADIUS) return false;

			float circlesize, bboxsize;

			if(t.FixedSize && scale > 1.0f)
			{
				circlesize = t.Size;
				bboxsize = -1;
			}
			else if(General.Settings.FixedThingsScale)
			{
				circlesize = FIXED_THING_SIZE;
				bboxsize = t.Size * scale;
			}
			else
			{
				circlesize = t.Size * scale;
				bboxsize = -1;
			}

			float screensize = (bboxsize > 0 ? bboxsize : circlesize);
			
			Vector2D screenpos = ((Vector2D)t.Position).GetTransformed(translatex, translatey, scale, -scale);
			
			if(((screenpos.x + screensize) <= 0.0f) || ((screenpos.x - screensize) >= windowsize.Width) ||
			   ((screenpos.y + screensize) <= 0.0f) || ((screenpos.y - screensize) >= windowsize.Height))
				return false;

			int color = c.ToInt();

			verts[offset].x = (float)screenpos.x - circlesize;
			verts[offset].y = (float)screenpos.y - circlesize;
			verts[offset].c = color;
			verts[offset].u = 0f;
			verts[offset].v = 0f;
			offset++;
			verts[offset].x = (float)screenpos.x + circlesize;
			verts[offset].y = (float)screenpos.y - circlesize;
			verts[offset].c = color;
			verts[offset].u = 0.5f;
			verts[offset].v = 0f;
			offset++;
			verts[offset].x = (float)screenpos.x - circlesize;
			verts[offset].y = (float)screenpos.y + circlesize;
			verts[offset].c = color;
			verts[offset].u = 0f;
			verts[offset].v = 1f;
			offset++;
			verts[offset] = verts[offset - 2];
			offset++;
			verts[offset] = verts[offset - 2];
			offset++;
			verts[offset].x = (float)screenpos.x + circlesize;
			verts[offset].y = (float)screenpos.y + circlesize;
			verts[offset].c = color;
			verts[offset].u = 0.5f;
			verts[offset].v = 1f;

			thingsByPosition.Add(t, screenpos);

			if(bboxsize > 0)
			{
				PixelColor boxcolor = c.WithAlpha(bboxalpha);

				Vector2D tl = new Vector2D(screenpos.x - bboxsize, screenpos.y - bboxsize);
				Vector2D tr = new Vector2D(screenpos.x + bboxsize, screenpos.y - bboxsize);
				Vector2D bl = new Vector2D(screenpos.x - bboxsize, screenpos.y + bboxsize);
				Vector2D br = new Vector2D(screenpos.x + bboxsize, screenpos.y + bboxsize);

				bboxes.Add(new Line3D(tl, tr, boxcolor, false));
				bboxes.Add(new Line3D(tr, br, boxcolor, false));
				bboxes.Add(new Line3D(bl, br, boxcolor, false));
				bboxes.Add(new Line3D(tl, bl, boxcolor, false));
			}

			return true;
		}

		private void CreateThingArrowVerts(Thing t, FlatVertex[] verts, Vector3D screenpos, int offset) 
		{
			float arrowsize;
			if(t.FixedSize && scale > 1.0f)
				arrowsize = t.Size * THING_ARROW_SIZE;
			else if(General.Settings.FixedThingsScale)
				arrowsize = FIXED_THING_SIZE * THING_ARROW_SIZE;
			else
				arrowsize = t.Size * scale * THING_ARROW_SIZE;

			float sinarrowsize = (float)Math.Sin(t.Angle + Angle2D.PI * 0.25f) * arrowsize;
			float cosarrowsize = (float)Math.Cos(t.Angle + Angle2D.PI * 0.25f) * arrowsize;

			float ut, ub, ul, ur;
			if(screenpos.z < 0)
			{
				ul = 0.625f;
				ur = 0.874f;
				ut = -0.039f;
				ub = 0.46f;
			}
			else
			{
				ul = 0.501f;
				ur = 0.999f;
				ut = 0.001f;
				ub = 0.999f;
			}

			verts[offset].x = (float)screenpos.x + sinarrowsize;
			verts[offset].y = (float)screenpos.y + cosarrowsize;
			verts[offset].c = -1;
			verts[offset].u = ul;
			verts[offset].v = ut;
			offset++;
			verts[offset].x = (float)screenpos.x - cosarrowsize;
			verts[offset].y = (float)screenpos.y + sinarrowsize;
			verts[offset].c = -1;
			verts[offset].u = ur;
			verts[offset].v = ut;
			offset++;
			verts[offset].x = (float)screenpos.x + cosarrowsize;
			verts[offset].y = (float)screenpos.y - sinarrowsize;
			verts[offset].c = -1;
			verts[offset].u = ul;
			verts[offset].v = ub;
			offset++;
			verts[offset] = verts[offset - 2];
			offset++;
			verts[offset] = verts[offset - 2];
			offset++;
			verts[offset].x = (float)screenpos.x - sinarrowsize;
			verts[offset].y = (float)screenpos.y - cosarrowsize;
			verts[offset].c = -1;
			verts[offset].u = ur;
			verts[offset].v = ub;
		}

		private static void CreateThingSpriteVerts(Vector2D screenpos, float width, float height, FlatVertex[] verts, int offset, int color, bool mirror)
		{
			float ul = (mirror ? 1f : 0f);
			float ur = (mirror ? 0f : 1f);
			
			verts[offset].x = (float)screenpos.x - width;
			verts[offset].y = (float)screenpos.y - height;
			verts[offset].c = color;
			verts[offset].u = ul;
			verts[offset].v = 0;
			offset++;
			verts[offset].x = (float)screenpos.x + width;
			verts[offset].y = (float)screenpos.y - height;
			verts[offset].c = color;
			verts[offset].u = ur;
			verts[offset].v = 0;
			offset++;
			verts[offset].x = (float)screenpos.x - width;
			verts[offset].y = (float)screenpos.y + height;
			verts[offset].c = color;
			verts[offset].u = ul;
			verts[offset].v = 1;
			offset++;
			verts[offset] = verts[offset - 2];
			offset++;
			verts[offset] = verts[offset - 2];
			offset++;
			verts[offset].x = (float)screenpos.x + width;
			verts[offset].y = (float)screenpos.y + height;
			verts[offset].c = color;
			verts[offset].u = ur;
			verts[offset].v = 1;
		}

		private void RenderSRB2CoronaSprites(Dictionary<Thing, Vector3D> thingsbyposition, float alpha, FlatVertex[] verts)
		{
			if(thingsbyposition.Count == 0) return;

			ImageData corona = null;
			int count = 0;
			foreach(Thing thing in thingsbyposition.Keys)
				if(thing.HasSRB2CoronaPreview) count++;
			if(count == 0) return;

			corona = General.Map.Data.GetSpriteImage("FLAMM0");
			if(corona == null || corona is UnknownImage) return;
			if(!corona.IsImageLoaded && !corona.LoadFailed) corona.RequestPriorityLoad();
			if(!corona.IsImageLoaded) return;

			graphics.SetTexture(corona.Texture);
			graphics.SetShader(ShaderName.things2d_sprite);
			SetThings2DSettings(alpha * 0.4f);

			int buffercount = 0;
			foreach(KeyValuePair<Thing, Vector3D> entry in thingsbyposition)
			{
				Thing thing = entry.Key;
				if(!thing.HasSRB2CoronaPreview) continue;

				float coronascale = thing.SRB2CoronaScale * scale;
				float halfwidth = corona.ScaledWidth * 0.5f * coronascale;
				float halfheight = corona.ScaledHeight * 0.5f * coronascale;
				CreateThingSpriteVerts(entry.Value, halfwidth, halfheight, verts, buffercount * 6, 0x00FFFFFF, false);
				buffercount++;

				if(buffercount == THING_BUFFER_SIZE)
				{
					graphics.SetBufferSubdata(thingsvertices, verts, buffercount * 6);
					graphics.Draw(PrimitiveType.TriangleList, 0, buffercount * 2);
					buffercount = 0;
				}
			}

			if(buffercount > 0)
			{
				graphics.SetBufferSubdata(thingsvertices, verts, buffercount * 6);
				graphics.Draw(PrimitiveType.TriangleList, 0, buffercount * 2);
			}

			SetThings2DSettings(alpha);
		}
		
		private void RenderThingsBatch(ICollection<Thing> things, float alpha, bool fixedcolor, PixelColor c)
		{
			if(things.Count > 0)
			{
				bool isthingsmode = (General.Editing.Mode.GetType().Name == "ThingsMode");
				
				graphics.SetCullMode(Cull.None);
				graphics.SetZEnable(false);
				graphics.SetAlphaBlendEnable(true);
				graphics.SetSourceBlend(Blend.SourceAlpha);
				graphics.SetDestinationBlend(Blend.InverseSourceAlpha);
				graphics.SetAlphaTestEnable(false);
				graphics.SetVertexBuffer(thingsvertices);
				
				graphics.SetTexture(General.Map.Data.ThingTexture.Texture);
				SetWorldTransformation(false);
                graphics.SetShader(ShaderName.things2d_thing);
				SetThings2DSettings(alpha);
				
				int locksize = (things.Count > THING_BUFFER_SIZE) ? THING_BUFFER_SIZE : things.Count;
				FlatVertex[] verts = thingvertexdata;
				List<Line3D> bboxes = new List<Line3D>(locksize);

				Dictionary<int, List<Thing>> thingsByType = new Dictionary<int, List<Thing>>();
				Dictionary<int, List<Thing>> modelsByType = new Dictionary<int, List<Thing>>();
				Dictionary<Thing, Vector3D> thingsByPosition = new Dictionary<Thing, Vector3D>();

				int buffercount = 0;
				int totalcount = 0;
				foreach(Thing t in things)
				{
					if(!fixedcolor && t.Highlighted) continue;
					
					if(t.RenderMode == ThingRenderMode.MODEL || t.RenderMode == ThingRenderMode.VOXEL) 
					{
						if(!modelsByType.ContainsKey(t.Type)) modelsByType.Add(t.Type, new List<Thing>());
						modelsByType[t.Type].Add(t);
					}
					
					PixelColor tc = fixedcolor ? c : DetermineThingColor(t);
					byte bboxalpha = (byte)(alpha * ((!fixedcolor && !t.Selected && isthingsmode) ? 128 : 255));
					if(CreateThingBoxVerts(t, verts, bboxes, thingsByPosition, buffercount * 6, tc, bboxalpha))
					{
						buffercount++;

						if(!thingsByType.ContainsKey(t.Type)) thingsByType.Add(t.Type, new List<Thing>());
						thingsByType[t.Type].Add(t);
					}
					
					totalcount++;
					
					if(buffercount == locksize)
					{
                        graphics.SetBufferSubdata(thingsvertices, verts, buffercount * 6);
						
						graphics.Draw(PrimitiveType.TriangleList, 0, buffercount * 2);
						buffercount = 0;
						
						locksize = ((things.Count - totalcount) > THING_BUFFER_SIZE) ? THING_BUFFER_SIZE : (things.Count - totalcount);
					}
				}

				if(buffercount > 0) graphics.SetBufferSubdata(thingsvertices, verts, buffercount * 6);
				
				if(buffercount > 0)
					graphics.Draw(PrimitiveType.TriangleList, 0, buffercount * 2);

				int selectionColor = General.Colors.Selection.ToInt();
                graphics.SetShader(ShaderName.things2d_sprite);

				foreach(KeyValuePair<int, List<Thing>> group in thingsByType)
				{
					if((group.Value[0].RenderMode == ThingRenderMode.MODEL || group.Value[0].RenderMode == ThingRenderMode.VOXEL)
						&& (General.Settings.GZDrawModelsMode == ModelRenderMode.ALL)) continue;
					
					ThingTypeInfo info = General.Map.Data.GetThingInfo(group.Key);

					if(info.Sprite.Length == 0) continue;

					Dictionary<int, List<Thing>> thingsbyangle = new Dictionary<int, List<Thing>>(Math.Min(info.SpriteFrame.Length, group.Value.Count));
					bool sixteenangles = info.SpriteFrame.Length == 16;
					if(info.SpriteFrame.Length == 8 || sixteenangles)
					{
						foreach(Thing t in group.Value)
						{
							int angle = -t.AngleDoom + 270;
							int spriteangle = sixteenangles ? SpriteFrameInfo.GetSixteenAngleIndex(angle) : General.ClampAngle(angle) / 45;

							if(!thingsbyangle.ContainsKey(spriteangle)) thingsbyangle.Add(spriteangle, new List<Thing>());
							thingsbyangle[spriteangle].Add(t);
						}
					}
					else
					{
						thingsbyangle[0] = group.Value;
					}

					foreach(KeyValuePair<int, List<Thing>> framegroup in thingsbyangle)
					{
						SpriteFrameInfo sfi = info.SpriteFrame[framegroup.Key];
						ImageData sprite = General.Map.Data.GetSpriteImage(sfi.Sprite);
						if(sprite == null) continue;

						graphics.SetTexture(sprite.Texture);

						locksize = (framegroup.Value.Count > THING_BUFFER_SIZE) ? THING_BUFFER_SIZE : framegroup.Value.Count;

						buffercount = 0;
						totalcount = 0;

						foreach(Thing t in framegroup.Value)
						{
							if((t.RenderMode == ThingRenderMode.MODEL || t.RenderMode == ThingRenderMode.VOXEL)
								&& ((General.Settings.GZDrawModelsMode == ModelRenderMode.SELECTION && t.Selected) || (General.Settings.GZDrawModelsMode == ModelRenderMode.ACTIVE_THINGS_FILTER && alpha == 1.0f)))
								continue;

							bool forcespriterendering;
							float spritewidth, spriteheight, spritescale;

							if(t.FixedSize && scale > 1.0f)
							{
								spritescale = 1.0f;
								forcespriterendering = true;
							}
							else if(General.Settings.FixedThingsScale)
							{
								spritescale = FIXED_THING_SIZE / t.Size;
								forcespriterendering = true;
							}
							else
							{
								spritescale = scale;
								forcespriterendering = false;
							}

							if(sprite.Width > sprite.Height)
							{
								spritewidth = (t.Size - THING_SPRITE_SHRINK) * spritescale;
								spriteheight = spritewidth * ((float)sprite.Height / sprite.Width);
							}
							else if(sprite.Width < sprite.Height)
							{
								spriteheight = (t.Size - THING_SPRITE_SHRINK) * spritescale;
								spritewidth = spriteheight * ((float)sprite.Width / sprite.Height);
							}
							else
							{
								spritewidth = (t.Size - THING_SPRITE_SHRINK) * spritescale;
								spriteheight = spritewidth;
							}

							float spritesize = Math.Max(spritewidth, spriteheight);

							if(!forcespriterendering && spritesize < MINIMUM_SPRITE_RADIUS)
							{
								Vector3D v = thingsByPosition[t];
								v.z = -1;
								thingsByPosition[t] = v;

								continue;
							}

							CreateThingSpriteVerts(thingsByPosition[t], spritewidth, spriteheight, verts, buffercount * 6, (t.Selected ? selectionColor : 0xFFFFFF), sfi.Mirror);
							buffercount++;
							totalcount++;

							if(buffercount == locksize)
							{
                                graphics.SetBufferSubdata(thingsvertices, verts, buffercount * 6);

								graphics.Draw(PrimitiveType.TriangleList, 0, buffercount * 2);

								buffercount = 0;

								locksize = ((framegroup.Value.Count - totalcount) > THING_BUFFER_SIZE) ? THING_BUFFER_SIZE : (framegroup.Value.Count - totalcount);
							}
						}

						if(buffercount > 0)
						{
							graphics.SetBufferSubdata(thingsvertices, verts, buffercount * 6);
							graphics.Draw(PrimitiveType.TriangleList, 0, buffercount * 2);
						}
					}
				}

				RenderSRB2CoronaSprites(thingsByPosition, alpha, verts);

				graphics.SetTexture(General.Map.Data.ThingTexture.Texture);
                graphics.SetShader(ShaderName.things2d_thing);

				locksize = (thingsByPosition.Count > THING_BUFFER_SIZE) ? THING_BUFFER_SIZE : thingsByPosition.Count;

				buffercount = 0;
				totalcount = 0;

				foreach(KeyValuePair<Thing, Vector3D> group in thingsByPosition) 
				{
					if(!group.Key.IsDirectional) continue;

					CreateThingArrowVerts(group.Key, verts, group.Value, buffercount * 6);
					buffercount++;
					totalcount++;

					if(buffercount == locksize) 
					{
                        graphics.SetBufferSubdata(thingsvertices, verts, buffercount * 6);

						graphics.Draw(PrimitiveType.TriangleList, 0, buffercount * 2);
						buffercount = 0;

						locksize = ((thingsByPosition.Count - totalcount) > THING_BUFFER_SIZE) ? THING_BUFFER_SIZE : (thingsByPosition.Count - totalcount);
					}
				}

				if(buffercount > 0) graphics.SetBufferSubdata(thingsvertices, verts, buffercount * 6);

				if(buffercount > 0) 
					graphics.Draw(PrimitiveType.TriangleList, 0, buffercount * 2);

				if(General.Settings.GZDrawModelsMode != ModelRenderMode.NONE) 
				{
					graphics.SetAlphaBlendEnable(false);
					graphics.SetFillMode(FillMode.Wireframe);

                    graphics.SetShader(ShaderName.things2d_fill);

					Color4 cSelection = General.Colors.Selection.ToColorValue();
					Color4 cWire = ((c.ToInt() == General.Colors.Highlight.ToInt()) ? General.Colors.Highlight.ToColorValue() : General.Colors.ModelWireframe.ToColorValue());

					cSelection.Alpha = ((alpha < 1.0f) ? alpha * 0.25f : 0.6f);
					cWire.Alpha = cSelection.Alpha;

					Matrix viewscale = Matrix.Scaling(scale, -scale, 0.0f);

					foreach(KeyValuePair<int, List<Thing>> group in modelsByType)
					{
						ModelData mde = General.Map.Data.ModeldefEntries[group.Key];
						foreach(Thing t in group.Value) 
						{
							if((General.Settings.GZDrawModelsMode == ModelRenderMode.SELECTION && !t.Selected) || (General.Settings.GZDrawModelsMode == ModelRenderMode.ACTIVE_THINGS_FILTER && alpha < 1.0f)) continue;
							Vector2D screenpos = ((Vector2D)t.Position).GetTransformed(translatex, translatey, scale, -scale);
							double objectscale = t.GetEffectiveObjectScale();
							double modelScale = scale * t.ActorScale.Width * t.ScaleX * objectscale;

							if(((screenpos.x + mde.Model.Radius * modelScale) <= 0.0f) || ((screenpos.x - mde.Model.Radius * modelScale) >= windowsize.Width) ||
							((screenpos.y + mde.Model.Radius * modelScale) <= 0.0f) || ((screenpos.y - mde.Model.Radius * modelScale) >= windowsize.Height))
								continue;

							graphics.SetUniform(UniformName.FillColor, (t.Selected ? cSelection : cWire));

							double sx = t.ScaleX * t.ActorScale.Width * objectscale;
							double sy = t.ScaleY * t.ActorScale.Height * objectscale;
							
							Matrix modelscale = Matrix.Scaling((float)sx, (float)sx, (float)sy);
							Matrix rotation = Matrix.RotationY((float)-t.RollRad) * Matrix.RotationX((float)-t.PitchRad) * Matrix.RotationZ((float)t.Angle);
							Matrix position = Matrix.Translation((float)screenpos.x, (float)screenpos.y, 0.0f);
							Matrix world;

							if (mde.UseRotationCenter)
								world = mde.Transform * modelscale * Matrix.Translation(-mde.RotationCenter) * rotation * Matrix.Translation(mde.RotationCenter) * viewscale * position;
							else
								world = mde.Transform * modelscale * rotation * viewscale * position;

							SetThings2DTransformSettings(world);

							foreach(Mesh mesh in mde.Model.Meshes) mesh.Draw(graphics);
						}
					}

					graphics.SetFillMode(FillMode.Solid);
				}

				RenderArrows(bboxes, false, true);
			}
		}
		
		public void RenderThing(Thing t, PixelColor c, float alpha)
		{
			List<Thing> things = new List<Thing>(1);
			things.Add(t);
			RenderThingsBatch(things, alpha, true, c);
		}
		
		public void RenderThingSet(ICollection<Thing> things, float alpha)
		{
			RenderThingsBatch(things, alpha, false, new PixelColor());
			RenderSRB2Extras();
		}

		public void RenderSRB2Extras()
		{
			RenderArrows(LinksCollector.GetSRB2Lines(), true, false);
		}

		public void RenderThingSet(ICollection<Thing> things, PixelColor c, float alpha)
		{
			RenderThingsBatch(things, alpha, false, c);
		}


		#endregion

		#region ================== Surface

		public void RedrawSurface()
		{
			if(renderlayer != RenderLayers.None) return;
			renderlayer = RenderLayers.Surface;

            if (windowsize.Width != graphics.RenderTarget.ClientSize.Width || windowsize.Height != graphics.RenderTarget.ClientSize.Height)
                CreateRendertargets();

			if(surfacetex != null)
			{
                graphics.StartRendering(true, General.Colors.Background.WithAlpha(0).ToColorValue(), surfacetex, false);

				UpdateTransformations();

				graphics.SetCullMode(Cull.None);
				graphics.SetZEnable(false);
				graphics.SetAlphaBlendEnable(false);
				graphics.SetAlphaTestEnable(false);
				graphics.SetUniform(UniformName.desaturation, 0.0f);
				SetWorldTransformation(true);
				SetDisplay2DSettings(1f, 1f, 0f, 1f, General.Settings.ClassicBilinear);

				if(scale < 1.0f && viewmode != ViewMode.Brightness)
				{
					graphics.SetSamplerFilter(TextureFilter.Linear,
						General.Settings.ClassicBilinear ? TextureFilter.Linear : TextureFilter.Nearest,
						MipmapFilter.Linear, 0.0f);
				}
					
				switch(viewmode)
				{
					case ViewMode.Brightness:
						surfaces.RenderSectorBrightness(yviewport, present.SkipHiddenSectors);
						surfaces.RenderSectorSurfaces(graphics);
						break;
							
					case ViewMode.FloorTextures:
						surfaces.RenderSectorFloors(yviewport, present.SkipHiddenSectors);
						surfaces.RenderSectorSurfaces(graphics);
						break;
							
					case ViewMode.CeilingTextures:
						surfaces.RenderSectorCeilings(yviewport, present.SkipHiddenSectors);
						surfaces.RenderSectorSurfaces(graphics);
						break;
				}
			}
			
			Finish();
		}

		#endregion

		#region ================== Overlay

		public void RenderGeometry(FlatVertex[] vertices, ImageData texture, bool transformcoords)
		{
			if(vertices.Length > 0)
			{
				Texture t;
				
				if(texture != null)
				{
					t = texture.Texture;
				}
				else
				{
					t = General.Map.Data.WhiteTexture.Texture;
				}

				graphics.SetCullMode(Cull.None);
				graphics.SetZEnable(false);
				graphics.SetAlphaBlendEnable(false);
				graphics.SetAlphaTestEnable(false);
                graphics.SetShader(ShaderName.display2d_normal);
				graphics.SetTexture(t);
				SetWorldTransformation(transformcoords);
				SetDisplay2DSettings(1f, 1f, 0f, 1f, General.Settings.ClassicBilinear);
				
				graphics.Draw(PrimitiveType.TriangleList, 0, vertices.Length / 3, vertices);
			}
		}

		public void RenderHighlight(FlatVertex[] vertices, int color) 
		{
			if(vertices.Length < 3) return;

			graphics.SetCullMode(Cull.None);
			graphics.SetZEnable(false);
			graphics.SetAlphaBlendEnable(false);
			graphics.SetAlphaTestEnable(false);

            SetWorldTransformation(true);
			graphics.SetUniform(UniformName.FillColor, new Color4(color));
			SetThings2DSettings(1.0f);

            graphics.SetShader(ShaderName.things2d_fill);
			graphics.Draw(PrimitiveType.TriangleList, 0, vertices.Length / 3, vertices);
		}

		[Obsolete("Method is deprecated, please use RenderText(ITextLabel label) method instead.")]
		public void RenderText(TextLabel label){ RenderText((ITextLabel)label); }

		public void RenderText(ITextLabel label)
		{
			label.Update(graphics, translatex, translatey, scale, -scale);
			if(label.SkipRendering) return;
			
			graphics.SetCullMode(Cull.None);
			graphics.SetZEnable(false);
			graphics.SetAlphaBlendEnable(true);
			graphics.SetAlphaTestEnable(false);
            graphics.SetShader(ShaderName.display2d_normal);
			graphics.SetTexture(label.Texture);
			SetWorldTransformation(false);
			SetDisplay2DSettings(1f, 1f, 0f, 1f, false);
			graphics.SetVertexBuffer(label.VertexBuffer);

			graphics.Draw(PrimitiveType.TriangleStrip, 0, 2);
		}

		public void RenderText(IList<ITextLabel> labels)
		{
			int skipped = 0;
			foreach(ITextLabel label in labels)
			{
				label.Update(graphics, translatex, translatey, scale, -scale);
				if(label.SkipRendering) skipped++;
			}

			if(labels.Count == skipped) return;
			
			graphics.SetCullMode(Cull.None);
			graphics.SetZEnable(false);
			graphics.SetAlphaBlendEnable(true);
			graphics.SetAlphaTestEnable(false);
            SetWorldTransformation(false);
            graphics.SetShader(ShaderName.display2d_normal);
			SetDisplay2DSettings(1f, 1f, 0f, 1f, false);
			
			foreach(ITextLabel label in labels)
			{
				if(!label.SkipRendering)
				{
					graphics.SetTexture(label.Texture);
					graphics.SetVertexBuffer(label.VertexBuffer);

					graphics.Draw(PrimitiveType.TriangleStrip, 0, 2);
				}
			}
		}
		
		public void RenderRectangle(RectangleF rect, float bordersize, PixelColor c, bool transformrect)
		{
			FlatQuad[] quads = new FlatQuad[4];
			
			
			Vector2D lt = new Vector2D(rect.Left, rect.Top);
			Vector2D rb = new Vector2D(rect.Right, rect.Bottom);
			if(transformrect)
			{
				lt = lt.GetTransformed(translatex, translatey, scale, -scale);
				rb = rb.GetTransformed(translatex, translatey, scale, -scale);
			}
			
			quads[0] = new FlatQuad(PrimitiveType.TriangleStrip, (float)lt.x, (float)lt.y, (float)rb.x, (float)lt.y - bordersize);
			quads[1] = new FlatQuad(PrimitiveType.TriangleStrip, (float)lt.x, (float)rb.y + bordersize, (float)rb.x, (float)rb.y);
			quads[2] = new FlatQuad(PrimitiveType.TriangleStrip, (float)lt.x, (float)lt.y - bordersize, (float)lt.x + bordersize, (float)rb.y + bordersize);
			quads[3] = new FlatQuad(PrimitiveType.TriangleStrip, (float)rb.x - bordersize, (float)lt.y - bordersize, (float)rb.x, (float)rb.y + bordersize);
			quads[0].SetColors(c.ToInt());
			quads[1].SetColors(c.ToInt());
			quads[2].SetColors(c.ToInt());
			quads[3].SetColors(c.ToInt());
			
			graphics.SetCullMode(Cull.None);
			graphics.SetZEnable(false);
			graphics.SetAlphaBlendEnable(false);
			graphics.SetAlphaTestEnable(false);
            SetWorldTransformation(false);
            graphics.SetShader(ShaderName.display2d_normal);
			graphics.SetTexture(General.Map.Data.WhiteTexture.Texture);
			SetDisplay2DSettings(1f, 1f, 0f, 1f, General.Settings.ClassicBilinear);
			
			quads[0].Render(graphics);
			quads[1].Render(graphics);
			quads[2].Render(graphics);
			quads[3].Render(graphics);
		}

		public void RenderRectangleFilled(RectangleF rect, PixelColor c, bool transformrect)
		{
			Vector2D lt = new Vector2D(rect.Left, rect.Top);
			Vector2D rb = new Vector2D(rect.Right, rect.Bottom);
			if(transformrect)
			{
				lt = lt.GetTransformed(translatex, translatey, scale, -scale);
				rb = rb.GetTransformed(translatex, translatey, scale, -scale);
			}

			FlatQuad quad = new FlatQuad(PrimitiveType.TriangleStrip, (float)lt.x, (float)lt.y, (float)rb.x, (float)rb.y);
			quad.SetColors(c.ToInt());
			
			graphics.SetCullMode(Cull.None);
			graphics.SetZEnable(false);
			graphics.SetAlphaBlendEnable(false);
			graphics.SetAlphaTestEnable(false);
            SetWorldTransformation(false);
            graphics.SetShader(ShaderName.display2d_normal);
			graphics.SetTexture(General.Map.Data.WhiteTexture.Texture);
			SetDisplay2DSettings(1f, 1f, 0f, 1f, General.Settings.ClassicBilinear);

			quad.Render(graphics);
		}

		public void RenderRectangleFilled(RectangleF rect, PixelColor c, bool transformrect, ImageData texture)
		{
			Vector2D lt = new Vector2D(rect.Left, rect.Top);
			Vector2D rb = new Vector2D(rect.Right, rect.Bottom);
			if(transformrect)
			{
				lt = lt.GetTransformed(translatex, translatey, scale, -scale);
				rb = rb.GetTransformed(translatex, translatey, scale, -scale);
			}

			FlatQuad quad = new FlatQuad(PrimitiveType.TriangleStrip, (float)lt.x, (float)lt.y, (float)rb.x, (float)rb.y);
			quad.SetColors(c.ToInt());

			graphics.SetCullMode(Cull.None);
			graphics.SetZEnable(false);
			graphics.SetAlphaBlendEnable(false);
			graphics.SetAlphaTestEnable(false);
            SetWorldTransformation(false);
            graphics.SetShader(ShaderName.display2d_normal);
			graphics.SetTexture(texture.Texture);
			SetDisplay2DSettings(1f, 1f, 0f, 1f, General.Settings.ClassicBilinear);

			quad.Render(graphics);
		}

		public void RenderArrows(ICollection<Line3D> lines) { RenderArrows(lines, true, true); }
		public void RenderArrows(ICollection<Line3D> lines, bool transformcoords, bool sizecheck) 
		{
			if(lines.Count == 0) return;
			int pointscount = 0;

			foreach(Line3D line in lines)
			{
				if(transformcoords)
				{
					line.Start2D = ((Vector2D)line.Start).GetTransformed(translatex, translatey, scale, -scale);
					line.End2D = ((Vector2D)line.End).GetTransformed(translatex, translatey, scale, -scale);
				}

				float maxx = (float)Math.Max(line.Start2D.x, line.End2D.x);
				float minx = (float)Math.Min(line.Start2D.x, line.End2D.x);
				float maxy = (float)Math.Max(line.Start2D.y, line.End2D.y);
				float miny = (float)Math.Min(line.Start2D.y, line.End2D.y);

				if(((line.End2D - line.Start2D).GetLengthSq() < MINIMUM_SPRITE_RADIUS && sizecheck) || ((maxx <= 0.0f && sizecheck) || (minx >= windowsize.Width) || (maxy <= 0.0f && sizecheck) || (miny >= windowsize.Height)))
				{
					line.SkipRendering = true;
				}
				else
				{
					pointscount += (line.RenderArrowhead ? 6 : 2);
					line.SkipRendering = false;
				}
			}

			if(pointscount < 2) return;

			FlatVertex[] verts = new FlatVertex[pointscount];
			float scaler = 16f / scale;

			pointscount = 0;
			foreach(Line3D line in lines)
			{
				if(line.SkipRendering) continue;
				int color = line.Color.ToInt();

				verts[pointscount].x = (float)line.Start2D.x;
				verts[pointscount].y = (float)line.Start2D.y;
				verts[pointscount].c = color;
				pointscount++;

				verts[pointscount].x = (float)line.End2D.x;
				verts[pointscount].y = (float)line.End2D.y;
				verts[pointscount].c = color;
				pointscount++;

				if(line.RenderArrowhead)
				{
					double angle = line.GetAngle();
					Vector2D a1 = new Vector2D(line.End.x - scaler * Math.Sin(angle - 0.46f), line.End.y + scaler * Math.Cos(angle - 0.46f)).GetTransformed(translatex, translatey, scale, -scale);
					Vector2D a2 = new Vector2D(line.End.x - scaler * Math.Sin(angle + 0.46f), line.End.y + scaler * Math.Cos(angle + 0.46f)).GetTransformed(translatex, translatey, scale, -scale);
					
					verts[pointscount] = verts[pointscount - 1];
					verts[pointscount + 1].x = (float)a1.x;
					verts[pointscount + 1].y = (float)a1.y;
					verts[pointscount + 1].c = color;

					verts[pointscount + 2] = verts[pointscount - 1];
					verts[pointscount + 3].x = (float)a2.x;
					verts[pointscount + 3].y = (float)a2.y;
					verts[pointscount + 3].c = color;

					pointscount += 4;
				}
			}

			VertexBuffer vb = new VertexBuffer();
			graphics.SetBufferData(vb, verts);

			graphics.SetCullMode(Cull.None);
			graphics.SetZEnable(false);
			graphics.SetAlphaBlendEnable(false);
			graphics.SetAlphaTestEnable(false);
            SetWorldTransformation(false);
            graphics.SetShader(ShaderName.display2d_normal);
			graphics.SetTexture(General.Map.Data.WhiteTexture.Texture);
			SetDisplay2DSettings(1f, 1f, 0f, 1f, General.Settings.ClassicBilinear);

			graphics.SetVertexBuffer(vb);
			graphics.Draw(PrimitiveType.LineList, 0, pointscount / 2);
			vb.Dispose();
		}

		public void RenderLine(Vector2D start, Vector2D end, float thickness, PixelColor c, bool transformcoords)
		{
			FlatVertex[] verts = new FlatVertex[4];
			
			if(transformcoords)
			{
				start = start.GetTransformed(translatex, translatey, scale, -scale);
				end = end.GetTransformed(translatex, translatey, scale, -scale);
			}

			Vector2D delta = end - start;
			Vector2D dn = delta.GetNormal() * thickness;
			
			verts[0].x = (float)(start.x - dn.x + dn.y);
			verts[0].y = (float)(start.y - dn.y - dn.x);
			verts[0].z = 0.0f;
			verts[0].c = c.ToInt();
			verts[1].x = (float)(start.x - dn.x - dn.y);
			verts[1].y = (float)(start.y - dn.y + dn.x);
			verts[1].z = 0.0f;
			verts[1].c = c.ToInt();
			verts[2].x = (float)(end.x + dn.x + dn.y);
			verts[2].y = (float)(end.y + dn.y - dn.x);
			verts[2].z = 0.0f;
			verts[2].c = c.ToInt();
			verts[3].x = (float)(end.x + dn.x - dn.y);
			verts[3].y = (float)(end.y + dn.y + dn.x);
			verts[3].z = 0.0f;
			verts[3].c = c.ToInt();
			
			graphics.SetCullMode(Cull.None);
			graphics.SetZEnable(false);
			graphics.SetAlphaBlendEnable(false);
			graphics.SetAlphaTestEnable(false);
            SetWorldTransformation(false);
            graphics.SetShader(ShaderName.display2d_normal);
			graphics.SetTexture(General.Map.Data.WhiteTexture.Texture);
			SetDisplay2DSettings(1f, 1f, 0f, 1f, General.Settings.ClassicBilinear);

			graphics.Draw(PrimitiveType.TriangleStrip, 0, 2, verts);
		}

		#endregion

		#region ================== Geometry

		public void PlotSector(Sector s, PixelColor c)
		{
			foreach(Sidedef sd in s.Sidedefs)
			{
				PlotLinedef(sd.Line, c);

				PlotVertex(sd.Line.Start, DetermineVertexColor(sd.Line.Start));
				PlotVertex(sd.Line.End, DetermineVertexColor(sd.Line.End));
			}
		}

		public void PlotSector(Sector s)
		{
			foreach(Sidedef sd in s.Sidedefs)
			{
				PlotLinedef(sd.Line, DetermineLinedefColor(sd.Line));

				PlotVertex(sd.Line.Start, DetermineVertexColor(sd.Line.Start));
				PlotVertex(sd.Line.End, DetermineVertexColor(sd.Line.End));
			}
		}

		public void PlotLine(Vector2D start, Vector2D end, PixelColor c) { PlotLine(start, end, c, 0.0625f); }
		public void PlotLine(Vector2D start, Vector2D end, PixelColor c, float lengthscaler)
		{
			Vector2D v1 = start.GetTransformed(translatex, translatey, scale, -scale);
			Vector2D v2 = end.GetTransformed(translatex, translatey, scale, -scale);
			
			if((v2 - v1).GetLengthSq() < linenormalsize * lengthscaler) return;

			plotter.DrawLineSolid((int)v1.x, TransformY((int)v1.y), (int)v2.x, TransformY((int)v2.y), ref c);
		}
		
        private Vector2D TransformY(Vector2D v)
        {
            return new Vector2D(v.x, TransformY(v.y));
        }

        private double TransformY(double y)
        {
            return windowsize.Height - y;
        }

		private int TransformY(int y)
		{
			return windowsize.Height - y;
		}

		private bool LineOutsideViewport(Vector2D v1, Vector2D v2)
		{
			double padding = Math.Max(vertexsize, linenormalsize) + 3.0;
			return (v1.x < -padding && v2.x < -padding)
				|| (v1.x > windowsize.Width + padding && v2.x > windowsize.Width + padding)
				|| (v1.y < -padding && v2.y < -padding)
				|| (v1.y > windowsize.Height + padding && v2.y > windowsize.Height + padding);
		}

		private bool PointOutsideViewport(Vector2D point)
		{
			double padding = vertexsize + 3.0;
			return point.x < -padding || point.x > windowsize.Width + padding
				|| point.y < -padding || point.y > windowsize.Height + padding;
		}

		public void PlotLinedef(Linedef l, PixelColor c)
		{
			Vector2D v1 = l.Start.Position.GetTransformed(translatex, translatey, scale, -scale);
			Vector2D v2 = l.End.Position.GetTransformed(translatex, translatey, scale, -scale);
			if(LineOutsideViewport(v1, v2)) return;

			double lengthsq = (v2 - v1).GetLengthSq();
			if(lengthsq < minlinelength) return;

			if(l.ExtraFloorFlag && General.Settings.GZMarkExtraFloors)
				plotter.DrawLine3DFloor((int)v1.x, TransformY((int)v1.y), (int)v2.x, TransformY((int)v2.y), ref c, General.Colors.ThreeDFloor);
			else
				plotter.DrawLineSolid((int)v1.x, TransformY((int)v1.y), (int)v2.x, TransformY((int)v2.y), ref c);

			if(lengthsq < minlinenormallength) return;

			double mx = (v2.x - v1.x) * 0.5f;
			double my = (v2.y - v1.y) * 0.5f;

			plotter.DrawLineSolid((int)(v1.x + mx), TransformY((int)(v1.y + my)),
								  (int)((v1.x + mx) - (my * l.LengthInv) * linenormalsize),
								  TransformY((int)((v1.y + my) + (mx * l.LengthInv) * linenormalsize)), ref c);
		}
		
		public void PlotLinedefSet(ICollection<Linedef> linedefs)
		{
			if (General.Settings.ParallelizedLinedefPlotting)
			{
				Parallel.ForEach(linedefs, l =>
				{
					Vector2D v1 = l.Start.Position.GetTransformed(translatex, translatey, scale, -scale);
					Vector2D v2 = l.End.Position.GetTransformed(translatex, translatey, scale, -scale);
					if(LineOutsideViewport(v1, v2)) return;

					double lengthsq = (v2 - v1).GetLengthSq();
					if (lengthsq < minlinelength) return;

					PixelColor c = DetermineLinedefColor(l);

					if (l.ExtraFloorFlag && General.Settings.GZMarkExtraFloors)
						plotter.DrawLine3DFloor((int)v1.x, TransformY((int)v1.y), (int)v2.x, TransformY((int)v2.y), ref c, General.Colors.ThreeDFloor);
					else
						plotter.DrawLineSolid((int)v1.x, TransformY((int)v1.y), (int)v2.x, TransformY((int)v2.y), ref c);

					if (lengthsq < minlinenormallength) return;

					double mx = (v2.x - v1.x) * 0.5f;
					double my = (v2.y - v1.y) * 0.5f;

					plotter.DrawLineSolid((int)(v1.x + mx), TransformY((int)(v1.y + my)),
										 (int)((v1.x + mx) - (my * l.LengthInv) * linenormalsize),
										 TransformY((int)((v1.y + my) + (mx * l.LengthInv) * linenormalsize)), ref c);
				});
			}
			else
			{
				foreach (Linedef l in linedefs)
				{
					Vector2D v1 = l.Start.Position.GetTransformed(translatex, translatey, scale, -scale);
					Vector2D v2 = l.End.Position.GetTransformed(translatex, translatey, scale, -scale);
					if(LineOutsideViewport(v1, v2)) continue;

					double lengthsq = (v2 - v1).GetLengthSq();
					if (lengthsq < minlinelength) continue;

					PixelColor c = DetermineLinedefColor(l);

					if (l.ExtraFloorFlag && General.Settings.GZMarkExtraFloors)
						plotter.DrawLine3DFloor((int)v1.x, TransformY((int)v1.y), (int)v2.x, TransformY((int)v2.y), ref c, General.Colors.ThreeDFloor);
					else
						plotter.DrawLineSolid((int)v1.x, TransformY((int)v1.y), (int)v2.x, TransformY((int)v2.y), ref c);

					if (lengthsq < minlinenormallength) continue;

					double mx = (v2.x - v1.x) * 0.5f;
					double my = (v2.y - v1.y) * 0.5f;

					plotter.DrawLineSolid((int)(v1.x + mx), TransformY((int)(v1.y + my)),
										  (int)((v1.x + mx) - (my * l.LengthInv) * linenormalsize),
										  TransformY((int)((v1.y + my) + (mx * l.LengthInv) * linenormalsize)), ref c);
				}
			}
		}

		public void PlotVertex(Vertex v, int colorindex, bool checkMode = true)
		{
			if (checkMode && !ShouldRenderVertices)
			{
				return;
			}
			Vector2D nv = v.Position.GetTransformed(translatex, translatey, scale, -scale);
			if(PointOutsideViewport(nv)) return;

			plotter.DrawVertexSolid((int)nv.x, TransformY((int)nv.y), vertexsize, ref General.Colors.Colors[colorindex], ref General.Colors.BrightColors[colorindex], ref General.Colors.DarkColors[colorindex]);
		}

		public void PlotVertexAt(Vector2D v, int colorindex, bool checkMode = true)
		{
			if (checkMode && !ShouldRenderVertices)
			{
				return;
			}
			
			Vector2D nv = v.GetTransformed(translatex, translatey, scale, -scale);

			plotter.DrawVertexSolid((int)nv.x, TransformY((int)nv.y), vertexsize, ref General.Colors.Colors[colorindex], ref General.Colors.BrightColors[colorindex], ref General.Colors.DarkColors[colorindex]);
		}

		public void PlotVerticesSet(ICollection<Vertex> vertices, bool checkMode = true)
		{
			if (checkMode && !ShouldRenderVertices)
			{
				return;
			}

			if (General.Settings.ParallelizedVertexPlotting)
			{
				Parallel.ForEach(vertices, v =>
				{
					Vector2D nv = v.Position.GetTransformed(translatex, translatey, scale, -scale);
					if(PointOutsideViewport(nv)) return;

					int colorindex = DetermineVertexColor(v);

					plotter.DrawVertexSolid((int)nv.x, TransformY((int)nv.y), vertexsize, ref General.Colors.Colors[colorindex], ref General.Colors.BrightColors[colorindex], ref General.Colors.DarkColors[colorindex]);
				});
			}
			else
			{
				foreach (Vertex v in vertices)
				{
					Vector2D nv = v.Position.GetTransformed(translatex, translatey, scale, -scale);
					if(PointOutsideViewport(nv)) continue;

					int colorindex = DetermineVertexColor(v);

					plotter.DrawVertexSolid((int)nv.x, TransformY((int)nv.y), vertexsize, ref General.Colors.Colors[colorindex], ref General.Colors.BrightColors[colorindex], ref General.Colors.DarkColors[colorindex]);
				}
			}
		}

		#endregion
	}
}
