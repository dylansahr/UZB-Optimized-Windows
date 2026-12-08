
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
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Map;
using System.IO;
using System.Collections;
using System.Text.RegularExpressions;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Config;

#endregion

namespace CodeImp.DoomBuilder.Windows
{
	internal partial class OpenMapOptionsForm : DelayedForm
	{
		private Configuration mapsettings;
		private MapOptions options;
		private MapFile mapsource;
		private readonly string filepathname;
		private readonly MapOptions initialoptions;
		private List<BatchNodebuildMap> packagemaps;
		private readonly Dictionary<string, MapFile> packagesources = new Dictionary<string, MapFile>(StringComparer.Ordinal);
		private string selectedpackageentry;
		private string selectedmapname;
		private static readonly Regex episodemapregex = new Regex("^E[1-9]M[1-9]$");
		private static readonly Regex noepisodemapregex = new Regex("^MAP[0-9][0-9]$");
		private readonly int initialformheight;
		private bool settingsloaded;

		public MapOptions Options { get { return options; } }

		private sealed class MapFile
		{
			internal readonly List<string> LumpNames = new List<string>();
			internal readonly bool IsIWAD;
			internal readonly Configuration Settings;
			internal readonly string SingleMapName;

			internal MapFile(string path, string settingsfile = null, bool findSingleMap = false)
			{
				using(var wad = new WAD(path, true))
				{
					IsIWAD = wad.IsIWAD;
					foreach(Lump lump in wad.Lumps) LumpNames.Add(lump.Name);
					if(findSingleMap)
					{
						var maps = BatchNodebuildEngine.DiscoverMapRanges(wad, requireSafeNames: false);
						if(maps.Count == 1) SingleMapName = maps[0].Name;
					}
				}
				string dbsfile = settingsfile ?? Path.ChangeExtension(path, ".dbs");
				if(File.Exists(dbsfile))
					try { Settings = new Configuration(dbsfile, true); }
					catch(Exception) { Settings = new Configuration(true); }
				else Settings = new Configuration(true);
			}
		}

		public OpenMapOptionsForm(string filepathname) : this(filepathname, null) { }

		public OpenMapOptionsForm(string filepathname, MapOptions options)
		{
			InitializeComponent();
			this.initialformheight = Height;
			General.ApplyMonoListViewFix(mapslist);
			mapslist.MouseClick += mapslist_MouseClick;
			this.Text = "Open Map from " + Path.GetFileName(filepathname);
			this.filepathname = filepathname;
			this.options = options;
			this.initialoptions = options;
			datalocations.StartPath = filepathname;
			datalocations.IsMapControl = true;
			datalocations.OnContentChanged += UpdateDetectedResource;
		}

		private GameConfiguration GetGameConfiguration()
		{
			if (config.Items.Count == 0 || config.SelectedIndex < 0) return null;

			return new GameConfiguration((config.SelectedItem as ConfigurationInfo).Configuration);
		}

		internal bool TryChooseMap(IWin32Window owner)
		{
			return TryAcceptSingleMap() || (!IsDisposed && DialogResult != DialogResult.Cancel
				&& ShowDialog(owner) == DialogResult.OK);
		}

		private bool TryAcceptSingleMap()
		{
			if(!General.Settings.OpenMapsDirectly || initialoptions != null) return false;

			_ = mapslist.Handle;
			PrepareSettings();
			if(IsDisposed || DialogResult == DialogResult.Cancel || mapslist.Items.Count != 1) return false;

			bool singlemap = packagemaps != null ? packagemaps.Count == 1
				: string.Equals(mapslist.Items[0].Text, mapsource.SingleMapName, StringComparison.OrdinalIgnoreCase);
			return singlemap && TrySetOptions(false);
		}

