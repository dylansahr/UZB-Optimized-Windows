using System.Drawing;
using System.Windows.Forms;


namespace CodeImp.DoomBuilder.Controls
{
    public class TransparentTrackBar : TrackBar
    {
        #region ================== Constructor / Disposer

        public TransparentTrackBar()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
        }

        #endregion

        #region ================== Methods

        protected override void OnCreateControl()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            if (Parent != null)
                BackColor = Parent.BackColor;

            base.OnCreateControl();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (BackColor != Color.Transparent)
                e.Graphics.Clear(BackColor);
        }

        #endregion
    }
}
