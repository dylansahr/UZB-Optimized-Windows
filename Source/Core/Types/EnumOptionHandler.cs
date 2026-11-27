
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
using CodeImp.DoomBuilder.Config;

#endregion

namespace CodeImp.DoomBuilder.Types
{
	[TypeHandler(UniversalType.EnumOption, "Setting", false)]
	internal class EnumOptionHandler : TypeHandler
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		private EnumList list;
		private EnumItem value;
		private EnumItem defaultvalue;
		
		#endregion

		#region ================== Properties

		public override bool IsBrowseable { get { return true; } }
		public override bool IsEnumerable { get { return true; } }
		
		#endregion

		#region ================== Setup

		public override void SetupArgument(TypeHandlerAttribute attr, ArgumentInfo arginfo)
		{
			defaultvalue = new EnumItem(arginfo.DefaultValue.ToString(), arginfo.DefaultValue.ToString());
			base.SetupArgument(attr, arginfo);

			list = arginfo.Enum;
		}

		public override void SetupField(TypeHandlerAttribute attr, UniversalFieldInfo fieldinfo)
		{
			defaultvalue = (fieldinfo != null ? new EnumItem(fieldinfo.Default.ToString(), fieldinfo.Default.ToString()) : new EnumItem("0", "0"));
			base.SetupField(attr, fieldinfo);

			list = (fieldinfo != null ? fieldinfo.Enum : new EnumList());
		}

		#endregion
		
		#region ================== Methods
		
		public override void SetValue(object value)
		{
			this.value = null;

			if(value == null)
			{
				this.value = new EnumItem("0", "NULL");
			}
			else
			{
				if((value is int) || (value is float) || (value is bool))
				{
					int intvalue = Convert.ToInt32(value);

					foreach(EnumItem item in list)
					{
						if(item.GetIntValue() == intvalue)
						{
							this.value = item;
						}
					}
				}

				if(this.value == null)
				{
					foreach(EnumItem item in list)
					{
						if(item.Value == value.ToString())
						{
							this.value = item;
						}
					}
				}

				if(this.value == null)
				{
					foreach(EnumItem item in list)
					{
						if(item.Title.ToLowerInvariant() == value.ToString().ToLowerInvariant())
						{
							this.value = item;
						}
					}
				}

				if(this.value == null)
				{
					this.value = new EnumItem(value.ToString(), value.ToString());
					this.value = new EnumItem(this.value.GetIntValue().ToString(CultureInfo.InvariantCulture), value.ToString());
				}
			}
		}

		public override void ApplyDefaultValue() 
		{
			value = defaultvalue;
		}

		public override object GetValue()
		{
			return GetIntValue();
		}
		
		public override int GetIntValue()
		{
			if(this.value != null)
			{
				int result;
				if(int.TryParse(this.value.Value, NumberStyles.Integer,
								CultureInfo.InvariantCulture, out result))
				{
					return result;
				}
				else
				{
					return 0;
				}
			}
			else
			{
				return 0;
			}
		}
		
		public override string GetStringValue() 
		{
			return (this.value != null ? this.value.Title : "NULL");
		}

		public override EnumList GetEnumList()
		{
			return list;
		}

		public override TypeHandlerAttribute GetDisplayType()
		{
			return General.Types.GetAttribute((int)UniversalType.Integer);
		}

		public override object GetDefaultValue()
		{
			return defaultvalue;
		}
		
		#endregion
	}
}
