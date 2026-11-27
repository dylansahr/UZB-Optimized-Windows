#region ================== Namespaces

using System;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	public class ResultUnknownThingAction : ErrorResult
	{
		#region ================== Variables

		private readonly Thing thing;

		#endregion

		#region ================== Properties

		public override int Buttons { get { return 2; } }
		public override string Button1Text { get { return "Remove Action"; } }
		public override string Button2Text { get { return "Browse Action..."; } }
		
		#endregion
		
		#region ================== Constructor / Destructor
		
		public ResultUnknownThingAction(Thing t)
		{
			thing = t;
			viewobjects.Add(t);
			hidden = t.IgnoredErrorChecks.Contains(this.GetType());
			description = "This thing uses unknown action. This can potentially cause gameplay issues.";
		}
		
		#endregion
		
		#region ================== Methods

		internal override void Hide(bool hide)
		{
			hidden = hide;
			Type t = this.GetType();
			if(hide) thing.IgnoredErrorChecks.Add(t);
			else if(thing.IgnoredErrorChecks.Contains(t)) thing.IgnoredErrorChecks.Remove(t);
		}
		
		public override string ToString()
		{
			return "Thing " + thing.Index + " uses unknown action " + thing.Action;
		}

		public override void RenderOverlaySelection(IRenderer2D renderer)
		{
			renderer.RenderThing(thing, General.Colors.Selection, General.Settings.ActiveThingsAlpha);
		}

		public override bool Button1Click(bool batchmode)
		{
			if(!batchmode) General.Map.UndoRedo.CreateUndo("Unknown thing action removal");
			thing.Action = 0;
			General.Map.Map.Update();
			return true;
		}

		public override bool Button2Click(bool batchmode)
		{
			if(!batchmode) General.Map.UndoRedo.CreateUndo("Unknown thing action correction");
			thing.Action = General.Interface.BrowseLinedefActions(BuilderPlug.Me.ErrorCheckForm, thing.Action);
			General.Map.Map.Update();
			return true;
		}
		
		#endregion
	}
}
