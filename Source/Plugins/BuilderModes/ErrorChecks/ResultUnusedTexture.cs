#region ================== Namespaces

using System;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	public class ResultUnusedTexture : ErrorResult
	{
		#region ================== Variables
		
		private readonly Sidedef side;
		private readonly SidedefPart part;
		
		#endregion
		
		#region ================== Properties

		public override int Buttons { get { return 1; } }
		public override string Button1Text { get { return "Remove Texture"; } }
		internal bool IsMiddleTexture { get { return part == SidedefPart.Middle; } }
		
		#endregion
		
		#region ================== Constructor / Destructor
		
		public ResultUnusedTexture(Sidedef sd, SidedefPart part)
		{
			this.side = sd;
			this.part = part;
			this.viewobjects.Add(sd);
			this.hidden = sd.IgnoredErrorChecks.Contains(this.GetType());
			this.description = part == SidedefPart.Middle
				? "This middle texture has no visible opening along the wall. Remove Texture keeps its offsets and scale."
				: "Map Analysis found no use for this upper or lower texture in the current geometry. Remove Texture also clears the offsets and scale for that part in UDMF maps.";
		}
		
		#endregion
		
		#region ================== Methods

		internal override void Hide(bool hide) 
		{
			hidden = hide;
			Type t = this.GetType();
			if(hide) side.IgnoredErrorChecks.Add(t);
			else if(side.IgnoredErrorChecks.Contains(t)) side.IgnoredErrorChecks.Remove(t);
		}
		
		public override string ToString()
		{
			switch(part)
			{
				case SidedefPart.Upper:
					return "Sidedef " + side.Index + " has unused upper texture \"" + side.HighTexture + "\"";
					
				case SidedefPart.Middle:
					return "Sidedef " + side.Index + " has unused middle texture \"" + side.MiddleTexture + "\"";
					
				case SidedefPart.Lower:
					return "Sidedef " + side.Index + " has unused lower texture \"" + side.LowTexture + "\"";
					
				default:
					return "ERROR";
			}
		}
		
		public override void PlotSelection(IRenderer2D renderer)
		{
			renderer.PlotLinedef(side.Line, General.Colors.Selection);
			renderer.PlotVertex(side.Line.Start, ColorCollection.VERTICES);
			renderer.PlotVertex(side.Line.End, ColorCollection.VERTICES);
		}
		
		internal bool CanRemoveMiddleTexture(SRB2TextureUsage usage)
		{
			return !side.IsDisposed && side.LongMiddleTexture != MapSet.EmptyLongName && usage.IsUnusedMiddleTexture(side);
		}

		public override bool Button1Click(bool batchMode)
		{
			if(side.IsDisposed) return false;
			if(!batchMode) General.Map.UndoRedo.CreateUndo("Remove unused texture");
			if(General.Map.UDMF && !IsMiddleTexture) side.Fields.BeforeFieldsChange();

			switch(part)
			{
				case SidedefPart.Upper: 
					side.SetTextureHigh("-");
					if(General.Map.UDMF) UniFields.RemoveFields(side.Fields, new[] { "scalex_top", "scaley_top", "offsetx_top", "offsety_top" }); 
					break;

				case SidedefPart.Middle:
					side.SetTextureMid("-");
					break;

				case SidedefPart.Lower:
					side.SetTextureLow("-");
					if(General.Map.UDMF) UniFields.RemoveFields(side.Fields, new[] { "scalex_bottom", "scaley_bottom", "offsetx_bottom", "offsety_bottom" }); 
					break;
			}
			
			return true;
		}
		
		#endregion
	}
}
