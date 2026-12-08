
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
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.GZBuilder.Data;
using CodeImp.DoomBuilder.IO;

#endregion

namespace CodeImp.DoomBuilder.Windows
{
	internal partial class ConfigForm : DelayedForm
	{
		private GameConfiguration gameconfig;
		private ConfigurationInfo configinfo;
		private List<DefinedTextureSet> copiedsets;
		private bool preventchanges;
		private bool reloadresources;
		private readonly int initialformheight;

		private ConfigurationInfo configinfocopy;

		public bool ReloadResources { get { return reloadresources; } }

		public ConfigForm()
		{
			ListViewItem lvi;
			
			InitializeComponent();
			tabs.SelectedIndexChanged += (sender, args) => {
				if(tabs.SelectedTab == tabresources) UpdateDetectedResource();
			};
			this.initialformheight = Height;
			General.ApplyMonoListViewFix(listtextures);

			#if NO_WIN32
			testprogramdialog.Filter = "All files|*";
			#endif

			columnname.Width = listconfigs.ClientRectangle.Width - SystemInformation.VerticalScrollBarWidth - 2;
			
			foreach(ConfigurationInfo ci in General.Configs)
			{
				lvi = listconfigs.Items.Add(ci.Name);
				lvi.Tag = ci.Clone();
				lvi.Checked = ci.Enabled;
				lvi.ForeColor = (ci.Enabled ? SystemColors.WindowText : SystemColors.InactiveCaptionText);

				if((General.Map != null) && (General.Map.ConfigSettings.Filename == ci.Filename))
					lvi.Selected = true;
			}
			
			foreach(NodebuilderInfo nodebuilder in General.Nodebuilders)
			{
				if(!IsRecommendedSrb2Nodebuilder(nodebuilder.Name)) continue;
				nodebuildersave.Items.Add(nodebuilder);
				nodebuildertest.Items.Add(nodebuilder);
			}
			
			listconfigs.ItemChecked += listconfigs_ItemChecked;
			listconfigs.SelectedIndexChanged += listconfigs_SelectedIndexChanged;

			listconfigs_MouseUp(this, new MouseEventArgs(MouseButtons.None, 0, 0, 0, 0));
		}
		
		public void ShowTab(int index)
		{
			tabs.SelectedIndex = index;
		}

		private void listconfigs_SelectedIndexChanged(object sender, EventArgs e)
		{
			if(listconfigs.SelectedItems.Count > 0)
			{
				tabs.Enabled = true;

				preventchanges = true;

				configinfo = listconfigs.SelectedItems[0].Tag as ConfigurationInfo;
				
				gameconfig = new GameConfiguration(configinfo.Configuration);

				labeltestgamefolder.Visible = testgamefolder.Visible = browsetestgamefolder.Visible =
					testgamefolderhint.Visible = gameconfig.SupportsSeparateTestGameFolder;

				configinfo.ApplyDefaults(gameconfig);

				configdata.GameConfiguration = gameconfig;
				configdata.EditResourceLocationList(configinfo.Resources);
				
				nodebuildersave.SelectedIndex = -1;
				for(int i = 0; i < nodebuildersave.Items.Count; i++)
				{
					NodebuilderInfo ni = nodebuildersave.Items[i] as NodebuilderInfo;
					
					if(String.CompareOrdinal(ni.Name, configinfo.NodebuilderSave) == 0)
					{
						nodebuildersave.SelectedIndex = i;
						break;
					}
				}
				
				nodebuildertest.SelectedIndex = -1;
				for(int i = 0; i < nodebuildertest.Items.Count; i++)
				{
					NodebuilderInfo ni = nodebuildertest.Items[i] as NodebuilderInfo;
					
					if(String.CompareOrdinal(ni.Name, configinfo.NodebuilderTest) == 0)
					{
						nodebuildertest.SelectedIndex = i;
						break;
					}
				}
				
				ReloadPresetSelector();
				
				listtextures.Items.Clear();
				foreach(DefinedTextureSet ts in configinfo.TextureSets)
				{
					ListViewItem item = listtextures.Items.Add(ts.Name);
					item.Tag = ts;
					item.ImageIndex = 0;
				}
				listtextures.Sort();
				
				RefillEditingModes();
				
				RefillStartModes();

				preventchanges = false;
				if(tabs.SelectedTab == tabresources) UpdateDetectedResource();
			}
		}
		
