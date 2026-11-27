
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

using System.Windows.Forms;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Editing;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	[EditMode(DisplayName = "Find and Replace Mode",
			  SwitchAction = "findmode",
			  ButtonImage = "FindMode.png",
			  ButtonOrder = 100,
			  ButtonGroup = "002_tools",
			  AllowCopyPaste = false,
			  Volatile = true,
			  UseByDefault = true)]

	public sealed class FindReplaceMode : BaseClassicMode
	{
		#region ================== Constants
		
		#endregion

		#region ================== Variables

		#endregion

		#region ================== Properties

		internal bool Volatile { get { return attributes.Volatile; } set { attributes.Volatile = value; } }

		#endregion

		#region ================== Constructor / Disposer

		#endregion

		#region ================== Events

		public override void OnHelp()
		{
			General.ShowHelp("e_findreplace.html");
		}

		public override void OnCancel()
		{
			base.OnCancel();

			General.Editing.ChangeMode(General.Editing.PreviousStableMode.Name);
		}

		public override void OnEngage()
		{
			base.OnEngage();
			renderer.SetPresentation(Presentation.Standard);
			General.Map.Map.SelectionType = SelectionType.All;
			
			foreach(Linedef ld in General.Map.Map.Linedefs)
			{
				if(ld.Selected == false)
				{
					bool front, back;
					if(ld.Front != null) front = ld.Front.Sector.Selected; else front = false;
					if(ld.Back != null) back = ld.Back.Sector.Selected; else back = false;
					ld.Selected = front | back;
				}
			}
			
			BuilderPlug.Me.FindReplaceForm.Show((Form)General.Interface, this);
		}

		public override void OnDisengage()
		{
			base.OnDisengage();

			General.Interface.HideInfo();
			
			BuilderPlug.Me.FindReplaceForm.Hide();
		}

		public override void OnAccept()
		{
			General.Map.Map.SnapAllToAccuracy();

			General.Map.Map.Update();
			General.Map.IsChanged = true;

			General.Editing.ChangeMode(General.Editing.PreviousStableMode.Name);
		}

		public override void OnRedrawDisplay()
		{
			FindReplaceObject[] selection = BuilderPlug.Me.FindReplaceForm.GetSelection();

			renderer.RedrawSurface();

			if(renderer.StartPlotter(true))
			{
				renderer.PlotLinedefSet(General.Map.Map.Linedefs);
				if(BuilderPlug.Me.FindReplaceForm.Finder != null)
					BuilderPlug.Me.FindReplaceForm.Finder.PlotSelection(renderer, selection);
				renderer.PlotVerticesSet(General.Map.Map.Vertices);
				renderer.Finish();
			}

			if(renderer.StartThings(true))
			{
				renderer.RenderThingSet(General.Map.Map.Things, General.Settings.ActiveThingsAlpha);
				renderer.RenderSRB2Extras();
				if (BuilderPlug.Me.FindReplaceForm.Finder != null)
					BuilderPlug.Me.FindReplaceForm.Finder.RenderThingsSelection(renderer, selection);
				renderer.Finish();
			}
			
			if(renderer.StartOverlay(true))
			{
				if(BuilderPlug.Me.FindReplaceForm.Finder != null)
					BuilderPlug.Me.FindReplaceForm.Finder.RenderOverlaySelection(renderer, selection);
				renderer.Finish();
			}

			renderer.Present();
		}

		#endregion
	}
}