		private void LoadSettings()
		{
			string gameconfig;
			int index;

			if(!File.Exists(filepathname))
			{
				MessageBox.Show(this, "Could not open the map file: The file does not exist.", Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Error);
				this.DialogResult = DialogResult.Cancel;
				this.Close();
				return;
			}
			
			try
			{
				if(MapPackageSession.IsPackage(filepathname))
				{
					packagemaps = BatchNodebuildPackage.ReadMaps(filepathname, (entry, path) =>
						packagesources.Add(entry, new MapFile(path, MapPackageSession.GetSettingsPath(filepathname, entry))));
					if(packagemaps.Count == 0)
						throw new InvalidDataException("No editable maps were found. Maps must be stored in WAD files inside the PK3.");
					packagemaps.Sort((a, b) => {
						int order = StringComparer.OrdinalIgnoreCase.Compare(a.MapName, b.MapName);
						return order != 0 ? order : StringComparer.Ordinal.Compare(a.ArchiveEntry, b.ArchiveEntry);
					});
					BatchNodebuildMap preferred = options == null ? null : packagemaps.Find(m =>
						string.Equals(m.MapName, options.CurrentName, StringComparison.OrdinalIgnoreCase)
						&& (string.IsNullOrEmpty(options.PackageEntry) || m.ArchiveEntry == options.PackageEntry));
					if(preferred == null) preferred = packagemaps[0];
					selectedpackageentry = preferred.ArchiveEntry;
					mapsource = packagesources[selectedpackageentry];
					mapslist.View = View.Details;
					mapslist.Sorting = SortOrder.None;
					mapslist.HeaderStyle = ColumnHeaderStyle.Nonclickable;
					mapslist.ShowItemToolTips = true;
					mapslist.Columns[0].Width = 85 * DeviceDpi / 96;
					mapslist.Columns.Add("WAD inside PK3", mapslist.ClientSize.Width - mapslist.Columns[0].Width - 22 * DeviceDpi / 96);
				}
				else mapsource = new MapFile(filepathname,
					findSingleMap: General.Settings.OpenMapsDirectly && initialoptions == null);
				mapsettings = mapsource.Settings;
			}
			catch(Exception ex)
			{
				MessageBox.Show(this, "Could not open the map file for reading. " + ex.Message, Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Error);
				this.DialogResult = DialogResult.Cancel;
				this.Close();
				return;
			}

			if(options != null) 
			{
				strictpatches.Checked = options.StrictPatches;
				gameconfig = options.ConfigFile;
			} 
			else 
			{
				strictpatches.Checked = mapsettings.ReadSetting("strictpatches", false);
				gameconfig = mapsettings.ReadSetting("gameconfig", "");
			}

			foreach(KeyValuePair<string, ScriptConfiguration> group in General.CompiledScriptConfigs) 
			{
				scriptcompiler.Items.Add(group.Value);
			}

			foreach(ConfigurationInfo info in General.Configs)
			{
				index = config.Items.Add(info);

				if(info.Filename == gameconfig) config.SelectedIndex = index;
			}

			if(config.SelectedIndex == -1) 
			{
				foreach(ConfigurationInfo info in General.Configs)
				{
					if(info.Enabled && info.GetPresetResources().Count > 0 && MatchConfiguration(info.Configuration))
					{
						index = config.Items.IndexOf(info);

						config.SelectedIndex = (index != -1 ? index : config.Items.Add(info)); 
						break;
					}
				}
			}

			if(config.SelectedIndex == -1)
			{
				foreach(ConfigurationInfo info in General.Configs)
				{
					if(!info.Enabled && info.GetPresetResources().Count > 0 && MatchConfiguration(info.Configuration))
					{
						index = config.Items.IndexOf(info);

						config.SelectedIndex = (index != -1 ? index : config.Items.Add(info));
						break;
					}
				}
			}

			if(config.SelectedIndex == -1)
			{
				foreach(ConfigurationInfo info in General.Configs)
				{
					if(info.Enabled && info.GetPresetResources().Count == 0 && MatchConfiguration(info.Configuration))
					{
						index = config.Items.IndexOf(info);

						config.SelectedIndex = (index != -1 ? index : config.Items.Add(info));
						break;
					}
				}
			}

			if(config.SelectedIndex == -1)
			{
				foreach(ConfigurationInfo info in General.Configs)
				{
					if(!info.Enabled && info.GetPresetResources().Count == 0 && MatchConfiguration(info.Configuration))
					{
						index = config.Items.IndexOf(info);

						config.SelectedIndex = (index != -1 ? index : config.Items.Add(info));
						break;
					}
				}
			}

            if (config.SelectedIndex == -1 || mapslist.Items.Count == 0)
			{
				General.ShowWarningMessage("Unable to find maps using any game configuration.\nDoes this file contain any editable maps?", MessageBoxButtons.OK);
				cancel_Click(this, EventArgs.Empty);
			}
			else datalocations.GameConfiguration = GetGameConfiguration();
		}
		
		private bool MatchConfiguration(Configuration cfg)
		{
			if(packagemaps == null) return MatchConfiguration(cfg, mapsource.LumpNames);
			foreach(MapFile source in packagesources.Values)
				if(MatchConfiguration(cfg, source.LumpNames)) return true;
			return false;
		}

