using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Controls;
using Microsoft.Win32;

namespace CodeImp.DoomBuilder.Windows
{
	internal enum InterfaceTheme { System, Light, Dark }

	internal static class EditorAppearance
	{
		internal static readonly Color Window = Color.FromArgb(26, 26, 28);
		internal static readonly Color Surface = Color.FromArgb(35, 35, 38);
		internal static readonly Color Field = Color.FromArgb(45, 45, 49);
		internal static readonly Color Border = Color.FromArgb(86, 86, 94);
		internal static readonly Color Text = Color.FromArgb(240, 240, 243);
		internal static readonly Color MutedText = Color.FromArgb(173, 173, 182);
		internal static readonly Color Link = Color.FromArgb(154, 197, 255);
		internal static readonly Color Selection = Color.FromArgb(71, 57, 108);
		internal static readonly Color Hover = Color.FromArgb(57, 57, 64);

		private static readonly ConditionalWeakTable<Control, ControlAppearance> appearances =
			new ConditionalWeakTable<Control, ControlAppearance>();
		private static readonly ConditionalWeakTable<ToolStripDropDownItem, object> dropDowns =
			new ConditionalWeakTable<ToolStripDropDownItem, object>();
		private static readonly List<WeakReference<ControlAppearance>> darkAppearances =
			new List<WeakReference<ControlAppearance>>();
		private static readonly ToolStripRenderer renderer = new DarkToolStripRenderer();
		private static ToolStripRenderer lightRenderer;

		internal static bool IsDark { get; private set; }

		internal static void Refresh() => Refresh(General.Settings.Theme);

		internal static void Refresh(InterfaceTheme theme)
		{
			bool dark = !SystemInformation.HighContrast &&
				(theme == InterfaceTheme.Dark || (theme == InterfaceTheme.System && WindowsUsesDarkTheme()));
			if(IsDark == dark) return;
			IsDark = dark;
			Form[] forms = Application.OpenForms.Cast<Form>().ToArray();
			foreach(Form form in forms) form.SuspendLayout();
			try
			{
				if(dark)
				{
					lightRenderer = ToolStripManager.Renderer;
					ToolStripManager.Renderer = renderer;

					var visited = new HashSet<Control>();
					foreach(Form form in forms) Apply(form, visited);
				}
				else
				{
					ToolStripManager.Renderer = lightRenderer;
					lightRenderer = null;

					foreach(var reference in darkAppearances)
						if(reference.TryGetTarget(out ControlAppearance appearance)) appearance.Restore();
					darkAppearances.Clear();
				}

				foreach(Form form in forms)
					if(!form.IsDisposed && form is ThemedForm themed) themed.RefreshThemeColors();
			}
			finally
			{
				foreach(Form form in forms)
					if(!form.IsDisposed) form.ResumeLayout(true);
			}

			foreach(Form form in forms)
			{
				if(form.IsDisposed) continue;
				ApplyCaption(form);
				if(form is MainForm main) main.RefreshDockersLayout();
				if(form.Visible) DarkControlChrome.RepaintWindow(form);
			}
		}

