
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

#endregion

namespace CodeImp.DoomBuilder.Config
{
	public class EnumItem : IComparable<EnumItem>
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		private readonly string value;
		private readonly string title;

		#endregion

		#region ================== Properties

		public string Value { get { return value; } }
		public string Title { get { return title; } }

		#endregion

		#region ================== Constructor

		public EnumItem(string value, string title)
		{
			this.value = value;
			this.title = title;
		}
		
		#endregion

		#region ================== Methods

		public override string ToString()
		{
			return title;
		}

		public int CompareTo(EnumItem other)
		{
			int thisval = GetIntValue();
			int otherval = other.GetIntValue();
			if(thisval < otherval) return -1;
			if(thisval > otherval) return 1;
			return 0;
		}

		public int GetIntValue()
		{
			int result;
			return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result) ? result : 0;
		}
		
		#endregion
	}
}
