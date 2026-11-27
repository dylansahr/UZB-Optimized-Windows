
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
using System.Globalization;
using System.IO;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Rendering;

#endregion

namespace CodeImp.DoomBuilder.ZDoom
{
	public sealed class PatchStructure
	{
		#region ================== Constants

		private const string IGNORE_SPRITE = "TNT1A0";

		#endregion

		#region ================== Variables

		private readonly string name;
		private readonly int offsetx;
		private readonly int offsety;
		private readonly bool flipx;
		private readonly bool flipy;
		private readonly float alpha;
		private readonly int rotation;
		private readonly TexturePathRenderStyle renderstyle;
		private readonly PixelColor blendcolor;
		private readonly TexturePathBlendStyle blendstyle;
		private static readonly string[] renderStyles = { "copy", "translucent", "add", "subtract", "reversesubtract", "modulate", "copyalpha", "copynewalpha", "overlay" };
		private readonly bool skip;

		#endregion

		#region ================== Properties

		public string Name { get { return name; } }
		public int OffsetX { get { return offsetx; } }
		public int OffsetY { get { return offsety; } }
		public bool FlipX { get { return flipx; } }
		public bool FlipY { get { return flipy; } }
		public float Alpha { get { return alpha; } }
		public int Rotation { get { return rotation; } }
		public TexturePathRenderStyle RenderStyle { get { return renderstyle; } }
		public TexturePathBlendStyle BlendStyle { get { return blendstyle; } }
		public PixelColor BlendColor { get { return blendcolor; } }
		public bool Skip { get { return skip; } }

		#endregion

		#region ================== Constructor / Disposer

		internal PatchStructure(TexturesParser parser)
		{
			alpha = 1.0f;
			renderstyle = TexturePathRenderStyle.COPY;
			blendstyle = TexturePathBlendStyle.NONE;
			

			parser.SkipWhitespace(true);
			if(!parser.ReadTextureName(out name, TextureNamespace.PATCH)) return;
			if(string.IsNullOrEmpty(name))
			{
				parser.ReportError("Expected patch name");
				return;
			}

			skip = (name.ToUpperInvariant() == IGNORE_SPRITE);

			name = name.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);

			if(!parser.NextTokenIs(",")) return;

			parser.SkipWhitespace(true);
			string tokenstr = parser.ReadToken();
			if(string.IsNullOrEmpty(tokenstr) || !int.TryParse(tokenstr, NumberStyles.Integer, CultureInfo.InvariantCulture, out offsetx))
			{
				parser.ReportError("Expected offset in pixels");
				return;
			}

			if(!parser.NextTokenIs(",")) return;

			parser.SkipWhitespace(true);
			tokenstr = parser.ReadToken();
			if(string.IsNullOrEmpty(tokenstr) || !int.TryParse(tokenstr, NumberStyles.Integer, CultureInfo.InvariantCulture, out offsety))
			{
				parser.ReportError("Expected offset in pixels");
				return;
			}

			if(!parser.NextTokenIs("{", false)) return;

			bool done = false;
			while(!done && parser.SkipWhitespace(true))
			{
				string token = parser.ReadToken();
				token = token.ToLowerInvariant();

				switch(token) 
				{
					case "flipx":
						flipx = true;
						break;

					case "flipy":
						flipy = true;
						break;

					case "alpha":
						if(!ReadTokenFloat(parser, token, out alpha)) return;
						alpha = General.Clamp(alpha, 0.0f, 1.0f);
						break;

					case "rotate":
						if(!ReadTokenInt(parser, token, out rotation)) return;
						rotation = rotation % 360;
						if(rotation < 0) rotation += 360;

						if(rotation != 0 && rotation != 90 && rotation != 180 && rotation != 270) 
						{
							parser.LogWarning("Unsupported rotation (" + rotation + ") in patch \"" + name + "\"");
							rotation = 0;
						}
						break;

					case "style":
						string s;
						if(!ReadTokenString(parser, token, out s)) return;
						int index = Array.IndexOf(renderStyles, s.ToLowerInvariant());
						renderstyle = index == -1 ? TexturePathRenderStyle.COPY : (TexturePathRenderStyle) index;
						break;

					case "blend":
						parser.SkipWhitespace(false);
						PixelColor color = new PixelColor();

						token = parser.ReadToken(false);
						if(!parser.ReadByte(token, ref color.r))
						{
							if(!ZDTextParser.GetColorFromString(token, out color))
							{
								parser.ReportError("Unsupported patch blend definition");
								return;
							}
						}
						else
						{
							if(!parser.SkipWhitespace(false) ||
								!parser.NextTokenIs(",", false) || !parser.SkipWhitespace(false) || !parser.ReadByte(ref color.g) ||
								!parser.NextTokenIs(",", false) || !parser.SkipWhitespace(false) || !parser.ReadByte(ref color.b))
							{
								parser.ReportError("Unsupported patch blend definition");
								return;
							}
						}

						float blendalpha = -1f;
						parser.SkipWhitespace(false);
						if(parser.NextTokenIs(",", false))
						{
							parser.SkipWhitespace(false);
							if(!ReadTokenFloat(parser, token, out blendalpha))
							{
								parser.ReportError("Unsupported patch blend alpha value");
								return;
							}
						}

						if(blendalpha > 0.0f)
						{
							color.a = (byte)General.Clamp((int)(blendalpha * 255), 1, 254);
							blendstyle = TexturePathBlendStyle.TINT;

						}
						else if(blendalpha < 0.0f)
						{
							color.a = 255;
							blendstyle = TexturePathBlendStyle.BLEND;
						}
						else
						{
							parser.LogWarning("Blend with zero alpha will be ignored by ZDoom");
							break;
						}

						blendcolor = color;
						break;

					case "}":
						done = true;
						break;
				}
			}
		}

		#endregion

		#region ================== Methods

		private static bool ReadTokenFloat(TexturesParser parser, string propertyname, out float value)
		{
			parser.SkipWhitespace(true);
			string strvalue = parser.ReadToken();
			if(!string.IsNullOrEmpty(strvalue))
			{
				if(!float.TryParse(strvalue, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
				{
					parser.ReportError("Expected numeric value for property \"" + propertyname + "\"");
					return false;
				}
				return true;
			}

			parser.ReportError("Expected a value for property \"" + propertyname + "\"");
			value = 0.0f;
			return false;
		}

		private static bool ReadTokenInt(TexturesParser parser, string propertyname, out int value)
		{
			parser.SkipWhitespace(true);
			string strvalue = parser.ReadToken();
			if(!string.IsNullOrEmpty(strvalue))
			{
				if(!int.TryParse(strvalue, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
				{
					parser.ReportError("Expected integral value for property \"" + propertyname + "\"");
					return false;
				}

				return true;
			}

			parser.ReportError("Expected a value for property \"" + propertyname + "\"");
			value = 0;
			return false;
		}

		private static bool ReadTokenString(TexturesParser parser, string propertyname, out string value) 
		{
			parser.SkipWhitespace(true);
			value = parser.StripTokenQuotes(parser.ReadToken());
			
			if(string.IsNullOrEmpty(value)) 
			{
				parser.ReportError("Expected a value for property \"" + propertyname + "\"");
				return false;
			}

			return true;
		}

		#endregion
	}
}