		private static bool MatchConfiguration(Configuration cfg, List<string> lumpnames)
		{
			string mapnameformat = cfg.ReadSetting("mapnameformat", "");
			int lumpsrequired = 0;

			IDictionary maplumpnames = cfg.ReadSetting("maplumpnames", new Hashtable());

			foreach(DictionaryEntry ml in maplumpnames) 
			{
				if(ml.Key.ToString() != MapManager.CONFIG_MAP_HEADER) 
				{
					if(cfg.ReadSetting("maplumpnames." + ml.Key + ".required", false))
						lumpsrequired++;
				}
			}

			for(int scanindex = 0; scanindex < (lumpnames.Count - 1); scanindex++)
			{
				if(MapNameFormatMismatch(mapnameformat, lumpnames[scanindex])) return false;

				if(!maplumpnames.Contains(lumpnames[scanindex]))
				{
					int lumpsfound = 0;
					int checkoffset = 1;

					while(((scanindex + checkoffset) < lumpnames.Count) &&
						  maplumpnames.Contains(lumpnames[scanindex + checkoffset]))
					{
						string lumpname = lumpnames[scanindex + checkoffset];
						if(cfg.ReadSetting("maplumpnames." + lumpname + ".forbidden", false)) 
						{
							lumpsfound = -1;
							break;
						}

						if(cfg.ReadSetting("maplumpnames." + lumpname + ".required", false))
							lumpsfound++;

						checkoffset++;
					}

					if(lumpsfound >= lumpsrequired) return true;
				}
			}

			return false;
		}

		private static bool MapNameFormatMismatch(string mapnameformat, string lumpname)
        {
			return (
				mapnameformat == MapManager.CONFIG_MAP_NAME_FORMAT_NO_EPISODE && episodemapregex.IsMatch(lumpname)
			) || (
				mapnameformat == MapManager.CONFIG_MAP_NAME_FORMAT_EPISODE && noepisodemapregex.IsMatch(lumpname)
			);
		}

		private void config_SelectedIndexChanged(object sender, EventArgs e)
		{
			datalocations.GameConfiguration = GetGameConfiguration();

			if(config.SelectedIndex < 0) return;

			string selectedname = (mapslist.SelectedItems.Count > 0 ? mapslist.SelectedItems[0].Text : options != null ? options.CurrentName : "");
			string selectedentry = selectedpackageentry;
			ConfigurationInfo ci = (config.SelectedItem as ConfigurationInfo);
			Configuration cfg = ci.Configuration;

			var items = new List<ListViewItem>();
			if(packagemaps == null)
			{
				foreach(string mapname in FindMapNames(cfg, mapsource.LumpNames)) items.Add(new ListViewItem(mapname));
			}
			else
			{
				var compatible = new Dictionary<string, List<string>>(StringComparer.Ordinal);
				foreach(BatchNodebuildMap map in packagemaps)
				{
					List<string> names;
					if(!compatible.TryGetValue(map.ArchiveEntry, out names))
					{
						names = FindMapNames(cfg, packagesources[map.ArchiveEntry].LumpNames);
						compatible.Add(map.ArchiveEntry, names);
					}
					if(names.Contains(map.MapName))
					{
						var item = new ListViewItem(new[] { map.MapName, map.ArchiveEntry });
						item.Tag = map;
						item.ToolTipText = map.MapName + " — " + map.ArchiveEntry;
						items.Add(item);
					}
				}
			}

			longtexturenames.Enabled = cfg.ReadSetting("longtexturenames", false);
			mapslist.BeginUpdate();
			mapslist.Items.Clear();
			mapslist.Items.AddRange(items.ToArray());
			mapslist.Sort();
			foreach(ListViewItem item in mapslist.Items)
			{
				var map = item.Tag as BatchNodebuildMap;
				if(item.Text == selectedname && (map == null || map.ArchiveEntry == selectedentry))
				{
					item.Selected = true;
					break;
				}
			}
			if(mapslist.SelectedItems.Count == 0 && mapslist.Items.Count > 0)
				mapslist.Items[0].Selected = true;
			if(mapslist.SelectedItems.Count > 0) mapslist.SelectedItems[0].EnsureVisible();
			mapslist.EndUpdate();
			apply.Enabled = mapslist.Items.Count > 0;

			if(mapslist.Items.Count == 0)
			{
				scriptcompiler.Enabled = false;
				scriptcompiler.SelectedIndex = -1;
				scriptcompilerlabel.Enabled = false;
			}
			datalocations.FixedResourceLocationList(ci.GetPresetResources(datalocations.GetResources()));
			UpdateDetectedResource();
			longtexturenames.Checked = (longtexturenames.Enabled && options != null && options.UseLongTextureNames);
		}

