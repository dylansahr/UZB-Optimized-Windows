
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
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Types;

#endregion

namespace CodeImp.DoomBuilder.Controls
{
	/// <summary>
	/// Control to view and/or change custom UDMF fields.
	/// </summary>
	public partial class FieldsEditorControl : UserControl
	{
		#region ================== Constants

		private const string ADD_FIELD_TEXT = "   (click to add custom field)";
		private const string FIELD_PREFIX_SUGGESTION = "user_";

		#endregion
		
		#region ================== Variables

		public delegate void SingleFieldNameEvent(string fieldname);
		public delegate void FieldValuePreviewEvent(string fieldname, string value);
		public delegate void DualFieldNameEvent(string oldname, string newname);

		public event SingleFieldNameEvent OnFieldInserted;
		public event DualFieldNameEvent OnFieldNameChanged;
		public event SingleFieldNameEvent OnFieldValueChanged;
		public event SingleFieldNameEvent OnFieldTypeChanged;
		public event SingleFieldNameEvent OnFieldDeleted;
		public event SingleFieldNameEvent OnFieldUndefined;
		public event FieldValuePreviewEvent OnFieldValuePreviewChanged;

		private string elementname;
		private string lasteditfieldname;
		private bool autoinsertuserprefix;
		private Dictionary<string, UniversalType> uifields;
		private bool showfixedfields = true;
		private TextBox activevalueeditor;
		
		#endregion

		#region ================== Properties

		public bool AllowInsert { get { return fieldslist.AllowUserToAddRows; } set { fieldslist.AllowUserToAddRows = value; SetupNewRowStyle(); } }
		public bool AutoInsertUserPrefix { get { return autoinsertuserprefix; } set { autoinsertuserprefix = value; } }
		public int PropertyColumnWidth { get { return fieldname.Width; } set { fieldname.Width = value; UpdateValueColumn(); UpdateBrowseButton(); } }
		public int TypeColumnWidth { get { return fieldtype.Width; } set { fieldtype.Width = value; UpdateValueColumn(); UpdateBrowseButton(); } }
		public bool PropertyColumnVisible { get { return fieldname.Visible; } set { fieldname.Visible = value; UpdateValueColumn(); UpdateBrowseButton(); } }
		public bool TypeColumnVisible { get { return fieldtype.Visible; } set { fieldtype.Visible = value; UpdateValueColumn(); UpdateBrowseButton(); } }
		public bool ValueColumnVisible { get { return fieldvalue.Visible; } set { fieldvalue.Visible = value; UpdateValueColumn(); UpdateBrowseButton(); } }
		public bool ShowFixedFields {get { return showfixedfields; } set { showfixedfields = value; UpdateFixedFieldsVisibility(); } }

		#endregion

		#region ================== Constructor

		public FieldsEditorControl()
		{
			InitializeComponent();
			CodeImp.DoomBuilder.General.ApplyDataGridViewFix(fieldslist);
			fieldslist.EditingControlShowing += fieldslist_EditingControlShowing;
			autoinsertuserprefix = true;
			enumscombo.Location = new Point(-1000, 1);
		}

		private void fieldslist_EditingControlShowing(object sender, DataGridViewEditingControlShowingEventArgs e)
		{
			if(activevalueeditor != null)
				activevalueeditor.TextChanged -= valueeditor_TextChanged;

			activevalueeditor = e.Control as TextBox;
			if(activevalueeditor != null)
				activevalueeditor.TextChanged += valueeditor_TextChanged;
		}

		private void valueeditor_TextChanged(object sender, EventArgs e)
		{
			if(OnFieldValuePreviewChanged == null || fieldslist.CurrentCell == null || fieldslist.CurrentCell.ColumnIndex != 2)
				return;

			FieldsEditorRow row = fieldslist.CurrentCell.OwningRow as FieldsEditorRow;
			if(row != null)
				OnFieldValuePreviewChanged(row.Name, activevalueeditor.Text);
		}

