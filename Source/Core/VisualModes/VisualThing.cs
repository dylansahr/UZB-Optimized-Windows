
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
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.GZBuilder.Data;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.GZBuilder;
using CodeImp.DoomBuilder.GZBuilder.Models;

#endregion

namespace CodeImp.DoomBuilder.VisualModes
{
	public abstract class VisualThing : IVisualPickable, IRenderResource, IDisposable
	{
		#region ================== Constants

		protected const int FIXED_RADIUS = 8;
		private const float DYNLIGHT_INTENSITY_SCALER = 255.0f;
		private const float SUBLIGHT_INTENSITY_SCALER = 255.0f * 1.5f;

		#endregion
		
		#region ================== Variables
		
		private readonly Thing thing;

		protected ThingTypeInfo info;
		
		protected ImageData[] textures;
		
		private WorldVertex[] vertices;
		private VertexBuffer geobuffer;
		private int[] spritevertexoffsets;
		private ImageData coronatexture;
		private WorldVertex[] coronavertices;
		private VertexBuffer coronabuffer;
		private int coronatriangles;
		private Vector3f[] cagevertices;
		private bool updategeo;
		private bool updatecage;
		private int spriteframe;
		
		private RenderPass renderpass;
		private Matrix position;
		private double cameradistance;
		private PixelColor cagecolor;
		protected bool sizeless;
		protected float fogfactor;

		protected bool selected;

		private bool isdisposed;

		protected float thingheight;

		private GZGeneral.LightData lightType;
		private Color4 lightColor;
		private float lightRadius;
        private float lightSpotRadius1;
        private float lightSpotRadius2;
        private float lightPrimaryRadius;
		private float lightSecondaryRadius;
		private Vector3f position_v3;
		private float lightDelta;
		private Vector3D[] boundingBox;

		private float lightLinearity;
		
		private Vector3f lightOffset;
		private int lightInterval;
		private bool isGldefsLight;

        protected PixelColor stencilColor;
		
		#endregion
		
		#region ================== Properties
		
		internal VertexBuffer GeometryBuffer { get { return geobuffer; } }
		internal ImageData CoronaTexture { get { return coronatexture; } }
		internal VertexBuffer CoronaBuffer { get { return coronabuffer; } }
		internal int CoronaTriangles { get { return coronatriangles; } }
		internal bool HasCoronaPreview { get { return coronatexture != null && coronavertices != null; } }
		internal bool NeedsUpdateGeo { get { return updategeo; } }
		internal int Triangles { get { return (spritevertexoffsets[spriteframe + 1] - SpriteVertexOffset) / 3; } }
		internal int SpriteVertexOffset { get { return spritevertexoffsets[spriteframe]; } }
		internal Matrix Position { get { return position; } }
		internal PixelColor CageColor { get { return cagecolor; } }
		public ThingTypeInfo Info { get { return info; } }
		
		internal int VertexColor { get { return spritevertexoffsets.Length > 1 && spritevertexoffsets[1] > 0 ? vertices[0].c : 0; } }
		public double CameraDistance { get { return cameradistance; } }
		internal double SortDistance { get; set; }
		public float FogFactor { get { return fogfactor; } }
		public Vector3f Center
		{ 
			get
			{
                if (isGldefsLight) return position_v3 + lightOffset;
                else if (Thing.DynamicLightType != null) return position_v3;
				return new Vector3f(position_v3.X, position_v3.Y, position_v3.Z + thingheight / 2f); 
			} 
		}
		public Vector3D CenterV3D { get { return RenderDevice.V3D(Center); } }
		public float LocalCenterZ { get { return thingheight / 2f; } }
		public Vector3f PositionV3 { get { return position_v3; } }
		public Vector3D[] BoundingBox { get { return boundingBox; } }
		
		public GZGeneral.LightData LightType { get { return lightType; } }
		public float LightRadius { get { return lightRadius; } }
		public float LightLinearity { get { return lightLinearity; } }
        public float LightSpotRadius1 { get { return lightSpotRadius1; } }
        public float LightSpotRadius2 { get { return lightSpotRadius2; } }
        public Color4 LightColor { get { return lightColor; } }

        public PixelColor StencilColor { get { return stencilColor; } }

