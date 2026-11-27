
#region ================== Copyright (c) 2012 Pascal vd Heiden

/*
 * Copyright (c) 2012 Pascal vd Heiden, www.codeimp.com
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

#endregion

namespace CodeImp.DoomBuilder.Plugins.NodesViewer
{
	internal class ToastMessages
	{
		public static readonly string NODESVIEWER = "nodesviewer";
	}

	public class BuilderPlug : Plug
	{
		#region ================== Variables

		private static BuilderPlug me;
		
		#endregion

		#region ================== Properties
		
		public static BuilderPlug Me { get { return me; } }
		public override string Name { get { return "NodesViewer"; } }
		public override int MinimumRevision { get { return 1545; } }
		
		#endregion

		#region ================== Initialize / Dispose

		public override void OnInitialize()
		{
			base.OnInitialize();
			
			General.Actions.BindMethods(this);

			me = this;

			General.ToastManager.RegisterToast(ToastMessages.NODESVIEWER, "Nodes Viewer Mode", "Toasts related to Nodes Viewer Mode");
		}

		public override void Dispose()
		{
			General.Actions.UnbindMethods(this);
			base.Dispose();
		}

		#endregion

		#region ================== Methods


		#endregion
	}
}
