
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
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Geometry;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	public class ResultLineMissingSides : ErrorResult
	{
		#region ================== Variables
		
		private readonly Linedef line;
		private readonly int buttons;
		private readonly Sidedef copysidedeffront;
		private readonly Sidedef copysidedefback;
		
		#endregion
		
		#region ================== Properties

		public override int Buttons { get { return buttons; } }
		public override string Button1Text { get { return "Create One Side"; } }
		public override string Button2Text { get { return "Create Both Sides"; } }
		
		#endregion
		
		#region ================== Constructor / Destructor
		
		public ResultLineMissingSides(Linedef l)
		{
			line = l;
			viewobjects.Add(l);
			hidden = l.IgnoredErrorChecks.Contains(this.GetType());
			description = "This linedef is missing front and back sidedefs." +
						  "A line must have at least a front side and optionally a back side!";
			
			buttons = 0;
			
			bool fixable = false;
			List<LinedefSide> sides = Tools.FindPotentialSectorAt(l, true);
			
			if(sides != null)
			{
				foreach(LinedefSide sd in sides)
				{
					if(sd.Front && (sd.Line.Front != null))
					{
						copysidedeffront = sd.Line.Front;
						fixable = true;
						break;
					}
					
					if(!sd.Front && (sd.Line.Back != null))
					{
						copysidedeffront = sd.Line.Back;
						fixable = true;
						break;
					}
				}
			}
			
			if(fixable)	buttons++;
			
			fixable = false;
			sides = Tools.FindPotentialSectorAt(l, false);
			if(sides != null)
			{
				foreach(LinedefSide sd in sides)
				{
					if(sd.Front && (sd.Line.Front != null))
					{
						copysidedefback = sd.Line.Front;
						fixable = true;
						break;
					}
					
					if(!sd.Front && (sd.Line.Back != null))
					{
						copysidedefback = sd.Line.Back;
						fixable = true;
						break;
					}
				}
			}
			
			if(fixable) buttons++;
			
			switch(buttons)
			{
				case 0: description += " Doom Builder could not find a solution to fix this line."; break;
				case 1: description += " Click Create One Side to rebuild a single sidedef, making this line single-sided."; break;
				case 2: description += " Click Create Both Side to rebuild both sides of the line, making this line double-sided."; break;
			}
		}
		
		#endregion
		
		#region ================== Methods

		internal override void Hide(bool hide) 
		{
			hidden = hide;
			Type t = this.GetType();
			if(hide) line.IgnoredErrorChecks.Add(t);
			else if(line.IgnoredErrorChecks.Contains(t)) line.IgnoredErrorChecks.Remove(t);
		}
		
		public override string ToString()
		{
			return "Linedef " + line.Index + " is missing both sides";
		}
		
		public override void PlotSelection(IRenderer2D renderer)
		{
			renderer.PlotLinedef(line, General.Colors.Selection);
			renderer.PlotVertex(line.Start, ColorCollection.VERTICES);
			renderer.PlotVertex(line.End, ColorCollection.VERTICES);
		}
		
		public override bool Button1Click(bool batchMode)
		{
			if(copysidedeffront != null)
			{
				if(!batchMode) General.Map.UndoRedo.CreateUndo("Create front sidedef");
				Sidedef newside = General.Map.Map.CreateSidedef(line, true, copysidedeffront.Sector);
				if(newside == null) return false;
				copysidedeffront.CopyPropertiesTo(newside);
			}
			else if(copysidedefback != null)
			{
				if(!batchMode) General.Map.UndoRedo.CreateUndo("Create front sidedef");
				Sidedef newside = General.Map.Map.CreateSidedef(line, true, copysidedefback.Sector);
				if(newside == null) return false;
				copysidedefback.CopyPropertiesTo(newside);
				line.FlipVertices();
			}
			
			line.ApplySidedFlags();
			General.Map.Map.Update();
			return true;
		}
		
		public override bool Button2Click(bool batchMode)
		{
			if(!batchMode) General.Map.UndoRedo.CreateUndo("Create sidedefs");

			Sidedef newside = General.Map.Map.CreateSidedef(line, true, copysidedeffront.Sector);
			if(newside == null) return false;
			copysidedeffront.CopyPropertiesTo(newside);
			
			newside = General.Map.Map.CreateSidedef(line, false, copysidedefback.Sector);
			if(newside == null) return false;
			copysidedefback.CopyPropertiesTo(newside);
			
			line.ApplySidedFlags();
			General.Map.Map.Update();
			return true;
		}
		
		#endregion
	}
}