        public Vector3f VectorLookAt
        {
            get
            {
                return new Vector3f((float)(Math.Cos(Thing.Angle+1.5708) * Math.Cos(Angle2D.DegToRad(Thing.Pitch))), (float)(Math.Sin(Thing.Angle+1.5708) * Math.Cos(Angle2D.DegToRad(Thing.Pitch))), (float)Math.Sin(Angle2D.DegToRad(Thing.Pitch)));
            }
        }

		/// <summary>
		/// Returns the Thing that this VisualThing is created for.
		/// </summary>
		public Thing Thing { get { return thing; } }

		/// <summary>
		/// Render pass in which this geometry must be rendered. Default is Mask.
		/// </summary>
		public RenderPass RenderPass { get { return renderpass; } set { renderpass = value; } }
		
		/// <summary>
		/// Image to use as texture on the geometry.
		/// </summary>
		public ImageData Texture { get { return textures[spriteframe]; } }

		/// <summary>
		/// Disposed or not?
		/// </summary>
		public bool IsDisposed { get { return isdisposed; } }

		/// <summary>
		/// Selected or not? This is only used by the core to determine what color to draw it with.
		/// </summary>
		public bool Selected { get { return selected; } set { selected = value; } }
		
		#endregion
		
		#region ================== Constructor / Destructor
		
		protected VisualThing(Thing t)
		{
			this.thing = t;
			this.renderpass = RenderPass.Mask;
			this.position = Matrix.Identity;

            lightType = null;
			lightPrimaryRadius = -1;
			lightSecondaryRadius = -1;
			lightInterval = -1;
			lightColor = new Color4();
			boundingBox = new Vector3D[9];
			
			General.Map.Graphics.RegisterResource(this);
		}

		public virtual void Dispose()
		{
			if(!isdisposed)
			{
				if(geobuffer != null) geobuffer.Dispose();
				geobuffer = null;
				cagevertices = null;
				if(coronabuffer != null) coronabuffer.Dispose();
				coronabuffer = null;

				General.Map.Graphics.UnregisterResource(this);

				isdisposed = true;
			}
		}
		
		#endregion
		
		#region ================== Methods

		internal void CalculateCameraDistance(Vector3D campos) 
		{
			cameradistance = (CenterV3D - campos).GetLengthSq();
		}
		
		public void UnloadResource()
		{
			if(geobuffer != null) geobuffer.Dispose();
			geobuffer = null;
			if(coronabuffer != null) coronabuffer.Dispose();
			coronabuffer = null;
			updategeo = true;
		}
		
		public void ReloadResource()
		{
		}

		/// <summary>
		/// Sets the color of the cage around the thing geometry and rebuilds the thing cage.
		/// </summary>
		protected void SetCageColor(PixelColor color)
		{
			cagecolor = color;
			updatecage = true;
		}

		/// <summary>
		/// This sets the position to use for the thing geometry.
		/// </summary>
		public void SetPosition(Vector3D pos)
		{
			position_v3 = RenderDevice.V3(pos);
			position = Matrix.Translation(position_v3);
			updategeo = true;
			updatecage = true;

            if (lightType != null && lightRadius > thing.Size)
			{
				UpdateBoundingBox(lightRadius, lightRadius * 2);
			} 
		}

