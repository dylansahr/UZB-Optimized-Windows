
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
using System.Linq;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Actions;
using System.Globalization;
using System.IO;
using CodeImp.DoomBuilder.Rendering;
using Action = CodeImp.DoomBuilder.Actions.Action;

#endregion

namespace CodeImp.DoomBuilder.Windows
{
	internal partial class PreferencesForm : DelayedForm
	{
		#region ================== Constants

		private const float VIEW_DISTANCE_STEP_SIZE = 500.0f;

		#endregion

		#region ================== Variables

		private PreferencesController controller;
		private bool allowapplycontrol;
		private bool disregardshift;
		private bool disregardcontrol;
		private readonly List<ListViewItem> allactionitems;
		private readonly List<int> allactionitemsgroups;

		private bool reloadresources;
		
		#endregion

		#region ================== Properties

		public bool ReloadResources { get { return reloadresources; } }

		#endregion

		#region ================== Constructor

		public PreferencesForm()
		{
			InitializeComponent();
			
			imagebrightness.Value = General.Settings.ImageBrightness;
			doublesidedalpha.Value = General.Clamp((int)Math.Round((1.0f - General.Settings.DoubleSidedAlpha) * 10.0f), doublesidedalpha.Minimum, doublesidedalpha.Maximum);
			activethingsalpha.Value = General.Clamp((int)Math.Round((1.0f - General.Settings.ActiveThingsAlpha) * 10.0f), activethingsalpha.Minimum, activethingsalpha.Maximum);
			inactivethingsalpha.Value = General.Clamp((int)Math.Round((1.0f - General.Settings.InactiveThingsAlpha) * 10.0f), inactivethingsalpha.Minimum, inactivethingsalpha.Maximum);
			hiddenthingsalpha.Value = General.Clamp((int)Math.Round((1.0f - General.Settings.HiddenThingsAlpha) * 10.0f), hiddenthingsalpha.Minimum, hiddenthingsalpha.Maximum);
			defaultviewmode.SelectedIndex = General.Settings.DefaultViewMode;
			fieldofview.Value = General.Clamp(General.Settings.VisualFOV / 10, fieldofview.Minimum, fieldofview.Maximum);
			mousespeed.Value = General.Clamp(General.Settings.MouseSpeed / 100, mousespeed.Minimum, mousespeed.Maximum);
			movespeed.Value = General.Clamp(General.Settings.MoveSpeed / 100, movespeed.Minimum, movespeed.Maximum);
			vertexScale3D.Value = General.Clamp((int)(General.Settings.GZVertexScale3D * 10), vertexScale3D.Minimum, vertexScale3D.Maximum);
			viewdistance.Value = General.Clamp((int)(General.Settings.ViewDistance / VIEW_DISTANCE_STEP_SIZE), viewdistance.Minimum, viewdistance.Maximum);
			invertyaxis.Checked = General.Settings.InvertYAxis;
			autoscrollspeed.Value = General.Clamp(General.Settings.AutoScrollSpeed, autoscrollspeed.Minimum, autoscrollspeed.Maximum);
			zoomfactor.Value = General.Clamp(General.Settings.ZoomFactor, zoomfactor.Minimum, zoomfactor.Maximum);
			animatevisualselection.Checked = General.Settings.AnimateVisualSelection;
			dockersposition.SelectedIndex = General.Settings.DockersPosition;
			collapsedockers.Checked = General.Settings.CollapseDockers;
			toolbar_file.Checked = General.Settings.ToolbarFile;
			toolbar_script.Checked = General.Settings.ToolbarScript;
			toolbar_undo.Checked = General.Settings.ToolbarUndo;
			toolbar_copy.Checked = General.Settings.ToolbarCopy;
			toolbar_prefabs.Checked = General.Settings.ToolbarPrefabs;
			toolbar_filter.Checked = General.Settings.ToolbarFilter;
			toolbar_viewmodes.Checked = General.Settings.ToolbarViewModes;
			toolbar_geometry.Checked = General.Settings.ToolbarGeometry;
			toolbar_testing.Checked = General.Settings.ToolbarTesting;
			showtexturesizes.Checked = General.Settings.ShowTextureSizes;
            texturesizesbelow.Checked = General.Settings.TextureSizesBelow;
			cbShowFPS.Checked = General.Settings.ShowFPS;
			visualmodefpslimit.Value = General.Clamp(General.Settings.VisualModeFPSLimit, (int)visualmodefpslimit.Minimum, (int)visualmodefpslimit.Maximum);
			cbVisualModeVSync.Checked = General.Settings.VisualModeVSync;
			autolaunchontest.Checked = General.Settings.AutoLaunchOnTest;
			openmapsdirectly.Checked = General.Settings.OpenMapsDirectly;
			cbFlatShadeVertices.Checked = General.Settings.FlatShadeVertices;
			cbParallelizedLinedefPlotting.Checked = General.Settings.ParallelizedLinedefPlotting;
			cbParallelizedVertexPlotting.Checked = General.Settings.ParallelizedVertexPlotting;

			locatetexturegroup.Checked = General.Settings.LocateTextureGroup;
			showsubfolderentries.Checked = General.Settings.ShowSubfolderEntries;
			cbStoreEditTab.Checked = General.Settings.StoreSelectedEditTab;
			checkforupdates.Checked = General.Settings.CheckForUpdates;
			bool caninstallupdates = UpdateChecker.CanInstallHere();
			autoinstallupdates.Checked = General.Settings.InstallUpdatesAutomatically && caninstallupdates;
			autoinstallupdates.Enabled = checkforupdates.Checked && caninstallupdates;
			checkforupdates.CheckedChanged += (sender, e) => autoinstallupdates.Enabled = checkforupdates.Checked && caninstallupdates;
			if(!caninstallupdates)
				toolTip1.SetToolTip(checkforupdates, "The portable build can check for updates and download the installer.");
			toolbar_gzdoom.Checked = General.Settings.GZToolbarGZDoom;
			cbSynchCameras.Checked = General.Settings.GZSynchCameras;
			tbDynLightCount.Value = General.Clamp(General.Settings.GZMaxDynamicLights / 16, tbDynLightCount.Minimum, tbDynLightCount.Maximum);
			labelDynLightCount.Text = General.Settings.GZMaxDynamicLights.ToString();
			cbStretchView.Checked = General.Settings.DOOMStretchView;
			cbOldHighlightMode.Checked = General.Settings.GZOldHighlightMode;
			vertexScale.Value = General.Clamp((int)(General.Settings.GZVertexScale2D * 4.0), vertexScale.Minimum, vertexScale.Maximum);
			vertexScaleLabel.Text = vertexScale.Value * 25 + "%" + (vertexScale.Value == 4 ? " (default)" : "");
			cbMarkExtraFloors.Checked = General.Settings.GZMarkExtraFloors;
			recentFiles.Value = General.Settings.MaxRecentFiles;
			screenshotsfolderpath.Text = General.Settings.ScreenshotsPath;
			if(Directory.Exists(General.Settings.ScreenshotsPath))
				browseScreenshotsFolderDialog.SelectedPath = General.Settings.ScreenshotsPath;

			anisotropicfiltering.Value = Math.Max(RenderDevice.AF_STEPS.IndexOf(General.Settings.FilterAnisotropy), 0);
			antialiasing.Value = Math.Max(RenderDevice.AA_STEPS.IndexOf(General.Settings.AntiAliasingSamples), 0);

			scriptfontbold.Checked = General.Settings.ScriptFontBold;
			scriptontop.Checked = General.Settings.ScriptOnTop;
			scriptusetabs.Checked = General.Settings.ScriptUseTabs;
			scripttabwidth.Text = General.Settings.ScriptTabWidth.ToString();
			scriptautoindent.Checked = General.Settings.ScriptAutoIndent;
			scriptallmanstyle.Checked = General.Settings.ScriptAllmanStyle;
			scriptautoclosebrackets.Checked = General.Settings.ScriptAutoCloseBrackets;
			scriptshowfolding.Checked = General.Settings.ScriptShowFolding;
			scriptshowlinenumbers.Checked = General.Settings.ScriptShowLineNumbers;
			scriptautoshowautocompletion.Checked = General.Settings.ScriptAutoShowAutocompletion;

			scriptfontname.BeginUpdate();
			foreach(FontFamily ff in FontFamily.Families) scriptfontname.Items.Add(ff.Name);
			scriptfontname.EndUpdate();
			
			for(int i = 0; i < scriptfontname.Items.Count; i++)
			{
				if(string.Compare(scriptfontname.Items[i].ToString(), General.Settings.ScriptFontName, true) == 0)
				{
					scriptfontname.SelectedIndex = i;
					break;
				}
			}

			for(int i = 0; i < scriptfontsize.Items.Count; i++)
			{
				string fs = General.Settings.ScriptFontSize.ToString(CultureInfo.InvariantCulture);
				if(string.Compare(scriptfontsize.Items[i].ToString(), fs, true) == 0)
				{
					scriptfontsize.SelectedIndex = i;
					break;
				}
			}

			textlabelfontbold.Checked = General.Settings.TextLabelFontBold;

			textlabelfontname.BeginUpdate();
			foreach(FontFamily ff in FontFamily.Families) textlabelfontname.Items.Add(ff.Name);
			textlabelfontname.EndUpdate();

			for(int i = 0; i < textlabelfontname.Items.Count; i++)
			{
				if(string.Compare(textlabelfontname.Items[i].ToString(), General.Settings.TextLabelFontName, true) == 0)
				{
					textlabelfontname.SelectedIndex = i;
					break;
				}
			}

			for(int i = 0; i < textlabelfontsize.Items.Count; i++)
			{
				string fs = General.Settings.TextLabelFontSize.ToString(CultureInfo.InvariantCulture);
				if(string.Compare(textlabelfontsize.Items[i].ToString(), fs, true) == 0)
				{
					textlabelfontsize.SelectedIndex = i;
					break;
				}
			}
			
			foreach(KeyValuePair<string, string> c in General.Actions.Categories)
				listactions.Groups.Add(c.Key, c.Value);
			
			Action[] actions = General.Actions.GetAllActions();
			allactionitems = new List<ListViewItem>();
			allactionitemsgroups = new List<int>();

			listactions.BeginUpdate();
			foreach(Action a in actions)
			{
				ListViewItem item = listactions.Items.Add(a.Name, a.Title, 0);
				item.SubItems.Add(Action.GetShortcutKeyDesc(a.ShortcutKey));
				item.SubItems[1].Tag = a.ShortcutKey;

				if(General.Actions.Categories.ContainsKey(a.Category)) 
				{
					item.Group = listactions.Groups[a.Category];
					allactionitemsgroups.Add(listactions.Groups.IndexOf(item.Group));
				}
				else
				{ 
					allactionitemsgroups.Add(-1);
				}

				allactionitems.Add(item);
			}
			listactions.EndUpdate();

			colorbackcolor.Color = General.Colors.Background;
			colorvertices.Color = General.Colors.Vertices;
			colorlinedefs.Color = General.Colors.Linedefs;
			colorhighlight.Color = General.Colors.Highlight;
			colorselection.Color = General.Colors.Selection;
			colorindication.Color = General.Colors.Indication;
			colorgrid.Color = General.Colors.Grid;
			colorgrid64.Color = General.Colors.Grid64;

			colorMD3.Color = General.Colors.ModelWireframe;
			colorInfo.Color = General.Colors.InfoLine;
			colorguidelines.Color = General.Colors.Guideline;
			color3dFloors.Color = General.Colors.ThreeDFloor;

			colorscriptbackground.Color = General.Colors.ScriptBackground;
			colorlinenumbers.Color = General.Colors.LineNumbers;
			colorplaintext.Color = General.Colors.PlainText;
			colorcomments.Color = General.Colors.Comments;
			colorkeywords.Color = General.Colors.Keywords;
			colorproperties.Color = General.Colors.Properties;
			colorliterals.Color = General.Colors.Literals;
			colorconstants.Color = General.Colors.Constants;
			colorstrings.Color = General.Colors.Strings;
			colorincludes.Color = General.Colors.Includes;
			colorselectionfore.Color = General.Colors.ScriptSelectionForeColor;
			colorselectionback.Color = General.Colors.ScriptSelectionBackColor;
			colorindicator.Color = General.Colors.ScriptIndicator;
			colorbrace.Color = General.Colors.ScriptBraceHighlight;
			colorbracebad.Color = General.Colors.ScriptBadBraceHighlight;
			colorwhitespace.Color = General.Colors.ScriptWhitespace;
			colorfoldfore.Color = General.Colors.ScriptFoldForeColor;
			colorfoldback.Color = General.Colors.ScriptFoldBackColor;

			scriptcolorpresets.SelectedIndex = 0;

			blackbrowsers.Checked = General.Settings.BlackBrowsers;
			classicbilinear.Checked = General.Settings.ClassicBilinear;
			visualbilinear.Checked = General.Settings.VisualBilinear;
			qualitydisplay.Checked = General.Settings.QualityDisplay;
			
			pasteoptions.Setup(General.Settings.PasteOptions.Copy());

			autosave.Checked = General.Settings.Autosave;
			autosavecount.Value = General.Settings.AutosaveCount;
			autosaveinterval.Value = General.Settings.AutosaveInterval;

			cbToastsEnabled.Checked = General.ToastManager.Enabled;
			tbToastDuration.Text = (General.ToastManager.Duration / 1000).ToString();
			RadioButton rb = gbToastPosition.Controls.OfType<RadioButton>().FirstOrDefault(r => (string)r.Tag == ((int)General.ToastManager.Anchor).ToString());
			if (rb != null)
				rb.Checked = true;

			SetToastSettingEnabled(cbToastsEnabled.Checked);

			foreach(ToastRegistryEntry tre in General.ToastManager.Registry.Values.OrderBy(e => e.Title))
			{
				ListViewItem lvi = lvToastActions.Items.Add(tre.Title);
				lvi.SubItems.Add(tre.Description);
				lvi.Checked = tre.Enabled;
				lvi.Tag = tre;
			}

			title.Width = -1;
			description.Width = -1;

			this.SuspendLayout();
			controller = new PreferencesController(this) { AllowAddTab = true };
			General.Plugins.OnShowPreferences(controller);
			controller.AllowAddTab = false;
			this.ResumeLayout(true);
			
			allowapplycontrol = true;
		}

