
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
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using CodeImp.DoomBuilder.GZBuilder.Data;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Types;
using CodeImp.DoomBuilder.GZBuilder;
using CodeImp.DoomBuilder.Data;

#endregion

namespace CodeImp.DoomBuilder.Controls
{
	internal partial class LinedefInfoPanel : UserControl
	{
		private readonly int hexenformatwidth;
		private readonly int doomformatwidth;
		private Label[] arglabels;
		private Label[] args;
		private Label[] stringarglabels;
		private Label[] stringargs;
		private Linedef displayedlinedef;
		private readonly Dictionary<ConfigurablePictureBox, Image> ownedpreviewimages;

		public LinedefInfoPanel()
		{
			InitializeComponent();
			CodeImp.DoomBuilder.General.ApplyMonoListViewFix(flags);

			hexenformatwidth = infopanel.Width;
			doomformatwidth = infopanel.Width - 190;

			arglabels = new Label[] { arglbl1, arglbl2, arglbl3, arglbl4, arglbl5, arglbl6, arglbl7, arglbl8, arglbl9, arglbl10 };
			args = new Label[] { arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8, arg9, arg10 };
			stringarglabels = new Label[] { stringarglbl1, stringarglbl2 };
			stringargs = new Label[] { stringarg1, stringarg2 };
			ownedpreviewimages = new Dictionary<ConfigurablePictureBox, Image>(6);

			labelTextureFrontTop.Parent = fronthightex;
			labelTextureFrontTop.Location = new Point(1, 1);
			labelTextureFrontMid.Parent = frontmidtex;
			labelTextureFrontMid.Location = new Point(1, 1);
			labelTextureFrontBottom.Parent = frontlowtex;
			labelTextureFrontBottom.Location = new Point(1, 1);
			labelTextureBackTop.Parent = backhightex;
			labelTextureBackTop.Location = new Point(1, 1);
			labelTextureBackMid.Parent = backmidtex;
			labelTextureBackMid.Location = new Point(1, 1);
			labelTextureBackBottom.Parent = backlowtex;
			labelTextureBackBottom.Location = new Point(1, 1);

			labelTextureFrontTop.BackColor = Color.FromArgb(128, labelTextureFrontTop.BackColor);
			labelTextureFrontMid.BackColor = Color.FromArgb(128, labelTextureFrontMid.BackColor);
			labelTextureFrontBottom.BackColor = Color.FromArgb(128, labelTextureFrontBottom.BackColor);

			labelTextureBackTop.BackColor = Color.FromArgb(128, labelTextureBackTop.BackColor);
			labelTextureBackMid.BackColor = Color.FromArgb(128, labelTextureBackMid.BackColor);
			labelTextureBackBottom.BackColor = Color.FromArgb(128, labelTextureBackBottom.BackColor);
		}
		