		protected void SetVertices(WorldVertex[][] verts, Vector2D[] offsets )
		{
			spritevertexoffsets = new int[verts.Length + 1];
			for(int i = 0; i < verts.Length; i++)
				spritevertexoffsets[i + 1] = spritevertexoffsets[i] + verts[i].Length;
			vertices = new WorldVertex[spritevertexoffsets[verts.Length]];

			updategeo = true;
			
			float spritepitch = (float)Angle2D.DegToRad(thing.Pitch);
			float spriteroll = (float)Angle2D.DegToRad(thing.Roll);

			for(int c = 0; c < verts.Length; c++)
			{
				int start = spritevertexoffsets[c];
				int end = spritevertexoffsets[c + 1];
				verts[c].CopyTo(vertices, start);
				if(end - start < 6) continue;

				Matrix transform, rotation;
				double centerx, centerz;

				if(info.RollSprite && info.RollCenter && thing.Roll != 0)
				{
					centerx = offsets[c].x;
					centerz = vertices[start + 1].z * 0.5f - offsets[c].y;
				}
				else
				{
					centerx = 0f;
					centerz = 0f;
				}

				switch(thing.RenderMode)
				{
					case ThingRenderMode.MODEL: break;
					case ThingRenderMode.VOXEL: break;
					
					case ThingRenderMode.FLATSPRITE:
						transform = Matrix.Scaling((float)thing.ScaleX, (float)thing.ScaleX, (float)thing.ScaleY);

						if(thing.Roll != 0)
						{
							if(info.RollCenter)
							{
								rotation = Matrix.RotationY(-spriteroll);
								transform *= Matrix.Translation((float)-centerx, (float)-centerx, (float)-centerz) * rotation * Matrix.Translation((float)centerx, (float)centerx, (float)centerz);
							}
							else
							{
								transform *= Matrix.RotationY(-spriteroll);
							}
						}

						transform *= Matrix.RotationX((float)(spritepitch + Angle2D.PIHALF));

						transform *= Matrix.RotationZ((float)thing.Angle);

						float zoffset = ((thing.Pitch == 0f && thing.Position.z == 0f) ? 0.1f : 0f);
						for(int i = start; i < end; i++)
						{
							Vector4f transformed = Vector3f.Transform(new Vector3f(vertices[i].x, vertices[i].y, vertices[i].z), transform);
							vertices[i].x = transformed.X;
							vertices[i].y = transformed.Y;
							vertices[i].z = transformed.Z + zoffset;
						}
						break;

					case ThingRenderMode.WALLSPRITE:
						transform = Matrix.Scaling((float)thing.ScaleX, (float)thing.ScaleX, (float)thing.ScaleY);

						float paperspriteangle = (float)(thing.Angle + Angle2D.PIHALF);

						if(thing.Roll != 0 || thing.Pitch != 0)
						{
							rotation = Matrix.RotationY(-spriteroll) * Matrix.RotationX(-spritepitch) * Matrix.RotationZ(paperspriteangle);
							if(info.RollCenter)
								transform *= Matrix.Translation((float)-centerx, (float)-centerx, (float)-centerz) * rotation * Matrix.Translation((float)centerx, (float)centerx, (float)centerz);
							else
								transform *= rotation;
						}
						else
						{
							transform *= Matrix.RotationZ(paperspriteangle);
						}

						for(int i = start; i < end; i++)
						{
							Vector4f transformed = Vector3f.Transform(new Vector3f(vertices[i].x, vertices[i].y, vertices[i].z), transform);
							vertices[i].x = transformed.X;
							vertices[i].y = transformed.Y;
							vertices[i].z = transformed.Z;
						}
						break;

					#region Some old GLOOME FLOOR_SPRITE/CEILING_SPRITE support code
					#endregion

					case ThingRenderMode.NORMAL:
						transform = Matrix.Scaling((float)thing.ScaleX, (float)thing.ScaleX, (float)thing.ScaleY);

						if(thing.Roll != 0 || thing.Pitch != 0)
						{
							rotation = Matrix.RotationY(-spriteroll) * Matrix.RotationX(-spritepitch);
							if(info.RollCenter)
								transform *= Matrix.Translation((float)-centerx, (float)-centerx, (float)-centerz) * rotation * Matrix.Translation((float)centerx, (float)centerx, (float)centerz);
							else
								transform *= rotation;
						}

						for(int i = start; i < end; i++)
						{
							Vector4f transformed = Vector3f.Transform(new Vector3f(vertices[i].x, vertices[i].y, vertices[i].z), transform);
							vertices[i].x = transformed.X;
							vertices[i].y = transformed.Y;
							vertices[i].z = transformed.Z;
						}
						break;

					default: throw new NotImplementedException("Unknown ThingRenderMode");
				}
			}
		}

		/// <summary>
		/// Adds an editor-only child sprite that follows this map thing. SRB2 creates
		/// coronas at runtime rather than storing them as separate map things, so the
		/// child deliberately shares its source thing's selection and movement.
		/// </summary>
		protected void SetCoronaPreview(ImageData texture, WorldVertex[] verts)
		{
			coronatexture = texture;
			if(texture == null || verts == null || verts.Length == 0)
			{
				coronavertices = null;
				coronatriangles = 0;
			}
			else
			{
				coronavertices = new WorldVertex[verts.Length];
				verts.CopyTo(coronavertices, 0);
				coronatriangles = verts.Length / 3;
			}
			updategeo = true;
		}
		
