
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
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

#endregion

namespace CodeImp.DoomBuilder.Controls
{
	public class NumericTextbox : AutoSelectTextbox
	{
		#region ================== Constants

		private const int ROUNDING_PRECISION = 5;

		#endregion

		#region ================== Variables

		private bool allownegative;
		private bool allowrelative;
		private bool allowdecimal;
		private bool allowexpressions;
		private bool controlpressed;
		private int incrementstep;
		private ToolTip tooltip;

		private static DataTable datatable = new DataTable();
		
		#endregion

		#region ================== Properties

		public bool AllowNegative { get { return allownegative; } set { allownegative = value; } }
		public bool AllowRelative { get { return allowrelative; } set { allowrelative = value; UpdateTextboxStyle(); } }
		public bool AllowDecimal  { get { return allowdecimal; } set { allowdecimal = value; } }
		public bool AllowExpressions { get { return allowexpressions; } set { allowexpressions = value; } }

		#endregion

		#region ================== Constructor / Disposer

		public NumericTextbox()
		{
			this.ImeMode = ImeMode.Off;
			this.incrementstep = 1;

			this.tooltip = new ToolTip { AutomaticDelay = 100, AutoPopDelay = 8000, InitialDelay = 100, ReshowDelay = 100 };
		}

		protected override void Dispose(bool disposing)
		{
			if(disposing)
			{
				tooltip.Dispose();
				tooltip = null;
			}
			base.Dispose(disposing);
		}

		#endregion

		#region ================== Methods

		protected override void OnKeyDown(KeyEventArgs e)
		{
			controlpressed = e.Control;
			base.OnKeyDown(e);
		}

		protected override void OnKeyUp(KeyEventArgs e)
		{
			controlpressed = e.Control;
			base.OnKeyUp(e);
		}
		
		protected override void OnKeyPress(KeyPressEventArgs e)
		{
			incrementstep = 1;
			string allowedchars = "0123456789\b";
			
			if(allownegative) allowedchars += CultureInfo.CurrentCulture.NumberFormat.NegativeSign;
			if(allowrelative) allowedchars += "+-*/";
			if(allowexpressions)
			{
				allowedchars += "()";
				if(!allowrelative) allowedchars += "+-*/";
			}
			if(controlpressed) allowedchars += "\u0018\u0003\u0016";
			if(allowdecimal || allowexpressions || this.Text.StartsWith("*") || this.Text.StartsWith("/"))
				allowedchars += CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator;
			
			if(allowedchars.IndexOf(e.KeyChar) == -1)
			{
				e.Handled = true;
			}
			else if(!allowexpressions)
			{
				if(e.KeyChar == '*' || e.KeyChar == '/') 
				{
					if(this.SelectionStart - 1 > -1) e.Handled = true;
				}
				else if((e.KeyChar == '+') || (e.KeyChar == '-'))
				{
					string nonselectedtext;
					
					if(this.SelectionLength > 0)
					{
						nonselectedtext = this.Text.Substring(0, this.SelectionStart) +
							this.Text.Substring(this.SelectionStart + this.SelectionLength);
					}
					else if(this.SelectionLength < 0)
					{
						nonselectedtext = this.Text.Substring(0, this.SelectionStart + this.SelectionLength) +
							this.Text.Substring(this.SelectionStart);
					}
					else
					{
						nonselectedtext = this.Text;
					}
					
					int selectionpos = this.SelectionStart - 1;
					if(this.SelectionLength < 0) selectionpos = (this.SelectionStart + this.SelectionLength) - 1;
					if(selectionpos > -1)
					{
						string textpart = this.Text.Substring(0, selectionpos + 1);
						textpart = textpart.Replace("+", "");
						textpart = textpart.Replace("-", "");
						if(textpart.Length > 0)
						{
							e.Handled = true;
						}
					}

					char otherprefix = (e.KeyChar == '+' ? '-' : '+');
					
					int numprefixes = nonselectedtext.Split(e.KeyChar, otherprefix).Length;
					if(numprefixes > 3)
					{
						e.Handled = true;
					}
					else if(numprefixes > 1)
					{
						if(this.Text.IndexOf(e.KeyChar) == -1) e.Handled = true;

						if(!allowrelative) e.Handled = true;
					}
				}
			}
			
			base.OnKeyPress(e);
		}

		protected override void OnTextChanged(EventArgs e)
		{
			if(allowexpressions)
			{
				if(IsValidResult(StripPrefixes(this.Text)) || this.Text == "++" || this.Text == "--")
					this.ForeColor = (allowrelative ? SystemColors.HotTrack : SystemColors.WindowText);
				else
					this.ForeColor = Color.DarkRed;
			}
			
			base.OnTextChanged(e);
		}

		protected override void OnValidating(CancelEventArgs e)
		{
			if(allowrelative && (this.Text == "++" || this.Text == "--"))
			{
				base.OnValidating(e);
				return;
			}

			if(allowexpressions)
			{
				if(!IsValidResult(StripPrefixes(this.Text)))
				{
					this.Text = "";
				}
			}
			else
			{
				string textpart = this.Text.Replace("+", "").Replace("*", "").Replace("/", "");
				if(!allownegative)
					textpart = textpart.Replace("-", "");

				if(textpart.Length == 0)
				{
					this.Text = "";
				}
			}
			
			base.OnValidating(e);
		}