		#endregion

		#region ================== OK / Cancel

		private void apply_Click(object sender, EventArgs e)
		{
			if(screenshotsfolderpath.Text != General.Settings.ScreenshotsPath && !Directory.Exists(screenshotsfolderpath.Text.Trim())) 
			{
				General.ShowErrorMessage("Screenshots folder does not exist!\nPlease enter a correct path.", MessageBoxButtons.OK);
				return;
			}
			
			controller.RaiseAccept();
			
			reloadresources |= (General.Settings.ImageBrightness != imagebrightness.Value);

			General.Settings.ImageBrightness = imagebrightness.Value;
			General.Settings.DoubleSidedAlpha = 1.0f - (doublesidedalpha.Value * 0.1f);
			General.Settings.ActiveThingsAlpha = 1.0f - (activethingsalpha.Value * 0.1f);
			General.Settings.InactiveThingsAlpha = 1.0f - (inactivethingsalpha.Value * 0.1f);
			General.Settings.HiddenThingsAlpha = 1.0f - (hiddenthingsalpha.Value * 0.1f);
			General.Settings.DefaultViewMode = defaultviewmode.SelectedIndex;
			General.Settings.VisualFOV = fieldofview.Value * 10;
			General.Settings.MouseSpeed = mousespeed.Value * 100;
			General.Settings.MoveSpeed = movespeed.Value * 100;
			General.Settings.GZVertexScale3D = vertexScale3D.Value * 0.1f;
			General.Settings.ViewDistance = viewdistance.Value * VIEW_DISTANCE_STEP_SIZE;
			General.Settings.InvertYAxis = invertyaxis.Checked;
			General.Settings.AutoScrollSpeed = autoscrollspeed.Value;
			General.Settings.ZoomFactor = zoomfactor.Value;
			General.Settings.AnimateVisualSelection = animatevisualselection.Checked;
			General.Settings.DockersPosition = dockersposition.SelectedIndex;
			General.Settings.CollapseDockers = collapsedockers.Checked;
			General.Settings.ToolbarFile = toolbar_file.Checked;
			General.Settings.ToolbarScript = toolbar_script.Checked;
			General.Settings.ToolbarUndo = toolbar_undo.Checked;
			General.Settings.ToolbarCopy = toolbar_copy.Checked;
			General.Settings.ToolbarPrefabs = toolbar_prefabs.Checked;
			General.Settings.ToolbarFilter = toolbar_filter.Checked;
			General.Settings.ToolbarViewModes = toolbar_viewmodes.Checked;
			General.Settings.ToolbarGeometry = toolbar_geometry.Checked;
			General.Settings.ToolbarTesting = toolbar_testing.Checked;
			General.Settings.GZToolbarGZDoom = toolbar_gzdoom.Checked;
			General.Settings.ShowTextureSizes = showtexturesizes.Checked;
            General.Settings.TextureSizesBelow = texturesizesbelow.Checked;
			General.Settings.StoreSelectedEditTab = cbStoreEditTab.Checked;
			General.Settings.CheckForUpdates = checkforupdates.Checked;
			if(UpdateChecker.CanInstallHere()) General.Settings.InstallUpdatesAutomatically = autoinstallupdates.Checked;
			General.Settings.LocateTextureGroup = locatetexturegroup.Checked;
			General.Settings.ShowSubfolderEntries = showsubfolderentries.Checked;
			General.Settings.MaxRecentFiles = recentFiles.Value;
			General.Settings.ScreenshotsPath = screenshotsfolderpath.Text.Trim();
			General.Settings.ShowFPS = cbShowFPS.Checked;
			General.Settings.VisualModeFPSLimit = (int)visualmodefpslimit.Value;
			General.Settings.VisualModeVSync = cbVisualModeVSync.Checked;
			General.Settings.AutoLaunchOnTest = autolaunchontest.Checked;
			General.Settings.OpenMapsDirectly = openmapsdirectly.Checked;
			General.Settings.FlatShadeVertices = cbFlatShadeVertices.Checked;
			General.Settings.ParallelizedLinedefPlotting = cbParallelizedLinedefPlotting.Checked;
			General.Settings.ParallelizedVertexPlotting = cbParallelizedVertexPlotting.Checked;

			General.Settings.ScriptFontBold = scriptfontbold.Checked;
			General.Settings.ScriptFontName = scriptfontname.Text;
			General.Settings.ScriptOnTop = scriptontop.Checked;
			General.Settings.ScriptUseTabs = scriptusetabs.Checked;
			General.Settings.ScriptTabWidth = scripttabwidth.GetResult(General.Settings.ScriptTabWidth);
			General.Settings.ScriptAutoIndent = scriptautoindent.Checked;
			General.Settings.ScriptAllmanStyle = scriptallmanstyle.Checked;
			General.Settings.ScriptAutoCloseBrackets = scriptautoclosebrackets.Checked;
			General.Settings.ScriptShowFolding = scriptshowfolding.Checked;
			General.Settings.ScriptShowLineNumbers = scriptshowlinenumbers.Checked;
			General.Settings.ScriptAutoShowAutocompletion = scriptautoshowautocompletion.Checked;
			
			int fontsize;
			if(!int.TryParse(scriptfontsize.Text, out fontsize)) fontsize = 10;
			General.Settings.ScriptFontSize = fontsize;

			General.Settings.TextLabelFontBold = textlabelfontbold.Checked;
			General.Settings.TextLabelFontName = textlabelfontname.Text;

			if(!int.TryParse(textlabelfontsize.Text, out fontsize)) fontsize = 16;
			General.Settings.TextLabelFontSize = fontsize;
			
			foreach(ListViewItem item in allactionitems)
				General.Actions[item.Name].SetShortcutKey((int)item.SubItems[1].Tag);

			General.Colors.Background = colorbackcolor.Color;
			General.Colors.Vertices = colorvertices.Color;
			General.Colors.Linedefs = colorlinedefs.Color;

			General.Colors.Highlight = colorhighlight.Color;
			General.Colors.Selection = colorselection.Color;
			General.Colors.Indication = colorindication.Color;
			General.Colors.Grid = colorgrid.Color;
			General.Colors.Grid64 = colorgrid64.Color;

			General.Colors.ScriptBackground = colorscriptbackground.Color;
			General.Colors.LineNumbers = colorlinenumbers.Color;
			General.Colors.PlainText = colorplaintext.Color;
			General.Colors.Comments = colorcomments.Color;
			General.Colors.Keywords = colorkeywords.Color;
			General.Colors.Properties = colorproperties.Color;
			General.Colors.Literals = colorliterals.Color;
			General.Colors.Constants = colorconstants.Color;
			General.Colors.Strings = colorstrings.Color;
			General.Colors.Includes = colorincludes.Color;
			General.Colors.ScriptSelectionForeColor = colorselectionfore.Color;
			General.Colors.ScriptSelectionBackColor = colorselectionback.Color;
			General.Colors.ScriptIndicator = colorindicator.Color;
			General.Colors.ScriptBraceHighlight = colorbrace.Color;
			General.Colors.ScriptBadBraceHighlight = colorbracebad.Color;
			General.Colors.ScriptWhitespace = colorwhitespace.Color;
			General.Colors.ScriptFoldForeColor = colorfoldfore.Color;
			General.Colors.ScriptFoldBackColor = colorfoldback.Color;
			
			General.Colors.ModelWireframe = colorMD3.Color;
			General.Colors.InfoLine = colorInfo.Color;
			General.Colors.Guideline = colorguidelines.Color;
			General.Colors.ThreeDFloor = color3dFloors.Color;

			General.Colors.CreateAssistColors();
			General.Settings.BlackBrowsers = blackbrowsers.Checked;
			General.Settings.ClassicBilinear = classicbilinear.Checked;
			General.Settings.VisualBilinear = visualbilinear.Checked;
			General.Settings.QualityDisplay = qualitydisplay.Checked;

			General.Settings.GZSynchCameras = cbSynchCameras.Checked;
			General.Settings.GZMaxDynamicLights = tbDynLightCount.Value * 16;
			General.Settings.FilterAnisotropy = RenderDevice.AF_STEPS[anisotropicfiltering.Value];
			General.Settings.AntiAliasingSamples = RenderDevice.AA_STEPS[antialiasing.Value];
			General.Settings.DOOMStretchView = cbStretchView.Checked;
			General.Settings.GZVertexScale2D = (float)vertexScale.Value / 4.0f;
			General.Settings.GZOldHighlightMode = cbOldHighlightMode.Checked;
			General.Settings.GZMarkExtraFloors = cbMarkExtraFloors.Checked;

			General.Settings.PasteOptions = pasteoptions.GetOptions();

			General.Settings.Autosave = autosave.Checked;
			General.Settings.AutosaveCount = autosavecount.Value;
			General.Settings.AutosaveInterval = autosaveinterval.Value;

			General.ToastManager.Enabled = cbToastsEnabled.Checked;
			General.ToastManager.Anchor = (ToastAnchor)int.Parse((string)gbToastPosition.Controls.OfType<RadioButton>().FirstOrDefault(rb => rb.Checked).Tag);
			General.ToastManager.Duration = tbToastDuration.GetResult(1) * 1000;

			foreach(ListViewItem lvi in lvToastActions.Items)
			{
				if(lvi.Tag is ToastRegistryEntry tre)
					General.ToastManager.Registry[tre.Name].Enabled = lvi.Checked;
			}

			General.Plugins.OnClosePreferences(controller);
			
			this.DialogResult = DialogResult.OK;
			this.Close();
		}

