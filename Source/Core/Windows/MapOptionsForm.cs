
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
using System.Windows.Forms;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.IO;
using System.IO;
using CodeImp.DoomBuilder.Config;

#endregion

namespace CodeImp.DoomBuilder.Windows
{
	internal partial class MapOptionsForm : DelayedForm
	{
		private readonly MapOptions options;
		private readonly bool newmap;
		private ExternalCommandSettings reloadresourceprecommand;
		private ExternalCommandSettings reloadresourcepostcommand;
		private ExternalCommandSettings testprecommand;
		private ExternalCommandSettings testpostcommand;
		private bool prepostcommandsmodified;
		private readonly int initialformheight;
		
		public MapOptions Options { get { return options; } }
		
		public MapOptionsForm(MapOptions options, bool newmap)
		{
			this.newmap = newmap;

			InitializeComponent();
			this.initialformheight = Height;

			this.options = options;

			prepostcommandsmodified = false;
			reloadresourceprecommand = options.ReloadResourcePreCommand ;
			reloadresourcepostcommand = options.ReloadResourcePostCommand ;
			testprecommand = options.TestPreCommand ;
			testpostcommand = options.TestPostCommand;

			foreach (KeyValuePair<string, ScriptConfiguration> group in General.CompiledScriptConfigs)
			{
				scriptcompiler.Items.Add(group.Value);
			}

			for(int i = 0; i < General.Configs.Count; i++)
			{
				if(!General.Configs[i].Enabled) continue;
				
				int index = config.Items.Add(General.Configs[i]);

				if(newmap && !string.IsNullOrEmpty(General.Settings.LastUsedConfigName) && General.Configs[i].Name == General.Settings.LastUsedConfigName) 
				{
					config.SelectedIndex = index;
				}
				else if(string.Compare(General.Configs[i].Filename, options.ConfigFile, true) == 0)
				{
					config.SelectedIndex = index;
				}
			}

			if(config.SelectedIndex == -1) 
			{
				for(int i = 0; i < General.Configs.Count; i++) 
				{
					if(General.Configs[i].Enabled) continue;

					if((newmap && !string.IsNullOrEmpty(General.Settings.LastUsedConfigName) && General.Configs[i].Name == General.Settings.LastUsedConfigName) ||
						string.Compare(General.Configs[i].Filename, options.ConfigFile, true) == 0) 
					{
						config.SelectedIndex = config.Items.Add(General.Configs[i]);
						break;
					}
				}
			}

			if(config.SelectedIndex == -1 && config.Items.Count > 0) config.SelectedIndex = 0;


			if(General.Map != null) datalocations.StartPath = General.Map.FilePathName;

			if(!string.IsNullOrEmpty(options.CurrentName)) levelname.Text = options.CurrentName;
			if(!string.IsNullOrEmpty(options.FullCurrentName)) fulllevelname.Text = options.FullCurrentName;

			strictpatches.Checked = options.StrictPatches;

			datalocations.IsMapControl = true;
			datalocations.GameConfiguration = GetGameConfiguration();
			datalocations.EditResourceLocationList(options.Resources);
			datalocations.OnContentChanged += UpdateDetectedResource;
			UpdateDetectedResource();

		}

		private GameConfiguration GetGameConfiguration()
        {
			if (config.Items.Count == 0 || config.SelectedIndex < 0) return null;

			return new GameConfiguration((config.SelectedItem as ConfigurationInfo).Configuration);
        }

