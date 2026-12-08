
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
using System.Globalization;
using System.Windows.Forms;
using System.Drawing;
using CodeImp.DoomBuilder.Windows;

#endregion

namespace CodeImp.DoomBuilder.Types
{
	[TypeHandler(UniversalType.Color, "Color", false)]
	internal class ColorHandler : TypeHandler
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		private int value;

		#endregion

		#region ================== Properties

		public override bool IsBrowseable { get { return true; } }

		public override Image BrowseImage { get { return Properties.Resources.ColorPick; } }
		
		#endregion

		#region ================== Constructor

		#endregion

		#region ================== Methods

		public override void Browse(IWin32Window parent)
		{
			using(var dialog = new ColorDialog
			{
				AllowFullOpen = true,
				AnyColor = true,
				FullOpen = true,
				Color = Color.FromArgb((value >> 16) & 0xff, (value >> 8) & 0xff, value & 0xff)
			})
			{
				if(ThemedColorDialog.Show(dialog, parent) == DialogResult.OK)
					value = dialog.Color.ToArgb() & 0x00ffffff;
			}
		}

		public override void SetValue(object value)
		{
			if(value == null)
			{
				this.value = 0;
			}
			else if((value is int) || (value is float) || (value is bool))
			{
				this.value = Convert.ToInt32(value);
			}
			else if(value is string)
			{
				int result;
				if(int.TryParse(value.ToString(), NumberStyles.HexNumber, CultureInfo.CurrentCulture, out result))
				{
					this.value = result;
				}
				else
				{
					this.value = 0;
				}
			}
			else
			{
				this.value = 0;
			}
		}

		public override object GetValue()
		{
			return this.value;
		}

		public override int GetIntValue()
		{
			return this.value;
		}

		public override string GetStringValue()
		{
			return this.value.ToString("X6");
		}

		public override object GetDefaultValue()
		{
			return 0;
		}

		#endregion
	}
}
