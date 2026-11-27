namespace CodeImp.DoomBuilder.Windows
{
	partial class UpdateForm
	{
		/// <summary>
		/// Required designer variable.
		/// </summary>
		private System.ComponentModel.IContainer components = null;

		/// <summary>
		/// Clean up any resources being used.
		/// </summary>
		/// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
		protected override void Dispose(bool disposing) {
			if(disposing && (components != null)) {
				components.Dispose();
			}
			base.Dispose(disposing);
		}

		#region Windows Form Designer generated code

		/// <summary>
		/// Required method for Designer support - do not modify
		/// the contents of this method with the code editor.
		/// </summary>
		private void InitializeComponent() {
			System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(UpdateForm));
			this.cancel = new System.Windows.Forms.Button();
			this.downloadupdate = new System.Windows.Forms.Button();
			this.label = new System.Windows.Forms.Label();
			this.label.AutoSize = true;
			this.label2 = new System.Windows.Forms.Label();
			this.label2.AutoSize = true;
			this.releasenotes = new System.Windows.Forms.LinkLabel();
			this.SuspendLayout();
			this.cancel.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.cancel.DialogResult = System.Windows.Forms.DialogResult.Cancel;
			this.cancel.Location = new System.Drawing.Point(338, 96);
			this.cancel.Name = "cancel";
			this.cancel.Size = new System.Drawing.Size(90, 28);
			this.cancel.TabIndex = 0;
			this.cancel.Text = "Cancel";
			this.cancel.UseVisualStyleBackColor = true;
			this.downloadupdate.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.downloadupdate.Location = new System.Drawing.Point(212, 96);
			this.downloadupdate.Name = "downloadupdate";
			this.downloadupdate.DialogResult = System.Windows.Forms.DialogResult.OK;
			this.downloadupdate.Size = new System.Drawing.Size(120, 28);
			this.downloadupdate.TabIndex = 1;
			this.downloadupdate.Text = "Download";
			this.downloadupdate.UseVisualStyleBackColor = true;
			this.label.AutoSize = true;
			this.label.Font = new System.Drawing.Font("Microsoft Sans Serif", 8.25F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(204)));
			this.label.Location = new System.Drawing.Point(15, 18);
			this.label.Name = "label";
			this.label.Size = new System.Drawing.Size(393, 13);
			this.label.TabIndex = 4;
			this.label.Text = "A new UZB update is available.";
			this.label2.AutoSize = true;
			this.label2.Location = new System.Drawing.Point(15, 42);
			this.label2.Name = "label2";
			this.label2.Size = new System.Drawing.Size(219, 26);
			this.label2.TabIndex = 6;
			this.label2.Text = "UZB installs the update after the editor closes.";
			this.releasenotes.AutoSize = true;
			this.releasenotes.Location = new System.Drawing.Point(15, 66);
			this.releasenotes.Name = "releasenotes";
			this.releasenotes.TabIndex = 2;
			this.releasenotes.TabStop = true;
			this.releasenotes.Text = "Release notes on SRB2 Workshop";
			this.AcceptButton = this.downloadupdate;
			this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
			this.CancelButton = this.cancel;
			this.ClientSize = new System.Drawing.Size(440, 136);
			this.Controls.Add(this.releasenotes);
			this.Controls.Add(this.label2);
			this.Controls.Add(this.label);
			this.Controls.Add(this.downloadupdate);
			this.Controls.Add(this.cancel);
			this.Icon = ((System.Drawing.Icon)(resources.GetObject("$this.Icon")));
			this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
			this.MaximizeBox = false;
			this.MinimizeBox = false;
			this.Name = "UpdateForm";
			this.Opacity = 0;
			this.ShowInTaskbar = false;
			this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
			this.Text = "UZB update available";
			this.ResumeLayout(false);
			this.PerformLayout();

		}

		#endregion

		private System.Windows.Forms.Button cancel;
		private System.Windows.Forms.Button downloadupdate;
		private System.Windows.Forms.Label label;
		private System.Windows.Forms.Label label2;
		private System.Windows.Forms.LinkLabel releasenotes;
	}
}
