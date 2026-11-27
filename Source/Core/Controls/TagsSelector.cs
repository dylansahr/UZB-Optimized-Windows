#region ================== Namespaces

using System;
using System.Collections.Generic;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Types;

#endregion

namespace CodeImp.DoomBuilder.Controls
{
	public partial class TagsSelector : UserControl
	{
		#region ================== Structs

		private struct TagLinkData
		{
			public int Index;
			public int Tag;
		}

		#endregion

		#region ================== Variables

		private List<int> usedtags;
		private List<TagInfo> infos;
		private List<List<int>> tagspermapelement;
		private List<int> rangemodes;
		private List<int> offsetmodes;
		private UniversalType elementtype;
		private const string TAGS_SEPARATOR = ", ";
		private int curtagindex;
		private bool blockupdate;

		public event EventHandler OnValueChanged;

		#endregion

		#region ================== Constructor

		public TagsSelector()
		{
			InitializeComponent();
			tagpicker.KeyDown += tagpicker_KeyDown;
            Reset();
		}

		private void tagpicker_KeyDown(object sender, KeyEventArgs e)
		{
			if(e.KeyData != (Keys.Control | Keys.A)) return;
			tagpicker.SelectAll();
			e.SuppressKeyPress = true;
		}

		#endregion

		#region ================== Setup

		public void SetValues(ICollection<Sector> sectors)
		{
			List<IMultiTaggedMapElement> taglist = new List<IMultiTaggedMapElement>(sectors.Count);
			foreach(Sector s in sectors) taglist.Add(s);
			SetValues(taglist);
		}

		public void SetValues(ICollection<Linedef> lines)
		{
			List<IMultiTaggedMapElement> taglist = new List<IMultiTaggedMapElement>(lines.Count);
			foreach(Linedef l in lines) taglist.Add(l);
			SetValues(taglist);
		}

		private void SetValues(ICollection<IMultiTaggedMapElement> elements)
		{
			IMultiTaggedMapElement first = General.GetByIndex(elements, 0);
			if(first is Linedef)
				Setup(UniversalType.LinedefTag);
			else if(first is Sector)
				Setup(UniversalType.SectorTag);
			else
				throw new NotSupportedException(first + " doesn't support 'moreids' property!");

			int maxtagscount = 0;
			foreach(IMultiTaggedMapElement me in elements)
			{
				tagspermapelement.Add(new List<int>(me.Tags));
				if(me.Tags.Count > maxtagscount) maxtagscount = me.Tags.Count;
			}
			
			foreach(List<int> l in tagspermapelement)
			{
				if(l.Count < maxtagscount)
					for(int i = l.Count; i < maxtagscount; i++) l.Add(int.MaxValue);
			}

			List<int> tags = GetDisplayTags();

			for(int i = 0; i < tags.Count; i++)
			{
				rangemodes.Add(0);
				offsetmodes.Add(0);
			}

			UpdateTagPicker(tags[0]);
			UpdateTagsList(tags);
			removetag.Enabled = (tags.Count > 1);
			clear.Enabled = (tagpicker.Text.Trim() != "0");
		}

		private void Setup(UniversalType mapelementtype)
		{
			elementtype = mapelementtype;
			HashSet<int> usedtagset = new HashSet<int>();

			switch(elementtype)
			{
				case UniversalType.SectorTag:
					foreach(Sector s in General.Map.Map.Sectors)
					{
						foreach(int tag in s.Tags)
						{
							if(tag == 0 || !usedtagset.Add(tag)) continue;
							usedtags.Add(tag);
						}
					}
					break;

				case UniversalType.LinedefTag:
					if(General.Map.FormatInterface.HasLinedefTag)
					{
						foreach(Linedef l in General.Map.Map.Linedefs)
						{
							foreach(int tag in l.Tags)
							{
								if(tag == 0 || !usedtagset.Add(tag)) continue;
								usedtags.Add(tag);
							}
						}
					}
					break;
			}

			usedtags.Sort((a, b) => -1 * a.CompareTo(b));

			foreach(int tag in usedtags)
			{
				if(General.Map.Options.TagLabels.ContainsKey(tag))
					infos.Add(new TagInfo(tag, General.Map.Options.TagLabels[tag]));
				else
					infos.Add(new TagInfo(tag, string.Empty));
			}
			foreach(TagInfo info in infos) tagpicker.Items.Add(info);
			#if MONO_WINFORMS
				tagpicker.DropDownWidth = DoomBuilder.Geometry.Tools.GetDropDownWidth(tagpicker)+30;
			#else
				tagpicker.DropDownWidth = DoomBuilder.Geometry.Tools.GetDropDownWidth(tagpicker);
			#endif
		}