		public void ShowInfo(Linedef l, Sidedef highlightside, SRB2WallPegging? pegging)
		{
			string peggedness;
			displayedlinedef = l;

			bool hasArgs = General.Map.FormatInterface.HasActionArgs;
			for (int i = 0; i < args.Length; i++)
			{
				arglabels[i].Visible = hasArgs;
				args[i].Visible = hasArgs;
			}
			infopanel.Width = (hasArgs ? hexenformatwidth : doomformatwidth);

			if(!General.Map.FormatInterface.HasBuiltInActivations && General.Map.FormatInterface.HasNumericLinedefActivations)
			{ 
				activation.Visible = true;
				activationlabel.Text = "Activation:";
				activationlabel.Visible = true;
				taglabel.Visible = false;
				tag.Visible = false;
				
				foreach(LinedefActivateInfo ai in General.Map.Config.LinedefActivates) 
				{
					if(l.Activate == ai.Index) 
					{
						activation.Text = ai.Title;
						break;
					}
				}

				activation.Enabled = (l.Activate != 0 || l.Action != 0);
				activationlabel.Enabled = (l.Activate != 0 || l.Action != 0);
			} 
			else 
			{
				if(General.Map.UDMF)
				{
					activationlabel.Text = "Exec. delay:";
					activationlabel.Visible = true;
					activation.Visible = true;

					int locknum = l.Fields.GetValue("executordelay", 0);
					if(locknum != 0)
					{
						activationlabel.Enabled = true;
						activation.Enabled = true;


						{
							activation.Text = locknum.ToString();
						}
					}
					else
					{
						activationlabel.Enabled = false;
						activation.Enabled = false;
						activation.Text = "None";
					}
				}
				else
				{
					activationlabel.Visible = false;
					activation.Visible = false;
				}
				
				taglabel.Visible = true;
				tag.Visible = true;

				if(l.Tags.Count > 1)
				{
					string[] tags = new string[l.Tags.Count];
					for(int i = 0; i < l.Tags.Count; i++) tags[i] = l.Tags[i].ToString();
					tag.Text = string.Join(", ", tags);
					tag.Enabled = true;
					taglabel.Enabled = true;
					taglabel.Text = "Tags:";
				}
				else
				{
					tag.Text = l.Tag + (General.Map.Options.TagLabels.ContainsKey(l.Tag) ? " - " + General.Map.Options.TagLabels[l.Tag] : string.Empty);
					tag.Enabled = (l.Tag != 0);
					taglabel.Enabled = (l.Tag != 0);
					taglabel.Text = "Tag:";
				}
			}
			
			LinedefActionInfo act = General.Map.Config.GetLinedefActionInfo(l.Action);
			
			bool upperunpegged = l.IsFlagSet(General.Map.Config.UpperUnpeggedFlag);
			bool lowerunpegged = l.IsFlagSet(General.Map.Config.LowerUnpeggedFlag);
			peglabel.Text = "Unpegged:";
			if(pegging.HasValue)
			{
				peglabel.Text = "FOF peg:";
				upperunpegged = pegging.Value.IsUnpegged(true);
				lowerunpegged = pegging.Value.IsUnpegged(false);
			}
			if(upperunpegged && lowerunpegged)
				peggedness = "Upper & Lower";
			else if(upperunpegged)
				peggedness = "Upper";
			else if(lowerunpegged)
				peggedness = "Lower";
			else
				peggedness = "None";
			
#if DEBUG
			infopanel.Text = " Linedef " + l.Index + " (vert. " + l.Start.Index + " - vert. " + l.End.Index + ") ";
#else
			infopanel.Text = " Linedef " + l.Index + " ";
#endif
			action.Text = act.ToString();
			length.Text = l.Length.ToString("0.##");
			angle.Text = l.AngleDeg + "\u00B0";
			unpegged.Text = peggedness;
			unpegged.Enabled = (peggedness != "None");
			peglabel.Enabled = (peggedness != "None");
			action.Enabled = (act.Index != 0);
			actionlabel.Enabled = (act.Index != 0);

			bool isacsscript = (Array.IndexOf(GZGeneral.ACS_SPECIALS, l.Action) != -1);
			bool isarg0str = (General.Map.UDMF && l.Fields.ContainsKey("arg0str"));
            string arg0str = isarg0str ? l.Fields.GetValue("arg0str", string.Empty) : string.Empty;
			ScriptItem scriptitem = null;

			arg1.ForeColor = SystemColors.ControlText;
			arglbl1.ForeColor = SystemColors.ControlText;

			if(isacsscript && isarg0str && General.Map.NamedScripts.ContainsKey(arg0str.ToLowerInvariant()))
			{
				scriptitem = General.Map.NamedScripts[arg0str.ToLowerInvariant()];
			}
			else if(isacsscript && General.Map.NumberedScripts.ContainsKey(l.Args[0]))
			{
				scriptitem = General.Map.NumberedScripts[l.Args[0]];
				arg0str = (scriptitem.HasCustomName ? scriptitem.Name : scriptitem.Index.ToString());
			}

			if(scriptitem != null)
			{
                int first;
				string[] argnames = scriptitem.GetArgumentsDescriptions(l.Action, out first);
                for (int i = 0; i < Math.Min(args.Length, first); i++)
                {
                    arglabels[i].Text = (isarg0str ? act.Args[i].TitleStr : act.Args[i].Title) + ":";
                    arglabels[i].Enabled = act.Args[i].Used;
                    args[i].Enabled = act.Args[i].Used;
                }

                for (int i = first; i < args.Length; i++)
				{
					if(!string.IsNullOrEmpty(argnames[i]))
					{
						arglabels[i].Text = argnames[i] + ":";
						arglabels[i].Enabled = true;
						args[i].Enabled = true;
					}
					else
					{
                        arglabels[i].Text = (isarg0str ? act.Args[i].TitleStr : act.Args[i].Title) + ":";
                        arglabels[i].Enabled = act.Args[i].Used;
						args[i].Enabled = act.Args[i].Used;
					}
				}
			}
			else
			{
				for(int i = 0; i < args.Length; i++)
				{
                    arglabels[i].Text = (isarg0str ? act.Args[i].TitleStr : act.Args[i].Title) + ":";
                    arglabels[i].Enabled = act.Args[i].Used;
					args[i].Enabled = act.Args[i].Used;
				}

				if(isacsscript)
				{
					arglbl1.Text = "Unknown script " + (isarg0str ? "name" : "number") + ":";
					arg1.ForeColor = Color.DarkRed;
					arglbl1.ForeColor = Color.DarkRed;
				}
			}

			for (int i = 0; i < stringargs.Length; i++)
			{
				stringarglabels[i].Text = act.StringArgs[i].Title + ":";
				stringarglabels[i].Enabled = act.StringArgs[i].Used;
				stringargs[i].Enabled = act.StringArgs[i].Used;
				stringargs[i].Text = l.Fields.GetValue("stringarg" + i, string.Empty);
			}

			if (isarg0str) arg1.Text = arg0str;
			else SetArgumentText(act.Args[0], arg1, l.Args[0]);
			for (int i = 1; i < args.Length; i++)
				SetArgumentText(act.Args[i], args[i], l.Args[i]);

			if(l.Front != null)
			{
				bool hasTopFields = false;
				bool hasMiddleFields = false;
				bool hasBottomFields = false;

				bool highlight = (l.Front == highlightside);
				frontpanel.ForeColor = (highlight ? SystemColors.HotTrack : SystemColors.WindowText);
				
				frontpanel.Visible = true;
				frontpanel.Text = " Front Sidedef " + l.Front.Index;
				
				if(General.Map.UDMF) 
				{
					frontoffsetlabel.Text = "Front light:";
					SetUDMFLight(l.Front, frontoffsetlabel, frontoffset, highlight);

					frontpanel.Text += ". Offset " + l.Front.OffsetX + ", " + l.Front.OffsetY + ". Sector " + l.Front.Sector.Index + " ";
					
					hasTopFields = SetPairedUDMFFieldsLabel(l.Front.Fields, "offsetx_top", "offsety_top", 0.0, frontTopUDMFOffsetLabel, frontTopUDMFOffset, highlight);
					hasTopFields |= SetPairedUDMFFieldsLabel(l.Front.Fields, "scalex_top", "scaley_top", 1.0, frontTopUDMFScaleLabel, frontTopUDMFScale, highlight);

					hasMiddleFields = SetPairedUDMFFieldsLabel(l.Front.Fields, "offsetx_mid", "offsety_mid", 0.0, frontMidUDMFOffsetLabel, frontMidUDMFOffset, highlight);
					hasMiddleFields |= SetPairedUDMFFieldsLabel(l.Front.Fields, "scalex_mid", "scaley_mid", 1.0, frontMidUDMFScaleLabel, frontMidUDMFScale, highlight);

					hasBottomFields = SetPairedUDMFFieldsLabel(l.Front.Fields, "offsetx_bottom", "offsety_bottom", 0.0, frontBottomUDMFOffsetLabel, frontBottomUDMFOffset, highlight);
					hasBottomFields |= SetPairedUDMFFieldsLabel(l.Front.Fields, "scalex_bottom", "scaley_bottom", 1.0, frontBottomUDMFScaleLabel, frontBottomUDMFScale, highlight);

					frontTopUDMFOffset.Visible = hasTopFields;
					frontTopUDMFOffsetLabel.Visible = hasTopFields;
					frontTopUDMFScale.Visible = hasTopFields;
					frontTopUDMFScaleLabel.Visible = hasTopFields;

					frontMidUDMFOffset.Visible = hasMiddleFields;
					frontMidUDMFOffsetLabel.Visible = hasMiddleFields;
					frontMidUDMFScale.Visible = hasMiddleFields;
					frontMidUDMFScaleLabel.Visible = hasMiddleFields;

					frontBottomUDMFOffset.Visible = hasBottomFields;
					frontBottomUDMFOffsetLabel.Visible = hasBottomFields;
					frontBottomUDMFScale.Visible = hasBottomFields;
					frontBottomUDMFScaleLabel.Visible = hasBottomFields;
				} 
				else 
				{
					frontoffsetlabel.Text = "Front offset:";
					if(l.Front.OffsetX != 0 || l.Front.OffsetY != 0)
					{
						frontoffset.Text = l.Front.OffsetX + ", " + l.Front.OffsetY;
						frontoffsetlabel.Enabled = true;
						frontoffset.Enabled = true;

						frontoffset.ForeColor = (highlight ? SystemColors.HotTrack : SystemColors.WindowText);
						frontoffsetlabel.ForeColor = frontoffset.ForeColor;
					}
					else
					{
						frontoffset.Text = "--, --";
						frontoffsetlabel.Enabled = false;
						frontoffset.Enabled = false;
					}

					frontpanel.Text += ". Sector " + l.Front.Sector.Index + " ";

					frontTopUDMFOffsetLabel.Visible = false;
					frontTopUDMFScaleLabel.Visible = false;

					frontMidUDMFOffsetLabel.Visible = false;
					frontMidUDMFScaleLabel.Visible = false;

					frontBottomUDMFOffsetLabel.Visible = false;
					frontBottomUDMFScaleLabel.Visible = false;
				}

				UpdateTexturePanel(panelFrontTop, l.Front.HighTexture, fronthighname, labelTextureFrontTop,
					Math.Max(frontTopUDMFOffset.Right, frontTopUDMFScale.Right) + 4, fronthightex,
					frontTopUDMFOffsetLabel.Left, hasTopFields, l.Front.HighRequiredForWarning());

				UpdateTexturePanel(panelFrontMid, l.Front.MiddleTexture, frontmidname, labelTextureFrontMid,
					Math.Max(frontMidUDMFOffset.Right, frontMidUDMFScale.Right) + 4, frontmidtex,
					frontMidUDMFOffsetLabel.Left, hasMiddleFields, l.Front.MiddleRequiredForWarning());

				UpdateTexturePanel(panelFrontLow, l.Front.LowTexture, frontlowname, labelTextureFrontBottom,
					Math.Max(frontBottomUDMFOffset.Right, frontBottomUDMFScale.Right) + 4, frontlowtex,
					frontBottomUDMFOffsetLabel.Left, hasBottomFields, l.Front.LowRequiredForWarning());

				flowLayoutPanelFront.Width = panelFrontLow.Right;
				frontpanel.Width = flowLayoutPanelFront.Width + flowLayoutPanelFront.Left * 2 - 4;
			}
			else
			{
				if(General.Map.UDMF)
				{
					frontoffsetlabel.Text = "Front light:";
					frontoffset.Text = "--";
				} 
				else 
				{
					frontoffsetlabel.Text = "Front offset:";
					frontoffset.Text = "--, --";
				}

				frontoffsetlabel.Enabled = false;
				frontoffset.Enabled = false;

				ClearTexturePanelImage(fronthightex);
				ClearTexturePanelImage(frontmidtex);
				ClearTexturePanelImage(frontlowtex);

				frontpanel.Visible = false;
			}

			if(l.Back != null)
			{
				bool hasTopFields = false;
				bool hasMiddleFields = false;
				bool hasBottomFields = false;

				bool highlight = l.Back == highlightside;
				backpanel.ForeColor = (highlight ? SystemColors.HotTrack : SystemColors.WindowText);

				backpanel.Visible = true;
				backpanel.Text = " Back Sidedef " + l.Back.Index;

				if(General.Map.UDMF) 
				{
					backoffsetlabel.Text = "Back light:";
					SetUDMFLight(l.Back, backoffsetlabel, backoffset, highlight);

					backpanel.Text += ". Offset " + l.Back.OffsetX + ", " + l.Back.OffsetY + ". Sector " + l.Back.Sector.Index + " ";

					hasTopFields = SetPairedUDMFFieldsLabel(l.Back.Fields, "offsetx_top", "offsety_top", 0.0, backTopUDMFOffsetLabel, backTopUDMFOffset, highlight);
					hasTopFields |= SetPairedUDMFFieldsLabel(l.Back.Fields, "scalex_top", "scaley_top", 1.0, backTopUDMFScaleLabel, backTopUDMFScale, highlight);

					hasMiddleFields = SetPairedUDMFFieldsLabel(l.Back.Fields, "offsetx_mid", "offsety_mid", 0.0, backMidUDMFOffsetLabel, backMidUDMFOffset, highlight);
					hasMiddleFields |= SetPairedUDMFFieldsLabel(l.Back.Fields, "scalex_mid", "scaley_mid", 1.0, backMidUDMFScaleLabel, backMidUDMFScale, highlight);

					hasBottomFields = SetPairedUDMFFieldsLabel(l.Back.Fields, "offsetx_bottom", "offsety_bottom", 0.0, backBottomUDMFOffsetLabel, backBottomUDMFOffset, highlight);
					hasBottomFields |= SetPairedUDMFFieldsLabel(l.Back.Fields, "scalex_bottom", "scaley_bottom", 1.0, backBottomUDMFScaleLabel, backBottomUDMFScale, highlight);

					backTopUDMFOffset.Visible = hasTopFields;
					backTopUDMFOffsetLabel.Visible = hasTopFields;
					backTopUDMFScale.Visible = hasTopFields;
					backTopUDMFScaleLabel.Visible = hasTopFields;

					backMidUDMFOffset.Visible = hasMiddleFields;
					backMidUDMFOffsetLabel.Visible = hasMiddleFields;
					backMidUDMFScale.Visible = hasMiddleFields;
					backMidUDMFScaleLabel.Visible = hasMiddleFields;

					backBottomUDMFOffset.Visible = hasBottomFields;
					backBottomUDMFOffsetLabel.Visible = hasBottomFields;
					backBottomUDMFScale.Visible = hasBottomFields;
					backBottomUDMFScaleLabel.Visible = hasBottomFields;
				}
				else
				{
					backoffsetlabel.Text = "Back offset:";
					if(l.Back.OffsetX != 0 || l.Back.OffsetY != 0)
					{
						backoffset.Text = l.Back.OffsetX + ", " + l.Back.OffsetY;
						backoffsetlabel.Enabled = true;
						backoffset.Enabled = true;

						backoffset.ForeColor = (highlight ? SystemColors.HotTrack : SystemColors.WindowText);
						backoffsetlabel.ForeColor = backoffset.ForeColor;
					}
					else
					{
						backoffset.Text = "--, --";
						backoffsetlabel.Enabled = false;
						backoffset.Enabled = false;
					}

					backpanel.Text += ". Sector " + l.Back.Sector.Index + " ";
				}

				UpdateTexturePanel(panelBackTop, l.Back.HighTexture, backhighname, labelTextureBackTop, 
					Math.Max(backTopUDMFOffset.Right, backTopUDMFScale.Right) + 4, backhightex,
					backTopUDMFOffsetLabel.Left, hasTopFields, l.Back.HighRequiredForWarning());
				
				UpdateTexturePanel(panelBackMid, l.Back.MiddleTexture, backmidname, labelTextureBackMid,
					Math.Max(backMidUDMFOffset.Right, backMidUDMFScale.Right) + 4, backmidtex,
					backMidUDMFOffsetLabel.Left, hasMiddleFields, l.Back.MiddleRequiredForWarning());
				
				UpdateTexturePanel(panelBackLow, l.Back.LowTexture, backlowname, labelTextureBackBottom,
					Math.Max(backBottomUDMFOffset.Right, backBottomUDMFScale.Right) + 4, backlowtex,
					backBottomUDMFOffsetLabel.Left, hasBottomFields, l.Back.LowRequiredForWarning());

				flowLayoutPanelBack.Width = panelBackLow.Right;
				backpanel.Width = flowLayoutPanelBack.Width + flowLayoutPanelBack.Left * 2 - 4;
			}
			else
			{
				if(General.Map.UDMF)
				{ 
					backoffsetlabel.Text = "Back light:";
					backoffset.Text = "--";
				} 
				else 
				{
					backoffsetlabel.Text = "Back offset:";
					backoffset.Text = "--, --";
				}

				backoffsetlabel.Enabled = false;
				backoffset.Enabled = false;

				ClearTexturePanelImage(backhightex);
				ClearTexturePanelImage(backmidtex);
				ClearTexturePanelImage(backlowtex);

				backpanel.Visible = false;
			}

			flags.Items.Clear();
			
			foreach(LinedefActivateInfo ai in General.Map.Config.LinedefActivates)
			{
				if(l.Flags.ContainsKey(ai.Key) && l.Flags[ai.Key])
					flags.Items.Add(new ListViewItem(ai.Title) { Checked = true, ForeColor = SystemColors.HotTrack });
			}

			foreach(KeyValuePair<string, string> group in General.Map.Config.LinedefFlags) 
			{
				bool isSet = group.Key == General.Map.Config.UpperUnpeggedFlag ? upperunpegged
					: group.Key == General.Map.Config.LowerUnpeggedFlag ? lowerunpegged : l.IsFlagSet(group.Key);
				if(isSet)
					flags.Items.Add(new ListViewItem(group.Value) { Checked = true });
			}

			if(l.Front != null)
			{
				foreach(KeyValuePair<string, string> group in General.Map.Config.SidedefFlags) 
				{
					if(l.Front.Flags.ContainsKey(group.Key) && l.Front.Flags[group.Key])
						flags.Items.Add(new ListViewItem("Front: " + group.Value) { Checked = true });
				}
			}

			if(l.Back != null) 
			{
				foreach(KeyValuePair<string, string> group in General.Map.Config.SidedefFlags) 
				{
					if(l.Back.Flags.ContainsKey(group.Key) && l.Back.Flags[group.Key])
						flags.Items.Add(new ListViewItem("Back: " + group.Value) { Checked = true });
				}
			}

			flagsPanel.Visible = (flags.Items.Count > 0);
			if(flags.Items.Count > 0) 
			{
				Rectangle rect = flags.GetItemRect(0);
				int itemspercolumn = 1;

				for(int i = 1; i < flags.Items.Count; i++)
				{
					if(flags.GetItemRect(i).X != rect.X) break;
					itemspercolumn++;
				}

				flags.Width = rect.Width * (int)Math.Ceiling(flags.Items.Count / (float)itemspercolumn);
				flagsPanel.Width = flags.Width + flags.Left * 2;
			}

			this.Show();
        }