		private void listconfigs_KeyUp(object sender, KeyEventArgs e)
		{
			if(listconfigs.SelectedItems.Count == 0)
			{
				gameconfig = null;
				configinfo = null;
				configdata.FixedResourceLocationList(new DataLocationList());
				configdata.EditResourceLocationList(new DataLocationList());
				nodebuildersave.SelectedIndex = -1;
				nodebuildertest.SelectedIndex = -1;
				cbEngineSelector.Items.Clear();
				presetname.Clear();
				testapplication.Text = "";
				testgamefolder.Clear();
				labeltestgamefolder.Visible = testgamefolder.Visible = browsetestgamefolder.Visible = testgamefolderhint.Visible = false;
				testparameters.Text = "";
				shortpaths.Checked = false;
				linuxpaths.Checked = false;
				customparameters.Checked = false;
				tabs.Enabled = false;
				listtextures.Items.Clear();
			}
		}
		
		private void listconfigs_MouseUp(object sender, MouseEventArgs e)
		{
			listconfigs_KeyUp(sender, new KeyEventArgs(Keys.None));
		}

		private void listconfigs_ItemChecked(object sender, ItemCheckedEventArgs e) 
		{
			e.Item.ForeColor = (e.Item.Checked ? SystemColors.WindowText : SystemColors.InactiveCaptionText);
		}
		
		private void resourcelocations_OnContentChanged()
		{
			if(configinfo == null) return;
			
			configinfo.Resources.Clear();
			configinfo.Resources.AddRange(configdata.GetResources());
			if(!preventchanges)
			{
				configinfo.Changed = true;
				reloadresources = true;
				UpdateDetectedResource();
			}
		}

		private void UpdateDetectedResource()
		{
			configdata.SetDetectedSRB2Resource(configinfo?.GetDetectedSRB2Resource());
		}

		private void nodebuildersave_SelectedIndexChanged(object sender, EventArgs e)
		{
			UpdateNodebuilderDescription(nodebuildersave, nodebuildersavedescription);

			if(preventchanges || configinfo == null || nodebuildersave.SelectedItem == null) return;
			
			configinfo.NodebuilderSave = (nodebuildersave.SelectedItem as NodebuilderInfo).Name;
			configinfo.Changed = true;
		}

		private void nodebuildertest_SelectedIndexChanged(object sender, EventArgs e)
		{
			UpdateNodebuilderDescription(nodebuildertest, nodebuildertestdescription);

			if(preventchanges || configinfo == null || nodebuildertest.SelectedItem == null) return;

			configinfo.NodebuilderTest = (nodebuildertest.SelectedItem as NodebuilderInfo).Name;
			configinfo.Changed = true;
		}

		private static bool IsRecommendedSrb2Nodebuilder(string name)
		{
			switch(name)
			{
				case "zdbsp_auto":
				case "zdbsp_normal":
				case "zdbsp_fast":
				case "zdbsp_udmf_normal":
				case "zdbsp_udmf_fast":
				case "zdbsp_udmf_compressed":
				case "zdbsp_udmf_compressed_huge":
					return true;
				default:
					return false;
			}
		}

		private static void UpdateNodebuilderDescription(ComboBox selector, Label descriptionlabel)
		{
			NodebuilderInfo nodebuilder = selector.SelectedItem as NodebuilderInfo;
			descriptionlabel.Text = (nodebuilder != null ? nodebuilder.Description : string.Empty);
		}

		private void RefillEditingModes()
		{
			listmodes.BeginUpdate();
			listmodes.Items.Clear();

			foreach(EditModeInfo emi in General.Editing.ModesInfo)
			{
				if(!emi.IsOptional || emi.Attributes.IsDeprecated) continue;
				if(emi.Attributes.SupportedMapFormats != null
					&& Array.IndexOf(emi.Attributes.SupportedMapFormats, gameconfig.FormatInterface) == -1) continue;
				if(emi.Attributes.RequiredMapFeatures != null
					&& !gameconfig.SupportsMapFeatures(emi.Attributes.RequiredMapFeatures)) continue;

				ListViewItem item = listmodes.Items.Add(emi.Attributes.DisplayName);
				item.Tag = emi;
				item.SubItems.Add(emi.Plugin.Plug.Name);
				item.UseItemStyleForSubItems = true;
				item.Checked = (configinfo.EditModes.ContainsKey(emi.Type.FullName)
					&& configinfo.EditModes[emi.Type.FullName]);
			}

			listmodes.EndUpdate();
			listmodes.AutoResizeColumns(ColumnHeaderAutoResizeStyle.ColumnContent);
		}
		