		#endregion

		#region ================== Setup / Apply

		public void Setup(string elementname)
		{
			this.elementname = elementname;

			uifields = General.Map.FormatInterface.UIFields[General.Map.FormatInterface.GetElementType(elementname)];
			
			fieldtype.Items.Clear();
			fieldtype.Items.AddRange(General.Types.GetCustomUseAttributes());
		}
		
		private void Sort()
		{
			int sortcolumn = General.Settings.ReadSetting("customfieldssortcolumn", 0);
			int sortorder = General.Settings.ReadSetting("customfieldssortorder", (int)ListSortDirection.Ascending);

			switch(sortorder)
			{
				case (int)SortOrder.Ascending:
					fieldslist.Sort(fieldslist.Columns[sortcolumn], ListSortDirection.Ascending);
					break;
				case (int)SortOrder.Descending:
					fieldslist.Sort(fieldslist.Columns[sortcolumn], ListSortDirection.Descending);
					break;
			}
		}
		
		public void ListFixedFields(List<UniversalFieldInfo> list)
		{
			foreach(UniversalFieldInfo uf in list) 
			{
				if(!uf.Managed)
					fieldslist.Rows.Add(new FieldsEditorRow(fieldslist, uf));
			}

			Sort();

			SetupNewRowStyle();
		}
		
		public void ListNoFixedFields()
		{
			SetupNewRowStyle();
		}
		
		public void ClearFields()
		{
			fieldslist.Rows.Clear();
			
			SetupNewRowStyle();
		}
		
		public void SetValues(UniFields fromfields, bool first)
		{
			foreach(KeyValuePair<string, UniValue> f in fromfields)
			{
				if(uifields.ContainsKey(f.Key)) continue;
				
				bool foundrow = false;
				bool skiprow = false;
				foreach(DataGridViewRow row in fieldslist.Rows)
				{
					if(row is FieldsEditorRow)
					{
						FieldsEditorRow frow = row as FieldsEditorRow;
						
						if(frow.Name == f.Key)
						{
							if(frow.RowType == FieldsEditorRowType.USERVAR)
							{
								skiprow = true;
								break;
							}
							
							if(first)
							{
								if(frow.RowType == FieldsEditorRowType.DYNAMIC) frow.ChangeType(f.Value.Type);

								frow.Define(f.Value.Value);
							}
							else
							{
								if(!frow.TypeHandler.GetValue().Equals(f.Value.Value))
								{
									frow.Define(f.Value.Value);
									frow.Clear();
								}
							}
							
							foundrow = true;
							break;
						}
					}
				}

				if(skiprow) continue;
				
				if(!foundrow)
				{
					FieldsEditorRow frow = new FieldsEditorRow(fieldslist, f.Key, f.Value.Type, f.Value.Value, false);
					fieldslist.Rows.Insert(fieldslist.Rows.Count - 1, frow);
					
					if(!first) frow.Clear();
				}
			}
			
			foreach(DataGridViewRow row in fieldslist.Rows)
			{
				if(row is FieldsEditorRow)
				{
					FieldsEditorRow frow = row as FieldsEditorRow;

					if(frow.IsDefined)
					{
						if(!fromfields.ContainsKey(frow.Name))
						{
							frow.Clear();
						}
					}
				}
			}
			
			Sort();
		}