	        private void UpdateTexturePanel(Panel panel, string texturename, Label texturenamelabel, Label sizelabel, int maxlabelright, ConfigurablePictureBox image, int sizeref, bool extendedinfoshown, bool required)
		{
			texturenamelabel.Text = (texturename.Length > DataManager.CLASIC_IMAGE_NAME_LENGTH ? texturename : texturename.ToUpperInvariant());

			DisplayTextureImage(image, sizelabel, texturename, required);
			
			if(texturenamelabel.Width < image.Width + 2)
				texturenamelabel.Location = new Point(image.Location.X + (image.Width - texturenamelabel.Width) / 2, texturenamelabel.Location.Y);
			else
				texturenamelabel.Location = new Point(image.Location.X, texturenamelabel.Location.Y);

			if(!extendedinfoshown)
				panel.Width = Math.Max(texturenamelabel.Right + image.Location.X + 1, sizeref);
			else
				panel.Width = Math.Max(texturenamelabel.Right, maxlabelright) + image.Location.X;
		}

		private static bool SetPairedUDMFFieldsLabel(UniFields fields, string paramX, string paramY, double defaultvalue, Label namelabel, Label valuelabel, bool highlight)
		{
			double x = UniFields.GetFloat(fields, paramX, defaultvalue);
			double y = UniFields.GetFloat(fields, paramY, defaultvalue);

			if(fields.ContainsKey(paramX)) x = (double)fields[paramX].Value;
			if(fields.ContainsKey(paramY)) y = (double)fields[paramY].Value;

			if(x != defaultvalue || y != defaultvalue)
			{
				valuelabel.Text = x.ToString(CultureInfo.InvariantCulture) + ", " + y.ToString(CultureInfo.InvariantCulture);
				valuelabel.Enabled = true;
				namelabel.Enabled = true;
				return true;
			}
			else
			{
				valuelabel.Text = "--, --";
				valuelabel.Enabled = highlight;
				namelabel.Enabled = highlight;
				return false;
			}
		}

