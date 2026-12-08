using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Controls;

namespace CodeImp.DoomBuilder.Windows
{
	internal sealed class DarkControlChrome : NativeWindow
	{
		private static readonly int listViewGroupInfoSize =
			Marshal.OffsetOf<ListViewGroupInfo>(nameof(ListViewGroupInfo.Alignment)).ToInt32() + sizeof(uint);

		private readonly Control control;
		private readonly bool paintFrame;
		private readonly bool paintClient;

		internal static bool Supports(Control control) =>
			Environment.OSVersion.Platform == PlatformID.Win32NT && (HasBorder(control) || HasClientChrome(control));

		private static bool HasBorder(Control control) =>
			(control is Panel panel && panel.BorderStyle != BorderStyle.None) ||
			(control is UserControl user && user.BorderStyle != BorderStyle.None) ||
			(control is ListView list && list.BorderStyle != BorderStyle.None) ||
			(control is ListBox listBox && listBox.BorderStyle != BorderStyle.None) ||
			(control is DataGridView grid && grid.BorderStyle != BorderStyle.None) ||
			(control is TreeView tree && tree.BorderStyle != BorderStyle.None) ||
			(control is TextBoxBase text && text.BorderStyle != BorderStyle.None) ||
			(control is PictureBox picture && picture.BorderStyle != BorderStyle.None) ||
			(control is ToastControl toast && toast.BorderStyle != BorderStyle.None);

		private static bool HasClientChrome(Control control) =>
			(control is ListView list && (list.HeaderStyle == ColumnHeaderStyle.None || list.ShowGroups)) ||
			(control is TabControl tabs && tabs.GetType() == typeof(TabControl) &&
				tabs.DrawMode == TabDrawMode.Normal && tabs.Alignment == TabAlignment.Top) ||
			control is ComboBox || control is ProgressBar ||
			(control is TrackBar track && track.TickStyle == TickStyle.None) ||
			(control is DataGridView grid && grid.BorderStyle != BorderStyle.None) ||
			(control.Parent is UpDownBase && control.GetType().DeclaringType == typeof(UpDownBase) && !(control is TextBoxBase)) ||
			(control is VScrollBar && (control.Parent is ButtonsNumericTextbox ||
				control.Parent is ArgumentBox || control.Parent is TagSelector || control.Parent is TagsSelector));

		internal DarkControlChrome(Control control)
		{
			this.control = control;
			paintFrame = HasBorder(control);
			paintClient = HasClientChrome(control);
			control.HandleCreated += HandleCreated;
			if(control.IsHandleCreated) HandleCreated(control, EventArgs.Empty);
		}

		internal static void RepaintWindow(Form form, bool invalidateAll = true)
		{
			const uint invalidate = 0x0001;
			const uint allChildren = 0x0080;
			const uint updateNow = 0x0100;
			const uint frame = 0x0400;
			uint flags = allChildren | updateNow;
			if(invalidateAll) flags |= invalidate | frame;
			if(Environment.OSVersion.Platform == PlatformID.Win32NT && form.IsHandleCreated &&
				RedrawWindow(form.Handle, IntPtr.Zero, IntPtr.Zero, flags))
				return;

			if(invalidateAll) form.Refresh();
			else form.Update();
		}

		private void HandleCreated(object sender, EventArgs args)
		{
			AssignHandle(control.Handle);
			if(paintFrame) InvalidateFrame(Handle);
		}

		private static void InvalidateFrame(IntPtr handle)
		{
			const uint invalidate = 0x0001;
			const uint frame = 0x0400;
			RedrawWindow(handle, IntPtr.Zero, IntPtr.Zero, invalidate | frame);
		}

