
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
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.GZBuilder.Data;
using CodeImp.DoomBuilder.Windows;

#endregion

namespace CodeImp.DoomBuilder.Controls
{
	internal partial class ResourceListEditor : UserControl
	{
		#region ================== Internal warning struct
		class Warning
        {
			public Panel Wrapper;
			public PictureBox Picture;
			public Label Text;

			public Warning(Panel wrapper, PictureBox picture, Label text)
            {
				Wrapper = wrapper;
				Picture = picture;
				Text = text;
            }
        }
		#endregion

		#region ================== Delegates / Events

		public delegate void ContentChanged();
		public delegate void WarningsChanged(int size);
		public event ContentChanged OnContentChanged;
		public event WarningsChanged OnWarningsChanged;
		public string StartPath;
		public bool IsMapControl = false;

		#endregion

		#region ================== Variables

		private Point dialogoffset = new Point(40, 20);
		private readonly DataLocationList copiedresources;
		private readonly int copyactionkey;
		private readonly int cutactionkey;
		private readonly int pasteactionkey;
		private readonly int pastespecialactionkey;
		private readonly int deleteactionkey;
		private readonly Dictionary<string, CancellationTokenSource> loadingrequiredarchives;
		private readonly List<Warning> warnings;
		private GameConfiguration gameconfiguration;

		#endregion

		#region ================== Properties

		public Point DialogOffset { get { return dialogoffset; } set { dialogoffset = value; } }
		internal EngineInfo TestPreset { get; set; }
		public GameConfiguration GameConfiguration
		{
			get { return gameconfiguration; }
			set
			{
				bool previouslySupported = gameconfiguration?.SupportsSRB2ResourceFinder == true;
				gameconfiguration = value;
				bool supportsFinder = gameconfiguration?.SupportsSRB2ResourceFinder == true;
				if(previouslySupported == supportsFinder) return;
				findsrb2.Visible = supportsFinder;
				HandleResize(this, EventArgs.Empty);
			}
		}

		#endregion

		#region ================== Constructor / Disposer

		public ResourceListEditor()
		{
			InitializeComponent();
			ResizeColumnHeader();

			loadingrequiredarchives = new Dictionary<string, CancellationTokenSource>();
			warnings = new List<Warning>();

			if (General.Actions != null)
			{
				copyactionkey = General.Actions.GetActionByName("builder_copyselection").ShortcutKey;
				cutactionkey = General.Actions.GetActionByName("builder_cutselection").ShortcutKey;
				pasteactionkey = General.Actions.GetActionByName("builder_pasteselection").ShortcutKey;
				pastespecialactionkey = General.Actions.GetActionByName("builder_pasteselectionspecial").ShortcutKey;
				deleteactionkey = General.Actions.GetActionByName("builder_deleteitem").ShortcutKey;

				copyresources.ShortcutKeyDisplayString = Actions.Action.GetShortcutKeyDesc(copyactionkey);
				cutresources.ShortcutKeyDisplayString = Actions.Action.GetShortcutKeyDesc(cutactionkey);
				pasteresources.ShortcutKeyDisplayString = Actions.Action.GetShortcutKeyDesc(pasteactionkey);
				replaceresources.ShortcutKeyDisplayString = Actions.Action.GetShortcutKeyDesc(pastespecialactionkey);
				removeresources.ShortcutKeyDisplayString = Actions.Action.GetShortcutKeyDesc(deleteactionkey);
			}

			resourceitems.Items.Clear();
			copiedresources = new DataLocationList();

			Resize += HandleResize;
			HandleResize(null, null);
		}

		#endregion

		#region ================== Methods

		private int GetIconIndex(int locationtype, bool locked)
		{
			int lockedaddition;
			
			if(locked) lockedaddition = (images.Images.Count / 2);
				else lockedaddition = 0;
			
			switch(locationtype)
			{
				case DataLocation.RESOURCE_DIRECTORY: return 0 + lockedaddition;
				case DataLocation.RESOURCE_WAD: return 1 + lockedaddition;
				case DataLocation.RESOURCE_PK3: return 2 + lockedaddition;
				default: return -1;
			}
		}

