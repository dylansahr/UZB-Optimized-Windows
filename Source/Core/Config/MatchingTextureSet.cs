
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
using System.Text;
using CodeImp.DoomBuilder.Data;
using System.Text.RegularExpressions;

#endregion

namespace CodeImp.DoomBuilder.Config
{
	public sealed class MatchingTextureSet : TextureSet, IFilledTextureSet, IComparable<MatchingTextureSet>
	{
		#region ================== Variables
		
		private Regex regex;
		
		private List<ImageData> textures;
		private List<ImageData> flats;
		
		#endregion

		#region ================== Properties

		public ICollection<ImageData> Textures { get { return textures; } }
		public ICollection<ImageData> Flats { get { return flats; } }

		#endregion
		
		#region ================== Constructor / Destructor
		
		public MatchingTextureSet(ICollection<string> filters)
		{
			this.filters = new List<string>(filters);
			
			Setup();
		}
		
		internal MatchingTextureSet(DefinedTextureSet definedset)
		{
			this.name = definedset.Name;
			
			this.filters = new List<string>(definedset.Filters);
			
			Setup();
		}
		
		#endregion
		
		#region ================== Methods
		
		private void Setup()
		{
			StringBuilder regexstr = new StringBuilder("");
			foreach(string s in this.filters)
			{
				string ss = s.ToUpperInvariant();

				ss = ss.Replace("+", "\\+");
				ss = ss.Replace("\\", "\\\\");
				ss = ss.Replace("|", "\\|");
				ss = ss.Replace("{", "\\{");
				ss = ss.Replace("[", "\\[");
				ss = ss.Replace("(", "\\(");
				ss = ss.Replace(")", "\\)");
				ss = ss.Replace("^", "\\^");
				ss = ss.Replace("$", "\\$");
				ss = ss.Replace(".", "\\.");
				ss = ss.Replace("#", "\\#");
				ss = ss.Replace(" ", "\\ ");

				ss = ss.Replace("?", ".");

				ss = ss.Replace("*", ".*?");

				if(regexstr.Length > 0) regexstr.Append("|");

				regexstr.Append("(?:");

				regexstr.Append("\\A");

				regexstr.Append(ss);

				regexstr.Append("\\Z");

				regexstr.Append(")");
			}

			if(this.filters.Count == 0) regexstr.Append("\\Z\\A");
			
			regex = new Regex(regexstr.ToString(), RegexOptions.Compiled |
												   RegexOptions.CultureInvariant);

			textures = new List<ImageData>();
			flats = new List<ImageData>();
		}
		
		internal bool AddTexture(ImageData image)
		{
			if(regex.IsMatch(image.ShortName.ToUpperInvariant()))
			{
				textures.Add(image);
				return true;
			}
			else
			{
				return false;
			}
		}

		internal bool AddFlat(ImageData image)
		{
			if(regex.IsMatch(image.ShortName.ToUpperInvariant()))
			{
				flats.Add(image);
				return true;
			}
			else
			{
				return false;
			}
		}
		
		internal bool IsMatch(ImageData image)
		{
			return regex.IsMatch(image.ShortName.ToUpperInvariant());
		}

		public bool IsMatch(string texturename) 
		{
			return regex.IsMatch(texturename.ToUpperInvariant());
		}

		public int CompareTo(MatchingTextureSet other)
		{
			return string.Compare(this.name, other.name);
		}
		
		#endregion
	}
}