		private static bool WindowsUsesDarkTheme()
		{
			if(Environment.OSVersion.Platform != PlatformID.Win32NT) return false;
			using(var settings = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
			{
				return settings?.GetValue("AppsUseLightTheme") is int value && value == 0;
			}
		}

		internal static void Apply(Control control) => Apply(control, null);

		private static void Apply(Control control, HashSet<Control> visited)
		{
			if(control.IsDisposed || control is ScintillaNET.Scintilla
				|| (visited != null && !visited.Add(control))) return;

			if(IsDark)
				appearances.GetValue(control, c => new ControlAppearance(c)).Apply(true);
			else if(appearances.TryGetValue(control, out ControlAppearance appearance))
				appearance.Apply(false);
			else
				return;

			foreach(Control child in control.Controls.Cast<Control>().ToArray()) Apply(child, visited);
			if(control.ContextMenuStrip != null) Apply(control.ContextMenuStrip, visited);
			if(control is ToolStrip strip)
			{
				foreach(ToolStripItem item in strip.Items) ApplyItem(item, visited);
			}
		}

		private static void ApplyItem(ToolStripItem item, HashSet<Control> visited = null)
		{
			if(item is ToolStripControlHost host) Apply(host.Control, visited);
			if(!(item is ToolStripDropDownItem dropDown)) return;
			if(IsDark && !dropDowns.TryGetValue(dropDown, out _))
			{
				dropDowns.Add(dropDown, new object());
				dropDown.DropDownOpening += (sender, args) => Apply(dropDown.DropDown);
			}
			if(dropDown.HasDropDownItems) Apply(dropDown.DropDown, visited);
		}

		internal static Color DarkText(Color color)
		{
			if(color == SystemColors.HotTrack) return Link;
			if(color == SystemColors.GrayText || color == SystemColors.InactiveCaptionText) return MutedText;
			if(color == Color.DarkRed) return Color.LightCoral;
			return color.IsSystemColor || color == Color.Black || color.IsEmpty ? Text : color;
		}

		private static Color DarkBackground(Control control, Color original, bool local)
		{
			if(control is TrackBar) return Surface;
			if(control is ImageSelectorPanel) return General.Settings.BlackBrowsers ? Color.Black : Field;
			if(control is ToastControl) return Field;
			if(local)
			{
				if(original == SystemColors.Info || original == Color.LightYellow || original == Color.LemonChiffon)
					return Color.FromArgb(62, 49, 29);
				if(original == SystemColors.Highlight) return Selection;
				if(original == Color.Honeydew) return Color.FromArgb(28, 55, 43);
				if(original == Color.MistyRose) return Color.FromArgb(73, 41, 45);
				if(original == Color.White && (control is TextBoxBase || control is ListView ||
					control is ComboBox || control is TreeView || control is ListBox || control is Button)) return Field;
				if(!original.IsSystemColor) return original;
			}

			if(control.Parent is ToastControl) return Field;
			if(control is ListView list && list.BorderStyle == BorderStyle.None && original == SystemColors.Control) return Surface;
			if(control is Form) return Window;
			if(control is TextBoxBase || control is ComboBox || control is UpDownBase
				|| control is ListView || control is TreeView || control is ListBox || control is Button
				|| (local && original == SystemColors.Window)) return Field;
			return Surface;
		}

		internal static void ApplyCaption(Form form)
		{
			if(!form.IsHandleCreated || Environment.OSVersion.Platform != PlatformID.Win32NT) return;
			const int useImmersiveDarkMode = 20;
			const int disableWindowTransitions = 3;
			const int captionColor = 35;
			const int textColor = 36;
			const int defaultColor = unchecked((int)0xffffffff);
			int enabled = IsDark ? 1 : 0;
			int caption = IsDark ? ColorTranslator.ToWin32(Window) : defaultColor;
			int text = IsDark ? ColorTranslator.ToWin32(Text) : defaultColor;
			DwmSetWindowAttribute(form.Handle, useImmersiveDarkMode, ref enabled, sizeof(int));
			DwmSetWindowAttribute(form.Handle, captionColor, ref caption, sizeof(int));
			DwmSetWindowAttribute(form.Handle, textColor, ref text, sizeof(int));
			if(form is ThemedForm themed && themed.SuppressWindowTransitions)
			{
				int disable = 1;
				DwmSetWindowAttribute(form.Handle, disableWindowTransitions, ref disable, sizeof(int));
			}
		}

		[DllImport("dwmapi.dll")]
		private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

		[DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
		private static extern int SetWindowTheme(IntPtr window, string appName, string idList);

		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

		private sealed class ControlAppearance
		{
			private readonly Control control;
			private readonly PropertyDescriptor backProperty;
			private readonly PropertyDescriptor foreProperty;
			private readonly bool useColors;
			private Color back, fore;
			private bool localBack, localFore, useVisualStyles, ownListDraw, applied, applying;
			private FlatStyle flatStyle;
			private Color buttonBorder, buttonHover, buttonPressed;
			private Color link, activeLink, visitedLink;
			private ToolStripRenderMode renderMode;
			private ToolStripRenderer previousRenderer;
			private DarkControlChrome chrome;
			private Color gridBackground, gridLines;
			private bool gridHeaderStyles;
			private DataGridViewCellStyle columnHeaders, rowHeaders;

			internal ControlAppearance(Control control)
			{
				this.control = control;
				useColors = !(control is RenderTargetControl) && !(control is ColorSwatch) && !(control is ColorPreviewButton);
				if(useColors)
				{
					PropertyDescriptorCollection properties = TypeDescriptor.GetProperties(control);
					backProperty = properties["BackColor"];
					foreProperty = properties["ForeColor"];
					control.BackColorChanged += BackColorChanged;
					control.ForeColorChanged += ForeColorChanged;
				}
				control.ControlAdded += (sender, args) => EditorAppearance.Apply(args.Control);
				if(control is Label && !(control is LinkLabel))
					control.Paint += PaintDisabledLabel;
				if(control is ToolStrip strip)
					strip.ItemAdded += (sender, args) => ApplyItem(args.Item);
				if(HasNativeTheme)
					control.HandleCreated += (sender, args) => ApplyNativeTheme();
			}

			private bool HasNativeTheme => control is ListView || control is ListBox || control is TreeView || control is TextBoxBase
				|| control is ComboBox || control is UpDownBase || control is TabControl || control is TrackBar || control is ScrollBar;

			internal void Apply(bool dark)
			{
				if(applied == dark) return;
				applying = true;
				try
				{
					if(dark)
					{
						if(useColors)
						{
							CaptureBackground();
							CaptureForeground();
						}
						ApplyControlStyle();
						if(useColors) ApplyColors();
					}
					else
					{
						if(useColors)
						{
							if(localBack) control.BackColor = back;
							else control.ResetBackColor();
							if(localFore) control.ForeColor = fore;
							else control.ResetForeColor();
						}
						RestoreControlStyle();
					}
					applied = dark;
					if(dark)
					{
						darkAppearances.Add(new WeakReference<ControlAppearance>(this));
						if(darkAppearances.Count % 256 == 0)
							darkAppearances.RemoveAll(reference => !reference.TryGetTarget(out var appearance) || appearance.control.IsDisposed);
					}
					ApplyNativeTheme();
					if(dark && chrome == null && DarkControlChrome.Supports(control))
						chrome = new DarkControlChrome(control);
					control.Invalidate();
				}
				finally { applying = false; }
			}

			internal void Restore()
			{
				if(!applied || control.IsDisposed) return;
				Apply(false);
				if(control is Form form) ApplyCaption(form);
			}

			private void ApplyControlStyle()
			{
				if(control is ToolStrip strip)
				{
					renderMode = strip.RenderMode;
					if(renderMode == ToolStripRenderMode.Custom) previousRenderer = strip.Renderer;
					strip.Renderer = renderer;
				}
				if(control is TabPage page)
				{
					useVisualStyles = page.UseVisualStyleBackColor;
					page.UseVisualStyleBackColor = false;
				}
				if(control is ButtonBase button)
				{
					useVisualStyles = button.UseVisualStyleBackColor;
					button.UseVisualStyleBackColor = false;
				}
				if(control is Button pushButton && !(pushButton is ColorPreviewButton))
				{
					flatStyle = pushButton.FlatStyle;
					buttonBorder = pushButton.FlatAppearance.BorderColor;
					buttonHover = pushButton.FlatAppearance.MouseOverBackColor;
					buttonPressed = pushButton.FlatAppearance.MouseDownBackColor;
					pushButton.FlatStyle = FlatStyle.Flat;
					pushButton.FlatAppearance.BorderColor = Border;
					pushButton.Paint += PaintDisabledButton;
				}
				if(control is CheckBox checkBox)
				{
					flatStyle = checkBox.FlatStyle;
					if(checkBox.FlatStyle == FlatStyle.System) checkBox.FlatStyle = FlatStyle.Standard;
					checkBox.Paint += PaintCheckBox;
				}
				if(control is ComboBox combo)
				{
					flatStyle = combo.FlatStyle;
					combo.FlatStyle = FlatStyle.Flat;
				}
				if(control is LinkLabel label)
				{
					link = label.LinkColor;
					activeLink = label.ActiveLinkColor;
					visitedLink = label.VisitedLinkColor;
					label.LinkColor = Link;
					label.ActiveLinkColor = Text;
					label.VisitedLinkColor = Color.FromArgb(201, 174, 244);
				}
				if(control is GroupBox group)
				{
					flatStyle = group.FlatStyle;
					if(group.FlatStyle == FlatStyle.System) group.FlatStyle = FlatStyle.Standard;
					group.Paint += PaintGroupBox;
				}
				if(control is ListView list && !list.OwnerDraw)
				{
					ownListDraw = true;
					list.DrawColumnHeader += DrawListHeader;
					list.DrawItem += PrepareListRow;
					list.DrawSubItem += DrawListCell;
					list.OwnerDraw = true;
				}
				if(control is DataGridView grid)
				{
					gridBackground = grid.BackgroundColor;
					gridLines = grid.GridColor;
					gridHeaderStyles = grid.EnableHeadersVisualStyles;
					columnHeaders = grid.ColumnHeadersDefaultCellStyle;
					rowHeaders = grid.RowHeadersDefaultCellStyle;
					grid.BackgroundColor = Field;
					grid.GridColor = Border;
					grid.EnableHeadersVisualStyles = false;
					grid.ColumnHeadersDefaultCellStyle = DarkHeaderStyle(columnHeaders);
					grid.RowHeadersDefaultCellStyle = DarkHeaderStyle(rowHeaders);
					grid.CellFormatting += FormatGridCell;
				}
			}

			private void RestoreControlStyle()
			{
				if(control is ToolStrip strip)
				{
					if(renderMode == ToolStripRenderMode.Custom) strip.Renderer = previousRenderer;
					else strip.RenderMode = renderMode;
					previousRenderer = null;
				}
				if(control is TabPage page) page.UseVisualStyleBackColor = useVisualStyles;
				if(control is Button pushButton && !(pushButton is ColorPreviewButton))
				{
					pushButton.Paint -= PaintDisabledButton;
					pushButton.FlatStyle = flatStyle;
					pushButton.FlatAppearance.BorderColor = buttonBorder;
					pushButton.FlatAppearance.MouseOverBackColor = buttonHover;
					pushButton.FlatAppearance.MouseDownBackColor = buttonPressed;
				}
				if(control is CheckBox checkBox)
				{
					checkBox.Paint -= PaintCheckBox;
					checkBox.FlatStyle = flatStyle;
				}
				if(control is ButtonBase button) button.UseVisualStyleBackColor = useVisualStyles;
				if(control is ComboBox combo) combo.FlatStyle = flatStyle;
				if(control is LinkLabel label)
				{
					label.LinkColor = link;
					label.ActiveLinkColor = activeLink;
					label.VisitedLinkColor = visitedLink;
				}
				if(control is GroupBox group)
				{
					group.Paint -= PaintGroupBox;
					group.FlatStyle = flatStyle;
				}
				if(ownListDraw && control is ListView list)
				{
					list.OwnerDraw = false;
					list.DrawColumnHeader -= DrawListHeader;
					list.DrawItem -= PrepareListRow;
					list.DrawSubItem -= DrawListCell;
					ownListDraw = false;
				}
				if(control is DataGridView grid)
				{
					grid.CellFormatting -= FormatGridCell;
					grid.BackgroundColor = gridBackground;
					grid.GridColor = gridLines;
					grid.ColumnHeadersDefaultCellStyle = columnHeaders;
					grid.RowHeadersDefaultCellStyle = rowHeaders;
					grid.EnableHeadersVisualStyles = gridHeaderStyles;
				}
			}

			private static DataGridViewCellStyle DarkHeaderStyle(DataGridViewCellStyle original)
			{
				return new DataGridViewCellStyle(original)
				{
					BackColor = Surface, ForeColor = Text, SelectionBackColor = Selection, SelectionForeColor = Text
				};
			}

			private static void FormatGridCell(object sender, DataGridViewCellFormattingEventArgs args)
			{
				DataGridViewCellStyle style = args.CellStyle;
				if(style.BackColor.IsSystemColor || style.BackColor.IsEmpty || style.BackColor == Color.White)
					style.BackColor = Field;
				style.ForeColor = DarkText(style.ForeColor);
				style.SelectionBackColor = Selection;
				style.SelectionForeColor = Text;
			}

			private static void PaintDisabledLabel(object sender, PaintEventArgs args)
			{
				var label = (Label)sender;
				if(!IsDark || label.Enabled || label.Text.Length == 0 || label.Image != null || label.ImageList != null)
					return;
				Color background = label.BackColor;
				for(Control parent = label.Parent; background.A == 0 && parent != null; parent = parent.Parent)
					background = parent.BackColor;
				if(background.A == 0) background = Surface;

				Rectangle bounds = label.ClientRectangle;
				bounds = Rectangle.FromLTRB(bounds.Left + label.Padding.Left, bounds.Top + label.Padding.Top,
					bounds.Right - label.Padding.Right, bounds.Bottom - label.Padding.Bottom);
				using(var brush = new SolidBrush(background)) args.Graphics.FillRectangle(brush, bounds);

				const ContentAlignment center = ContentAlignment.TopCenter | ContentAlignment.MiddleCenter | ContentAlignment.BottomCenter;
				const ContentAlignment right = ContentAlignment.TopRight | ContentAlignment.MiddleRight | ContentAlignment.BottomRight;
				const ContentAlignment middle = ContentAlignment.MiddleLeft | ContentAlignment.MiddleCenter | ContentAlignment.MiddleRight;
				const ContentAlignment bottom = ContentAlignment.BottomLeft | ContentAlignment.BottomCenter | ContentAlignment.BottomRight;
				var alignment = label.TextAlign;
				TextFormatFlags flags = TextFormatFlags.WordBreak;
				if((alignment & center) != 0) flags |= TextFormatFlags.HorizontalCenter;
				if((alignment & right) != 0) flags |= TextFormatFlags.Right;
				if((alignment & middle) != 0) flags |= TextFormatFlags.VerticalCenter;
				if((alignment & bottom) != 0) flags |= TextFormatFlags.Bottom;
				if(!label.UseMnemonic) flags |= TextFormatFlags.NoPrefix;
				if(label.AutoEllipsis) flags |= TextFormatFlags.EndEllipsis;
				TextRenderer.DrawText(args.Graphics, label.Text, label.Font, bounds, MutedText, flags);
			}

			private static void PaintGroupBox(object sender, PaintEventArgs args)
			{
				var group = (GroupBox)sender;
				if(group.ClientSize.Width < 3 || group.ClientSize.Height < group.Font.Height) return;

				const TextFormatFlags textFlags = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
				var bounds = group.ClientRectangle;
				int top = group.Text.Length == 0 ? 0 : group.Font.Height / 2;
				int captionInset = Math.Max(5, group.Padding.Left + 4);
				int captionWidth = Math.Min(TextRenderer.MeasureText(args.Graphics, group.Text, group.Font).Width,
					Math.Max(0, bounds.Width - captionInset * 2));
				bool rtl = group.RightToLeft == RightToLeft.Yes;
				int captionLeft = rtl ? bounds.Width - captionInset - captionWidth : captionInset;

				using(var background = new SolidBrush(group.BackColor))
				using(var outline = new Pen(Border))
				{
					args.Graphics.FillRectangle(background, bounds);
					args.Graphics.DrawRectangle(outline, 0, top, bounds.Width - 1, bounds.Height - top - 1);
					if(captionWidth == 0) return;
					args.Graphics.FillRectangle(background, captionLeft - 1, 0, captionWidth + 2, group.Font.Height);
				}
				TextRenderer.DrawText(args.Graphics, group.Text, group.Font,
					new Rectangle(captionLeft, 0, captionWidth, group.Font.Height),
					group.Enabled ? group.ForeColor : MutedText,
					textFlags | (rtl ? TextFormatFlags.RightToLeft | TextFormatFlags.Right : TextFormatFlags.Left));
			}

			private static void PaintDisabledButton(object sender, PaintEventArgs args)
			{
				var button = (Button)sender;
				if(button.Enabled || button.Text.Length == 0 || button.TextAlign != ContentAlignment.MiddleCenter ||
					button.Image != null || button.BackgroundImage != null) return;
				var content = Rectangle.Inflate(button.ClientRectangle, -2, -2);
				using(var background = new SolidBrush(button.BackColor)) args.Graphics.FillRectangle(background, content);
				Color foreground = HasLightBackground(button) ? Color.DarkSlateGray : MutedText;
				TextRenderer.DrawText(args.Graphics, button.Text, button.Font, content, foreground,
					TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
			}

			private static void PaintCheckBox(object sender, PaintEventArgs args)
			{
				var box = (CheckBox)sender;
				if(box.Appearance != Appearance.Normal || box.Image != null || box.BackgroundImage != null ||
					box.CheckAlign != ContentAlignment.MiddleLeft || box.TextAlign != ContentAlignment.MiddleLeft) return;
				Size glyphSize = CheckBoxRenderer.GetGlyphSize(args.Graphics, System.Windows.Forms.VisualStyles.CheckBoxState.UncheckedNormal);
				bool rtl = box.RightToLeft == RightToLeft.Yes;
				int left = rtl ? box.ClientSize.Width - box.Padding.Right - glyphSize.Width - 1 : box.Padding.Left + 1;
				var glyph = new Rectangle(left, (box.ClientSize.Height - glyphSize.Height) / 2, glyphSize.Width, glyphSize.Height);
				var content = rtl
					? Rectangle.FromLTRB(box.Padding.Left, 0, glyph.Left - 3, box.ClientSize.Height)
					: Rectangle.FromLTRB(glyph.Right + 3, 0, box.ClientSize.Width - box.Padding.Right, box.ClientSize.Height);

				Color foreground = box.Enabled ? box.ForeColor : MutedText;
				using(var background = new SolidBrush(box.BackColor))
					args.Graphics.FillRectangle(background, box.ClientRectangle);

				DrawCheckGlyph(args.Graphics, glyph, box.CheckState, box.Enabled, foreground);
				if(content.Width <= 0) return;
				TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
				if(rtl) flags |= TextFormatFlags.RightToLeft | TextFormatFlags.Right;
				if(!box.UseMnemonic) flags |= TextFormatFlags.NoPrefix;
				TextRenderer.DrawText(args.Graphics, box.Text, box.Font, content, foreground, flags);
				if(box.Focused) ControlPaint.DrawFocusRectangle(args.Graphics, content, foreground, box.BackColor);
			}

			private static void DrawCheckGlyph(Graphics graphics, Rectangle glyph, CheckState state, bool enabled, Color foreground)
			{
				using(var fill = new SolidBrush(state != CheckState.Unchecked && enabled ? Selection : Field))
				using(var edge = new Pen(Border))
				{
					graphics.FillRectangle(fill, glyph);
					graphics.DrawRectangle(edge, glyph.Left, glyph.Top, glyph.Width - 1, glyph.Height - 1);
				}

				if(state == CheckState.Unchecked) return;
				int x = glyph.Left, y = glyph.Top, w = glyph.Width, h = glyph.Height;
				using(var mark = new Pen(foreground, Math.Max(1, w / 8)))
				{
					if(state == CheckState.Indeterminate)
						graphics.DrawLine(mark, x + w / 4, y + h / 2, x + w * 3 / 4, y + h / 2);
					else
						graphics.DrawLines(mark, new[]
						{
							new Point(x + w / 4, y + h / 2),
							new Point(x + w * 2 / 5, y + h * 2 / 3),
							new Point(x + w * 3 / 4, y + h / 3)
						});
				}
			}

			private static void PrepareListRow(object sender, DrawListViewItemEventArgs args)
			{
				var list = (ListView)sender;
				args.DrawDefault = list.StateImageList != null || list.VirtualMode || list.LabelEdit ||
					list.RightToLeft == RightToLeft.Yes;
				if(args.DrawDefault || list.View == View.Details) return;

				args.DrawDefault = list.View != View.List || list.CheckBoxes || list.SmallImageList != null;
				if(args.DrawDefault) return;

				bool selected = args.Item.Selected && (!list.HideSelection || list.Focused);
				Color background = selected ? Selection : DarkBackground(list, args.Item.BackColor, true);
				Color foreground = list.Enabled ? DarkText(args.Item.ForeColor) : MutedText;
				using(var brush = new SolidBrush(background)) args.Graphics.FillRectangle(brush, args.Bounds);
				TextRenderer.DrawText(args.Graphics, args.Item.Text, args.Item.Font, Rectangle.Inflate(args.Bounds, -3, 0),
					foreground, TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter |
					TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
				if(list.Focused && args.Item.Focused)
					ControlPaint.DrawFocusRectangle(args.Graphics, Rectangle.Inflate(args.Bounds, -1, -1), foreground, background);
			}

			private static void DrawListCell(object sender, DrawListViewSubItemEventArgs args)
			{
				var list = (ListView)sender;
				bool selected = args.Item.Selected && (!list.HideSelection || list.Focused);
				bool first = args.ColumnIndex == 0;
				var cell = args.Bounds;
				if(first) cell.Width = Math.Min(cell.Width, args.Header.Width);
				if(cell.Width <= 0) return;

				Color originalBackground = args.Item.UseItemStyleForSubItems ? args.Item.BackColor : args.SubItem.BackColor;
				Color background = selected && (list.FullRowSelect || first) ? Selection
					: DarkBackground(list, originalBackground, true);
				Color foreground = list.Enabled ? DarkText(args.Item.UseItemStyleForSubItems ? args.Item.ForeColor : args.SubItem.ForeColor) : MutedText;
				using(var brush = new SolidBrush(background)) args.Graphics.FillRectangle(brush, cell);

				var textBounds = Rectangle.Inflate(cell, -3, 0);
				if(first && list.CheckBoxes)
				{
					Size size = CheckBoxRenderer.GetGlyphSize(args.Graphics, System.Windows.Forms.VisualStyles.CheckBoxState.UncheckedNormal);
					var glyph = new Rectangle(textBounds.Left, cell.Top + (cell.Height - size.Height) / 2, size.Width, size.Height);
					var clip = args.Graphics.Save();
					args.Graphics.SetClip(cell, CombineMode.Intersect);
					DrawCheckGlyph(args.Graphics, glyph, args.Item.Checked ? CheckState.Checked : CheckState.Unchecked, list.Enabled, foreground);
					args.Graphics.Restore(clip);
					textBounds = Rectangle.FromLTRB(glyph.Right + 3, textBounds.Top, textBounds.Right, textBounds.Bottom);
				}
				if(first && list.SmallImageList != null && args.Item.ImageIndex >= 0 && args.Item.ImageIndex < list.SmallImageList.Images.Count)
				{
					Size size = list.SmallImageList.ImageSize;
					int x = textBounds.Left + args.Item.IndentCount * size.Width;
					var clip = args.Graphics.Save();
					args.Graphics.SetClip(cell, CombineMode.Intersect);
					list.SmallImageList.Draw(args.Graphics, x, cell.Top + (cell.Height - size.Height) / 2, args.Item.ImageIndex);
					args.Graphics.Restore(clip);
					textBounds = Rectangle.FromLTRB(x + size.Width + 3, textBounds.Top, textBounds.Right, textBounds.Bottom);
				}
				if(textBounds.Width > 0)
				{
					TextRenderer.DrawText(args.Graphics, args.SubItem.Text,
						args.Item.UseItemStyleForSubItems ? args.Item.Font : args.SubItem.Font,
						textBounds, foreground, ListAlignment(args.Header.TextAlign) | TextFormatFlags.SingleLine |
						TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
				}
				if(first && list.Focused && args.Item.Focused)
					ControlPaint.DrawFocusRectangle(args.Graphics, Rectangle.Inflate(cell, -1, -1), foreground, background);
			}

			private static TextFormatFlags ListAlignment(HorizontalAlignment alignment)
			{
				if(alignment == HorizontalAlignment.Center) return TextFormatFlags.HorizontalCenter;
				if(alignment == HorizontalAlignment.Right) return TextFormatFlags.Right;
				return TextFormatFlags.Left;
			}

			private static void DrawListHeader(object sender, DrawListViewColumnHeaderEventArgs args)
			{
				using(var background = new SolidBrush(Surface)) args.Graphics.FillRectangle(background, args.Bounds);
				using(var separator = new Pen(Border))
					args.Graphics.DrawLine(separator, args.Bounds.Right - 1, args.Bounds.Top, args.Bounds.Right - 1, args.Bounds.Bottom);
				var bounds = Rectangle.Inflate(args.Bounds, -6, 0);
				TextRenderer.DrawText(args.Graphics, args.Header.Text, args.Font, bounds, Text,
					ListAlignment(args.Header.TextAlign) | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
			}

			private void ApplyNativeTheme()
			{
				if(!HasNativeTheme || !control.IsHandleCreated || Environment.OSVersion.Platform != PlatformID.Win32NT) return;
				SetWindowTheme(control.Handle, IsDark ? "DarkMode_Explorer" : null, null);
				if(control is ListView)
				{
					const int getListViewHeader = 0x101f;
					IntPtr header = SendMessage(control.Handle, getListViewHeader, IntPtr.Zero, IntPtr.Zero);
					if(header != IntPtr.Zero) SetWindowTheme(header, IsDark ? "DarkMode_ItemsView" : null, null);
				}
			}

			private void CaptureBackground()
			{
				localBack = backProperty?.ShouldSerializeValue(control) == true;
				back = control.BackColor;
			}

			private void CaptureForeground()
			{
				localFore = foreProperty?.ShouldSerializeValue(control) == true;
				fore = control.ForeColor;
			}

			private static bool HasLightBackground(Button button) => button.BackColor.GetBrightness() >= 0.65f;

			private void ApplyForeground()
			{
				control.ForeColor = control is Button button && HasLightBackground(button)
					? Color.Black : localFore ? DarkText(fore) : Text;
			}

			private void ApplyColors()
			{
				control.BackColor = DarkBackground(control, back, localBack);
				ApplyForeground();
				if(control is Button button)
				{
					bool light = HasLightBackground(button);
					button.FlatAppearance.MouseOverBackColor = light ? ControlPaint.Light(button.BackColor, 0.15f) : Hover;
					button.FlatAppearance.MouseDownBackColor = light ? ControlPaint.Dark(button.BackColor, 0.1f) : Selection;
				}
			}

			private void BackColorChanged(object sender, EventArgs args)
			{
				if(!IsDark || !applied || applying) return;
				CaptureBackground();
				applying = true;
				try { ApplyColors(); }
				finally { applying = false; }
			}

			private void ForeColorChanged(object sender, EventArgs args)
			{
				if(!IsDark || !applied || applying) return;
				CaptureForeground();
				applying = true;
				try { ApplyForeground(); }
				finally { applying = false; }
			}
		}

		private sealed class DarkToolStripRenderer : ToolStripProfessionalRenderer
		{
			private readonly Image[,] statusImages =
			{
				{
					CreateStatusImage(Color.FromArgb(95, 185, 105)),
					CreateStatusImage(Color.FromArgb(227, 180, 69)),
					CreateStatusImage(Color.FromArgb(229, 94, 91))
				},
				{
					CreateStatusImage(Color.FromArgb(56, 125, 63)),
					CreateStatusImage(Color.FromArgb(155, 122, 49)),
					CreateStatusImage(Color.FromArgb(156, 61, 59))
				}
			};

			internal DarkToolStripRenderer() : base(new DarkToolStripColors()) { RoundedEdges = false; }

			private static Bitmap CreateStatusImage(Color fill)
			{
				var bitmap = new Bitmap(16, 16);
				using(var graphics = Graphics.FromImage(bitmap))
				using(var brush = new SolidBrush(fill))
				using(var outline = new GraphicsPath())
				{
					graphics.SmoothingMode = SmoothingMode.AntiAlias;
					outline.AddArc(1, 1, 6, 6, 180, 90);
					outline.AddArc(8, 1, 6, 6, 270, 90);
					outline.AddArc(8, 8, 6, 6, 0, 90);
					outline.AddArc(1, 8, 6, 6, 90, 90);
					outline.CloseFigure();
					graphics.FillPath(brush, outline);
				}
				return bitmap;
			}

			protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs args)
			{
				if(args.Item is ToolStripStatusLabel && args.Item.Image != null && General.MainWindow != null)
				{
					Image[,] originals = General.MainWindow.STATUS_IMAGES;
					for(int flash = 0; flash < statusImages.GetLength(0); flash++)
					{
						for(int state = 0; state < statusImages.GetLength(1); state++)
						{
							if(!ReferenceEquals(args.Item.Image, originals[flash, state])) continue;
							base.OnRenderItemImage(new ToolStripItemImageRenderEventArgs(args.Graphics, args.Item,
								statusImages[flash, state], args.ImageRectangle));
							return;
						}
					}
				}
				base.OnRenderItemImage(args);
			}

			protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs args)
			{
				Size size = args.Item.Size;
				using(var background = new SolidBrush(args.ToolStrip is ToolStripDropDown ? Surface : args.ToolStrip.BackColor))
					args.Graphics.FillRectangle(background, 0, 0, size.Width, size.Height);
				using(var line = new Pen(Border))
				{
					if(args.Vertical) args.Graphics.DrawLine(line, size.Width / 2, 2, size.Width / 2, size.Height - 3);
					else args.Graphics.DrawLine(line, 2, size.Height / 2, size.Width - 3, size.Height / 2);
				}
			}

			protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs args)
			{
				var button = (ToolStripButton)args.Item;
				if(!button.Checked && !button.Pressed && !button.Selected) return;
				var bounds = new Rectangle(0, 0, button.Width - 1, button.Height - 1);
				using(var background = new SolidBrush(button.Checked || button.Pressed ? Selection : Hover))
				using(var edge = new Pen(Border))
				{
					args.Graphics.FillRectangle(background, bounds);
					args.Graphics.DrawRectangle(edge, bounds);
				}
			}

			protected override void OnRenderOverflowButtonBackground(ToolStripItemRenderEventArgs args)
			{
				var bounds = new Rectangle(Point.Empty, args.Item.Size);
				using(var background = new SolidBrush(args.Item.Selected ? Hover : Surface))
					args.Graphics.FillRectangle(background, bounds);
				ArrowDirection direction = args.ToolStrip.Orientation == Orientation.Vertical ? ArrowDirection.Right : ArrowDirection.Down;
				OnRenderArrow(new ToolStripArrowRenderEventArgs(args.Graphics, args.Item, bounds, Text, direction));
			}

			protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs args)
			{
				Size size = args.ToolStrip.Size;
				using(var pen = new Pen(Border))
				{
					if(args.ToolStrip is ToolStripDropDown)
						args.Graphics.DrawRectangle(pen, 0, 0, size.Width - 1, size.Height - 1);
					else if(args.ToolStrip is StatusStrip)
						args.Graphics.DrawLine(pen, 0, 0, size.Width - 1, 0);
					else if(!(args.ToolStrip is MenuStrip))
					{
						args.Graphics.DrawLine(pen, size.Width - 1, 0, size.Width - 1, size.Height - 1);
						args.Graphics.DrawLine(pen, 0, size.Height - 1, size.Width - 1, size.Height - 1);
					}
				}
			}

			protected override void OnRenderStatusStripSizingGrip(ToolStripRenderEventArgs args)
			{
				var status = (StatusStrip)args.ToolStrip;
				Rectangle bounds = status.SizeGripBounds;
				bool rtl = status.RightToLeft == RightToLeft.Yes;
				using(var pen = new Pen(Border))
				{
					for(int length = 3; length <= Math.Min(9, Math.Min(bounds.Width, bounds.Height)); length += 3)
					{
						int x = rtl ? bounds.Left + 2 : bounds.Right - 3;
						int y = bounds.Bottom - 3;
						args.Graphics.DrawLine(pen, x + (rtl ? length : -length), y, x, y - length);
					}
				}
			}

			protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs args)
			{
				args.TextColor = args.Item.Enabled ? DarkText(args.TextColor) : MutedText;
				base.OnRenderItemText(args);
			}

			protected override void OnRenderArrow(ToolStripArrowRenderEventArgs args)
			{
				args.ArrowColor = args.Item.Enabled ? Text : MutedText;
				base.OnRenderArrow(args);
			}
		}

		private sealed class DarkToolStripColors : ProfessionalColorTable
		{
			public override Color MenuBorder => Border;
			public override Color MenuItemBorder => Border;
			public override Color ToolStripBorder => Border;
			public override Color SeparatorDark => Border;
			public override Color SeparatorLight => Surface;
			public override Color ToolStripDropDownBackground => Surface;
			public override Color ToolStripGradientBegin => Surface;
			public override Color ToolStripGradientMiddle => Surface;
			public override Color ToolStripGradientEnd => Surface;
			public override Color MenuStripGradientBegin => Window;
			public override Color MenuStripGradientEnd => Window;
			public override Color StatusStripGradientBegin => Surface;
			public override Color StatusStripGradientEnd => Surface;
			public override Color ImageMarginGradientBegin => Window;
			public override Color ImageMarginGradientMiddle => Window;
			public override Color ImageMarginGradientEnd => Window;
			public override Color MenuItemSelected => Hover;
			public override Color MenuItemSelectedGradientBegin => Hover;
			public override Color MenuItemSelectedGradientEnd => Hover;
			public override Color MenuItemPressedGradientBegin => Surface;
			public override Color MenuItemPressedGradientMiddle => Surface;
			public override Color MenuItemPressedGradientEnd => Surface;
			public override Color ButtonSelectedHighlight => Hover;
			public override Color ButtonSelectedBorder => Border;
			public override Color ButtonSelectedHighlightBorder => Border;
			public override Color ButtonCheckedHighlightBorder => Border;
			public override Color ButtonPressedBorder => Border;
			public override Color ButtonPressedHighlightBorder => Border;
			public override Color ButtonSelectedGradientBegin => Hover;
			public override Color ButtonSelectedGradientMiddle => Hover;
			public override Color ButtonSelectedGradientEnd => Hover;
			public override Color ButtonCheckedGradientBegin => Selection;
			public override Color ButtonCheckedGradientMiddle => Selection;
			public override Color ButtonCheckedGradientEnd => Selection;
			public override Color ButtonPressedGradientBegin => Selection;
			public override Color ButtonPressedGradientMiddle => Selection;
			public override Color ButtonPressedGradientEnd => Selection;
			public override Color CheckBackground => Selection;
			public override Color CheckSelectedBackground => Selection;
			public override Color CheckPressedBackground => Selection;
		}
	}

