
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
using System.Linq;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Controls;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Types;

#endregion

namespace CodeImp.DoomBuilder.Windows
{
	internal partial class LinedefEditFormSRB2 : DelayedForm, ILinedefEditForm
	{
		private const double SRB2_TICS_PER_SECOND = 35.0;
		private const int WaterFofAction = 120;
		private const int CustomFofAction = 259;
		private const int FofFlagsArgument = 3;
		private const int FirstFofRenderArgument = 1;
		private const int LastFofRenderArgument = 4;
		public ICollection<Linedef> EditedLinedefs { get { return lines; } }
		public bool InvisibleFOFPreviewAlphaChanged { get { return notifyinginvisiblefofpreviewalpha; } }
		private readonly string lowerPeggingHint;
		private readonly SRB2WallPegging? pegging;
		private CheckBox upperPeggingFlag;
		private CheckBox lowerPeggingFlag;
		private CheckBox transferFlag;
		private bool waterPlanesHidden;
		private int? firstIdentificationTag;
		private int displayedAction;
		private bool displayedNoAction;
		private bool HasNoAction => !action.Empty && action.Value == 0;

		#region ================== Events

		public event EventHandler OnValuesChanged;

		#endregion

		#region ================== Variables

		private ICollection<Linedef> lines;
		private List<LinedefProperties> linedefprops;
		private bool preventchanges;
		private bool undocreated;
		private readonly string[] renderstyles;
		private readonly List<PairedFieldsControl> frontUdmfControls;
		private readonly List<PairedFieldsControl> backUdmfControls;
		private bool oldmapischanged;
		private bool syncingexecutordelay;
		private bool syncinginvisiblefofpreviewalpha;
		private bool invisiblefofpreviewalphachanged;
		private bool notifyinginvisiblefofpreviewalpha;
		private bool updatingactionarguments;
		private bool previewingfofarguments;

		private struct LinedefProperties
		{
			public readonly Dictionary<string, bool> Flags;
			public readonly double Alpha;
			public readonly int ExecutorDelay;
			public readonly bool HasInvisibleFOFPreviewAlpha;
			public readonly int InvisibleFOFPreviewAlpha;

			public readonly SidedefProperties Front;
			public readonly SidedefProperties Back;

			public LinedefProperties(Linedef line) 
			{
				Front = (line.Front != null ? new SidedefProperties(line.Front) : null);
				Back = (line.Back != null ? new SidedefProperties(line.Back) : null);
				Alpha = UniFields.GetFloat(line.Fields, "alpha", 1.0f);
				ExecutorDelay = UniFields.GetInteger(line.Fields, "executordelay", 0);
				HasInvisibleFOFPreviewAlpha = line.Fields.ContainsKey(Linedef.SRB2_INVISIBLE_FOF_PREVIEW_ALPHA_FIELD);
				InvisibleFOFPreviewAlpha = line.GetSRB2InvisibleFOFPreviewAlpha();
				Flags = line.GetFlags();
			}
		}

		private class SidedefProperties
		{
			public readonly int RepeatCount;

			public readonly Dictionary<string, bool> Flags;

			public readonly double ScaleTopX;
			public readonly double ScaleTopY;
			public readonly double ScaleMidX;
			public readonly double ScaleMidY;
			public readonly double ScaleBottomX;
			public readonly double ScaleBottomY;

			public readonly int OffsetX;
			public readonly int OffsetY;

			public readonly double OffsetTopX;
			public readonly double OffsetTopY;
			public readonly double OffsetMidX;
			public readonly double OffsetMidY;
			public readonly double OffsetBottomX;
			public readonly double OffsetBottomY;

			public readonly int Brightness;
			public readonly bool AbsoluteBrightness;

			public readonly string HighTexture;
			public readonly string MiddleTexture;
			public readonly string LowTexture;

			public SidedefProperties(Sidedef side) 
			{
				RepeatCount = UniFields.GetInteger(side.Fields, "repeatcnt", 0);

				Flags = side.GetFlags();

				OffsetX = side.OffsetX;
				OffsetY = side.OffsetY;

				Brightness = UniFields.GetInteger(side.Fields, "light", 0);
				AbsoluteBrightness = side.Fields.GetValue("lightabsolute", false);

				ScaleTopX = UniFields.GetFloat(side.Fields, "scalex_top", 1.0f);
				ScaleTopY = UniFields.GetFloat(side.Fields, "scaley_top", 1.0f);
				ScaleMidX = UniFields.GetFloat(side.Fields, "scalex_mid", 1.0f);
				ScaleMidY = UniFields.GetFloat(side.Fields, "scaley_mid", 1.0f);
				ScaleBottomX = UniFields.GetFloat(side.Fields, "scalex_bottom", 1.0f);
				ScaleBottomY = UniFields.GetFloat(side.Fields, "scaley_bottom", 1.0f);

				OffsetTopX = UniFields.GetFloat(side.Fields, "offsetx_top", 0f);
				OffsetTopY = UniFields.GetFloat(side.Fields, "offsety_top", 0f);
				OffsetMidX = UniFields.GetFloat(side.Fields, "offsetx_mid", 0f);
				OffsetMidY = UniFields.GetFloat(side.Fields, "offsety_mid", 0f);
				OffsetBottomX = UniFields.GetFloat(side.Fields, "offsetx_bottom", 0f);
				OffsetBottomY = UniFields.GetFloat(side.Fields, "offsety_bottom", 0f);

				HighTexture = side.HighTexture;
				MiddleTexture = side.MiddleTexture;
				LowTexture = side.LowTexture;
			}
		}

		#endregion

		#region ================== Constructor

		public LinedefEditFormSRB2(bool selectfront, bool selectback, string lowerPeggingHint, SRB2WallPegging? pegging)
		{
			this.lowerPeggingHint = lowerPeggingHint;
			this.pegging = pegging;
			InitializeComponent();
			argscontrol.GetArgument(FofFlagsArgument).BrowseOverride = BrowseWaterFlags;
			tagsselector.OnValueChanged += tagsselector_OnValueChanged;
			tagsselector.EnteredActionTags = argscontrol.GetEnteredTargetTags;

			DoUDMFControls(tabproperties, General.Map.Config.LinedefFields);
			DoUDMFControls(tabfront, General.Map.Config.SidedefFields);
			DoUDMFControls(tabback, General.Map.Config.SidedefFields);

			if (General.Settings.StoreSelectedEditTab)
			{
				int activetab = General.Settings.ReadSetting("windows." + configname + ".activetab", 0);
				
				if((selectfront || selectback) && (activetab == 1 || activetab == 2))
					tabs.SelectTab(selectfront ? 1 : 2);
				else
					tabs.SelectTab(activetab);
			}
			
			foreach(KeyValuePair<string, string> lf in General.Map.Config.LinedefFlags)
			{
				string text = lf.Value;

				if (text == "Upper Unpegged")
					text = "&Upper Unpegged";
				else if (text == "Lower Unpegged")
					text = "&Lower Unpegged";
				else if (text == "Slope Skew")
					text = "Slope S&kew";
				else if (text == "No Midtexture Skew")
					text = "&No Midtexture Skew";
				else if (text == "Peg Midtexture")
					text = "&Peg Midtexture";
				else if (text == "Solid Midtexture")
					text = "&Solid Midtexture";
				else if (text == "Repeat Midtexture")
					text = "&Repeat Midtexture";

				CheckBox flag = flags.Add(text, lf.Key);
				if(lf.Key == "skewtd")
					tooltip.SetToolTip(flag, "Makes upper, lower and rendered FOF side textures follow a slope. For Transfer Line FOFs, use the transferred line's flag.");
				else if(lf.Key == "noskew")
					tooltip.SetToolTip(flag, "Keeps ordinary middle textures level, including middle textures on the control sector's own walls.");
				else if(lf.Key == General.Map.Config.LowerUnpeggedFlag)
					tooltip.SetToolTip(flag, "Also controls FOF pegging on this boundary unless the FOF uses Transfer Line.");
				else if(lf.Key == "transfer")
					tooltip.SetToolTip(flag, "On the FOF control linedef, takes each FOF side's texture and flags from the matching control-sector linedef. The control and target sectors need matching linedef order.");

				if(pegging.HasValue) ConfigurePeggingFlag(flag, lf.Key, pegging.Value);
			}
			flags.Enabled = General.Map.Config.LinedefFlags.Count > 0;
			if(pegging.HasValue) Text = "Edit FOF Side";

			foreach(KeyValuePair<string, string> lf in General.Map.Config.SidedefFlags) 
			{
				flagsFront.Add(lf.Value, lf.Key);
				flagsBack.Add(lf.Value, lf.Key);
			}
			flagsFront.Enabled = General.Map.Config.SidedefFlags.Count > 0;
			flagsBack.Enabled = General.Map.Config.SidedefFlags.Count > 0;

			action.AddInfo(General.Map.Config.SortedLinedefActions.ToArray());
			
			fronthigh.Initialize();
			frontmid.Initialize();
			frontlow.Initialize();
			backhigh.Initialize();
			backmid.Initialize();
			backlow.Initialize();

			fieldslist.Setup("linedef");

			fieldslist.ListFixedFields(General.Map.Config.LinedefFields);

			frontUdmfControls = new List<PairedFieldsControl> { pfcFrontOffsetTop, pfcFrontOffsetMid, pfcFrontOffsetBottom, pfcFrontScaleTop, pfcFrontScaleMid, pfcFrontScaleBottom };
			backUdmfControls = new List<PairedFieldsControl> { pfcBackOffsetTop, pfcBackOffsetMid, pfcBackOffsetBottom, pfcBackScaleTop, pfcBackScaleMid, pfcBackScaleBottom };

			renderstyles = new string[General.Map.Config.LinedefRenderStyles.Count];
			General.Map.Config.LinedefRenderStyles.Keys.CopyTo(renderstyles, 0);
			renderStyle.Enabled = (General.Map.Config.LinedefRenderStyles.Count > 0);
			labelrenderstyle.Enabled = (General.Map.Config.LinedefRenderStyles.Count > 0);

			foreach(KeyValuePair<string, string> lf in General.Map.Config.LinedefRenderStyles)
				renderStyle.Items.Add(lf.Value);

			pfcFrontScaleTop.LinkValues = General.Settings.ReadSetting("windows." + configname + ".linkfronttopscale", false);
			pfcFrontScaleMid.LinkValues = General.Settings.ReadSetting("windows." + configname + ".linkfrontmidscale", false);
			pfcFrontScaleBottom.LinkValues = General.Settings.ReadSetting("windows." + configname + ".linkfrontbottomscale", false);
			pfcBackScaleTop.LinkValues = General.Settings.ReadSetting("windows." + configname + ".linkbacktopscale", false);
			pfcBackScaleMid.LinkValues = General.Settings.ReadSetting("windows." + configname + ".linkbackmidscale", false);
			pfcBackScaleBottom.LinkValues = General.Settings.ReadSetting("windows." + configname + ".linkbackbottomscale", false);

			lightfrontupper.Setup(VisualModes.VisualGeometryType.WALL_UPPER);
			lightfrontmiddle.Setup(VisualModes.VisualGeometryType.WALL_MIDDLE);
			lightfrontlower.Setup(VisualModes.VisualGeometryType.WALL_LOWER);

			lightbackupper.Setup(VisualModes.VisualGeometryType.WALL_UPPER);
			lightbackmiddle.Setup(VisualModes.VisualGeometryType.WALL_MIDDLE);
			lightbacklower.Setup(VisualModes.VisualGeometryType.WALL_LOWER);

			MouseDown += FinishArgumentEditing;
			tabs.MouseDown += FinishArgumentEditing;
			WatchPropertiesBackground(tabproperties);
			for(int i = FirstFofRenderArgument; i <= LastFofRenderArgument; i++)
				argscontrol.GetArgument(i).ValueChanged += (sender, args) => UpdateFOFRenderPreview();
		}

