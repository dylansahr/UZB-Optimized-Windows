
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
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Rendering;

#endregion

namespace CodeImp.DoomBuilder.Data
{
	public abstract unsafe class ImageData : IDisposable
	{
		#region ================== Constants

		public const int TEXTURE_INDEXED = 1;
		#endregion
		
		#region ================== Variables
		
		protected string name;
		protected long longname;
		protected int width;
		protected int height;
		protected int offsetx;
		protected int offsety;
		protected Vector2D scale;
		protected bool worldpanning;
		private bool usecolorcorrection;
		protected string filepathname;
		protected string shortname;
		protected string virtualname;
		protected string displayname;
		protected bool istranslucent;
		protected bool ismasked;
		protected bool hasLongName;
		protected bool hasPatchWithSameName;
		protected int namewidth;
		protected int shortnamewidth;
		protected bool wantIndexed;
		protected TextureNamespace texturenamespace;

		private static int hashcounter;
		private readonly int hashcode;

        private ImageLoadState previewstate;
        private ImageLoadState imagestate;
        private bool loadfailed;
		private int prioritizeuicompletion;
		private Action pendinguicompletion;

        private BitArray alphatest;
        private int alphatestWidth = 64;
        private int alphatestHeight = 64;

        private Bitmap loadedbitmap;
        private Bitmap uncorrectedbitmap;
        private Bitmap previewbitmap;
        private Bitmap spritepreviewbitmap;

        private int mipmaplevels;
		protected bool dynamictexture;
		private Texture texture;
		private Texture indexedTexture;
		
		protected bool isdisposed;
		
		#endregion
		
		#region ================== Properties
		
		public string Name { get { return name; } }
		public long LongName { get { return longname; } }
		public string ShortName { get { return shortname; } }
		public string FilePathName { get { return filepathname; } }
		public string VirtualName { get { return virtualname; } }
		public string DisplayName { get { return displayname; } }
		public TextureNamespace TextureNamespace { get { return texturenamespace; } }
		public bool IsTranslucent { get { return istranslucent; } }
		public bool IsMasked { get { return ismasked; } }
		public bool HasPatchWithSameName { get { return hasPatchWithSameName; } }
		internal bool HasLongName { get { return hasLongName; } }
		public bool UseColorCorrection { get { return usecolorcorrection; } set { usecolorcorrection = value; } }
		public Texture Texture { get { return GetTexture(false); } }
		public Texture IndexedTexture { get { return GetTexture(true); } }
		public bool IsPreviewLoaded
        {
            get
            {
                if (previewstate == ImageLoadState.None)
                    General.Map.Data.QueueLoadPreview(this);

                return (previewstate == ImageLoadState.Ready);
            }
        }

		public bool IsImageLoaded
        {
            get
            {
                if (imagestate == ImageLoadState.None)
                    General.Map.Data.QueueLoadImage(this);

                return (imagestate == ImageLoadState.Ready);
            }
        }

		public void RequestPriorityLoad()
		{
			if(!isdisposed && imagestate != ImageLoadState.Ready && General.Map != null && General.Map.Data != null)
				General.Map.Data.QueueLoadVisibleImage(this);
		}

		public void RequestImmediateLoad()
		{
			if(!isdisposed && imagestate != ImageLoadState.Ready && General.Map != null && General.Map.Data != null)
				General.Map.Data.QueueLoadImmediateImage(this);
		}

		internal void PrioritizeUICompletion()
		{
			if(System.Threading.Interlocked.Exchange(ref prioritizeuicompletion, 1) != 0) return;
			Action pending = System.Threading.Volatile.Read(ref pendinguicompletion);
			if(pending != null) General.MainWindow.PrioritizeQueuedUIAction(pending);
		}
		public bool LoadFailed { get { return loadfailed; } }
		public bool IsDisposed { get { return isdisposed; } }
		public bool AllowUnload { get; set; }
		public ImageLoadState ImageState { get { return imagestate; } internal set { imagestate = value; } }
		public ImageLoadState PreviewState { get { return previewstate; } internal set { previewstate = value; } }
		public bool UsedInMap { get; internal set; }
		public int MipMapLevels { get { return mipmaplevels; } set { mipmaplevels = value; } }
		public virtual int Width { get { return width; } }
		public virtual int Height { get { return height; } }
		public int OffsetX { get { return offsetx; } }
		public int OffsetY { get { return offsety; } }
		public virtual float ScaledWidth { get { return (float)Math.Round(width * scale.x); } }
		public virtual float ScaledHeight { get { return (float)Math.Round(height * scale.y); } }
		public virtual Vector2D Scale { get { return scale; } }
		public bool WorldPanning { get { return worldpanning; } }
		public int NameWidth { get { EnsureNamesWidth(); return namewidth; } }
		public int ShortNameWidth { get { EnsureNamesWidth(); return shortnamewidth; } }