		private void cancel_Click(object sender, EventArgs e)
		{
			controller.RaiseCancel();

			General.Plugins.OnClosePreferences(controller);

			this.DialogResult = DialogResult.Cancel;
			this.Close();
		}

		#endregion

		#region ================== Tabs

		public void AddTabPage(TabPage tab)
		{
			tabs.TabPages.Add(tab);
		}

		private void tabs_SelectedIndexChanged(object sender, EventArgs e)
		{
			if(tabs.SelectedTab != tabkeys)
			{
				this.AcceptButton = apply;
				this.CancelButton = cancel;
				apply.TabStop = true;
				cancel.TabStop = true;
				tabs.TabStop = true;
			}
			else
			{
				this.AcceptButton = null;
				this.CancelButton = null;
				apply.TabStop = false;
				cancel.TabStop = false;
				tabs.TabStop = false;
			}
			
			colorsgroup1.Visible = (tabs.SelectedTab == tabcolors);
			previewgroup.Visible = (tabs.SelectedTab == tabscripteditor);
		}

		#endregion

		#region ================== Interface Panel
		
		private void fieldofview_ValueChanged(object sender, EventArgs e)
		{
			int value = fieldofview.Value * 10;
			fieldofviewlabel.Text = value.ToString() + (char)176;
		}