		#endregion

		#region ================== Methods

		private void ConfigurePeggingFlag(CheckBox checkbox, string flag, SRB2WallPegging surface)
		{
			if(flag == "transfer")
			{
				transferFlag = checkbox;
				checkbox.AutoCheck = false;
				checkbox.TabStop = false;
				tooltip.SetToolTip(checkbox, "Transfer Line state on the FOF's defining linedef. Shift+right-click the FOF to edit the sidedef supplying its side texture.");
				return;
			}

			if(flag == General.Map.Config.UpperUnpeggedFlag)
			{
				upperPeggingFlag = checkbox;
				tooltip.SetToolTip(checkbox, surface.IsUnpegged(true)
					? "Clear this flag from an older version of UZB. Lower Unpegged controls the FOF anchor in SRB2."
					: "FOF sides use Lower Unpegged to choose the texture anchor.");
				return;
			}
			if(flag != General.Map.Config.LowerUnpeggedFlag) return;
			lowerPeggingFlag = checkbox;

			tooltip.SetToolTip(checkbox, lowerPeggingHint ?? (!surface.IsAvailable
				? "This surface needs a matching control linedef."
				: "Check to anchor this FOF side to the bottom. Clear to anchor it to the top."));
		}

		private bool IsSurfaceFlag(CheckBox checkbox)
		{
			return checkbox == upperPeggingFlag || checkbox == lowerPeggingFlag || checkbox == transferFlag;
		}

		private void WatchPropertiesBackground(Control control)
		{
			if(control is TabPage || control is GroupBox || control is Panel || control is Label || control is UserControl)
				control.MouseDown += FinishArgumentEditing;
			foreach(Control child in control.Controls) WatchPropertiesBackground(child);
		}

		private void FinishArgumentEditing(object sender, MouseEventArgs e)
		{
			if(e.Button == MouseButtons.Left && (action.ContainsFocus || argscontrol.ContainsFocus || tagsselector.ContainsFocus))
				apply.Focus();
		}

		private void ResetNoActionArguments()
		{
			displayedNoAction = HasNoAction;
			if(displayedNoAction) argscontrol.ClearValues();
		}

		private void UpdatePeggingFlags(SRB2WallPegging surface)
		{
			if(upperPeggingFlag != null)
			{
				upperPeggingFlag.Checked = surface.IsUnpegged(true);
				upperPeggingFlag.Enabled = upperPeggingFlag.Checked;
			}
			if(lowerPeggingFlag != null)
			{
				lowerPeggingFlag.Checked = surface.IsUnpegged(false);
				lowerPeggingFlag.Enabled = surface.IsAvailable && lowerPeggingHint == null;
			}
			if(transferFlag != null) transferFlag.Checked = SRB2FOFOffsets.UsesTransferLine(surface.FofControl);
		}

		private bool ApplyPeggingFlag()
		{
			if(!pegging.HasValue || !pegging.Value.IsAvailable) return false;
			var surface = pegging.Value;
			if(upperPeggingFlag?.Enabled == true && !upperPeggingFlag.Checked && surface.IsUnpegged(true))
			{
				surface.SetUnpegged(true, false);
				upperPeggingFlag.Enabled = false;
				return true;
			}
			if(lowerPeggingFlag?.Enabled != true || lowerPeggingFlag.Checked == surface.IsUnpegged(false)) return false;
			surface.SetUnpegged(false, lowerPeggingFlag.Checked);
			return true;
		}

