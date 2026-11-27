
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
using System.Drawing;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Rendering;

#endregion

namespace CodeImp.DoomBuilder.Controls
{
	/// <summary>
	/// Abstract control that provides a list of images.
	/// </summary>
	public abstract partial class ImageSelectorControl : UserControl
	{
		#region ================== Variables

		public event EventHandler OnValueChanged;
		
		private MouseButtons button;
		private ImageData image;
		private string previousimagename;
		protected bool multipletextures;
		
		#endregion

		#region ================== Properties
		
		public string TextureName { get { return name.Text; } set { name.Text = value; } }

		[Browsable(false)]
		public bool MultipleTextures { get { return multipletextures; } set { multipletextures = value; } }

		#endregion

		#region ================== Constructor / Destructor

		protected ImageSelectorControl()
		{
			InitializeComponent();
		}
		
		public virtual void Initialize()
		{
			name.MaxLength = General.Map.Config.MaxTextureNameLength;
			if(!General.Map.Options.UseLongTextureNames) this.name.CharacterCasing = CharacterCasing.Upper;
			labelSize.BackColor = Color.FromArgb(196, labelSize.BackColor);
		}
		
		#endregion

		#region ================== Events

		private void ImageSelectorControl_Resize(object sender, EventArgs e)
		{
			preview.Width = this.ClientSize.Width;
			preview.Height = this.ClientSize.Height - name.Height - 4;
			name.Width = this.ClientSize.Width;
			name.Top = this.ClientSize.Height - name.Height;
			togglefullname.Left = preview.Right - togglefullname.Width - 1;
			togglefullname.Top = preview.Bottom - togglefullname.Height - 1;
		}
		
		private void ImageSelectorControl_Layout(object sender, LayoutEventArgs e)
		{
			ImageSelectorControl_Resize(sender, EventArgs.Empty);
		}
		
		private void preview_Click(object sender, EventArgs e)
		{
			imagebox.BackColor = SystemColors.Highlight;
			switch(button)
			{
				case MouseButtons.Right: name.Text = "-"; break;
				case MouseButtons.Left:
					string newname = BrowseImage(name.Text);
					name.CharacterCasing = (IsLongTextureName(newname) ? CharacterCasing.Normal : CharacterCasing.Upper);
					name.Text = newname;
					break;
			}
		}
		
		private void name_TextChanged(object sender, EventArgs e)
		{
			ShowPreview(FindImage(name.Text));

			tooltip.SetToolTip(imagebox, name.Text);
		}
		
		private void preview_MouseDown(object sender, MouseEventArgs e)
		{
			button = e.Button;
			if((button == MouseButtons.Left) || ((button == MouseButtons.Right)))
			{
				imagebox.BackColor = AdjustedColor(SystemColors.Highlight, 0.2f);
			}
		}

		private void preview_MouseLeave(object sender, EventArgs e)
		{
			imagebox.BackColor = SystemColors.AppWorkspace;
			imagebox.Highlighted = false;
		}
		
		private void preview_MouseEnter(object sender, EventArgs e)
		{
			imagebox.BackColor = SystemColors.Highlight;
			imagebox.Highlighted = true;
		}

		private void timer_Tick(object sender, EventArgs e) 
		{
			Refresh();
		}

		private void ImageSelectorControl_EnabledChanged(object sender, EventArgs e) 
		{
			labelSize.Visible = !(!General.Settings.ShowTextureSizes || !this.Enabled || string.IsNullOrEmpty(labelSize.Text));
		}

		private void togglefullname_Click(object sender, EventArgs e)
		{
			if(string.Compare(name.Text, image.ShortName, StringComparison.OrdinalIgnoreCase) == 0)
			{
				name.CharacterCasing = CharacterCasing.Normal;
				name.Text = image.Name;
			}
			else
			{
				name.CharacterCasing = CharacterCasing.Upper;
				name.Text = image.ShortName;
			}

			UpdateToggleImageNameButton(image);
		}
		
		#endregion

		#region ================== Methods
		
		new public void Refresh()
		{
			if(General.Map == null) return;
			ShowPreview(FindImage(name.Text));
			base.Refresh();
		}

		public void StopUpdate()
		{
			timer.Stop();
		}
		
		private void ShowPreview(Image image)
		{
			imagebox.Image = null;
			
			if(image != null)
			{
				imagebox.Image = image;
				imagebox.Refresh();
			}

			if(OnValueChanged != null && previousimagename != name.Text) 
			{
				previousimagename = name.Text;
				OnValueChanged(this, EventArgs.Empty);
			}
		}

		protected void DisplayImageSize(float width, float height)
		{
			width = Math.Abs(width);
			height = Math.Abs(height);
			labelSize.Text = (width > 0 && height > 0) ? width + "x" + height : string.Empty;
			ImageSelectorControl_EnabledChanged(this, EventArgs.Empty);
		}

		private bool IsLongTextureName(string imagename)
		{
			if(!General.Map.Config.UseLongTextureNames || string.IsNullOrEmpty(imagename) || imagename == "-") 
				return false;

			ImageData texture = GetImageData(imagename);
			if(texture == null || !texture.HasLongName) return false;

			return string.Compare(imagename, texture.ShortName, StringComparison.OrdinalIgnoreCase) != 0;
		}

		
		protected abstract Image FindImage(string imagename);

		protected abstract ImageData GetImageData(string imagename);

		protected abstract string BrowseImage(string imagename);

		protected void UpdateToggleImageNameButton(ImageData image)
		{
			this.image = image;
			
			if(!General.Map.Config.UseLongTextureNames || image == null || !image.HasLongName) 
			{
				togglefullname.Visible = false;
				return;
			}

			togglefullname.Visible = true;
			if(string.Compare(image.ShortName, name.Text, StringComparison.OrdinalIgnoreCase) == 0)
			{
				togglefullname.Image = Properties.Resources.Expand;
				tooltip.SetToolTip(togglefullname, "Switch to full name");
			}
			else
			{
				togglefullname.Image = Properties.Resources.Collapse;
				tooltip.SetToolTip(togglefullname, "Switch to short name");
			}
		}

		public string GetResult(string original)
		{
			if(name.Text.Trim().Length > 0)
			{
				return name.Text;
			}

			return original;
		}

		private static Color AdjustedColor(Color c, float amount)
		{
			Color4 cc = new Color4(c);

			cc.Red = Saturate((cc.Red * (1f + amount)) + (amount * 0.5f));
			cc.Green = Saturate((cc.Green * (1f + amount)) + (amount * 0.5f));
			cc.Blue = Saturate((cc.Blue * (1f + amount)) + (amount * 0.5f));

			return Color.FromArgb(cc.ToArgb());
		}

		private static float Saturate(float v)
		{
			if(v < 0f) return 0f; 
			if(v > 1f) return 1f; 
			return v;
		}
		
		#endregion
	}
}
