using System;
using System.Collections.Generic;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Windows;
using CodeImp.DoomBuilder.Types;
using CodeImp.DoomBuilder.Map;

namespace CodeImp.DoomBuilder.TagRange
{
	public partial class TagRangeForm : DelayedForm
	{
		private UniversalType selectiontype;
		private int selectioncount;
		Dictionary<int, bool> usedtags;
		private List<int> initialtags;

		private static int storedstep = 1;
		private static bool storedrelative;
		
		public int SelectionCount { get { return selectioncount; } }
		
		public TagRangeForm()
		{
			InitializeComponent();
		}
		
		public void Setup()
		{
			General.Map.Map.ClearAllMarks(false);
			
			switch(General.Editing.Mode.GetType().Name)
			{
				case "SectorsMode":
				{
					General.Map.Map.MarkSelectedSectors(true, true);
					selectiontype = UniversalType.SectorTag;
					ICollection<Sector> list = General.Map.Map.GetSelectedSectors(true);
					initialtags = new List<int>(list.Count);
					foreach(Sector element in list) initialtags.Add(element.Tag);
					selectioncount = list.Count;
					this.Text = "Create tag range for " + selectioncount + (selectioncount > 1 ? " sectors" : " sector");
				}
				break;

				case "LinedefsMode":
				{
					General.Map.Map.MarkSelectedLinedefs(true, true);
					selectiontype = UniversalType.LinedefTag;
					ICollection<Linedef> list = General.Map.Map.GetSelectedLinedefs(true);
					initialtags = new List<int>(list.Count);
					foreach(Linedef element in list) initialtags.Add(element.Tag);
					selectioncount = list.Count;
					this.Text = "Create tag range for " + selectioncount + (selectioncount > 1 ? " linedefs" : " linedef");
				}
				break;

				case "ThingsMode":
				{
					General.Map.Map.MarkSelectedThings(true, true);
					selectiontype = UniversalType.ThingTag;
					ICollection<Thing> list = General.Map.Map.GetSelectedThings(true);
					initialtags = new List<int>(list.Count);
					foreach(Thing element in list) initialtags.Add(element.Tag);
					selectioncount = list.Count;
					this.Text = "Create tag range for " + selectioncount + (selectioncount > 1 ? " things" : " thing");
				}
				break;
			}
			
			usedtags = new Dictionary<int, bool>();
			General.Map.Map.ForAllTags(TagHandler, false, usedtags);
			
			int starttag = General.Map.Map.GetNewTag();
			rangestart.Text = starttag.ToString();

			rangestep.Text = storedstep.ToString();
			relativemode.Checked = storedrelative;

			if(General.Random(0, 255) > 230) bglabel.Text = "Creating tag ranges is fun! ^_^";
		}
		
		private static void TagHandler(MapElement element, bool actionargument, UniversalType type, ref int value, Dictionary<int, bool> usedtags)
		{
			if(value > 0) usedtags[value] = true;
		}
		
		private List<int> CreateRange(int starttag, int increment, bool relative, bool skipusedtags, out bool tagsused, out bool outoftags) 
		{
			List<int> newtags = new List<int>(selectioncount);
			outoftags = false;
			tagsused = false;

			if(relative) 
			{
				int addtag = 0;

				for(int i = 0; i < selectioncount; i++) 
				{
					int newtag = initialtags[i] + starttag + addtag;

					if(newtag > General.Map.FormatInterface.MaxTag || newtag < General.Map.FormatInterface.MinTag) 
					{
						outoftags = true;
						return newtags;
					}

					if(skipusedtags) 
					{
						while(usedtags.ContainsKey(newtag)) 
						{
							if(newtag >= General.Map.FormatInterface.MaxTag || newtag <= General.Map.FormatInterface.MinTag) 
							{
								outoftags = true;
								return newtags;
							}

							newtag += increment;
							addtag += increment;
						}
					} 
					else 
					{
						tagsused |= usedtags.ContainsKey(newtag);
					}

					newtags.Add(newtag);
					addtag += increment;
				}
			} 
			else
			{
				for(int i = 0; i < selectioncount; i++) 
				{
					if(starttag > General.Map.FormatInterface.MaxTag || starttag < General.Map.FormatInterface.MinTag) 
					{
						outoftags = true;
						return newtags;
					}

					if(skipusedtags) 
					{
						while(usedtags.ContainsKey(starttag)) 
						{
							if(starttag >= General.Map.FormatInterface.MaxTag || starttag <= General.Map.FormatInterface.MinTag) 
							{
								outoftags = true;
								return newtags;
							}

							starttag += increment;
						}
					} 
					else 
					{
						tagsused |= usedtags.ContainsKey(starttag);
					}

					newtags.Add(starttag);
					starttag += increment;
				}
			}
			
			return newtags;
		}
		