		public void SetUserVars(Dictionary<string, UniversalType> vars, Dictionary<string, object> defaults, UniFields fromfields, bool first)
		{
			foreach(KeyValuePair<string, UniversalType> group in vars)
			{
                bool foundrow = false;
				TypeHandler vartype = General.Types.GetFieldHandler((int)group.Value, 0);

                object defaultvalue;
                if (defaults.ContainsKey(group.Key))
                    defaultvalue = defaults[group.Key];
                else defaultvalue = vartype.GetDefaultValue();

                object value = fromfields.ContainsKey(group.Key) ? fromfields[group.Key].Value : defaultvalue;
				
				foreach(DataGridViewRow row in fieldslist.Rows)
				{
					if(row is FieldsEditorRow)
					{
						FieldsEditorRow frow = row as FieldsEditorRow;
						
						if(frow.RowType == FieldsEditorRowType.USERVAR && frow.Name == group.Key)
						{
							if(first)
							{
								frow.Define(value);
							}
							else if(!frow.TypeHandler.GetValue().Equals(value))
							{
								frow.Define(value);
								frow.Clear();
							}
							
							foundrow = true;
							break;
						}
					}
				}
				
				if(!foundrow)
				{
					FieldsEditorRow frow = new FieldsEditorRow(fieldslist, group.Key, (int)group.Value, defaultvalue, true);
					if(!value.Equals(defaultvalue)) frow.Define(value);
					fieldslist.Rows.Insert(fieldslist.Rows.Count - 1, frow);
				}
			}
			
			foreach(DataGridViewRow row in fieldslist.Rows)
			{
				if(row is FieldsEditorRow)
				{
					FieldsEditorRow frow = row as FieldsEditorRow;
					
					if(frow.RowType == FieldsEditorRowType.USERVAR || vars.ContainsKey(frow.Name)) continue;

					if(frow.IsDefined)
					{
						if(!fromfields.ContainsKey(frow.Name))
						{
							frow.Undefine();
						}
					}
				}
			}

			Sort();
		}
		
		public void Apply(UniFields tofields)
		{
			tofields.BeforeFieldsChange();
			
			UniFields tempfields = new UniFields(tofields);
			foreach(KeyValuePair<string, UniValue> f in tempfields) 
			{
				if(uifields.ContainsKey(f.Key)) continue;
				
				bool foundrow = false;
				bool skiprow = false;
				foreach(DataGridViewRow row in fieldslist.Rows)
				{
					if((row is FieldsEditorRow) && (row.Cells[0].Value.ToString() == f.Key))
					{
						FieldsEditorRow frow = row as FieldsEditorRow;

						if(frow.RowType == FieldsEditorRowType.USERVAR)
						{
							skiprow = true;
							break;
						}

						if(frow.IsDefined)
						{
							foundrow = true;
							break;
						}
					}
				}

				if(skiprow) continue;

				if(!foundrow)
				{
					tofields.Remove(f.Key);
				}
			}
			
			foreach(DataGridViewRow row in fieldslist.Rows)
			{
				if(row is FieldsEditorRow)
				{
					FieldsEditorRow frow = row as FieldsEditorRow;
					
					if(frow.RowType != FieldsEditorRowType.USERVAR && frow.IsDefined && !frow.IsEmpty)
					{
						object oldvalue = null;
						if(tofields.ContainsKey(frow.Name)) oldvalue = tofields[frow.Name].Value;
						tofields[frow.Name] = new UniValue(frow.TypeHandler.Index, frow.GetResult(oldvalue));

						if(frow.RowType == FieldsEditorRowType.DYNAMIC)
						{
							General.Map.Options.SetUniversalFieldType(elementname, frow.Name, frow.TypeHandler.Index);
						}
					}
				}
			}
		}

		public void ApplyUserVars(Dictionary<string, UniversalType> vars, Dictionary<string, object> vardefaults, UniFields tofields)
		{
			foreach(DataGridViewRow row in fieldslist.Rows)
			{
				if(row is FieldsEditorRow)
				{
					FieldsEditorRow frow = row as FieldsEditorRow;
					if(frow.RowType != FieldsEditorRowType.USERVAR || !vars.ContainsKey(frow.Name)) continue;

					object oldvalue = (tofields.ContainsKey(frow.Name) ? tofields[frow.Name].Value : null);
					object newvalue = frow.GetResult(oldvalue);

					if(newvalue == null) continue;

					object typedefault = frow.TypeHandler.GetDefaultValue();
					object userdefault = vardefaults.ContainsKey(frow.Name) ? vardefaults[frow.Name] : typedefault;

					if (newvalue.Equals(typedefault) && typedefault.Equals(userdefault))
					{
						if(tofields.ContainsKey(frow.Name)) tofields.Remove(frow.Name);
					}
					else if(!newvalue.Equals(oldvalue))
					{
						tofields[frow.Name] = new UniValue(frow.TypeHandler.Index, newvalue);
					}
				}
			}
		}

