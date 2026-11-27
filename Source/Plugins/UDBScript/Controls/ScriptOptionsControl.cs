using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Dynamic;
using System.Drawing;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Config;

namespace CodeImp.DoomBuilder.UDBScript
{
	public partial class ScriptOptionsControl : UserControl
	{
		public DataGridView ParametersView { get { return parametersview; } }

		public ScriptOptionsControl()
		{
			InitializeComponent();

			enumscombo.Visible = false;
			browsebutton.Visible = false;
		}

		



		public ExpandoObject GetScriptOptions()
		{
			ExpandoObject eo = new ExpandoObject();
			var options = eo as IDictionary<string, object>;

			foreach (DataGridViewRow row in parametersview.Rows)
			{
				if (row.Tag is ScriptOption)
				{
					ScriptOption so = (ScriptOption)row.Tag;
					options[so.name] = so.typehandler.GetValue();
				}
			}

			return eo;
		}

		private void parametersview_CellBeginEdit(object sender, DataGridViewCellCancelEventArgs e)
		{
			ScriptOption so = (ScriptOption)parametersview.Rows[e.RowIndex].Tag;

			if (so.typehandler.IsEnumerable)
			{
				so.ReloadTypeHandler();

				enumscombo.SelectedItem = null;
				enumscombo.Text = "";
				enumscombo.Items.Clear();
				enumscombo.Items.AddRange(so.typehandler.GetEnumList().ToArray());
				enumscombo.Tag = parametersview.Rows[e.RowIndex];

					enumscombo.DropDownStyle = ComboBoxStyle.DropDownList;

				Rectangle cellrect = parametersview.GetCellDisplayRectangle(1, e.RowIndex, false);
				enumscombo.Location = new Point(cellrect.Left, cellrect.Top);
				enumscombo.Width = cellrect.Width;
				int internalheight = cellrect.Height - (enumscombo.Height - enumscombo.ClientRectangle.Height) - 6;

				foreach (EnumItem i in enumscombo.Items)
				{
					if (string.Compare(i.Title, so.typehandler.GetStringValue(), StringComparison.OrdinalIgnoreCase) == 0)
					{
						enumscombo.SelectedItem = i;
						break;
					}
				}

				if (enumscombo.SelectedItem == null)
				{
					foreach (EnumItem i in enumscombo.Items)
					{
						if (string.Compare(i.Value, so.typehandler.GetStringValue(), StringComparison.OrdinalIgnoreCase) == 0)
						{
							enumscombo.SelectedItem = i;
							break;
						}
					}
				}

				enumscombo.Text = so.typehandler.GetStringValue();

				enumscombo.Show();
			}
		}

		private void parametersview_CellClick(object sender, DataGridViewCellEventArgs e)
		{
			ApplyEnums(true);

			if (e.ColumnIndex == 1)
				parametersview.BeginEdit(true);
		}

		public void EndEdit()
		{
			ApplyEnums(true);

			parametersview.EndEdit();

			parametersview.Focus();
		}

		public void EndAddingOptions()
		{
			UpdateBrowseButton();
		}

		private void HideBrowseButton()
		{
			browsebutton.Visible = false;
		}

		private void UpdateBrowseButton()
		{
			if (parametersview.SelectedRows.Count > 0)
			{
				DataGridViewRow row = parametersview.SelectedRows[0];

				if (row != null && row.Tag != null)
				{
					ScriptOption so = (ScriptOption)row.Tag;

					if (so.typehandler.IsBrowseable && !so.typehandler.IsEnumerable)
					{
						Rectangle cellrect = parametersview.GetCellDisplayRectangle(1, row.Index, false);

						enumscombo.Visible = false;
						browsebutton.Image = so.typehandler.BrowseImage;
						browsebutton.Location = new Point(cellrect.Right - browsebutton.Width, cellrect.Top);
						browsebutton.Height = cellrect.Height;
						browsebutton.Visible = true;
					}
					else
					{
						HideBrowseButton();
					}
				}
				else
				{
					HideBrowseButton();
				}
			}
			else
			{
				HideBrowseButton();
			}
		}

		private void ApplyEnums(bool hide)
		{
			if (enumscombo.Visible && enumscombo.Tag is DataGridViewRow)
			{
				DataGridViewRow row = (DataGridViewRow)enumscombo.Tag;

				row.Cells["Value"].Value = enumscombo.Text;

				ScriptOption so = (ScriptOption)row.Tag;

				{
					so.typehandler.SetValue(enumscombo.Text);
				}


			}

			if (hide)
			{
				enumscombo.Tag = null;
				enumscombo.Visible = false;
				enumscombo.Items.Clear();
			}
		}

		private void enumscombo_Validating(object sender, CancelEventArgs e)
		{
			ApplyEnums(false);
		}

		private void parametersview_MouseUp(object sender, MouseEventArgs e)
		{
			if (enumscombo.Visible)
			{
				enumscombo.Focus();
				enumscombo.SelectAll();
			}
		}

		private void parametersview_SelectionChanged(object sender, EventArgs e)
		{
			browsebutton.Visible = false;
			ApplyEnums(true);

			UpdateBrowseButton();
		}

		private void browsebutton_Click(object sender, EventArgs e)
		{
			if (parametersview.SelectedRows.Count > 0)
			{
				DataGridViewRow row = parametersview.SelectedRows[0];

				ScriptOption so = (ScriptOption)row.Tag;

				so.typehandler.Browse(this.ParentForm);
				row.Cells["Value"].Value = so.typehandler.GetStringValue();

				if (so.typehandler.DynamicImage) browsebutton.Image = so.typehandler.BrowseImage;
				parametersview.Focus();
			}
		}

		private void parametersview_CellEndEdit(object sender, DataGridViewCellEventArgs e)
		{
			ScriptOption so = (ScriptOption)parametersview.Rows[e.RowIndex].Tag;

			so.typehandler.SetValue(parametersview.Rows[e.RowIndex].Cells["Value"].Value);
			so.value = parametersview.Rows[e.RowIndex].Cells["Value"].Value;
		}

		private void parametersview_Resize(object sender, EventArgs e)
		{
			UpdateBrowseButton();
		}

		




		private void parametersview_CellValueChanged(object sender, DataGridViewCellEventArgs e)
		{
			if (e.RowIndex < 0 || e.ColumnIndex == 0 || parametersview.Rows[e.RowIndex].Tag == null)
				return;

			ScriptOption so = (ScriptOption)parametersview.Rows[e.RowIndex].Tag;

			object newvalue = parametersview.Rows[e.RowIndex].Cells["Value"].Value;

			if (newvalue == null || string.IsNullOrWhiteSpace(newvalue.ToString()))
			{
				newvalue = so.defaultvalue;
				parametersview.CellValueChanged -= parametersview_CellValueChanged;
				parametersview.Rows[e.RowIndex].Cells["Value"].Value = newvalue.ToString();
				parametersview.CellValueChanged += parametersview_CellValueChanged;
			}

			so.typehandler.SetValue(newvalue);

			so.value = newvalue;

			if (so.value.ToString() == so.defaultvalue.ToString())
			{
				parametersview.Rows[e.RowIndex].Cells["Value"].Style.ForeColor = SystemColors.GrayText;
			}
			else
			{
				parametersview.Rows[e.RowIndex].Cells["Value"].Style.ForeColor = SystemColors.WindowText;
			}
		}
	}
}