		public virtual void Update()
		{
            RenderDevice graphics = General.Map.Graphics;

			if(updategeo)
			{
				if(geobuffer != null) geobuffer.Dispose();
				geobuffer = null;
				if(coronabuffer != null)
				{
					coronabuffer.Dispose();
					coronabuffer = null;
				}

				if(vertices.Length > 0)
				{
					geobuffer = new VertexBuffer();
					graphics.SetBufferData(geobuffer, vertices);
				}

				if(coronavertices != null && coronavertices.Length > 0)
				{
					coronabuffer = new VertexBuffer();
					graphics.SetBufferData(coronabuffer, coronavertices);
				}
				
				CheckLightState();

				updategeo = false;
			}
		}

		internal Vector3f[] GetCageVertices()
		{
			if(!updatecage) return cagevertices;

			List<Vector3f> cageverts;
			if(sizeless)
			{
				Vector3f v0 = new Vector3f(-thing.Size + position_v3.X, -thing.Size + position_v3.Y, position_v3.Z);
				Vector3f v1 = new Vector3f(thing.Size + position_v3.X, thing.Size + position_v3.Y, position_v3.Z);
				Vector3f v2 = new Vector3f(thing.Size + position_v3.X, -thing.Size + position_v3.Y, position_v3.Z);
				Vector3f v3 = new Vector3f(-thing.Size + position_v3.X, thing.Size + position_v3.Y, position_v3.Z);
				Vector3f v4 = new Vector3f(position_v3.X, position_v3.Y, thing.Size + position_v3.Z);
				Vector3f v5 = new Vector3f(position_v3.X, position_v3.Y, -thing.Size + position_v3.Z);

				cageverts = new List<Vector3f>(new[] { v0, v1, v2, v3, v4, v5 });
			}
			else
			{
				float top = position_v3.Z + (info.CenterHitbox ? thing.Height / 2 : thing.Height);
				float bottom = position_v3.Z - (info.CenterHitbox ? thing.Height / 2 : 0);

				Vector3f v0 = new Vector3f(-thing.Size + position_v3.X, -thing.Size + position_v3.Y, bottom);
				Vector3f v1 = new Vector3f(-thing.Size + position_v3.X, thing.Size + position_v3.Y, bottom);
				Vector3f v2 = new Vector3f(thing.Size + position_v3.X, thing.Size + position_v3.Y, bottom);
				Vector3f v3 = new Vector3f(thing.Size + position_v3.X, -thing.Size + position_v3.Y, bottom);

				Vector3f v4 = new Vector3f(-thing.Size + position_v3.X, -thing.Size + position_v3.Y, top);
				Vector3f v5 = new Vector3f(-thing.Size + position_v3.X, thing.Size + position_v3.Y, top);
				Vector3f v6 = new Vector3f(thing.Size + position_v3.X, thing.Size + position_v3.Y, top);
				Vector3f v7 = new Vector3f(thing.Size + position_v3.X, -thing.Size + position_v3.Y, top);

				cageverts = new List<Vector3f>(new[] { v0, v1,
														  v1, v2,
														  v2, v3,
														  v3, v0,
														  v4, v5,
														  v5, v6,
														  v6, v7,
														  v7, v4,
														  v0, v4,
														  v1, v5,
														  v2, v6,
														  v3, v7 });
			}

			if(Thing.IsDirectional)
			{
				float previewpitch = (float)Angle2D.DegToRad(Thing.Pitch);
				float previewroll = (float)Angle2D.DegToRad(Thing.Roll);
				Matrix transform = Matrix.Scaling(thing.Size, thing.Size, thing.Size)
					* (Matrix.RotationY(-previewroll) * Matrix.RotationX(-previewpitch) * Matrix.RotationZ((float)Thing.Angle))
					* ((sizeless || info.CenterHitbox) ? position : position * Matrix.Translation(0.0f, 0.0f, thing.Height / 2f));

				Vector3f a0 = RenderDevice.V3(Vector3D.Transform(0.0f, 0.0f, 0.0f, transform));
				Vector3f a1 = RenderDevice.V3(Vector3D.Transform(0.0f, -1.5f, 0.0f, transform));
				Vector3f a2 = RenderDevice.V3(Vector3D.Transform(0.2f, -1.1f, 0.2f, transform));
				Vector3f a3 = RenderDevice.V3(Vector3D.Transform(-0.2f, -1.1f, 0.2f, transform));
				Vector3f a4 = RenderDevice.V3(Vector3D.Transform(0.2f, -1.1f, -0.2f, transform));
				Vector3f a5 = RenderDevice.V3(Vector3D.Transform(-0.2f, -1.1f, -0.2f, transform));

				cageverts.AddRange(new[] { a0, a1,
										   a1, a2,
										   a1, a3,
										   a1, a4,
										   a1, a5 });
			}

			cagevertices = cageverts.ToArray();
			updatecage = false;
			return cagevertices;
		}

