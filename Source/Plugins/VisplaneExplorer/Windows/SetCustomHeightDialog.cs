#region ================== Copyright (c) 2021 Derek MacDonald

/*
 * Copyright (c) 2021 Derek MacDonald
 * This program is released under GNU General Public License
 * 
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 * 
 */

#endregion

using System;
using System.Windows.Forms;

namespace CodeImp.DoomBuilder.Plugins.VisplaneExplorer.Windows
{
    public partial class SetCustomHeightDialog : Form
    {
        #region ================== Variables

        private int customheight;

        #endregion

        public SetCustomHeightDialog()
        {
            InitializeComponent();
        }

        #region ================== Properties

        public int CustomHeight { get { return customheight; } set { customheight = value; } }

        #endregion

        private void apply_Clicked(object sender, EventArgs e)
        {
            customheight = input.GetResult(0);

            if(customheight > 32767) customheight = 0;

            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        private void Dialog_Shown(object sender, EventArgs e)
        {
            input.Focus();
            input.SelectAll();
        }
    }
}
