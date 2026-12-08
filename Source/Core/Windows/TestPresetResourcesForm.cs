using System.Drawing;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Controls;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.GZBuilder.Data;

namespace CodeImp.DoomBuilder.Windows
{
	internal sealed class TestPresetResourcesForm : DelayedForm
	{
		private readonly ResourceListEditor resources;
		private readonly CheckBox includeShared;

		internal DataLocationList Resources { get { return resources.GetResources(); } }
		internal bool IncludeSharedResources { get { return includeShared.Checked; } }

		internal TestPresetResourcesForm(GameConfiguration configuration, EngineInfo preset)
		{
			Text = "Preset Resources (" + preset.TestProgramName + ")";
			Icon = Properties.Resources.UZB;
			ClientSize = new Size(610, 310);
			MinimumSize = new Size(420, 240);
			MinimizeBox = false;
			MaximizeBox = false;
			ShowInTaskbar = false;
			AutoScaleDimensions = new SizeF(96, 96);
			AutoScaleMode = AutoScaleMode.Dpi;

			var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(9), ColumnCount = 1, RowCount = 3 };
			layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

			includeShared = new CheckBox
			{
				AutoSize = true,
				Text = "Include shared game configuration resources",
				Checked = preset.IncludeSharedResources
			};
			layout.Controls.Add(includeShared, 0, 0);

			resources = new ResourceListEditor { Dock = DockStyle.Fill, GameConfiguration = configuration, StartPath = preset.TestGameFolder };
			layout.Controls.Add(resources, 0, 1);

			var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, AutoSize = true };
			var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel };
			var apply = new Button { Text = "OK" };
			apply.Click += (sender, args) =>
			{
				if(!resources.ResourcesAreValid())
				{
					MessageBox.Show(this, "At least one resource could not be found.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
					return;
				}
				DialogResult = DialogResult.OK;
			};

			buttons.Controls.Add(cancel);
			buttons.Controls.Add(apply);
			layout.Controls.Add(buttons, 0, 2);
			Controls.Add(layout);
			CancelButton = cancel;
			AcceptButton = apply;
			resources.EditResourceLocationList(preset.Resources);
		}
	}
}
