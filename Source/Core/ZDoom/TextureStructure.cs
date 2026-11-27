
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

using System.Collections.Generic;
using System.Globalization;
using CodeImp.DoomBuilder.Data;

#endregion

namespace CodeImp.DoomBuilder.ZDoom
{
	public sealed class TextureStructure
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		private readonly TextureNamespace texturenamespace;
		private readonly string name;
		private readonly string virtualpath;
		private readonly int width;
		private readonly int height;
		
		private readonly float xscale;
		private readonly float yscale;
		private readonly int xoffset;
		private readonly int yoffset;
		private readonly bool worldpanning;
		private readonly bool optional;
		private readonly bool nulltexture;
		
		private readonly List<PatchStructure> patches;
		
		#endregion

		#region ================== Properties

		public TextureNamespace TextureNamespace { get { return texturenamespace; } }
		public string Name { get { return name; } }
		public int Width { get { return width; } }
		public int Height { get { return height; } }
		public float XScale { get { return xscale; } }
		public float YScale { get { return yscale; } }
		public int XOffset { get { return xoffset; } }
		public int YOffset { get { return yoffset; } }
		public bool Optional { get { return optional; } }
		public bool NullTexture { get { return nulltexture; } }
		public ICollection<PatchStructure> Patches { get { return patches; } }

		#endregion

		#region ================== Constructor / Disposer

		internal TextureStructure(TexturesParser parser, TextureNamespace texturenamespace, string virtualpath)
		{
			this.virtualpath = virtualpath;
			this.texturenamespace = texturenamespace;
			patches = new List<PatchStructure>(4);
			xscale = 0.0f;
			yscale = 0.0f;
			

			parser.SkipWhitespace(true);
			if(!parser.ReadTextureName(out name, texturenamespace)) return;

			if(name.ToLowerInvariant() == "optional")
			{
				optional = true;
				parser.SkipWhitespace(true);
				if(!parser.ReadTextureName(out name, texturenamespace)) return;
			}

			if(string.IsNullOrEmpty(name))
			{
				parser.ReportError("Expected " + texturenamespace + " name");
				return;
			}

			if(!parser.NextTokenIs(",")) return;

			parser.SkipWhitespace(true);
			string tokenstr = parser.ReadToken();
			if(string.IsNullOrEmpty(tokenstr) || !int.TryParse(tokenstr, NumberStyles.Integer, CultureInfo.InvariantCulture, out width))
			{
				parser.ReportError("Expected width in pixels");
				return;
			}

			if(!parser.NextTokenIs(",")) return;

			parser.SkipWhitespace(true);
			tokenstr = parser.ReadToken();
			if(string.IsNullOrEmpty(tokenstr) || !int.TryParse(tokenstr, NumberStyles.Integer, CultureInfo.InvariantCulture, out height))
			{
				parser.ReportError("Expected height in pixels");
				return;
			}

			if(!parser.NextTokenIs("{", false))
			{
				parser.ReportError("Expected begin of structure");
				return;
			}

			bool done = false;
			while(!done && parser.SkipWhitespace(true))
			{
				string token = parser.ReadToken();
				token = token.ToLowerInvariant();

				switch(token) 
				{
					case "xscale":
						if(!ReadTokenFloat(parser, token, out xscale)) return;
						break;

					case "yscale":
						if(!ReadTokenFloat(parser, token, out yscale)) return;
						break;

					case "worldpanning":
						worldpanning = true;
						break;

					case "nulltexture":
						nulltexture = true;
						break;

					case "offset":
						if(!ReadTokenInt(parser, token, out xoffset)) return;

						if(!parser.NextTokenIs(",")) return;

						if(!ReadTokenInt(parser, token, out yoffset)) return;
						break;

					case "patch":
						PatchStructure pt = new PatchStructure(parser);
						if(parser.HasError) break;

						patches.Add(pt);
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

		internal TEXTURESImage MakeImage()
		{
			float scalex = ((xscale == 0.0f) ? General.Map.Config.DefaultTextureScale : 1f / xscale);
			float scaley = ((yscale == 0.0f) ? General.Map.Config.DefaultTextureScale : 1f / yscale);

			TEXTURESImage tex = new TEXTURESImage(name, virtualpath, width, height, xoffset, yoffset, scalex, scaley, worldpanning, texturenamespace, optional, nulltexture);

			foreach(PatchStructure p in patches) tex.AddPatch(new TexturePatch(p));
			
			return tex;
		}
		
		#endregion
	}
}