		#endregion

		#region ================== Constructor / Disposer

		protected ImageData()
		{
			usecolorcorrection = true;
			AllowUnload = true;

			hashcode = hashcounter++;
		}

		~ImageData()
		{
			this.Dispose();
		}
		
		public virtual void Dispose()
		{
			if(!isdisposed)
			{
                loadedbitmap?.Dispose();
                previewbitmap?.Dispose();
                uncorrectedbitmap?.Dispose();
                spritepreviewbitmap?.Dispose();
                texture?.Dispose();
                indexedTexture?.Dispose();
                loadedbitmap = null;
                previewbitmap = null;
                uncorrectedbitmap = null;
                spritepreviewbitmap = null;
				texture = null;
					
				imagestate = ImageLoadState.None;
				previewstate = ImageLoadState.None;
				isdisposed = true;
			}
		}
		
		#endregion
		
		#region ================== Management
		
		protected virtual void SetName(string name)
		{
			this.name = name;
			this.filepathname = name;
			this.shortname = name;
			this.virtualname = name;
			this.displayname = name;
			this.longname = Lump.MakeLongName(name);

			InvalidateNamesWidth();
		}

		protected void InvalidateNamesWidth()
		{
			namewidth = -1;
			shortnamewidth = -1;
		}

		private void EnsureNamesWidth()
		{
			if(namewidth >= 0 && shortnamewidth >= 0) return;
			namewidth = (int)Math.Ceiling(General.Interface.MeasureString(name, SystemFonts.MessageBoxFont, 10000, StringFormat.GenericTypographic).Width) + 6;
			shortnamewidth = (int)Math.Ceiling(General.Interface.MeasureString(shortname, SystemFonts.MessageBoxFont, 10000, StringFormat.GenericTypographic).Width) + 6;
		}

        public int GetAlphaTestWidth()
        {
            return alphatestWidth;
        }

        public int GetAlphaTestHeight()
        {
            return alphatestHeight;
        }

        public bool AlphaTestPixel(int x, int y)
        {
            if (alphatest != null)
                return alphatest.Get(x + y * alphatestWidth);
            else
                return true;
        }

        public Image GetBackgroundBitmap()
        {
            return LocalGetBitmap(usecolorcorrection);
        }

        public Bitmap GetSkyboxBitmap()
        {
            return LocalGetBitmap(usecolorcorrection);
        }

        public Bitmap ExportBitmap()
        {
            return LocalGetBitmap(usecolorcorrection);
        }

        public Bitmap GetSpritePreview()
        {
            if (spritepreviewbitmap == null)
                spritepreviewbitmap = LocalGetBitmap(usecolorcorrection);
            return spritepreviewbitmap;
        }

		public Bitmap LocalGetBitmap(bool withcolorcorrection)
		{

			LocalLoadResult result = LocalLoadImage();
			if (result.messages.Any(x => x.Type == ErrorType.Error))
			{
				return Properties.Resources.Failed;
			}
			ConvertImageFormat(result, withcolorcorrection);
			return result.bitmap;
		}

		public void LoadImageNow()
        {
			LoadImageNow(true);
        }

		public void LoadImageNow(bool notify)
		{
			if (imagestate != ImageLoadState.Ready)
			{
				imagestate = ImageLoadState.Loading;
				LoadImage(notify);
			}
		}

		internal void BackgroundLoadImage(Action completed)
        {
            LoadImage(true, completed);
        }

		protected void LoadImage(bool notify)
		{
			LoadImage(notify, null);
		}

