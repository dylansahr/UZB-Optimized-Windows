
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
using System.Globalization;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Map;

#endregion

namespace CodeImp.DoomBuilder.Types
{
	[TypeHandler(UniversalType.SectorTag, "Sector Tag", false)]
	internal class SectorTagHandler : IntegerHandler
	{
		#region ================== Variables

		private EnumList list;
		protected EnumItem value;
		private EnumItem defaultvalue;
		private static MapSet cachedtagmap;
		private static long cachedtagversion = -1;
		private static EnumList cachedtags;

		#endregion

		#region ================== Properties

		public override bool IsEnumerable { get { return true; } }

		#endregion

		#region ================== Setup

		public override void SetupArgument(TypeHandlerAttribute attr, ArgumentInfo arginfo) 
		{
			defaultvalue = new EnumItem("0", "0");
			base.SetupArgument(attr, arginfo);

			list = CreateEnumList();

			list.Insert(0, defaultvalue);
		}

		public override void SetupField(TypeHandlerAttribute attr, UniversalFieldInfo fieldinfo) 
		{
			defaultvalue = (fieldinfo != null ? new EnumItem(fieldinfo.Default.ToString(), fieldinfo.Default.ToString()) : new EnumItem("0", "0"));
			base.SetupField(attr, fieldinfo);

			list = CreateEnumList();
		}

		protected virtual EnumList CreateEnumList() 
		{
			MapSet currentmap = (General.Map != null ? General.Map.Map : null);
			long currentversion = (General.Map != null ? General.Map.ChangeVersion : -1);
			if(currentmap != null && cachedtags != null && ReferenceEquals(cachedtagmap, currentmap)
				&& cachedtagversion == currentversion)
			{
				EnumList result = new EnumList(cachedtags.Count);
				result.AddRange(cachedtags);
				return result;
			}

			List<int> tags = new List<int>();
			HashSet<int> tagshash = new HashSet<int>();
			EnumList taglist = new EnumList();

			if(currentmap != null)
			{
				foreach(Sector s in currentmap.Sectors)
				{
					foreach(int tag in s.Tags)
					{
						if(tag != 0 && tagshash.Add(tag)) tags.Add(tag);
					}
				}

				tags.Sort((a, b) => -1 * a.CompareTo(b));

				foreach(int tag in tags)
				{
					if(General.Map.Options.TagLabels.ContainsKey(tag))
						taglist.Add(new EnumItem(tag.ToString(), tag + ": " + General.Map.Options.TagLabels[tag]));
					else
						taglist.Add(new EnumItem(tag.ToString(), tag.ToString()));
				}

				cachedtagmap = currentmap;
				cachedtagversion = currentversion;
				cachedtags = new EnumList(taglist.Count);
				cachedtags.AddRange(taglist);
			}

			return taglist;
		}

		#endregion

		#region ================== Methods

		public override void SetValue(object value) 
		{
			this.value = null;

			if(value == null) 
			{
				this.value = new EnumItem("0", "0");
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
				return (int.TryParse(this.value.Value, NumberStyles.Integer, 
					CultureInfo.InvariantCulture, out result) ? result : 0);
			} 
			return 0;
		}

		public override string GetStringValue() 
		{
			return (this.value != null ? this.value.Title : "0: No Tag");
		}

		public override object GetDefaultValue()
		{
			return defaultvalue;
		}

		public override EnumList GetEnumList() 
		{
			return list;
		}

		public override TypeHandlerAttribute GetDisplayType() 
		{
			return General.Types.GetAttribute((int)UniversalType.Integer);
		}

		#endregion
	}
}
