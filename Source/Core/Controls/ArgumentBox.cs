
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
using System.Windows.Forms;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Types;
using System.Globalization;

#endregion

namespace CodeImp.DoomBuilder.Controls
{
	/// <summary>
	/// Control to accept a linedef action argument.
	/// </summary>
	public partial class ArgumentBox : UserControl
	{
		#region ================== Variables
		
		private TypeHandler typehandler;
		private bool ignorebuttonchange;
		private bool forcevalidate;
		private bool optionsPending;

		internal Func<bool> BrowseOverride { get; set; }
		
		#endregion

		#region ================== Properties

		public override string Text { get { return combobox.Text; }	}

		[Browsable(true)]
		[Category("Action")]
		[Description("Invoked when user clicks button")]
		public event EventHandler ValueChanged;

		#endregion

		#region ================== Constructor

		public ArgumentBox()
		{
			InitializeComponent();
			scrollbuttons.Value = 0;
			combobox.MouseWheel += combobox_MouseWheel;
			combobox.KeyDown += combobox_KeyDown;
			combobox.Enter += combobox_Enter;
			combobox.DropDown += combobox_Enter;
		}

		#endregion
		
		#region ================== Events

		private void combobox_KeyDown(object sender, KeyEventArgs e)
		{
			if(e.KeyData != (Keys.Control | Keys.A)) return;
			combobox.SelectAll();
			e.SuppressKeyPress = true;
		}

		private void combobox_Enter(object sender, EventArgs e)
		{
			PopulateOptions();
		}

		private void ArgumentBox_Resize(object sender, EventArgs e)
		{
			if(button.Visible)
				combobox.Width = ClientRectangle.Width - button.Width - 2;
			else if(scrollbuttons.Visible)
				combobox.Width = ClientRectangle.Width - scrollbuttons.Width - 2;
			else
				combobox.Width = ClientRectangle.Width;

			button.Left = ClientRectangle.Width - button.Width;
			scrollbuttons.Left = ClientRectangle.Width - scrollbuttons.Width;
			Height = button.Height;
		}

		private void ArgumentBox_Layout(object sender, LayoutEventArgs e)
		{
			ArgumentBox_Resize(sender, e);
		}

		private void combobox_Validating(object sender, CancelEventArgs e)
		{
			string str = combobox.Text.Trim().ToLowerInvariant();
			str = str.TrimStart('+', '-', '<', '>');

			if(combobox.Text.Trim().Length > 0)
			{
				if(CheckIsRelative())
				{
					int num;
					if(!int.TryParse(str, NumberStyles.Integer, CultureInfo.CurrentCulture, out num))
					{
						combobox.SelectedItem = null;
						combobox.Text = "";
					}
				}
				else
				{
					typehandler.SetValue(combobox.Text);
					combobox.SelectedItem = null;
					combobox.Text = typehandler.GetStringValue();
				}
			}
		}

		private void button_Click(object sender, EventArgs e)
		{
			if(BrowseOverride?.Invoke() != true)
			{
				typehandler.Browse(this);
				combobox.SelectedItem = null;
				combobox.Text = typehandler.GetStringValue();
			}
			combobox.Focus();
			combobox.SelectAll();
		}

		private void combobox_TextChanged(object sender, EventArgs e)
		{
			scrollbuttons.Enabled = !CheckIsRelative();

			if(typehandler.DynamicImage)
			{
				combobox_Validating(sender, new CancelEventArgs());
				button.Image = typehandler.BrowseImage;
			}
			else if(forcevalidate)
			{
				forcevalidate = false;
				combobox_Validating(sender, new CancelEventArgs());
			}

			ValueChanged?.Invoke(sender, EventArgs.Empty);
		}

		private void combobox_MouseWheel(object sender, MouseEventArgs e)
		{
			if(scrollbuttons.Visible)
			{
				if(e.Delta < 0)
					scrollbuttons.Value += 1;
				else if(e.Delta > 0)
					scrollbuttons.Value -= 1;
			}
			else if(typehandler?.IsEnumerable == true && !combobox.DroppedDown && e.Delta != 0 &&
				e is HandledMouseEventArgs handled)
			{
				PopulateOptions();
				if(combobox.Items.Count == 0 || CheckIsRelative()) return;
				handled.Handled = true;
				int index = combobox.FindStringExact(combobox.Text);
				int steps = Math.Max(1, Math.Abs(e.Delta) / SystemInformation.MouseWheelScrollDelta);
				int next = Math.Max(0, Math.Min(combobox.Items.Count - 1, index - Math.Sign(e.Delta) * steps));
				if(next == index) return;
				forcevalidate = true;
				combobox.Text = combobox.Items[next].ToString();
			}
			else if(typehandler?.IsEnumerable == true)
			{
				forcevalidate = true;
			}
		}
		
		private void scrollbuttons_ValueChanged(object sender, EventArgs e)
		{
			if(!ignorebuttonchange)
			{
				ignorebuttonchange = true;
				if(!CheckIsRelative())
				{
					typehandler.SetValue(combobox.Text);
					int newvalue = GetResult(0) - scrollbuttons.Value;
					if(newvalue < 0) newvalue = 0;
					combobox.Text = newvalue.ToString();
					combobox_Validating(sender, new CancelEventArgs());
				}
				scrollbuttons.Value = 0;
				ignorebuttonchange = false;
			}
		}
		
