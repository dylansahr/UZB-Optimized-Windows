using System.Drawing;
using System.Windows.Forms;

namespace CodeImp.DoomBuilder.ThreeDFloorMode
{
	public partial class ThreeDFloorHelperTooltipElementControl : UserControl
	{
		private bool highlighted;

		public bool Highlighted { get { return highlighted; } set { highlighted = value; } }

		public ThreeDFloorHelperTooltipElementControl()
		{
			highlighted = false;

			InitializeComponent();
		}

		private void ThreeDFloorHelperTooltipElementControl_Paint(object sender, PaintEventArgs e)
		{
			Color c = Color.FromArgb(0, 192, 0);

			ControlPaint.DrawBorder(
				e.Graphics,
				this.ClientRectangle,
				c,
				5,
				highlighted ? ButtonBorderStyle.Solid : ButtonBorderStyle.None,
				c,
				0,
				ButtonBorderStyle.None,
				c,
				0,
				ButtonBorderStyle.None,
				c,
				0,
				ButtonBorderStyle.None
			);
		}
	}
}