		private void testapplication_TextChanged(object sender, EventArgs e)
		{
			if(preventchanges || configinfo == null) return;

			bool unnamed = configinfo.TestProgramName == EngineInfo.DEFAULT_ENGINE_NAME;
			configinfo.TestProgram = testapplication.Text;
			if(unnamed && !string.IsNullOrEmpty(configinfo.TestProgram))
			{
				SetPresetName(GetDefaultPresetName(configinfo.TestProgram));
				presetname.Text = configinfo.TestProgramName;
			}
			configinfo.Changed = true;
		}

		private void presetname_TextChanged(object sender, EventArgs e)
		{
			if(preventchanges || configinfo == null || string.IsNullOrWhiteSpace(presetname.Text)) return;
			SetPresetName(presetname.Text.Trim());
		}

		private void presetname_Leave(object sender, EventArgs e)
		{
			if(configinfo != null) presetname.Text = configinfo.TestProgramName;
		}

		private void SetPresetName(string name)
		{
			configinfo.TestProgramName = name;
			configinfo.Changed = true;
			int index = configinfo.CurrentEngineIndex;

			bool wasPrevented = preventchanges;
			preventchanges = true;
			cbEngineSelector.Items[index] = configinfo.TestProgramName;
			cbEngineSelector.SelectedIndex = index;
			preventchanges = wasPrevented;
		}

		private static string GetDefaultPresetName(string program)
		{
			string name = Path.GetFileName(Path.GetDirectoryName(program));
			return string.IsNullOrEmpty(name) ? Path.GetFileNameWithoutExtension(program) : name;
		}

		private void presetresources_Click(object sender, EventArgs e)
		{
			EngineInfo preset = configinfo.ActiveTestEngine;
			using(var form = new TestPresetResourcesForm(gameconfig, preset))
			{
				if(form.ShowDialog(this) != DialogResult.OK) return;
				preset.Resources = form.Resources;
				preset.IncludeSharedResources = form.IncludeSharedResources;
				configinfo.Changed = true;
				CreateParametersExample();
			}
		}

		private void testgamefolder_TextChanged(object sender, EventArgs e)
		{
			if(preventchanges || configinfo == null) return;

			configinfo.TestGameFolder = testgamefolder.Text;
			configinfo.Changed = true;
		}

		private void testparameters_TextChanged(object sender, EventArgs e)
		{
			if(preventchanges || configinfo == null) return;

			configinfo.TestParameters = testparameters.Text;
			configinfo.Changed = true;

			CreateParametersExample();
		}
		
		private void CreateParametersExample()
		{
			if(General.Map != null && configinfo != null)
			{
				testresult.Text = General.Map.Launcher.ConvertParameters(testparameters.Text, configinfo.TestSkill,
					shortpaths.Checked, linuxpaths.Checked, configinfo);
			}
		}
		
