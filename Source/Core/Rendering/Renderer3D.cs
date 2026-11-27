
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
using System.Drawing.Drawing2D;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.GZBuilder.Data;
using CodeImp.DoomBuilder.GZBuilder.Models;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.VisualModes;
using CodeImp.DoomBuilder.GZBuilder;
using ColorMap = System.Drawing.Imaging.ColorMap;

#endregion

namespace CodeImp.DoomBuilder.Rendering
{
	internal sealed class Renderer3D : Renderer, IRenderer3D
	{
		#region ================== Constants

		private const float PROJ_NEAR_PLANE = 1f;
		private const float FALLBACK_NEAR_PLANE = 4f;
		private const float FOG_RANGE = 0.9f;
        private const int MAX_DYNLIGHTS_PER_SURFACE = 64;

		#endregion

		#region ================== Variables

		private Matrix projection;
		private Matrix inverseprojection;
		private bool reverseddepth;
		private Matrix view3d;
		private Matrix inverseview3d;
		private Matrix billboard;
		private Matrix view2d;
		private Matrix world;
		private Vector3D cameraposition;
        private Vector3D cameravector;
		private ShaderName shaderpass;

        private Size windowsize;
		
		private ProjectedFrustum2D frustum;
		
		private bool renderthingcages;
		private VisualVertexHandle vertexhandle;
		private int[] lightOffsets;
		
		private Data.ColorMap classicLightingColorMap = null;
		private Texture classicLightingColorMapTex = null;
		
		private VisualSlopeHandle visualslopehandle;

		private FlatVertex[] crosshairverts;
		private bool crosshairbusy;
		private Texture skyboxrendertarget;
		private FlatVertex[] skyboxscreenverts;

		private IVisualPickable highlighted;
		private float highlightglow;
		private float highlightglowinv;
		private bool showselection;
		private bool showhighlight;
		private bool skyboxbackground;
		private bool skyboxrenderpass;
		
		private Dictionary<ImageData, List<VisualGeometry>> solidgeo;

		private Dictionary<ImageData, List<VisualGeometry>> maskedgeo;

		private List<VisualGeometry> translucentgeo;

		private List<VisualGeometry> skygeo;

		private Dictionary<ImageData, List<VisualThing>> solidthings;

		private Dictionary<ImageData, List<VisualThing>> maskedthings;

		private List<VisualThing> translucentthings;

		private List<VisualThing> lightthings;
		
		private Dictionary<ModelData, List<VisualThing>> maskedmodelthings;

		private List<VisualThing> translucentmodelthings;
		private List<VisualThing> coronathings;

		private List<VisualThing> allthings;
		private FlatVertex[] cagevertices = Array.Empty<FlatVertex>();

		private Stack<List<VisualGeometry>> geometrygrouppool;
		private Stack<List<VisualThing>> thinggrouppool;
		private List<VisualThing> opaquemodelthings;
		private HashSet<VisualSector> preparedgeometrysectors;

		private Vector4f[] lightcolors;
		private Vector4f[] lightpositionsandradii;
		private Vector4f[] lightorientations;
		private Vector2f[] lightspotradii;
		private Vector2f[] lightstrengthsandlinearities;

		private Vector4f[] preparedlightcolors;
		private Vector4f[] preparedlightpositionsandradii;
		private Vector4f[] preparedlightorientations;
		private Vector2f[] preparedlightspotradii;
		private Vector2f[] preparedlightstrengthsandlinearities;
		private int preparedlightcount;
		private int[] gatheredlightsources;
		private int[] previousgatheredlightsources;
		private int previousgatheredlightcount;

		private List<VisualVertex> visualvertices;

		private ICollection<VisualSlope> visualslopehandles;

		private List<Line3D> eventlines;
		private VertexBuffer eventlinebuffer;
		private int eventlineprimitivecount;
		private bool eventlinesdirty;

		private List<Line3D> helperlines;
		private VertexBuffer helperlinebuffer;
		private int helperlineprimitivecount;
		private bool helperlinesdirty;

        private int fps = 0;
		private int fpssamplecount;
        private System.Diagnostics.Stopwatch fpsWatch;
        private TextLabel fpsLabel;
		private long renderframestart;
		private int adaptiveuploadcount;
		private long frametimingwindowstart;
		private double frametimingcputotal;
		private double frametimingpresenttotal;
		private int frametimingcount;
		private bool highfpsvsyncfallbackattempted;
		private double lastaveragecpumilliseconds;
		private double lastaveragepresentmilliseconds;

		private bool hascachedview;
		private Vector3D cachedviewposition;
		private Vector3D cachedviewtarget;
		private float cachedviewdistance;
		private int cachedviewfov;

        #endregion

        #region ================== Properties

        public ProjectedFrustum2D Frustum2D { get { return frustum; } }
		public bool DrawThingCages { get { return renderthingcages; } set { renderthingcages = value; } }
		public bool ShowSelection { get { return showselection; } set { showselection = value; } }
		public bool ShowHighlight { get { return showhighlight; } set { showhighlight = value; } }
		public bool SkyboxBackground { get { return skyboxbackground; } set { skyboxbackground = value; } }
		
		private bool UseIndexedTexture
		{
			get { return General.Settings.ClassicRendering && !fullbrightness; }
		}
		
		#endregion

		#region ================== Constructor / Disposer

		internal Renderer3D(RenderDevice graphics) : base(graphics)
		{
			CreateMatrices2D();
			renderthingcages = true;
			showselection = true;
			showhighlight = true;
			eventlines = new List<Line3D>();
			eventlinesdirty = true;
			helperlines = new List<Line3D>();
			helperlinesdirty = true;

			solidgeo = new Dictionary<ImageData, List<VisualGeometry>>(64);
			maskedgeo = new Dictionary<ImageData, List<VisualGeometry>>(32);
			translucentgeo = new List<VisualGeometry>(64);
			skygeo = new List<VisualGeometry>(16);
			solidthings = new Dictionary<ImageData, List<VisualThing>>(16);
			maskedthings = new Dictionary<ImageData, List<VisualThing>>(64);
			translucentthings = new List<VisualThing>(32);
			maskedmodelthings = new Dictionary<ModelData, List<VisualThing>>(8);
			translucentmodelthings = new List<VisualThing>(8);
			coronathings = new List<VisualThing>(16);
			lightthings = new List<VisualThing>(32);
			allthings = new List<VisualThing>(128);
			geometrygrouppool = new Stack<List<VisualGeometry>>(64);
			thinggrouppool = new Stack<List<VisualThing>>(64);
			opaquemodelthings = new List<VisualThing>(16);
			preparedgeometrysectors = new HashSet<VisualSector>();
			lightcolors = new Vector4f[MAX_DYNLIGHTS_PER_SURFACE];
			lightpositionsandradii = new Vector4f[MAX_DYNLIGHTS_PER_SURFACE];
			lightorientations = new Vector4f[MAX_DYNLIGHTS_PER_SURFACE];
			lightspotradii = new Vector2f[MAX_DYNLIGHTS_PER_SURFACE];
			lightstrengthsandlinearities = new Vector2f[MAX_DYNLIGHTS_PER_SURFACE];
			preparedlightcolors = new Vector4f[32];
			preparedlightpositionsandradii = new Vector4f[32];
			preparedlightorientations = new Vector4f[32];
			preparedlightspotradii = new Vector2f[32];
			preparedlightstrengthsandlinearities = new Vector2f[32];
			gatheredlightsources = new int[MAX_DYNLIGHTS_PER_SURFACE];
			previousgatheredlightsources = new int[MAX_DYNLIGHTS_PER_SURFACE];
			previousgatheredlightcount = -1;
			lightOffsets = new int[4];
			frustum = new ProjectedFrustum2D(new Vector2D(), 0.0f, 0.0f, PROJ_NEAR_PLANE,
				General.Settings.ViewDistance, (float)Angle2D.DegToRad(General.Settings.VisualFOV));

            fpsLabel = new TextLabel();
            fpsLabel.AlignX = TextAlignmentX.Left;
            fpsLabel.AlignY = TextAlignmentY.Top;
            fpsLabel.Text = "(FPS unavailable)";
            fpsWatch = new System.Diagnostics.Stopwatch();
			adaptiveuploadcount = 16;
			frametimingwindowstart = System.Diagnostics.Stopwatch.GetTimestamp();

            GC.SuppressFinalize(this);
		}

		public override void Dispose()
		{
			if(!isdisposed)
			{
				if(vertexhandle != null) vertexhandle.Dispose();
				if (visualslopehandle != null) visualslopehandle.Dispose();
				if(skyboxrendertarget != null) skyboxrendertarget.Dispose();
				if(eventlinebuffer != null) eventlinebuffer.Dispose();
				if(helperlinebuffer != null) helperlinebuffer.Dispose();

				base.Dispose();
			}
		}

		#endregion

		#region ================== View

		private struct Vector4D
		{
			public double x;
			public double y;
			public double z;
			public double w;

			public Vector4D(double x, double y, double z, double w)
			{
				this.x = x;
				this.y = y;
				this.z = z;
				this.w = w;
			}

			public static Vector4D operator *(Matrix m, Vector4D v)
			{
				Vector4D r;

				r.x = m.M11 * v.x + m.M21 * v.y + m.M31 * v.z + m.M41 * v.w;
				r.y = m.M12 * v.x + m.M22 * v.y + m.M32 * v.z + m.M42 * v.w;
				r.z = m.M13 * v.x + m.M23 * v.y + m.M33 * v.z + m.M43 * v.w;
				r.w = m.M14 * v.x + m.M24 * v.y + m.M34 * v.z + m.M44 * v.w;

				return r;
			}
		}

		public Vector3D DisplayToWorld(Vector2D mousepos)
		{
			double mousex = (2.0 * mousepos.x / General.Map.Graphics.RenderTarget.ClientSize.Width) - 1.0;
			double mousey = 1.0 - (2.0 * mousepos.y / General.Map.Graphics.RenderTarget.ClientSize.Height);

			Vector4D pos4d = (inverseprojection * inverseview3d) * new Vector4D(mousex, mousey, 0.0, 1.0);
			Vector3D pos = new Vector3D(pos4d.x / pos4d.w, pos4d.y / pos4d.w, pos4d.z / pos4d.w);

			return (pos - cameraposition).GetNormal();
		}

		#endregion

		#region ================== Management

		public override void UnloadResource()
		{
			crosshairverts = null;
			if(eventlinebuffer != null)
			{
				eventlinebuffer.Dispose();
				eventlinebuffer = null;
			}
			eventlinesdirty = true;
			if(helperlinebuffer != null)
			{
				helperlinebuffer.Dispose();
				helperlinebuffer = null;
			}
			helperlinesdirty = true;
		}
		
		public override void ReloadResource()
		{
			CreateMatrices2D();
		}

		private void CreateCrosshairVerts(Size texturesize)
		{
			float width = windowsize.Width;
			float height = windowsize.Height;
			RectangleF rect = new RectangleF((float)Math.Round((width - texturesize.Width) * 0.5f), (float)Math.Round((height - texturesize.Height) * 0.5f), texturesize.Width, texturesize.Height);
			
			crosshairverts = new FlatVertex[4];
			crosshairverts[0].x = rect.Left;
			crosshairverts[0].y = rect.Top;
			crosshairverts[0].c = -1;
			crosshairverts[1].x = rect.Right;
			crosshairverts[1].y = rect.Top;
			crosshairverts[1].c = -1;
			crosshairverts[1].u = 1.0f;
			crosshairverts[2].x = rect.Left;
			crosshairverts[2].y = rect.Bottom;
			crosshairverts[2].c = -1;
			crosshairverts[2].v = 1.0f;
			crosshairverts[3].x = rect.Right;
			crosshairverts[3].y = rect.Bottom;
			crosshairverts[3].c = -1;
			crosshairverts[3].u = 1.0f;
			crosshairverts[3].v = 1.0f;
		}
		