		#endregion

		#region ================== Apply

		public void ApplyTo(ICollection<Sector> sectors)
		{
			List<IMultiTaggedMapElement> taglist = new List<IMultiTaggedMapElement>(sectors.Count);
			foreach(Sector s in sectors) taglist.Add(s);
			ApplyTo(taglist);
		}

		public void ApplyTo(ICollection<Linedef> lines)
		{
			List<IMultiTaggedMapElement> taglist = new List<IMultiTaggedMapElement>(lines.Count);
			foreach(Linedef l in lines) taglist.Add(l);
			ApplyTo(taglist);
		}

		private void ApplyTo(IEnumerable<IMultiTaggedMapElement> elements)
		{
			int offset = 0;
			foreach(IMultiTaggedMapElement me in elements)
			{
				List<int> tags = tagspermapelement[offset];
				HashSet<int> newtags = new HashSet<int>();
				for(int i = 0; i < tags.Count; i++)
				{
					if(tags[i] == int.MaxValue) continue;
					if(tags[i] == int.MinValue && me.Tags.Count > i)
					{
						if(me.Tags[i] != 0 && !newtags.Contains(me.Tags[i])) newtags.Add(me.Tags[i]);
					}
					else if(tags[i] != 0 && tags[i] != int.MinValue)
					{
						int tag;
						if(rangemodes[i] != 0)
							tag = tags[i] + offset * rangemodes[i];
						else if(offsetmodes[i] != 0 && me.Tags.Count > i)
							tag = me.Tags[i] + tags[i] * offsetmodes[i];
						else
							tag = tags[i];

						if(!newtags.Contains(tag)) newtags.Add(tag);
					}
				}

				if(newtags.Count == 0) newtags.Add(0);

				me.Tags = new List<int>(newtags);

				offset++;
			}
		}

        #endregion

        #region ================== Methods
        public void Reset()
        {
            tagspermapelement = new List<List<int>>();
            usedtags = new List<int>();
            rangemodes = new List<int>();
            offsetmodes = new List<int>();
            infos = new List<TagInfo>();
            tagslist.Links.Clear();
            infos.Clear();
            tagpicker.Items.Clear();
            usedtags.Clear();
        }

		/// <summary>
		/// Replaces the single zero tag shown by the control. Existing or mixed
		/// tags are deliberately left untouched.
		/// </summary>
		public bool SetFirstTagIfEmpty(int tag)
		{
			if(tag <= 0 || tagspermapelement.Count == 0) return false;

			List<int> displaytags = GetDisplayTags();
			if(displaytags.Count != 1 || displaytags[0] != 0) return false;

			foreach(List<int> tags in tagspermapelement)
			{
				if(tags.Count == 0) tags.Add(tag);
				else tags[0] = tag;
			}

			rangemodes[0] = 0;
			offsetmodes[0] = 0;
			curtagindex = 0;
			displaytags[0] = tag;
			UpdateTagPicker(tag);
			UpdateTagsList(displaytags);
			clear.Enabled = true;
			return true;
		}

		/// <summary>Returns the first tag currently shown by the editor.</summary>
		public bool TryGetFirstTag(out int tag)
		{
			return TryGetFirstTagIncludingZero(out tag) && tag > 0;
		}

		/// <summary>
		/// Returns the first exact tag, including zero. Mixed/range values are not an
		/// exact target and therefore return false.
		/// </summary>
		public bool TryGetFirstTagIncludingZero(out int tag)
		{
			tag = 0;
			if(tagspermapelement.Count == 0 || tagspermapelement[0].Count == 0
				|| rangemodes[0] != 0 || offsetmodes[0] != 0) return false;
			int first = tagspermapelement[0][0];
			if(first == int.MinValue || first == int.MaxValue) return false;
			foreach(List<int> tags in tagspermapelement)
				if(tags.Count == 0 || tags[0] != first) return false;
			tag = first;
			return true;
		}

		internal Func<IEnumerable<int>> EnteredActionTags { get; set; }

		private List<int> GetPendingTags()
		{
			var result = new HashSet<int>();
			foreach(List<int> tags in tagspermapelement)
				foreach(int tag in tags)
					if(tag > 0 && tag != int.MaxValue) result.Add(tag);
			if(EnteredActionTags != null) result.UnionWith(EnteredActionTags());
			return new List<int>(result);
		}

		private void RaiseValueChanged()
		{
			if(OnValueChanged != null) OnValueChanged(this, EventArgs.Empty);
		}