	public class ThemedForm : Form
	{
		internal bool SuppressWindowTransitions { get; set; }
		protected virtual bool PaintBeforeShowing => TopLevel && EditorAppearance.IsDark;
		protected virtual double OpacityAfterPaint => Opacity;

		internal virtual void RefreshThemeColors() { }

		protected override void SetVisibleCore(bool value)
		{
			if(!value || Visible || LicenseManager.UsageMode == LicenseUsageMode.Designtime)
			{
				base.SetVisibleCore(value);
				return;
			}

			if(General.Settings != null && !General.IsBatchMapCheck) EditorAppearance.Refresh();
			EditorAppearance.Apply(this);
			RefreshThemeColors();

			double opacity = OpacityAfterPaint;
			if(!PaintBeforeShowing || opacity <= 0.0)
			{
				base.SetVisibleCore(true);
				return;
			}

			Opacity = 0.0;
			try
			{
				base.SetVisibleCore(true);
				if(!IsDisposed && Visible)
				{
					EditorAppearance.ApplyCaption(this);
					DarkControlChrome.RepaintWindow(this, invalidateAll: false);
				}
			}
			finally
			{
				if(!IsDisposed)
				{
					Opacity = opacity;
					if(Visible) EditorAppearance.ApplyCaption(this);
				}
			}
		}

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);
			if(LicenseManager.UsageMode == LicenseUsageMode.Designtime) return;
			EditorAppearance.ApplyCaption(this);
		}
	}
}