		protected override void WndProc(ref Message message)
		{
			const int paint = 0x000f;
			const int eraseBackground = 0x0014;
			const int nonClientPaint = 0x0085;
			const int print = 0x0317;
			const int printClient = 0x0318;
			const int printNonClient = 0x0002;
			const int timer = 0x0113;
			const int reflectedNotify = 0x204e;
			if(message.Msg == reflectedNotify && EditorAppearance.IsDark && control is ListView groups &&
				groups.ShowGroups && groups.Groups.Count > 0 && PaintListGroupNotification(ref message, groups)) return;

			if(paintClient && message.Msg == eraseBackground && message.WParam != IntPtr.Zero && EditorAppearance.IsDark &&
				(control is ComboBox || control is TabControl || control is ProgressBar))
			{
				using(var graphics = Graphics.FromHdc(message.WParam))
				using(var fill = new SolidBrush(control is TabControl ? EditorAppearance.Surface : EditorAppearance.Field))
					graphics.FillRectangle(fill, control.ClientRectangle);
				message.Result = new IntPtr(1);
				return;
			}

			base.WndProc(ref message);
			if(Handle == IntPtr.Zero || !EditorAppearance.IsDark) return;

			if(paintFrame && message.Msg == nonClientPaint)
			{
				IntPtr dc = GetWindowDC(Handle);
				if(dc == IntPtr.Zero) return;
				try { PaintFrame(dc); }
				finally { ReleaseDC(Handle, dc); }
			}
			else if(paintFrame && message.Msg == print && message.WParam != IntPtr.Zero &&
				(message.LParam.ToInt64() & printNonClient) != 0)
				PaintFrame(message.WParam);
			else if(paintClient && message.Msg == printClient && message.WParam != IntPtr.Zero && NeedsClientPaint())
				PaintClient(message.WParam);
			else if(paintClient && (message.Msg == paint ||
				(message.Msg == timer && control is ProgressBar progress && progress.Style == ProgressBarStyle.Marquee)) &&
				NeedsClientPaint())
			{
				IntPtr dc = GetDC(Handle);
				if(dc == IntPtr.Zero) return;
				try { PaintClient(dc); }
				finally { ReleaseDC(Handle, dc); }
			}
		}

		private bool NeedsClientPaint()
		{
			return !(control is ListView list)
				|| (list.HeaderStyle == ColumnHeaderStyle.None && !list.Enabled && list.Items.Count == 0);
		}

		private bool PaintListGroupNotification(ref Message message, ListView list)
		{
			const int customDraw = -12;
			const int prePaint = 1;
			const int postPaint = 2;
			const long notifyPostPaint = 0x10;
			if(message.LParam == IntPtr.Zero) return false;
			var header = Marshal.PtrToStructure<NotificationHeader>(message.LParam);
			if(header.Code != customDraw || header.Source != Handle) return false;
			var draw = Marshal.PtrToStructure<CustomDraw>(message.LParam);
			if(draw.Stage == prePaint)
			{
				base.WndProc(ref message);
				message.Result = new IntPtr(message.Result.ToInt64() | notifyPostPaint);
				return true;
			}
			if(draw.Stage != postPaint || draw.DeviceContext == IntPtr.Zero) return false;

			base.WndProc(ref message);
			using(var graphics = Graphics.FromHdc(draw.DeviceContext)) PaintListGroups(graphics, list);
			return true;
		}

		private void PaintFrame(IntPtr dc)
		{
			var info = new WindowInformation { Size = Marshal.SizeOf(typeof(WindowInformation)) };
			if(!GetWindowInfo(Handle, ref info)) return;
			var window = info.Window.Bounds;
			var client = info.Client.Bounds;
			int x = Math.Max(info.BorderWidth, Math.Min(client.Left - window.Left, window.Right - client.Right));
			int y = Math.Max(info.BorderHeight, Math.Min(client.Top - window.Top, window.Bottom - client.Bottom));
			if(window.Width <= 2 * x || window.Height <= 2 * y) return;

			using(var graphics = Graphics.FromHdc(dc))
			using(var brush = new SolidBrush(control is RenderTargetControl ? EditorAppearance.Surface : EditorAppearance.Border))
			{
				graphics.FillRectangle(brush, 0, 0, window.Width, y);
				graphics.FillRectangle(brush, 0, window.Height - y, window.Width, y);
				graphics.FillRectangle(brush, 0, y, x, window.Height - 2 * y);
				graphics.FillRectangle(brush, window.Width - x, y, x, window.Height - 2 * y);
			}
		}

		private void PaintClient(IntPtr dc)
		{
			using(var graphics = Graphics.FromHdc(dc))
			{
				if(control is TabControl tabs) PaintTabs(graphics, tabs);
				else if(control is ComboBox combo) PaintComboBox(graphics, combo);
				else if(control is ProgressBar progress) PaintProgress(graphics, progress);
				else if(control is TrackBar) PaintTrackChannel(graphics);
				else if(control is DataGridView grid) PaintGridBorder(graphics, grid);
				else if(control is ListView list)
				{
					using(var background = new SolidBrush(list.BackColor))
						graphics.FillRectangle(background, list.ClientRectangle);
				}
				else PaintStepper(graphics);
			}
		}

