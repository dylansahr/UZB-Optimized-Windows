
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

#endregion

namespace CodeImp.DoomBuilder.Config
{
	public class LinedefActionCategory : IComparable<LinedefActionCategory>
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		private string name;
		private string title;

		private List<LinedefActionInfo> actions;

		private bool isdisposed;

		#endregion

		#region ================== Properties

		public string Name { get { return name; } }
		public string Title { get { return title; } }
		public List<LinedefActionInfo> Actions { get { return actions; } }
		public bool IsDisposed { get { return isdisposed; } }

		#endregion

		#region ================== Constructor / Disposer

		internal LinedefActionCategory(string name, string title)
		{
			this.name = name;
			this.title = title;
			this.actions = new List<LinedefActionInfo>();

			GC.SuppressFinalize(this);
		}

		internal void Dispose()
		{
			if(!isdisposed)
			{
				actions = null;
				
				isdisposed = true;
			}
		}

		#endregion

		#region ================== Methods

		internal void Add(LinedefActionInfo a)
		{
			actions.Add(a);
		}

		public int CompareTo(LinedefActionCategory other)
		{
			return string.Compare(this.name, other.name);
		}
		
		public override string ToString()
		{
			return title;
		}
		
		#endregion
	}
}