		protected void CheckLightState() 
		{
            if (thing.DynamicLightType != null)
			{
				isGldefsLight = false;
				lightInterval = -1;
				UpdateLight();
			}
			else if(General.Map.Data.GldefsEntries.ContainsKey(thing.Type)) 
			{
				isGldefsLight = true;
				UpdateGldefsLight();
				UpdateBoundingBox(lightRadius, lightRadius * 2);
			} 
			else 
			{
				UpdateBoundingBox((int)thing.Size, thingheight);

                lightType = null;
				lightRadius = -1;
                lightSpotRadius1 = lightSpotRadius2 = -1;
				lightPrimaryRadius = -1;
				lightSecondaryRadius = -1;
				lightInterval = -1;
				isGldefsLight = false;
			}
		}

		public void UpdateLight()
		{
			lightLinearity = (float)thing.Fields.GetValue("light_linearity", 0.0);
			
            lightType = thing.DynamicLightType;
            if (lightType == null || lightType.LightType == GZGeneral.LightType.SUN)
                return;
            GZGeneral.LightData ld = lightType;
			if (ld.LightDef != GZGeneral.LightDef.VAVOOM_GENERIC &&
                ld.LightDef != GZGeneral.LightDef.VAVOOM_COLORED)
			{
                if (ld.LightType == GZGeneral.LightType.POINT)
                {
                    if (ld.LightDef != GZGeneral.LightDef.POINT_SUBTRACTIVE)
                    {
						float intensity = (float)thing.Fields.GetValue("alpha", 1.0);

                        lightColor = new Color4(
                            thing.Args[0] / DYNLIGHT_INTENSITY_SCALER * intensity,
                            thing.Args[1] / DYNLIGHT_INTENSITY_SCALER * intensity,
                            thing.Args[2] / DYNLIGHT_INTENSITY_SCALER * intensity,
                            (float)ld.LightRenderStyle / 100.0f);
                    }
                    else
                    {
                        lightColor = new Color4(
                            thing.Args[0] / SUBLIGHT_INTENSITY_SCALER,
                            thing.Args[1] / SUBLIGHT_INTENSITY_SCALER,
                            thing.Args[2] / SUBLIGHT_INTENSITY_SCALER,
                            (float)ld.LightRenderStyle / 100.0f);
                    }
                }
                else
                {
                    int c1, c2, c3;
                    if (thing.Fields.ContainsKey("arg0str"))
                    {
                        PixelColor pc;
                        ZDoom.ZDTextParser.GetColorFromString(thing.Fields["arg0str"].Value.ToString(), out pc);
                        c1 = pc.r;
                        c2 = pc.g;
                        c3 = pc.b;
                    }
                    else
                    {
                        c1 = (thing.Args[0] & 0xFF0000) >> 16;
                        c2 = (thing.Args[0] & 0x00FF00) >> 8;
                        c3 = (thing.Args[0] & 0x0000FF);
                    }

                    if (ld.LightDef != GZGeneral.LightDef.SPOT_SUBTRACTIVE)
                    {
						float intensity = ld.LightRenderStyle == GZGeneral.LightRenderStyle.LIGHTMAP ? (float)thing.Fields.GetValue("alpha", 1.0) : 1.0f;

						lightColor = new Color4(
                            c1 / DYNLIGHT_INTENSITY_SCALER * intensity,
                            c2 / DYNLIGHT_INTENSITY_SCALER * intensity,
                            c3 / DYNLIGHT_INTENSITY_SCALER * intensity,
                            (float)ld.LightRenderStyle / 100.0f);
                    }
                    else
                    {
                        lightColor = new Color4(
                            c1 / SUBLIGHT_INTENSITY_SCALER,
                            c2 / SUBLIGHT_INTENSITY_SCALER,
                            c3 / SUBLIGHT_INTENSITY_SCALER,
                            (float)ld.LightRenderStyle / 100.0f);
                    }
                }

				if(lightType.LightModifier == GZGeneral.LightModifier.SECTOR) 
				{
					int scaler = 1;
					if(thing.Sector != null) scaler = thing.Sector.Brightness / 4;
					lightPrimaryRadius = (thing.Args[3] * scaler);
				} 
				else 
				{
					lightPrimaryRadius = (thing.Args[3] * 2);
                    if (lightType.LightAnimated)
					    lightSecondaryRadius = (thing.Args[4] * 2);
				}

                if (lightType.LightType == GZGeneral.LightType.SPOT)
                {
                    lightSpotRadius1 = (thing.Args[1]);
                    lightSpotRadius2 = (thing.Args[2]);
                }
			}
			else
			{ 
				if(lightType.LightDef == GZGeneral.LightDef.VAVOOM_COLORED)
				{
					lightColor = new Color4(
						thing.Args[1] / DYNLIGHT_INTENSITY_SCALER,
						thing.Args[2] / DYNLIGHT_INTENSITY_SCALER,
						thing.Args[3] / DYNLIGHT_INTENSITY_SCALER,
                        (float)ld.LightRenderStyle / 100.0f);
				}
				else
				{
					lightColor = new Color4(0.5f, 0.5f, 0.5f, (float)ld.LightRenderStyle / 100.0f);
				}
					
				lightPrimaryRadius = (thing.Args[0] * 8);
			}

			UpdateLightRadius();
            UpdateBoundingBox(lightRadius, lightRadius * 2);
        }

