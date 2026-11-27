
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
using System;

#endregion

namespace CodeImp.DoomBuilder.IO
{
	public sealed class UniversalCollection : List<UniversalEntry>
	{
		private const int DirectLookupLimit = 8;

		private string comment;
		private Dictionary<string, UniversalEntry> entriesbykey;
		
		public string Comment { get { return comment; } set { comment = value; } }

		public void Add(string key, object value)
		{
			Add(new UniversalEntry(key, value));
		}

		public new void Add(UniversalEntry entry)
		{
			base.Add(entry);
			if(entry != null && entriesbykey != null) entriesbykey[entry.Key] = entry;
		}

		public bool TryGetEntry(string key, out UniversalEntry entry)
		{
			if(key == null) throw new ArgumentNullException(nameof(key));
			if(entriesbykey != null) return entriesbykey.TryGetValue(key, out entry);

			if(Count > DirectLookupLimit)
			{
				var index = new Dictionary<string, UniversalEntry>(StringComparer.Ordinal);
				foreach(UniversalEntry field in this)
					if(field != null) index[field.Key] = field;
				entriesbykey = index;
				return index.TryGetValue(key, out entry);
			}

			for(int i = Count - 1; i >= 0; i--)
			{
				UniversalEntry candidate = this[i];
				if(candidate != null && string.Equals(candidate.Key, key, StringComparison.Ordinal))
				{
					entry = candidate;
					return true;
				}
			}
			entry = null;
			return false;
		}
	}
}