		#endregion

		#region ================== Resources

		internal void UpdateVertexHandle()
		{
			if(vertexhandle != null)
			{
				vertexhandle.UnloadResource();
				vertexhandle.ReloadResource();
			}
		}

		internal void UpdateVisualSlopeHandle()
		{
			if (visualslopehandle != null)
			{
				visualslopehandle.UnloadResource();
				visualslopehandle.ReloadResource();
			}
		}

		#endregion

		#region ================== Presentation

		internal void CreateProjection()
		{
			float screenheight = General.Map.Graphics.RenderTarget.ClientSize.Height * (General.Settings.DOOMStretchView ? General.Map.Data.InvertedVerticalViewStretch : 1.0f);
			float aspect = General.Map.Graphics.RenderTarget.ClientSize.Width / screenheight;
			
			float fov = (float)Angle2D.DegToRad(General.Settings.VisualFOV);
			float reversefov = 1.0f / (float)Math.Tan(fov / 2.0f);
			float reversefovy = reversefov * aspect;
			float fovy = (float)Math.Atan(1.0f / reversefovy);
			
			float farplane = General.Settings.ViewDistance;
			projection = Matrix.PerspectiveFov(fovy, aspect, PROJ_NEAR_PLANE, farplane);
			inverseprojection = Matrix.Invert(projection);
			float clipwscale = -projection.M34;
			if(reverseddepth)
			{
				projection.M33 = clipwscale * PROJ_NEAR_PLANE / (farplane - PROJ_NEAR_PLANE);
				projection.M43 = projection.M33 * farplane;
			}
			else
			{
				float depthscale = clipwscale / (farplane - FALLBACK_NEAR_PLANE);
				projection.M33 = -depthscale * (farplane + FALLBACK_NEAR_PLANE);
				projection.M43 = -2f * depthscale * FALLBACK_NEAR_PLANE * farplane;
			}

			CreateMatrices2D();
			crosshairverts = null;
		}
		
		public void PositionAndLookAt(Vector3D pos, Vector3D lookat)
		{
			float viewdistance = General.Settings.ViewDistance;
			int viewfov = General.Settings.VisualFOV;
			if(hascachedview && pos == cachedviewposition && lookat == cachedviewtarget
				&& viewdistance == cachedviewdistance && viewfov == cachedviewfov) return;

			cachedviewposition = pos;
			cachedviewtarget = lookat;
			cachedviewdistance = viewdistance;
			cachedviewfov = viewfov;
			hascachedview = true;

			cameraposition = pos;
            Vector3D delta = lookat - pos;
            cameravector = delta.GetNormal();
			double anglexy = delta.GetAngleXY();
			double anglez = delta.GetAngleZ();

			frustum.Update(pos, (float)anglexy, (float)anglez, PROJ_NEAR_PLANE,
				viewdistance, (float)Angle2D.DegToRad(viewfov));

            view3d = Matrix.LookAt(RenderDevice.V3(pos), RenderDevice.V3(lookat), new Vector3f(0f, 0f, 1f));
			inverseview3d = Matrix.Invert(view3d);
			
			billboard = Matrix.RotationZ((float)(anglexy + Angle2D.PI));
		}
		
		
		public void SetClassicLightingColorMap(Data.ColorMap colormap)
		{
			if (colormap == classicLightingColorMap) 
			{
				return;
			}
			classicLightingColorMap = colormap;
			if (classicLightingColorMap == null)
			{
				classicLightingColorMapTex = null;
			}
			else 
			{
				classicLightingColorMapTex = new Texture(graphics, classicLightingColorMap.CreateBitmap());
			}
		}
		
		private void CreateMatrices2D()
		{
			windowsize = graphics.RenderTarget.ClientSize;
			Matrix scaling = Matrix.Scaling((1f / windowsize.Width) * 2f, (1f / windowsize.Height) * -2f, 1f);
			Matrix translate = Matrix.Translation(-(float)windowsize.Width * 0.5f, -(float)windowsize.Height * 0.5f, 0f);
			view2d = translate * scaling;
		}

		#endregion

		#region ================== Start / Finish

		public bool Start()
		{
			renderframestart = System.Diagnostics.Stopwatch.GetTimestamp();

			General.Map.Data.BeginVisualTextureUploadFrame(adaptiveuploadcount,
				(long)adaptiveuploadcount * 1024L * 1024L);

            if (General.Settings.ShowFPS && !fpsWatch.IsRunning)
                fpsWatch.Start();

			bool depthready = graphics.PrepareVisualDepth();
			if(depthready != reverseddepth)
			{
				reverseddepth = depthready;
				CreateProjection();
			}
			graphics.StartVisualRendering(General.Colors.Background.ToColorValue(), reverseddepth);

			graphics.SetCullMode(Cull.None);
			graphics.SetZEnable(false);
			graphics.SetAlphaBlendEnable(false);
			graphics.SetAlphaTestEnable(false);
			graphics.SetSourceBlend(Blend.SourceAlpha);
			graphics.SetDestinationBlend(Blend.InverseSourceAlpha);
			graphics.SetUniform(UniformName.fogsettings, new Vector4f(-1.0f));
			graphics.SetUniform(UniformName.fogcolor, General.Colors.Background.ToColorValue());
			graphics.SetUniform(UniformName.doomlightlevels, General.Map.Config.DoomLightLevels);
            graphics.SetUniform(UniformName.highlightcolor, new Color4());
            TextureFilter texFilter = (!General.Settings.ClassicRendering && General.Settings.VisualBilinear) ? TextureFilter.Linear : TextureFilter.Nearest;
            MipmapFilter mipFilter = General.Settings.ClassicRendering ? MipmapFilter.None : MipmapFilter.Linear;
            float aniso = General.Settings.ClassicRendering ? 0 : General.Settings.FilterAnisotropy;
            graphics.SetSamplerFilter(texFilter, texFilter, mipFilter, aniso);

            graphics.SetSamplerState(TextureAddress.Wrap);

			world = Matrix.Identity;
            graphics.SetUniform(UniformName.projection, ref projection);
            graphics.SetUniform(UniformName.world, ref world);
            graphics.SetUniform(UniformName.view, ref view3d);

			if(General.Settings.AnimateVisualSelection)
			{
				highlightglow = (float)Math.Sin(Clock.CurrentTime / 100.0f) * 0.1f + 0.4f;
				highlightglowinv = -highlightglow + 0.8f;
			}
			else
			{
				highlightglow = 0.4f;
				highlightglowinv = 0.3f;
			}
				
			if (fullbrightness)
			{
				shaderpass = ShaderName.world3d_fullbright;
			} 
			else if (General.Settings.ClassicRendering)
			{
				shaderpass = ShaderName.world3d_classic;
			} 
			else
			{
				shaderpass = ShaderName.world3d_main;
			}

			if(crosshairverts == null)
				CreateCrosshairVerts(new Size(General.Map.Data.Crosshair3D.Width, General.Map.Data.Crosshair3D.Height));

			if(vertexhandle == null) vertexhandle = new VisualVertexHandle();

			if (visualslopehandle == null) visualslopehandle = new VisualSlopeHandle();

			return true;
		}
		
		public void StartGeometry()
		{
			RecycleGeometryGroups(solidgeo);
			RecycleGeometryGroups(maskedgeo);
			RecycleThingGroups(solidthings);
			RecycleThingGroups(maskedthings);
			RecycleThingGroups(maskedmodelthings);
			translucentgeo.Clear();
			skygeo.Clear();
			translucentthings.Clear();
			translucentmodelthings.Clear();
			lightthings.Clear();
			allthings.Clear();
		}

		public void ApplyCurrentView()
		{
			graphics.SetUniform(UniformName.view, ref view3d);
		}

		public void BeginSkyboxTarget()
		{
			Size size = graphics.RenderTarget.ClientSize;
			if(skyboxrendertarget == null || skyboxrendertarget.Width != size.Width || skyboxrendertarget.Height != size.Height)
			{
				if(skyboxrendertarget != null) skyboxrendertarget.Dispose();
				skyboxrendertarget = new Texture(size.Width, size.Height, TextureFormat.Rgba8);
				skyboxscreenverts = CreateFullscreenVerts(size);
			}

			graphics.StartVisualRendering(General.Colors.Background.ToColorValue(), reverseddepth, skyboxrendertarget);
			Apply3DPassState();
		}

		public void CompositeSkyboxTarget()
		{
			graphics.StartVisualRendering(General.Colors.Background.ToColorValue(), reverseddepth, clear: false);
			graphics.SetCullMode(Cull.None);
			graphics.SetZEnable(false);
			graphics.SetZWriteEnable(false);
			graphics.SetAlphaBlendEnable(false);
			graphics.SetAlphaTestEnable(false);
			graphics.SetShader(ShaderName.display2d_normal);
			graphics.SetTexture(skyboxrendertarget);
			world = Matrix.Identity;
			graphics.SetUniform(UniformName.world, ref world);
			graphics.SetUniform(UniformName.projection, world * view2d);
			graphics.SetUniform(UniformName.rendersettings, new Vector4f(1f, 1f, 0f, 1f));
			graphics.SetSamplerFilter(TextureFilter.Nearest, TextureFilter.Nearest, MipmapFilter.None, 0f);
			graphics.SetSamplerState(TextureAddress.Clamp);
			graphics.Draw(PrimitiveType.TriangleStrip, 0, 2, skyboxscreenverts);
			Apply3DPassState();
		}

		private void Apply3DPassState()
		{
			graphics.SetCullMode(Cull.None);
			graphics.SetZEnable(false);
			graphics.SetZWriteEnable(true);
			graphics.SetAlphaBlendEnable(false);
			graphics.SetAlphaTestEnable(false);
			graphics.SetSourceBlend(Blend.SourceAlpha);
			graphics.SetDestinationBlend(Blend.InverseSourceAlpha);
			TextureFilter texfilter = (!General.Settings.ClassicRendering && General.Settings.VisualBilinear) ? TextureFilter.Linear : TextureFilter.Nearest;
			MipmapFilter mipfilter = General.Settings.ClassicRendering ? MipmapFilter.None : MipmapFilter.Linear;
			graphics.SetSamplerFilter(texfilter, texfilter, mipfilter, General.Settings.ClassicRendering ? 0 : General.Settings.FilterAnisotropy);
			graphics.SetSamplerState(TextureAddress.Wrap);
			world = Matrix.Identity;
			graphics.SetUniform(UniformName.projection, ref projection);
			graphics.SetUniform(UniformName.world, ref world);
			graphics.SetUniform(UniformName.view, ref view3d);
		}

		private static FlatVertex[] CreateFullscreenVerts(Size size)
		{
			FlatVertex[] verts = new FlatVertex[4];
			verts[0].x = 0f; verts[0].y = 0f; verts[0].c = -1; verts[0].u = 0f; verts[0].v = 1f;
			verts[1].x = size.Width; verts[1].y = 0f; verts[1].c = -1; verts[1].u = 1f; verts[1].v = 1f;
			verts[2].x = 0f; verts[2].y = size.Height; verts[2].c = -1; verts[2].u = 0f; verts[2].v = 0f;
			verts[3].x = size.Width; verts[3].y = size.Height; verts[3].c = -1; verts[3].u = 1f; verts[3].v = 0f;
			return verts;
		}