		private void apply_Click(object sender, EventArgs e)
		{
			ConfigurationInfo ci;

			for(int i = 0; i < listconfigs.Items.Count; i++)
			{
				ci = listconfigs.Items[i].Tag as ConfigurationInfo;
				if(!listconfigs.Items[i].Checked || ci.GetPresetResources().IsValid()) continue;

				listconfigs.Items[i].Selected = true;
				tabs.SelectedTab = ci.ActiveTestEngine.Resources.IsValid() ? tabresources : tabtesting;
				MessageBox.Show(this, "A resource for the testing preset \"" + ci.TestProgramName
					+ "\" could not be found.", Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
				return;
			}

			for(int i = 0; i < listconfigs.Items.Count; i++) 
			{
				ci = listconfigs.Items[i].Tag as ConfigurationInfo;
				ci.Enabled = listconfigs.Items[i].Checked;

				ConfigurationInfo saved = General.Configs[i];
				saved.Enabled = ci.Enabled;
				if(!ci.Changed) continue;

				if(!reloadresources && General.Map != null && General.Map.ConfigSettings == saved)
				{
					DataLocationList mapResources = General.Map.Options.Resources;
					reloadresources = !saved.GetMapResources(mapResources).MatchesResources(ci.GetMapResources(mapResources));
				}
				saved.Apply(ci);
			}

			General.SaveGameSettings();
			
			this.DialogResult = DialogResult.OK;
			this.Close();
		}

		private void cancel_Click(object sender, EventArgs e)
		{
			this.DialogResult = DialogResult.Cancel;
			this.Close();
		}

		private void browsetestprogram_Click(object sender, EventArgs e)
		{
			if(testapplication.Text.Length > 0)
			{
				try { testprogramdialog.InitialDirectory = Path.GetDirectoryName(testapplication.Text); }
				catch(Exception) { }
			}
			
			if(testprogramdialog.ShowDialog() == DialogResult.OK)
			{
				testapplication.Text = testprogramdialog.FileName;
			}
		}

		private void browsetestgamefolder_Click(object sender, EventArgs e)
		{
			string initialfolder = testgamefolder.Text.Trim();
			if(!Directory.Exists(initialfolder) && File.Exists(testapplication.Text))
				initialfolder = Path.GetDirectoryName(testapplication.Text);

			var dialog = new Controls.FolderSelectDialog
			{
				Title = "Select the SRB2 game folder",
				InitialDirectory = Directory.Exists(initialfolder) ? initialfolder : ""
			};
			if(dialog.ShowDialog(Handle))
				testgamefolder.Text = dialog.FileName;
		}

		private void customparameters_CheckedChanged(object sender, EventArgs e)
		{
			if(preventchanges || configinfo == null) return;

			configinfo.CustomParameters = customparameters.Checked;
			if(customparameters.Checked)
			{
				configinfo.TestParameters = testparameters.Text;
				configinfo.TestShortPaths = shortpaths.Checked;
				configinfo.TestLinuxPaths = linuxpaths.Checked;
			}
			configinfo.Changed = true;
			UpdateParameterControls();
		}

		private void UpdateParameterControls()
		{
			labelparameters.Visible = customparameters.Checked;
			testparameters.Visible = customparameters.Checked;
			shortpaths.Visible = customparameters.Checked;
			linuxpaths.Visible = customparameters.Checked;

			if(General.Map != null)
			{
				labelresult.Visible = customparameters.Checked;
				testresult.Visible = customparameters.Checked;
				noresultlabel.Visible = false;
			}
			else
			{
				labelresult.Visible = false;
				testresult.Visible = false;
				noresultlabel.Visible = customparameters.Checked;
			}
			if(customparameters.Checked) CreateParametersExample();
		}
		
		private void shortpaths_CheckedChanged(object sender, EventArgs e)
		{
			if(preventchanges || configinfo == null) return;
			if (linuxpaths.Checked && shortpaths.Checked)
			{
				linuxpaths.Checked = false;
			}
			configinfo.TestShortPaths = shortpaths.Checked;
			configinfo.Changed = true;
			
			CreateParametersExample();
		}
        private void Linuxpaths_CheckedChanged(object sender, EventArgs e)
        {
            if(preventchanges || configinfo == null) return;
			if (linuxpaths.Checked && shortpaths.Checked)
			{
				shortpaths.Checked = false;
			}
            configinfo.TestLinuxPaths = linuxpaths.Checked;
            configinfo.Changed = true;

            CreateParametersExample();

        }
		private void addtextureset_Click(object sender, EventArgs e)
		{
			DefinedTextureSet s = new DefinedTextureSet("New Texture Set");
			TextureSetForm form = new TextureSetForm();
			form.Setup(s);
			if(form.ShowDialog(this) == DialogResult.OK)
			{
				configinfo.TextureSets.Add(s);
				configinfo.Changed = true;
				ListViewItem item = listtextures.Items.Add(s.Name);
				item.Tag = s;
				item.ImageIndex = 0;
				listtextures.Sort();
				reloadresources = true;
			}
		}

		private void edittextureset_Click(object sender, EventArgs e)
		{
			if(listtextures.SelectedItems.Count > 0)
			{
				DefinedTextureSet s = (listtextures.SelectedItems[0].Tag as DefinedTextureSet);
				TextureSetForm form = new TextureSetForm();
				form.Setup(s);
				form.ShowDialog(this);
				listtextures.SelectedItems[0].Text = s.Name;
				listtextures.Sort();
				reloadresources = true;
			}
		}
		
		private void removetextureset_Click(object sender, EventArgs e)
		{
			while(listtextures.SelectedItems.Count > 0)
			{
				DefinedTextureSet s = (listtextures.SelectedItems[0].Tag as DefinedTextureSet);
				configinfo.TextureSets.Remove(s);
				configinfo.Changed = true;
				listtextures.SelectedItems[0].Remove();
				reloadresources = true;
			}
		}
		
		private void listtextures_SelectedIndexChanged(object sender, EventArgs e)
		{
			edittextureset.Enabled = listtextures.SelectedItems.Count > 0;
			removetextureset.Enabled = listtextures.SelectedItems.Count > 0;
			copytexturesets.Enabled = listtextures.SelectedItems.Count > 0;
			exporttexturesets.Enabled = listtextures.SelectedItems.Count > 0;
		}
		
		private void listtextures_DoubleClick(object sender, EventArgs e)
		{
			edittextureset_Click(sender, e);
		}
		
		private void copytexturesets_Click(object sender, EventArgs e)
		{
			copiedsets = new List<DefinedTextureSet>();
			foreach(ListViewItem item in listtextures.SelectedItems)
			{
				DefinedTextureSet s = (item.Tag as DefinedTextureSet);
				copiedsets.Add(s.Copy());
			}
			
			pastetexturesets.Enabled = true;
		}
		
		private void pastetexturesets_Click(object sender, EventArgs e)
		{
			if(copiedsets != null)
			{
				foreach(DefinedTextureSet ts in copiedsets)
				{
					DefinedTextureSet s = ts.Copy();
					ListViewItem item = listtextures.Items.Add(s.Name);
					item.Tag = s;
					item.ImageIndex = 0;
					configinfo.TextureSets.Add(s);
				}
				listtextures.Sort();
				reloadresources = true;
				configinfo.Changed = true;
			}
		}
		
		private void restoretexturesets_Click(object sender, EventArgs e)
		{
			if(MessageBox.Show(this, "This will add the default Texture Sets from the Game Configuration. Do you want to continue?",
				"Add Default Sets", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
			{
				foreach(DefinedTextureSet ts in gameconfig.TextureSets)
				{
					DefinedTextureSet s = ts.Copy();
					ListViewItem item = listtextures.Items.Add(s.Name);
					item.Tag = s;
					item.ImageIndex = 0;
					configinfo.TextureSets.Add(s);
				}
				listtextures.Sort();
				reloadresources = true;
				configinfo.Changed = true;
			}
		}
		
		private void listmodes_ItemChecked(object sender, ItemCheckedEventArgs e)
		{
			if(preventchanges) return;

			if(configinfo == null) return;

			if(e.Item.ForeColor == SystemColors.GrayText) e.Item.Checked = false;
			
			EditModeInfo emi = (e.Item.Tag as EditModeInfo);
			bool currentstate = (configinfo.EditModes.ContainsKey(emi.Type.FullName) && configinfo.EditModes[emi.Type.FullName]);
			if(e.Item.Checked && !currentstate)
			{
				configinfo.EditModes[emi.Type.FullName] = true;
				configinfo.Changed = true;
			}
			else if(!e.Item.Checked && currentstate)
			{
				configinfo.EditModes[emi.Type.FullName] = false;
				configinfo.Changed = true;
			}
			
			preventchanges = true;
			RefillStartModes();
			preventchanges = false;
		}

		private void ConfigForm_HelpRequested(object sender, HelpEventArgs hlpevent)
		{
			General.ShowHelp("w_gameconfigurations.html");
			hlpevent.Handled = true;
		}
		
		private void RefillStartModes()
		{
			startmode.Items.Clear();
			foreach(ListViewItem item in listmodes.Items)
			{
				if(item.Checked)
				{
					EditModeInfo emi = (item.Tag as EditModeInfo);
					if(emi.Attributes.SafeStartMode)
					{
						int newindex = startmode.Items.Add(emi);
						if(emi.Type.Name == configinfo.StartMode) startmode.SelectedIndex = newindex;
					}
				}
			}
			
			if((startmode.SelectedItem == null) && (startmode.Items.Count > 0))
			{
				startmode.SelectedIndex = 0;
				EditModeInfo emi = (startmode.SelectedItem as EditModeInfo);
				configinfo.StartMode = emi.Type.Name;
				configinfo.Changed = true;
			}
		}
		
		private void startmode_SelectedIndexChanged(object sender, EventArgs e)
		{
			if(preventchanges || (configinfo == null)) return;
			
			if(startmode.SelectedItem != null)
			{
				EditModeInfo emi = (startmode.SelectedItem as EditModeInfo);
				configinfo.StartMode = emi.Type.Name;
				configinfo.Changed = true;
			}
		}

		private void btnNewEngine_Click(object sender, EventArgs e) 
		{
			if(testapplication.Text.Length > 0)
			{
				try { testprogramdialog.InitialDirectory = Path.GetDirectoryName(testapplication.Text); }
				catch(Exception) { }
			}

			if(testprogramdialog.ShowDialog(this) != DialogResult.OK) return;

			if(configinfo.TestEngines.Count != 1 || configinfo.TestProgramName != EngineInfo.DEFAULT_ENGINE_NAME
				|| !string.IsNullOrEmpty(configinfo.TestProgram))
			{
				configinfo.TestEngines.Add(new EngineInfo { TestSkill = (int)Math.Ceiling(gameconfig.Skills.Count / 2f) });
				configinfo.CurrentEngineIndex = configinfo.TestEngines.Count - 1;
			}
			configinfo.TestProgram = testprogramdialog.FileName;
			configinfo.TestProgramName = GetDefaultPresetName(testprogramdialog.FileName);
			configinfo.Changed = true;
			ReloadPresetSelector();
		}

		private void btnRemoveEngine_Click(object sender, EventArgs e) 
		{
			if(configinfo.TestEngines.Count < 2) return;

			int index = configinfo.CurrentEngineIndex;
			configinfo.ActiveTestEngine.Dispose();
			configinfo.TestEngines.RemoveAt(index);
			configinfo.CurrentEngineIndex = Math.Min(index, configinfo.TestEngines.Count - 1);
			configinfo.Changed = true;
			ReloadPresetSelector();
		}

		private void ReloadPresetSelector()
		{
			bool wasPrevented = preventchanges;
			preventchanges = true;
			cbEngineSelector.BeginUpdate();
			cbEngineSelector.Items.Clear();
			foreach(EngineInfo info in configinfo.TestEngines)
				cbEngineSelector.Items.Add(info.TestProgramName);

			cbEngineSelector.SelectedIndex = configinfo.CurrentEngineIndex;
			cbEngineSelector.EndUpdate();
			btnRemoveEngine.Enabled = configinfo.TestEngines.Count > 1;
			LoadPresetSettings();
			preventchanges = wasPrevented;
		}

		private void cbEngineSelector_SelectedIndexChanged(object sender, EventArgs e) 
		{
			if(preventchanges || configinfo == null || cbEngineSelector.SelectedIndex == -1) return;
			
			configinfo.CurrentEngineIndex = cbEngineSelector.SelectedIndex;
			configinfo.Changed = true;
			LoadPresetSettings();
		}

		private void LoadPresetSettings()
		{
			bool wasPrevented = preventchanges;
			preventchanges = true;
			presetname.Text = configinfo.TestProgramName;
			testapplication.Text = configinfo.TestProgram;
			testgamefolder.Text = configinfo.TestGameFolder;
			bool custom = configinfo.CustomParameters;
			testparameters.Text = custom ? configinfo.TestParameters : gameconfig.TestParameters;
			shortpaths.Checked = custom ? configinfo.TestShortPaths : gameconfig.TestShortPaths;
			linuxpaths.Checked = custom ? configinfo.TestLinuxPaths : gameconfig.TestLinuxPaths;
			customparameters.Checked = custom;
			UpdateParameterControls();
			preventchanges = wasPrevented;
		}

		private void ConfigForm_Shown(object sender, EventArgs e) 
		{
			if(listconfigs.SelectedItems.Count > 0) listconfigs.SelectedItems[0].EnsureVisible();
		}

		/// <summary>
		/// Imports texture sets from a configuration file.
		/// </summary>
		/// <param name="sender">The sender</param>
		/// <param name="e">The event arguments</param>
		private void importtexturesets_Click(object sender, EventArgs e)
		{
			if (importtexturesetdialog.ShowDialog() != DialogResult.OK)
				return;

			int numnewsets = 0;
			int numupdatedsets = 0;
			int numnewfilters = 0;
			bool foundsets = false;
			Configuration cfg;

			try
			{
				cfg = new Configuration(importtexturesetdialog.FileName, true);
			}
			catch (FileNotFoundException ex)
			{
				MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
				return;
			}

			if (cfg.ErrorResult)
			{
				string errordesc = "Error configuration file on line " + cfg.ErrorLine + ": " + cfg.ErrorDescription;
				MessageBox.Show(errordesc, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
				return;
			}

				Dictionary<string, DefinedTextureSet> texturesetmap = new Dictionary<string, DefinedTextureSet>();
			foreach (DefinedTextureSet dts in configinfo.TextureSets)
			{
				if (!texturesetmap.ContainsKey(dts.Name))
					texturesetmap[dts.Name] = dts;
			}

			foreach (DictionaryEntry rootde in cfg.Root)
			{
				string rootkey = rootde.Key.ToString();

				if (!rootkey.ToLowerInvariant().StartsWith("set"))
					continue;

				if (!(rootde.Value is ICollection))
					continue;

				string setname = string.Empty;
				List<string> setfilters = new List<string>();

				foreach (DictionaryEntry de in cfg.ReadSetting(rootkey, new Hashtable()))
				{
					string key = de.Key.ToString();

					if (key.ToLowerInvariant() == "name")
						setname = cfg.ReadSetting($"{rootkey}.name", string.Empty);
					else
					{
						if (Regex.IsMatch(key, @"^(filter\d+)$", RegexOptions.IgnoreCase))
						{
							string filter = cfg.ReadSetting($"{rootkey}.{key}", string.Empty);

							if (string.IsNullOrWhiteSpace(filter))
								continue;

							setfilters.Add(filter);
						}
					}
				}

				if (setfilters.Count == 0)
					continue;

				foundsets = true;

				if (texturesetmap.ContainsKey(setname))
				{
					bool updatedfilters = false;
					foreach (string filter in setfilters)
					{
						if (!texturesetmap[setname].Filters.Contains(filter))
						{
							texturesetmap[setname].Filters.Add(filter);
							numnewfilters++;
							updatedfilters = true;
						}
					}

					if (updatedfilters)
						numupdatedsets++;
				}
				else
				{
					DefinedTextureSet s = new DefinedTextureSet(setname);
					s.Filters.AddRange(setfilters);
					configinfo.TextureSets.Add(s);
					ListViewItem item = listtextures.Items.Add(s.Name);
					item.Tag = s;
					item.ImageIndex = 0;

					numnewsets++;
					numnewfilters += setfilters.Count;
				}

				configinfo.Changed = true;
			}

			if (numnewsets > 0 || numupdatedsets > 0)
			{
				listtextures.Sort();
				reloadresources = true;

				List<string> messages = new List<string>();

				if (numnewsets > 0) messages.Add($"Imported {numnewsets} new texture sets.");
				if (numupdatedsets > 0) messages.Add($"Updated {numupdatedsets} texture sets.");
				messages.Add($"Added {numnewfilters} filters to new or existing texture sets.");

				MessageBox.Show(string.Join(Environment.NewLine, messages), "Import successful", MessageBoxButtons.OK, MessageBoxIcon.Information);
			}
			else if (foundsets)
			{
				MessageBox.Show("No new set, or sets to update found in the configuration file.", "Nothing to import", MessageBoxButtons.OK, MessageBoxIcon.Information);
			}
			else
			{
				MessageBox.Show($"No texture sets to import found in the configuration file.", "Import unsuccessful", MessageBoxButtons.OK, MessageBoxIcon.Warning);
			}
		}

		/// <summary>
		/// Exports the selected texture sets into a configuration file.
		/// </summary>
		/// <param name="sender">The sender</param>
		/// <param name="e">The event arguments</param>
		private void exporttexturesets_Click(object sender, EventArgs e)
		{
			if (listtextures.SelectedItems.Count == 0)
			{
				MessageBox.Show("Please select texture sets to export.", "Nothing selected", MessageBoxButtons.OK, MessageBoxIcon.Information);
				return;
			}

			if (exporttexturesetdialog.ShowDialog() != DialogResult.OK)
				return;

			Configuration cfg = new Configuration(true);
			int count = 1;
			int numexportedsets = 0;
			int numexportedfilters = 0;

			foreach (ListViewItem item in listtextures.SelectedItems)
			{
				if (item.Tag is DefinedTextureSet dts)
				{
					dts.WriteToConfig(cfg, $"set{count}");
					count++;
					numexportedsets++;
					numexportedfilters += dts.Filters.Count;
				}
			}

			if (cfg.SaveConfiguration(exporttexturesetdialog.FileName))
			{
				MessageBox.Show($"Exported {numexportedsets} texture set{(numexportedsets != 0 ? "s" : "")} with {numexportedfilters} filter{(numexportedfilters != 0 ? "s" : "")}", "Export successful", MessageBoxButtons.OK, MessageBoxIcon.Information);
			}
			else
			{
				MessageBox.Show("Failed to write configuration file.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
			}
		}


		#region ============= Copy/Paste context menu (mxd)

		private void copypastemenu_Opening(object sender, System.ComponentModel.CancelEventArgs e) 
		{
			if(listconfigs.SelectedIndices.Count < 1) 
			{
				e.Cancel = true;
				return;
			}

			ConfigurationInfo current = listconfigs.SelectedItems[0].Tag as ConfigurationInfo;
			bool havecopiedconfig = configinfocopy != null;
			bool formatinterfacesmatch = havecopiedconfig && current.FormatInterface == configinfocopy.FormatInterface;

			pasteall.Enabled = formatinterfacesmatch;
			pasteengines.Enabled = (havecopiedconfig && configinfocopy.TestEngines.Count > 0);
			pasteresources.Enabled = (havecopiedconfig && configinfocopy.Resources.Count > 0);
			pastecolorpresets.Enabled = (formatinterfacesmatch && configinfocopy.LinedefColorPresets.Length > 0);
		}

		private void copyall_Click(object sender, EventArgs e) 
		{
			if(listconfigs.SelectedIndices.Count < 1) return;
			ConfigurationInfo current = listconfigs.SelectedItems[0].Tag as ConfigurationInfo;
			configinfocopy = current.Clone();

			General.Interface.DisplayStatus(StatusType.Info, "Copied \"" + configinfocopy.Name + "\" game configuration");
		}

		private void pasteall_Click(object sender, EventArgs e) 
		{
			if(listconfigs.SelectedIndices.Count < 1) return;

			ConfigurationInfo current = listconfigs.SelectedItems[0].Tag as ConfigurationInfo;
			current.PasteFrom(configinfocopy);

			listconfigs_SelectedIndexChanged(listconfigs, EventArgs.Empty);
			
			if(General.Map != null && General.Map.ConfigSettings.Name == current.Name)
				reloadresources = true;
			
			General.Interface.DisplayStatus(StatusType.Info, "Pasted game configuration from \"" + configinfocopy.Name + "\"");
		}

		private void pasteresources_Click(object sender, EventArgs e) 
		{
			if(listconfigs.SelectedIndices.Count < 1) return;

			ConfigurationInfo current = listconfigs.SelectedItems[0].Tag as ConfigurationInfo;
			current.PasteResourcesFrom(configinfocopy);

			listconfigs_SelectedIndexChanged(listconfigs, EventArgs.Empty);

			if(General.Map != null && General.Map.ConfigSettings.Name == current.Name)
				reloadresources = true;
			
			General.Interface.DisplayStatus(StatusType.Info, "Pasted resources from \"" + configinfocopy.Name + "\"");
		}

		private void pasteengines_Click(object sender, EventArgs e) 
		{
			if(listconfigs.SelectedIndices.Count < 1) return;

			ConfigurationInfo current = listconfigs.SelectedItems[0].Tag as ConfigurationInfo;
			current.PasteTestEnginesFrom(configinfocopy);

			listconfigs_SelectedIndexChanged(listconfigs, EventArgs.Empty);
			General.Interface.DisplayStatus(StatusType.Info, "Pasted testing presets from \"" + configinfocopy.Name + "\"");
		}

		private void pastecolorpresets_Click(object sender, EventArgs e) 
		{
			if(listconfigs.SelectedIndices.Count < 1) return;

			ConfigurationInfo current = listconfigs.SelectedItems[0].Tag as ConfigurationInfo;
			current.PasteColorPresetsFrom(configinfocopy);

			listconfigs_SelectedIndexChanged(listconfigs, EventArgs.Empty);
			General.Interface.DisplayStatus(StatusType.Info, "Pasted color presets from \"" + configinfocopy.Name + "\"");
		}

        #endregion

        private void configdata_OnWarningsChanged(int size)
        {
			Height = initialformheight + size;
			Refresh();
        }
    }
}