		private async void StartRequiredArchivesCheck(string location)
		{
			GameConfiguration configuration = GameConfiguration;
			if (configuration == null) return;

			DataLocation loc = new DataLocation();
			bool found = false;

			foreach (ListViewItem item in resourceitems.Items)
            {
				DataLocation dl = (DataLocation)item.Tag;
				if (dl.location == location)
                {
					loc = dl;
					found = true;
					break;
                }
            }

			if (!found) return;

			var cancellation = new CancellationTokenSource();

			General.WriteLogLine(string.Format("Resource check started for: {0}", loc.location));

			loadingrequiredarchives.Add(location, cancellation);
			RefreshLoading();

			try
			{
				loc.requiredarchives = await Task.Run(() => ResourceOptionsForm.CheckRequiredArchives(configuration, loc, cancellation.Token));
			}
			catch (Exception e)
			{
				loc.requiredarchives = new List<string>();
				General.WriteLogLine(e.ToString());
			}

			cancellation.Dispose();

			if(!loadingrequiredarchives.TryGetValue(location, out var current) || current != cancellation) return;
			loadingrequiredarchives.Remove(location);
			if(IsDisposed) return;

			if(loc.type == DataLocation.RESOURCE_DIRECTORY) loc.option1 = loc.option2 = false;
			foreach(var archive in configuration.RequiredArchives)
			{
				if(loc.requiredarchives.Contains(archive.ID) && archive.ExcludeFromTesting)
					loc.notfortesting = true;
			}
			foreach(ListViewItem item in resourceitems.Items)
			{
				if(((DataLocation)item.Tag).location != location) continue;
				item.Tag = loc;
				OnContentChanged?.Invoke();
				break;
			}

			General.WriteLogLine("Resource check completed for: " + location + " (RequiredArchives = " + string.Join(",", loc.requiredarchives) + ")");
			RefreshLoading();
			if (loadingrequiredarchives.Count == 0)
				UpdateWarnings();
		}

		private void ShowWarning(string text, bool loading)
        {
			Panel p = new Panel();
			Controls.Add(p);

			int lastTop = 0;
			foreach (Warning w in warnings)
				lastTop = Math.Max(lastTop, w.Wrapper.Bottom + 8);

			p.Top = lastTop;
			p.Left = 0;
			p.Width = Width;
			p.Height = 48;
			p.BackColor = SystemColors.Info;
			p.BorderStyle = BorderStyle.FixedSingle;
			p.ForeColor = SystemColors.InfoText;

			PictureBox pb = new PictureBox();
			pb.Width = 16;
			pb.Height = 16;
			pb.Left = 8;
			pb.Top = 8;
			pb.Image = loading ? Properties.Resources.Loader: Properties.Resources.Warning;
			p.Controls.Add(pb);

			Label l = new Label();
			l.Left = 8 + 16 + 8;
			l.Top = 10;
			l.MinimumSize = new Size(Width - 32 - 8, 0);
			l.MaximumSize = new Size(Width - 32 - 8, 640);
			l.Width = l.MinimumSize.Width;
			l.Height = 48;
			l.Text = text;
			l.AutoSize = true;
			p.Controls.Add(l);

			p.Height = 22 + l.Height;

			Controls.SetChildIndex(p, 0);

			warnings.Add(new Warning(p, pb, l));

			lastTop = p.Bottom + 8;

			resourceitems.Height = Height - lastTop - 32;
			resourceitems.Top = lastTop;
        }

		private int GetWarningsHeight()
        {
			int lastTop = 0;
			foreach (Warning w in warnings)
				lastTop = Math.Max(lastTop, w.Wrapper.Bottom + 8);

			return lastTop;
		}