		public void SetSkyboxRenderPass(bool enabled)
		{
			if(skyboxrenderpass == enabled) return;
			skyboxrenderpass = enabled;

			int skyboxuploads = Math.Max(1, adaptiveuploadcount / 4);
			int uploads = enabled ? skyboxuploads : adaptiveuploadcount - skyboxuploads;
			General.Map.Data.BeginVisualTextureUploadFrame(uploads, (long)uploads * 1024L * 1024L);
		}

		private List<VisualGeometry> AcquireGeometryGroup()
		{
			return (geometrygrouppool.Count > 0 ? geometrygrouppool.Pop() : new List<VisualGeometry>(16));
		}

		private List<VisualThing> AcquireThingGroup()
		{
			return (thinggrouppool.Count > 0 ? thinggrouppool.Pop() : new List<VisualThing>(16));
		}

		private void RecycleGeometryGroups(Dictionary<ImageData, List<VisualGeometry>> groups)
		{
			foreach(List<VisualGeometry> group in groups.Values)
			{
				group.Clear();
				geometrygrouppool.Push(group);
			}
			groups.Clear();
		}

		private void RecycleThingGroups<TKey>(Dictionary<TKey, List<VisualThing>> groups)
		{
			foreach(List<VisualThing> group in groups.Values)
			{
				group.Clear();
				thinggrouppool.Push(group);
			}
			groups.Clear();
		}

		private void PrepareGeometryGroups(Dictionary<ImageData, List<VisualGeometry>> groups)
		{
			foreach(List<VisualGeometry> group in groups.Values)
			{
				foreach(VisualGeometry geometry in group)
				{
					VisualSector sector = geometry.Sector;
					if(!IsRenderableSector(sector)) continue;
					if(sector.NeedsUpdateGeo && preparedgeometrysectors.Add(sector))
						sector.Update(graphics);
				}
			}
		}

		private static bool IsRenderableSector(VisualSector visualsector)
		{
			if(visualsector == null || visualsector.IsDisposed) return false;
			Sector sector = visualsector.Sector;
			return sector != null && !sector.IsDisposed && sector.Map != null && sector.Fields != null;
		}

		private static bool IsRenderableThing(VisualThing visualthing)
		{
			return visualthing != null && !visualthing.IsDisposed && visualthing.Thing != null
				&& !visualthing.Thing.IsDisposed && visualthing.Thing.Map != null;
		}

		public void FinishGeometry()
		{
			preparedgeometrysectors.Clear();
			PrepareGeometryGroups(solidgeo);
			PrepareGeometryGroups(maskedgeo);

			if(General.Settings.GZDrawLightsMode != LightRenderMode.NONE && !fullbrightness && lightthings.Count > 0)
				UpdateLights();

			graphics.SetCullMode(Cull.Clockwise);
			graphics.SetZEnable(true);
			graphics.SetZWriteEnable(true);
			graphics.SetAlphaBlendEnable(false);
			graphics.SetAlphaTestEnable(false);

			if (skygeo.Count > 0)
			{
				world = Matrix.Identity;
                graphics.SetUniform(UniformName.world, ref world);
				if(skyboxbackground && !skyboxrenderpass)
					RenderSkyDepthMask(skygeo);
				else
					RenderSky(skygeo);

				graphics.SetAlphaBlendEnable(false);
				graphics.SetAlphaTestEnable(false);
				graphics.SetZWriteEnable(true);
			}

			world = Matrix.Identity;
            graphics.SetUniform(UniformName.world, ref world);
            RenderSinglePass(solidgeo, solidthings, lightthings);

			if(maskedmodelthings.Count > 0)
			{
				graphics.SetAlphaTestEnable(true);
				graphics.SetCullMode(Cull.None);
				RenderModels(false, lightthings);
                graphics.SetCullMode(Cull.Clockwise);
			}

			if(maskedgeo.Count > 0 || maskedthings.Count > 0)
			{
				world = Matrix.Identity;
                graphics.SetUniform(UniformName.world, ref world);
                graphics.SetAlphaTestEnable(true);
				RenderSinglePass(maskedgeo, maskedthings, lightthings);
			}

			if(translucentgeo.Count > 0 || translucentthings.Count > 0)
			{
				world = Matrix.Identity;
                graphics.SetUniform(UniformName.world, ref world);
                graphics.SetAlphaBlendEnable(true);
				graphics.SetAlphaTestEnable(false);
				graphics.SetZWriteEnable(false);
				graphics.SetSourceBlend(Blend.SourceAlpha);
				RenderTranslucentPass(translucentgeo, translucentthings, lightthings);
			}

			if(translucentmodelthings.Count > 0)
			{
				graphics.SetAlphaBlendEnable(true);
				graphics.SetAlphaTestEnable(false);
				graphics.SetZWriteEnable(false);
				graphics.SetSourceBlend(Blend.SourceAlpha);
                RenderModels(true, lightthings);
            }

			if(coronathings.Count > 0) RenderCoronas();

			if (renderthingcages && !skyboxrenderpass)
			{
				world = Matrix.Identity;
                graphics.SetUniform(UniformName.world, ref world);
                RenderThingCages();
			}

			if(!skyboxrenderpass) RenderVertices();

			if (!skyboxrenderpass && General.Map.UDMF  )
				RenderSlopeHandles();

			if(!skyboxrenderpass)
			{
				if(General.Settings.GZShowEventLines)
					RenderArrows(eventlines, ref eventlinebuffer, ref eventlineprimitivecount, ref eventlinesdirty);
				graphics.SetZEnable(false);
				RenderArrows(helperlines, ref helperlinebuffer, ref helperlineprimitivecount, ref helperlinesdirty);
				graphics.SetZEnable(true);
			}
			
			graphics.SetTexture(null);
			RecycleGeometryGroups(solidgeo);
			RecycleGeometryGroups(maskedgeo);
			RecycleThingGroups(solidthings);
			RecycleThingGroups(maskedthings);
			RecycleThingGroups(maskedmodelthings);
			translucentgeo.Clear();
			skygeo.Clear();
			translucentthings.Clear();
			coronathings.Clear();
			translucentmodelthings.Clear();
			lightthings.Clear();
			allthings.Clear();

			visualvertices = null;
			if(!skyboxrenderpass) General.Map.Data.EndVisualTextureUploadFrame();

			if (!skyboxrenderpass && General.Settings.ShowFPS)
			{
				fps++;
				if (fpsWatch.ElapsedMilliseconds > 1000)
				{
					int measuredfps = fps;
					fpsLabel.Text = string.Format("{0} FPS", measuredfps);
					fpssamplecount++;
					if(fpssamplecount == 12)
						General.WriteLogLine("Visual Mode frame rate sample: " + measuredfps + " FPS (render "
							+ lastaveragecpumilliseconds.ToString("0.0") + " ms, present "
							+ lastaveragepresentmilliseconds.ToString("0.0") + " ms)");
					fps = 0;
					fpsWatch.Restart();
				}
			}
        }

        private bool CullLight(VisualThing t)
        {
			Vector3D lightcenter = t.CenterV3D;
			Vector3D lightToCamera = cameraposition - lightcenter;
            double angdiff = Vector3D.DotProduct(lightToCamera, cameravector);
            if (angdiff <= 0)
                return true;
			lightToCamera = lightToCamera.GetNormal();
            Vector3D lightToCameraWithRadius = (cameraposition - (lightcenter + lightToCamera * t.LightRadius)).GetNormal();
            double angdiffWithRadius = Vector3D.DotProduct(lightToCameraWithRadius, cameravector);
            if (angdiffWithRadius <= 0)
                return true;
            return false;
        }

		private void UpdateLights()
		{
			int visiblecount = 0;
			for(int i = 0; i < lightthings.Count; i++)
			{
				if(CullLight(lightthings[i])) continue;
				lightthings[visiblecount++] = lightthings[i];
			}
			if(visiblecount < lightthings.Count)
				lightthings.RemoveRange(visiblecount, lightthings.Count - visiblecount);

			foreach(VisualThing t in lightthings) t.CalculateCameraDistance(cameraposition);

			int maximumlights = Math.Max(0, General.Settings.GZMaxDynamicLights);
			SelectClosestLights(maximumlights);

			lightthings.Sort(CompareLightRenderStyle);
			Array.Clear(lightOffsets, 0, lightOffsets.Length);

			foreach(VisualThing t in lightthings) 
			{
				switch(t.LightType.LightRenderStyle) 
				{
					case GZGeneral.LightRenderStyle.NORMAL:
					case GZGeneral.LightRenderStyle.VAVOOM: lightOffsets[0]++; break;
					case GZGeneral.LightRenderStyle.ADDITIVE: lightOffsets[2]++; break;
                    case GZGeneral.LightRenderStyle.SUBTRACTIVE: lightOffsets[3]++; break;
					case GZGeneral.LightRenderStyle.LIGHTMAP:
					default: lightOffsets[1]++; break;
				}
			}

			PrepareLightShaderData();
		}

		private static int CompareLightRenderStyle(VisualThing first, VisualThing second)
		{
			return first.LightType.LightRenderStyle.CompareTo(second.LightType.LightRenderStyle);
		}

		private static void SiftDownFarthestLight(List<VisualThing> lights, int root, int count)
		{
			while(true)
			{
				int child = root * 2 + 1;
				if(child >= count) return;
				if(child + 1 < count
					&& CompareSortDistance(lights[child].CameraDistance, lights[child + 1].CameraDistance) < 0)
					child++;
				if(CompareSortDistance(lights[root].CameraDistance, lights[child].CameraDistance) >= 0) return;

				VisualThing swap = lights[root];
				lights[root] = lights[child];
				lights[child] = swap;
				root = child;
			}
		}

		private void SelectClosestLights(int maximumlights)
		{
			if(maximumlights <= 0)
			{
				lightthings.Clear();
				return;
			}
			if(lightthings.Count <= maximumlights) return;

			for(int i = maximumlights / 2 - 1; i >= 0; i--)
				SiftDownFarthestLight(lightthings, i, maximumlights);

			for(int i = maximumlights; i < lightthings.Count; i++)
			{
				if(CompareSortDistance(lightthings[i].CameraDistance, lightthings[0].CameraDistance) >= 0)
					continue;

				VisualThing replacement = lightthings[i];
				lightthings[i] = lightthings[0];
				lightthings[0] = replacement;
				SiftDownFarthestLight(lightthings, 0, maximumlights);
			}

			lightthings.RemoveRange(maximumlights, lightthings.Count - maximumlights);
		}

		private void EnsurePreparedLightCapacity(int count)
		{
			if(preparedlightcolors.Length >= count) return;
			int capacity = preparedlightcolors.Length;
			while(capacity < count) capacity *= 2;
			Array.Resize(ref preparedlightcolors, capacity);
			Array.Resize(ref preparedlightpositionsandradii, capacity);
			Array.Resize(ref preparedlightorientations, capacity);
			Array.Resize(ref preparedlightspotradii, capacity);
			Array.Resize(ref preparedlightstrengthsandlinearities, capacity);
		}