		public void Setup(ICollection<Linedef> lines, bool selectfront, bool selectback)
		{
            if (General.Settings.StoreSelectedEditTab)
            {
                int activetab = General.Settings.ReadSetting("windows." + configname + ".activetab", 0);

                if ((selectfront || selectback) && (activetab == 1 || activetab == 2))
                    tabs.SelectTab(selectfront ? 1 : 2);
                else
                    tabs.SelectTab(activetab);
            }

            preventchanges = true;
			displayedAction = -1;
			waterPlanesHidden = false;
			oldmapischanged = General.Map.IsChanged;
            undocreated = false;
			invisiblefofpreviewalphachanged = false;
			notifyinginvisiblefofpreviewalpha = false;
			syncinginvisiblefofpreviewalpha = false;
            argscontrol.Reset();
            tagsselector.Reset();

            this.lines = lines;
			if(lines.Count > 1) this.Text = "Edit Linedefs (" + lines.Count + ")";
			linedefprops = new List<LinedefProperties>();
			

			Linedef fl = General.GetByIndex(lines, 0);
			
			foreach(CheckBox c in flags.Checkboxes)
			{
				if(IsSurfaceFlag(c)) continue;
				string flag = c.Tag.ToString();
				c.Checked = fl.IsFlagSet(flag);
				if(flag == General.Map.Config.LowerUnpeggedFlag && lowerPeggingHint != null)
				{
					c.Enabled = false;
					tooltip.SetToolTip(c, lowerPeggingHint);
					tooltip.SetToolTip(flagsgroup, lowerPeggingHint);
				}
			}
			if(pegging.HasValue) UpdatePeggingFlags(pegging.Value);

			fieldslist.SetValues(fl.Fields, true);
			commenteditor.SetValues(fl.Fields, true);
			renderStyle.SelectedIndex = Array.IndexOf(renderstyles, fl.Fields.GetValue("renderstyle", "translucent"));
			alpha.Text = General.Clamp(fl.Fields.GetValue("alpha", 1.0), 0.0, 1.0).ToString();
			int initialexecutordelay = UniFields.GetInteger(fl.Fields, "executordelay", 0);
			executordelay.Text = initialexecutordelay.ToString(CultureInfo.CurrentCulture);
			executordelayseconds.Text = FormatExecutorDelaySeconds(initialexecutordelay);

			if (action.Value != fl.Action)
				action.Value = fl.Action;
			else
				action_ValueChanges(action, EventArgs.Empty);

			argscontrol.SetValue(fl, true);
			
			frontside.Checked = (fl.Front != null);
			#if MONO_WINFORMS
			frontgroup.Enabled = (fl.Front != null);
			#endif
			backside.Checked = (fl.Back != null);
			#if MONO_WINFORMS
			backgroup.Enabled = (fl.Back != null);
			#endif

			Sidedef firstfront = lines.Select(l => l.Front).FirstOrDefault(s => s != null);
			Sidedef firstback = lines.Select(l => l.Back).FirstOrDefault(s => s != null);

			if(firstfront != null)
			{
				fronthigh.TextureName = firstfront.HighTexture;
				frontmid.TextureName = firstfront.MiddleTexture;
				frontlow.TextureName = firstfront.LowTexture;
				fronthigh.Required = firstfront.HighRequiredForWarning();
				frontmid.Required = firstfront.MiddleRequiredForWarning();
				frontlow.Required = firstfront.LowRequiredForWarning();
				frontsector.Text = firstfront.Sector.Index.ToString();

				foreach(CheckBox c in flagsFront.Checkboxes)
					if(firstfront.Flags.ContainsKey(c.Tag.ToString())) c.Checked = firstfront.Flags[c.Tag.ToString()];

				foreach(PairedFieldsControl pfc in frontUdmfControls)
					pfc.SetValuesFrom(firstfront.Fields, true);

				repeatcntFront.Text = UniFields.GetInteger(firstfront.Fields, "repeatcnt", 0).ToString();
				
				lightFront.Text = UniFields.GetInteger(firstfront.Fields, "light", 0).ToString();
				cbLightAbsoluteFront.Checked = firstfront.Fields.GetValue("lightabsolute", false);

				frontTextureOffset.SetValues(firstfront.OffsetX, firstfront.OffsetY, true);

				lightfrontupper.SetValues(firstfront, true);
				lightfrontmiddle.SetValues(firstfront, true);
				lightfrontlower.SetValues(firstfront, true);

			}

			if(firstback != null)
			{
				backhigh.TextureName = firstback.HighTexture;
				backmid.TextureName = firstback.MiddleTexture;
				backlow.TextureName = firstback.LowTexture;
				backhigh.Required = firstback.HighRequiredForWarning();
				backmid.Required = firstback.MiddleRequiredForWarning();
				backlow.Required = firstback.LowRequiredForWarning();
				backsector.Text = firstback.Sector.Index.ToString();

				foreach(CheckBox c in flagsBack.Checkboxes)
					if(firstback.Flags.ContainsKey(c.Tag.ToString())) c.Checked = firstback.Flags[c.Tag.ToString()];

				foreach(PairedFieldsControl pfc in backUdmfControls)
					pfc.SetValuesFrom(firstback.Fields, true);

				repeatcntBack.Text = UniFields.GetInteger(firstback.Fields, "repeatcnt", 0).ToString();

				lightBack.Text = UniFields.GetInteger(firstback.Fields, "light", 0).ToString();
				cbLightAbsoluteBack.Checked = firstback.Fields.GetValue("lightabsolute", false);

				backTextureOffset.SetValues(firstback.OffsetX, firstback.OffsetY, true);

				lightbackupper.SetValues(firstback, true);
				lightbackmiddle.SetValues(firstback, true);
				lightbacklower.SetValues(firstback, true);
			}


			foreach(Linedef l in lines)
			{
				foreach(CheckBox c in flags.Checkboxes)
				{
					if(IsSurfaceFlag(c)) continue;
					if(c.CheckState == CheckState.Indeterminate) continue;
					if(l.IsFlagSet(c.Tag.ToString()) != c.Checked) 
					{
						c.ThreeState = true;
						c.CheckState = CheckState.Indeterminate;
					}
				}


				if(renderStyle.SelectedIndex > -1 && renderStyle.SelectedIndex != Array.IndexOf(renderstyles, l.Fields.GetValue("renderstyle", "translucent")))
					renderStyle.SelectedIndex = -1;

				if(!string.IsNullOrEmpty(alpha.Text) && General.Clamp(alpha.GetResultFloat(1.0), 0.0, 1.0) != l.Fields.GetValue("alpha", 1.0))
					alpha.Text = string.Empty;

				if (!string.IsNullOrEmpty(executordelay.Text))
				{
					int delay = UniFields.GetInteger(l.Fields, "executordelay", 0);
					if (delay != executordelay.GetResult(delay))
					{
						executordelay.Text = string.Empty;
						executordelayseconds.Text = string.Empty;
					}
				}

				fieldslist.SetValues(l.Fields, false);

				commenteditor.SetValues(l.Fields, false);

				if(l.Action != action.Value) action.Empty = true;

				argscontrol.SetValue(l, false);
				
				if((l.Front != null) != frontside.Checked)
				{
					frontside.ThreeState = true;
					frontside.CheckState = CheckState.Indeterminate;
					frontside.AutoCheck = false;
				}

				if((l.Back != null) != backside.Checked)
				{
					backside.ThreeState = true;
					backside.CheckState = CheckState.Indeterminate;
					backside.AutoCheck = false;
				}

				if(l.Front != null)
				{
					if(!string.IsNullOrEmpty(fronthigh.TextureName) && fronthigh.TextureName != l.Front.HighTexture) 
					{
						if(!fronthigh.Required && l.Front.HighRequiredForWarning()) fronthigh.Required = true;
						fronthigh.MultipleTextures = true;
						fronthigh.TextureName = string.Empty;
					}
					if(!frontmid.Required && l.Front.MiddleRequiredForWarning()) frontmid.Required = true;
					if(!string.IsNullOrEmpty(frontmid.TextureName) && frontmid.TextureName != l.Front.MiddleTexture)
					{
						frontmid.MultipleTextures = true;
						frontmid.TextureName = string.Empty;
					}
					if(!string.IsNullOrEmpty(frontlow.TextureName) && frontlow.TextureName != l.Front.LowTexture) 
					{
						if(!frontlow.Required && l.Front.LowRequiredForWarning()) frontlow.Required = true;
						frontlow.MultipleTextures = true;
						frontlow.TextureName = string.Empty;
					}
					if(frontsector.Text != l.Front.Sector.Index.ToString()) frontsector.Text = string.Empty;

					foreach(CheckBox c in flagsFront.Checkboxes) 
					{
						if(c.CheckState == CheckState.Indeterminate) continue;
						if(l.Front.IsFlagSet(c.Tag.ToString()) != c.Checked) 
						{
							c.ThreeState = true;
							c.CheckState = CheckState.Indeterminate;
						}
					}

					foreach(PairedFieldsControl pfc in frontUdmfControls)
						pfc.SetValuesFrom(l.Front.Fields, false);

					if (!string.IsNullOrEmpty(repeatcntFront.Text))
					{
						int repeatcnt = UniFields.GetInteger(l.Front.Fields, "repeatcnt", 0);
						if (repeatcnt != repeatcntFront.GetResult(repeatcnt)) repeatcntFront.Text = string.Empty;
					}

					if (l.Front.Fields.GetValue("lightabsolute", false) != cbLightAbsoluteFront.Checked)
					{
						cbLightAbsoluteFront.ThreeState = true;
						cbLightAbsoluteFront.CheckState = CheckState.Indeterminate;
					}

					frontTextureOffset.SetValues(l.Front.OffsetX, l.Front.OffsetY, false);

					lightfrontupper.SetValues(l.Front, false);
					lightfrontmiddle.SetValues(l.Front, false);
					lightfrontlower.SetValues(l.Front, false);
				}

				if(l.Back != null)
				{
					if(!string.IsNullOrEmpty(backhigh.TextureName) && backhigh.TextureName != l.Back.HighTexture) 
					{
						if(!backhigh.Required && l.Back.HighRequiredForWarning()) backhigh.Required = true;
						backhigh.MultipleTextures = true;
						backhigh.TextureName = string.Empty;
					}
					if(!backmid.Required && l.Back.MiddleRequiredForWarning()) backmid.Required = true;
					if(!string.IsNullOrEmpty(backmid.TextureName) && backmid.TextureName != l.Back.MiddleTexture)
					{
						backmid.MultipleTextures = true;
						backmid.TextureName = string.Empty;
					}
					if(!string.IsNullOrEmpty(backlow.TextureName) && backlow.TextureName != l.Back.LowTexture) 
					{
						if(!backlow.Required && l.Back.LowRequiredForWarning()) backlow.Required = true;
						backlow.MultipleTextures = true;
						backlow.TextureName = string.Empty;
					}
					if(backsector.Text != l.Back.Sector.Index.ToString()) backsector.Text = string.Empty;

					foreach(CheckBox c in flagsBack.Checkboxes) 
					{
						if(c.CheckState == CheckState.Indeterminate) continue;
						if(l.Back.IsFlagSet(c.Tag.ToString()) != c.Checked) 
						{
							c.ThreeState = true;
							c.CheckState = CheckState.Indeterminate;
						}
					}

					foreach(PairedFieldsControl pfc in backUdmfControls)
						pfc.SetValuesFrom(l.Back.Fields, false);

					if (!string.IsNullOrEmpty(repeatcntBack.Text))
					{
						int repeatcnt = UniFields.GetInteger(l.Back.Fields, "repeatcnt", 0);
						if (repeatcnt != repeatcntBack.GetResult(repeatcnt)) repeatcntBack.Text = string.Empty;
					}

					if (!string.IsNullOrEmpty(lightBack.Text))
					{
						int light = UniFields.GetInteger(l.Back.Fields, "light", 0);
						if (light != lightBack.GetResult(light))
							lightBack.Text = string.Empty;
					}

					if (l.Back.Fields.GetValue("lightabsolute", false) != cbLightAbsoluteBack.Checked)
					{
						cbLightAbsoluteBack.ThreeState = true;
						cbLightAbsoluteBack.CheckState = CheckState.Indeterminate;
					}

					backTextureOffset.SetValues(l.Back.OffsetX, l.Back.OffsetY, false);

					lightbackupper.SetValues(l.Back, false);
					lightbackmiddle.SetValues(l.Back, false);
					lightbacklower.SetValues(l.Back, false);
				}

				linedefprops.Add(new LinedefProperties(l));
			}

			tagsselector.SetValues(lines);
			firstIdentificationTag = tagsselector.TryGetFirstTagIncludingZero(out int firstTag) ? (int?)firstTag : null;
			ResetNoActionArguments();
			
			backhigh.Refresh();
			backmid.Refresh();
			backlow.Refresh();
			fronthigh.Refresh();
			frontmid.Refresh();
			frontlow.Refresh();
			UpdateInvisibleFOFPreviewAlphaControl();

			preventchanges = false;

			argscontrol.UpdateScriptControls();
			actionhelp.UpdateAction(action.GetValue());
			commenteditor.FinishSetup();

			resetfrontlight.Visible = (cbLightAbsoluteFront.CheckState != CheckState.Unchecked || lightFront.GetResult(0) != 0);
			resetbacklight.Visible = (cbLightAbsoluteBack.CheckState != CheckState.Unchecked || lightBack.GetResult(0) != 0);
			if (alpha.Text == "1") resetalpha.Visible = false;

			lightfrontupper.FinalizeSetup();
			lightfrontmiddle.FinalizeSetup();
			lightfrontlower.FinalizeSetup();

			lightbackupper.FinalizeSetup();
			lightbackmiddle.FinalizeSetup();
			lightbacklower.FinalizeSetup();
		}

		public void MakeUndo() 
		{
			if(undocreated) return;
			undocreated = true;

			General.Map.UndoRedo.CreateUndo("Edit " + (lines.Count > 1 ? lines.Count + " linedefs" : "linedef"));

			if(General.Map.FormatInterface.HasCustomFields) 
			{
				foreach(Linedef l in lines)
				{
					l.Fields.BeforeFieldsChange();
					if(l.Front != null) l.Front.Fields.BeforeFieldsChange();
					if(l.Back != null) l.Back.Fields.BeforeFieldsChange();
				}
			}
		}

		/// <summary>
		/// Runs the OnValuesChanged event. Use after updating properties from other controls.
		/// </summary>
		public void ValuesChangedExternal()
		{
			OnValuesChanged?.Invoke(this, EventArgs.Empty);
		}

