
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
using System.Globalization;

#endregion

namespace CodeImp.DoomBuilder.Config
{
	/// <summary>
	/// Option in generalized types.
	/// </summary>
	public class GeneralizedOption
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		private string name;
		private List<GeneralizedBit> bits;
		private int bitstep;
		public int BitsStep { get { return bitstep; } }
		
		#endregion

		#region ================== Properties

		public string Name { get { return name; } }
		public List<GeneralizedBit> Bits { get { return bits; } }

		#endregion

		#region ================== Constructor / Disposer

		internal GeneralizedOption(string structure, string cat, string name, IDictionary bitslist)
		{
			string fullpath;
			
			if(cat.Length > 0) fullpath = structure + "." + cat;
				else fullpath = structure;

			this.name = CultureInfo.CurrentCulture.TextInfo.ToTitleCase(name);
			this.bits = new List<GeneralizedBit>();

			foreach(DictionaryEntry de in bitslist)
			{
				int index;
				string key = de.Key.ToString();
				if (int.TryParse(key, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out index))
				{
					this.bits.Add(new GeneralizedBit(index, de.Value.ToString()));
				}
				else
				{
					if (key == "name")
						this.name = de.Value.ToString();
					else
						General.ErrorLogger.Add(ErrorType.Warning, "Structure \"" + fullpath + "." + name + "\" contains invalid entries. The keys must be numeric.");
				}
			}
			
			bits.Sort();

			
			if(bits.Count > 1)
			{
				bitstep = bits[1].Index;

				#if DEBUG
				for(int i = 1; i < bits.Count; i++)
				{
					if(bits[i].Index - bits[i - 1].Index != bitstep)
						General.ErrorLogger.Add(ErrorType.Warning, "Structure \"" + fullpath + "." + name + "\" contains options with mixed increments (option \"" + bits[i].Title + "\" increment (" + (bits[i - 1].Index - bits[i].Index) + ") doesn't match the structure increment (" + bitstep + ")).");
				}
				#endif
			}

			GC.SuppressFinalize(this);
		}

#endregion

#region ================== Methods

		public override string ToString()
		{
			return name;
		}
		
#endregion
	}
}