		#endregion
		
		#region ================== Methods
		
		public void Setup(ArgumentInfo arginfo)
		{
			Setup(arginfo, false);
		}

		internal void Setup(ArgumentInfo arginfo, bool deferOptions)
		{
			int oldvalue = 0;
			
			if(typehandler != null) oldvalue = typehandler.GetIntValue();
			
			typehandler = General.Types.GetArgumentHandler(arginfo);
			
			bool enumerable = typehandler.IsEnumerable;
			bool browsable = !enumerable && typehandler.IsBrowseable;
			SuspendLayout();
			combobox.BeginUpdate();
			try
			{
				optionsPending = false;
				combobox.AutoCompleteMode = AutoCompleteMode.None;
				if(combobox.Items.Count != 0) combobox.Items.Clear();
				button.Visible = browsable;
				if(browsable) button.Image = typehandler.BrowseImage;
				scrollbuttons.Visible = !enumerable && !browsable;
				combobox.DropDownStyle = enumerable ? ComboBoxStyle.DropDown : ComboBoxStyle.Simple;
				optionsPending = enumerable;
			}
			finally
			{
				combobox.EndUpdate();
				ResumeLayout(false);
			}

			if(!deferOptions || combobox.ContainsFocus) PopulateOptions();

			ArgumentBox_Resize(this, EventArgs.Empty);
			
			if(!string.IsNullOrEmpty(combobox.Text)) SetValue(oldvalue);
		}

		private void PopulateOptions()
		{
			if(!optionsPending) return;
			optionsPending = false;
			string value = combobox.Text;
			combobox.BeginUpdate();
			try
			{
				combobox.Items.AddRange(typehandler.GetEnumList().ToArray());
				#if MONO_WINFORMS
					combobox.DropDownWidth = Tools.GetDropDownWidth(combobox) + 30;
				#else
					combobox.DropDownWidth = Tools.GetDropDownWidth(combobox);
				#endif
			}
			finally { combobox.EndUpdate(); }
			combobox.AutoCompleteSource = AutoCompleteSource.ListItems;
			combobox.AutoCompleteMode = AutoCompleteMode.Suggest;
			if(combobox.Text != value) combobox.Text = value;
		}

		public void SetValue(int value)
		{
			typehandler.SetValue(value);
			combobox.SelectedItem = null;
			combobox.Text = typehandler.GetStringValue();
			combobox_Validating(this, new CancelEventArgs());
		}

		public void SetDefaultValue() 
		{
			typehandler.ApplyDefaultValue();
			combobox.SelectedItem = null;
			combobox.Text = typehandler.GetStringValue();
			combobox_Validating(this, new CancelEventArgs());
		}

		public void ClearValue()
		{
			typehandler.SetValue("");
			combobox.SelectedItem = null;
			combobox.Text = "";
		}

		public bool CheckIsRelative()
		{
			string str = combobox.Text.Trim();
			return (str.StartsWith("+++") || str.StartsWith("---") 
				|| str.StartsWith("++") || str.StartsWith("--") 
				|| str.StartsWith("<") || str.StartsWith(">"));
		}
		
		public int GetResult(int original) { return GetResult(original, 0); }
		public int GetResult(int original, int step)
		{
			int result;
			
			string str = combobox.Text.Trim().ToLowerInvariant();
			string numstr = str.TrimStart('+', '-', '<', '>');

			if(numstr.Length > 0)
			{
				if(str.StartsWith("+++"))
				{
					int num;
					if(!int.TryParse(numstr, out num)) num = 0;
					result = original + num * step;
				}
				else if(str.StartsWith("---"))
				{
					int num;
					if(!int.TryParse(numstr, out num)) num = 0;
					result = original - num * step;
				}
				else if(str.StartsWith("<"))
				{
					int num;
					if(!int.TryParse(numstr, out num)) num = 0;
					result = num - step;
				}
				else if(str.StartsWith(">"))
				{
					int num;
					if(!int.TryParse(numstr, out num)) num = 0;
					result = num + step;
				}
				else if(str.StartsWith("++"))
				{
					int num;
					if(!int.TryParse(numstr, out num)) num = 0;
					result = original + num;
				}
				else if(str.StartsWith("--"))
				{
					int num;
					if(!int.TryParse(numstr, out num)) num = 0;
					result = original - num;
				}
				else
				{
					result = typehandler.GetIntValue();
				}
			}
			else
			{
				result = original;
			}

			return General.Clamp(result, General.Map.FormatInterface.MinArgument, General.Map.FormatInterface.MaxArgument);
		}

		protected override bool ProcessCmdKey(ref Message msg, Keys keyData) 
		{
			if(this.ActiveControl == combobox && combobox.DropDownStyle == ComboBoxStyle.Simple 
				&& (keyData == Keys.Return || keyData == Keys.Escape)) 
			{
				combobox.DropDownStyle = ComboBoxStyle.DropDown;
				return false;
			}

			return base.ProcessCmdKey(ref msg, keyData);
		}
		
		#endregion
	}
}
