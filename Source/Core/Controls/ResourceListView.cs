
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
using System.Windows.Forms;

#endregion

namespace CodeImp.DoomBuilder.Controls
{
	internal class ResourceListView : ListView
	{
		#region ================== Constants

		private const string DRAG_TYPE = "ReorderItems";

		#endregion

		#region ================== Variables

		private readonly List<ListViewItem> dragitems;

		#endregion

		#region ================== Properties

		public new SortOrder Sorting { get { return SortOrder.None; } set { base.Sorting = SortOrder.None; } }

		#endregion

		#region ================== Constructor

		public ResourceListView(): base()
		{
			dragitems = new List<ListViewItem>();
		}

		#endregion

		#region ================== Overrides

		protected override void OnDragDrop(DragEventArgs e)
		{
			base.OnDragDrop(e);

			if(dragitems.Count == 0) return;

			Point cp = base.PointToClient(new Point(e.X, e.Y));
			ListViewItem insertatitem = base.GetItemAt(cp.X, cp.Y);

			if((insertatitem == null) || (dragitems.Contains(insertatitem))) return;
			
			if(insertatitem.ForeColor != SystemColors.WindowText) return;
			
			base.BeginUpdate();
			
			int dropindex = insertatitem.Index;
			if(dropindex > dragitems[0].Index) dropindex++;

			DeselectAll();

			for(int i = dragitems.Count - 1; i >= 0; i--)
			{
				base.Items.Insert(dropindex, (ListViewItem)dragitems[i].Clone());
				base.Items[dropindex].Selected = true;
			}

			foreach(ListViewItem lvi in dragitems)
			{
				base.Items.Remove(lvi);
			}

			base.EndUpdate();
			dragitems.Clear();
		}
		
		protected override void OnDragOver(DragEventArgs e)
		{
			if(e.Data.GetDataPresent(DataFormats.FileDrop)) 
			{
				e.Effect = DragDropEffects.Copy;
				return;
			}

			if(!e.Data.GetDataPresent(DataFormats.Text))
			{
				e.Effect = DragDropEffects.None;
				return;
			}

			String text = (String)e.Data.GetData(DRAG_TYPE.GetType());
			if(String.Compare(text, DRAG_TYPE + this.Name, StringComparison.Ordinal) == 0)
			{
				Point cp = base.PointToClient(new Point(e.X, e.Y));
				ListViewItem insertatitem = base.GetItemAt(cp.X, cp.Y);
				if(insertatitem == null)
				{
					e.Effect = DragDropEffects.None;
					return;
				}

				if(dragitems.Contains(insertatitem))
				{
					e.Effect = DragDropEffects.Move;
					insertatitem.EnsureVisible();
					return;
				}

				if(insertatitem.ForeColor != SystemColors.WindowText)
				{
					e.Effect = DragDropEffects.None;
					insertatitem.EnsureVisible();
					return;
				}
				
				base.OnDragOver(e);

				e.Effect = DragDropEffects.Move;
				insertatitem.EnsureVisible();

				int dropindex = insertatitem.Index;
				if(dropindex > dragitems[0].Index) dropindex++;

				base.BeginUpdate();

				DeselectAll();

				for(int i = dragitems.Count - 1; i >= 0; i--)
				{
					base.Items.Insert(dropindex, (ListViewItem)dragitems[i].Clone());
					base.Items[dropindex].Selected = true;
				}

				foreach(ListViewItem lvi in dragitems)
				{
					base.Items.Remove(lvi);
				}

				dragitems.Clear();
				foreach(ListViewItem lvi in base.SelectedItems) dragitems.Add(lvi);
				
				base.EndUpdate();
			}
			else
			{
				e.Effect = DragDropEffects.None;	
			}
		}		

		protected override void OnDragEnter(DragEventArgs e)
		{
			base.OnDragEnter(e);

			if(e.Data.GetDataPresent(DataFormats.FileDrop)) 
			{
				e.Effect = DragDropEffects.Copy;
				return;
			}

			if(!e.Data.GetDataPresent(DataFormats.Text))
			{
				e.Effect = DragDropEffects.None;
				return;
			}

			String text = (String)e.Data.GetData(DRAG_TYPE.GetType());
			if(text.CompareTo(DRAG_TYPE + base.Name) == 0)
			{
				e.Effect = DragDropEffects.Move;
			}
			else
			{
				e.Effect = DragDropEffects.None;	
			}
		}

		protected override void OnItemDrag(ItemDragEventArgs e)
		{
			base.OnItemDrag(e);

			if(base.SelectedItems.Count > 0)
			{
				for(int i = base.SelectedItems.Count - 1; i >= 0; i--)
				{
					if(base.SelectedItems[i].ForeColor != SystemColors.WindowText)
						return;
				}

				dragitems.Clear();
				foreach(ListViewItem lvi in base.SelectedItems) dragitems.Add(lvi);

				base.DoDragDrop(DRAG_TYPE + base.Name, DragDropEffects.Move);
			}
		}

		#endregion

		#region ================== Methods

		private void DeselectAll()
		{
			for(int i = base.SelectedItems.Count - 1; i >= 0; i--)
			{
				base.SelectedItems[i].Selected = false;
			}
		}

		#endregion
	}
}
