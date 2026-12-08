using System.Drawing;
using System.Windows.Forms;

namespace CodeImp.DoomBuilder.Windows
{
	internal static class ThemedMessageBox
	{
		internal static DialogResult Show(Form owner, string message, string caption, MessageBoxButtons buttons,
			MessageBoxIcon icon, MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.Button1)
		{
			if(!EditorAppearance.IsDark || (buttons != MessageBoxButtons.OK && buttons != MessageBoxButtons.YesNo))
				return MessageBox.Show(owner, message, caption, buttons, icon, defaultButton);

			using(var image = GetIcon(icon)?.ToBitmap())
			using(var dialog = new ThemedForm { SuppressWindowTransitions = true })
			{
				dialog.Text = caption;
				dialog.Font = owner?.Font ?? SystemFonts.MessageBoxFont;
				dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
				dialog.StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
				dialog.ShowInTaskbar = false;
				dialog.ShowIcon = false;
				dialog.MaximizeBox = false;
				dialog.MinimizeBox = false;
				dialog.AutoScaleDimensions = new SizeF(96, 96);
				dialog.AutoScaleMode = AutoScaleMode.Dpi;
				dialog.AutoSize = true;
				dialog.AutoSizeMode = AutoSizeMode.GrowAndShrink;

				var body = new TableLayoutPanel
				{
					AutoSize = true,
					AutoSizeMode = AutoSizeMode.GrowAndShrink,
					Padding = new Padding(16),
					ColumnCount = image == null ? 1 : 2,
					RowCount = 2
				};
				if(image != null)
				{
					body.Controls.Add(new PictureBox
					{
						Image = image,
						Size = new Size(32, 32),
						SizeMode = PictureBoxSizeMode.CenterImage,
						Margin = new Padding(0, 0, 12, 0)
					}, 0, 0);
				}
				body.Controls.Add(new Label
				{
					Text = message,
					AutoSize = true,
					MaximumSize = new Size(520, 0),
					MinimumSize = new Size(120, 0),
					Margin = new Padding(0, 5, 0, 0),
					UseMnemonic = false
				}, body.ColumnCount - 1, 0);

				var actions = new FlowLayoutPanel
				{
					AutoSize = true,
					AutoSizeMode = AutoSizeMode.GrowAndShrink,
					Anchor = AnchorStyles.Right,
					WrapContents = false,
					Margin = new Padding(0, 12, 0, 0)
				};
				body.Controls.Add(actions, 0, 1);
				body.SetColumnSpan(actions, body.ColumnCount);
				dialog.Controls.Add(body);
				if(buttons == MessageBoxButtons.OK)
				{
					var ok = CreateButton("OK", DialogResult.OK);
					actions.Controls.Add(ok);
					dialog.AcceptButton = dialog.CancelButton = ok;
					dialog.ActiveControl = ok;
				}
				else
				{
					var yes = CreateButton("&Yes", DialogResult.Yes);
					var no = CreateButton("&No", DialogResult.No);
					actions.Controls.Add(yes);
					actions.Controls.Add(no);
					dialog.ControlBox = false;
					dialog.ActiveControl = defaultButton == MessageBoxDefaultButton.Button2 ? no : yes;
					dialog.AcceptButton = (Button)dialog.ActiveControl;
				}

				return dialog.ShowDialog(owner);
			}
		}

		private static Button CreateButton(string text, DialogResult result)
		{
			return new Button
			{
				Text = text, DialogResult = result, AutoSize = true, MinimumSize = new Size(76, 24)
			};
		}

		private static Icon GetIcon(MessageBoxIcon icon)
		{
			switch(icon)
			{
				case MessageBoxIcon.Information: return SystemIcons.Information;
				case MessageBoxIcon.Warning: return SystemIcons.Warning;
				case MessageBoxIcon.Error: return SystemIcons.Error;
				case MessageBoxIcon.Question: return SystemIcons.Question;
				default: return null;
			}
		}
	}
}
