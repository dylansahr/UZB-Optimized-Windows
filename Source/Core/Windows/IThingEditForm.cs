#region ================== Namespaces

using CodeImp.DoomBuilder.Map;
using System;
using System.Collections.Generic;
using System.Windows.Forms;

#endregion

namespace CodeImp.DoomBuilder.Windows
{
	public interface IThingEditForm
	{
		event EventHandler OnValuesChanged;
		event EventHandler Closed;

		void Setup(ICollection<Thing> things);
		DialogResult ShowDialog(IWin32Window owner);
		void Dispose();
	}
}
