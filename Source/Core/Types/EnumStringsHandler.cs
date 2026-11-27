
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

using System.Globalization;
using CodeImp.DoomBuilder.Config;

#endregion

namespace CodeImp.DoomBuilder.Types
{
	[TypeHandler(UniversalType.EnumStrings, "Setting", false)]
	internal class EnumStringsHandler : TypeHandler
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

		#region ================== Constructor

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

			if(fieldinfo != null) list = fieldinfo.Enum; else list = new EnumList();
		}

		#endregion

		#region ================== Methods

		public override void SetValue(object value)
		{
			this.value = null;

			if(value == null)
			{
				this.value = new EnumItem("", "");
			}
			else
			{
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
				}
			}
		}

		public override void ApplyDefaultValue() 
		{
			value = defaultvalue;
		}

		public override object GetValue()
		{
			if(this.value != null) return this.value.Value; else return "";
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
			if(this.value != null) return this.value.Title; else return "NULL";
		}

		public override EnumList GetEnumList()
		{
			return list;
		}

		public override TypeHandlerAttribute GetDisplayType()
		{
			return General.Types.GetAttribute((int)UniversalType.String);
		}

		public override object GetDefaultValue()
		{
			return defaultvalue;
		}

		#endregion
	}
}