		private void PrepareLightShaderData()
		{
			preparedlightcount = lightthings.Count;
			EnsurePreparedLightCapacity(preparedlightcount);
			for(int i = 0; i < preparedlightcount; i++)
			{
				VisualThing light = lightthings[i];
				preparedlightcolors[i] = light.LightColor.ToVector();
				preparedlightpositionsandradii[i] = new Vector4f(light.Center, light.LightRadius);
				if(light.LightType.LightType == GZGeneral.LightType.SPOT)
				{
					preparedlightorientations[i] = new Vector4f(light.VectorLookAt, 1f);
					preparedlightspotradii[i] = new Vector2f(CosDeg(light.LightSpotRadius1), CosDeg(light.LightSpotRadius2));
				}
				else
				{
					preparedlightorientations[i] = new Vector4f();
					preparedlightspotradii[i] = new Vector2f();
				}

				float diameter = light.LightRadius * 2;
				preparedlightstrengthsandlinearities[i] = new Vector2f(
					Math.Min(1500.0f, (diameter * diameter) / 10), light.LightLinearity);
			}
		}

		private int GatherIntersectingLights(Vector3D[] boundingbox)
		{
			int lightindex = 0;
			int sourcecount = Math.Min(preparedlightcount, lightthings.Count);
			for(int sourceindex = 0; sourceindex < sourcecount; sourceindex++)
			{
				if(!BoundingBoxesIntersect(boundingbox, lightthings[sourceindex].BoundingBox)) continue;

				gatheredlightsources[lightindex] = sourceindex;
				lightindex++;
				if(lightindex >= MAX_DYNLIGHTS_PER_SURFACE) break;
			}
			return lightindex;
		}

		private void ResetGatheredLightSet()
		{
			previousgatheredlightcount = -1;
		}

		private bool PrepareGatheredLightShaderData(int lightcount)
		{
			if(lightcount == previousgatheredlightcount)
			{
				bool identical = true;
				for(int i = 0; i < lightcount; i++)
				{
					if(gatheredlightsources[i] == previousgatheredlightsources[i]) continue;
					identical = false;
					break;
				}
				if(identical) return false;
			}

			int previouscount = (previousgatheredlightcount < 0 ? lightcolors.Length : previousgatheredlightcount);
			for(int lightindex = 0; lightindex < lightcount; lightindex++)
			{
				int sourceindex = gatheredlightsources[lightindex];
				lightcolors[lightindex] = preparedlightcolors[sourceindex];
				lightpositionsandradii[lightindex] = preparedlightpositionsandradii[sourceindex];
				lightorientations[lightindex] = preparedlightorientations[sourceindex];
				lightspotradii[lightindex] = preparedlightspotradii[sourceindex];
				lightstrengthsandlinearities[lightindex] = preparedlightstrengthsandlinearities[sourceindex];
				previousgatheredlightsources[lightindex] = sourceindex;
			}

			for(int i = lightcount; i < previouscount; i++)
				lightcolors[i].W = 0;

			previousgatheredlightcount = lightcount;
			return true;
		}

		private void RenderThingCages()
		{
			int count = 0;
			int selectioncolor = General.Colors.Selection3D.ToInt();
			foreach(VisualThing thing in allthings)
			{
				Vector3f[] vertices = thing.GetCageVertices();
				if(vertices == null || vertices.Length == 0) continue;

				int required = count + vertices.Length;
				if(required > cagevertices.Length)
					Array.Resize(ref cagevertices, Math.Max(required, Math.Max(256, cagevertices.Length * 2)));

				PixelColor color = thing.CageColor;
				if(thing != highlighted) color.a = 153;
				int vertexcolor = thing.Selected && showselection ? selectioncolor : color.ToInt();

				foreach(Vector3f vertex in vertices)
				{
					ref FlatVertex target = ref cagevertices[count++];
					target.x = vertex.X;
					target.y = vertex.Y;
					target.z = vertex.Z;
					target.c = vertexcolor;
				}
			}

			if(count == 0) return;
			graphics.SetAlphaBlendEnable(true);
			graphics.SetAlphaTestEnable(false);
			graphics.SetZWriteEnable(false);
			graphics.SetSourceBlend(Blend.SourceAlpha);
			graphics.SetDestinationBlend(Blend.SourceAlpha);
			graphics.SetShader(ShaderName.world3d_vertex_color);
			graphics.Draw(PrimitiveType.LineList, 0, count / 2, cagevertices);
		}

		private void RenderVertices() 
		{
			if(visualvertices == null) return;

			graphics.SetAlphaBlendEnable(true);
			graphics.SetAlphaTestEnable(false);
			graphics.SetZWriteEnable(false);
			graphics.SetSourceBlend(Blend.SourceAlpha);
			graphics.SetDestinationBlend(Blend.SourceAlpha);

            graphics.SetShader(ShaderName.world3d_constant_color);

			foreach(VisualVertex v in visualvertices) 
			{
				world = v.Position;
                graphics.SetUniform(UniformName.world, ref world);

                Color4 color;
				if(v.Selected && showselection) 
				{
					color = General.Colors.Selection3D.ToColorValue();
				} 
				else 
				{
					color = v.HaveHeightOffset ? General.Colors.InfoLine.ToColorValue() : General.Colors.Vertices.ToColorValue();
					if(v != highlighted) color.Alpha = 0.6f;
				}
                graphics.SetUniform(UniformName.vertexColor, color);

				graphics.SetVertexBuffer(v.CeilingVertex ? vertexhandle.Upper : vertexhandle.Lower);
				graphics.Draw(PrimitiveType.LineList, 0, 8);
			}
        }

		private void RenderSlopeHandles()
		{
			if (visualslopehandles == null || !showselection) return;

			graphics.SetAlphaBlendEnable(true);
			graphics.SetAlphaTestEnable(false);
			graphics.SetZWriteEnable(false);
			graphics.SetSourceBlend(Blend.SourceAlpha);
			graphics.SetDestinationBlend(Blend.InverseSourceAlpha);

			graphics.SetShader(ShaderName.world3d_slope_handle);

			foreach (VisualSlope handle in visualslopehandles)
			{
				PixelColor color = General.Colors.Vertices;

				if (handle.Pivot)
					color = General.Colors.Guideline;
				else if (handle.Selected)
					color = General.Colors.Selection3D;
				else if (handle == highlighted)
					color = General.Colors.Highlight3D;
				else if (handle.SmartPivot)
					color = General.Colors.Vertices;

				world = handle.Position;
				graphics.SetUniform(UniformName.world, ref world);
				graphics.SetUniform(UniformName.vertexColor, color.ToColorValue());

				if (handle.Type == VisualSlopeType.Line)
				{
					graphics.SetUniform(UniformName.slopeHandleLength, (float)handle.Length);
					graphics.SetVertexBuffer(visualslopehandle.LineGeometry);
					graphics.Draw(PrimitiveType.TriangleList, 0, 2);
				}
				else if (handle.Type == VisualSlopeType.Vertex)
				{
					graphics.SetUniform(UniformName.slopeHandleLength, 1.0f);
					graphics.SetVertexBuffer(visualslopehandle.VertexGeometry);
					graphics.Draw(PrimitiveType.TriangleList, 0, 1);
				}
			}
		}

		private void RenderArrows(ICollection<Line3D> lines, ref VertexBuffer linebuffer,
			ref int lineprimitivecount, ref bool linesdirty)
		{
			if(lines.Count == 0) return;

			if(linesdirty || linebuffer == null || linebuffer.Disposed)
			{
				int pointscount = 0;
				foreach(Line3D line in lines) pointscount += (line.RenderArrowhead ? 6 : 2);
				if(pointscount < 2) return;

				WorldVertex[] verts = new WorldVertex[pointscount];
				const float scaler = 20f;
				pointscount = 0;

				foreach(Line3D line in lines)
				{
					int color = line.Color.ToInt();
					verts[pointscount].x = (float)line.Start.x;
					verts[pointscount].y = (float)line.Start.y;
					verts[pointscount].z = (float)line.Start.z;
					verts[pointscount].c = color;
					pointscount++;

					verts[pointscount].x = (float)line.End.x;
					verts[pointscount].y = (float)line.End.y;
					verts[pointscount].z = (float)line.End.z;
					verts[pointscount].c = color;
					pointscount++;

					if(line.RenderArrowhead)
					{
						double nz = line.GetDelta().GetNormal().z * scaler;
						double angle = line.GetAngle();
						Vector3D a1 = new Vector3D(line.End.x - scaler * Math.Sin(angle - 0.46f), line.End.y + scaler * Math.Cos(angle - 0.46f), line.End.z - nz);
						Vector3D a2 = new Vector3D(line.End.x - scaler * Math.Sin(angle + 0.46f), line.End.y + scaler * Math.Cos(angle + 0.46f), line.End.z - nz);

						verts[pointscount] = verts[pointscount - 1];
						verts[pointscount + 1].x = (float)a1.x;
						verts[pointscount + 1].y = (float)a1.y;
						verts[pointscount + 1].z = (float)a1.z;
						verts[pointscount + 1].c = color;

						verts[pointscount + 2] = verts[pointscount - 1];
						verts[pointscount + 3].x = (float)a2.x;
						verts[pointscount + 3].y = (float)a2.y;
						verts[pointscount + 3].z = (float)a2.z;
						verts[pointscount + 3].c = color;
						pointscount += 4;
					}
				}

				if(linebuffer != null) linebuffer.Dispose();
				linebuffer = new VertexBuffer();
				graphics.SetBufferData(linebuffer, verts);
				lineprimitivecount = pointscount / 2;
				linesdirty = false;
			}
			
			graphics.SetAlphaBlendEnable(true);
			graphics.SetAlphaTestEnable(false);
			graphics.SetZWriteEnable(false);
			graphics.SetSourceBlend(Blend.SourceAlpha);
			graphics.SetDestinationBlend(Blend.SourceAlpha);

            graphics.SetShader(ShaderName.world3d_vertex_color);

			world = Matrix.Identity;
            graphics.SetUniform(UniformName.world, ref world);

			graphics.SetVertexBuffer(linebuffer);
			graphics.Draw(PrimitiveType.LineList, 0, lineprimitivecount);
		}