		private static void SetUDMFLight(Sidedef sd, Label label, Label value, bool highlight) 
		{
			if(sd.Fields.ContainsKey("light")) 
			{
				int light = (int)sd.Fields["light"].Value;
				
				if(sd.Fields.GetValue("lightabsolute", false))
					value.Text = light + " (abs.)";
				else
					value.Text = light + " (" + Math.Min(255, Math.Max(0, (light + sd.Sector.Brightness))) + ")";

				value.Enabled = true;
				label.Enabled = true;
			} 
			else 
			{
				value.Text = "-- (" + sd.Sector.Brightness + ")";
				label.Enabled = highlight;
				value.Enabled = highlight;
			}

			label.ForeColor = (highlight ? SystemColors.HotTrack : SystemColors.WindowText);
			value.ForeColor = label.ForeColor;
		}

		private static void SetArgumentText(ArgumentInfo info, Label label, int value) 
		{
			TypeHandler th = General.Types.GetArgumentHandler(info);
			th.SetValue(value);
			label.Text = th.GetStringValue();
		}

		protected override void OnVisibleChanged(EventArgs e)
		{
			if(!this.Visible)
			{
				displayedlinedef = null;
				ClearTexturePanelImage(fronthightex);
				ClearTexturePanelImage(frontmidtex);
				ClearTexturePanelImage(frontlowtex);
				ClearTexturePanelImage(backhightex);
				ClearTexturePanelImage(backmidtex);
				ClearTexturePanelImage(backlowtex);
			}

			base.OnVisibleChanged(e);
		}