		#endregion

		#region ================== Events

		private void fieldslist_ColumnHeaderMouseClick(object sender, DataGridViewCellMouseEventArgs e)
		{
			if(fieldslist.SortedColumn != null)
			{
				int sortcolumn = fieldslist.SortedColumn.Index;
				int sortorder = (int)fieldslist.SortOrder;
				General.Settings.WriteSetting("customfieldssortcolumn", sortcolumn);
				General.Settings.WriteSetting("customfieldssortorder", sortorder);
			}
			
			ApplyEnums(true);
			fieldslist.EndEdit();
			HideBrowseButton();
		}
		
		private void FieldsEditorControl_Resize(object sender, EventArgs e)
		{
			fieldslist.Size = this.ClientSize;
			UpdateValueColumn();
			UpdateBrowseButton();
		}

		private void FieldsEditorControl_Layout(object sender, LayoutEventArgs e)
		{
			FieldsEditorControl_Resize(sender, EventArgs.Empty);
		}

		private void fieldslist_CellClick(object sender, DataGridViewCellEventArgs e)
		{
			ApplyEnums(true);

			if(fieldslist.SelectedCells.Count > 0)
			{
				if(e.RowIndex == fieldslist.NewRowIndex)
					fieldslist.BeginEdit(false);
				else if(e.ColumnIndex > 0)
					fieldslist.BeginEdit(true);
			}
		}

		private void fieldslist_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
		{
			FieldsEditorRow frow = null;
			
			if(fieldslist.SelectedRows.Count > 0 && e.RowIndex > -1)
			{
				DataGridViewRow row = fieldslist.Rows[e.RowIndex];
				if(row is FieldsEditorRow) frow = row as FieldsEditorRow;
				
				if(e.ColumnIndex == 0)
				{
					if((frow != null) && frow.RowType == FieldsEditorRowType.DYNAMIC)
					{
						lasteditfieldname = frow.Name;
						fieldslist.CurrentCell = fieldslist.SelectedRows[0].Cells[0];
						fieldslist.CurrentCell.ReadOnly = false;

						if((e.RowIndex == fieldslist.NewRowIndex) ||
						   frow.Name.StartsWith(FIELD_PREFIX_SUGGESTION, StringComparison.OrdinalIgnoreCase))
							fieldslist.BeginEdit(false);
						else
							fieldslist.BeginEdit(true);
					}
				}
			}
		}
		
		private void fieldslist_UserDeletingRow(object sender, DataGridViewRowCancelEventArgs e)
		{
			FieldsEditorRow row = e.Row as FieldsEditorRow;
			if(row == null) return;
			
			if(row.RowType == FieldsEditorRowType.FIXED || row.RowType == FieldsEditorRowType.USERVAR)
			{
				row.Undefine();
				e.Cancel = true;

				if(OnFieldUndefined != null) OnFieldUndefined(row.Name);
			}
			else
			{
				if(OnFieldDeleted != null) OnFieldDeleted(row.Name);
			}
		}