		private static void PaintTabs(Graphics graphics, TabControl tabs)
		{
			graphics.ExcludeClip(tabs.DisplayRectangle);
			using(var margin = new SolidBrush(EditorAppearance.Surface)) graphics.FillRectangle(margin, tabs.ClientRectangle);
			for(int i = 0; i < tabs.TabCount; i++)
				if(i != tabs.SelectedIndex) PaintTab(graphics, tabs, i);
			if(tabs.SelectedIndex >= 0) PaintTab(graphics, tabs, tabs.SelectedIndex);
		}

		private static void PaintTab(Graphics graphics, TabControl tabs, int index)
		{
			Rectangle bounds = Rectangle.Inflate(tabs.GetTabRect(index), -1, -1);
			if(bounds.Width <= 0 || bounds.Height <= 0) return;
			TabPage page = tabs.TabPages[index];
			bool selected = index == tabs.SelectedIndex;
			Color fill = selected ? EditorAppearance.Selection : EditorAppearance.Field;
			using(var background = new SolidBrush(fill)) graphics.FillRectangle(background, bounds);
			if(selected && tabs.Focused)
				ControlPaint.DrawFocusRectangle(graphics, Rectangle.Inflate(bounds, -2, -2), EditorAppearance.Text, fill);

			if(tabs.ImageList != null && page.ImageIndex >= 0 && page.ImageIndex < tabs.ImageList.Images.Count)
			{
				Size imageSize = tabs.ImageList.ImageSize;
				int textWidth = TextRenderer.MeasureText(graphics, page.Text, tabs.Font).Width;
				int x = bounds.Left + Math.Max(3, (bounds.Width - imageSize.Width - textWidth - 3) / 2);
				tabs.ImageList.Draw(graphics, x, bounds.Top + (bounds.Height - imageSize.Height) / 2, page.ImageIndex);
				bounds = Rectangle.FromLTRB(x + imageSize.Width + 3, bounds.Top, bounds.Right, bounds.Bottom);
			}
			TextRenderer.DrawText(graphics, page.Text, tabs.Font, bounds,
				tabs.Enabled ? EditorAppearance.Text : EditorAppearance.MutedText,
				TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
				TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
		}

		private static void PaintComboBox(Graphics graphics, ComboBox combo)
		{
			var info = new ComboBoxInformation { Size = Marshal.SizeOf(typeof(ComboBoxInformation)) };
			if(!GetComboBoxInfo(combo.Handle, ref info)) return;
			Rectangle bounds = combo.ClientRectangle;
			if(combo.DropDownStyle == ComboBoxStyle.Simple)
			{
				bounds.Height = Math.Min(bounds.Height, combo.PreferredHeight);
				var clip = graphics.Save();
				graphics.ExcludeClip(info.Item.Bounds);
				using(var background = new SolidBrush(EditorAppearance.Field)) graphics.FillRectangle(background, bounds);
				graphics.Restore(clip);
				using(var edge = new Pen(combo.Focused ? EditorAppearance.Link : EditorAppearance.Border))
					graphics.DrawRectangle(edge, bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);
				return;
			}
			Rectangle button = Rectangle.Intersect(info.Button.Bounds, bounds);
			if(button.Width <= 0 || button.Height <= 0) return;
			int dividerWidth = Math.Max(1, SystemInformation.Border3DSize.Width);
			button = Rectangle.FromLTRB(Math.Max(0, button.Left - dividerWidth), button.Top, button.Right, button.Bottom);
			Color fill = combo.DroppedDown ? EditorAppearance.Selection : EditorAppearance.Field;
			Color arrow = combo.Enabled ? EditorAppearance.Text : EditorAppearance.MutedText;
			if(!combo.Enabled && combo.DropDownStyle == ComboBoxStyle.DropDownList)
			{
				using(var background = new SolidBrush(EditorAppearance.Field))
					graphics.FillRectangle(background, combo.ClientRectangle);
				TextRenderer.DrawText(graphics, combo.Text, combo.Font, info.Item.Bounds, arrow,
					TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
			}
			using(var background = new SolidBrush(fill)) graphics.FillRectangle(background, button);
			DrawArrow(graphics, button, arrow, false);
			using(var border = new Pen(combo.Focused ? EditorAppearance.Link : EditorAppearance.Border))
			{
				graphics.DrawRectangle(border, bounds.Left, bounds.Top, bounds.Width - 1, bounds.Height - 1);
				graphics.DrawLine(border, button.Left, button.Top, button.Left, button.Bottom - 1);
			}
		}

		private static void PaintGridBorder(Graphics graphics, DataGridView grid)
		{
			Rectangle bounds = grid.ClientRectangle;
			int thickness = grid.BorderStyle == BorderStyle.Fixed3D ? 2 : 1;
			using(var edge = new Pen(EditorAppearance.Border))
			{
				for(int i = 0; i < thickness && bounds.Width > 0 && bounds.Height > 0; i++)
				{
					graphics.DrawRectangle(edge, bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);
					bounds.Inflate(-1, -1);
				}
			}
		}

		private static void PaintProgress(Graphics graphics, ProgressBar progress)
		{
			Rectangle bounds = progress.ClientRectangle;
			if(bounds.Width < 3 || bounds.Height < 3) return;
			using(var edge = new Pen(EditorAppearance.Border))
			using(var track = new SolidBrush(EditorAppearance.Field))
			using(var fill = new SolidBrush(Color.FromArgb(43, 124, 62)))
			{
				graphics.FillRectangle(track, bounds);
				graphics.DrawRectangle(edge, bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);
				Rectangle bar = Rectangle.Inflate(bounds, -1, -1);
				if(progress.Style == ProgressBarStyle.Marquee)
				{
					if(progress.MarqueeAnimationSpeed <= 0) return;
					int width = Math.Max(1, bar.Width / 3);
					long frame = (uint)Environment.TickCount % (12L * progress.MarqueeAnimationSpeed);
					int left = bar.Left - width + (int)(frame * (bar.Width + width) / (12L * progress.MarqueeAnimationSpeed));
					bar.Intersect(new Rectangle(left, bar.Top, width, bar.Height));
				}
				else
				{
					long range = Math.Max(1L, (long)progress.Maximum - progress.Minimum);
					bar.Width = (int)(bar.Width * ((long)progress.Value - progress.Minimum) / range);
				}
				if(bar.Width > 0) graphics.FillRectangle(fill, bar);
			}
		}

		private static void PaintListGroups(Graphics graphics, ListView list)
		{
			const int getGroupRect = 0x1062;
			const int getGroupByIndex = 0x1099;
			const int getHeader = 0x101f;
			const int headerRect = 1;
			const int groupId = 0x10;
			Rectangle client = list.ClientRectangle;
			IntPtr header = SendMessage(list.Handle, getHeader, IntPtr.Zero, IntPtr.Zero);
			if(header != IntPtr.Zero && GetClientRect(header, out NativeRectangle headerBounds))
				client = Rectangle.FromLTRB(client.Left, client.Top + headerBounds.Bounds.Height, client.Right, client.Bottom);
			graphics.SetClip(client, CombineMode.Intersect);
			Color foreground = list.Enabled ? EditorAppearance.Text : EditorAppearance.MutedText;
			using(var background = new SolidBrush(EditorAppearance.Surface))
			using(var divider = new Pen(EditorAppearance.Border))
			{
				for(int i = 0; i < list.Groups.Count; i++)
				{
					var group = new ListViewGroupInfo { Size = listViewGroupInfoSize, Mask = groupId };
					var rect = new NativeRectangle { Top = headerRect };
					if(SendMessage(list.Handle, getGroupByIndex, new IntPtr(i), ref group) == IntPtr.Zero ||
						SendMessage(list.Handle, getGroupRect, new IntPtr(group.Id), ref rect) == IntPtr.Zero) continue;
					Rectangle bounds = rect.Bounds;
					if(bounds.Top >= client.Bottom) break;
					if(bounds.Width <= 0 || bounds.Height <= 0 || !client.IntersectsWith(bounds)) continue;
					graphics.FillRectangle(background, bounds);
					graphics.DrawLine(divider, bounds.Left, bounds.Bottom - 1, bounds.Right - 1, bounds.Bottom - 1);
					ListViewGroup current = list.Groups[i];
					TextFormatFlags alignment = current.HeaderAlignment == HorizontalAlignment.Right ? TextFormatFlags.Right
						: current.HeaderAlignment == HorizontalAlignment.Center ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left;
					TextRenderer.DrawText(graphics, current.Header, list.Font, Rectangle.Inflate(bounds, -6, 0), foreground,
						alignment | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
						TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsClipping);
				}
			}
		}

		private void PaintTrackChannel(Graphics graphics)
		{
			const int getThumbRect = 0x0419;
			const int getChannelRect = 0x041a;
			NativeRectangle channel = default;
			NativeRectangle thumb = default;
			SendMessage(Handle, getChannelRect, IntPtr.Zero, ref channel);
			SendMessage(Handle, getThumbRect, IntPtr.Zero, ref thumb);
			graphics.ExcludeClip(thumb.Bounds);
			using(var brush = new SolidBrush(EditorAppearance.Border))
				graphics.FillRectangle(brush, channel.Bounds);
		}

		private void PaintStepper(Graphics graphics)
		{
			Rectangle bounds = control.ClientRectangle;
			if(bounds.Width < 2 || bounds.Height < 4) return;
			int middle = bounds.Height / 2;
			var upper = new Rectangle(bounds.X, bounds.Y, bounds.Width, middle);
			var lower = Rectangle.FromLTRB(bounds.Left, upper.Bottom, bounds.Right, bounds.Bottom);
			Point mouse = control.PointToClient(Control.MousePosition);
			Color arrow = control.Enabled ? EditorAppearance.Text : EditorAppearance.MutedText;
			using(var background = new SolidBrush(EditorAppearance.Field))
			using(var hover = new SolidBrush(EditorAppearance.Hover))
			using(var border = new Pen(EditorAppearance.Border))
			{
				graphics.FillRectangle(background, bounds);
				if(control.Enabled && upper.Contains(mouse)) graphics.FillRectangle(hover, upper);
				if(control.Enabled && lower.Contains(mouse)) graphics.FillRectangle(hover, lower);
				graphics.DrawRectangle(border, bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);
				graphics.DrawLine(border, lower.Left, lower.Top, lower.Right - 1, lower.Top);
			}
			DrawArrow(graphics, upper, arrow, true);
			DrawArrow(graphics, lower, arrow, false);
		}

		private static void DrawArrow(Graphics graphics, Rectangle bounds, Color color, bool up)
		{
			int x = bounds.Left + bounds.Width / 2;
			int y = bounds.Top + bounds.Height / 2;
			int size = Math.Max(2, (int)Math.Round(3 * graphics.DpiX / 96));
			int direction = up ? -1 : 1;
			using(var brush = new SolidBrush(color))
				graphics.FillPolygon(brush, new[]
				{
					new Point(x - size, y - direction),
					new Point(x + size + 1, y - direction),
					new Point(x, y + direction * size)
				});
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct NativeRectangle
		{
			public int Left, Top, Right, Bottom;
			public Rectangle Bounds => Rectangle.FromLTRB(Left, Top, Right, Bottom);
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct WindowInformation
		{
			public int Size;
			public NativeRectangle Window, Client;
			public int Style, ExtendedStyle, State, BorderWidth, BorderHeight;
			public ushort Atom, CreatorVersion;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct ComboBoxInformation
		{
			public int Size;
			public NativeRectangle Item, Button;
			public int ButtonState;
			public IntPtr Combo, Edit, List;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct ListViewGroupInfo
		{
			public int Size, Mask;
			public IntPtr Header;
			public int HeaderCapacity;
			public IntPtr Footer;
			public int FooterCapacity, Id;
			public uint StateMask, State, Alignment;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct NotificationHeader
		{
			public IntPtr Source, Id;
			public int Code;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct CustomDraw
		{
			public NotificationHeader Header;
			public int Stage;
			public IntPtr DeviceContext;
		}

		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr group, ref NativeRectangle rectangle);

		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr group, ref ListViewGroupInfo groupInfo);

		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);

		[DllImport("user32.dll")]
		private static extern bool GetClientRect(IntPtr handle, out NativeRectangle rectangle);

		[DllImport("user32.dll")]
		private static extern bool GetWindowInfo(IntPtr handle, ref WindowInformation info);

		[DllImport("user32.dll")]
		private static extern bool GetComboBoxInfo(IntPtr handle, ref ComboBoxInformation info);

		[DllImport("user32.dll")]
		private static extern bool RedrawWindow(IntPtr handle, IntPtr update, IntPtr region, uint flags);

		[DllImport("user32.dll")]
		private static extern IntPtr GetDC(IntPtr handle);

		[DllImport("user32.dll")]
		private static extern IntPtr GetWindowDC(IntPtr handle);

		[DllImport("user32.dll")]
		private static extern int ReleaseDC(IntPtr handle, IntPtr dc);
	}
}

