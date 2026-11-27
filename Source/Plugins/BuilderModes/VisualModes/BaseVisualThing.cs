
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
using System.Globalization;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.VisualModes;
using CodeImp.DoomBuilder.Data;
using System.Linq;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal class BaseVisualThing : VisualThing, IVisualEventReceiver
	{
		#region ================== Constants
		
		#endregion
		
		#region ================== Variables

		private readonly BaseVisualMode mode;
		
		private bool isloaded;
		private bool nointeraction;
		private ImageData[] sprites;
		private ImageData coronasprite;
		private float coronaradius;
		private float coronabottom;
		private float coronatop;
		private double cageradius2;
		private Vector2D pos2d;
		private Vector3D boxp1;
		private Vector3D boxp2;
		private static HashSet<BaseVisualThing> updateList;
		
		private int undoticket;

		private bool changed;

		#endregion
		
		#region ================== Properties

		public bool Changed { get { return changed; } set { changed |= value; } }
		public virtual MapElement3D AsMapElement3D { get => new Thing3D(Thing); }

		#endregion

		#region ================== Constructor / Setup

		public BaseVisualThing(BaseVisualMode mode, Thing t) : base(t)
		{
			this.mode = mode;

			info = General.Map.Data.GetThingInfo(Thing.Type);

			nointeraction = (info.Actor != null && info.Actor.GetFlagValue("nointeraction", false));

			sprites = new ImageData[info.SpriteFrame.Length];
			for(int i = 0; i < info.SpriteFrame.Length; i++)
			{
				sprites[i] = General.Map.Data.GetSpriteImage(info.SpriteFrame[i].Sprite);
			}

			if(mode.UseSelectionFromClassicMode && t.Selected)
			{
				this.selected = true;
				mode.AddSelectedObject(this);
			}

			GC.SuppressFinalize(this);
		}
		
		public bool Setup()
		{
			Thing.DetermineSector(mode.BlockMap);
			
			byte alpha = 255;
			if(Thing.Sector != null)
			{
				string renderstyle = info.RenderStyle.ToLowerInvariant();
				alpha = info.AlphaByte;
				
				if(General.Map.UDMF)
				{
					if(Thing.IsFlagSet("translucent"))
					{
						renderstyle = "translucent";
						alpha = 64;
					}
					else if(Thing.IsFlagSet("invisible"))
					{
						renderstyle = "none";
						alpha = 0;
					}
					else if(Thing.Fields.ContainsKey("renderstyle"))
					{
						renderstyle = Thing.Fields.GetValue("renderstyle", renderstyle).ToLowerInvariant();
					}

					if((renderstyle == "add" || renderstyle == "translucent" || renderstyle == "subtract" || renderstyle == "translucentstencil" || renderstyle == "addshaded") 
						&& Thing.Fields.ContainsKey("alpha"))
					{
						alpha = (byte)(General.Clamp(Thing.Fields.GetValue("alpha", info.Alpha), 0.0, 1.0) * 255.0);
					}
					else if(renderstyle == "soultrans")
					{
						alpha = 192;
					}
					else if(renderstyle == "shadow")
					{
						alpha = 76;
						stencilColor = PixelColor.FromInt(PixelColor.INT_BLACK);
					}

					if (renderstyle.EndsWith("stencil"))
                    {
                        stencilColor = PixelColor.FromInt(UniFields.GetInteger(Thing.Fields, "fillcolor", 0));
                        stencilColor.a = 255;
                    }
					else if(renderstyle != "shadow")
						stencilColor.a = 0;
                }
				else if(General.Map.HEXEN)
				{
					if(Thing.IsFlagSet("2048"))
					{
						renderstyle = "translucent";
						alpha = 64;
					}
					else if(Thing.IsFlagSet("4096"))
					{
						renderstyle = "none";
						alpha = 0;
					}
				}

				switch(renderstyle)
				{
					case "translucent":
					case "subtract":
					case "soultrans":
					case "translucentstencil":
					case "shadow":
						RenderPass = RenderPass.Alpha;
						break;

					case "add":
                    case "addstencil":
					case "addshaded":
						RenderPass = RenderPass.Additive;
						break;

					case "none":
						RenderPass = RenderPass.Mask;
						alpha = 0;
						break;

					default:
						RenderPass = RenderPass.Mask;
						alpha = 255;
						break;
				}
			}

			int sectorcolor = new PixelColor(alpha, 255, 255, 255).ToInt();
			fogfactor = 0f;

			float thingradius = Thing.Size;
			thingheight = Thing.Height;

			if(thingradius < 0.1f || thingheight < 0.1f) 
			{
				thingradius = FIXED_RADIUS;
				thingheight = FIXED_RADIUS;
				sizeless = true;
			} 
			else 
			{
				sizeless = false;
			}

			if(Thing.Sector != null)
			{
				SectorData sd = mode.GetSectorData(Thing.Sector);
				if(!sd.Updated) sd.Update();
				Plane floor = sd.Floor.plane;

				if(!info.Bright)
				{
					double thingz = Thing.IsFlipped ? sd.Ceiling.plane.GetZ(Thing.Position) - Thing.Position.z - Thing.Height : Thing.Position.z + sd.Floor.plane.GetZ(Thing.Position);
					Vector3D thingpos = new Vector3D(Thing.Position.x, Thing.Position.y, Thing.AbsoluteZ ? Thing.Position.z : thingz);

					SectorLevel level = sd.GetLevelAbove(thingpos);

					if (nointeraction && level == null && sd.LightLevels.Count > 0) level = sd.LightLevels[sd.LightLevels.Count - 1];

					if(level != null)
					{
						int brightness = level.brightnessbelow;


						if(level.affectedbyglow && level.type == SectorLevelType.Floor)
						{
							if(level.sector == Thing.Sector)
							{
								double planez = level.plane.GetZ(thingpos);

								int glowbrightness = sd.FloorGlow.Brightness / 2;
								SectorLevel nexthigher = sd.GetLevelAbove(new Vector3D(thingpos, planez));

								if(nexthigher != null)
								{
									double higherz = nexthigher.plane.GetZ(thingpos);
									double delta = General.Clamp(1.0f - (thingpos.z - planez) / (higherz - planez), 0f, 1f);
									brightness = (int)((glowbrightness + level.sector.Brightness / 2) * delta + nexthigher.sector.Brightness * (1.0f - delta));
								}
							}
						}
						else if(level.type == SectorLevelType.Glow)
						{
							if(sd.Floor != null && sd.FloorGlow != null)
							{
								double glowz = level.plane.GetZ(thingpos);
								double floorz = floor.GetZ(thingpos);
								double delta = General.Clamp((thingpos.z - floorz) / (glowz - floorz), 0f, 1f);

								brightness = (int)((sd.FloorGlow.Brightness / 2 + sd.Floor.sector.Brightness / 2) * (1.0f - delta) + sd.Floor.sector.Brightness * delta);
							}
						}

						PixelColor areabrightness = PixelColor.FromInt(mode.CalculateBrightness(brightness));
						PixelColor areacolor = PixelColor.Modulate(level.colorbelow, areabrightness);

                        sectorcolor = PixelColor.Modulate(sd.ColorSprites, areacolor).WithAlpha(alpha).ToInt();

						fogfactor = VisualGeometry.CalculateFogFactor(level.sector, brightness);
					}
				}
				else
				{
					double thingz = Thing.IsFlipped ? sd.Ceiling.plane.GetZ(Thing.Position) - Thing.Position.z - Thing.Height : Thing.Position.z + sd.Floor.plane.GetZ(Thing.Position);
					Vector3D thingpos = new Vector3D(Thing.Position.x, Thing.Position.y, Thing.AbsoluteZ ? Thing.Position.z : thingz);
					SectorLevel level = sd.GetLevelAboveOrAt(thingpos);

					if(level != null && level.sector.FogMode > SectorFogMode.CLASSIC)
					{
						fogfactor = VisualGeometry.CalculateFogFactor(level.sector, level.brightnessbelow);
					}
				}
            }

            WorldVertex[][] allverts = new WorldVertex[info.SpriteFrame.Length][];
			Vector2D[] alloffsets = new Vector2D[info.SpriteFrame.Length];
			base.textures = new ImageData[info.SpriteFrame.Length];
			isloaded = true;

			for(int i = 0; i < sprites.Length; i++)
			{
				Vector2D offsets = new Vector2D();

				ImageData sprite = sprites[i];
				if(!sprite.IsImageLoaded && !sprite.LoadFailed)
					sprite.RequestPriorityLoad();
				if(sprite.IsImageLoaded)
				{
					base.textures[i] = sprite;

					float radius = sprite.ScaledWidth * 0.5f;
					float height = sprite.ScaledHeight;
					offsets.x = radius - (sprite.OffsetX == int.MinValue ? 0 : sprite.OffsetX) * sprite.Scale.x;
					offsets.y = (sprite.OffsetY == int.MinValue ? 0 : sprite.OffsetY) * sprite.Scale.y - height;

					float objectscale = Thing.GetEffectiveObjectScale();
					float xscale = info.SpriteScale.Width * objectscale;
					float yscale = info.SpriteScale.Height * objectscale;

					radius *= xscale;
					height *= yscale;
					offsets.x *= xscale;
					offsets.y *= yscale;

					WorldVertex[] verts = new WorldVertex[6];

					float ul = (info.SpriteFrame[i].Mirror ? 1f : 0f);
					float ur = (info.SpriteFrame[i].Mirror ? 0f : 1f);
					float vb = (Thing.Flip ? 1f : 0f);
					float vt = (Thing.Flip ? 0f : 1f);

					if(sizeless)
					{ 
						float hh = height / 2;
						verts[0] = new WorldVertex((float)(-radius + offsets.x), 0.0f, (float)(offsets.y - hh), sectorcolor, ul, vt);
						verts[1] = new WorldVertex((float)(-radius + offsets.x), 0.0f, (float)(hh + offsets.y), sectorcolor, ul, vb);
						verts[2] = new WorldVertex((float)(+radius + offsets.x), 0.0f, (float)(hh + offsets.y), sectorcolor, ur, vb);
						verts[3] = verts[0];
						verts[4] = verts[2];
						verts[5] = new WorldVertex((float)(+radius + offsets.x), 0.0f, (float)(offsets.y - hh), sectorcolor, ur, vt);
					}
					else if (info.CenterHitbox)
					{
						float hh = height / 2;
						verts[0] = new WorldVertex((float)(-radius + offsets.x), 0.0f, -hh, sectorcolor, 0.0f, vt);
						verts[1] = new WorldVertex((float)(-radius + offsets.x), 0.0f, hh, sectorcolor, 0.0f, vb);
						verts[2] = new WorldVertex((float)(+radius + offsets.x), 0.0f, hh, sectorcolor, 1.0f, vb);
						verts[3] = verts[0];
						verts[4] = verts[2];
						verts[5] = new WorldVertex((float)(+radius + offsets.x), 0.0f, -hh, sectorcolor, 1.0f, vt);
					}
					else 
					{
						verts[0] = new WorldVertex((float)(-radius + offsets.x), 0.0f, (float)offsets.y, sectorcolor, ul, vt);
						verts[1] = new WorldVertex((float)(-radius + offsets.x), 0.0f, (float)(height + offsets.y), sectorcolor, ul, vb);
						verts[2] = new WorldVertex((float)(+radius + offsets.x), 0.0f, (float)(height + offsets.y), sectorcolor, ur, vb);
						verts[3] = verts[0];
						verts[4] = verts[2];
						verts[5] = new WorldVertex((float)(+radius + offsets.x), 0.0f, (float)offsets.y, sectorcolor, ur, vt);
					}
					allverts[i] = verts;
				}
				else
				{
					isloaded = false;
					base.textures[i] = sprite;

					float radius = Math.Min(thingradius, thingheight / 2f);
					float height = Math.Min(thingradius * 2f, thingheight);

					offsets.x = radius;
					offsets.y = height / 2;

					WorldVertex[] verts = new WorldVertex[6];
					verts[0] = new WorldVertex(-radius, 0.0f, 0.0f, sectorcolor, 0.0f, 1.0f);
					verts[1] = new WorldVertex(-radius, 0.0f, height, sectorcolor, 0.0f, 0.0f);
					verts[2] = new WorldVertex(+radius, 0.0f, height, sectorcolor, 1.0f, 0.0f);
					verts[3] = verts[0];
					verts[4] = verts[2];
					verts[5] = new WorldVertex(+radius, 0.0f, 0.0f, sectorcolor, 1.0f, 1.0f);
					allverts[i] = verts;
				}

				alloffsets[i] = offsets;
			}

			SetVertices(allverts, alloffsets );
			SetupSRB2CoronaPreview();
			
			Vector3D pos = Thing.Position;
			if(Thing.Type == 9501)
			{
				if(Thing.Sector != null)
				{ 
					SectorData sd = mode.GetSectorData(Thing.Sector);
					pos.z = sd.Ceiling.sector.CeilHeight + Thing.Position.z;
				}
			}
			else if(Thing.Type == 9500)
			{
				if(Thing.Sector != null)
				{ 
					SectorData sd = mode.GetSectorData(Thing.Sector);
					pos.z = sd.Floor.sector.FloorHeight + Thing.Position.z;
				}
			}
			else if (Thing.Type == 750)
			{
				if (Thing.Sector != null)
				{
					SectorData sd = mode.GetSectorData(Thing.Sector);
					pos.z = (Thing.Args[0] == 0) ? sd.Floor.sector.FloorHeight + Thing.Position.z : Thing.Position.z;
				}
			}
			else if(info.AbsoluteZ || Thing.AbsoluteZ)
			{
				pos.z = Thing.Position.z - (Thing.IsFlipped ? thingheight : 0.0f);
			}
			else if(Thing.IsFlipped)
			{
				if(Thing.Sector != null)
				{
					SectorData sd = mode.GetSectorData(Thing.Sector);
					double maxz = sd.Ceiling.plane.GetZ(Thing.Position) - thingheight;
					pos.z = maxz;

					if(Thing.Position.z > 0 || nointeraction) pos.z -= Thing.Position.z;

					if(!nointeraction)
					{
						double minz = sd.Floor.plane.GetZ(Thing.Position);
						if(pos.z < minz) pos.z = Math.Min(minz, maxz);
					}
				}
			}
			else
			{
				if(Thing.Sector != null)
				{
					SectorData sd = mode.GetSectorData(Thing.Sector);
					double minz = sd.Floor.plane.GetZ(Thing.Position);
					pos.z = minz;

					if(Thing.Position.z > 0 || nointeraction) pos.z += Thing.Position.z;

					if(!nointeraction)
					{
						double maxz = sd.Ceiling.plane.GetZ(Thing.Position) - (info.CenterHitbox ? thingheight / 2 : thingheight);
						if(pos.z > maxz) pos.z = Math.Max(minz, maxz);
					}
				}
			}

			int[] float16 = new int[] {558, 559, 560};
			int[] float24 = new int[] {300, 301, 302, 303, 304, 305, 306, 307, 308, 309, 320, 321, 330, 331, 332, 333, 334, 335, 520, 1706, 1800};

			int sign = Thing.IsFlipped ? -1 : 1;

			if (Thing.Type == 322 && Thing.Args[1] == 0)
				pos.z += (24 * sign) * Thing.GetEffectiveObjectScale();
			else if (float16.Contains(Thing.Type) && Thing.Args[0] == 0)
				pos.z += (16 * sign) * Thing.GetEffectiveObjectScale();
			else if (float24.Contains(Thing.Type) && Thing.Args[0] == 0)
				pos.z += (24 * sign) * Thing.GetEffectiveObjectScale();


			SetPosition(pos);
			SetCageColor(Thing.Color);

			cageradius2 = thingradius * Angle2D.SQRT2;
			cageradius2 = cageradius2 * cageradius2;
			pos2d = pos;

			if(sizeless)
			{ 
				boxp1 = new Vector3D(pos.x - thingradius, pos.y - thingradius, pos.z - thingradius/2);
				boxp2 = new Vector3D(pos.x + thingradius, pos.y + thingradius, pos.z + thingradius/2);
			}
			else if (info.CenterHitbox)
			{
				boxp1 = new Vector3D(pos.x - thingradius, pos.y - thingradius, pos.z - thingheight / 2);
				boxp2 = new Vector3D(pos.x + thingradius, pos.y + thingradius, pos.z + thingheight / 2);
			}
			else 
			{
				boxp1 = new Vector3D(pos.x - thingradius, pos.y - thingradius, pos.z);
				boxp2 = new Vector3D(pos.x + thingradius, pos.y + thingradius, pos.z + thingheight);
			}

			if(coronaradius > 0.0f)
			{
				cageradius2 = Math.Max(cageradius2, coronaradius * coronaradius * 2.0);
				boxp1.x = Math.Min(boxp1.x, pos.x - coronaradius);
				boxp1.y = Math.Min(boxp1.y, pos.y - coronaradius);
				boxp1.z = Math.Min(boxp1.z, pos.z + coronabottom);
				boxp2.x = Math.Max(boxp2.x, pos.x + coronaradius);
				boxp2.y = Math.Max(boxp2.y, pos.y + coronaradius);
				boxp2.z = Math.Max(boxp2.z, pos.z + coronatop);
			}
			
			changed = false;
			return true;
		}

		private void SetupSRB2CoronaPreview()
		{
			coronaradius = 0.0f;
			coronabottom = 0.0f;
			coronatop = 0.0f;

			if(!Thing.HasSRB2CoronaPreview)
			{
				coronasprite = null;
				SetCoronaPreview(null, null);
				return;
			}

			coronasprite = General.Map.Data.GetSpriteImage("FLAMM0");
			if(coronasprite == null || coronasprite is UnknownImage)
			{
				SetCoronaPreview(null, null);
				return;
			}

			if(!coronasprite.IsImageLoaded && !coronasprite.LoadFailed)
				coronasprite.RequestPriorityLoad();
			if(!coronasprite.IsImageLoaded)
			{
				isloaded = false;
				SetCoronaPreview(null, null);
				return;
			}

			float coronascale = Thing.SRB2CoronaScale;
			float spritewidth = coronasprite.ScaledWidth;
			float spriteheight = coronasprite.ScaledHeight;
			float spriteleftoffset = (float)((coronasprite.OffsetX == int.MinValue ? 0 : coronasprite.OffsetX) * coronasprite.Scale.x);
			float spritetopoffset = (float)((coronasprite.OffsetY == int.MinValue ? 0 : coronasprite.OffsetY) * coronasprite.Scale.y);
			float coronaleft = -spriteleftoffset * coronascale;
			float coronaright = (spritewidth - spriteleftoffset) * coronascale;
			float coronaheight = spriteheight * coronascale;

			if(Thing.IsFlipped)
			{
				float objectscale = Thing.GetEffectiveObjectScale();
				float particlebottom = thingheight - Thing.SRB2CoronaOffset - 4.0f * objectscale;
				float particleheight = 4.0f * coronascale;
				coronabottom = particlebottom + particleheight - spritetopoffset * coronascale;
			}
			else
			{
				coronabottom = Thing.SRB2CoronaOffset + (spritetopoffset - spriteheight) * coronascale;
			}

			coronatop = coronabottom + coronaheight;
			coronaradius = Math.Max(Math.Abs(coronaleft), Math.Abs(coronaright));

			int color = new PixelColor(32, 255, 255, 255).ToInt();
			float bottomv = Thing.IsFlipped ? 0.0f : 1.0f;
			float topv = Thing.IsFlipped ? 1.0f : 0.0f;
			WorldVertex[] verts = new WorldVertex[6];
			verts[0] = new WorldVertex(coronaleft, 0.0f, coronabottom, color, 0.0f, bottomv);
			verts[1] = new WorldVertex(coronaleft, 0.0f, coronatop, color, 0.0f, topv);
			verts[2] = new WorldVertex(coronaright, 0.0f, coronatop, color, 1.0f, topv);
			verts[3] = verts[0];
			verts[4] = verts[2];
			verts[5] = new WorldVertex(coronaright, 0.0f, coronabottom, color, 1.0f, bottomv);
			SetCoronaPreview(coronasprite, verts);
		}
		
		public override void Dispose()
		{
			if(!IsDisposed)
			{
				sprites = null;
				coronasprite = null;

				base.Dispose();
			}
		}
		
		#endregion
		
		#region ================== Methods
		
		public void Rebuild()
		{
			info = General.Map.Data.GetThingInfo(Thing.Type);

			nointeraction = (info.Actor != null && info.Actor.GetFlagValue("nointeraction", false));

			sprites = new ImageData[info.SpriteFrame.Length];
			for(int i = 0; i < info.SpriteFrame.Length; i++)
			{
				sprites[i] = General.Map.Data.GetSpriteImage(info.SpriteFrame[i].Sprite);
			}
			
			Setup();
		}
		
		public override void Update()
		{
			if(!isloaded)
			{
				isloaded = true;
				foreach(ImageData sprite in sprites)
				{
					if(!sprite.IsImageLoaded)
					{
						isloaded = false;
						break;
					}
				}

				if(isloaded) Setup();
			}
			
			base.Update();
		}

		public override bool PickFastReject(Vector3D from, Vector3D to, Vector3D dir)
		{
			if(!General.Map.Renderer3D.DrawThingCages && info.DistanceCheckSq < int.MaxValue
				&& (Thing.Position - General.Map.VisualCamera.Position).GetLengthSq() > info.DistanceCheckSq)
				return false;

			double distance2 = Line2D.GetDistanceToLineSq(from, to, pos2d, false);
			return (distance2 <= cageradius2);
		}

		public override bool PickAccurate(Vector3D from, Vector3D to, Vector3D dir, ref double u_ray)
		{
			Vector3D delta = to - from;
			double tfar = double.MaxValue;
			double tnear = double.MinValue;
			
			
			if(delta.x == 0.0f)
			{
				if(from.x > boxp2.x || from.x < boxp1.x)
				{
					return false;
				}
			}
			else
			{
				double tmp = 1.0f / delta.x;
				double t1 = (boxp1.x - from.x) * tmp;
				double t2 = (boxp2.x - from.x) * tmp;
				if(t1 > t2) General.Swap(ref t1, ref t2);
				if(t1 > tnear) tnear = t1;
				if(t2 < tfar) tfar = t2;
				if(tnear > tfar || tfar < 0.0f)
				{
					return false;
				}
			}
			
			if(delta.y == 0.0f)
			{
				if(from.y > boxp2.y || from.y < boxp1.y)
				{
					return false;
				}
			}
			else
			{
				double tmp = 1.0f / delta.y;
				double t1 = (boxp1.y - from.y) * tmp;
				double t2 = (boxp2.y - from.y) * tmp;
				if(t1 > t2) General.Swap(ref t1, ref t2);
				if(t1 > tnear) tnear = t1;
				if(t2 < tfar) tfar = t2;
				if(tnear > tfar || tfar < 0.0f)
				{
					return false;
				}
			}
			
			if(delta.z == 0.0f)
			{
				if(from.z > boxp2.z || from.z < boxp1.z)
				{
					return false;
				}
			}
			else
			{
				double tmp = 1.0f / delta.z;
				double t1 = (boxp1.z - from.z) * tmp;
				double t2 = (boxp2.z - from.z) * tmp;
				if(t1 > t2) General.Swap(ref t1, ref t2);
				if(t1 > tnear) tnear = t1;
				if(t2 < tfar) tfar = t2;
				if(tnear > tfar || tfar < 0.0f)
				{
					return false;
				}
			}
			
			u_ray = (tnear > 0.0f) ? tnear : tfar;
			return true;
		}

		public bool IsSelected() 
		{
			return selected;
		}
		
		#endregion

		#region ================== Events

		public void OnSelectBegin() { }
		public void OnEditBegin() { }
		public void OnChangeTargetBrightness(bool up, bool local) { }
		public bool OnChangeTextureOffset(int horizontal, int vertical, bool doSurfaceAngleCorrection) { return true; }
		public void OnSelectTexture() { }
		public void OnCopyTexture() { }
		public void OnPasteTexture() { }
		public void OnCopyTextureOffsets() { }
		public void OnPasteTextureOffsets() { }
		public void OnTextureAlign(bool alignx, bool aligny) { }
		public void OnToggleUpperUnpegged() { }
		public void OnToggleLowerUnpegged() { }
		public void OnTogglePegMidtexture() { }
		public void OnToggleSlopeSkew() { }
		public void OnProcess(long deltatime) { }
		public void OnTextureFloodfill() { }
		public void OnInsert() { }
		public void OnTextureFit(FitTextureOptions options) { }
		public void ApplyTexture(string texture) { }
		public void ApplyUpperUnpegged(bool set) { }
		public void ApplyLowerUnpegged(bool set) { }
		public void ApplyLineFlag(string flag, string name) { }
		public void SelectNeighbours(bool select, bool withSameTexture, bool withSameHeight, bool stopatselected) { }
		public virtual void OnPaintSelectEnd() { }

		public string GetTextureName() { return ""; }

		public void OnSelectEnd()
		{
			if(this.selected)
			{
				this.selected = false;
				mode.RemoveSelectedObject(this);
			}
			else
			{
				this.selected = true;
				mode.AddSelectedObject(this);
			}
		}

		public void OnDelete() 
		{
			mode.CreateUndo("Delete thing");
			mode.SetActionResult("Deleted a thing.");

			this.Thing.Fields.BeforeFieldsChange();
			this.Thing.Dispose();
			this.Dispose();

			General.Map.IsChanged = true;
			General.Map.ThingsFilter.Update();
		}
		
		public void OnCopyProperties()
		{
			BuilderPlug.Me.CopiedThingProps = new ThingProperties(Thing);
			mode.SetActionResult("Copied thing properties.");
		}
		
		public void OnPasteProperties(bool usecopysettings)
		{
			if(BuilderPlug.Me.CopiedThingProps != null)
			{
				mode.CreateUndo("Paste thing properties");
				mode.SetActionResult("Pasted thing properties.");
				BuilderPlug.Me.CopiedThingProps.Apply(new List<Thing> { Thing }, usecopysettings);
				Thing.UpdateConfiguration();
				this.Rebuild();
				mode.ShowTargetInfo();
			}
		}
		
		public void OnEditEnd()
		{
			if(General.Interface.IsActiveWindow)
			{
				
				List<Thing> things = mode.GetSelectedThings();
				updateList = new HashSet<BaseVisualThing>();
				foreach(Thing t in things)
				{
					VisualThing vt = mode.GetVisualThing(t);
					if(vt != null) updateList.Add((BaseVisualThing)vt);
				}

				try
				{
					General.Interface.OnEditFormValuesChanged += Interface_OnEditFormValuesChanged;
					mode.StartRealtimeInterfaceUpdate(SelectionType.Things);
					General.Interface.ShowEditThings(things);
				}
				finally
				{
					mode.StopRealtimeInterfaceUpdate(SelectionType.Things);
					General.Interface.OnEditFormValuesChanged -= Interface_OnEditFormValuesChanged;
					updateList.Clear();
					updateList = null;
				}
			}
		}

		private void Interface_OnEditFormValuesChanged(object sender, EventArgs e)
		{
			if (updateList == null) return;
			foreach(BaseVisualThing vt in updateList) vt.Changed = true;
		}

		public void OnResetTextureOffset() 
		{
			mode.CreateUndo("Reset thing scale");

			Thing.SetScale(1.0f, 1.0f);
			mode.ResetSpringScale(Thing);
			mode.SetActionResult("Thing scale reset.");

			this.Changed = true;
		}

		public void OnResetLocalTextureOffset() 
		{
			mode.CreateUndo("Reset thing scale, pitch and roll");

			Thing.SetScale(1.0f, 1.0f);
			mode.ResetSpringScale(Thing);
			Thing.SetPitch(0);
			Thing.SetRoll(0);
			mode.SetActionResult("Thing scale, pitch and roll reset.");

			this.Changed = true;
		}
		
		public void OnChangeTargetHeight(int amount)
		{
			if(General.Map.FormatInterface.HasThingHeight)
			{
				if((General.Map.UndoRedo.NextUndo == null) || (General.Map.UndoRedo.NextUndo.TicketID != undoticket))
					undoticket = mode.CreateUndo("Change thing height");

				double newz = Thing.Position.z + ((Thing.IsFlipped && !Thing.AbsoluteZ) ? -amount : amount);
				if(!Thing.AbsoluteZ && !Thing.IsFlipped && newz < 0.0) newz = 0.0;
				Thing.Move(new Vector3D(Thing.Position.x, Thing.Position.y, newz));

				mode.SetActionResult("Changed thing height to " + Thing.Position.z + ".");
				
				ThingData td = mode.GetThingData(this.Thing);
				foreach(KeyValuePair<Sector, bool> s in td.UpdateAlso)
				{
					if(mode.VisualSectorExists(s.Key))
					{
						BaseVisualSector vs = (BaseVisualSector)mode.GetVisualSector(s.Key);
						vs.UpdateSectorGeometry(s.Value);
					}
				}
				
				this.Changed = true;
			}
		}

		public void OnChangeScale(int incrementX, int incrementY)
		{
			if(!General.Map.UDMF || sprites == null || !sprites[0].IsImageLoaded) return;
			
			if((General.Map.UndoRedo.NextUndo == null) || (General.Map.UndoRedo.NextUndo.TicketID != undoticket))
				undoticket = mode.CreateUndo("Change thing scale");

			double scaleX = Thing.ScaleX;
			double scaleY = Thing.ScaleY;
			ImageData sprite = sprites[0];

			if (incrementX == incrementY)
			{
				scaleX = UniFields.GetFloat(Thing.Fields, "mobjscale", 1.0);

				if (Math.Abs(incrementX) == 1)
				{
					incrementX *= scaleX < 1.0 || (scaleX < 1.1 && incrementX < 0) ? 5 : 10;
					UniFields.SetFloat(Thing.Fields, "mobjscale", ((scaleX * 100) + incrementX) / 100, 1.0);
				}
				else if (Math.Abs(incrementX) == 2)
					UniFields.SetFloat(Thing.Fields, "mobjscale", incrementX < 0 ? scaleX / 2 : scaleX * 2, 1.0);

				scaleX = scaleY = UniFields.GetFloat(Thing.Fields, "mobjscale", 1.0);
			}
			else
			{
				if (incrementX != 0)
				{
					double pix = (int)Math.Round(sprite.Width * scaleX) + incrementX;
					double newscaleX = Math.Round(pix / sprite.Width, 3);
					scaleX = (newscaleX == 0 ? scaleX * -1 : newscaleX);
				}

				if (incrementY != 0)
				{
					double pix = (int)Math.Round(sprite.Height * scaleY) + incrementY;
					double newscaleY = Math.Round(pix / sprite.Height, 3);
					scaleY = (newscaleY == 0 ? scaleY * -1 : newscaleY);
				}

				Thing.SetScale(scaleX, scaleY);
			}

			mode.SetActionResult("Changed thing scale to " + scaleX.ToString("F03", CultureInfo.InvariantCulture) + ", " + scaleY.ToString("F03", CultureInfo.InvariantCulture) + " (" + (int)Math.Round(sprite.Width * scaleX) + " x " + (int)Math.Round(sprite.Height * scaleY) + ").");

			this.Changed = true;
		}

		public void OnMove(Vector3D newposition) 
		{
			if((General.Map.UndoRedo.NextUndo == null) || (General.Map.UndoRedo.NextUndo.TicketID != undoticket))
				undoticket = mode.CreateUndo("Move thing");
			Thing.Move(newposition);
			mode.SetActionResult("Changed thing position to " + Thing.Position + ".");

			ThingData td = mode.GetThingData(this.Thing);
			foreach(KeyValuePair<Sector, bool> s in td.UpdateAlso) 
			{
				if(mode.VisualSectorExists(s.Key)) 
				{
					BaseVisualSector vs = (BaseVisualSector)mode.GetVisualSector(s.Key);
					vs.UpdateSectorGeometry(s.Value);
				}
			}

			this.Changed = true;
		}

		public virtual void OnMouseMove(MouseEventArgs e)
		{
			if (mode.PaintSelectPressed)
			{
				if (mode.PaintSelectType == this.GetType() && mode.Highlighted != this)
				{
					if (General.Interface.ShiftState ^ BuilderPlug.Me.AdditivePaintSelect)
					{
						if (!selected)
						{
							selected = true;
							mode.AddSelectedObject(this);
						}
					}
					else if (General.Interface.CtrlState)
					{
						if (selected)
						{
							selected = false;
							mode.RemoveSelectedObject(this);
						}
					}
					else
					{
						if (selected)
							mode.RemoveSelectedObject(this);
						else
							mode.AddSelectedObject(this);

						selected = !selected;
					}
				}
			}
		}

		public virtual void OnPaintSelectBegin()
		{
			mode.PaintSelectType = this.GetType();

			if (General.Interface.ShiftState ^ BuilderPlug.Me.AdditivePaintSelect)
			{
				if (!selected)
				{
					selected = true;
					mode.AddSelectedObject(this);
				}
			}
			else if (General.Interface.CtrlState)
			{
				if (selected)
				{
					selected = false;
					mode.RemoveSelectedObject(this);
				}
			}
			else
			{
				if (selected)
					mode.RemoveSelectedObject(this);
				else
					mode.AddSelectedObject(this);

				selected = !selected;
			}
		}

		public void SetAngle(int newangle)
		{
			if((General.Map.UndoRedo.NextUndo == null) || (General.Map.UndoRedo.NextUndo.TicketID != undoticket))
				undoticket = mode.CreateUndo("Change thing angle");
			Thing.Rotate(newangle);
			mode.SetActionResult("Changed thing angle to " + Thing.AngleDoom + ".");
			this.Changed = true;
		}

		public void SetPitch(int newpitch)
		{
			if(!General.Map.UDMF) return;
			if((General.Map.UndoRedo.NextUndo == null) || (General.Map.UndoRedo.NextUndo.TicketID != undoticket))
				undoticket = mode.CreateUndo("Change thing pitch");
			Thing.SetPitch(newpitch);
			mode.SetActionResult("Changed thing pitch to " + Thing.Pitch + ".");
			this.Changed = true;
		}

		public void SetRoll(int newroll)
		{
			if(!General.Map.UDMF) return;
			if((General.Map.UndoRedo.NextUndo == null) || (General.Map.UndoRedo.NextUndo.TicketID != undoticket))
				undoticket = mode.CreateUndo("Change thing roll");
			Thing.SetRoll(newroll);
			mode.SetActionResult("Changed thing roll to " + Thing.Roll + ".");
			this.Changed = true;
		}
		
		#endregion
	}
}