		private void fieldslist_CellBeginEdit(object sender, DataGridViewCellCancelEventArgs e)
		{
			if(e.ColumnIndex == 0)
			{
				if(e.RowIndex == fieldslist.NewRowIndex)
				{
					fieldslist.Rows[e.RowIndex].Cells[0].Style.ForeColor = SystemColors.WindowText;
					fieldslist.Rows[e.RowIndex].Cells[0].Value = (autoinsertuserprefix ? FIELD_PREFIX_SUGGESTION : string.Empty);
				}
			}
			else if(e.ColumnIndex == 2)
			{
				DataGridViewRow row = fieldslist.Rows[e.RowIndex];
				if(row is FieldsEditorRow)
				{
					FieldsEditorRow frow = row as FieldsEditorRow;

					if(frow.TypeHandler.IsEnumerable)
					{
						enumscombo.SelectedItem = null;
						enumscombo.Text = "";
						enumscombo.Items.Clear();
						enumscombo.Items.AddRange(frow.TypeHandler.GetEnumList().ToArray());
						enumscombo.Tag = frow;
						
						if(frow.TypeHandler.IsLimitedToEnums)
							enumscombo.DropDownStyle = ComboBoxStyle.DropDownList;
						else
							enumscombo.DropDownStyle = ComboBoxStyle.DropDown;
						
						Rectangle cellrect = fieldslist.GetCellDisplayRectangle(2, row.Index, false);
						enumscombo.Location = new Point(cellrect.Left, cellrect.Top);
						enumscombo.Width = cellrect.Width;
						int internalheight = cellrect.Height - (enumscombo.Height - enumscombo.ClientRectangle.Height) - 6;
						General.SetComboBoxItemHeight(enumscombo, internalheight);
						
						foreach(EnumItem i in enumscombo.Items)
						{
							if(string.Compare(i.Title, frow.TypeHandler.GetStringValue(), StringComparison.OrdinalIgnoreCase) == 0)
							{
								enumscombo.SelectedItem = i;
								break;
							}
						}

						enumscombo.Text = frow.TypeHandler.GetStringValue();
						
						enumscombo.Show();
					}
				}
			}
		}

		private void fieldslist_CellEndEdit(object sender, DataGridViewCellEventArgs e)
		{
			FieldsEditorRow frow = null;

			DataGridViewRow row = fieldslist.Rows[e.RowIndex];
			if(row is FieldsEditorRow) frow = row as FieldsEditorRow;
			
			if(e.ColumnIndex == 0)
			{
				if(frow == null)
				{
					if((row.Cells[0].Value != null) && (row.Cells[0].Value.ToString() != FIELD_PREFIX_SUGGESTION))
					{
						string validname = UniValue.ValidateName(row.Cells[0].Value.ToString());
						if(validname.Length > 0) 
						{
							if(uifields.ContainsKey(validname))
							{ 
								MessageBox.Show("Please set this field's value via user interface.");
							} 
							else 
							{
								foreach(DataGridViewRow r in fieldslist.Rows) 
								{
									if((r.Index != row.Index) && (r.Cells.Count > 0) && (r.Cells[0].Value != null) &&
									    (r.Cells[0].Value.ToString().ToLowerInvariant() == validname)) 
									{
										validname = "";
										General.ShowWarningMessage("Fields must have unique names!", MessageBoxButtons.OK);
										break;
									}
								}

								if(validname.Length > 0) 
								{
									int type = General.Map.Options.GetUniversalFieldType(elementname, validname, 0);

									frow = new FieldsEditorRow(fieldslist, validname, type, null, false);
									frow.Visible = false;
									fieldslist.Rows.Insert(e.RowIndex + 1, frow);

									if(OnFieldInserted != null) OnFieldInserted(validname);
								}
							}
						}
					}

					row.ReadOnly = true;
					deleterowstimer.Start();
				}
				else
				{
					if(row.Cells[0].Value != null)
					{
						string validname = UniValue.ValidateName(row.Cells[0].Value.ToString());
						if(validname.Length > 0 && !uifields.ContainsKey(validname))
						{
							foreach(DataGridViewRow r in fieldslist.Rows)
							{
								if((r.Index != row.Index) && (r.Cells.Count > 0) && (r.Cells[0].Value != null) &&
								   (r.Cells[0].Value.ToString().ToLowerInvariant() == validname))
								{
									validname = "";
									row.Cells[0].Value = lasteditfieldname;
									General.ShowWarningMessage("Fields must have unique names!", MessageBoxButtons.OK);
									break;
								}
							}

							if(validname.Length > 0)
							{
								int type = General.Map.Options.GetUniversalFieldType(elementname, validname, -1);

								row.Cells[0].Value = validname;
								if(type != -1) frow.ChangeType(type);

								if(OnFieldNameChanged != null) OnFieldNameChanged(lasteditfieldname, validname);
								if(OnFieldTypeChanged != null) OnFieldTypeChanged(validname);
							}
							else
							{
								row.Cells[0].Value = lasteditfieldname;
							}
						}
						else
						{
							row.Cells[0].Value = lasteditfieldname;
						}
					}
					else
					{
						row.Cells[0].Value = lasteditfieldname;
					}
				}
			}
			if((e.ColumnIndex == 1) && (frow != null))
			{
				if(OnFieldTypeChanged != null) OnFieldTypeChanged(frow.Name);
			}
			if((e.ColumnIndex == 2) && (frow != null))
			{
				ApplyValue(frow, row.Cells[2].Value);
			}
			
			if(frow != null) frow.CellChanged();
			
			UpdateBrowseButton();
		}