		private void UpdateWarnings()
        {
			int lastH = GetWarningsHeight();

			foreach (Warning w in warnings)
				w.Wrapper.Dispose();

			warnings.Clear();

			HandleResize(this, null);

			List<string> requiredarchives = new List<string>();
			foreach (ListViewItem item in resourceitems.Items)
			{
				DataLocation loc = (DataLocation)item.Tag;
				if (loc.requiredarchives != null)
					requiredarchives.AddRange(loc.requiredarchives);
			}

			General.WriteLogLine(string.Format("Archive check: RequiredArchives = {0}", string.Join(",", requiredarchives)));

			if (GameConfiguration != null)
            {
				foreach (RequiredArchive arc in GameConfiguration.RequiredArchives)
                {
					if (!requiredarchives.Contains(arc.ID))
						ShowWarning(string.Format("Warning: a resource archive is required for this game configuration, but not present:\n  \"{0}\"\nWithout it, UDB will have severely limited capabilities.", arc.FileName), false);
                }
            }

			if (IsMapControl)
            {
				if (resourceitems.Items.Count == 0)
					ShowWarning("Warning: you are about to edit a map without any resources.\nTextures, flats and sprites may not be shown correctly or may not show up at all.", false);
            }

			if (GameConfiguration != null)
			{
				for (int i = 0; i < requiredarchives.Count; i++)
				{
					if (requiredarchives.IndexOf(requiredarchives[i]) != i)
					{
						foreach (RequiredArchive arc in GameConfiguration.RequiredArchives)
						{
							if (arc.ID == requiredarchives[i])
								ShowWarning(string.Format("Warning: required archive was added more than once:\n  \"{0}\"\nThis will most likely not work.", arc.FileName), false);
						}
					}
				}
			}

			int h = GetWarningsHeight();
			if (lastH != h && OnWarningsChanged != null)
			{
				OnWarningsChanged(h);
				HandleResize(this, null);
			}
        }

		private void RefreshLoading()
        {
			resourceitems.BeginUpdate();

			bool anyLoading = false;

			foreach (ListViewItem item in resourceitems.Items)
            {
				DataLocation dl = (DataLocation)item.Tag;
				if (IsLoading(dl.location))
				{
					item.ImageIndex = GetLoaderIndex();
					anyLoading |= true;
				}
				else item.ImageIndex = GetIconIndex(dl.type, item.ForeColor != SystemColors.WindowText);
            }

			resourceitems.EndUpdate();

			if (anyLoading)
            {
				foreach (Warning w in warnings)
					w.Picture.Image = Properties.Resources.Loader;
            }
			else
            {
				foreach (Warning w in warnings)
					w.Picture.Image = Properties.Resources.Warning;
			}
		}

		private void CancelLoading(string location)
        {
			General.WriteLogLine(string.Format("Resource check cancelled for: {0}", location));
			if (loadingrequiredarchives.ContainsKey(location))
			{
				loadingrequiredarchives[location].Cancel();
				loadingrequiredarchives.Remove(location);
			}
        }

		private bool IsLoading(string location)
        {
			return loadingrequiredarchives.ContainsKey(location);
        }

		private int GetLoaderIndex()
        {
			return 6;
        }
		
		public void FixedResourceLocationList(DataLocationList list)
		{
			resourceitems.BeginUpdate();

			HashSet<DataLocation> currentitems = new HashSet<DataLocation>();
			
			for(int i = resourceitems.Items.Count - 1; i >= 0; i--)
			{
				if (resourceitems.Items[i].ForeColor != SystemColors.WindowText)
				{
					CancelLoading(((DataLocation)resourceitems.Items[i].Tag).location);
					resourceitems.Items.RemoveAt(i);
				}
				else
					currentitems.Add((DataLocation)resourceitems.Items[i].Tag);
			}
			
			for(int i = list.Count - 1; i >= 0; i--)
			{
				if(currentitems.Contains(list[i])) continue;
				currentitems.Add(list[i]);
				
				resourceitems.Items.Insert(0, new ListViewItem(list[i].location));
				resourceitems.Items[0].Tag = list[i];
				resourceitems.Items[0].ImageIndex = IsLoading(list[i].location) ? GetLoaderIndex() : GetIconIndex(list[i].type, true);

				resourceitems.Items[0].ForeColor = SystemColors.GrayText;

				resourceitems.Items[0].BackColor = (list[i].IsValid() ? resourceitems.BackColor : Color.MistyRose);

				if (list[i].requiredarchives == null)
					StartRequiredArchivesCheck(list[i].location);
			}

			resourceitems.EndUpdate();

			if (loadingrequiredarchives.Count == 0)
				UpdateWarnings();
		}

