#region ================== Namespaces

using CodeImp.DoomBuilder.Map;
using System;
using System.Collections.Generic;
using System.Windows.Forms;

#endregion

namespace CodeImp.DoomBuilder.Windows
{
	public interface ILinedefEditForm
	{
		ICollection<Linedef> EditedLinedefs { get; }
		bool InvisibleFOFPreviewAlphaChanged { get; }

		event EventHandler OnValuesChanged;
		event EventHandler Closed;

		void Setup(ICollection<Linedef> lines, bool selectfront, bool selectback);
		DialogResult ShowDialog(IWin32Window owner);
		void Dispose();
	}

	public sealed class FOFRenderPreviewEventArgs : EventArgs
	{
		public IReadOnlyDictionary<Linedef, int[]> Arguments { get; }
		public bool HideWaterPlanes { get; }

		internal FOFRenderPreviewEventArgs(IReadOnlyDictionary<Linedef, int[]> arguments, bool hideWaterPlanes)
		{
			Arguments = arguments;
			HideWaterPlanes = hideWaterPlanes;
		}
	}
}