		private void mousespeed_ValueChanged(object sender, EventArgs e)
		{
			int value = mousespeed.Value * 100;
			mousespeedlabel.Text = value.ToString();
		}

		private void movespeed_ValueChanged(object sender, EventArgs e)
		{
			int value = movespeed.Value * 100;
			movespeedlabel.Text = value.ToString();
		}

		private void vertexScale3D_ValueChanged(object sender, EventArgs e) 
		{
			vertexScale3DLabel.Text = (vertexScale3D.Value * 10) + "%";
		}

		private void viewdistance_ValueChanged(object sender, EventArgs e)
		{
			int value = viewdistance.Value * (int)VIEW_DISTANCE_STEP_SIZE;
			viewdistancelabel.Text = value + " mp";
		}

		private void autoscrollspeed_ValueChanged(object sender, EventArgs e)
		{
			if(autoscrollspeed.Value == 0)
				autoscrollspeedlabel.Text = "Off";
			else
				autoscrollspeedlabel.Text = autoscrollspeed.Value + "x";
		}

		private void zoomfactor_ValueChanged(object sender, EventArgs e)
		{
			zoomfactorlabel.Text = (zoomfactor.Value * 10) + "%";
		}

		private void vertexScale_ValueChanged(object sender, EventArgs e) 
		{
			vertexScaleLabel.Text = (vertexScale.Value * 25) + "%";
		}

		private void recentFiles_ValueChanged(object sender, EventArgs e) 
		{
			labelRecentFiles.Text = recentFiles.Value.ToString();
		}

		#endregion
		
		#region ================== Controls Panel
		
		private void UpdateKeyUsedActions()
		{
			List<string> usedactions = new List<string>();
			
			if(listactions.SelectedItems.Count > 0)
			{
				int thiskey = (int)listactions.SelectedItems[0].SubItems[1].Tag;
				if(thiskey != 0)
				{
					foreach(ListViewItem item in allactionitems)
					{
						if(item != listactions.SelectedItems[0])
						{
							Action a = General.Actions[item.Name];
							int akey = (int)item.SubItems[1].Tag;

							if((thiskey & a.ShortcutMask) == (akey & a.ShortcutMask))
								usedactions.Add(a.Title + "  (" + General.Actions.Categories[a.Category] + ")");
						}
					}
				}
			}
			
			if(usedactions.Count == 0)
			{
				keyusedlabel.Visible = false;
				keyusedlist.Visible = false;
				keyusedlist.Items.Clear();
			}
			else
			{
				keyusedlist.Items.Clear();
				foreach(string a in usedactions) keyusedlist.Items.Add(a);
				keyusedlabel.Visible = true;
				keyusedlist.Visible = true;
			}
		}
		
