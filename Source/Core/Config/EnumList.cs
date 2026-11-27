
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

using System.Collections;
using System.Collections.Generic;
using CodeImp.DoomBuilder.IO;

#endregion

namespace CodeImp.DoomBuilder.Config
{
	public class EnumList : List<EnumItem>
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		private readonly string name;

		#endregion

		#region ================== Properties

		public string Name { get { return name; } }

		#endregion

		#region ================== Constructor

		internal EnumList() { }

		internal EnumList(int capacity) : base(capacity) { }

		internal EnumList(IDictionary dic)
		{
			this.name = "<unnamed>";
			
			foreach(DictionaryEntry de in dic)
			{
				EnumItem item = new EnumItem(de.Key.ToString(), de.Value.ToString());
				base.Add(item);
			}
		}

		internal EnumList(string name, Configuration cfg)
		{
			this.name = name;
			
			IDictionary dic = cfg.ReadSetting("enums." + name, new Hashtable());
			foreach(DictionaryEntry de in dic)
			{
				EnumItem item = new EnumItem(de.Key.ToString(), de.Value.ToString());
				base.Add(item);
			}
		}

		#endregion

		#region ================== Methods

		public EnumItem GetByEnumIndex(string value)
		{
			foreach(EnumItem i in this)
			{
				if(i.Value == value) return i;
			}

			return null;
		}

		#endregion
	}
}