		private void UpdateGldefsLight() 
		{
			DynamicLightData light = General.Map.Data.GldefsEntries[thing.Type];
            GZGeneral.LightData ld = light.Type;

			lightColor = new Color4(light.Color.Red, light.Color.Green, light.Color.Blue, (float)ld.LightRenderStyle / 100.0f);
			Vector2D o = new Vector2D(light.Offset.X, light.Offset.Y).GetRotated(thing.Angle - Angle2D.PIHALF);
			lightOffset = new Vector3f((float)o.x, (float)o.y, light.Offset.Z);
			lightType = light.Type;

			if(ld.LightModifier == GZGeneral.LightModifier.SECTOR)
			{
				lightPrimaryRadius = light.Interval * thing.Sector.Brightness / 5.0f;
			} 
			else 
			{
				lightPrimaryRadius = light.PrimaryRadius;
				lightSecondaryRadius = light.SecondaryRadius;
			}

			lightInterval = light.Interval;
			UpdateLightRadius(lightInterval);
		}

		public void UpdateLightRadius() 
		{
			UpdateLightRadius( (lightInterval != -1 ? lightInterval : thing.AngleDoom) );
		}

		private void UpdateLightRadius(int interval) 
		{
			if(lightType == null) return;

			if(General.Settings.GZDrawLightsMode == LightRenderMode.ALL || !lightType.LightAnimated) 
			{
				lightRadius = lightPrimaryRadius;
				return;
			}

			if(interval == 0) 
			{
				lightRadius = 0;
				return;
			}

			float rMin = Math.Min(lightPrimaryRadius, lightSecondaryRadius);
			float rMax = Math.Max(lightPrimaryRadius, lightSecondaryRadius);
			float diff = rMax - rMin;

			switch(lightType.LightModifier) 
			{
				case GZGeneral.LightModifier.PULSE:
					lightDelta = ((float)Math.Sin(Clock.CurrentTime / (interval * 4.0f)) + 1.0f) / 2.0f;
					lightRadius = rMin + diff * lightDelta;
					break;

				case GZGeneral.LightModifier.FLICKER:
					float fdelta = (float)Math.Sin(Clock.CurrentTime / 0.1f);
					if(Math.Sign(fdelta) != Math.Sign(lightDelta)) 
					{
						lightDelta = fdelta;
						lightRadius = (General.Random(0, 359) < interval ? rMax : rMin);
					}
					break;

				case GZGeneral.LightModifier.FLICKERRANDOM:
					float rdelta = (float)Math.Sin(Clock.CurrentTime / (interval * 9.0f));
					if(Math.Sign(rdelta) != Math.Sign(lightDelta)) 
					{
						lightRadius = rMin + (General.Random(0, (int) (diff * 10))) / 10.0f;
					}
					lightDelta = rdelta;
					break;
			}
		}