		private void UpdateChanges()
		{
			bool outoftags, tagsused;
			int starttag = rangestart.GetResult(0);
			int step = rangestep.GetResult(1);
			
			List<int> tags = CreateRange(starttag, step, relativemode.Checked, skipdoubletags.Checked, out tagsused, out outoftags);

			outoftagswarning.Visible = outoftags;
			okbutton.Enabled = !outoftags;
			doubletagwarning.Visible = tagsused && !outoftags;
			skipdoubletags.Visible = tagsused && !outoftags;
			skipdoubletags.BringToFront();
			
			if(tags.Count > 0) endtaglabel.Text = tags[tags.Count - 1].ToString();
		}
		
		private void rangestart_WhenTextChanged(object sender, EventArgs e)
		{
			UpdateChanges();
		}
		
		private void okbutton_Click(object sender, EventArgs e)
		{
			bool outoftags, tagsused;
			int starttag = rangestart.GetResult(0);
			int step = rangestep.GetResult(1);

			List<int> tags = CreateRange(starttag, step, relativemode.Checked, skipdoubletags.Checked, out tagsused, out outoftags);

			if(outoftags)
			{
				General.ShowWarningMessage("The range exceeds the maximum allowed tags and cannot be created.", MessageBoxButtons.OK);
			}
			else
			{
				if(selectiontype == UniversalType.SectorTag)
				{
					General.Map.UndoRedo.CreateUndo("Set " + selectioncount + " sector tags");
					ICollection<Sector> list = General.Map.Map.GetSelectedSectors(true);
					int index = 0;
					foreach(Sector s in list) s.Tag = tags[index++];
				}
				else if(selectiontype == UniversalType.LinedefTag)
				{
					General.Map.UndoRedo.CreateUndo("Set " + selectioncount + " linedef tags");
					ICollection<Linedef> list = General.Map.Map.GetSelectedLinedefs(true);
					int index = 0;
					foreach(Linedef l in list) l.Tag = tags[index++];
				}
				else if(selectiontype == UniversalType.ThingTag)
				{
					General.Map.UndoRedo.CreateUndo("Set " + selectioncount + " thing tags");
					ICollection<Thing> list = General.Map.Map.GetSelectedThings(true);
					int index = 0;
					foreach(Thing t in list) t.Tag = tags[index++];
				}

				storedstep = rangestep.GetResult(1);
				storedrelative = relativemode.Checked;

				DialogResult = DialogResult.OK;

				this.Close();
			}
		}
		
		private void cancelbutton_Click(object sender, EventArgs e)
		{
			this.Close();
		}
		
		private void skipdoubletags_CheckedChanged(object sender, EventArgs e)
		{
			UpdateChanges();
		}

		private void rangestep_WhenTextChanged(object sender, EventArgs e) 
		{
			UpdateChanges();
		}

		private void relativemode_CheckedChanged(object sender, EventArgs e) 
		{
			rangestart.AllowNegative = relativemode.Checked;
			UpdateChanges();
		}
	}
}