		private static bool IsSRB2FOFAction(int actionvalue)
		{
			return actionvalue != 0
				&& General.Map.Config.LinedefActions.ContainsKey(actionvalue)
				&& General.Map.Config.LinedefActions[actionvalue].Id.StartsWith("srb2_fof", StringComparison.OrdinalIgnoreCase);
		}

		private List<Linedef> GetInvisibleFOFPreviewLines()
		{
			List<Linedef> result = new List<Linedef>();
			if(lines == null || !General.Map.FormatInterface.HasCustomFields) return result;

			bool applyingfofaction = !action.Empty && IsSRB2FOFAction(action.Value);
			foreach(Linedef line in lines)
				if(applyingfofaction || IsSRB2FOFAction(line.Action)) result.Add(line);

			return result;
		}

		private static void SetInvisibleFOFPreviewAlpha(Linedef line, bool hasvalue, int value)
		{
			string field = Linedef.SRB2_INVISIBLE_FOF_PREVIEW_ALPHA_FIELD;
			if(!hasvalue)
			{
				line.Fields.Remove(field);
				return;
			}

			value = General.Clamp(value, 0, 255);
			if(line.Fields.ContainsKey(field))
				line.Fields[field].Value = value;
			else
				line.Fields.Add(field, new UniValue(UniversalType.Integer, value));
		}

		private void UpdateInvisibleFOFPreviewAlphaControl()
		{
			if(lines == null || linedefprops == null || linedefprops.Count != lines.Count) return;

			List<Linedef> previewlines = GetInvisibleFOFPreviewLines();
			bool visible = previewlines.Count > 0;
			invisiblefofpreviewlabel.Visible = visible;
			invisiblefofpreviewalpha.Visible = visible;
			invisiblefofpreviewhint.Visible = visible;
			resetinvisiblefofpreviewalpha.Visible = visible
				&& previewlines.Any(line => line.Fields.ContainsKey(Linedef.SRB2_INVISIBLE_FOF_PREVIEW_ALPHA_FIELD));
			if(!visible) return;

			int value = previewlines[0].GetSRB2InvisibleFOFPreviewAlpha();
			bool mixed = previewlines.Skip(1).Any(line => line.GetSRB2InvisibleFOFPreviewAlpha() != value);
			syncinginvisiblefofpreviewalpha = true;
			invisiblefofpreviewalpha.Text = mixed ? string.Empty : value.ToString(CultureInfo.CurrentCulture);
			syncinginvisiblefofpreviewalpha = false;
		}

		private void UpdateFOFRenderPreview()
		{
			if(preventchanges || updatingactionarguments || lines == null
				|| !(General.Editing.Mode is VisualModes.VisualMode)) return;

			var previews = new Dictionary<Linedef, int[]>();
			int offset = 0;
			foreach(Linedef line in lines)
			{
				if(IsSRB2FOFAction(line.Action) && (action.Empty || action.Value == line.Action))
				{
					int[] values = (int[])line.Args.Clone();
					bool changed = waterPlanesHidden && line.Action == WaterFofAction;
					for(int i = FirstFofRenderArgument; i <= LastFofRenderArgument; i++)
					{
						if(!General.Map.Config.LinedefActions[line.Action].Args[i].Used) continue;
						values[i] = argscontrol.GetArgument(i).GetResult(line.Args[i], offset);
						changed |= values[i] != line.Args[i];
					}
					if(changed) previews.Add(line, values);
				}
				offset++;
			}

			if(previews.Count == 0 && !previewingfofarguments) return;
			previewingfofarguments = previews.Count > 0;
			OnValuesChanged?.Invoke(this, new FOFRenderPreviewEventArgs(previews, waterPlanesHidden));
		}

		private bool BrowseWaterFlags()
		{
			if(action.Empty || displayedAction != WaterFofAction || !General.Map.UDMF
				|| !string.Equals(General.Map.Config.EngineName, "srb2", StringComparison.OrdinalIgnoreCase)
				|| !General.Map.Config.LinedefActions.ContainsKey(CustomFofAction)) return false;

			ArgumentBox argument = argscontrol.GetArgument(FofFlagsArgument);
			EnumList flags = General.Map.Config.LinedefActions[WaterFofAction].Args[FofFlagsArgument].Enum;
			int mask = 0;
			foreach(EnumItem flag in flags) mask |= flag.GetIntValue();
			int current = argument.GetResult(0);
			using(var dialog = new BitFlagsForm())
			{
				dialog.Setup(flags, current);
				CheckBox hidePlanes = dialog.AddOption("Don't render planes (save as Custom FOF)", waterPlanesHidden);
				if(dialog.ShowDialog(argument) == DialogResult.OK)
				{
					waterPlanesHidden = hidePlanes.Checked;
					if(dialog.Value != (current & mask)) argument.SetValue((current & ~mask) | dialog.Value);
					else UpdateFOFRenderPreview();
				}
			}
			return true;
		}

		private void ApplyWaterPlaneSetting(Linedef line)
		{
			if(line.Action == WaterFofAction && waterPlanesHidden)
			{
				line.Action = CustomFofAction;
				line.Args[FofFlagsArgument] = GetWaterFlagsWithoutPlanes(line.Args[FofFlagsArgument]);
			}
		}

		private static int GetWaterFlagsWithoutPlanes(int waterFlags)
		{
			var flags = SRB2FofFlags.Exists | SRB2FofFlags.Swimmable | SRB2FofFlags.BothPlanes |
				SRB2FofFlags.CutExtra | SRB2FofFlags.Extra | SRB2FofFlags.CutSprites;
			if((waterFlags & 1) == 0) flags |= SRB2FofFlags.RenderSides | SRB2FofFlags.AllSides;
			if((waterFlags & 2) != 0) flags |= SRB2FofFlags.DoubleShadow;
			if((waterFlags & 4) != 0) flags |= SRB2FofFlags.ColormapOnly;
			if((waterFlags & 8) == 0) flags |= SRB2FofFlags.Ripple;
			if((waterFlags & 16) != 0) flags |= SRB2FofFlags.GooWater;
			if((waterFlags & 32) != 0) flags |= SRB2FofFlags.Splat;
			return (int)flags;
		}

		private void NotifyInvisibleFOFPreviewAlphaChanged()
		{
			invisiblefofpreviewalphachanged = true;
			notifyinginvisiblefofpreviewalpha = true;
			OnValuesChanged?.Invoke(this, EventArgs.Empty);
			notifyinginvisiblefofpreviewalpha = false;
		}

		/// <summary>
		/// Enables or disables controls depending on if their tag is one of the UDMF fields set in the game config.
		/// </summary>
		/// <param name="control">Control to process</param>
		private void DoUDMFControls(Control control, List<UniversalFieldInfo> info)
		{
			if (control.Tag is string name && !string.IsNullOrWhiteSpace(name))
			{
				EnableDisableControlAndChildren(control, info.Any(f => f.Name == name));
			}
			else
			{
				foreach (Control c in control.Controls)
					DoUDMFControls(c, info);
			}
		}

		/// <summary>
		/// Enables or disables a control and all its children.
		/// </summary>
		/// <param name="control">Control the enable or disable</param>
		/// <param name="state">If to enable or disable</param>
		private void EnableDisableControlAndChildren(Control control, bool state)
		{
			control.Enabled = state;

			foreach (Control c in control.Controls)
				EnableDisableControlAndChildren(c, state);
		}

		#endregion

		#region ================== Events

		private void apply_Click(object sender, EventArgs e)
		{
			if((action.Value < General.Map.FormatInterface.MinAction) || (action.Value > General.Map.FormatInterface.MaxAction))
			{
				General.ShowWarningMessage("Linedef action must be between " + General.Map.FormatInterface.MinAction + " and " + General.Map.FormatInterface.MaxAction + ".", MessageBoxButtons.OK);
				return;
			}

			action_ValueChanges(action, EventArgs.Empty);
			MakeUndo();

			
			int offset = 0;
			bool noAction = HasNoAction;
			foreach(Linedef l in lines)
			{			
				bool clearArguments = noAction && l.Action != 0;
				if(!action.Empty) l.Action = action.Value;

				if(clearArguments) Array.Clear(l.Args, 0, l.Args.Length);
				argscontrol.Apply(l, offset++);
				ApplyWaterPlaneSetting(l);
				
				if((l.Front != null) && (frontside.CheckState == CheckState.Unchecked))
				{
					l.Front.Dispose();
				}
				else if(frontside.CheckState == CheckState.Checked)
				{
					int index = (l.Front != null ? l.Front.Sector.Index : -1);
					index = frontsector.GetResult(index);
					if((index > -1) && (index < General.Map.Map.Sectors.Count))
					{
						Sector s = (General.Map.Map.GetSectorByIndex(index) ?? General.Map.Map.CreateSector());
						if(s != null)
						{
							if(l.Front == null) General.Map.Map.CreateSidedef(l, true, s);

							if(l.Front != null && l.Front.Sector != s) l.Front.SetSector(s);
						}
					}
				}

				if((l.Back != null) && (backside.CheckState == CheckState.Unchecked))
				{
					l.Back.Dispose();
				}
				else if(backside.CheckState == CheckState.Checked)
				{
					int index = (l.Back != null ? l.Back.Sector.Index : -1);
					index = backsector.GetResult(index);
					if((index > -1) && (index < General.Map.Map.Sectors.Count))
					{
						Sector s = (General.Map.Map.GetSectorByIndex(index) ?? General.Map.Map.CreateSector());
						if(s != null)
						{
							if(l.Back == null) General.Map.Map.CreateSidedef(l, false, s);
							
							if(l.Back != null && l.Back.Sector != s) l.Back.SetSector(s);
						}
					}
				}

				fieldslist.Apply(l.Fields);
				commenteditor.Apply(l.Fields);
			}

			tagsselector.ApplyTo(lines);

			General.Map.Data.UpdateUsedTextures();
			
			General.Map.IsChanged = true;
			this.DialogResult = DialogResult.OK;
			if(OnValuesChanged != null)	OnValuesChanged(this, EventArgs.Empty);
			this.Close();
		}