		private void FillControlsList(Action a)
		{
			actioncontrol.Items.Clear();

			actioncontrol.Items.Add(new KeyControl(Keys.Tab, "Tab"));

			if(a.AllowMouse)
			{
				actioncontrol.Items.Add(new KeyControl(Keys.LButton, "LButton"));
				actioncontrol.Items.Add(new KeyControl(Keys.MButton, "MButton"));
				actioncontrol.Items.Add(new KeyControl(Keys.RButton, "RButton"));
				actioncontrol.Items.Add(new KeyControl(Keys.XButton1, "XButton1"));
				actioncontrol.Items.Add(new KeyControl(Keys.XButton2, "XButton2"));
			}
			if(a.AllowScroll)
			{
				actioncontrol.Items.Add(new KeyControl(SpecialKeys.MScrollUp, "ScrollUp"));
				actioncontrol.Items.Add(new KeyControl(SpecialKeys.MScrollDown, "ScrollDown"));
                actioncontrol.Items.Add(new KeyControl(SpecialKeys.MScrollLeft, "ScrollLeft"));
                actioncontrol.Items.Add(new KeyControl(SpecialKeys.MScrollRight, "ScrollRight"));
            }

			if(a.AllowMouse && !a.DisregardAlt) 
			{
				actioncontrol.Items.Add(new KeyControl(Keys.LButton | Keys.Alt, "Alt+LButton"));
				actioncontrol.Items.Add(new KeyControl(Keys.MButton | Keys.Alt, "Alt+MButton"));
				actioncontrol.Items.Add(new KeyControl(Keys.RButton | Keys.Alt, "Alt+RButton"));
				actioncontrol.Items.Add(new KeyControl(Keys.XButton1 | Keys.Alt, "Alt+XButton1"));
				actioncontrol.Items.Add(new KeyControl(Keys.XButton2 | Keys.Alt, "Alt+XButton2"));
			}
			if(a.AllowScroll && !a.DisregardAlt) 
			{
				actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollUp | (int)Keys.Alt, "Alt+ScrollUp"));
				actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollDown | (int)Keys.Alt, "Alt+ScrollDown"));
                actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollLeft | (int)Keys.Alt, "Alt+ScrollLeft"));
                actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollRight | (int)Keys.Alt, "Alt+ScrollRight"));
            }

			if(a.AllowMouse && !a.DisregardControl) 
			{
				actioncontrol.Items.Add(new KeyControl(Keys.LButton | Keys.Control, "Ctrl+LButton"));
				actioncontrol.Items.Add(new KeyControl(Keys.MButton | Keys.Control, "Ctrl+MButton"));
				actioncontrol.Items.Add(new KeyControl(Keys.RButton | Keys.Control, "Ctrl+RButton"));
				actioncontrol.Items.Add(new KeyControl(Keys.XButton1 | Keys.Control, "Ctrl+XButton1"));
				actioncontrol.Items.Add(new KeyControl(Keys.XButton2 | Keys.Control, "Ctrl+XButton2"));
			}

			if(a.AllowScroll && !a.DisregardControl) 
			{
				actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollUp | (int)Keys.Control, "Ctrl+ScrollUp"));
				actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollDown | (int)Keys.Control, "Ctrl+ScrollDown"));
                actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollLeft | (int)Keys.Control, "Ctrl+ScrollLeft"));
                actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollRight | (int)Keys.Control, "Ctrl+ScrollRight"));
            }

			if(a.AllowMouse && !a.DisregardShift)
			{
				actioncontrol.Items.Add(new KeyControl(Keys.LButton | Keys.Shift, "Shift+LButton"));
				actioncontrol.Items.Add(new KeyControl(Keys.MButton | Keys.Shift, "Shift+MButton"));
				actioncontrol.Items.Add(new KeyControl(Keys.RButton | Keys.Shift, "Shift+RButton"));
				actioncontrol.Items.Add(new KeyControl(Keys.XButton1 | Keys.Shift, "Shift+XButton1"));
				actioncontrol.Items.Add(new KeyControl(Keys.XButton2 | Keys.Shift, "Shift+XButton2"));
			}
			if(a.AllowScroll && !a.DisregardShift)
			{
				actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollUp | (int)Keys.Shift, "Shift+ScrollUp"));
				actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollDown | (int)Keys.Shift, "Shift+ScrollDown"));
                actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollLeft | (int)Keys.Shift, "Shift+ScrollLeft"));
                actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollRight | (int)Keys.Shift, "Shift+ScrollRight"));
            }

			if(a.AllowMouse && !a.DisregardShift && !a.DisregardAlt) 
			{
				actioncontrol.Items.Add(new KeyControl(Keys.LButton | Keys.Shift | Keys.Alt, "Alt+Shift+LButton"));
				actioncontrol.Items.Add(new KeyControl(Keys.MButton | Keys.Shift | Keys.Alt, "Alt+Shift+MButton"));
				actioncontrol.Items.Add(new KeyControl(Keys.RButton | Keys.Shift | Keys.Alt, "Alt+Shift+RButton"));
				actioncontrol.Items.Add(new KeyControl(Keys.XButton1 | Keys.Shift | Keys.Alt, "Alt+Shift+XButton1"));
				actioncontrol.Items.Add(new KeyControl(Keys.XButton2 | Keys.Shift | Keys.Alt, "Alt+Shift+XButton2"));
			}
			if(a.AllowScroll && !a.DisregardShift && !a.DisregardAlt) 
			{
				actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollUp | (int)Keys.Shift | (int)Keys.Alt, "Alt+Shift+ScrollUp"));
				actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollDown | (int)Keys.Shift | (int)Keys.Alt, "Alt+Shift+ScrollDown"));
                actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollLeft | (int)Keys.Shift | (int)Keys.Alt, "Alt+Shift+ScrollLeft"));
                actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollRight | (int)Keys.Shift | (int)Keys.Alt, "Alt+Shift+ScrollRight"));
            }

			if(a.AllowMouse && !a.DisregardAlt && !a.DisregardControl) 
			{
				actioncontrol.Items.Add(new KeyControl(Keys.LButton | Keys.Alt | Keys.Control, "Ctrl+Alt+LButton"));
				actioncontrol.Items.Add(new KeyControl(Keys.MButton | Keys.Alt | Keys.Control, "Ctrl+Alt+MButton"));
				actioncontrol.Items.Add(new KeyControl(Keys.RButton | Keys.Alt | Keys.Control, "Ctrl+Alt+RButton"));
				actioncontrol.Items.Add(new KeyControl(Keys.XButton1 | Keys.Alt | Keys.Control, "Ctrl+Alt+XButton1"));
				actioncontrol.Items.Add(new KeyControl(Keys.XButton2 | Keys.Alt | Keys.Control, "Ctrl+Alt+XButton2"));
			}
			if(a.AllowScroll && !a.DisregardAlt && !a.DisregardControl) 
			{
				actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollUp | (int)Keys.Control | (int)Keys.Alt, "Ctrl+Alt+ScrollUp"));
				actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollDown | (int)Keys.Control | (int)Keys.Alt, "Ctrl+Alt+ScrollDown"));
                actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollLeft | (int)Keys.Control | (int)Keys.Alt, "Ctrl+Alt+ScrollLeft"));
                actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollRight | (int)Keys.Control | (int)Keys.Alt, "Ctrl+Alt+ScrollRight"));
            }
			
			if(a.AllowMouse && !a.DisregardShift && !a.DisregardControl)
			{
				actioncontrol.Items.Add(new KeyControl(Keys.LButton | Keys.Shift | Keys.Control, "Ctrl+Shift+LButton"));
				actioncontrol.Items.Add(new KeyControl(Keys.MButton | Keys.Shift | Keys.Control, "Ctrl+Shift+MButton"));
				actioncontrol.Items.Add(new KeyControl(Keys.RButton | Keys.Shift | Keys.Control, "Ctrl+Shift+RButton"));
				actioncontrol.Items.Add(new KeyControl(Keys.XButton1 | Keys.Shift | Keys.Control, "Ctrl+Shift+XButton1"));
				actioncontrol.Items.Add(new KeyControl(Keys.XButton2 | Keys.Shift | Keys.Control, "Ctrl+Shift+XButton2"));
			}
			if(a.AllowScroll && !a.DisregardShift && !a.DisregardControl)
			{
				actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollUp | (int)Keys.Shift | (int)Keys.Control, "Ctrl+Shift+ScrollUp"));
				actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollDown | (int)Keys.Shift | (int)Keys.Control, "Ctrl+Shift+ScrollDown"));
                actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollLeft | (int)Keys.Shift | (int)Keys.Control, "Ctrl+Shift+ScrollLeft"));
                actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollRight | (int)Keys.Shift | (int)Keys.Control, "Ctrl+Shift+ScrollRight"));
            }

			if(a.AllowMouse && !a.DisregardShift && !a.DisregardControl && !a.DisregardAlt) 
			{
				actioncontrol.Items.Add(new KeyControl(Keys.LButton | Keys.Shift | Keys.Control | Keys.Alt, "Ctrl+Alt+Shift+LButton"));
				actioncontrol.Items.Add(new KeyControl(Keys.MButton | Keys.Shift | Keys.Control | Keys.Alt, "Ctrl+Alt+Shift+MButton"));
				actioncontrol.Items.Add(new KeyControl(Keys.RButton | Keys.Shift | Keys.Control | Keys.Alt, "Ctrl+Alt+Shift+RButton"));
				actioncontrol.Items.Add(new KeyControl(Keys.XButton1 | Keys.Shift | Keys.Control | Keys.Alt, "Ctrl+Alt+Shift+XButton1"));
				actioncontrol.Items.Add(new KeyControl(Keys.XButton2 | Keys.Shift | Keys.Control | Keys.Alt, "Ctrl+Alt+Shift+XButton2"));
			}
			if(a.AllowScroll && !a.DisregardShift && !a.DisregardControl && !a.DisregardAlt) 
			{
				actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollUp | (int)Keys.Shift | (int)Keys.Control | (int)Keys.Alt, "Ctrl+Alt+Shift+ScrollUp"));
				actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollDown | (int)Keys.Shift | (int)Keys.Control | (int)Keys.Alt, "Ctrl+Alt+Shift+ScrollDown"));
                actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollLeft | (int)Keys.Shift | (int)Keys.Control | (int)Keys.Alt, "Ctrl+Alt+Shift+ScrollLeft"));
                actioncontrol.Items.Add(new KeyControl((int)SpecialKeys.MScrollRight | (int)Keys.Shift | (int)Keys.Control | (int)Keys.Alt, "Ctrl+Alt+Shift+ScrollRight"));
            }
		}
		
		private void listactions_ItemSelectionChanged(object sender, ListViewItemSelectionChangedEventArgs e)
		{
			if(!allowapplycontrol) return;

			string disregardkeys = "";

			if(listactions.SelectedItems.Count > 0)
			{
				allowapplycontrol = false;

				Action action = General.Actions[listactions.SelectedItems[0].Name];
				int key = (int)listactions.SelectedItems[0].SubItems[1].Tag;
				disregardshift = action.DisregardShift;
				disregardcontrol = action.DisregardControl;
				
				actioncontrolpanel.Enabled = true;
				actiontitle.Text = action.Title;
				actiondescription.Text = action.Description;
				actioncontrol.SelectedIndex = -1;
				actionkey.Text = "";
				
				if(disregardshift && disregardcontrol)
					disregardkeys = "Shift and Control";
				else if(disregardshift)
					disregardkeys = "Shift";
				else if(disregardcontrol)
					disregardkeys = "Control";

				disregardshiftlabel.Text = disregardshiftlabel.Tag.ToString().Replace("%s", disregardkeys);
				disregardshiftlabel.Visible = disregardshift | disregardcontrol;
				
				FillControlsList(action);
				
				for(int i = 0; i < actioncontrol.Items.Count; i++)
				{
					KeyControl keycontrol = (KeyControl)actioncontrol.Items[i];
					if(keycontrol.key == key) actioncontrol.SelectedIndex = i;
				}

				if(actioncontrol.SelectedIndex == -1)
					actionkey.Text = Action.GetShortcutKeyDesc(key);
				
				UpdateKeyUsedActions();
				
				actionkey.Focus();

				allowapplycontrol = true;
			}
		}

		private void listactions_KeyUp(object sender, KeyEventArgs e)
		{
			if(listactions.SelectedItems.Count == 0)
			{
				actioncontrolpanel.Enabled = false;
				actiontitle.Text = "(select an action from the list)";
				actiondescription.Text = "";
				actionkey.Text = "";
				actioncontrol.SelectedIndex = -1;
				disregardshiftlabel.Visible = false;
			}
			
			UpdateKeyUsedActions();
		}

		private void listactions_MouseUp(object sender, MouseEventArgs e)
		{
			listactions_KeyUp(sender, new KeyEventArgs(Keys.None));

			actionkey.Focus();
		}

		private void actionkey_KeyDown(object sender, KeyEventArgs e)
		{
			int key = (int)e.KeyData;
			e.SuppressKeyPress = true;

			if(!allowapplycontrol) return;

			if(listactions.SelectedItems.Count > 0)
			{
				allowapplycontrol = false;
				
				if(disregardshift) key &= ~(int)Keys.Shift;
				if(disregardcontrol) key &= ~(int)Keys.Control;
				
				actioncontrol.SelectedIndex = -1;
				
				listactions.SelectedItems[0].SubItems[1].Text = Action.GetShortcutKeyDesc(key);
				listactions.SelectedItems[0].SubItems[1].Tag = key;
				actionkey.Text = Action.GetShortcutKeyDesc(key);
				
				UpdateKeyUsedActions();
				
				allowapplycontrol = true;
			}
		}

		private void actioncontrol_SelectedIndexChanged(object sender, EventArgs e)
		{
			if(!allowapplycontrol) return;

			if((actioncontrol.SelectedIndex > -1) && (listactions.SelectedItems.Count > 0))
			{
				allowapplycontrol = false;

				actionkey.Text = "";

				KeyControl key = (KeyControl)actioncontrol.SelectedItem;

				listactions.SelectedItems[0].SubItems[1].Text = Action.GetShortcutKeyDesc(key.key);
				listactions.SelectedItems[0].SubItems[1].Tag = key.key;
				
				UpdateKeyUsedActions();
				
				actionkey.Focus();

				allowapplycontrol = true;
			}
		}

		private void actioncontrolclear_Click(object sender, EventArgs e)
		{
			allowapplycontrol = false;

			actionkey.Text = "";
			actioncontrol.SelectedIndex = -1;

			listactions.SelectedItems[0].SubItems[1].Text = "";
			listactions.SelectedItems[0].SubItems[1].Tag = 0;
			
			UpdateKeyUsedActions();
			
			actionkey.Focus();

			allowapplycontrol = true;
		}

		private void bClearActionFilter_Click(object sender, EventArgs e) 
		{
			tbFilterActions.Clear();
		}

		private void tbFilterActions_TextChanged(object sender, EventArgs e)
		{
			ListViewItem curselection = (listactions.SelectedItems.Count > 0 ? listactions.SelectedItems[0] : null);
			ListViewItem toselect = null;

			allowapplycontrol = false;
			listactions.BeginUpdate();
			listactions.Items.Clear();
			
			if(string.IsNullOrEmpty(tbFilterActions.Text))
			{
				for(int i = 0; i < allactionitems.Count; i++)
				{
					if(allactionitemsgroups[i] != -1)
						allactionitems[i].Group = listactions.Groups[allactionitemsgroups[i]];

					listactions.Items.Add(allactionitems[i]);

					if(allactionitems[i] == curselection) toselect = curselection;
				}
			}
			else
			{
				string match = tbFilterActions.Text.ToUpperInvariant();
				for(int i = 0; i < allactionitems.Count; i++) 
				{
					if(allactionitems[i].Text.ToUpperInvariant().Contains(match))
					{
						if(allactionitemsgroups[i] != -1)
							allactionitems[i].Group = listactions.Groups[allactionitemsgroups[i]];

						listactions.Items.Add(allactionitems[i]);

						if(allactionitems[i] == curselection) toselect = curselection;
					} 
				}
			}

			if(toselect != null)
			{
				toselect.Selected = true;
				listactions.EnsureVisible(toselect.Index);
			}

			listactions.EndUpdate();
			allowapplycontrol = true;
		}

		#endregion

		#region ================== Colors Panel

		private void imagebrightness_ValueChanged(object sender, EventArgs e)
		{
			imagebrightnesslabel.Text = "+ " + imagebrightness.Value + " y";
		}

		private void doublesidedalpha_ValueChanged(object sender, EventArgs e)
		{
			int percent = doublesidedalpha.Value * 10;
			doublesidedalphalabel.Text = percent + "%";
		}

		private void activethingsalpha_ValueChanged(object sender, EventArgs e)
		{
			int percent = activethingsalpha.Value * 10;
			activethingsalphalabel.Text = percent + "%";
		}

		private void inactivethingsalpha_ValueChanged(object sender, EventArgs e)
		{
			int percent = inactivethingsalpha.Value * 10;
			inactivethingsalphalabel.Text = percent + "%";
		}

		private void hiddenthingsalpha_ValueChanged(object sender, EventArgs e)
		{
			int percent = hiddenthingsalpha.Value * 10;
			hiddenthingsalphalabel.Text = percent + "%";
		}

		private void tbDynLightCount_ValueChanged(object sender, EventArgs e) 
		{
			labelDynLightCount.Text = (tbDynLightCount.Value * 16).ToString();
		}

		private void anisotropicfiltering_ValueChanged(object sender, EventArgs e)
		{
			labelanisotropicfiltering.Text = anisotropicfiltering.Value == 0 ? "None" : (int)RenderDevice.AF_STEPS[anisotropicfiltering.Value] + "x";
		}

		private void antialiasing_ValueChanged(object sender, EventArgs e)
		{
			labelantialiasing.Text = (antialiasing.Value == 0 ? "None" : RenderDevice.AA_STEPS[antialiasing.Value] + " samples");
		}

		#endregion

		#region ================== Script Editor Panel (mxd)

		private void scriptfontbold_CheckedChanged(object sender, EventArgs e)
		{
			if(allowapplycontrol) scriptedit.FontBold = scriptfontbold.Checked;
		}

		private void scriptfontsize_SelectedIndexChanged(object sender, EventArgs e) 
		{
			if(allowapplycontrol)
			{
				int fontsize;
				if(int.TryParse(scriptfontsize.Text, out fontsize))
					scriptedit.FontSize = fontsize;
			}
		}

		private void scripttabwidth_WhenTextChanged(object sender, EventArgs e)
		{
			if(allowapplycontrol)
			{
				int tabwidth;
				if(int.TryParse(scripttabwidth.Text, out tabwidth))
					scriptedit.TabWidth = tabwidth;
			}
		}

		private void scriptfontname_SelectedIndexChanged(object sender, EventArgs e)
		{
			if(allowapplycontrol) scriptedit.FontName = scriptfontname.Text;
		}

		private void scriptshowlinenumbers_CheckedChanged(object sender, EventArgs e)
		{
			if(allowapplycontrol) scriptedit.ShowLineNumbers = scriptshowlinenumbers.Checked;
		}

		private void scriptshowfolding_CheckedChanged(object sender, EventArgs e)
		{
			if(allowapplycontrol) scriptedit.ShowFolding = scriptshowfolding.Checked;
		}

		private void colorscriptbackground_ColorChanged(object sender, EventArgs e)
		{
			if(allowapplycontrol) scriptedit.ScriptBackground = colorscriptbackground.Color.ToColor();
		}

		private void colorlinenumbers_ColorChanged(object sender, EventArgs e)
		{
			if(allowapplycontrol) scriptedit.LineNumbers = colorlinenumbers.Color.ToColor();
		}

		private void colorplaintext_ColorChanged(object sender, EventArgs e)
		{
			if(allowapplycontrol) scriptedit.PlainText = colorplaintext.Color.ToColor();
		}

		private void colorcomments_ColorChanged(object sender, EventArgs e)
		{
			if(allowapplycontrol) scriptedit.Comments = colorcomments.Color.ToColor();
		}

		private void colorkeywords_ColorChanged(object sender, EventArgs e)
		{
			if(allowapplycontrol) scriptedit.Keywords = colorkeywords.Color.ToColor();
		}

		private void colorproperties_ColorChanged(object sender, EventArgs e)
		{
			if(allowapplycontrol) scriptedit.Properties = colorproperties.Color.ToColor();
		}

		private void colorstrings_ColorChanged(object sender, EventArgs e)
		{
			if(allowapplycontrol) scriptedit.Strings = colorstrings.Color.ToColor();
		}

		private void colorliterals_ColorChanged(object sender, EventArgs e)
		{
			if(allowapplycontrol) scriptedit.Literals = colorliterals.Color.ToColor();
		}

		private void colorconstants_ColorChanged(object sender, EventArgs e)
		{
			if(allowapplycontrol) scriptedit.Constants = colorconstants.Color.ToColor();
		}

		private void colorincludes_ColorChanged(object sender, EventArgs e)
		{
			if(allowapplycontrol) scriptedit.Includes = colorincludes.Color.ToColor();
		}

		private void colorselectionfore_ColorChanged(object sender, EventArgs e)
		{
			if(allowapplycontrol) scriptedit.SelectionForeColor = colorselectionfore.Color.ToColor();
		}

		private void colorselectionback_ColorChanged(object sender, EventArgs e)
		{
			if(allowapplycontrol) scriptedit.SelectionBackColor = colorselectionback.Color.ToColor();
		}

		private void colorindicator_ColorChanged(object sender, EventArgs e)
		{
			if(allowapplycontrol) scriptedit.ScriptIndicator = colorindicator.Color.ToColor();
		}

		private void colorbrace_ColorChanged(object sender, EventArgs e)
		{
			if(allowapplycontrol) scriptedit.BraceHighlight = colorbrace.Color.ToColor();
		}

		private void colorbracebad_ColorChanged(object sender, EventArgs e)
		{
			if(allowapplycontrol) scriptedit.BadBraceHighlight = colorbracebad.Color.ToColor();
		}

		private void colorwhitespace_ColorChanged(object sender, EventArgs e)
		{
			if(allowapplycontrol) scriptedit.WhitespaceColor = colorwhitespace.Color.ToColor();
		}

		private void colorfoldfore_ColorChanged(object sender, EventArgs e)
		{
			if(allowapplycontrol) scriptedit.FoldForeColor = colorfoldfore.Color.ToColor();
		}

		private void colorfoldback_ColorChanged(object sender, EventArgs e)
		{
			if(allowapplycontrol) scriptedit.FoldBackColor = colorfoldback.Color.ToColor();
		}

		private void scriptcolorpresets_SelectedIndexChanged(object sender, EventArgs e)
		{
			if(!allowapplycontrol) return;
			switch(scriptcolorpresets.SelectedIndex)
			{
				case 0:
					colorscriptbackground.Color = General.Colors.ScriptBackground;
					colorlinenumbers.Color = General.Colors.LineNumbers;
					colorplaintext.Color = General.Colors.PlainText;
					colorcomments.Color = General.Colors.Comments;
					colorkeywords.Color = General.Colors.Keywords;
					colorproperties.Color = General.Colors.Properties;
					colorliterals.Color = General.Colors.Literals;
					colorconstants.Color = General.Colors.Constants;
					colorstrings.Color = General.Colors.Strings;
					colorincludes.Color = General.Colors.Includes;
					colorindicator.Color = General.Colors.ScriptIndicator;
					colorbrace.Color = General.Colors.ScriptBraceHighlight;
					colorbracebad.Color = General.Colors.ScriptBadBraceHighlight;
					colorwhitespace.Color = General.Colors.ScriptWhitespace;
					colorfoldfore.Color = General.Colors.ScriptFoldForeColor;
					colorfoldback.Color = General.Colors.ScriptFoldBackColor;
					colorselectionfore.Color = General.Colors.ScriptSelectionForeColor;
					colorselectionback.Color = General.Colors.ScriptSelectionBackColor;
					break;

				case 1:
					colorscriptbackground.Color = PixelColor.FromInt(-1);
					colorlinenumbers.Color = PixelColor.FromInt(-13921873);
					colorplaintext.Color = PixelColor.FromInt(-16777216);
					colorcomments.Color = PixelColor.FromInt(-16744448);
					colorkeywords.Color = PixelColor.FromInt(-16741493);
					colorproperties.Color = PixelColor.FromInt(-16752191);
					colorliterals.Color = PixelColor.FromInt(-16776999);
					colorconstants.Color = PixelColor.FromInt(-8372160);
					colorstrings.Color = PixelColor.FromInt(-8388608);
					colorincludes.Color = PixelColor.FromInt(-9868951);
					colorindicator.Color = PixelColor.FromInt(-16711936);
					colorbrace.Color = PixelColor.FromInt(-16711681);
					colorbracebad.Color = PixelColor.FromInt(-65536);
					colorwhitespace.Color = PixelColor.FromInt(-8355712);
					colorfoldfore.Color = PixelColor.FromColor(SystemColors.ControlDark);
					colorfoldback.Color = PixelColor.FromColor(SystemColors.ControlLightLight);
					colorselectionfore.Color = PixelColor.FromInt(-1);
					colorselectionback.Color = PixelColor.FromInt(-13395457);
					break;

				case 2:
					colorscriptbackground.Color = new PixelColor(255, 34, 40, 42);
					colorlinenumbers.Color = new PixelColor(255, 63, 78, 73);
					colorplaintext.Color = new PixelColor(255, 241, 242, 243);
					colorcomments.Color = new PixelColor(255, 102, 116, 123);
					colorkeywords.Color = new PixelColor(255, 103, 140, 177);
					colorproperties.Color = PixelColor.FromColor(Color.LightSkyBlue);
					colorliterals.Color = new PixelColor(255, 255, 205, 34);
					colorconstants.Color = new PixelColor(255, 147, 199, 99);
					colorstrings.Color = new PixelColor(255, 236, 118, 0);
					colorincludes.Color = new PixelColor(255, 160, 130, 189);
					colorindicator.Color = new PixelColor(255, 211, 209, 85);
					colorbrace.Color = new PixelColor(255, 135, 211, 85);
					colorbracebad.Color = new PixelColor(255, 150, 58, 70);
					colorwhitespace.Color = new PixelColor(255, 241, 242, 243);
					colorfoldfore.Color = new PixelColor(255, 37, 92, 111);
					colorfoldback.Color = new PixelColor(255, 41, 49, 52);
					colorselectionfore.Color = new PixelColor(255, 255, 255, 255);
					colorselectionback.Color = new PixelColor(255, 71, 71, 71);
					break;
			}

			scriptedit.ScriptBackground = colorscriptbackground.Color.ToColor();
			scriptedit.LineNumbers = colorlinenumbers.Color.ToColor();
			scriptedit.PlainText = colorplaintext.Color.ToColor();
			scriptedit.Comments = colorcomments.Color.ToColor();
			scriptedit.Keywords = colorkeywords.Color.ToColor();
			scriptedit.Properties = colorproperties.Color.ToColor();
			scriptedit.Strings = colorstrings.Color.ToColor();
			scriptedit.Literals = colorliterals.Color.ToColor();
			scriptedit.Constants = colorconstants.Color.ToColor();
			scriptedit.Includes = colorincludes.Color.ToColor();
			scriptedit.SelectionForeColor = colorselectionfore.Color.ToColor();
			scriptedit.SelectionBackColor = colorselectionback.Color.ToColor();
			scriptedit.ScriptIndicator = colorindicator.Color.ToColor();
			scriptedit.BraceHighlight = colorbrace.Color.ToColor();
			scriptedit.BadBraceHighlight = colorbracebad.Color.ToColor();
			scriptedit.WhitespaceColor = colorwhitespace.Color.ToColor();
			scriptedit.FoldForeColor = colorfoldfore.Color.ToColor();
			scriptedit.FoldBackColor = colorfoldback.Color.ToColor();
		}

		#endregion

		#region ================== Recovery

		private void autosave_CheckedChanged(object sender, EventArgs e)
		{
			foreach(Control c in autosavegroupbox.Controls)
			{
				if (c == autosave || c == autosavedisabledwarning)
					continue;

				c.Enabled = autosave.Checked;
			}

			autosavedisabledwarning.Visible = !autosave.Checked;

		}

		#endregion

		#region ================== Toasts

		private void tbToastDuration_WhenTextChanged(object sender, EventArgs e)
		{
			if (!allowapplycontrol)
				return;

			if (tbToastDuration.GetResult(1) <= 0)
			{
				allowapplycontrol = false;
				tbToastDuration.Text = "1";
				allowapplycontrol = true;
			}
		}

		private void cbToastsEnabled_CheckedChanged(object sender, EventArgs e)
		{
			SetToastSettingEnabled(cbToastsEnabled.Checked);
		}

		private void SetToastSettingEnabled(bool enabled)
		{
			foreach (Control c in tabtoasts.Controls)
			{
				if (c == cbToastsEnabled)
					continue;

				c.Enabled = cbToastsEnabled.Checked;
			}
		}

		private void autosaveinterval_ValueChanged(object sender, EventArgs e)
		{
			autosaveintervallabel.Text = $"{autosaveinterval.Value} minute" + (autosaveinterval.Value > 1 ? "s" : "");
		}

		private void autosavecount_ValueChanged(object sender, EventArgs e)
		{
			autosavecountlabel.Text = autosavecount.Value.ToString();
		}

		#endregion

		#region ================== Screenshots Stuff (mxd)

		private void resetscreenshotsdir_Click(object sender, EventArgs e) 
		{
			screenshotsfolderpath.Text = General.DefaultScreenshotsPath;
			browseScreenshotsFolderDialog.SelectedPath = General.DefaultScreenshotsPath;
		}

		private void browsescreenshotsdir_Click(object sender, EventArgs e) 
		{
			if(browseScreenshotsFolderDialog.ShowDialog(General.MainWindow) == DialogResult.OK) 
				screenshotsfolderpath.Text = browseScreenshotsFolderDialog.SelectedPath;
		}

		#endregion

		private void PreferencesForm_HelpRequested(object sender, HelpEventArgs hlpevent)
		{
			if(!actionkey.Focused)
			{
				General.ShowHelp("w_preferences.html");
				hlpevent.Handled = true;
			}
		}

	}
}