		private void RenderSinglePass(Dictionary<ImageData, List<VisualGeometry>> geopass, Dictionary<ImageData, List<VisualThing>> thingspass, List<VisualThing> lights)
		{
			ImageData curtexture;
			ShaderName currentshaderpass = shaderpass;
			ShaderName highshaderpass = (ShaderName)(shaderpass + 2);

            graphics.SetShader(shaderpass);

            Vector4f[] lightColor = lightcolors;
            Vector4f[] lightPosAndRadius = lightpositionsandradii;
            Vector4f[] lightOrientation = lightorientations;
            Vector2f[] light2Radius = lightspotradii;
            Vector2f[] lightStrengthAndLinearity = lightstrengthsandlinearities;

            graphics.SetUniform(UniformName.lightsEnabled, lights.Count > 0);
            graphics.SetUniform(UniformName.ignoreNormals, false);
			
            graphics.SetUniform(UniformName.useLightStrength, General.Map.Data.MapInfo.LightAttenuationMode == "InverseSquare");
			graphics.SetUniform(UniformName.desaturation, 0.0f);

			ResetGatheredLightSet();

            if (classicLightingColorMap != null)
            {
	            graphics.SetUniform(UniformName.colormapSize, new Vector2i(classicLightingColorMapTex.Width, classicLightingColorMapTex.Height));
	            graphics.SetTexture(classicLightingColorMapTex, 1);
	            graphics.SetSamplerFilter(TextureFilter.Nearest, TextureFilter.Nearest, MipmapFilter.None, 0, 1);
	            graphics.SetSamplerState(TextureAddress.Clamp, 1);
            }

            foreach (KeyValuePair<ImageData, List<VisualGeometry>> group in geopass)
			{
				curtexture = group.Key;

        Texture texture = UseIndexedTexture ? curtexture.IndexedTexture : curtexture.Texture;
        graphics.SetTexture(texture);
        graphics.SetUniform(UniformName.drawPaletted, texture.UserData == ImageData.TEXTURE_INDEXED);

				VisualSector sector = null;
				
				List<VisualGeometry> geometrygroup = group.Value;
				for(int geometryindex = 0; geometryindex < geometrygroup.Count; geometryindex++)
				{
					VisualGeometry g = geometrygroup[geometryindex];
					bool sectorchanged = false;

                    int lightIndex = GatherIntersectingLights(g.BoundingBox);

                    bool havelights = (lightIndex > 0);

					if (PrepareGatheredLightShaderData(lightIndex))
                    {
                        graphics.SetUniform(UniformName.lightColor, lightColor);
                        if (havelights)
                        {
                            graphics.SetUniform(UniformName.lightPosAndRadius, lightPosAndRadius);
                            graphics.SetUniform(UniformName.lightOrientation, lightOrientation);
                            graphics.SetUniform(UniformName.light2Radius, light2Radius);
                            graphics.SetUniform(UniformName.lightStrengthAndLinearity, lightStrengthAndLinearity);
                        }
                    }
					if(!object.ReferenceEquals(g.Sector, sector))
					{
						if(g.Sector.NeedsUpdateGeo) g.Sector.Update(graphics);

						if(g.Sector.GeometryBuffer != null && g.Sector.Sector.Map != null)
						{
							sector = g.Sector;
							sectorchanged = true;

							graphics.SetVertexBuffer(sector.GeometryBuffer);
						}
						else
						{
							sector = null;
						}
					}

                    if (sector != null)
					{
						ShaderName wantedshaderpass = (((g == highlighted) && showhighlight) || (g.Selected && showselection)) ? highshaderpass : shaderpass;

						if(General.Settings.GZDrawFog && !fullbrightness && !General.Settings.ClassicRendering && sector.Sector.FogMode != SectorFogMode.NONE)
							wantedshaderpass += 8;

						bool shaderchanged = currentshaderpass != wantedshaderpass;
						if(shaderchanged)
						{
							graphics.SetShader(wantedshaderpass);
							currentshaderpass = wantedshaderpass;

							if(wantedshaderpass > ShaderName.world3d_p7)
							{
								graphics.SetUniform(UniformName.modelnormal, Matrix.Identity);
                            }
						}

						if(sectorchanged || shaderchanged)
						{
							graphics.SetUniform(UniformName.sectorLightLevel, sector.Sector.Brightness);
							graphics.SetUniform(UniformName.desaturation, (float)sector.Sector.Desaturation);
						}

						if(wantedshaderpass > ShaderName.world3d_p7)
						{
							graphics.SetUniform(UniformName.campos, new Vector4f((float)cameraposition.x, (float)cameraposition.y, (float)cameraposition.z, g.FogFactor));
							graphics.SetUniform(UniformName.sectorfogcolor, sector.Sector.FogColor);
						}
                        
						graphics.SetUniform(UniformName.highlightcolor, CalculateHighlightColor((g == highlighted) && showhighlight, (g.Selected && showselection)));

						graphics.SetUniform(UniformName.skew, g.Skew);

						int triangles = g.Triangles;
						if(!havelights)
						{
							bool highlightedstate = (g == highlighted) && showhighlight;
							bool selectedstate = g.Selected && showselection;
							int nextoffset = g.VertexOffset + g.Triangles * 3;
							while(geometryindex + 1 < geometrygroup.Count)
							{
								VisualGeometry next = geometrygroup[geometryindex + 1];
								if(!object.ReferenceEquals(next.Sector, g.Sector)
									|| next.VertexOffset != nextoffset
									|| next.Skew != g.Skew
									|| next.FogFactor != g.FogFactor
									|| (((next == highlighted) && showhighlight) != highlightedstate)
									|| ((next.Selected && showselection) != selectedstate)
									|| HasIntersectingLight(next, lights)) break;

								triangles += next.Triangles;
								nextoffset += next.Triangles * 3;
								geometryindex++;
							}
						}

						graphics.Draw(PrimitiveType.TriangleList, g.VertexOffset, triangles);
					}
				}
			}

			graphics.SetUniform(UniformName.skew, new Vector2f(0.0f, 0.0f));

			graphics.SetUniform(UniformName.lightsEnabled, false);

            if (thingspass.Count > 0)
			{
				graphics.SetSamplerState(TextureAddress.Clamp);
				graphics.SetCullMode(Cull.None);

				Color4 vertexcolor = new Color4();

				foreach(KeyValuePair<ImageData, List<VisualThing>> group in thingspass)
				{
					if(group.Key is UnknownImage) continue;
					
					curtexture = group.Key;

          Texture texture = UseIndexedTexture ? curtexture.IndexedTexture : curtexture.Texture;
          graphics.SetTexture(texture);
          graphics.SetUniform(UniformName.drawPaletted, texture.UserData == ImageData.TEXTURE_INDEXED);

					foreach(VisualThing t in group.Value)
					{
						if (t.Info.DistanceCheckSq < double.MaxValue)
						{
							t.CalculateCameraDistance(cameraposition);

							if (t.CameraDistance > t.Info.DistanceCheckSq)
								continue;
						}

						if (t.GeometryBuffer != null) 
						{
							ShaderName wantedshaderpass = (((t == highlighted) && showhighlight) || (t.Selected && showselection)) ? highshaderpass : shaderpass;

							if(General.Settings.GZDrawFog && !fullbrightness && !General.Settings.ClassicRendering && t.Thing.Sector != null && t.Thing.Sector.FogMode != SectorFogMode.NONE)
								wantedshaderpass += 8;

							world = CreateThingPositionMatrix(t);

							if(t.LightType != null && t.LightType.LightInternal && t.LightType.LightType != GZGeneral.LightType.SUN && !fullbrightness && !General.Settings.ClassicRendering) 
							{
								wantedshaderpass += 4;
								vertexcolor = t.LightColor;
							}
							else if(General.Settings.GZDrawLightsMode != LightRenderMode.NONE && !fullbrightness && !General.Settings.ClassicRendering && lightthings.Count > 0)
							{
								Color4 litcolor = GetLitColorForThing(t);
								if(litcolor.ToArgb() != 0)
								{
									wantedshaderpass += 4;
									vertexcolor = new Color4(t.VertexColor) + litcolor;
								}
							}
							else
							{
								vertexcolor = new Color4();
							}

							if(currentshaderpass != wantedshaderpass) 
							{
								graphics.SetShader(wantedshaderpass);
								currentshaderpass = wantedshaderpass;
							}

							if(wantedshaderpass > ShaderName.world3d_p7)
							{
                                graphics.SetUniform(UniformName.modelnormal, Matrix.Identity);
                                graphics.SetUniform(UniformName.campos, new Vector4f((float)cameraposition.x, (float)cameraposition.y, (float)cameraposition.z, t.FogFactor));
							}

							if (t.Thing.Sector != null)
							{
								graphics.SetUniform(UniformName.sectorLightLevel, t.Thing.Sector.Brightness);
								graphics.SetUniform(UniformName.sectorfogcolor, t.Thing.Sector.FogColor);
							}
                            graphics.SetUniform(UniformName.vertexColor, vertexcolor);
                            graphics.SetUniform(UniformName.highlightcolor, CalculateHighlightColor((t == highlighted) && showhighlight, (t.Selected && showselection)));

                            graphics.SetUniform(UniformName.stencilColor, t.StencilColor.ToColorValue());

                            if (t.Thing.Sector != null)
                                graphics.SetUniform(UniformName.desaturation, (float)t.Thing.Sector.Desaturation);
                            else graphics.SetUniform(UniformName.desaturation, 0.0f);

                            graphics.SetUniform(UniformName.world, world);

                            graphics.SetVertexBuffer(t.GeometryBuffer);

							graphics.Draw(PrimitiveType.TriangleList, t.SpriteVertexOffset, t.Triangles);
                        }
					}

                    graphics.SetUniform(UniformName.stencilColor, new Color4(1f, 1f, 1f, 0f));
                }

                graphics.SetSamplerState(TextureAddress.Wrap);
				graphics.SetCullMode(Cull.Clockwise);
			}
		}

		private static int CompareSortDistance(double first, double second)
		{
			if(double.IsNaN(first)) first = double.NegativeInfinity;
			if(double.IsNaN(second)) second = double.NegativeInfinity;
			return first.CompareTo(second);
		}

		private static double GetGeometrySortDistance(VisualGeometry geometry, Vector3D camera)
		{
			if(geometry.GeometryType == VisualGeometryType.FLOOR
				|| geometry.GeometryType == VisualGeometryType.CEILING)
				return Math.Abs(geometry.BoundingBox[0].z - camera.z);

			return (camera - geometry.BoundingBox[0]).GetLengthSq();
		}

		private static double GetThingSortDistance(VisualThing thing, Vector3D camera)
		{
			return (camera - thing.BoundingBox[0]).GetLengthSq();
		}