		private void DisplayTextureImage(ConfigurablePictureBox panel, Label sizelabel, string name, bool required)
		{
			if((name.Length < 1) || (name == "-"))
			{
				sizelabel.Visible = false;

				if (required)
					SetTexturePanelImage(panel, Properties.Resources.MissingTexture, false);
				else
					ClearTexturePanelImage(panel);
			}
			else
			{
				ImageData texture = General.Map.Data.GetTextureImage(name);
				texture.RequestPriorityLoad();
				if(General.Settings.ShowTextureSizes && texture.ImageState == ImageLoadState.Ready && !(texture is UnknownImage))
				{
					sizelabel.Visible = true;
					sizelabel.Text = Math.Abs(texture.ScaledWidth) + "x" + Math.Abs(texture.ScaledHeight);
				} 
				else 
				{
					sizelabel.Visible = false;
				}

				bool owned = (texture.PreviewState == ImageLoadState.Ready);
				SetTexturePanelImage(panel, texture.GetPreview(), owned);
			}
		}

		internal void ImageLoaded(ImageData image)
		{
			if(!Visible || image == null || displayedlinedef == null || displayedlinedef.IsDisposed) return;

			Sidedef front = displayedlinedef.Front;
			if(front != null)
			{
				if(object.ReferenceEquals(General.Map.Data.GetTextureImage(front.LongHighTexture), image))
					DisplayTextureImage(fronthightex, labelTextureFrontTop, front.HighTexture, front.HighRequiredForWarning());
				if(object.ReferenceEquals(General.Map.Data.GetTextureImage(front.LongMiddleTexture), image))
					DisplayTextureImage(frontmidtex, labelTextureFrontMid, front.MiddleTexture, front.MiddleRequiredForWarning());
				if(object.ReferenceEquals(General.Map.Data.GetTextureImage(front.LongLowTexture), image))
					DisplayTextureImage(frontlowtex, labelTextureFrontBottom, front.LowTexture, front.LowRequiredForWarning());
			}

			Sidedef back = displayedlinedef.Back;
			if(back != null)
			{
				if(object.ReferenceEquals(General.Map.Data.GetTextureImage(back.LongHighTexture), image))
					DisplayTextureImage(backhightex, labelTextureBackTop, back.HighTexture, back.HighRequiredForWarning());
				if(object.ReferenceEquals(General.Map.Data.GetTextureImage(back.LongMiddleTexture), image))
					DisplayTextureImage(backmidtex, labelTextureBackMid, back.MiddleTexture, back.MiddleRequiredForWarning());
				if(object.ReferenceEquals(General.Map.Data.GetTextureImage(back.LongLowTexture), image))
					DisplayTextureImage(backlowtex, labelTextureBackBottom, back.LowTexture, back.LowRequiredForWarning());
			}
		}

		private void SetTexturePanelImage(ConfigurablePictureBox panel, Image image, bool owned)
		{
			Image oldowned;
			if(ownedpreviewimages.TryGetValue(panel, out oldowned))
			{
				ownedpreviewimages.Remove(panel);
				if(!object.ReferenceEquals(oldowned, image)) oldowned.Dispose();
			}

			panel.Image = image;
			if(owned && image != null) ownedpreviewimages[panel] = image;
		}

		private void ClearTexturePanelImage(ConfigurablePictureBox panel)
		{
			SetTexturePanelImage(panel, null, false);
		}
	}
}
