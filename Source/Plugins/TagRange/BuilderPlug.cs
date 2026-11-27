
#region ================== Copyright (c) 2010 Pascal vd Heiden

/*
 * Copyright (c) 2010 Pascal vd Heiden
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

using System.Windows.Forms;
using CodeImp.DoomBuilder.Windows;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.Plugins;
using CodeImp.DoomBuilder.Actions;
using CodeImp.DoomBuilder.BuilderModes;

#endregion

namespace CodeImp.DoomBuilder.TagRange
{
	public class BuilderPlug : Plug
	{
		private static BuilderPlug me;
		
		private ToolsForm toolsform;
		
		public static BuilderPlug Me { get { return me; } }
		
		public override void OnInitialize()
		{
			base.OnInitialize();
			
            me = this;
			
            toolsform = new ToolsForm();
			
			General.Actions.BindMethods(this);
		}
		
		public override void Dispose()
		{
			base.Dispose();
			
			General.Actions.UnbindMethods(this);
			
			if(toolsform != null)
				toolsform.Dispose();
			toolsform = null;
		}
		
		public override void OnEditEngage(EditMode oldmode, EditMode newmode)
		{
			base.OnEditEngage(oldmode, newmode);
			toolsform.UpdateButton();
		}

		[BeginAction("rangetagselection")]
		private void RangeTagSelection()
		{
			TagRangeForm f = new TagRangeForm();
			f.Setup();
			if (f.SelectionCount > 0)
			{
				if (f.ShowDialog(General.Interface) == DialogResult.OK)
				{
					if (General.Editing.Mode is BaseClassicMode mode)
					{
						mode.OnViewSelectionNumbersChanged(BuilderModes.BuilderPlug.Me.ViewSelectionNumbers);

						General.Interface.RedrawDisplay();
					}
				}
			}
			else
				General.Interface.DisplayStatus(StatusType.Warning, "This action requires a selection!");
			f.Dispose();
		}
	}
}