		private void RenderTranslucentPass(List<VisualGeometry> geopass, List<VisualThing> thingspass, List<VisualThing> lights)
		{
			ShaderName currentshaderpass = shaderpass;
			ShaderName highshaderpass = (ShaderName)(shaderpass + 2);

			Vector3D sortcameraposition = cameraposition;
			for(int i = 0; i < geopass.Count; i++)
				geopass[i].SortDistance = GetGeometrySortDistance(geopass[i], sortcameraposition);
            geopass.Sort(delegate(VisualGeometry vg1, VisualGeometry vg2)
			{
                if (vg1 == vg2)
                    return 0;
				return CompareSortDistance(vg2.SortDistance, vg1.SortDistance);
			});

			ImageData curtexture;
			VisualSector sector = null;
			RenderPass currentpass = RenderPass.Solid;
			long curtexturename = 0;
			float fogfactor = -1;

			graphics.SetShader(shaderpass);


            Vector4f[] lightColor = lightcolors;
            Vector4f[] lightPosAndRadius = lightpositionsandradii;
            Vector4f[] lightOrientation = lightorientations;
            Vector2f[] light2Radius = lightspotradii;
            Vector2f[] lightStrengthAndLinearity = lightstrengthsandlinearities;

            graphics.SetUniform(UniformName.lightsEnabled, lights.Count > 0);
            graphics.SetUniform(UniformName.ignoreNormals, false);
			
            graphics.SetUniform(UniformName.useLightStrength, General.Map.Data.MapInfo.LightAttenuationMode == "InverseSquare");

			ResetGatheredLightSet();

            foreach (VisualGeometry g in geopass)
			{

                int lightIndex = GatherIntersectingLights(g.BoundingBox);

                bool havelights = (lightIndex > 0);

				if (PrepareGatheredLightShaderData(lightIndex))
                {
                    graphics.SetUniform(UniformName.lightColor, lightColor);
                    if (havelights)
                    {
                        graphics.SetUniform(UniformName.lightPosAndRadius, lightPosAndRadius);
                        graphics.SetUniform(UniformName.lightOrientation, lightOrientation);
                        graphics.SetUniform(UniformName.light2Radius, light2Radius);
                        graphics.SetUniform(UniformName.lightStrengthAndLinearity, lightStrengthAndLinearity);
                    }
                }
                if (g.RenderPass != currentpass)
				{
					switch(g.RenderPass)
					{
						case RenderPass.Additive:
							graphics.SetDestinationBlend(Blend.One);
							break;

						case RenderPass.Alpha:
							graphics.SetDestinationBlend(Blend.InverseSourceAlpha);
							break;
					}

					currentpass = g.RenderPass;
				}

				if(g.Texture.LongName != curtexturename)
				{
					curtexture = g.Texture;

					Texture texture = UseIndexedTexture ? curtexture.IndexedTexture : curtexture.Texture;
					graphics.SetTexture(texture);
					graphics.SetUniform(UniformName.drawPaletted, texture.UserData == ImageData.TEXTURE_INDEXED);
					
					curtexturename = g.Texture.LongName;
				}

				if(!object.ReferenceEquals(g.Sector, sector))
				{
					if(g.Sector.NeedsUpdateGeo) g.Sector.Update(graphics);

					if(g.Sector.GeometryBuffer != null && g.Sector.Sector.Map != null)
					{
						sector = g.Sector;

						graphics.SetVertexBuffer(sector.GeometryBuffer);
					}
					else
					{
						sector = null;
					}
				}

                if (sector != null)
                {
                    ShaderName wantedshaderpass = (((g == highlighted) && showhighlight) || (g.Selected && showselection)) ? highshaderpass : shaderpass;

                    if (General.Settings.GZDrawFog && !fullbrightness && !General.Settings.ClassicRendering && sector.Sector.FogMode != SectorFogMode.NONE)
                        wantedshaderpass += 8;

                    if (currentshaderpass != wantedshaderpass)
                    {
                        graphics.SetShader(wantedshaderpass);
                        currentshaderpass = wantedshaderpass;

                        if (wantedshaderpass > ShaderName.world3d_p7)
                        {
                            graphics.SetUniform(UniformName.modelnormal, Matrix.Identity);
                        }
                    }

                    if (wantedshaderpass > ShaderName.world3d_p7 && g.FogFactor != fogfactor)
                    {
                        graphics.SetUniform(UniformName.campos, new Vector4f((float)cameraposition.x, (float)cameraposition.y, (float)cameraposition.z, g.FogFactor));
                        fogfactor = g.FogFactor;
                    }

                    graphics.SetUniform(UniformName.desaturation, (float)sector.Sector.Desaturation);

					graphics.SetUniform(UniformName.skew, g.Skew);

					graphics.SetUniform(UniformName.sectorfogcolor, sector.Sector.FogColor);
                    graphics.SetUniform(UniformName.highlightcolor, CalculateHighlightColor((g == highlighted) && showhighlight, (g.Selected && showselection)));

                    graphics.Draw(PrimitiveType.TriangleList, g.VertexOffset, g.Triangles);
                }
                else graphics.SetUniform(UniformName.desaturation, 0.0f);
            }

			graphics.SetUniform(UniformName.skew, new Vector2f(0.0f, 0.0f));

			graphics.SetUniform(UniformName.lightsEnabled, false);

            if (thingspass.Count > 0)
			{
				graphics.SetSamplerState(TextureAddress.Clamp);
				graphics.SetCullMode(Cull.None);

				for(int i = 0; i < thingspass.Count; i++)
					thingspass[i].SortDistance = GetThingSortDistance(thingspass[i], sortcameraposition);
				thingspass.Sort(delegate(VisualThing vt1, VisualThing vt2)
				{
					if(vt1 == vt2) return 0;
					return CompareSortDistance(vt2.SortDistance, vt1.SortDistance);
				});

				currentpass = RenderPass.Solid;
				curtexturename = 0;
				Color4 vertexcolor = new Color4();
				fogfactor = -1;

				foreach(VisualThing t in thingspass)
				{
					if (t.Info.DistanceCheckSq < double.MaxValue)
					{
						t.CalculateCameraDistance(cameraposition);

						if (t.CameraDistance > t.Info.DistanceCheckSq)
							continue;
					}

					if(t.Texture is UnknownImage) continue;
					
					if(t.RenderPass != currentpass)
					{
						switch(t.RenderPass)
						{
							case RenderPass.Additive:
								graphics.SetDestinationBlend(Blend.One);
								break;

							case RenderPass.Alpha:
								graphics.SetDestinationBlend(Blend.InverseSourceAlpha);
								break;
						}

						currentpass = t.RenderPass;
					}

					if(t.Texture.LongName != curtexturename)
					{
						curtexture = t.Texture;

						Texture texture = UseIndexedTexture ? curtexture.IndexedTexture : curtexture.Texture;
						graphics.SetTexture(texture);
						graphics.SetUniform(UniformName.drawPaletted, texture.UserData == ImageData.TEXTURE_INDEXED);
						
						curtexturename = t.Texture.LongName;
					}

					if(t.GeometryBuffer != null)
					{
						ShaderName wantedshaderpass = (((t == highlighted) && showhighlight) || (t.Selected && showselection)) ? highshaderpass : shaderpass;

						if(General.Settings.GZDrawFog && !fullbrightness && !General.Settings.ClassicRendering && t.Thing.Sector != null && t.Thing.Sector.FogMode != SectorFogMode.NONE)
							wantedshaderpass += 8;

						world = CreateThingPositionMatrix(t);

						if(t.LightType != null && t.LightType.LightInternal && !fullbrightness && !General.Settings.ClassicRendering)
						{
							wantedshaderpass += 4;
							vertexcolor = t.LightColor;
						}
						else if(General.Settings.GZDrawLightsMode != LightRenderMode.NONE && !fullbrightness && !General.Settings.ClassicRendering && lightthings.Count > 0)
						{
							Color4 litcolor = GetLitColorForThing(t);
							if(litcolor.ToArgb() != 0)
							{
								wantedshaderpass += 4;
								vertexcolor = new Color4(t.VertexColor) + litcolor;
							}
						}

						else
						{
							vertexcolor = new Color4();
						}

						if(currentshaderpass != wantedshaderpass)
						{
							graphics.SetShader(wantedshaderpass);
							currentshaderpass = wantedshaderpass;
						}

						if(wantedshaderpass > ShaderName.world3d_p7)
						{
                            graphics.SetUniform(UniformName.modelnormal, Matrix.Identity);
                            if (t.FogFactor != fogfactor)
							{
                                graphics.SetUniform(UniformName.campos, new Vector4f((float)cameraposition.x, (float)cameraposition.y, (float)cameraposition.z, t.FogFactor));
								fogfactor = t.FogFactor;
							}
						}

                        graphics.SetUniform(UniformName.sectorfogcolor, t.Thing.Sector.FogColor);
                        graphics.SetUniform(UniformName.vertexColor, vertexcolor);
                        graphics.SetUniform(UniformName.highlightcolor, CalculateHighlightColor((t == highlighted) && showhighlight, (t.Selected && showselection)));

                        graphics.SetUniform(UniformName.stencilColor, t.StencilColor.ToColorValue());

                        graphics.SetUniform(UniformName.desaturation, (float)t.Thing.Sector.Desaturation);

						graphics.SetUniform(UniformName.world, world);

                        graphics.SetVertexBuffer(t.GeometryBuffer);

						graphics.Draw(PrimitiveType.TriangleList, t.SpriteVertexOffset, t.Triangles);
					}
				}

                graphics.SetUniform(UniformName.stencilColor, new Color4(1f, 1f, 1f, 0f));

                graphics.SetSamplerState(TextureAddress.Wrap);
				graphics.SetCullMode(Cull.Clockwise);
			}
		}

		private Matrix CreateThingPositionMatrix(VisualThing t)
		{
			ThingRenderMode rendermode = t.Thing.RenderMode;
			if((t.Thing.RenderMode == ThingRenderMode.MODEL || t.Thing.RenderMode == ThingRenderMode.VOXEL) &&
			   (General.Settings.GZDrawModelsMode == ModelRenderMode.NONE ||
			   (General.Settings.GZDrawModelsMode == ModelRenderMode.SELECTION && !t.Selected)))
			{
				rendermode = ThingRenderMode.NORMAL;
			}
			
			switch(rendermode)
			{
				case ThingRenderMode.NORMAL:
					if(t.Info.XYBillboard)
					{
						return Matrix.Translation(0f, 0f, -t.LocalCenterZ)
							* Matrix.RotationX((float)(Angle2D.PI - General.Map.VisualCamera.AngleZ))
							* Matrix.Translation(0f, 0f, t.LocalCenterZ)
							* billboard
							* t.Position;
					}
					Matrix spriteposition = billboard;
					Matrix thingposition = t.Position;
					spriteposition.M41 = thingposition.M41;
					spriteposition.M42 = thingposition.M42;
					spriteposition.M43 = thingposition.M43;
					return spriteposition;

				case ThingRenderMode.FLATSPRITE:
				case ThingRenderMode.WALLSPRITE:
				case ThingRenderMode.MODEL:
				case ThingRenderMode.VOXEL:
					return t.Position;

				default: throw new NotImplementedException("Unknown ThingRenderMode");
			}
		}

		private void RenderCoronas()
		{
			graphics.SetAlphaBlendEnable(true);
			graphics.SetAlphaTestEnable(false);
			graphics.SetZWriteEnable(false);
			graphics.SetSourceBlend(Blend.SourceAlpha);
			graphics.SetDestinationBlend(Blend.InverseSourceAlpha);
			graphics.SetCullMode(Cull.None);
			graphics.SetSamplerState(TextureAddress.Clamp);
			graphics.SetShader(ShaderName.world3d_fullbright);
			graphics.SetUniform(UniformName.lightsEnabled, false);
			graphics.SetUniform(UniformName.desaturation, 0.0f);
			graphics.SetUniform(UniformName.skew, new Vector2f());
			graphics.SetUniform(UniformName.stencilColor, new Color4(1f, 1f, 1f, 0f));
			graphics.SetUniform(UniformName.highlightcolor, new Color4());

			long currenttexture = long.MinValue;
			for(int i = 0; i < coronathings.Count; i++)
			{
				VisualThing t = coronathings[i];
				if(t.CoronaBuffer == null || t.CoronaTexture == null || t.CoronaTexture is UnknownImage) continue;

				if(t.CoronaTexture.LongName != currenttexture)
				{
					Texture texture = UseIndexedTexture ? t.CoronaTexture.IndexedTexture : t.CoronaTexture.Texture;
					graphics.SetTexture(texture);
					graphics.SetUniform(UniformName.drawPaletted, texture.UserData == ImageData.TEXTURE_INDEXED);
					currenttexture = t.CoronaTexture.LongName;
				}

				Matrix coronaposition = billboard;
				Matrix thingposition = t.Position;
				coronaposition.M41 = thingposition.M41;
				coronaposition.M42 = thingposition.M42;
				coronaposition.M43 = thingposition.M43;
				graphics.SetUniform(UniformName.world, coronaposition);
				graphics.SetVertexBuffer(t.CoronaBuffer);
				graphics.Draw(PrimitiveType.TriangleList, 0, t.CoronaTriangles);
			}

			graphics.SetSamplerState(TextureAddress.Wrap);
			graphics.SetCullMode(Cull.Clockwise);
		}

        private float CosDeg(float angle)
        {
            return (float)Math.Cos(Angle2D.DegToRad(angle));
        }

