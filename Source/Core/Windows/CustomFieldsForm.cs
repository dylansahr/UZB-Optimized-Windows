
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
using System.Windows.Forms;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Map;

#endregion

namespace CodeImp.DoomBuilder.Windows
{
	/// <summary>
	/// Dialog window that allows you to view and/or change custom UDMF fields.
	/// </summary>
	public partial class CustomFieldsForm : DelayedForm
	{
		private ICollection<MapElement> elements;

		private Action makeundo;

		public CustomFieldsForm(Action makeundo)
		{
			this.makeundo = makeundo;

			if (makeundo == null)
				throw new NotImplementedException("No method to create an undo snapshot specified. This would potentially lead to data loss.");

			InitializeComponent();
		}

		public static bool ShowDialog(IWin32Window owner, Action makeundo, string title, string elementname, ICollection<MapElement> elements, List<UniversalFieldInfo> fixedfields)
		{
			CustomFieldsForm f = new CustomFieldsForm(makeundo);
			f.Setup(title, elementname, elements, fixedfields);
			bool result = (f.ShowDialog(owner) == DialogResult.OK);
			f.Dispose();
			return result;
		}
		
		public void Setup(string title, string elementname, ICollection<MapElement> elements, List<UniversalFieldInfo> fixedfields)
		{
			this.elements = elements;
			this.Text = title;

			fieldslist.Setup(elementname);

			fieldslist.ListFixedFields(fixedfields);

			MapElement fe = General.GetByIndex(elements, 0);
			fieldslist.SetValues(fe.Fields, true);
			
			foreach(MapElement e in elements)
				fieldslist.SetValues(e.Fields, false);
		}
		
		private void apply_Click(object sender, EventArgs e)
		{
			makeundo();

			foreach (MapElement el in elements) fieldslist.Apply(el.Fields);
			
			General.Map.IsChanged = true;
			this.DialogResult = DialogResult.OK;
			this.Close();
		}

		private void cancel_Click(object sender, EventArgs e)
		{
			this.DialogResult = DialogResult.Cancel;
			this.Close();
		}

		private void CustomFieldsForm_HelpRequested(object sender, HelpEventArgs hlpevent)
		{
			General.ShowHelp("w_customfields.html");
			hlpevent.Handled = true;
		}
	}
}