		private void cancel_Click(object sender, EventArgs e)
		{
			if (undocreated)
			{
				General.Map.UndoRedo.WithdrawUndo();

				if (General.Map.IsChanged && oldmapischanged == false)
					General.Map.ForceMapIsChangedFalse();
			}

			if(invisiblefofpreviewalphachanged) NotifyInvisibleFOFPreviewAlphaChanged();
			
			this.DialogResult = DialogResult.Cancel;
			this.Close();
		}

		private void frontside_CheckStateChanged(object sender, EventArgs e) 
		{
			frontgroup.Enabled = (frontside.CheckState != CheckState.Unchecked);
			tabfront.ImageIndex = (frontside.CheckState == CheckState.Unchecked ? 1 : 0);
		}

		private void backside_CheckStateChanged(object sender, EventArgs e) 
		{
			backgroup.Enabled = (backside.CheckState != CheckState.Unchecked);
			tabback.ImageIndex = (backside.CheckState == CheckState.Unchecked ? 1 : 0);
		}

		private void action_ValueChanges(object sender, EventArgs e)
		{
			int value = action.Value;
			int showaction = General.Map.Config.LinedefActions.ContainsKey(value) ? value : 0;
			if(showaction == displayedAction)
			{
				if(!preventchanges && displayedNoAction != HasNoAction) ResetNoActionArguments();
				return;
			}
			displayedAction = showaction;
			waterPlanesHidden = false;

			updatingactionarguments = true;
			try
			{
				argscontrol.UpdateAction(showaction, preventchanges);

				if(!preventchanges)
				{

					if(tagsselector.TryGetFirstTag(out int targettag))
					{
						if(action.Value == 412)
							argscontrol.SetFirstThingTagArgument(targettag);
						else
							argscontrol.SetFirstSectorTagArgumentIfEmpty(targettag);
					}

					argscontrol.UpdateScriptControls();
					actionhelp.UpdateAction(showaction);
					ResetNoActionArguments();
				}
			}
			finally
			{
				updatingactionarguments = false;
			}

			UpdateInvisibleFOFPreviewAlphaControl();
			UpdateFOFRenderPreview();
		}

		private void tagsselector_OnValueChanged(object sender, EventArgs e)
		{
			if(preventchanges || lines == null) return;
			int? target = tagsselector.TryGetFirstTagIncludingZero(out int tag) ? (int?)tag : null;
			if(target == firstIdentificationTag) return;
			firstIdentificationTag = target;
			if(!target.HasValue || action.Empty) return;

			if(action.Value == 412)
				argscontrol.SetFirstThingTagArgument(target.Value);
			else if(IsSRB2FOFAction(action.Value))
				argscontrol.SetFirstSectorTagArgument(target.Value);
		}

		private void browseaction_Click(object sender, EventArgs e)
		{
			action.Value = ActionBrowserForm.BrowseAction(this, action.Value);
		}

		private void tabcustom_MouseEnter(object sender, EventArgs e) 
		{
			fieldslist.Focus();
		}

		private void LinedefEditForm_FormClosing(object sender, FormClosingEventArgs e) 
		{
			General.Settings.WriteSetting("windows." + configname + ".activetab", tabs.SelectedIndex);

			General.Settings.WriteSetting("windows." + configname + ".linkfronttopscale", pfcFrontScaleTop.LinkValues);
			General.Settings.WriteSetting("windows." + configname + ".linkfrontmidscale", pfcFrontScaleMid.LinkValues);
			General.Settings.WriteSetting("windows." + configname + ".linkfrontbottomscale", pfcFrontScaleBottom.LinkValues);
			General.Settings.WriteSetting("windows." + configname + ".linkbacktopscale", pfcBackScaleTop.LinkValues);
			General.Settings.WriteSetting("windows." + configname + ".linkbackmidscale", pfcBackScaleMid.LinkValues);
			General.Settings.WriteSetting("windows." + configname + ".linkbackbottomscale", pfcBackScaleBottom.LinkValues);
		}

		private void LinedefEditForm_HelpRequested(object sender, HelpEventArgs hlpevent)
		{
			General.ShowHelp("w_linedefedit.html");
			hlpevent.Handled = true;
		}

		#endregion

		#region ================== mxd. Realtime events (linedef)

		private void cbRenderStyle_SelectedIndexChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();

			foreach(Linedef l in lines)
				UniFields.SetString(l.Fields, "renderstyle", renderstyles[renderStyle.SelectedIndex], "translucent");

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}
		
		private void alpha_WhenTextChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();
			int i = 0;

			if(string.IsNullOrEmpty(alpha.Text)) 
			{
				foreach(Linedef l in lines) 
					UniFields.SetFloat(l.Fields, "alpha", linedefprops[i++].Alpha, 1.0);
			} 
			else
			{
				foreach(Linedef l in lines) 
				{
					double value = General.Clamp(alpha.GetResultFloat(l.Fields.GetValue("alpha", 1.0)), 0.0, 1.0);
					UniFields.SetFloat(l.Fields, "alpha", value, 1.0);
				}
			}

			resetalpha.Visible = (alpha.GetResultFloat(1.0) != 1.0);

