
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
using System.Globalization;
using System.Windows.Forms;

#endregion

namespace CodeImp.DoomBuilder.Controls
{
#if !NO_FORMS_DESIGN
	[Designer(typeof(ButtonsNumericTextboxDesigner))]
#endif
	public partial class ButtonsNumericTextbox : UserControl
	{
		#region ================== Events

		public event EventHandler WhenTextChanged;
		public event EventHandler WhenButtonsClicked;
		public event EventHandler WhenEnterPressed;

		#endregion

		#region ================== Variables
		
		private bool ignorebuttonchange;
		private StepsList steps;
		private int stepsize = 1;
		private float stepsizeFloat = 1.0f;
		private float stepsizeBig = 10.0f;
		private float stepsizeSmall = 0.1f;
		private bool wrapsteps;
		private bool usemodifierkeys;
		
		#endregion

		#region ================== Properties

		public bool AllowDecimal { get { return textbox.AllowDecimal; } set { textbox.AllowDecimal = value; UpdateButtonsTooltip(); } }
		public bool AllowNegative { get { return textbox.AllowNegative; } set { textbox.AllowNegative = value; } }
		public bool AllowRelative { get { return textbox.AllowRelative; } set { textbox.AllowRelative = value; } }
		public bool AllowExpressions { get { return textbox.AllowExpressions; } set { textbox.AllowExpressions = value; } }
		public int ButtonStep { get { return stepsize; } set { stepsize = value; } }
		public float ButtonStepFloat { get { return stepsizeFloat; } set { stepsizeFloat = value; } }
		public float ButtonStepBig { get { return stepsizeBig; } set { stepsizeBig = value; } }
		public float ButtonStepSmall { get { return stepsizeSmall; } set { stepsizeSmall = value; } }
		override public string Text { get { return textbox.Text; } set { textbox.Text = value; } }
		internal NumericTextbox Textbox { get { return textbox; } }
		public StepsList StepValues { get { return steps; } set { steps = value; UpdateButtonsTooltip(); } }
		public bool ButtonStepsWrapAround { get { return wrapsteps; } set { wrapsteps = value; } }
		public bool ButtonStepsUseModifierKeys { get { return usemodifierkeys; } set { usemodifierkeys = value; UpdateButtonsTooltip(); } }

		#endregion
		
		#region ================== Constructor / Disposer

		public ButtonsNumericTextbox()
		{
			InitializeComponent();
			buttons.Value = 0;
			textbox.MouseWheel += textbox_MouseWheel;
			UpdateButtonsTooltip();
		}

		#endregion

		#region ================== Interface

		protected override void OnClientSizeChanged(EventArgs e)
		{
			base.OnClientSizeChanged(e);
			ClickableNumericTextbox_Resize(this, e);
		}
		
		private void ClickableNumericTextbox_Layout(object sender, LayoutEventArgs e)
		{
			ClickableNumericTextbox_Resize(sender, e);
		}

		private void ClickableNumericTextbox_Resize(object sender, EventArgs e)
		{
			buttons.Height = textbox.Height + 4;
			textbox.Width = ClientRectangle.Width - buttons.Width - 2;
			buttons.Left = textbox.Width + 2;
			this.Height = buttons.Height;
		}
		
		private void textbox_TextChanged(object sender, EventArgs e)
		{
			if(WhenTextChanged != null) WhenTextChanged(sender, e);
			buttons.Enabled = !textbox.CheckIsRelative();
		}
		
		private void buttons_ValueChanged(object sender, EventArgs e)
		{
			if(!ignorebuttonchange)
			{
				ignorebuttonchange = true;
				if(!textbox.CheckIsRelative())
				{
					bool ctrl = ((ModifierKeys & Keys.Control) == Keys.Control);
					bool shift = ((ModifierKeys & Keys.Shift) == Keys.Shift);

					if(steps != null && (!usemodifierkeys || (!ctrl && !shift)))
					{
						if(buttons.Value < 0)
							textbox.Text = steps.GetNextHigherWrap(textbox.GetResult(0), wrapsteps).ToString();
						else if(buttons.Value > 0)
							textbox.Text = steps.GetNextLowerWrap(textbox.GetResult(0), wrapsteps).ToString();
					}
					else if(textbox.AllowDecimal)
					{
						double stepsizemod;
						if(usemodifierkeys)
							stepsizemod = (ctrl ? stepsizeSmall : (shift ? stepsizeBig : stepsizeFloat));
						else
							stepsizemod = stepsizeFloat;
						
						double newvalue = Math.Round(textbox.GetResultFloat(0.0f) - (buttons.Value * stepsizemod), General.Map.FormatInterface.VertexDecimals);
						if((newvalue < 0.0f) && !textbox.AllowNegative) newvalue = 0.0f;
						textbox.Text = newvalue.ToString();
					}
					else
					{
						int stepsizemod;
						if(usemodifierkeys) 
							stepsizemod = (ctrl ? (int)stepsizeSmall : (shift ? (int)stepsizeBig : stepsize));
						else
							stepsizemod = stepsize;
						
						int newvalue = textbox.GetResult(0) - (buttons.Value * stepsizemod);
						if((newvalue < 0) && !textbox.AllowNegative) newvalue = 0;
						textbox.Text = newvalue.ToString();
					}
				}
				
				buttons.Value = 0;
				
				if(WhenButtonsClicked != null)
					WhenButtonsClicked(this, EventArgs.Empty);
				
				ignorebuttonchange = false;
			}
		}

		private void textbox_MouseWheel(object sender, MouseEventArgs e)
		{
			if(steps != null && (!usemodifierkeys || ((ModifierKeys & Keys.Control) != Keys.Control && (ModifierKeys & Keys.Shift) != Keys.Shift)))
			{
				if(e.Delta > 0)
					textbox.Text = steps.GetNextHigher(textbox.GetResult(0)).ToString();
				else if(e.Delta < 0)
					textbox.Text = steps.GetNextLower(textbox.GetResult(0)).ToString();
			}
			else
			{
				buttons.Value -= Math.Sign(e.Delta);
			}
		}

		private void textbox_KeyDown(object sender, KeyEventArgs e)
		{
			if((e.KeyData == Keys.Enter) && (WhenEnterPressed != null))
				WhenEnterPressed(this, EventArgs.Empty);
		}
		
		#endregion
		
		#region ================== Methods
		
		public bool CheckIsRelative()
		{
			return textbox.CheckIsRelative();
		}
		
		public int GetResult(int original)
		{
			return textbox.GetResult(original);
		}

		public int GetResult(int original, int step)
		{
			return textbox.GetResult(original, step);
		}
		
		public double GetResultFloat(double original)
		{
			return textbox.GetResultFloat(original);
		}

		public double GetResultFloat(double original, int step)
		{
			return textbox.GetResultFloat(original, step);
		}

		public void UpdateButtonsTooltip()
		{
			if(usemodifierkeys)
			{
				string tip = "Hold Ctrl to change value by " + stepsizeSmall.ToString(CultureInfo.CurrentCulture) + "." + Environment.NewLine +
							 "Hold Shift to change value by " + stepsizeBig.ToString(CultureInfo.CurrentCulture) + ".";
				tooltip.SetToolTip(buttons, tip);
				textbox.UpdateTextboxStyle(tip);
			}
			else
			{
				tooltip.RemoveAll();
				textbox.UpdateTextboxStyle();
			}
		}

		public void ResetIncrementStep()
		{
			textbox.ResetIncrementStep();
		}

		public void SelectAll()
		{
			textbox.SelectAll();
		}

		#endregion
	}
}