        private void RenderModels(bool trans, List<VisualThing> lights) 
		{
			ShaderName shaderpass = (fullbrightness ? ShaderName.world3d_fullbright : ShaderName.world3d_main_vertexcolor);
			ShaderName currentshaderpass = shaderpass;
			ShaderName highshaderpass = (ShaderName)(shaderpass + 2);

            RenderPass currentpass = RenderPass.Solid;

            graphics.SetShader(currentshaderpass);

            Vector4f[] lightColor = lightcolors;
            Vector4f[] lightPosAndRadius = lightpositionsandradii;
            Vector4f[] lightOrientation = lightorientations;
            Vector2f[] light2Radius = lightspotradii;
            Vector2f[] lightStrengthAndLinearity = lightstrengthsandlinearities;

            graphics.SetUniform(UniformName.lightsEnabled, lights.Count > 0);
            graphics.SetUniform(UniformName.ignoreNormals, true);
			
            graphics.SetUniform(UniformName.useLightStrength, General.Map.Data.MapInfo.LightAttenuationMode == "InverseSquare");

			ResetGatheredLightSet();

            List<VisualThing> things;
            if (trans)
            {
				Vector3D sortcameraposition = cameraposition;
				for(int i = 0; i < translucentmodelthings.Count; i++)
					translucentmodelthings[i].SortDistance = GetThingSortDistance(translucentmodelthings[i], sortcameraposition);
				translucentmodelthings.Sort((vt1, vt2) => CompareSortDistance(vt2.SortDistance, vt1.SortDistance));
                things = translucentmodelthings;
            }
            else
            {
				opaquemodelthings.Clear();
                foreach (KeyValuePair<ModelData, List<VisualThing>> group in maskedmodelthings)
                    foreach (VisualThing t in group.Value)
						opaquemodelthings.Add(t);
				things = opaquemodelthings;
            }
            
			foreach(VisualThing t in things) 
			{

                if (trans)
                {
                    if (t.RenderPass != currentpass)
                    {
                        switch (t.RenderPass)
                        {
                            case RenderPass.Additive:
                                graphics.SetDestinationBlend(Blend.One);
                                break;

                            case RenderPass.Alpha:
                                graphics.SetDestinationBlend(Blend.InverseSourceAlpha);
                                break;
                        }

                        currentpass = t.RenderPass;
                    }
                }

				if (t.Info.DistanceCheckSq < double.MaxValue)
				{
					t.CalculateCameraDistance(cameraposition);

					if (t.CameraDistance > t.Info.DistanceCheckSq)
						continue;
				}
					
				Color4 vertexcolor = new Color4(t.VertexColor);

                graphics.SetUniform(UniformName.vertexColor, vertexcolor);

				ShaderName wantedshaderpass = ((((t == highlighted) && showhighlight) || (t.Selected && showselection)) ? highshaderpass : shaderpass);

				if (General.Settings.GZDrawFog && !fullbrightness && !General.Settings.ClassicRendering && t.Thing.Sector != null && t.Thing.Sector.FogMode != SectorFogMode.NONE)
					wantedshaderpass += 8;

				if (currentshaderpass != wantedshaderpass)
				{
					graphics.SetShader(wantedshaderpass);
					currentshaderpass = wantedshaderpass;
				}

                graphics.SetUniform(UniformName.highlightcolor, CalculateHighlightColor((t == highlighted) && showhighlight, (t.Selected && showselection)));

				ModelData modeldata = General.Map.Data.ModeldefEntries[t.Thing.Type];
				double objectscale = t.Thing.GetEffectiveObjectScale();
				double sx = t.Thing.ScaleX * t.Thing.ActorScale.Width * objectscale;
				double sy = t.Thing.ScaleY * t.Thing.ActorScale.Height * objectscale;
                
				Matrix modelscale = Matrix.Scaling((float)sx, (float)sx, (float)sy);
				Matrix modelrotation = Matrix.RotationY((float)-t.Thing.RollRad) * Matrix.RotationX((float)-t.Thing.PitchRad) * Matrix.RotationZ((float)t.Thing.Angle);

				if(modeldata.UseRotationCenter)
					world = modeldata.Transform * modelscale * Matrix.Translation(-modeldata.RotationCenter) * modelrotation * Matrix.Translation(modeldata.RotationCenter) * t.Position;
				else
					world = modeldata.Transform * modelscale * modelrotation  * t.Position;
                graphics.SetUniform(UniformName.world, world);

                if (wantedshaderpass > ShaderName.world3d_p7)
				{
					graphics.SetUniform(UniformName.modelnormal, modeldata.TransformRotation * modelrotation);
                    if (t.Thing.Sector != null) graphics.SetUniform(UniformName.sectorfogcolor, t.Thing.Sector.FogColor);
                    graphics.SetUniform(UniformName.campos, new Vector4f((float)cameraposition.x, (float)cameraposition.y, (float)cameraposition.z, t.FogFactor));
				}

                if (t.Thing.Sector != null)
                    graphics.SetUniform(UniformName.desaturation, (float)t.Thing.Sector.Desaturation);
                else graphics.SetUniform(UniformName.desaturation, 0.0f);

                int lightIndex = GatherIntersectingLights(t.BoundingBox);

                bool havelights = (lightIndex > 0);

				if (PrepareGatheredLightShaderData(lightIndex))
                {
                    graphics.SetUniform(UniformName.lightColor, lightColor);
                    if (havelights)
                    {
                        graphics.SetUniform(UniformName.lightPosAndRadius, lightPosAndRadius);
                        graphics.SetUniform(UniformName.lightOrientation, lightOrientation);
                        graphics.SetUniform(UniformName.light2Radius, light2Radius);
                        graphics.SetUniform(UniformName.lightStrengthAndLinearity, lightStrengthAndLinearity);
                    }
                }
                GZModel model = General.Map.Data.ModeldefEntries[t.Thing.Type].Model;
                for (int j = 0; j < model.Meshes.Count; j++)
                {
                    graphics.SetTexture(model.Textures[j]);

                    model.Meshes[j].Draw(graphics);
                }
			}

            graphics.SetUniform(UniformName.lightsEnabled, false);

        }

		private void RenderSky(IEnumerable<VisualGeometry> geo)
		{
			VisualSector sector = null;
			
			graphics.SetShader(ShaderName.world3d_skybox);
			graphics.SetTexture(General.Map.Data.SkyBox);
			graphics.SetUniform(UniformName.campos, new Vector4f((float)cameraposition.x, (float)cameraposition.y, (float)cameraposition.z, 0f));

			foreach(VisualGeometry g in geo)
			{
				if(!object.ReferenceEquals(g.Sector, sector))
				{
					if(g.Sector.NeedsUpdateGeo) g.Sector.Update(graphics);

					if(g.Sector.GeometryBuffer != null && g.Sector.Sector.Map != null)
					{
						sector = g.Sector;

						graphics.SetVertexBuffer(sector.GeometryBuffer);
					}
					else
					{
						sector = null;
					}
				}

				if(sector != null)
				{
					graphics.SetUniform(UniformName.highlightcolor, CalculateHighlightColor((g == highlighted) && showhighlight, (g.Selected && showselection)));
					graphics.Draw(PrimitiveType.TriangleList, g.VertexOffset, g.Triangles);
				}
			}
		}

        private float Smoothstep(float edge0, float edge1, float x)
        {
            double t = Math.Min(Math.Max((x - edge0) / (edge1 - edge0), 0.0), 1.0);
            return (float)(t * t * (3.0 - 2.0 * t));
        }

		private float clamp(float v, float mn, float mx)
		{
			return Math.Min(Math.Max(v, mn), mx);
		}

		private float mix(float a, float b, float v)
		{
			return a * (1 - v) + b * v;
		}

		float inverseSquareDistanceAttenuation(float dist, float radius, float strength, float linearity)
		{
			float a = dist / radius;
			float b = clamp(1.0f - a * a * a * a, 0.0f, 1.0f);
			return mix((b * b) / (dist * dist + 1.0f) * strength, clamp((radius - dist) / radius, 0.0f, 1.0f), linearity);
		}

		private Color4 GetLitColorForThing(VisualThing t) 
		{
			Color4 litColor = new Color4();
			DynamicLightData owndata;
			bool dontlightself = General.Map.Data.GldefsEntries.TryGetValue(t.Thing.Type, out owndata)
				&& owndata.DontLightSelf;
			Vector3f thingcenter = t.Center;
			bool inversesquare = General.Map.Data.MapInfo.LightAttenuationMode == "InverseSquare";
			foreach(VisualThing lt in lightthings)
			{
				if(dontlightself && t.Thing.Index == lt.Thing.Index)
					continue;

				Vector3f lightcenter = lt.Center;
				float lightradius = lt.LightRadius;
				float distSquared = Vector3f.DistanceSquared(lightcenter, thingcenter);
                float radiusSquared = lightradius * lightradius;
				if(distSquared < radiusSquared) 
				{
                    int sign = (lt.LightType.LightRenderStyle == GZGeneral.LightRenderStyle.SUBTRACTIVE ? -1 : 1);
					Vector3f L = thingcenter - lightcenter;
                    float dist = L.Length();
					float attn;
					
					if(inversesquare)
					{
						float diameter = lightradius * 2;
						attn = inverseSquareDistanceAttenuation(Math.Max(dist, (float)Math.Sqrt(lightradius) * 2), diameter, Math.Min(1500.0f, (diameter * diameter) / 10), lt.LightLinearity);
					}
					else
					{
						attn = 1 - dist / lightradius;
					}

                    float scaler = attn * lt.LightColor.Alpha;

                    if (lt.LightType.LightType == GZGeneral.LightType.SPOT)
                    {
                        Vector3f lookAt = lt.VectorLookAt;
                        L.Normalize();
                        float cosDir = Vector3f.Dot(-L, lookAt);
                        scaler *= (float)Smoothstep(CosDeg(lt.LightSpotRadius2), CosDeg(lt.LightSpotRadius1), cosDir);
                    }

                    if (scaler > 0)
                    {
                        litColor.Red += lt.LightColor.Red * scaler * sign;
                        litColor.Green += lt.LightColor.Green * scaler * sign;
                        litColor.Blue += lt.LightColor.Blue * scaler * sign;
                    }
				}
			}

			return litColor;
		}

		private Color4 CalculateHighlightColor(bool ishighlighted, bool isselected)
		{
			if(!ishighlighted && !isselected) return new Color4();
			Color4 highlightcolor = isselected ? General.Colors.Selection.ToColorValue() : General.Colors.Highlight.ToColorValue();
			highlightcolor.Alpha = ishighlighted ? highlightglowinv : highlightglow;
			return highlightcolor;
		}
		