		internal void UpdateFixedResourceLocationList(DataLocationList list)
		{
			DataLocationList editable = GetResources();
			list = new DataLocationList(list.FindAll(resource => !editable.Contains(resource)));

			int index = 0;
			foreach(ListViewItem item in resourceitems.Items)
			{
				if(item.ForeColor == SystemColors.WindowText) continue;
				if(index >= list.Count || !list[index].Equals((DataLocation)item.Tag))
				{
					FixedResourceLocationList(list);
					return;
				}
				index++;
			}

			if(index != list.Count) FixedResourceLocationList(list);
		}

		public void EditResourceLocationList(DataLocationList list)
		{
			resourceitems.BeginUpdate();

			if(resourceitems.Items.Count > 0)
				resourceitems.TopItem = resourceitems.Items[0];
			
			for(int i = resourceitems.Items.Count - 1; i >= 0; i--)
			{
				if (resourceitems.Items[i].ForeColor == SystemColors.WindowText)
				{
					CancelLoading(((DataLocation)resourceitems.Items[i].Tag).location);
					resourceitems.Items.RemoveAt(i);
				}
			}

			foreach(DataLocation dl in list)
			{
				AddItem(dl);
			}

			if (loadingrequiredarchives.Count == 0)
				UpdateWarnings();

			resourceitems.EndUpdate();
			ResizeColumnHeader();
			
			if(OnContentChanged != null) OnContentChanged();
		}


		private bool AddItem(DataLocation rl, bool beforeEditableResources = false)
		{
			int index = resourceitems.Items.Count;
			foreach(ListViewItem item in resourceitems.Items)
			{
				if(((DataLocation)item.Tag).location == rl.location) return false;
				if(beforeEditableResources && item.ForeColor == SystemColors.WindowText)
					index = Math.Min(index, item.Index);
			}

			resourceitems.BeginUpdate();

			var entry = new ListViewItem(rl.location, IsLoading(rl.location) ? GetLoaderIndex() : GetIconIndex(rl.type, false))
			{
				Tag = rl,
				ForeColor = SystemColors.WindowText,
				BackColor = rl.IsValid() ? resourceitems.BackColor : Color.MistyRose
			};
			resourceitems.Items.Insert(index, entry);
			resourceitems.EndUpdate();

			if(beforeEditableResources)
			{
				resourceitems.SelectedItems.Clear();
				entry.Selected = true;
				entry.EnsureVisible();
			}

			if (rl.requiredarchives == null)
				StartRequiredArchivesCheck(rl.location);

			return true;
		}
		
		private void ResizeColumnHeader()
		{
			column.Width = resourceitems.ClientSize.Width - SystemInformation.VerticalScrollBarWidth;
		}

		private void resources_SizeChanged(object sender, EventArgs e)
		{
			ResizeColumnHeader();
		}

		private void addresource_Click(object sender, EventArgs e)
		{
			ResourceOptionsForm resoptions = new ResourceOptionsForm(new DataLocation(), "Add Resource", StartPath);
			resoptions.GameConfiguration = GameConfiguration;
			resoptions.TestPreset = TestPreset;
			resoptions.StartPosition = FormStartPosition.Manual;
			Rectangle startposition = new Rectangle(dialogoffset.X, dialogoffset.Y, 1, 1);
			startposition = this.RectangleToScreen(startposition);
			Screen screen = Screen.FromPoint(startposition.Location);
			if(startposition.X + resoptions.Size.Width > screen.WorkingArea.Right)
				startposition.X = screen.WorkingArea.Right - resoptions.Size.Width;
			if(startposition.Y + resoptions.Size.Height > screen.WorkingArea.Bottom)
				startposition.Y = screen.WorkingArea.Bottom - resoptions.Size.Height;
			resoptions.Location = startposition.Location;
			if(resoptions.ShowDialog(this) == DialogResult.OK)
			{
				if(!AddItem(resoptions.ResourceLocation))
				{
					General.Interface.DisplayStatus(StatusType.Warning, "Resource already added!");
					return;
				}

				if (loadingrequiredarchives.Count == 0)
					UpdateWarnings();
			}

			if(OnContentChanged != null) OnContentChanged();
		}

