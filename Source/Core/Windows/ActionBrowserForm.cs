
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
using System.Globalization;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Config;
using System.Drawing;

#endregion

namespace CodeImp.DoomBuilder.Windows
{
	internal partial class ActionBrowserForm : DelayedForm
	{
		private const int MAX_OPTIONS = 8;
		
		private int selectedaction;
		private readonly ComboBox[] options;
		private readonly Label[] optionlbls;
		private readonly TreeNode[] allNodes;
		private readonly bool addanyaction;
		private int actionidmaxdigits;
		
		public int SelectedAction { get { return selectedaction; } }
		
		public ActionBrowserForm(int action, bool addanyaction)
		{
			InitializeComponent();

			this.addanyaction = addanyaction;

			options = new[] { option0, option1, option2, option3, option4, option5, option6, option7 };
			optionlbls = new[] { option0label, option1label, option2label, option3label, option4label,
									   option5label, option6label, option7label };
			
			if(!General.Map.FormatInterface.HasBuiltInActivations)
			{
				prefixespanel.Visible = false;
				actions.Height += prefixespanel.Height + 3;
			}
			
			CreateActionCategories(action);
			allNodes = new TreeNode[actions.Nodes.Count];
			actions.Nodes.CopyTo(allNodes, 0);

			if(General.Map.Config.GeneralizedActions)
			{
				category.Items.AddRange(General.Map.Config.GenActionCategories.ToArray());

				if(GameConfiguration.IsGeneralized(action, General.Map.Config.GenActionCategories))
				{
					tabs.SelectedTab = tabgeneralized;

					foreach(GeneralizedCategory ac in category.Items)
					{
						if((action >= ac.Offset) && (action < (ac.Offset + ac.Length)))
						{
							category.SelectedItem = ac;
							break;
						}
					}

					if(category.SelectedIndex > -1)
					{
						GeneralizedCategory sc = category.SelectedItem as GeneralizedCategory;
						int actionbits = action - sc.Offset;
						 
						for(int i = MAX_OPTIONS - 1; i > -1; i--)
						{
							if(i < sc.Options.Count)
							{
								for(int b = sc.Options[i].Bits.Count - 1; b > -1; b--)
								{
									GeneralizedBit bit = sc.Options[i].Bits[b];
									if((actionbits & bit.Index) == bit.Index)
									{
										options[i].SelectedItem = bit;
										actionbits -= bit.Index;
										if(bit.Index > 0) break;
									}
								}
							}
						}
					}
				}

				if(category.SelectedIndex == -1 && category.Items.Count > 0)
					category.SelectedIndex = 0;
			}
			else
			{
				tabs.TabPages.Remove(tabgeneralized);
			}

            actions.DrawMode = TreeViewDrawMode.OwnerDrawText;
            actions.DrawNode += Actions_DrawNode;
		}

        private void Actions_DrawNode(object sender, DrawTreeNodeEventArgs e)
        {
            Rectangle nodeRect = Rectangle.FromLTRB(e.Bounds.Left + 1, e.Bounds.Top, e.Bounds.Right + 1, e.Bounds.Bottom);
            Rectangle nodeTextRect = Rectangle.FromLTRB(nodeRect.Left, nodeRect.Top + 1, nodeRect.Right, nodeRect.Bottom);
            string nodeText = e.Node.Text;
            string[] parts = nodeText.Split(new char[] { '\t' }, 2);

            Font nodeFont = e.Node.NodeFont;
            if (nodeFont == null) nodeFont = ((TreeView)sender).Font;

            int wd = (int)e.Graphics.MeasureString(parts[parts.Length - 1], nodeFont).Width;
            nodeRect.Width = wd;

			string pad = " ".PadLeft(actionidmaxdigits+1, '9');
            SizeF tagSize = e.Graphics.MeasureString(pad, nodeFont);
            if (parts.Length == 2)
                nodeRect.Width += (int)tagSize.Width;

            Brush fgBrush = null;
            if ((e.State & TreeNodeStates.Selected) != 0)
            {
                e.Graphics.FillRectangle(SystemBrushes.Highlight, nodeRect);
                fgBrush = SystemBrushes.HighlightText;
            }
            else
            {
                e.Graphics.FillRectangle(SystemBrushes.Window, nodeRect);
                fgBrush = SystemBrushes.WindowText;
            }

            StringFormat nodeStringFmt = new StringFormat
                {
                    FormatFlags = StringFormatFlags.NoWrap,
                    Trimming = StringTrimming.None
                };

            if (parts.Length == 2)
            {
                e.Graphics.DrawString(parts[0], nodeFont, fgBrush, nodeTextRect, nodeStringFmt);
                nodeTextRect.X += (int)tagSize.Width;
                e.Graphics.DrawString(parts[1], nodeFont, fgBrush, nodeTextRect, nodeStringFmt);
            }
            else
            {
                e.Graphics.DrawString(parts[0], nodeFont, fgBrush, nodeTextRect, nodeStringFmt);
            }

        }