		private void deleterowstimer_Tick(object sender, EventArgs e)
		{
			deleterowstimer.Stop();
			
			for(int i = fieldslist.Rows.Count - 1; i >= 0; i--)
			{
				if(fieldslist.Rows[i].ReadOnly)
				{
					try { fieldslist.Rows.RemoveAt(i); } catch { }
				}
				else
				{
					FieldsEditorRow frow = (fieldslist.Rows[i] as FieldsEditorRow);
					if(frow != null && frow.RowType == FieldsEditorRowType.FIXED) frow.Visible = showfixedfields;
					else fieldslist.Rows[i].Visible = true;
				}
			}

			SetupNewRowStyle();
			
			UpdateBrowseButton();
		}

		private void fieldslist_SelectionChanged(object sender, EventArgs e)
		{
			browsebutton.Visible = false;
			ApplyEnums(true);
			
			UpdateBrowseButton();
		}

		private void browsebutton_Click(object sender, EventArgs e)
		{
			if(fieldslist.SelectedRows.Count > 0)
			{
				DataGridViewRow row = fieldslist.SelectedRows[0];
				if(row is FieldsEditorRow)
				{
					FieldsEditorRow frow = (FieldsEditorRow)row;
					frow.Browse(this.ParentForm);
					if(frow.TypeHandler.DynamicImage) browsebutton.Image = frow.TypeHandler.BrowseImage;
					if(OnFieldValueChanged != null) OnFieldValueChanged(frow.Name);
					fieldslist.Focus();
				}
			}
		}

		private void fieldslist_DataError(object sender, DataGridViewDataErrorEventArgs e)
		{
			e.ThrowException = false;
		}

		private void enumscombo_Validating(object sender, CancelEventArgs e)
		{
			ApplyEnums(false);
		}

		private void fieldslist_Scroll(object sender, ScrollEventArgs e)
		{
			ApplyEnums(true);
			fieldslist.EndEdit();
			HideBrowseButton();
		}

		private void fieldslist_MouseUp(object sender, MouseEventArgs e)
		{
			if(enumscombo.Visible)
			{
				enumscombo.Focus();
				enumscombo.SelectAll();
			}
		}
		
		#endregion
		
		#region ================== Private Methods

		private void ApplyValue(FieldsEditorRow frow, object value)
		{
			if((value != null) && (frow.RowType == FieldsEditorRowType.DYNAMIC || frow.RowType == FieldsEditorRowType.USERVAR 
				|| !frow.Info.Default.Equals(value)))
			{
				frow.Define(value);
			}
			else if(frow.RowType == FieldsEditorRowType.FIXED)
			{
				frow.Undefine();
			}
			
			if(OnFieldValueChanged != null) OnFieldValueChanged(frow.Name);
		}
		