		private void UpdateDetectedResource()
		{
			var info = config.SelectedItem as ConfigurationInfo;
			if(info == null) return;

			DataLocationList mapResources = datalocations.GetResources();
			datalocations.UpdateFixedResourceLocationList(info.GetPresetResources(mapResources));
			datalocations.SetDetectedSRB2Resource(info.GetDetectedSRB2Resource(mapResources));
		}

		private static List<string> FindMapNames(Configuration cfg, List<string> lumpnames)
		{
			var mapnames = new List<string>();
			IDictionary maplumpnames = cfg.ReadSetting("maplumpnames", new Hashtable());

			int lumpsrequired = 0;
			foreach(DictionaryEntry ml in maplumpnames) 
			{
				if(ml.Key.ToString() != MapManager.CONFIG_MAP_HEADER) 
				{
					if(cfg.ReadSetting("maplumpnames." + ml.Key + ".required", false))
						lumpsrequired++;
				}
			}

			for(int scanindex = 0; scanindex < (lumpnames.Count - 1); scanindex++)
			{
				if(!maplumpnames.Contains(lumpnames[scanindex]))
				{
					int lumpsfound = 0;
					int checkoffset = 1;

					while(((scanindex + checkoffset) < lumpnames.Count) &&
						  maplumpnames.Contains(lumpnames[scanindex + checkoffset]))
					{
						string lumpname = lumpnames[scanindex + checkoffset];
						if(cfg.ReadSetting("maplumpnames." + lumpname + ".forbidden", false)) 
						{
							lumpsfound = -1;
							break;
						}

						if(cfg.ReadSetting("maplumpnames." + lumpname + ".required", false))
							lumpsfound++;

						checkoffset++;
					}

                    string mapname = lumpnames[scanindex];
					if ((lumpsfound >= lumpsrequired) && !mapnames.Contains(mapname))
						mapnames.Add(mapname);
				}
			}

			return mapnames;
		}
		
		private void apply_Click(object sender, EventArgs e)
		{
			if(!TrySetOptions(true)) return;
			this.DialogResult = DialogResult.OK;
			this.Close();
		}