		private string StripPrefixes(string input)
		{
			if(allowrelative)
			{
				if(input.StartsWith("+++") || input.StartsWith("---")) return input.Substring(3);
				if(input.StartsWith("++") || input.StartsWith("--")) return input.Substring(2);
				if(input.StartsWith("*") || input.StartsWith("/")) return input.Substring(1);
			}

			return input;
		}
		
		public bool CheckIsRelative()
		{
			return ( (this.Text.Length > 3 && (this.Text.StartsWith("+++") || this.Text.StartsWith("---"))) ||
					 (this.Text.Length > 2 && (this.Text.StartsWith("++") || this.Text.StartsWith("--") )) ||
					 (this.Text.Length > 1 && (this.Text.StartsWith("*") || this.Text.StartsWith("/"))) );
		}
		
		public int GetResult(int original)
		{
			return GetResult(original, incrementstep++);
		}

		public int GetResult(int original, int step)
		{
			return (int)Math.Round(GetResultFloat(original, step));
		}

		public double GetResultFloat(double original)
		{
			return GetResultFloat(original, incrementstep++);
		}

		public double GetResultFloat(double original, int step)
		{
			bool start;

			string textpart = StripPrefixes(this.Text);

			if (textpart.Contains("---"))
			{
				string[] split = textpart.Split('-');
				original = double.Parse(split[0]);
				textpart = StripPrefixes(split[3]);
				start = true;
			}
			else if (textpart.Contains("+++"))
			{
				string[] split = textpart.Split('+');
				original = double.Parse(split[0]);
				textpart = StripPrefixes(split[3]);
				start = true;
			}
			else
				start = false;

			if (textpart.Length > 0)
			{
				double result;
				if(allowrelative)
				{
					if(this.Text.StartsWith("+++") || (start && this.Text.Contains("+++")))
					{
						if(TryGetResultValue(textpart, out result))
							return original + result * step;

						return original;
					}

					if(this.Text.StartsWith("---") || (start && this.Text.Contains("---")))
					{
						if(TryGetResultValue(textpart, out result))
						{
							double newvalue = original - result * step;
							return (!allownegative && (newvalue < 0)) ? original : newvalue;
						}

						return original;
					}

					if(this.Text.StartsWith("++"))
					{
						if(TryGetResultValue(textpart, out result))
							return original + result;

						return original;
					}

					if(this.Text.StartsWith("--"))
					{
						if(TryGetResultValue(textpart, out result))
						{
							double newvalue = original - result;
							return (!allownegative && (newvalue < 0)) ? original : newvalue;
						}

						return original;
					}

					if(this.Text.StartsWith("*"))
					{
						if(TryGetResultValue(textpart, out result))
						{
							double newvalue = Math.Round(original * result, ROUNDING_PRECISION);
							return (!allownegative && (newvalue < 0f)) ? original : newvalue;
						}

						return original;
					}

					if(this.Text.StartsWith("/"))
					{
						if(TryGetResultValue(textpart, out result))
						{
							if(result == 0.0f) return original;
							double newvalue = Math.Round(original / result, ROUNDING_PRECISION);
							return (!allownegative && (newvalue < 0f)) ? original : newvalue;
						}

						return original;
					}
				}

				if(TryGetResultValue(textpart, out result))
					return (!allownegative && (result < 0f)) ? original : result;
			}

			return original;
		}

		private bool IsValidResult(string expression)
		{
			double unused;
			return TryGetResultValue(expression, out unused);
		}

		private bool TryGetResultValue(string expression, out double value)
		{
			if(allowexpressions)
			{
				try { expression = datatable.Compute(expression, null).ToString(); }
				catch
				{
					value = 0f;
					return false;
				}
			}

			return double.TryParse(expression, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
		}

		public void UpdateTextboxStyle() { UpdateTextboxStyle(string.Empty); }
		public void UpdateTextboxStyle(string tip)
		{
			this.ForeColor = (allowrelative ? SystemColors.HotTrack : SystemColors.WindowText);
			if(allowrelative || allowexpressions)
			{
				string s = string.Empty;
				if(allowexpressions)
				{
					s += "You can use expressions. Example: (128+64)*2.5" + Environment.NewLine;
				}
				if(allowrelative)
				{
					s += "Use ++ or -- prefixes to change by given value." + Environment.NewLine +
						 "Use +++ or --- prefixes to incrementally change by given value." + Environment.NewLine +
						 "Use * or / prefixes to multiply or divide by given value." + Environment.NewLine;
				}
				
				tooltip.SetToolTip(this, s + tip);
			}
			else if(!string.IsNullOrEmpty(tip))
			{
				tooltip.SetToolTip(this, tip);
			}
			else
			{
				tooltip.RemoveAll();
			}
		}

		public void ResetIncrementStep()
		{
			incrementstep = 1;
		}
		
		#endregion
	}
}
