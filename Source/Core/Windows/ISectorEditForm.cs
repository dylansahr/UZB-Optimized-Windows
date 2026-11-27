#region ================== Namespaces

using CodeImp.DoomBuilder.Map;
using System;
using System.Collections.Generic;
using System.Windows.Forms;

#endregion

namespace CodeImp.DoomBuilder.Windows
{
	public interface ISectorEditForm
	{
		event EventHandler OnValuesChanged;
		event EventHandler Closed;

		void Setup(ICollection<Sector> sectors);
		DialogResult ShowDialog(IWin32Window owner);
		void Dispose();
	}
}