		public void Finish()
		{
			General.Plugins.OnPresentDisplayBegin();

			graphics.FinishRendering();
			double cpuframemilliseconds = (System.Diagnostics.Stopwatch.GetTimestamp() - renderframestart)
				* 1000.0 / System.Diagnostics.Stopwatch.Frequency;
			long presentstart = System.Diagnostics.Stopwatch.GetTimestamp();
			graphics.Present();
			double presentmilliseconds = (System.Diagnostics.Stopwatch.GetTimestamp() - presentstart)
				* 1000.0 / System.Diagnostics.Stopwatch.Frequency;
			highlighted = null;

			int fpslimit = General.Settings.VisualModeFPSLimit;
			double targetmilliseconds = 1000.0 / (fpslimit > 0 ? fpslimit : 144.0);
			if(cpuframemilliseconds < targetmilliseconds * 0.55)
				adaptiveuploadcount = Math.Min(32, adaptiveuploadcount + 4);
			else if(cpuframemilliseconds > targetmilliseconds * 0.85)
				adaptiveuploadcount = Math.Max(2, adaptiveuploadcount / 2);

			if(General.Settings.VisualModeVSync && fpslimit >= 100 && !highfpsvsyncfallbackattempted)
			{
				frametimingcputotal += cpuframemilliseconds;
				frametimingpresenttotal += presentmilliseconds;
				frametimingcount++;
				double timingwindowmilliseconds = (System.Diagnostics.Stopwatch.GetTimestamp() - frametimingwindowstart)
					* 1000.0 / System.Diagnostics.Stopwatch.Frequency;
				if(timingwindowmilliseconds >= 2000.0 && frametimingcount > 0)
				{
						double averagecpu = frametimingcputotal / frametimingcount;
						double averagepresent = frametimingpresenttotal / frametimingcount;
					lastaveragecpumilliseconds = averagecpu;
					lastaveragepresentmilliseconds = averagepresent;
					if(averagepresent > targetmilliseconds * 1.35
						&& averagecpu < targetmilliseconds * 1.25)
					{
						highfpsvsyncfallbackattempted = true;
						if(graphics.UseSoftwareFramePacingForHighFrameRate())
							General.WriteLogLine("Visual Mode bypassed a slow OpenGL VSync wait (render "
								+ averagecpu.ToString("0.0") + " ms, present "
								+ averagepresent.ToString("0.0") + " ms) and retained the "
								+ fpslimit + " FPS software cap");
					}

					frametimingwindowstart = System.Diagnostics.Stopwatch.GetTimestamp();
					frametimingcputotal = 0.0;
					frametimingpresenttotal = 0.0;
					frametimingcount = 0;
				}
			}
			else if(!General.Settings.VisualModeVSync || fpslimit < 100)
			{
				highfpsvsyncfallbackattempted = false;
				frametimingwindowstart = System.Diagnostics.Stopwatch.GetTimestamp();
				frametimingcputotal = 0.0;
				frametimingpresenttotal = 0.0;
				frametimingcount = 0;
			}
		}

		private void RenderSkyDepthMask(IEnumerable<VisualGeometry> geo)
		{
			VisualSector sector = null;
			graphics.SetShader(ShaderName.world3d_constant_color);
			graphics.SetTexture(null);
			graphics.SetUniform(UniformName.vertexColor, new Color4(0f, 0f, 0f, 0f));
			graphics.SetAlphaBlendEnable(true);
			graphics.SetAlphaTestEnable(false);
			graphics.SetSourceBlend(Blend.SourceAlpha);
			graphics.SetDestinationBlend(Blend.InverseSourceAlpha);
			graphics.SetZWriteEnable(true);

			foreach(VisualGeometry g in geo)
			{
				if(!object.ReferenceEquals(g.Sector, sector))
				{
					if(g.Sector.NeedsUpdateGeo) g.Sector.Update(graphics);
					if(g.Sector.GeometryBuffer != null && g.Sector.Sector.Map != null)
					{
						sector = g.Sector;
						graphics.SetVertexBuffer(sector.GeometryBuffer);
					}
					else
					{
						sector = null;
					}
				}

				if(sector != null)
					graphics.Draw(PrimitiveType.TriangleList, g.VertexOffset, g.Triangles);
			}

			graphics.SetZWriteEnable(false);
			sector = null;
			foreach(VisualGeometry g in geo)
			{
				bool ishighlighted = (g == highlighted) && showhighlight;
				bool isselected = g.Selected && showselection;
				if(!ishighlighted && !isselected) continue;

				if(!object.ReferenceEquals(g.Sector, sector))
				{
					if(g.Sector.NeedsUpdateGeo) g.Sector.Update(graphics);
					if(g.Sector.GeometryBuffer != null && g.Sector.Sector.Map != null)
					{
						sector = g.Sector;
						graphics.SetVertexBuffer(sector.GeometryBuffer);
					}
					else
					{
						sector = null;
					}
				}

				if(sector != null)
				{
					graphics.SetUniform(UniformName.vertexColor, CalculateHighlightColor(ishighlighted, isselected));
					graphics.Draw(PrimitiveType.TriangleList, g.VertexOffset, g.Triangles);
				}
			}
		}
		
		#endregion
		
		#region ================== Rendering
		
		public void SetHighlightedObject(IVisualPickable obj)
		{
			highlighted = obj;
		}
		
		public void AddSectorGeometry(VisualGeometry g)
		{
			if(g != null && IsRenderableSector(g.Sector) && g.Texture != null && g.Triangles > 0)
			{
				if(g.RenderAsSky && General.Settings.GZDrawSky)
				{
					skygeo.Add(g);
				}
				else
				{
					switch(g.RenderPass)
					{
						case RenderPass.Solid:
							List<VisualGeometry> solidgroup;
							if(!solidgeo.TryGetValue(g.Texture, out solidgroup))
							{
								solidgroup = AcquireGeometryGroup();
								solidgeo.Add(g.Texture, solidgroup);
							}
							solidgroup.Add(g);
							break;

						case RenderPass.Mask:
							List<VisualGeometry> maskgroup;
							if(!maskedgeo.TryGetValue(g.Texture, out maskgroup))
							{
								maskgroup = AcquireGeometryGroup();
								maskedgeo.Add(g.Texture, maskgroup);
							}
							maskgroup.Add(g);
							break;

						case RenderPass.Additive:
						case RenderPass.Alpha:
							translucentgeo.Add(g);
							break;

						default:
							throw new NotImplementedException("Geometry rendering of " + g.RenderPass + " render pass is not implemented!");
					}
				}
			}
		}

		public void AddThingGeometry(VisualThing t)
		{
			if(!IsRenderableThing(t)) return;

			t.Update();
			if(t.HasCoronaPreview) coronathings.Add(t);

			if (General.Settings.GZDrawLightsMode != LightRenderMode.NONE && !fullbrightness && t.LightType != null)
			{
				t.UpdateLightRadius();
                if (t.LightRadius > 0)
				{
                    if (t.LightType != null && t.LightType.LightAnimated)
                        t.UpdateBoundingBox();
					lightthings.Add(t);
				}
			}

			if((t.Thing.RenderMode == ThingRenderMode.MODEL || t.Thing.RenderMode == ThingRenderMode.VOXEL) && 
				(General.Settings.GZDrawModelsMode == ModelRenderMode.ALL ||
				 General.Settings.GZDrawModelsMode == ModelRenderMode.ACTIVE_THINGS_FILTER ||
				(General.Settings.GZDrawModelsMode == ModelRenderMode.SELECTION && t.Selected))) 
			{
                if (t.RenderPass == RenderPass.Mask ||
                    t.RenderPass == RenderPass.Solid ||
                    (t.RenderPass == RenderPass.Alpha && (t.VertexColor & 0xFF000000) == 0xFF000000))
				{
					ModelData mde = General.Map.Data.ModeldefEntries[t.Thing.Type];
					List<VisualThing> modelgroup;
					if(!maskedmodelthings.TryGetValue(mde, out modelgroup))
					{
						modelgroup = AcquireThingGroup();
						maskedmodelthings.Add(mde, modelgroup);
					}
					modelgroup.Add(t);
                }
                else if (t.RenderPass == RenderPass.Alpha || t.RenderPass == RenderPass.Additive)
                {
                    translucentmodelthings.Add(t);
                }
                else
                {
                    throw new NotImplementedException("Thing model rendering of " + t.RenderPass + " render pass is not implemented!");
                }
			}
			else 
			{
				t.UpdateSpriteFrame();

				if(t.Texture != null)
				{
					switch(t.RenderPass)
					{
						case RenderPass.Solid:
							List<VisualThing> solidthinggroup;
							if(!solidthings.TryGetValue(t.Texture, out solidthinggroup))
							{
								solidthinggroup = AcquireThingGroup();
								solidthings.Add(t.Texture, solidthinggroup);
							}
							solidthinggroup.Add(t);
							break;

						case RenderPass.Mask:
							List<VisualThing> maskedthinggroup;
							if(!maskedthings.TryGetValue(t.Texture, out maskedthinggroup))
							{
								maskedthinggroup = AcquireThingGroup();
								maskedthings.Add(t.Texture, maskedthinggroup);
							}
							maskedthinggroup.Add(t);
							break;

						case RenderPass.Additive:
						case RenderPass.Alpha:
							translucentthings.Add(t);
							break;

						default:
							throw new NotImplementedException("Thing rendering of " + t.RenderPass + " render pass is not implemented!");
					}
				}
			}

			allthings.Add(t);
		}

		public void SetVisualVertices(List<VisualVertex> verts) { visualvertices = verts; }

		public void SetVisualSlopeHandles(ICollection<VisualSlope> handles) { visualslopehandles = handles; }

		public void SetEventLines(List<Line3D> lines)
		{
			eventlines = lines ?? new List<Line3D>();
			eventlinesdirty = true;
		}

		public void SetHelperLines(List<Line3D> lines)
		{
			helperlines = lines ?? new List<Line3D>();
			helperlinesdirty = true;
		}

		private static bool BoundingBoxesIntersect(Vector3D[] bbox1, Vector3D[] bbox2)
		{
			Vector3D center1 = bbox1[0];
			Vector3D center2 = bbox2[0];
			Vector3D minimum1 = bbox1[1];
			Vector3D minimum2 = bbox2[1];

			return (center1.x - minimum1.x) + (center2.x - minimum2.x) >= Math.Abs(center1.x - center2.x)
				&& (center1.y - minimum1.y) + (center2.y - minimum2.y) >= Math.Abs(center1.y - center2.y)
				&& (center1.z - minimum1.z) + (center2.z - minimum2.z) >= Math.Abs(center1.z - center2.z);
		}

		private static bool HasIntersectingLight(VisualGeometry geometry, List<VisualThing> lights)
		{
			for(int i = 0; i < lights.Count; i++)
				if(BoundingBoxesIntersect(geometry.BoundingBox, lights[i].BoundingBox)) return true;
			return false;
		}

		public void RenderCrosshair()
		{
			world = Matrix.Identity;
            graphics.SetUniform(UniformName.world, world);

            graphics.SetCullMode(Cull.None);
			graphics.SetZEnable(false);
			graphics.SetAlphaBlendEnable(true);
			graphics.SetAlphaTestEnable(false);
			graphics.SetSourceBlend(Blend.SourceAlpha);
			graphics.SetDestinationBlend(Blend.InverseSourceAlpha);
            graphics.SetShader(ShaderName.display2d_normal);
            graphics.SetUniform(UniformName.projection, world * view2d);
            graphics.SetUniform(UniformName.rendersettings, new Vector4f(1.0f, 1.0f, 0.0f, 1.0f));
            graphics.SetSamplerFilter(General.Settings.VisualBilinear ? TextureFilter.Linear : TextureFilter.Nearest);

            if (crosshairbusy)
			{
				graphics.SetTexture(General.Map.Data.CrosshairBusy3D.Texture);
			}
			else
			{
				graphics.SetTexture(General.Map.Data.Crosshair3D.Texture);
			}
			
            graphics.Draw(PrimitiveType.TriangleStrip, 0, 2, crosshairverts);

			if (General.Settings.ShowFPS)
				General.Map.Renderer2D.RenderText(fpsLabel);
        }

        public void SetFogMode(bool usefog)
		{
            if (usefog)
            {
                graphics.SetUniform(UniformName.fogsettings, new Vector4f(General.Settings.ViewDistance * FOG_RANGE, General.Settings.ViewDistance, 0.0f, 0.0f));
            }
            else
            {
                graphics.SetUniform(UniformName.fogsettings, new Vector4f(-1.0f));
            }
		}

		public void SetCrosshairBusy(bool busy)
		{
			crosshairbusy = busy;
		}
		
		#endregion
	}
}