		private void findsrb2_Click(object sender, EventArgs e)
		{
			foreach(ListViewItem item in resourceitems.Items)
			{
				if(!SRB2ResourceLocator.IsBaseResource((DataLocation)item.Tag)) continue;
				if(item.ForeColor == SystemColors.WindowText)
				{
					resourceitems.SelectedItems.Clear();
					item.Selected = true;
				}
				item.EnsureVisible();
				return;
			}

			string path = ResourceOptionsForm.FindSRB2Archive(FindForm(), TestPreset, StartPath);
			if(path == null) return;

			var resource = new DataLocation(DataLocation.RESOURCE_PK3, path, false, false, true, null);
			if(!AddItem(resource, beforeEditableResources: true)) return;
			if(loadingrequiredarchives.Count == 0) UpdateWarnings();
			OnContentChanged?.Invoke();
		}

		private void editresource_Click(object sender, EventArgs e)
		{
			if(resourceitems.SelectedItems.Count == 1)
			{
				ListViewItem selecteditem = resourceitems.SelectedItems[0];

				ResourceOptionsForm resoptions = new ResourceOptionsForm((DataLocation)selecteditem.Tag, "Resource Options", StartPath);
				resoptions.GameConfiguration = GameConfiguration;
				resoptions.TestPreset = TestPreset;
				resoptions.StartPosition = FormStartPosition.Manual;
				Rectangle startposition = new Rectangle(dialogoffset.X, dialogoffset.Y, 1, 1);
				startposition = this.RectangleToScreen(startposition);
				Screen screen = Screen.FromPoint(startposition.Location);
				if(startposition.X + resoptions.Size.Width > screen.WorkingArea.Right)
					startposition.X = screen.WorkingArea.Right - resoptions.Size.Width;
				if(startposition.Y + resoptions.Size.Height > screen.WorkingArea.Bottom)
					startposition.Y = screen.WorkingArea.Bottom - resoptions.Size.Height;
				resoptions.Location = startposition.Location;
				if(resoptions.ShowDialog(this) == DialogResult.OK)
				{
					resourceitems.BeginUpdate();

					DataLocation rl = resoptions.ResourceLocation;
					selecteditem.Text = rl.location;
					selecteditem.Tag = rl;
					selecteditem.ImageIndex = IsLoading(rl.location) ? GetLoaderIndex() : GetIconIndex(rl.type, false);
					
					resourceitems.EndUpdate();

					if (rl.requiredarchives == null)
						StartRequiredArchivesCheck(rl.location);
					else if (loadingrequiredarchives.Count == 0)
						UpdateWarnings();

					if (OnContentChanged != null) OnContentChanged();
				}
			}
		}

		private void deleteresources_Click(object sender, EventArgs e)
		{
			DeleteSelectedResources();
		}
		
		private void resourceitems_ItemSelectionChanged(object sender, ListViewItemSelectionChangedEventArgs e)
		{
			if(resourceitems.SelectedItems.Count > 0)
			{
				for(int i = resourceitems.SelectedItems.Count - 1; i >= 0; i--)
				{
					if(resourceitems.SelectedItems[i].ForeColor != SystemColors.WindowText)
						resourceitems.SelectedItems[i].Selected = false;
				}
			}

			if(resourceitems.SelectedItems.Count > 0)
			{
				editresource.Enabled = (resourceitems.SelectedItems.Count == 1);
				deleteresources.Enabled = true;
			}
			else
			{
				editresource.Enabled = false;
				deleteresources.Enabled = false;
			}
		}