		public void UpdateBoundingBox() 
		{
			if(lightType != null && lightRadius > thing.Size)
				UpdateBoundingBox(lightRadius, lightRadius * 2);
		}

		private void UpdateBoundingBox(float width, float height) 
		{
			if(boundingBox == null || boundingBox.Length != 9) boundingBox = new Vector3D[9];
			boundingBox[0] = CenterV3D;

            if (Thing.RenderMode != ThingRenderMode.MODEL && Thing.RenderMode != ThingRenderMode.VOXEL)
            {

                float h2 = height / 2.0f;

                boundingBox[1] = new Vector3D(position_v3.X - width, position_v3.Y - width, Center.Z - h2);
                boundingBox[2] = new Vector3D(position_v3.X + width, position_v3.Y - width, Center.Z - h2);
                boundingBox[3] = new Vector3D(position_v3.X - width, position_v3.Y + width, Center.Z - h2);
                boundingBox[4] = new Vector3D(position_v3.X + width, position_v3.Y + width, Center.Z - h2);

                boundingBox[5] = new Vector3D(position_v3.X - width, position_v3.Y - width, Center.Z + h2);
                boundingBox[6] = new Vector3D(position_v3.X + width, position_v3.Y - width, Center.Z + h2);
                boundingBox[7] = new Vector3D(position_v3.X - width, position_v3.Y + width, Center.Z + h2);
                boundingBox[8] = new Vector3D(position_v3.X + width, position_v3.Y + width, Center.Z + h2);

            }
            else
            {

                GZModel model = General.Map?.Data?.ModeldefEntries[Thing.Type]?.Model;

                if (model != null)
                {

                    Vector3D offs = new Vector3D(position_v3.X, position_v3.Y, position_v3.Z);

                    boundingBox[5] = new Vector3D(model.BBox.MinX, model.BBox.MinY, model.BBox.MaxZ) + offs;
                    boundingBox[6] = new Vector3D(model.BBox.MaxX, model.BBox.MinY, model.BBox.MaxZ) + offs;
                    boundingBox[7] = new Vector3D(model.BBox.MinX, model.BBox.MaxY, model.BBox.MaxZ) + offs;
                    boundingBox[8] = new Vector3D(model.BBox.MaxX, model.BBox.MaxY, model.BBox.MaxZ) + offs;

                    boundingBox[1] = new Vector3D(model.BBox.MinX, model.BBox.MinY, model.BBox.MinZ) + offs;
                    boundingBox[2] = new Vector3D(model.BBox.MaxX, model.BBox.MinY, model.BBox.MinZ) + offs;
                    boundingBox[3] = new Vector3D(model.BBox.MinX, model.BBox.MaxY, model.BBox.MinZ) + offs;
                    boundingBox[4] = new Vector3D(model.BBox.MaxX, model.BBox.MaxY, model.BBox.MinZ) + offs;

                    boundingBox[0] = new Vector3D(0.5f * (model.BBox.MinX + model.BBox.MaxX),
                                                  0.5f * (model.BBox.MinY + model.BBox.MaxY),
                                                  0.5f * (model.BBox.MinZ + model.BBox.MaxZ)) + offs;

                }

            }
		}

		internal void UpdateSpriteFrame()
		{
			if(textures.Length != 8 && textures.Length != 16)
			{
				spriteframe = 0;
				return;
			}

			double angle = Angle2D.RadToDeg((General.Map.VisualCamera.Position - thing.Position).GetAngleXY());
			spriteframe = textures.Length == 16
				? SpriteFrameInfo.GetSixteenAngleIndex(angle - thing.AngleDoom + 270)
				: General.ClampAngle((int)angle - thing.AngleDoom + 292) / 45;
		}
		
		/// <summary>
		/// This is called when the thing must be tested for line intersection. This should reject
		/// as fast as possible to rule out all geometry that certainly does not touch the line.
		/// </summary>
		public virtual bool PickFastReject(Vector3D from, Vector3D to, Vector3D dir)
		{
			return false;
		}
		
		/// <summary>
		/// This is called when the thing must be tested for line intersection. This should perform
		/// accurate hit detection and set u_ray to the position on the ray where this hits the geometry.
		/// </summary>
		public virtual bool PickAccurate(Vector3D from, Vector3D to, Vector3D dir, ref double u_ray)
		{
			return false;
		}
		
		#endregion
	}
}

