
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

using System.Collections.Generic;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Editing;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	[EditMode(DisplayName = "Map Analysis Mode",
			  SwitchAction = "errorcheckmode",
			  ButtonImage = "MapAnalysisMode.png",
			  ButtonOrder = 200,
			  ButtonGroup = "002_tools",
			  AllowCopyPaste = false,
			  Volatile = true,
			  UseByDefault = true)]

	public sealed class ErrorCheckMode : BaseClassicMode
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		#endregion

		#region ================== Properties

		#endregion

		#region ================== Constructor / Disposer

		#endregion

		#region ================== Events

		public override void OnHelp()
		{
			General.ShowHelp("e_mapanalysis.html");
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

			General.Map.Map.ClearAllMarks(false);
			General.Map.Map.MarkAllSelectedGeometry(true, false, false, false, false);
			General.Map.Map.ClearAllSelected();
			General.Map.Map.SelectionType = SelectionType.All;
			
			BuilderPlug.Me.ErrorCheckForm.Show((Form)General.Interface);
		}

		public override void OnDisengage()
		{
			base.OnDisengage();

			General.Interface.HideInfo();
			
			General.Map.Map.SelectMarkedGeometry(true, true);
			General.Map.Map.ClearAllMarks(false);
			
			BuilderPlug.Me.ErrorCheckForm.CloseWindow();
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
			List<ErrorResult> selection = BuilderPlug.Me.ErrorCheckForm.SelectedResults;
			
			renderer.RedrawSurface();
			
			if(renderer.StartPlotter(true))
			{
				renderer.PlotLinedefSet(General.Map.Map.Linedefs);
				renderer.PlotVerticesSet(General.Map.Map.Vertices);
				foreach(ErrorResult result in selection) result.PlotSelection(renderer);
				renderer.Finish();
			}
			
			if(renderer.StartThings(true))
			{
				renderer.RenderThingSet(General.Map.Map.Things, General.Settings.ActiveThingsAlpha);
				renderer.RenderSRB2Extras();
				renderer.Finish();
			}
			
			if(renderer.StartOverlay(true))
			{
				foreach(ErrorResult result in selection) result.RenderOverlaySelection(renderer);
				renderer.Finish();
			}
			
			renderer.Present();
		}

		#endregion
	}
}