		private void apply_Click(object sender, EventArgs e)
		{
			if(config.SelectedIndex == -1)
			{
				MessageBox.Show(this, "Please select a game configuration to use for editing your map.", Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
				config.Focus();
				return;
			}

			if(scriptcompiler.Enabled && scriptcompiler.SelectedIndex == -1)
			{
				MessageBox.Show(this, "Please select a script type to use for editing your map.", Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
				scriptcompiler.Focus();
				return;
			}
			
			if(levelname.Text.Length == 0)
			{
				MessageBox.Show(this, "Please enter a level name for your map.", Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
				levelname.Focus();
				return;
			}

			ConfigurationInfo configinfo = config.SelectedItem as ConfigurationInfo;
			DataLocationList locations = datalocations.GetResources();

			if(!configinfo.ValidateMapName(levelname.Text.ToUpperInvariant())) 
			{
				MessageBox.Show(this, "Chosen map name conflicts with a lump name defined for current map format.\n", Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
				levelname.Focus();
				return;
			}

			if(!datalocations.ResourcesAreValid()) 
			{
				MessageBox.Show(this, "Cannot " + (newmap ? "create map" : "change map settings") + ": at least one resource doesn't exist!", Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
				datalocations.Focus();
				return;
			}

			if (newmap)
			{
				General.Settings.LastUsedConfigName = configinfo.Name;
			}
			
			if(!newmap)
			{

				if((levelname.Text != options.CurrentName) && (General.Map != null) &&
				   (!string.IsNullOrEmpty(General.Map.FilePathName)) && File.Exists(General.Map.FilePathName))
				{
					WAD sourcewad = new WAD(General.Map.WorkingFilePathName, true);
					bool conflictingname = (sourcewad.FindLumpIndex(levelname.Text) > -1);
					sourcewad.Dispose();

					if(conflictingname)
					{
						if(General.ShowWarningMessage("The map name \"" + levelname.Text + "\" is already in use by another map or data lump in the source WAD file. Saving your map with this name will cause conflicting data lumps in the WAD file. Do you want to continue?", MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button2) == DialogResult.No)
						{
							return;
						}
					}
				}

				if((levelname.Text != options.CurrentName) && (General.Map != null) && (string.IsNullOrEmpty(General.Map.FilePathName)))
				{
					General.Map.FileTitle = levelname.Text + ".wad";
				}

				
				if((options.ConfigFile != "") && (configinfo.Filename != options.ConfigFile))
				{
					if(configinfo.Configuration.ReadSetting("formatinterface", "") != General.Map.Config.FormatInterface)
					{
						if(General.ShowWarningMessage("The game configuration you selected uses a different file format than your current map. Because your map was not designed for this format it may cause the map to work incorrectly in the game. Do you want to continue?", MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button2) == DialogResult.No)
						{
							for(int i = 0; i < config.Items.Count; i++)
							{
								if(string.Compare((config.Items[i] as ConfigurationInfo).Filename, options.ConfigFile, true) == 0)
								{
									config.SelectedIndex = i;
									datalocations.GameConfiguration = GetGameConfiguration();
								}
							}
							return;
						} 

						General.Map.IsChanged = true;
					}
				}
			}
			
			options.ClearResources();
			options.ConfigFile = (config.SelectedItem as ConfigurationInfo).Filename;
			options.CurrentName = levelname.Text.Trim().ToUpper();
			options.FullCurrentName = fulllevelname.Text.Trim();
			options.StrictPatches = strictpatches.Checked;
			options.CopyResources(datalocations.GetResources());

			if (prepostcommandsmodified)
			{
				options.ReloadResourcePreCommand = reloadresourceprecommand;
				options.ReloadResourcePostCommand = reloadresourcepostcommand;
				options.TestPreCommand = testprecommand;
				options.TestPostCommand = testpostcommand;
			}

			if(scriptcompiler.Enabled) 
			{
				ScriptConfiguration scriptcfg = scriptcompiler.SelectedItem as ScriptConfiguration;
				foreach(KeyValuePair<string, ScriptConfiguration> group in General.CompiledScriptConfigs) 
				{
					if(group.Value == scriptcfg)
					{
						options.ScriptCompiler = group.Key;
						break;
					}
				}
			}

			if(longtexturenames.Enabled) options.UseLongTextureNames = longtexturenames.Checked;


			this.DialogResult = DialogResult.OK;
			this.Close();
		}

		private void cancel_Click(object sender, EventArgs e)
		{
			this.DialogResult = DialogResult.Cancel;
			this.Close();
		}

		private void config_SelectedIndexChanged(object sender, EventArgs e)
		{
			if(config.SelectedIndex < 0) return;
				
			ConfigurationInfo info = config.SelectedItem as ConfigurationInfo;
			if(info == null) return;

			if(newmap || levelname.Text.Trim().Length == 0) 
			{
				levelname.Text = info.DefaultLumpName;
			}
			examplelabel.Text = info.DefaultLumpName;

			string scriptconfig = string.Empty;
			if(!string.IsNullOrEmpty(options.ScriptCompiler) && General.CompiledScriptConfigs.ContainsKey(options.ScriptCompiler))
			{
				scriptconfig = options.ScriptCompiler;
			}
			else if(!string.IsNullOrEmpty(info.DefaultScriptCompiler) && General.CompiledScriptConfigs.ContainsKey(info.DefaultScriptCompiler))
			{
				scriptconfig = info.DefaultScriptCompiler;
			}

			if(!string.IsNullOrEmpty(scriptconfig))
			{
				scriptcompiler.Enabled = true;
				scriptcompiler.SelectedItem = General.CompiledScriptConfigs[scriptconfig];
				scriptcompilerlabel.Enabled = true;
			}
			else
			{
				scriptcompiler.Enabled = false;
				scriptcompiler.SelectedIndex = -1;
				scriptcompilerlabel.Enabled = false;
			}

			datalocations.GameConfiguration = GetGameConfiguration();
			datalocations.FixedResourceLocationList(info.GetPresetResources(datalocations.GetResources()));
			UpdateDetectedResource();

			longtexturenames.Enabled = info.Configuration.ReadSetting("longtexturenames", false);
			longtexturenames.Checked = longtexturenames.Enabled && options.UseLongTextureNames;
		}

		private void UpdateDetectedResource()
		{
			var info = config.SelectedItem as ConfigurationInfo;
			if(info == null) return;

			DataLocationList mapResources = datalocations.GetResources();
			datalocations.UpdateFixedResourceLocationList(info.GetPresetResources(mapResources));
			datalocations.SetDetectedSRB2Resource(info.GetDetectedSRB2Resource(mapResources));
		}

		private void levelname_KeyPress(object sender, KeyPressEventArgs e)
		{
			string allowedchars = Lump.MAP_LUMP_NAME_CHARS + Lump.MAP_LUMP_NAME_CHARS.ToLowerInvariant() + "\b";

			if(allowedchars.IndexOf(e.KeyChar) == -1)
			{
				e.Handled = true;
			}
		}

		private void MapOptionsForm_HelpRequested(object sender, HelpEventArgs hlpevent)
		{
			General.ShowHelp("w_mapoptions.html");
			hlpevent.Handled = true;
		}


		private void prepostcommands_Click(object sender, EventArgs e)
		{
			PreAndPostCommandsForm papcf = new PreAndPostCommandsForm(reloadresourceprecommand, reloadresourcepostcommand, testprecommand, testpostcommand);
			papcf.ShowDialog();

			if (papcf.DialogResult == DialogResult.OK)
			{
				reloadresourceprecommand = papcf.GetReloadResourcePreCommand();
				reloadresourcepostcommand = papcf.GetReloadResourcePostCommand();
				testprecommand = papcf.GetTestPreCommand();
				testpostcommand = papcf.GetTestPostCommand();

				prepostcommandsmodified = true;
			}
		}

        private void datalocations_OnWarningsChanged(int size)
        {
			Height = initialformheight + size;
			Refresh();
		}
    }
}
