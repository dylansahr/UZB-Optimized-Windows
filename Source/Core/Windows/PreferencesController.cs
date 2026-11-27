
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
using System.Windows.Forms;

#endregion

namespace CodeImp.DoomBuilder.Windows
{
	public class PreferencesController
	{
		#region ================== Delegates

		public delegate void AcceptDelegate(PreferencesController controller);
		public delegate void CancelDelegate(PreferencesController controller);

		public event AcceptDelegate OnAccept;
		public event CancelDelegate OnCancel;

		#endregion

		#region ================== Variables

		private PreferencesForm form;
		private bool allowaddtab;

		#endregion

		#region ================== Properties

		internal bool AllowAddTab { get { return allowaddtab; } set { allowaddtab = value; } }

		#endregion

		#region ================== Constructor / Destructor

		internal PreferencesController(PreferencesForm form)
		{
			this.form = form;
		}


		#endregion

		#region ================== Methods

		public void AddTab(TabPage tab)
		{
			if(!allowaddtab) throw new InvalidOperationException("Tab pages can only be added when the dialog is being initialized");

			form.AddTabPage(tab);
		}
		
		public void RaiseAccept()
		{
			if(OnAccept != null) OnAccept(this);
		}

		public void RaiseCancel()
		{
			if(OnCancel != null) OnCancel(this);
		}

		#endregion
	}
}