			General.Map.IsChanged = true;
			if(OnValuesChanged != null)	OnValuesChanged(this, EventArgs.Empty);
		}

		private void resetalpha_Click(object sender, EventArgs e)
		{
			alpha.Focus();
			alpha.Text = "1";
		}

		private void invisiblefofpreviewalpha_WhenTextChanged(object sender, EventArgs e)
		{
			if(preventchanges || syncinginvisiblefofpreviewalpha) return;

			List<Linedef> previewlines = GetInvisibleFOFPreviewLines();
			if(previewlines.Count == 0) return;

			MakeUndo();
			invisiblefofpreviewalpha.ResetIncrementStep();
			HashSet<Linedef> previewset = new HashSet<Linedef>(previewlines);
			if(string.IsNullOrEmpty(invisiblefofpreviewalpha.Text))
			{
				int index = 0;
				foreach(Linedef line in lines)
				{
					if(previewset.Contains(line))
					{
						LinedefProperties original = linedefprops[index];
						SetInvisibleFOFPreviewAlpha(line, original.HasInvisibleFOFPreviewAlpha,
							original.InvisibleFOFPreviewAlpha);
					}
					index++;
				}
			}
			else
			{
				int value = General.Clamp(invisiblefofpreviewalpha.GetResult(
					General.Settings.SRB2InvisibleFOFAlpha), 0, 255);
				syncinginvisiblefofpreviewalpha = true;
				invisiblefofpreviewalpha.Text = value.ToString(CultureInfo.CurrentCulture);
				syncinginvisiblefofpreviewalpha = false;
				foreach(Linedef line in previewlines) SetInvisibleFOFPreviewAlpha(line, true, value);
			}

			resetinvisiblefofpreviewalpha.Visible = previewlines.Any(line =>
				line.Fields.ContainsKey(Linedef.SRB2_INVISIBLE_FOF_PREVIEW_ALPHA_FIELD));
			General.Map.IsChanged = true;
			NotifyInvisibleFOFPreviewAlphaChanged();
		}

		private void resetinvisiblefofpreviewalpha_Click(object sender, EventArgs e)
		{
			if(preventchanges) return;
			List<Linedef> previewlines = GetInvisibleFOFPreviewLines();
			if(previewlines.Count == 0) return;

			MakeUndo();
			foreach(Linedef line in previewlines) SetInvisibleFOFPreviewAlpha(line, false, 0);

			syncinginvisiblefofpreviewalpha = true;
			invisiblefofpreviewalpha.Text = General.Settings.SRB2InvisibleFOFAlpha.ToString(CultureInfo.CurrentCulture);
			syncinginvisiblefofpreviewalpha = false;
			resetinvisiblefofpreviewalpha.Visible = false;
			General.Map.IsChanged = true;
			NotifyInvisibleFOFPreviewAlphaChanged();
		}

		private void flags_OnValueChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();

			if(!ApplyPeggingFlag()) ApplyLinedefFlags();

			General.Map.IsChanged = true;
			OnValuesChanged?.Invoke(this, EventArgs.Empty);
		}

		private void ApplyLinedefFlags()
		{
			int i = 0;
			foreach(Linedef l in lines)
			{
				foreach(CheckBox c in flags.Checkboxes)
				{
					if(IsSurfaceFlag(c)) continue;
					string flag = c.Tag.ToString();
					if(flag == General.Map.Config.LowerUnpeggedFlag && lowerPeggingHint != null) continue;
					if(c.CheckState == CheckState.Checked)
						l.SetFlag(c.Tag.ToString(), true);
					else if(c.CheckState == CheckState.Unchecked)
						l.SetFlag(c.Tag.ToString(), false);
					else if(linedefprops[i].Flags.ContainsKey(c.Tag.ToString()))
						l.SetFlag(c.Tag.ToString(), linedefprops[i].Flags[c.Tag.ToString()]);
					else
						l.SetFlag(c.Tag.ToString(), false);
				}

				i++;
			}
		}

		private void executordelay_WhenTextChanged(object sender, EventArgs e)
		{
			if(preventchanges || syncingexecutordelay) return;

			syncingexecutordelay = true;
			if(string.IsNullOrEmpty(executordelay.Text) || executordelay.CheckIsRelative())
				executordelayseconds.Text = string.Empty;
			else
				executordelayseconds.Text = FormatExecutorDelaySeconds(executordelay.GetResult(0, 0));
			syncingexecutordelay = false;

			ApplyExecutorDelayFromTics();
		}

		private void executordelayseconds_WhenTextChanged(object sender, EventArgs e)
		{
			if(preventchanges || syncingexecutordelay) return;

			syncingexecutordelay = true;
			if(string.IsNullOrEmpty(executordelayseconds.Text))
			{
				executordelay.Text = string.Empty;
			}
			else
			{
				double seconds = Math.Max(0.0, executordelayseconds.GetResultFloat(0.0, 0));
				double rawtics = Math.Round(seconds * SRB2_TICS_PER_SECOND, MidpointRounding.AwayFromZero);
				int tics = (int)Math.Min(int.MaxValue, rawtics);
				executordelay.Text = tics.ToString(CultureInfo.CurrentCulture);
			}
			syncingexecutordelay = false;

			ApplyExecutorDelayFromTics();
		}

		private void ApplyExecutorDelayFromTics()
		{
			MakeUndo();
			int i = 0;

			executordelay.ResetIncrementStep();

			if (string.IsNullOrEmpty(executordelay.Text))
			{
				foreach (Linedef l in lines)
					UniFields.SetInteger(l.Fields, "executordelay", linedefprops[i++].ExecutorDelay, 0);
			}
			else
			{
				foreach (Linedef l in lines)
				{
					UniFields.SetInteger(l.Fields, "executordelay", executordelay.GetResult(linedefprops[i++].ExecutorDelay), 0);
				}
			}

			General.Map.IsChanged = true;
			if (OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private static string FormatExecutorDelaySeconds(int tics)
		{
			return (Math.Max(0, tics) / SRB2_TICS_PER_SECOND).ToString("0.######", CultureInfo.CurrentCulture);
		}

		#endregion

		#region ================== mxd. Realtime events (sides)

		#region Repeatcnt changed

		private void repeatcntFront_WhenTextChanged(object sender, EventArgs e)
		{
			if (preventchanges) return;
			MakeUndo();
			int i = 0;

			repeatcntFront.ResetIncrementStep();

			if (string.IsNullOrEmpty(repeatcntFront.Text))
			{
				foreach (Linedef l in lines)
				{
					if (l.Front != null)
						UniFields.SetInteger(l.Front.Fields, "repeatcnt", (linedefprops[i].Front != null ? linedefprops[i].Front.RepeatCount : 0), 0);
					i++;
				}
			}
			else
			{
				foreach (Linedef l in lines)
				{
					if (l.Front != null)
					{
						int value = repeatcntFront.GetResult((linedefprops[i].Front != null ? linedefprops[i].Front.RepeatCount : 0));
						UniFields.SetInteger(l.Front.Fields, "repeatcnt", value, 0);
					}
					i++;
				}
			}

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void repeatcntBack_WhenTextChanged(object sender, EventArgs e)
		{
			if (preventchanges) return;
			MakeUndo();
			int i = 0;

			repeatcntBack.ResetIncrementStep();

			if (string.IsNullOrEmpty(repeatcntBack.Text))
			{
				foreach (Linedef l in lines)
				{
					if (l.Back != null)
						UniFields.SetInteger(l.Back.Fields, "repeatcnt", (linedefprops[i].Back != null ? linedefprops[i].Back.RepeatCount : 0), 0);
					i++;
				}
			}
			else
			{
				foreach (Linedef l in lines)
				{
					if (l.Back != null)
					{
						int value = repeatcntBack.GetResult((linedefprops[i].Back != null ? linedefprops[i].Back.RepeatCount : 0));
						UniFields.SetInteger(l.Back.Fields, "repeatcnt", value, 0);
					}
					i++;
				}
			}

			General.Map.IsChanged = true;
			if (OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		#endregion

		#region Custom fields changed

		private void customfrontbutton_Click(object sender, EventArgs e) 
		{
			List<MapElement> sides = new List<MapElement>(lines.Count);
			foreach(Linedef l in lines) if(l.Front != null) sides.Add(l.Front);

			if(!CustomFieldsForm.ShowDialog(this, MakeUndo, "Front side custom fields", "sidedef", sides, General.Map.Config.SidedefFields)) return;

			Sidedef fs = General.GetByIndex(sides, 0) as Sidedef;

			foreach(PairedFieldsControl pfc in frontUdmfControls)
				pfc.SetValuesFrom(fs.Fields, true);

			repeatcntFront.Text = UniFields.GetInteger(fs.Fields, "repeatcnt", 0).ToString();

			lightFront.Text = UniFields.GetInteger(fs.Fields, "light", 0).ToString();
			cbLightAbsoluteFront.ThreeState = false;
			cbLightAbsoluteFront.Checked = fs.Fields.GetValue("lightabsolute", false);

			foreach (CheckBox c in flagsFront.Checkboxes)
				if(fs.Flags.ContainsKey(c.Tag.ToString())) c.Checked = fs.Flags[c.Tag.ToString()];

			foreach(Sidedef s in sides)
			{
				foreach(PairedFieldsControl pfc in frontUdmfControls)
					pfc.SetValuesFrom(s.Fields, false);

				if (!string.IsNullOrEmpty(repeatcntFront.Text))
				{
					int repeatcnt = UniFields.GetInteger(s.Fields, "repeatcnt", 0);
					if (repeatcnt != repeatcntFront.GetResult(repeatcnt)) repeatcntFront.Text = string.Empty;
				}

				if (!string.IsNullOrEmpty(lightFront.Text))
				{
					int light = UniFields.GetInteger(s.Fields, "light", 0);
					if (light != lightFront.GetResult(light)) lightFront.Text = string.Empty;
				}

				if (s.Fields.GetValue("lightabsolute", false) != cbLightAbsoluteFront.Checked)
				{
					cbLightAbsoluteFront.ThreeState = true;
					cbLightAbsoluteFront.CheckState = CheckState.Indeterminate;
				}

				foreach (CheckBox c in flagsFront.Checkboxes) 
				{
					if(c.CheckState == CheckState.Indeterminate) continue;

					if(s.Flags.ContainsKey(c.Tag.ToString())) 
					{
						if(s.Flags[c.Tag.ToString()] != c.Checked) 
						{
							c.ThreeState = true;
							c.CheckState = CheckState.Indeterminate;
						}
					}
				}
			}

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void custombackbutton_Click(object sender, EventArgs e) 
		{
			List<MapElement> sides = new List<MapElement>(lines.Count);
			foreach(Linedef l in lines) if(l.Back != null) sides.Add(l.Back);

			if(!CustomFieldsForm.ShowDialog(this, MakeUndo, "Back side custom fields", "sidedef", sides, General.Map.Config.SidedefFields)) return;

			Sidedef fs = General.GetByIndex(sides, 0) as Sidedef;

			foreach(PairedFieldsControl pfc in backUdmfControls)
				pfc.SetValuesFrom(fs.Fields, true);

			repeatcntBack.Text = UniFields.GetInteger(fs.Fields, "repeatcnt", 0).ToString();

			lightBack.Text = UniFields.GetInteger(fs.Fields, "light", 0).ToString();
			cbLightAbsoluteBack.ThreeState = false;
			cbLightAbsoluteBack.Checked = fs.Fields.GetValue("lightabsolute", false);

			foreach (CheckBox c in flagsBack.Checkboxes)
				if(fs.Flags.ContainsKey(c.Tag.ToString())) c.Checked = fs.Flags[c.Tag.ToString()];

			foreach(Sidedef s in sides) 
			{
				foreach(PairedFieldsControl pfc in backUdmfControls)
					pfc.SetValuesFrom(s.Fields, false);

				if (!string.IsNullOrEmpty(repeatcntBack.Text))
				{
					int repeatcnt = UniFields.GetInteger(s.Fields, "repeatcnt", 0);
					if (repeatcnt != repeatcntBack.GetResult(repeatcnt)) repeatcntBack.Text = string.Empty;
				}

				if (!string.IsNullOrEmpty(lightBack.Text))
				{
					int light = UniFields.GetInteger(s.Fields, "light", 0);
					if (light != lightBack.GetResult(light)) lightBack.Text = string.Empty;
				}

				if (s.Fields.GetValue("lightabsolute", false) != cbLightAbsoluteBack.Checked)
				{
					cbLightAbsoluteBack.ThreeState = true;
					cbLightAbsoluteBack.CheckState = CheckState.Indeterminate;
				}

				foreach (CheckBox c in flagsBack.Checkboxes) 
				{
					if(c.CheckState == CheckState.Indeterminate) continue;

					if(s.Flags.ContainsKey(c.Tag.ToString()) && s.Flags[c.Tag.ToString()] != c.Checked) 
					{
						c.ThreeState = true;
						c.CheckState = CheckState.Indeterminate;
					}
				}
			}

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

			#endregion

			#region Texture changed

		private void fronthigh_OnValueChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();

			if(string.IsNullOrEmpty(fronthigh.TextureName)) 
			{
				int i = 0;
				foreach(Linedef l in lines) 
				{
					if(l.Front != null) l.Front.SetTextureHigh(linedefprops[i].Front != null ? linedefprops[i].Front.HighTexture : "-");
					i++;
				}
			}
			else 
			{
				foreach(Linedef l in lines)
				{
					if(l.Front != null) l.Front.SetTextureHigh(fronthigh.GetResult(l.Front.HighTexture));
				}
			}

			General.Map.Data.UpdateUsedTextures();

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void frontmid_OnValueChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();

			if(string.IsNullOrEmpty(frontmid.TextureName)) 
			{
				int i = 0;
				foreach(Linedef l in lines) 
				{
					if(l.Front != null) l.Front.SetTextureMid(linedefprops[i].Front != null ? linedefprops[i].Front.MiddleTexture : "-");
					i++;
				}
			}
			else 
			{
				foreach(Linedef l in lines)
				{
					if(l.Front != null) l.Front.SetTextureMid(frontmid.GetResult(l.Front.MiddleTexture));
				}
			}

			General.Map.Data.UpdateUsedTextures();

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void frontlow_OnValueChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();

			if(string.IsNullOrEmpty(frontlow.TextureName)) 
			{
				int i = 0;
				foreach(Linedef l in lines) 
				{
					if(l.Front != null) l.Front.SetTextureLow(linedefprops[i].Front != null ? linedefprops[i].Front.LowTexture : "-");
					i++;
				}
			}
			else
			{
				foreach(Linedef l in lines)
				{
					if(l.Front != null) l.Front.SetTextureLow(frontlow.GetResult(l.Front.LowTexture));
				}
			}

			General.Map.Data.UpdateUsedTextures();

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void backhigh_OnValueChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();

			if(string.IsNullOrEmpty(backhigh.TextureName)) 
			{
				int i = 0;
				foreach(Linedef l in lines) 
				{
					if(l.Back != null) l.Back.SetTextureHigh(linedefprops[i].Back != null ? linedefprops[i].Back.HighTexture : "-");
					i++;
				}
			}
			else 
			{
				foreach(Linedef l in lines)
				{
					if(l.Back != null) l.Back.SetTextureHigh(backhigh.GetResult(l.Back.HighTexture));
				}
			}

			General.Map.Data.UpdateUsedTextures();

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void backmid_OnValueChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();

			if(string.IsNullOrEmpty(backmid.TextureName)) 
			{
				int i = 0;
				foreach(Linedef l in lines) 
				{
					if(l.Back != null) l.Back.SetTextureMid(linedefprops[i].Back != null ? linedefprops[i].Back.MiddleTexture : "-");
					i++;
				}
			}
			else
			{
				foreach(Linedef l in lines)
				{
					if(l.Back != null) l.Back.SetTextureMid(backmid.GetResult(l.Back.MiddleTexture));
				}
			}

			General.Map.Data.UpdateUsedTextures();

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void backlow_OnValueChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();

			if(string.IsNullOrEmpty(backlow.TextureName)) 
			{
				int i = 0;
				foreach(Linedef l in lines) 
				{
					if(l.Back != null) l.Back.SetTextureLow(linedefprops[i].Back != null ? linedefprops[i].Back.LowTexture : "-");
					i++;
				}
			}
			else 
			{
				foreach(Linedef l in lines)
				{
					if(l.Back != null) l.Back.SetTextureLow(backlow.GetResult(l.Back.LowTexture));
				}
			}

			General.Map.Data.UpdateUsedTextures();

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		#endregion

		#region Brightness changed

		private void lightFront_WhenTextChanged(object sender, EventArgs e)
		{
			if (preventchanges) return;
			MakeUndo();
			int i = 0;

			lightFront.ResetIncrementStep();

			if (string.IsNullOrEmpty(lightFront.Text))
			{
				foreach (Linedef l in lines)
				{
					if (l.Front != null)
						UniFields.SetInteger(l.Front.Fields, "light", (linedefprops[i].Front != null ? linedefprops[i].Front.Brightness : 0), 0);
					i++;
				}
			}
			else
			{
				foreach (Linedef l in lines)
				{
					if (l.Front != null)
					{
						bool absolute = false;
						switch (cbLightAbsoluteFront.CheckState)
						{
							case CheckState.Indeterminate:
								absolute = l.Front.Fields.GetValue("lightabsolute", false);
								break;
							case CheckState.Checked:
								absolute = true;
								break;
						}

						int value = General.Clamp(lightFront.GetResult((linedefprops[i].Front != null ? linedefprops[i].Front.Brightness : 0)), (absolute ? 0 : -255), 255);
						UniFields.SetInteger(l.Front.Fields, "light", value, 0);
					}
					i++;
				}
			}

			resetfrontlight.Visible = (cbLightAbsoluteFront.CheckState != CheckState.Unchecked || lightFront.Text != "0");
			General.Map.IsChanged = true;
			if (OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void lightBack_WhenTextChanged(object sender, EventArgs e)
		{
			if (preventchanges) return;
			MakeUndo();
			int i = 0;

			if (string.IsNullOrEmpty(lightBack.Text))
			{
				foreach (Linedef l in lines)
				{
					if (l.Back != null)
						UniFields.SetInteger(l.Back.Fields, "light", (linedefprops[i].Back != null ? linedefprops[i].Back.Brightness : 0), 0);
					i++;
				}
			}
			else
			{
				foreach (Linedef l in lines)
				{
					if (l.Back != null)
					{
						bool absolute = false;
						switch (cbLightAbsoluteBack.CheckState)
						{
							case CheckState.Indeterminate:
								absolute = l.Back.Fields.GetValue("lightabsolute", false);
								break;
							case CheckState.Checked:
								absolute = true;
								break;
						}

						int value = General.Clamp(lightBack.GetResult((linedefprops[i].Back != null ? linedefprops[i].Back.Brightness : 0)), (absolute ? 0 : -255), 255);
						UniFields.SetInteger(l.Back.Fields, "light", value, 0);
					}
					i++;
				}
			}

			resetbacklight.Visible = (cbLightAbsoluteBack.CheckState != CheckState.Unchecked || lightBack.Text != "0");
			General.Map.IsChanged = true;
			if (OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void cbLightAbsoluteFront_CheckedChanged(object sender, EventArgs e)
		{
			if (preventchanges) return;
			MakeUndo();

			if (cbLightAbsoluteFront.Checked)
			{
				foreach (Linedef l in lines)
				{
					if (l.Front == null) continue;
					l.Front.Fields["lightabsolute"] = new UniValue(UniversalType.Boolean, true);
				}
			}
			else if (cbLightAbsoluteFront.CheckState == CheckState.Indeterminate)
			{
				int i = 0;

				foreach (Linedef l in lines)
				{
					if (l.Front != null)
					{
						if (linedefprops[i].Front != null && linedefprops[i].Front.AbsoluteBrightness)
						{
							l.Front.Fields["lightabsolute"] = new UniValue(UniversalType.Boolean, true);
						}
						else if (l.Front.Fields.ContainsKey("lightabsolute"))
						{
							l.Front.Fields.Remove("lightabsolute");
						}
					}
					i++;
				}
			}
			else
			{
				foreach (Linedef l in lines)
				{
					if (l.Front == null) continue;
					if (l.Front.Fields.ContainsKey("lightabsolute")) l.Front.Fields.Remove("lightabsolute");
				}
			}

			resetfrontlight.Visible = (cbLightAbsoluteFront.CheckState != CheckState.Unchecked || lightFront.Text != "0");
			General.Map.IsChanged = true;
			if (OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void cbLightAbsoluteBack_CheckedChanged(object sender, EventArgs e)
		{
			if (preventchanges) return;
			MakeUndo();

			if (cbLightAbsoluteBack.Checked)
			{
				foreach (Linedef l in lines)
				{
					if (l.Back == null) continue;
					l.Back.Fields["lightabsolute"] = new UniValue(UniversalType.Boolean, true);
				}
			}
			else if (cbLightAbsoluteBack.CheckState == CheckState.Indeterminate)
			{
				int i = 0;

				foreach (Linedef l in lines)
				{
					if (l.Back != null)
					{
						if (linedefprops[i].Back != null && linedefprops[i].Back.AbsoluteBrightness)
						{
							l.Back.Fields["lightabsolute"] = new UniValue(UniversalType.Boolean, true);
						}
						else if (l.Back.Fields.ContainsKey("lightabsolute"))
						{
							l.Back.Fields.Remove("lightabsolute");
						}
					}
					i++;
				}
			}
			else
			{
				foreach (Linedef l in lines)
				{
					if (l.Back == null) continue;
					if (l.Back.Fields.ContainsKey("lightabsolute")) l.Back.Fields.Remove("lightabsolute");
				}
			}

			resetbacklight.Visible = (cbLightAbsoluteBack.CheckState != CheckState.Unchecked || lightBack.Text != "0");
			General.Map.IsChanged = true;
			if (OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void resetfrontlight_Click(object sender, EventArgs e)
		{
			MakeUndo();

			preventchanges = true;

			cbLightAbsoluteFront.Checked = false;
			lightFront.Text = "0";

			foreach (Linedef l in lines)
			{
				if (l.Front == null) continue;
				if (l.Front.Fields.ContainsKey("lightabsolute")) l.Front.Fields.Remove("lightabsolute");
				if (l.Front.Fields.ContainsKey("light")) l.Front.Fields.Remove("light");
			}

			preventchanges = false;

			resetfrontlight.Visible = false;
			lightFront.Focus();
			General.Map.IsChanged = true;
			if (OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void resetbacklight_Click(object sender, EventArgs e)
		{
			MakeUndo();

			preventchanges = true;

			cbLightAbsoluteBack.Checked = false;
			lightBack.Text = "0";

			foreach (Linedef l in lines)
			{
				if (l.Back == null) continue;
				if (l.Back.Fields.ContainsKey("lightabsolute")) l.Back.Fields.Remove("lightabsolute");
				if (l.Back.Fields.ContainsKey("light")) l.Back.Fields.Remove("light");
			}

			preventchanges = false;

			resetbacklight.Visible = false;
			lightBack.Focus();
			General.Map.IsChanged = true;
			if (OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		#endregion

		#region Global texture offsets changed

		private void frontTextureOffset_OnValuesChanged(object sender, EventArgs e)
		{
			if(preventchanges) return;
			MakeUndo();
			int i = 0;

			frontTextureOffset.ResetIncrementStep();

			foreach (Linedef l in lines) 
			{
				if(l.Front != null) 
				{
					if(linedefprops[i].Front != null) 
					{
						l.Front.OffsetX = frontTextureOffset.GetValue1(linedefprops[i].Front.OffsetX);
						l.Front.OffsetY = frontTextureOffset.GetValue2(linedefprops[i].Front.OffsetY);
					} 
					else 
					{
						l.Front.OffsetX = frontTextureOffset.GetValue1(0);
						l.Front.OffsetY = frontTextureOffset.GetValue2(0);
					}
				}

				i++;
			}

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void backTextureOffset_OnValuesChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();
			int i = 0;

			backTextureOffset.ResetIncrementStep();

			foreach (Linedef l in lines) 
			{
				if(l.Back != null) 
				{
					if(linedefprops[i].Back != null) 
					{
						l.Back.OffsetX = backTextureOffset.GetValue1(linedefprops[i].Back.OffsetX);
						l.Back.OffsetY = backTextureOffset.GetValue2(linedefprops[i].Back.OffsetY);
					} 
					else 
					{
						l.Back.OffsetX = backTextureOffset.GetValue1(0);
						l.Back.OffsetY = backTextureOffset.GetValue2(0);
					}
				}

				i++;
			}
			
			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

			#endregion

			#region Texture offsets changed

		private void pfcFrontOffsetTop_OnValuesChanged(object sender, EventArgs e)
		{
			if(preventchanges) return;
			MakeUndo();
			int i = 0;

			pfcFrontOffsetTop.ResetIncrementStep();

			foreach (Linedef l in lines) 
			{
				if(l.Front != null) 
				{
					double oldX = linedefprops[i].Front != null ? linedefprops[i].Front.OffsetTopX : 0f;
					double oldY = linedefprops[i].Front != null ? linedefprops[i].Front.OffsetTopY : 0f;
					pfcFrontOffsetTop.ApplyTo(l.Front.Fields, General.Map.FormatInterface.MinTextureOffset, General.Map.FormatInterface.MaxTextureOffset, oldX, oldY);
				}
				i++;
			}

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void pfcFrontOffsetMid_OnValuesChanged(object sender, EventArgs e)
		{
			if(preventchanges) return;
			MakeUndo();
			int i = 0;

			pfcFrontOffsetMid.ResetIncrementStep();

			foreach (Linedef l in lines) 
			{
				if(l.Front != null) 
				{
					double oldX = linedefprops[i].Front != null ? linedefprops[i].Front.OffsetMidX : 0f;
					double oldY = linedefprops[i].Front != null ? linedefprops[i].Front.OffsetMidY : 0f;
					pfcFrontOffsetMid.ApplyTo(l.Front.Fields, General.Map.FormatInterface.MinTextureOffset, General.Map.FormatInterface.MaxTextureOffset, oldX, oldY);
				}

				i++;
			}

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void pfcFrontOffsetBottom_OnValuesChanged(object sender, EventArgs e)
		{
			if(preventchanges) return;
			MakeUndo();
			int i = 0;

			pfcFrontOffsetBottom.ResetIncrementStep();

			foreach (Linedef l in lines) 
			{
				if(l.Front != null) 
				{
					double oldX = linedefprops[i].Front != null ? linedefprops[i].Front.OffsetBottomX : 0f;
					double oldY = linedefprops[i].Front != null ? linedefprops[i].Front.OffsetBottomY : 0f;
					pfcFrontOffsetBottom.ApplyTo(l.Front.Fields, General.Map.FormatInterface.MinTextureOffset, General.Map.FormatInterface.MaxTextureOffset, oldX, oldY);
				}

				i++;
			}

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void pfcBackOffsetTop_OnValuesChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();
			int i = 0;

			pfcBackOffsetTop.ResetIncrementStep();

			foreach (Linedef l in lines) 
			{
				if(l.Back != null) 
				{
					double oldX = linedefprops[i].Back != null ? linedefprops[i].Back.OffsetTopX : 0f;
					double oldY = linedefprops[i].Back != null ? linedefprops[i].Back.OffsetTopY : 0f;
					pfcBackOffsetTop.ApplyTo(l.Back.Fields, General.Map.FormatInterface.MinTextureOffset, General.Map.FormatInterface.MaxTextureOffset, oldX, oldY);
				}

				i++;
			}

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void pfcBackOffsetMid_OnValuesChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();
			int i = 0;

			pfcBackOffsetMid.ResetIncrementStep();

			foreach (Linedef l in lines) 
			{
				if(l.Back != null) 
				{
					double oldX = linedefprops[i].Back != null ? linedefprops[i].Back.OffsetMidX : 0f;
					double oldY = linedefprops[i].Back != null ? linedefprops[i].Back.OffsetMidY : 0f;
					pfcBackOffsetMid.ApplyTo(l.Back.Fields, General.Map.FormatInterface.MinTextureOffset, General.Map.FormatInterface.MaxTextureOffset, oldX, oldY);
				}

				i++;
			}

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void pfcBackOffsetBottom_OnValuesChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();
			int i = 0;

			pfcBackOffsetBottom.ResetIncrementStep();

			foreach (Linedef l in lines) 
			{
				if(l.Back != null) 
				{
					double oldX = linedefprops[i].Back != null ? linedefprops[i].Back.OffsetBottomX : 0f;
					double oldY = linedefprops[i].Back != null ? linedefprops[i].Back.OffsetBottomY : 0f;
					pfcBackOffsetBottom.ApplyTo(l.Back.Fields, General.Map.FormatInterface.MinTextureOffset, General.Map.FormatInterface.MaxTextureOffset, oldX, oldY);
				}

				i++;
			}

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

			#endregion


			#region Scale changed

		private void pfcFrontScaleTop_OnValuesChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();
			int i = 0;

			pfcFrontScaleTop.ResetIncrementStep();

			foreach (Linedef l in lines) 
			{
				if(l.Front != null) 
				{
					double oldX = linedefprops[i].Front != null ? linedefprops[i].Front.ScaleTopX : 1.0f;
					double oldY = linedefprops[i].Front != null ? linedefprops[i].Front.ScaleTopY : 1.0f;
					pfcFrontScaleTop.ApplyTo(l.Front.Fields, General.Map.FormatInterface.MinTextureOffset, General.Map.FormatInterface.MaxTextureOffset, oldX, oldY);
				}

				i++;
			}

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void pfcFrontScaleMid_OnValuesChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();
			int i = 0;

			pfcFrontScaleMid.ResetIncrementStep();

			foreach (Linedef l in lines) 
			{
				if(l.Front != null) 
				{
					double oldX = linedefprops[i].Front != null ? linedefprops[i].Front.ScaleMidX : 1.0f;
					double oldY = linedefprops[i].Front != null ? linedefprops[i].Front.ScaleMidY : 1.0f;
					pfcFrontScaleMid.ApplyTo(l.Front.Fields, General.Map.FormatInterface.MinTextureOffset, General.Map.FormatInterface.MaxTextureOffset, oldX, oldY);
				}

				i++;
			}

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void pfcFrontScaleBottom_OnValuesChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();
			int i = 0;

			pfcFrontScaleBottom.ResetIncrementStep();

			foreach (Linedef l in lines) 
			{
				if(l.Front != null) 
				{
					double oldX = linedefprops[i].Front != null ? linedefprops[i].Front.ScaleBottomX : 1.0f;
					double oldY = linedefprops[i].Front != null ? linedefprops[i].Front.ScaleBottomY : 1.0f;
					pfcFrontScaleBottom.ApplyTo(l.Front.Fields, General.Map.FormatInterface.MinTextureOffset, General.Map.FormatInterface.MaxTextureOffset, oldX, oldY);
				}

				i++;
			}

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void pfcBackScaleTop_OnValuesChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();
			int i = 0;

			pfcBackScaleTop.ResetIncrementStep();

			foreach (Linedef l in lines) 
			{
				if(l.Back != null) 
				{
					double oldX = linedefprops[i].Back != null ? linedefprops[i].Back.ScaleTopX : 1.0f;
					double oldY = linedefprops[i].Back != null ? linedefprops[i].Back.ScaleTopY : 1.0f;
					pfcBackScaleTop.ApplyTo(l.Back.Fields, General.Map.FormatInterface.MinTextureOffset, General.Map.FormatInterface.MaxTextureOffset, oldX, oldY);
				}

				i++;
			}

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void pfcBackScaleMid_OnValuesChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();
			int i = 0;

			pfcBackScaleMid.ResetIncrementStep();

			foreach (Linedef l in lines) 
			{
				if(l.Back != null) 
				{
					double oldX = linedefprops[i].Back != null ? linedefprops[i].Back.ScaleMidX : 1.0f;
					double oldY = linedefprops[i].Back != null ? linedefprops[i].Back.ScaleMidY : 1.0f;
					pfcBackScaleMid.ApplyTo(l.Back.Fields, General.Map.FormatInterface.MinTextureOffset, General.Map.FormatInterface.MaxTextureOffset, oldX, oldY);
				}

				i++;
			}

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void pfcBackScaleBottom_OnValuesChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();
			int i = 0;

			pfcBackScaleBottom.ResetIncrementStep();

			foreach (Linedef l in lines) 
			{
				if(l.Back != null) 
				{
					double oldX = linedefprops[i].Back != null ? linedefprops[i].Back.ScaleBottomX : 1.0f;
					double oldY = linedefprops[i].Back != null ? linedefprops[i].Back.ScaleBottomY : 1.0f;
					pfcBackScaleBottom.ApplyTo(l.Back.Fields, General.Map.FormatInterface.MinTextureOffset, General.Map.FormatInterface.MaxTextureOffset, oldX, oldY);
				}

				i++;
			}

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

			#endregion

			#region Flags cahnged

		private void flagsFront_OnValueChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();
			int i = 0;

			foreach(Linedef l in lines) 
			{
				if(l.Front == null) continue;
				
				foreach(CheckBox c in flagsFront.Checkboxes) 
				{
					if(c.CheckState == CheckState.Checked)
						l.Front.SetFlag(c.Tag.ToString(), true);
					else if(c.CheckState == CheckState.Unchecked)
						l.Front.SetFlag(c.Tag.ToString(), false);
					else if(linedefprops[i].Front.Flags.ContainsKey(c.Tag.ToString()))
						l.Front.SetFlag(c.Tag.ToString(), linedefprops[i].Front.Flags[c.Tag.ToString()]);
					else
						l.Front.SetFlag(c.Tag.ToString(), false);
				}

				i++;
			}

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void flagsBack_OnValueChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();
			int i = 0;

			foreach(Linedef l in lines) 
			{
				if(l.Back == null) continue;

				foreach(CheckBox c in flagsBack.Checkboxes) 
				{
					if(c.CheckState == CheckState.Checked)
						l.Back.SetFlag(c.Tag.ToString(), true);
					else if(c.CheckState == CheckState.Unchecked)
						l.Back.SetFlag(c.Tag.ToString(), false);
					else if(linedefprops[i].Back.Flags.ContainsKey(c.Tag.ToString()))
						l.Back.SetFlag(c.Tag.ToString(), linedefprops[i].Back.Flags[c.Tag.ToString()]);
					else
						l.Back.SetFlag(c.Tag.ToString(), false);
				}

				i++;
			}

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		#endregion

		#endregion
	}
}
