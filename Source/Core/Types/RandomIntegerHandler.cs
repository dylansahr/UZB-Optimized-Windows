#region ================== Namespaces

using System;
using System.Globalization;
using CodeImp.DoomBuilder.Config;

#endregion

namespace CodeImp.DoomBuilder.Types
{
	[TypeHandler(UniversalType.RandomInteger, "Integer (Random)", false)]
	internal class RandomIntegerHandler : TypeHandler
	{
		#region ================== Variables

		private int value;
		private int defaultvalue; 
		private bool randomvalue; 
		private int min;
		private int max;

		#endregion

		#region ================== Properties

		#endregion

		#region ================== Methods

		public override void SetupArgument(TypeHandlerAttribute attr, ArgumentInfo arginfo) 
		{
			defaultvalue = (int)arginfo.DefaultValue;
			base.SetupArgument(attr, arginfo);

			index = (int)UniversalType.Integer;
		}

		public override void SetupField(TypeHandlerAttribute attr, UniversalFieldInfo fieldinfo) 
		{
			defaultvalue = (fieldinfo != null ? (int)fieldinfo.Default : 0);
			base.SetupField(attr, fieldinfo);

			index = (int)UniversalType.Integer;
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
			else
			{
				int result;
				if(int.TryParse(value.ToString(), NumberStyles.Integer, CultureInfo.CurrentCulture, out result)) 
				{
					this.value = result;
				} 
				else 
				{
					string[] parts = value.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
					if(parts.Length == 2) 
					{
						if(int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.CurrentCulture, out min) &&
						   int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.CurrentCulture, out max)) 
						{
							randomvalue = (min != max);
							if(min == max) this.value = min;
							else if(min > max) General.Swap(ref min, ref max);
						}
					}

					this.value = 0;
				}
			}

			if(forargument)
				this.value = General.Clamp(this.value, General.Map.FormatInterface.MinArgument, General.Map.FormatInterface.MaxArgument);
		}

		public override void ApplyDefaultValue() 
		{
			value = defaultvalue;
		}

		public override object GetValue() 
		{
			if(randomvalue)	return General.Random(min, max);
			return this.value;
		}

		public override int GetIntValue() 
		{
			if(randomvalue)	return General.Random(min, max);
			return this.value;
		}

		public override string GetStringValue() 
		{
			if(randomvalue)	return General.Random(min, max).ToString(CultureInfo.InvariantCulture);
			return this.value.ToString(CultureInfo.InvariantCulture);
		}

		public override object GetDefaultValue()
		{
			return defaultvalue;
		}

		#endregion
	}
}
