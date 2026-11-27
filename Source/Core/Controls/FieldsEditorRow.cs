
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
using System.Drawing;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Types;

#endregion

namespace CodeImp.DoomBuilder.Controls
{
	internal enum FieldsEditorRowType
	{
		FIXED,

		DYNAMIC,

		USERVAR,
	}
	
	internal class FieldsEditorRow : DataGridViewRow
	{
		#region ================== Constants

		#endregion

		#region ================== Variables
		
		private readonly FieldsEditorRowType rowtype;

		private readonly UniversalFieldInfo fieldinfo;

		private bool isdefined;

		private TypeHandler fieldtype;
		
		#endregion

		#region ================== Properties

		public FieldsEditorRowType RowType { get { return rowtype; } }
		public bool IsDefined { get { return isdefined; } }
		public bool IsEmpty { get { return (this.Cells[2].Value == null) || (this.Cells[2].Value.ToString().Length == 0); } }
		public string Name { get { return this.Cells[0].Value.ToString(); } }
		public TypeHandler TypeHandler { get { return fieldtype; } }
		public UniversalFieldInfo Info { get { return fieldinfo; } }

		#endregion

		#region ================== Constructor

		public FieldsEditorRow(DataGridView view, UniversalFieldInfo fixedfield)
		{
			this.DefaultCellStyle.ForeColor = SystemColors.GrayText;
			isdefined = false;
			
			this.fieldinfo = fixedfield;
			this.rowtype = FieldsEditorRowType.FIXED;
			
			this.fieldtype = General.Types.GetFieldHandler(fixedfield);
			
			base.CreateCells(view);
			
			this.Cells[0].Value = fixedfield.Name;
			this.Cells[0].ReadOnly = true;

			this.Cells[1].Value = fieldtype.GetDisplayType();
			this.Cells[1].ReadOnly = true;

			this.Cells[2].Value = fieldtype.GetStringValue();
			
			GC.SuppressFinalize(this);
		}

		public FieldsEditorRow(DataGridView view, string name, int type, object value, bool isuservar)
		{
			this.rowtype = (isuservar ? FieldsEditorRowType.USERVAR : FieldsEditorRowType.DYNAMIC);

			this.fieldtype = General.Types.GetFieldHandler(type, value);

			base.CreateCells(view);

			if(isuservar)
			{
				this.DefaultCellStyle.ForeColor = SystemColors.GrayText;
				isdefined = false;

				fieldinfo = new UniversalFieldInfo(name, type, value);

				this.Cells[0].Value = name;
				this.Cells[0].ReadOnly = true;

				this.Cells[1].Value = fieldtype.GetDisplayType();
				this.Cells[1].ReadOnly = true;

				this.Cells[2].Value = fieldtype.GetStringValue();
			}
			else
			{
				this.DefaultCellStyle.ForeColor = SystemColors.WindowText;
				isdefined = true;

				this.Cells[0].Value = name;
				this.Cells[0].ReadOnly = true;

				this.Cells[1].Value = fieldtype.GetDisplayType();
				this.Cells[1].ReadOnly = false;

				this.Cells[2].Value = fieldtype.GetStringValue();
			}

			GC.SuppressFinalize(this);
		}

		#endregion

		#region ================== Methods
		
		public void Browse(IWin32Window parent)
		{
			if(fieldtype != null)
			{
				fieldtype.Browse(parent);

				if(rowtype == FieldsEditorRowType.FIXED)
				{
					if(fieldtype.GetValue().Equals(fieldinfo.Default))
					{
						Undefine();
					}
					else
					{
						Define(fieldtype.GetValue());
					}
				}
				else
				{
					Define(fieldtype.GetValue());
				}
			}
		}
		
		public void CellChanged()
		{
			if(this.Cells[1].Value is string)
			{
				TypeHandlerAttribute attrib = General.Types.GetNamedAttribute(this.Cells[1].Value.ToString());

				if(attrib.Index != fieldtype.Index)
				{
					this.ChangeType(attrib.Index);
				}
			}
			
			if((this.Cells[2].Value != null) && (this.Cells[2].Value.ToString().Length > 0))
			{
				fieldtype.SetValue(this.Cells[2].Value);
				this.Cells[2].Value = fieldtype.GetStringValue();

				if(rowtype == FieldsEditorRowType.FIXED)
				{
					if(fieldtype.GetValue().Equals(fieldinfo.Default))
					{
						Undefine();
					}
				}
			}
		}
		
		public void Undefine()
		{
			if(rowtype != FieldsEditorRowType.FIXED && rowtype != FieldsEditorRowType.USERVAR) throw new InvalidOperationException();
			
			if(rowtype == FieldsEditorRowType.USERVAR)
				fieldtype.ApplyDefaultValue();
			else
				fieldtype.SetValue(fieldinfo.Default);

			this.Cells[2].Value = fieldtype.GetStringValue();
			this.DefaultCellStyle.ForeColor = SystemColors.GrayText;
			isdefined = false;
		}

		public void Define(object value)
		{
			fieldtype.SetValue(value);
			this.Cells[2].Value = fieldtype.GetStringValue();

			if (value.ToString() == fieldtype.GetDefaultValue().ToString()) return;

			this.DefaultCellStyle.ForeColor = (rowtype == FieldsEditorRowType.USERVAR ? SystemColors.HotTrack : SystemColors.WindowText);
			isdefined = true;
		}

		public void ChangeType(int typeindex)
		{
			if(rowtype == FieldsEditorRowType.FIXED) throw new InvalidOperationException();
			
			if(typeindex != fieldtype.Index)
			{
				fieldtype = General.Types.GetFieldHandler(typeindex, this.Cells[2].Value);
				this.Cells[1].Value = fieldtype.GetDisplayType();
			}
		}
		
		public void Clear()
		{
			this.Cells[2].Value = "";
		}
		
		public object GetResult(object value)
		{
			if((this.Cells[2].Value != null) && (this.Cells[2].Value.ToString().Length > 0))
			{
				fieldtype.SetValue(this.Cells[2].Value);
				return fieldtype.GetValue();
			}
			else
			{
				return value;
			}
		}
		
		#endregion
	}
}