		private List<int> GetDisplayTags()
		{
			List<int> tags = new List<int>(tagspermapelement[0].Count);

			foreach(int tag in tagspermapelement[0])
			{
				tags.Add(tag == int.MaxValue ? int.MinValue : tag);
			}
			
			for(int i = 1; i < tagspermapelement.Count; i++)
			{
				for(int c = 0; c < tagspermapelement[i].Count; c++)
				{
					if(tagspermapelement[i][c] != tags[c])
						tags[c] = int.MinValue;
				}
			}

			return tags;
		}

		private void UpdateTagsList(List<int> tags)
		{
			string[] displaytags = new string[tags.Count];
			int displaytagslen = 0;
            tagslist.Links.Clear();

            for (int i = 0; i < tags.Count; i++)
			{
				displaytags[i] = (tags[i] == int.MinValue ? "???" : tags[i].ToString());

				if(offsetmodes[i] == -1) displaytags[i] = "--" + displaytags[i];
				else if(offsetmodes[i] == 1) displaytags[i] = "++" + displaytags[i];
				else if(rangemodes[i] == -1) displaytags[i] = "<=" + displaytags[i];
				else if(rangemodes[i] == 1) displaytags[i] = ">=" + displaytags[i];

				if(curtagindex == i) displaytags[i] = "[" + displaytags[i] + "]";
				else displaytags[i] = " " + displaytags[i] + " ";

				int start = displaytagslen + i * TAGS_SEPARATOR.Length;
				tagslist.Links.Add(new LinkLabel.Link(start, displaytags[i].Length, new TagLinkData { Index = i, Tag = tags[i] }));
				displaytagslen += displaytags[i].Length;
			}

			tagslist.Text = string.Join(TAGS_SEPARATOR, displaytags);

			curtaglabel.SetLeftExpandText("Tag " + (curtagindex + 1) + ":");
		}

		private void UpdateTagPicker(int tag)
		{
			blockupdate = true;

			tagpicker.SelectedIndex = -1;

			if(tag == int.MinValue)
			{
				tagpicker.Text = string.Empty;
			}
			else if(rangemodes[curtagindex] != 0 && tag != 0)
			{
				tagpicker.Text = (rangemodes[curtagindex] == 1 ? ">=" : "<=") + tag;
			}
			else if(offsetmodes[curtagindex] != 0 && tag != 0)
			{
				tagpicker.Text = (offsetmodes[curtagindex] == 1 ? "++" : "--") + tag;
			}
			else
			{
				foreach(var item in tagpicker.Items)
					if(((TagInfo)item).Tag == tag) tagpicker.SelectedItem = item;

				if(tagpicker.SelectedIndex == -1) tagpicker.Text = tag.ToString();
			}

			clear.Enabled = (tagpicker.Text.Trim() != "0");

			blockupdate = false;
		}

		#endregion

		#region ================== Events

		private void newtag_Click(object sender, EventArgs e)
		{
			int tag = General.Map.Map.GetNewTag(GetPendingTags());
			tagpicker.SelectedIndex = -1;
			tagpicker.Text = tag.ToString();
		}

		private void unusedtag_Click(object sender, EventArgs e)
		{
			int tag = General.Map.Map.GetNewTag(elementtype, GetPendingTags());
			tagpicker.SelectedIndex = -1;
			tagpicker.Text = tag.ToString();
		}

		private void clear_Click(object sender, EventArgs e)
		{
			tagpicker.Focus();
			tagpicker.SelectedIndex = -1;
			tagpicker.Text = "0";
			tagpicker.SelectAll();
		}

		private void addtag_Click(object sender, EventArgs e)
		{
			List<int> tags = GetDisplayTags();
			if(tags.Count == 1 && tags[0] == 0)
			{
				newtag_Click(sender, e);
				tagpicker.Focus();
				return;
			}
			
			int nt = General.Map.Map.GetNewTag(GetPendingTags());
			
			tags.Add(nt);

			foreach(List<int> l in tagspermapelement) l.Add(nt);

			rangemodes.Add(0);
			offsetmodes.Add(0);
			curtagindex = tags.Count - 1;

			blockupdate = true;
			tagpicker.Text = nt.ToString();
			blockupdate = false;

			removetag.Enabled = true;
			UpdateTagsList(tags);
			RaiseValueChanged();

			tagpicker.Focus();
		}

		private void removetag_Click(object sender, EventArgs e)
		{
			List<int> tags = GetDisplayTags();

			tags.RemoveAt(curtagindex);

			foreach(List<int> l in tagspermapelement) l.RemoveAt(curtagindex);

			rangemodes.RemoveAt(curtagindex);
			offsetmodes.RemoveAt(curtagindex);
			if(curtagindex >= tags.Count) curtagindex = tags.Count - 1;

			UpdateTagPicker(tags[curtagindex]);

			removetag.Enabled = (tags.Count > 1);
			UpdateTagsList(tags);
			RaiseValueChanged();
		}