		private void LoadImage(bool notify, Action completed)
		{
			if(isdisposed || (imagestate == ImageLoadState.Ready && previewstate != ImageLoadState.Loading))
			{
				if(completed != null) completed();
                return;
			}

			LocalLoadResult loadResult = null;
			try
			{
				loadResult = LocalLoadImage();
				PrepareLoadResult(loadResult, usecolorcorrection);
			}
			catch(System.Threading.ThreadInterruptedException) { throw; }
			catch(Exception ex)
			{
				loadResult?.bitmap?.Dispose();
				loadResult?.uncorrected?.Dispose();
				loadResult?.preview?.Dispose();
				loadResult = new LocalLoadResult(new Bitmap(Properties.Resources.Failed),
					"Unable to load image \"" + name + "\": " + ex.GetType().Name + ": " + ex.Message);
				PrepareLoadResult(loadResult, false);
			}

            bool onlyPreview = false;
            if (imagestate != ImageLoadState.Loading)
            {
                loadResult.bitmap?.Dispose();
                loadResult.bitmap = null;
                loadResult.uncorrected?.Dispose();
                loadResult.uncorrected = null;
                onlyPreview = true;
            }

			bool prioritycompletion = (System.Threading.Interlocked.Exchange(ref prioritizeuicompletion, 0) != 0);
			Action applyresult = null;
			applyresult = () =>
            {
				try
				{
					ApplyLoadResult(loadResult, onlyPreview, notify);
				}
				finally
				{
					System.Threading.Interlocked.CompareExchange(ref pendinguicompletion, null, applyresult);
					if(completed != null) completed();
				}
			};
			System.Threading.Volatile.Write(ref pendinguicompletion, applyresult);
			General.MainWindow.RunOnUIThread(applyresult, prioritycompletion);
			if(System.Threading.Volatile.Read(ref prioritizeuicompletion) != 0)
				General.MainWindow.PrioritizeQueuedUIAction(applyresult);
        }

		private void PrepareLoadResult(LocalLoadResult result, bool correctcolors)
		{
			if(result.bitmap == null)
			{
				result.bitmap = new Bitmap(Properties.Resources.Failed);
				if(!result.messages.Any(message => message.Type == ErrorType.Error))
					result.messages.Add(new LogMessage(ErrorType.Error, "Unable to decode image \"" + name + "\"."));
			}
			if(wantIndexed) MakeUncorrectedImage(result);
			ConvertImageFormat(result, correctcolors);
			MakeImagePreview(result);
			MakeAlphaTestImage(result);
		}

		private void ApplyLoadResult(LocalLoadResult result, bool onlypreview, bool notify)
		{
			if(isdisposed)
			{
				result.bitmap?.Dispose();
				result.uncorrected?.Dispose();
				result.preview?.Dispose();
				return;
			}

			if(imagestate == ImageLoadState.Loading && !onlypreview)
			{
				foreach(LogMessage message in result.messages) General.ErrorLogger.Add(message.Type, message.Text);
				if(result.messages.Any(message => message.Type == ErrorType.Error)) loadfailed = true;
				loadedbitmap?.Dispose();
				uncorrectedbitmap?.Dispose();
				texture?.Dispose();
				indexedTexture?.Dispose();
				imagestate = ImageLoadState.Ready;
				loadedbitmap = result.bitmap;
				uncorrectedbitmap = result.uncorrected;
				alphatest = result.alphatest;
				alphatestWidth = result.alphatestWidth;
				alphatestHeight = result.alphatestHeight;
				if(result.uiThreadWork != null) result.uiThreadWork();
			}
			else
			{
				result.bitmap?.Dispose();
				result.uncorrected?.Dispose();
			}

			if(previewstate == ImageLoadState.Loading)
			{
				previewbitmap?.Dispose();
				previewstate = ImageLoadState.Ready;
				previewbitmap = result.preview;
			}
			else result.preview?.Dispose();

			if(notify)
			{
				if(this is SpriteImage || this is VoxelImage) General.MainWindow.SpriteDataLoaded(this.Name);
				else General.MainWindow.ImageDataLoaded(this);
			}
		}

        protected class LocalLoadResult
        {
            public LocalLoadResult(Bitmap bitmap, string error = null, Action uiThreadWork = null)
            {
                this.bitmap = bitmap;
                messages = new List<LogMessage>();
                if (error != null)
                    messages.Add(new LogMessage(ErrorType.Error, error));
                this.uiThreadWork = uiThreadWork;
            }

            public LocalLoadResult(Bitmap bitmap, IEnumerable<LogMessage> messages, Action uiThreadWork = null)
            {
                this.bitmap = bitmap;
                this.messages = messages.ToList();
                this.uiThreadWork = uiThreadWork;
            }

            public Bitmap bitmap;
            public Bitmap preview;
            public Bitmap uncorrected;
            public BitArray alphatest;
            public int alphatestWidth;
            public int alphatestHeight;
            public List<LogMessage> messages;
            public Action uiThreadWork;
        }