		private void ApplyEnums(bool hide)
		{
			if(enumscombo.Visible && (enumscombo.Tag is FieldsEditorRow))
			{
				FieldsEditorRow frow = (FieldsEditorRow)enumscombo.Tag;

				ApplyValue(frow, enumscombo.Text);
				
				frow.CellChanged();
			}
			
			if(hide)
			{
				enumscombo.Tag = null;
				enumscombo.Visible = false;
				enumscombo.Items.Clear();
			}
		}
		
		private void SetupNewRowStyle()
		{
			if(fieldslist.AllowUserToAddRows)
			{
				fieldslist.Rows[fieldslist.NewRowIndex].Cells[0].Value = ADD_FIELD_TEXT;
				fieldslist.Rows[fieldslist.NewRowIndex].Cells[0].Style.ForeColor = SystemColors.GrayText;
				fieldslist.Rows[fieldslist.NewRowIndex].Cells[0].ReadOnly = false;

				fieldslist.Rows[fieldslist.NewRowIndex].Cells[1].ReadOnly = true;
				fieldslist.Rows[fieldslist.NewRowIndex].Cells[2].ReadOnly = true;
			}
		}

		private void HideBrowseButton()
		{
			browsebutton.Visible = false;
		}

		private void UpdateValueColumn()
		{
			int fieldnamewidth = fieldname.Visible ? fieldname.Width : 0;
			int fieldtypewidth = fieldtype.Visible ? fieldtype.Width : 0;
			fieldvalue.Width = fieldslist.ClientRectangle.Width - fieldnamewidth - fieldtypewidth - SystemInformation.VerticalScrollBarWidth - 10;
		}

		private void UpdateBrowseButton()
		{
			FieldsEditorRow frow = null;

			if(fieldslist.SelectedRows.Count > 0)
			{
				DataGridViewRow row = fieldslist.SelectedRows[0];
				if(row is FieldsEditorRow) frow = row as FieldsEditorRow;

				if((row.Index < fieldslist.NewRowIndex) && (frow != null))
				{
					if(frow.TypeHandler.IsBrowseable && !frow.TypeHandler.IsEnumerable)
					{
						Rectangle cellrect = fieldslist.GetCellDisplayRectangle(2, row.Index, false);

						enumscombo.Visible = false;
						browsebutton.Image = frow.TypeHandler.BrowseImage;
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

		private void UpdateFixedFieldsVisibility()
		{
			foreach(var row in fieldslist.Rows)
			{
				FieldsEditorRow frow = (row as FieldsEditorRow);
				if(frow != null && frow.RowType == FieldsEditorRowType.FIXED) frow.Visible = showfixedfields;
			}
		}

		/// <summary>
		/// Removes an field by its name.
		/// </summary>
		/// <param name="name">Name of the field to remove</param>
		public void RemoveField(string name)
		{
			int index = -1;

			foreach(DataGridViewRow dgvr in fieldslist.Rows)
			{
				if(dgvr.Cells[0].Value.ToString().ToLowerInvariant() == name.ToLowerInvariant())
				{
					index = dgvr.Index;
					break;
				}
			}

			if (index >= 0)
				fieldslist.Rows.RemoveAt(index);
		}

		/// <summary>
		/// Removes all user vars that have their default values.
		/// </summary>
		public void RemoveUserVarsWithDefaultValue()
		{
			List<int> removeindices = new List<int>();

			foreach (DataGridViewRow dgvr in fieldslist.Rows)
			{
				if(dgvr is FieldsEditorRow frow)
				{
					if (frow.RowType == FieldsEditorRowType.USERVAR && frow.Info != null && frow.TypeHandler.GetValue().Equals(frow.Info.Default))
						removeindices.Add(dgvr.Index);
				}
			}

			for (int i = removeindices.Count - 1; i >= 0; i--)
				fieldslist.Rows.RemoveAt(removeindices[i]);
		}
		
		#endregion
	}
}