        public static int BrowseAction(IWin32Window owner, int action) { return BrowseAction(owner, action, false); }
		public static int BrowseAction(IWin32Window owner, int action, bool addanyaction)
		{
			ActionBrowserForm f = new ActionBrowserForm(action, addanyaction);
			if(f.ShowDialog(owner) == DialogResult.OK) action = f.SelectedAction;
			f.Dispose();
			return action;
		}

		private void CreateActionCategories(int action) 
		{
			actions.BeginUpdate();
			actions.ShowLines = true;

			if(addanyaction)
			{
				TreeNode aan = actions.Nodes.Add("Any action");
				aan.Tag = new LinedefActionInfo(-1, "Any action", false, false);
				if(action == -1)
				{
					actions.SelectedNode = aan;
					aan.EnsureVisible();
				}
			}

			foreach(LinedefActionCategory ac in General.Map.Config.ActionCategories)
			{
				if(ac.Title.Length > 0)
				{
					TreeNode cn = actions.Nodes.Add(ac.Title);
					foreach(LinedefActionInfo ai in ac.Actions) 
					{
                        TreeNode n = cn.Nodes.Add((ai.Index > 0) ? string.Format("{0}\t{1}", ai.Index, ai.Title) : ai.Title);
						n.Tag = ai;

						if (ai.Index > 0)
						{
							int numdigits = (int)Math.Floor(Math.Log10(ai.Index) + 1);
							if (actionidmaxdigits < numdigits)
								actionidmaxdigits = numdigits;
						}

						if (ai.Index == action) 
						{
							cn.Expand();
							actions.SelectedNode = n;
							n.EnsureVisible();
						}
					}
				}
				else 
				{
					foreach(LinedefActionInfo ai in ac.Actions) 
					{
						TreeNode n = actions.Nodes.Add((ai.Index > 0) ? string.Format("{0}\t{1}", ai.Index, ai.Title) : ai.Title);
                        n.Tag = ai;
					}
				}
			}
			actions.EndUpdate();
		}

		private void FilterActions(string text) 
		{
			List<TreeNode> filterednodes = new List<TreeNode>();
			HashSet<string> added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

			foreach(TreeNode n in allNodes) 
			{
				foreach(TreeNode cn in n.Nodes) 
				{
					LinedefActionInfo ai = cn.Tag as LinedefActionInfo;
					if(ai != null && ai.Title.ToUpperInvariant().StartsWith(text))
					{
						filterednodes.Add(cn);
						added.Add(ai.Title);
					}
				}
			}

			foreach(TreeNode n in allNodes)
			{
				foreach (TreeNode cn in n.Nodes)
				{
					LinedefActionInfo ai = cn.Tag as LinedefActionInfo;
					if (ai != null && !added.Contains(ai.Title) && ai.Title.ToUpperInvariant().Contains(text))
					{ 
						filterednodes.Add(cn);
						added.Add(ai.Title);
					}
				}
			}

			if (int.TryParse(tbFilter.Text.Trim(), out int number))
			{
				foreach (TreeNode n in allNodes)
				{
					foreach (TreeNode cn in n.Nodes)
					{
						LinedefActionInfo ai = cn.Tag as LinedefActionInfo;
						if (ai != null && !added.Contains(ai.Title) && ai.Index.ToString().StartsWith(number.ToString()))
						{
							filterednodes.Add(cn);
							added.Add(ai.Title);
						}
					}
				}
			}

			actions.BeginUpdate();
			actions.Nodes.Clear();
			actions.ShowLines = false;
			actions.Nodes.AddRange(filterednodes.ToArray());
			actions.EndUpdate();
		}
		
