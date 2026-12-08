using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Controls;
using CodeImp.DoomBuilder.Windows;

namespace CodeImp.DoomBuilder.BuilderModes.Interface
{
	internal sealed class MapAnalysisOptionsForm : ThemedForm
	{
		private readonly CheckboxArrayControl checks;
		private readonly CheckBox toggleAll;

		internal MapAnalysisOptionsForm()
		{
			Text = "Map Analysis Checks";
			AutoScaleDimensions = new SizeF(96, 96);
			AutoScaleMode = AutoScaleMode.Dpi;
			FormBorderStyle = FormBorderStyle.FixedDialog;
			StartPosition = FormStartPosition.CenterParent;
			ShowInTaskbar = false;
			MinimizeBox = false;
			MaximizeBox = false;

			var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(9) };
			layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			Controls.Add(layout);

			toggleAll = new CheckBox { AutoCheck = false, AutoSize = true, Text = "Toggle &all" };
			layout.Controls.Add(toggleAll, 0, 0);
			checks = new CheckboxArrayControl { Dock = DockStyle.Fill, Columns = 2 };
			foreach(var option in ErrorChecker.Options)
				checks.Add(option.Value.DisplayName, option.Key).Checked = ErrorChecker.IsEnabled(option.Key);
			checks.Sort();
			layout.Controls.Add(checks, 0, 1);
			checks.OnValueChanged += (sender, e) => UpdateToggleState();
			toggleAll.Click += (sender, e) =>
			{
				bool enabled = toggleAll.CheckState != CheckState.Checked;
				foreach(CheckBox check in checks.Checkboxes) check.Checked = enabled;
			};
			UpdateToggleState();

			var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
			var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
			var ok = new Button { Text = "OK", AutoSize = true, DialogResult = DialogResult.OK };
			buttons.Controls.Add(cancel);
			buttons.Controls.Add(ok);
			layout.Controls.Add(buttons, 0, 2);
			AcceptButton = ok;
			CancelButton = cancel;
			ClientSize = new Size(Math.Max(404, checks.GetWidth() + 36), checks.GetHeight() + 82);
		}

		internal void SaveChecks()
		{
			foreach(CheckBox check in checks.Checkboxes) ErrorChecker.SetEnabled((Type)check.Tag, check.Checked);
		}

		private void UpdateToggleState()
		{
			int enabled = checks.Checkboxes.Count(check => check.Checked);
			toggleAll.CheckState = enabled == 0 ? CheckState.Unchecked :
				enabled == checks.Checkboxes.Count ? CheckState.Checked : CheckState.Indeterminate;
		}
	}
}