		private bool TrySetOptions(bool interactive)
		{
			if(config.SelectedIndex == -1)
				return RejectMapOptions("Please select a game configuration to use for editing your map.", config, interactive);

			if(scriptcompiler.Enabled && scriptcompiler.SelectedIndex == -1)
				return RejectMapOptions("Please select a script type to use for editing your map.", scriptcompiler, interactive);
			
			ConfigurationInfo configinfo = (config.SelectedItem as ConfigurationInfo);
			DataLocationList locations = datalocations.GetResources();

			if(!datalocations.ResourcesAreValid())
				return RejectMapOptions("Cannot open map: at least one resource doesn't exist!", datalocations, interactive);
			
			if(mapslist.SelectedItems.Count == 0)
				return RejectMapOptions("Please select a map to load for editing.", mapslist, interactive);

			string mapname = mapslist.SelectedItems[0].Text;
			if(!configinfo.ValidateMapName(mapname.ToUpperInvariant()))
				return RejectMapOptions("Selected map name conflicts with a lump name defined for current map format.\nPlease rename the map and try again.", mapslist, interactive);
			
			if(!mapsource.IsIWAD && locations.Count == 0 && configinfo.GetPresetResources().Count == 0
				&& !configinfo.GetDetectedSRB2Resource().HasValue)
			{
				if(!interactive || MessageBox.Show(this, "You are about to load a map without selecting any resources. Textures, flats and " +
										 "sprites may not be shown correctly or may not show up at all. Do you want to continue?", Application.ProductName,
										 MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.No)
					return false;
			}
			
			options.ClearResources();
			options.ConfigFile = configinfo.Filename;
			options.CurrentName = mapname;
			options.StrictPatches = strictpatches.Checked;
			options.CopyResources(locations);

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

			return true;
		}

		private bool RejectMapOptions(string message, Control control, bool interactive)
		{
			if(interactive)
			{
				MessageBox.Show(this, message, Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
				control.Focus();
			}
			return false;
		}
		
		private void cancel_Click(object sender, EventArgs e)
		{
			this.DialogResult = DialogResult.Cancel;
			this.Close();
		}

		protected override void OnLoad(EventArgs e)
		{
			base.OnLoad(e);
			PrepareSettings();
		}

		private void PrepareSettings()
		{
			if(settingsloaded) return;
			settingsloaded = true;

			Cursor previouscursor = Cursor.Current;
			Cursor.Current = Cursors.WaitCursor;
			try
			{
				LoadSettings();
				if(IsDisposed || DialogResult == DialogResult.Cancel || options == null) return;

				if(initialoptions != null && packagemaps != null)
					foreach(DataLocation location in initialoptions.Resources)
						if(!options.Resources.Contains(location)) options.Resources.Add(location);
				datalocations.EditResourceLocationList(options.Resources);
			}
			finally { Cursor.Current = previouscursor; }
		}

		private void mapslist_MouseClick(object sender, MouseEventArgs e)
		{
			if(packagemaps == null || !General.Settings.OpenMapsDirectly || e.Button != MouseButtons.Left) return;

			ListViewItem item = mapslist.GetItemAt(e.X, e.Y);
			if(item != null && item.Selected) apply.PerformClick();
		}

		private void mapslist_DoubleClick(object sender, EventArgs e)
		{
			if(mapslist.SelectedItems.Count > 0) apply.PerformClick();
		}

		private void mapslist_ItemSelectionChanged(object sender, ListViewItemSelectionChangedEventArgs e)
		{
			datalocations.GameConfiguration = GetGameConfiguration();

			if (!e.IsSelected) return;
			
			DataLocationList locations;
			DataLocationList listedlocations;
			string scriptconfig = string.Empty;
			
			if(!string.IsNullOrEmpty(selectedmapname))
			{
				locations = new DataLocationList(mapsettings, "maps." + selectedmapname + ".resources");
				listedlocations = datalocations.GetResources();
				
				foreach(DataLocation dl in locations)
					listedlocations.Remove(dl);

				datalocations.EditResourceLocationList(listedlocations);

				selectedmapname = null;
			}
			
			if(mapslist.SelectedItems.Count > 0)
			{
				selectedmapname = mapslist.SelectedItems[0].Text;
				var packagedmap = mapslist.SelectedItems[0].Tag as BatchNodebuildMap;
				if(packagedmap != null)
				{
					selectedpackageentry = packagedmap.ArchiveEntry;
					mapsource = packagesources[selectedpackageentry];
					mapsettings = mapsource.Settings;
				}
				options = new MapOptions(mapsettings, selectedmapname, longtexturenames.Enabled);
				options.PackageEntry = packagedmap == null ? null : packagedmap.ArchiveEntry;
				
				locations = new DataLocationList(mapsettings, "maps." + selectedmapname + ".resources");
				listedlocations = datalocations.GetResources();

				foreach(DataLocation dl in locations)
					if(!listedlocations.Contains(dl)) listedlocations.Add(dl);
				if(packagedmap != null)
				{
					bool present = false;
					foreach(DataLocation dl in listedlocations)
						if(string.Equals(dl.location, filepathname, StringComparison.OrdinalIgnoreCase)) present = true;
					if(!present) listedlocations.Add(new DataLocation(DataLocation.RESOURCE_PK3, filepathname, false, false, false, null));
					options.CopyResources(listedlocations);
				}

				datalocations.EditResourceLocationList(listedlocations);

				ConfigurationInfo info = config.SelectedItem as ConfigurationInfo;
				if(info != null)
				{
					if(!string.IsNullOrEmpty(options.ScriptCompiler) && General.CompiledScriptConfigs.ContainsKey(options.ScriptCompiler))
					{
						scriptconfig = options.ScriptCompiler;
					}
					else if(!string.IsNullOrEmpty(info.DefaultScriptCompiler) && General.CompiledScriptConfigs.ContainsKey(info.DefaultScriptCompiler))
					{
						scriptconfig = info.DefaultScriptCompiler;
					}
				}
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
		}

		private void OpenMapOptionsForm_HelpRequested(object sender, HelpEventArgs hlpevent)
		{
			General.ShowHelp("w_openmapoptions.html");
			hlpevent.Handled = true;
		}

        private void datalocations_OnWarningsChanged(int size)
        {
			Height = initialformheight + size;
			Refresh();
		}
    }
}