		private void resourceitems_DoubleClick(object sender, EventArgs e)
		{
			if(editresource.Enabled) editresource_Click(sender, e);
		}

		public DataLocationList GetResources()
		{
			DataLocationList list = new DataLocationList();

			for(int i = 0; i < resourceitems.Items.Count; i++)
			{
				if(resourceitems.Items[i].ForeColor == SystemColors.WindowText)
				{
					DataLocation dl = (DataLocation)resourceitems.Items[i].Tag;
					if(!list.Contains(dl)) list.Add(dl);
				}
			}

			return list;
		}

		public bool ResourcesAreValid()
		{
			foreach(ListViewItem item in resourceitems.Items)
			{
				if(!((DataLocation)item.Tag).IsValid()) return false;
			}
			return true;
		}

		private void resourceitems_DragOver(object sender, DragEventArgs e)
		{
			if(OnContentChanged != null) OnContentChanged();
		}

		private void resourceitems_DragDrop(object sender, DragEventArgs e)
		{
			if(e.Data.GetDataPresent(DataFormats.FileDrop))
			{
				string[] paths = (string[])e.Data.GetData(DataFormats.FileDrop);
				int addedfiles = 0;
				foreach(string path in paths)
				{
					if(File.Exists(path))
					{
						string ext = Path.GetExtension(path);
						if(string.IsNullOrEmpty(ext)) continue;
						switch(ext.ToLower())
						{
							case ".wad":
                            case ".iwad":
								if(AddItem(new DataLocation(DataLocation.RESOURCE_WAD, path, false, false, false, null))) addedfiles++;
								break;
							case ".pk7":
							case ".pk3":
							case ".pke":
                            case ".ipk3":
                            case ".ipk7":
								if(AddItem(new DataLocation(DataLocation.RESOURCE_PK3, path, false, false, false, null))) addedfiles++;
								break;
						}
					}
					else if(Directory.Exists(path))
					{
						if(AddItem(new DataLocation(DataLocation.RESOURCE_DIRECTORY, path, false, false, false, null))) addedfiles++;
					}
				}

				if(addedfiles == 0)
				{
					General.Interface.DisplayStatus(StatusType.Warning, "Invalid or duplicate resources!");
					return;
				}
			}

			if (loadingrequiredarchives.Count == 0)
				UpdateWarnings();

			if (OnContentChanged != null) OnContentChanged();
		}

		private void resourceitems_ClientSizeChanged(object sender, EventArgs e)
		{
			ResizeColumnHeader();
		}

		#endregion

		#region ================== Copy / Paste (mxd)

		private void CopySelectedResources()
		{
			if(resourceitems.SelectedItems.Count == 0) return;

			copiedresources.Clear();
			foreach(ListViewItem item in resourceitems.SelectedItems) 
				if(item.Tag is DataLocation) copiedresources.Add((DataLocation)item.Tag);

			General.Interface.DisplayStatus(StatusType.Info, copiedresources.Count + " Resource" + (copiedresources.Count > 1 ? "s" : "") + " Copied to Clipboard");
		}

		private void PasteResources()
		{
			if(copiedresources.Count == 0) return;

			int pastedcount = 0;
			foreach(DataLocation dl in copiedresources) 
				if(AddItem(dl)) pastedcount++;

			if(pastedcount > 0) 
			{
				ResizeColumnHeader();

				General.Interface.DisplayStatus(StatusType.Info, pastedcount + " Resource" + (pastedcount > 1 ? "s" : "") + " Pasted");

				if (loadingrequiredarchives.Count == 0)
					UpdateWarnings();

				if (OnContentChanged != null) OnContentChanged();
			}
		}