        protected abstract LocalLoadResult LocalLoadImage();
		
        protected class LogMessage
        {
            public LogMessage(ErrorType type, string text) { Type = type; Text = text; }
            public ErrorType Type { get; set; }
            public string Text { get; set; }
        }

        void ConvertImageFormat(LocalLoadResult loadResult, bool withcolorcorrection)
		{
            Bitmap bitmap = loadResult.bitmap;
			if(bitmap != null)
			{
				if(bitmap.PixelFormat != PixelFormat.Format32bppArgb)
				{
					Bitmap oldbitmap = bitmap;
					try
					{
						bitmap = new Bitmap(oldbitmap.Size.Width, oldbitmap.Size.Height, PixelFormat.Format32bppArgb);
						Graphics g = Graphics.FromImage(bitmap);
						g.PageUnit = GraphicsUnit.Pixel;
						g.CompositingQuality = CompositingQuality.HighQuality;
						g.InterpolationMode = InterpolationMode.NearestNeighbor;
						g.SmoothingMode = SmoothingMode.None;
						g.PixelOffsetMode = PixelOffsetMode.None;
						g.Clear(Color.Transparent);
						g.DrawImage(oldbitmap, 0, 0, oldbitmap.Size.Width, oldbitmap.Size.Height);
						g.Dispose();
						oldbitmap.Dispose();
					}
					catch(Exception e)
					{
						bitmap = oldbitmap;
						loadResult.messages.Add(new LogMessage(ErrorType.Warning, "Cannot lock image \"" + name + "\" for pixel format conversion. The image may not be displayed correctly.\n" + e.GetType().Name + ": " + e.Message));
					}
				}
					
				if(withcolorcorrection)
				{
					BitmapData bmpdata = null;
						
					try
					{
						bmpdata = bitmap.LockBits(new Rectangle(0, 0, bitmap.Size.Width, bitmap.Size.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
					}
					catch(Exception e)
					{
                        loadResult.messages.Add(new LogMessage(ErrorType.Warning, "Cannot lock image \"" + name + "\" for color correction. The image may not be displayed correctly.\n" + e.GetType().Name + ": " + e.Message));
					}

					if(bmpdata != null)
					{
						PixelColor* pixels = (PixelColor*)(bmpdata.Scan0.ToPointer());
						General.Colors.ApplyColorCorrection(pixels, bmpdata.Width * bmpdata.Height);
						bitmap.UnlockBits(bmpdata);
					}
				}
			}
			else
			{
				bitmap = new Bitmap(Properties.Resources.Failed);
			}

			if(bitmap != null)
			{
				width = bitmap.Size.Width;
				height = bitmap.Size.Height;

				if((scale.x == 0.0f) && (scale.y == 0.0f))
				{
					if((General.Map != null) && (General.Map.Config != null))
					{
						scale.x = General.Map.Config.DefaultTextureScale;
						scale.y = General.Map.Config.DefaultTextureScale;
					}
					else
					{
						scale.x = 1.0f;
						scale.y = 1.0f;
					}
				}

				if(!loadfailed)
				{
					if(General.Map != null && General.Map.Data != null && General.Map.Data.GlowingFlats != null &&
						General.Map.Data.GlowingFlats.ContainsKey(longname) &&
						General.Map.Data.GlowingFlats[longname].CalculateTextureColor)
					{
						BitmapData bmpdata = null;
						try
						{
							bmpdata = bitmap.LockBits(new Rectangle(0, 0, bitmap.Size.Width, bitmap.Size.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
						}
						catch(Exception e)
						{
                            loadResult.messages.Add(new LogMessage(ErrorType.Error, "Cannot lock image \"" + this.filepathname + "\" for glow color calculation. " + e.GetType().Name + ": " + e.Message));
						}

						if(bmpdata != null)
						{
							PixelColor* pixels = (PixelColor*)(bmpdata.Scan0.ToPointer());
							int numpixels = bmpdata.Width * bmpdata.Height;
							uint r = 0;
							uint g = 0;
							uint b = 0;

							for(PixelColor* cp = pixels + numpixels - 1; cp >= pixels; cp--)
							{
								r += cp->r;
								g += cp->g;
								b += cp->b;

								if(cp->a > 0 && cp->a < 255) istranslucent = true;
								else if(cp->a == 0) ismasked = true;
							}

							int br = (int)(r / numpixels);
							int bg = (int)(g / numpixels);
							int bb = (int)(b / numpixels);

							int max = Math.Max(br, Math.Max(bg, bb));

							if(max == 0)
							{
								General.Map.Data.GlowingFlats.Remove(longname);
							}
							else
							{
								br = Math.Min(255, br * 153 / max);
								bg = Math.Min(255, bg * 153 / max);
								bb = Math.Min(255, bb * 153 / max);

								General.Map.Data.GlowingFlats[longname].Color = new PixelColor(255, (byte)br, (byte)bg, (byte)bb);
								General.Map.Data.GlowingFlats[longname].CalculateTextureColor = false;
								if(!General.Map.Data.GlowingFlats[longname].Fullbright) General.Map.Data.GlowingFlats[longname].Brightness = (br + bg + bb) / 3;
							}

							bitmap.UnlockBits(bmpdata);
						}
					}
					else
					{
						BitmapData bmpdata = null;
						try
						{
							bmpdata = bitmap.LockBits(new Rectangle(0, 0, bitmap.Size.Width, bitmap.Size.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
						}
						catch(Exception e)
						{
                            loadResult.messages.Add(new LogMessage(ErrorType.Error, "Cannot lock image \"" + this.filepathname + "\" for translucency check. " + e.GetType().Name + ": " + e.Message));
						}

						if(bmpdata != null)
						{
							PixelColor* pixels = (PixelColor*)(bmpdata.Scan0.ToPointer());
							int numpixels = bmpdata.Width * bmpdata.Height;

							for(PixelColor* cp = pixels + numpixels - 1; cp >= pixels; cp--)
							{
								if(cp->a > 0 && cp->a < 255) istranslucent = true;
								else if(cp->a == 0) ismasked = true;
							}

							bitmap.UnlockBits(bmpdata);
						}
					}
				}
			}

            loadResult.bitmap = bitmap;
		}

        const int MAX_PREVIEW_SIZE = 256;

        private void MakeUncorrectedImage(LocalLoadResult loadResult)
        {
	        if (loadResult.bitmap == null)
		        return;
	        loadResult.uncorrected = new Bitmap(loadResult.bitmap);
        }

        private void MakeImagePreview(LocalLoadResult loadResult)
        {
            if (loadResult.bitmap == null)
                return;

            Bitmap image = loadResult.bitmap;
            Bitmap preview;

            int imagewidth = image.Width;
            int imageheight = image.Height;

            float scalex = (imagewidth > MAX_PREVIEW_SIZE) ? (MAX_PREVIEW_SIZE / (float)imagewidth) : 1.0f;
            float scaley = (imageheight > MAX_PREVIEW_SIZE) ? (MAX_PREVIEW_SIZE / (float)imageheight) : 1.0f;
            float scale = Math.Min(scalex, scaley);
            int previewwidth = (int)(imagewidth * scale);
            int previewheight = (int)(imageheight * scale);
            if (previewwidth < 1) previewwidth = 1;
            if (previewheight < 1) previewheight = 1;

            if (previewwidth == imagewidth && previewheight == imageheight && image.PixelFormat == PixelFormat.Format32bppArgb)
            {
                preview = new Bitmap(image);
            }
            else
            {
                preview = new Bitmap(previewwidth, previewheight, PixelFormat.Format32bppArgb);
                Graphics g = Graphics.FromImage(preview);
                g.PageUnit = GraphicsUnit.Pixel;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.None;

                Rectangle atlasrect = new Rectangle(0, 0, previewwidth, previewheight);
                RectangleF imgrect = General.MakeZoomedRect(new Size(imagewidth, imageheight), atlasrect);
                if (imgrect.Width < 1.0f)
                {
                    imgrect.X -= 0.5f - imgrect.Width * 0.5f;
                    imgrect.Width = 1.0f;
                }
                if (imgrect.Height < 1.0f)
                {
                    imgrect.Y -= 0.5f - imgrect.Height * 0.5f;
                    imgrect.Height = 1.0f;
                }
                g.DrawImage(image, imgrect);
                g.Dispose();
            }

            loadResult.preview = preview;
        }

        unsafe void MakeAlphaTestImage(LocalLoadResult loadResult)
        {
            if (loadResult.bitmap == null)
                return;

            int width = loadResult.bitmap.Width;
            int height = loadResult.bitmap.Height;
            loadResult.alphatestWidth = width;
            loadResult.alphatestHeight = height;

			if(!ismasked) return;

			BitmapData bmpdata = loadResult.bitmap.LockBits(new Rectangle(0, 0, loadResult.bitmap.Size.Width, loadResult.bitmap.Size.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
			PixelColor* pixels = (PixelColor*)(bmpdata.Scan0.ToPointer());

			for (int y = 0; y < height; y++)
            {
				PixelColor* line = pixels + y * width;
				for (int x = 0; x < width; x++)
                {
                    if (line[x].a == 0)
                    {
                        if (loadResult.alphatest == null)
                            loadResult.alphatest = new BitArray(width * height, true);
                        loadResult.alphatest.Set(x + y * width, false);
                    }
                }
            }

			loadResult.bitmap.UnlockBits(bmpdata);
		}

		Texture GetTexture(bool indexed = false)
		{
			if (indexed && indexedTexture != null)
				return indexedTexture;
			if (!indexed && texture != null)
				return texture;

			if (indexed && !wantIndexed)
			{
				ReleaseTexture();
				imagestate = ImageLoadState.None;
				wantIndexed = true;
			}

			if (imagestate == ImageLoadState.Loading)
				return General.Map.Data.LoadingTexture;
			if (loadfailed)
				return General.Map.Data.FailedTexture;

			if (imagestate == ImageLoadState.None)
			{
				General.Map.Data.QueueLoadImage(this);
				return General.Map.Data.LoadingTexture;
			}

			if (loadedbitmap == null)
			{
				return General.Map.Data.LoadingTexture;
			}

			if(!General.Map.Data.TryBeginTextureUpload(loadedbitmap.Width, loadedbitmap.Height))
				return General.Map.Data.LoadingTexture;

			if (wantIndexed)
			{
				using(Bitmap indexedBitmap = CreateIndexedBitmap(uncorrectedbitmap, General.Map.Data.Palette))
					indexedTexture = new Texture(General.Map.Graphics, indexedBitmap);
				indexedTexture.UserData = TEXTURE_INDEXED;
			}

			texture = new Texture(General.Map.Graphics, loadedbitmap);

			loadedbitmap.Dispose();
			loadedbitmap = null;

			if (uncorrectedbitmap != null)
			{
				uncorrectedbitmap.Dispose();
				uncorrectedbitmap = null;
			}

#if DEBUG
			texture.Tag = name;
#endif

			return indexed ? indexedTexture : texture;
		}

		Bitmap CreateIndexedBitmap(Bitmap original, Playpal palette)
		{
			int[] indices = new int[original.Width * original.Height];
			
			Bitmap indexed = new Bitmap(original.Width, original.Height, PixelFormat.Format32bppArgb);
			BitmapData indata = original.LockBits(new Rectangle(0, 0, original.Size.Width, original.Size.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
			PixelColor* inpixels = (PixelColor*)indata.Scan0.ToPointer();
			General.Colors.QuantizeColorsToPlaypal(inpixels, indices, palette);

			BitmapData outdata = indexed.LockBits(new Rectangle(0, 0, indexed.Size.Width, indexed.Size.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
			PixelColor *outpixels = (PixelColor*)outdata.Scan0.ToPointer();
			for (int i = 0; i < indices.Length; i++)
			{
				outpixels[i].r = (byte)indices[i];
				outpixels[i].g = 0;
				outpixels[i].b = 0;
				outpixels[i].a = inpixels[i].a;
			}
			
			original.UnlockBits(indata);
			indexed.UnlockBits(outdata);

			return indexed;
		}

		public void UpdateTexture(Bitmap canvas)
		{
			if (canvas.PixelFormat != PixelFormat.Format32bppArgb)
				throw new Exception("Dynamic images must be in 32 bits ARGB format.");
			if(!dynamictexture)
				throw new Exception("The image must be a dynamic image to support direct updating.");

            General.Map.Graphics.SetPixels(GetTexture(), canvas);
		}
		
		public void ReleaseTexture()
		{
			texture?.Dispose();
			texture = null;
			indexedTexture?.Dispose();
			indexedTexture = null;
		}

		public virtual Image GetPreview()
		{
			if(previewstate == ImageLoadState.Ready)
			{
				return new Bitmap(previewbitmap);
			}

            if (loadfailed)
			{
				return Properties.Resources.Failed;
			}

            if (previewstate == ImageLoadState.None)
            {
                General.Map.Data.QueueLoadPreview(this);
            }

            return Properties.Resources.Hourglass;
		}

		public override int GetHashCode()
		{
			return hashcode;
		}
		
		#endregion
	}
}
