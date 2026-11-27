namespace CodeImp.DoomBuilder.TagRange
{
	partial class ToolsForm
	{
		


		private System.ComponentModel.IContainer components = null;

		



		protected override void Dispose(bool disposing)
		{
			if(disposing && (components != null))
			{
				components.Dispose();
			}
			base.Dispose(disposing);
		}

		#region Windows Form Designer generated code

		



		private void InitializeComponent()
		{
			this.toolstrip = new System.Windows.Forms.ToolStrip();
			this.seperator1 = new System.Windows.Forms.ToolStripSeparator();
			this.tagrangebutton = new CodeImp.DoomBuilder.Controls.ToolStripActionButton();
			this.seperator2 = new System.Windows.Forms.ToolStripSeparator();
			this.toolstrip.SuspendLayout();
			this.SuspendLayout();
			this.toolstrip.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.seperator1,
            this.tagrangebutton,
            this.seperator2});
			this.toolstrip.Location = new System.Drawing.Point(0, 0);
			this.toolstrip.Name = "toolstrip";
			this.toolstrip.Size = new System.Drawing.Size(330, 25);
			this.toolstrip.TabIndex = 0;
			this.toolstrip.Text = "toolStrip1";
			this.seperator1.Margin = new System.Windows.Forms.Padding(6, 0, 6, 0);
			this.seperator1.Name = "seperator1";
			this.seperator1.Size = new System.Drawing.Size(6, 25);
			this.tagrangebutton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
			this.tagrangebutton.Image = global::CodeImp.DoomBuilder.TagRange.Properties.Resources.tag_blue;
			this.tagrangebutton.ImageTransparentColor = System.Drawing.Color.Magenta;
			this.tagrangebutton.Name = "tagrangebutton";
			this.tagrangebutton.Size = new System.Drawing.Size(23, 22);
			this.tagrangebutton.Tag = "rangetagselection";
			this.tagrangebutton.Text = "Tag Range";
			this.tagrangebutton.Click += new System.EventHandler(this.InvokeTaggedAction);
			this.seperator2.Margin = new System.Windows.Forms.Padding(6, 0, 6, 0);
			this.seperator2.Name = "seperator2";
			this.seperator2.Size = new System.Drawing.Size(6, 25);
			this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
			this.ClientSize = new System.Drawing.Size(330, 230);
			this.Controls.Add(this.toolstrip);
			this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
			this.MaximizeBox = false;
			this.MinimizeBox = false;
			this.Name = "ToolsForm";
			this.Text = "Tag Range";
			this.toolstrip.ResumeLayout(false);
			this.toolstrip.PerformLayout();
			this.ResumeLayout(false);
			this.PerformLayout();

		}

		#endregion

		private System.Windows.Forms.ToolStrip toolstrip;
		private CodeImp.DoomBuilder.Controls.ToolStripActionButton tagrangebutton;
		private System.Windows.Forms.ToolStripSeparator seperator2;
		private System.Windows.Forms.ToolStripSeparator seperator1;
	}
}