		private void apply_Click(object sender, EventArgs e)
		{
			selectedaction = 0;
			
			if(tabs.SelectedTab == tabactions)
			{
				if(actions.SelectedNode != null && (actions.SelectedNode.Tag is LinedefActionInfo))
				{
					selectedaction = ((LinedefActionInfo)actions.SelectedNode.Tag).Index;
				}
			}
			else
			{
				if(category.SelectedIndex > -1)
				{
					GeneralizedCategory sc = category.SelectedItem as GeneralizedCategory;
					selectedaction = sc.Offset;
					for(int i = 0; i < MAX_OPTIONS; i++)
					{
						if(i < sc.Options.Count)
						{
							if(options[i].SelectedIndex > -1)
								selectedaction += (options[i].SelectedItem as GeneralizedBit).Index;
						}
					}
				}
			}
			
			this.DialogResult = DialogResult.OK;
			this.Close();
		}

		private void cancel_Click(object sender, EventArgs e)
		{
			this.DialogResult = DialogResult.Cancel;
			this.Close();
		}

		private void category_SelectedIndexChanged(object sender, EventArgs e)
		{
			if(category.SelectedIndex > -1)
			{
				GeneralizedCategory ac = category.SelectedItem as GeneralizedCategory;

				for(int i = 0; i < MAX_OPTIONS; i++)
				{
					if(i < ac.Options.Count)
					{
						optionlbls[i].Text = ac.Options[i].Name + ":";
						options[i].Items.Clear();
						options[i].Items.AddRange(ac.Options[i].Bits.ToArray());
						
						options[i].Visible = true;
						optionlbls[i].Visible = true;
					}
					else
					{
						options[i].Visible = false;
						optionlbls[i].Visible = false;
					}
				}
			}
			else
			{
				for(int i = 0; i < MAX_OPTIONS; i++)
				{
					options[i].Visible = false;
					optionlbls[i].Visible = false;
				}
			}
		}
		
		private void actions_DoubleClick(object sender, EventArgs e)
		{
			if((actions.SelectedNode != null) && (actions.SelectedNode.Tag is LinedefActionInfo))
			{
				if(apply.Enabled) apply_Click(this, EventArgs.Empty);
			}
		}

		private void tbFilter_TextChanged(object sender, EventArgs e) 
		{
			if(!string.IsNullOrEmpty(tbFilter.Text.Trim()))
			{
				FilterActions(tbFilter.Text.ToUpperInvariant());
			} 
			else
			{
				actions.Nodes.Clear();
				CreateActionCategories(actions.SelectedNode != null ? ((LinedefActionInfo)actions.SelectedNode.Tag).Index : 0);
			}
		}

		private void tbFilter_KeyUp(object sender, KeyEventArgs e)
		{
			if(e.KeyCode == Keys.Down && actions.Nodes.Count > 0)
			{
				actions.SelectedNode = actions.Nodes[0];
				actions.Focus();
			}
		}

		private void btnClearFilter_Click(object sender, EventArgs e) 
		{
			tbFilter.Clear();
		}

		private void ActionBrowserForm_Shown(object sender, EventArgs e) 
		{
			if(tabs.SelectedTab == tabactions) tbFilter.Focus();
		}

		private void actions_MouseEnter(object sender, EventArgs e)
		{
			actions.Focus();
		}

		private void actions_KeyPress(object sender, KeyPressEventArgs e)
		{
			tbFilter.Focus();
			if(e.KeyChar == '\b')
			{
				if(!string.IsNullOrEmpty(tbFilter.Text) && tbFilter.SelectionStart > 0 && tbFilter.SelectionLength == 0)
				{
					int s = tbFilter.SelectionStart - 1;
					tbFilter.Text = tbFilter.Text.Remove(s, 1);
					tbFilter.SelectionStart = s;
				}
			}
			else
			{
				tbFilter.AppendText(e.KeyChar.ToString(CultureInfo.InvariantCulture));
			}
		}
	}
}