		private void ReplaceResources()
		{
			if(copiedresources.Count == 0) return;

			int pastedcount = 0;

			for(int i = resourceitems.Items.Count - 1; i > -1; i--) 
			{
				if(resourceitems.Items[i].ForeColor != SystemColors.WindowText) break;
				resourceitems.Items.Remove(resourceitems.Items[i]);
				pastedcount++;
			}

			foreach(DataLocation dl in copiedresources) 
				if(AddItem(dl)) pastedcount++;

			if(pastedcount > 0) 
			{
				ResizeColumnHeader();

				General.Interface.DisplayStatus(StatusType.Info, pastedcount + " Resource" + (pastedcount > 1 ? "s" : "") + " Replaced");

				if (loadingrequiredarchives.Count == 0)
					UpdateWarnings();

				if (OnContentChanged != null) OnContentChanged();
			}
		}

		private void DeleteSelectedResources()
		{
			if(resourceitems.SelectedItems.Count == 0) return;

			foreach(ListViewItem item in resourceitems.SelectedItems) 
			{
				if(item.ForeColor != SystemColors.WindowText) continue;
				string location = ((DataLocation)item.Tag).location;
				if(IsLoading(location)) CancelLoading(location);
				resourceitems.Items.Remove(item);
			}

			ResizeColumnHeader();

			if (loadingrequiredarchives.Count == 0)
				UpdateWarnings();

			if (OnContentChanged != null) OnContentChanged();
		}

		#endregion

		#region ================== Copy / Paste Events (mxd)

		private void copyresources_Click(object sender, EventArgs e)
		{
			CopySelectedResources();
		}

		private void cutresources_Click(object sender, EventArgs e) 
		{
			CopySelectedResources();
			DeleteSelectedResources();
		}

		private void pasteresources_Click(object sender, EventArgs e)
		{
			PasteResources();
		}

		private void replaceresources_Click(object sender, EventArgs e)
		{
			ReplaceResources();
		}

		private void removeresources_Click(object sender, EventArgs e) 
		{
			DeleteSelectedResources();
		}

		private void copypastemenu_Opening(object sender, System.ComponentModel.CancelEventArgs e)
		{
			copyresources.Enabled = resourceitems.SelectedItems.Count > 0;
			cutresources.Enabled = resourceitems.SelectedItems.Count > 0;
			pasteresources.Enabled = copiedresources.Count > 0;
			replaceresources.Enabled = copiedresources.Count > 0;
			removeresources.Enabled = resourceitems.SelectedItems.Count > 0;
		}

		private void resourceitems_KeyUp(object sender, KeyEventArgs e) 
		{
			if(sender != resourceitems) return;

			if((int)e.KeyData == copyactionkey) CopySelectedResources();
			else if((int)e.KeyData == pasteactionkey) PasteResources();
			else if((int)e.KeyData == pastespecialactionkey) ReplaceResources();
			else if((int)e.KeyData == deleteactionkey) DeleteSelectedResources();
			else if((int)e.KeyData == cutactionkey)
			{
				CopySelectedResources();
				DeleteSelectedResources();
			}
		}

		#endregion


		#region ================== Events (mxd)

		private void HandleResize(object sender, EventArgs e)
		{
			int warningsH = GetWarningsHeight();

			resourceitems.Width = this.Width;
			resourceitems.Top = warningsH;
			resourceitems.Left = 0;
			resourceitems.Height = this.Height - addresource.Height - addresource.Margin.Top - addresource.Margin.Bottom - resourceitems.Top;

			bool showfinder = GameConfiguration?.SupportsSRB2ResourceFinder == true;
			int gap = addresource.Margin.Left;
			int buttoncount = showfinder ? 4 : 3;
			int buttonwidth = (Width - gap * (buttoncount - 1)) / buttoncount;
			int top = resourceitems.Bottom + addresource.Margin.Top;
			addresource.SetBounds(0, top, buttonwidth, addresource.Height);
			if(showfinder) findsrb2.SetBounds(addresource.Right + gap, top, buttonwidth, addresource.Height);
			editresource.SetBounds((showfinder ? findsrb2.Right : addresource.Right) + gap, top, buttonwidth, editresource.Height);
			deleteresources.SetBounds(editresource.Right + gap, top, buttonwidth, deleteresources.Height);
		}

		#endregion
	}
}