		private void clearalltags_Click(object sender, EventArgs e)
		{
			curtagindex = 0;

			for(int i = 0; i < tagspermapelement.Count; i++)
				tagspermapelement[i] = new List<int> { 0 };

			rangemodes = new List<int> { 0 };
			offsetmodes = new List<int> { 0 };

			blockupdate = true;
			tagpicker.Text = "0";
			blockupdate = false;

			removetag.Enabled = false;
			UpdateTagsList(new List<int> { 0 });
			RaiseValueChanged();
		}

		private void tagslist_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
		{
			TagLinkData data = (TagLinkData)e.Link.LinkData;
			curtagindex = data.Index;
			curtaglabel.SetLeftExpandText("Tag " + (curtagindex + 1) + ":");

			UpdateTagPicker(data.Tag);
			UpdateTagsList(GetDisplayTags());

			if ((Form.ModifierKeys & Keys.Control) != 0)
			{
				if (GetDisplayTags().Count > 1)
					removetag_Click(sender, e);
				else
					clearalltags_Click(sender, e);
			}
		}

		private void tagpicker_TextChanged(object sender, EventArgs e)
		{
			if(blockupdate || tagspermapelement.Count == 0) return;

			string text = tagpicker.Text.Trim();
			clear.Enabled = (text != "0");
			List<int> tags = GetDisplayTags();

			if(tagpicker.SelectedItem is TagInfo info && text == info.Label)
				text = info.Tag.ToString();
			if(string.IsNullOrEmpty(text))
			{
				tags[curtagindex] = int.MinValue;

				foreach(List<int> l in tagspermapelement) l[curtagindex] = int.MinValue;

				UpdateTagsList(tags);
				RaiseValueChanged();
				return;
			}

			int rangemode = 0;
			int offsetmode = 0;
			if(text.Length > 2)
			{
				if(text.StartsWith(">="))
				{
					rangemode = 1;
					text = text.Substring(2, text.Length - 2);
				}
				else if(text.StartsWith("<="))
				{
					rangemode = -1;
					text = text.Substring(2, text.Length - 2);
				}
				else if(text.StartsWith("++"))
				{
					offsetmode = 1;
					text = text.Substring(2, text.Length - 2);
				}
				else if(text.StartsWith("--"))
				{
					offsetmode = -1;
					text = text.Substring(2, text.Length - 2);
				}
			} 

			int tag;
			if(int.TryParse(text, out tag))
			{
				if((tag < General.Map.FormatInterface.MinTag) || (tag > General.Map.FormatInterface.MaxTag))
				{
					General.ShowWarningMessage("Sector tag must be between " + General.Map.FormatInterface.MinTag + " and " + General.Map.FormatInterface.MaxTag + ".", MessageBoxButtons.OK);
					return;
				}

				tags[curtagindex] = tag;

				foreach(List<int> l in tagspermapelement) l[curtagindex] = tag;

				rangemodes[curtagindex] = rangemode;
				offsetmodes[curtagindex] = offsetmode;
				UpdateTagsList(tags);
				RaiseValueChanged();
			}
		}

		private void TagsSelector_Resize(object sender, EventArgs e)
		{
			clear.Left = this.Width - clear.Width - clear.Margin.Right;
			unusedtag.Left = clear.Left - unusedtag.Margin.Right - unusedtag.Width;
			newtag.Left = unusedtag.Left - newtag.Margin.Right - newtag.Width;
			buttons.Left = newtag.Left - newtag.Margin.Left - buttons.Width;
			tagpicker.Width = buttons.Left - tagpicker.Margin.Right - tagpicker.Left;
			removetag.Left = clear.Left;
			addtag.Left = removetag.Left - addtag.Margin.Right - addtag.Width;
		}

		private void buttons_ValueChanged(object sender, EventArgs e)
		{
			if(buttons.Value == 0) return;
			
			int tag = 0;
			bool valid = false;

			if(tagpicker.SelectedItem != null)
			{
				TagInfo info = (TagInfo) tagpicker.SelectedItem;
				tag = info.Tag;
				valid = true;
			}
			else
			{
				string text = tagpicker.Text.Trim();
				if(!string.IsNullOrEmpty(text) && int.TryParse(text, out tag))
					valid = true;
			}

			if(valid) tag = General.Clamp(tag + (buttons.Value < 0 ? 1 : -1), General.Map.FormatInterface.MinTag, General.Map.FormatInterface.MaxTag);

			tagpicker.SelectedIndex = -1;
			tagpicker.Text = tag.ToString();
			buttons.Value = 0;
		}

		#endregion
	}
}
