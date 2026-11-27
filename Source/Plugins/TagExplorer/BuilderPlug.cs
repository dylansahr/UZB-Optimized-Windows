using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Controls;
using CodeImp.DoomBuilder.Plugins;

namespace CodeImp.DoomBuilder.TagExplorer
{
	public sealed class BuilderPlug : Plug
	{
		private static BuilderPlug me;

		private TagExplorer tagExplorer;
		private Docker docker;

		public static BuilderPlug Me { get { return me; } }

		public override void OnInitialize() 
		{
			base.OnInitialize();

			me = this;
		}

		public override void OnMapNewEnd() 
		{
			OnMapOpenEnd();
		}

		public override void OnMapOpenEnd() 
		{
			if(tagExplorer == null) 
			{
				tagExplorer = new TagExplorer();
				docker = new Docker("tagexplorerdockerpanel", "Tag Explorer", tagExplorer);
				General.Interface.AddDocker(docker);
				tagExplorer.Setup();
			}
		}

		public override void OnMapCloseBegin() 
		{
			if(tagExplorer != null) 
			{
				tagExplorer.Terminate();
				General.Interface.RemoveDocker(docker);
				docker = null;
				tagExplorer.Dispose();
				tagExplorer = null;
			}
		}

		public override void OnPasteEnd(PasteOptions options) 
		{
			if(tagExplorer != null) tagExplorer.UpdateTreeSoon();
		}

		public override void OnUndoEnd() 
		{
			if(tagExplorer != null) tagExplorer.UpdateTreeSoon();
		}

		public override void OnRedoEnd() 
		{
			if(tagExplorer != null) tagExplorer.UpdateTreeSoon();
		}

		public override void OnEditAccept()
		{
			if(tagExplorer != null) tagExplorer.UpdateTreeSoon();
		}

		public override void OnActionEnd(Actions.Action action) 
		{
			if(tagExplorer != null && action.Name == "builder_deleteitem")
				tagExplorer.UpdateTreeSoon();
		}

		



		public bool IsDockerActive()
		{
			return General.Interface.ActiveDockerTabName == docker.Title;
		}
	}
}
