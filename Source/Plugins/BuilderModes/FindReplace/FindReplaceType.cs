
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
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Geometry;
using System.Drawing;
using CodeImp.DoomBuilder.Editing;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal class FindReplaceType
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		protected readonly FindReplaceAttribute attribs;
		
		#endregion

		#region ================== Properties

		public FindReplaceAttribute Attributes { get { return attribs; } }
		public virtual Image BrowseImage { get { return null; } }
		public bool AllowDelete { get { return false; } }
		public virtual string UsageHint { get { return string.Empty; } }
		public virtual Presentation RenderPresentation { get { return Presentation.Standard; } }

		#endregion

		#region ================== Constructor / Destructor

		public FindReplaceType()
		{
			object[] attrs = this.GetType().GetCustomAttributes(typeof(FindReplaceAttribute), true);
			attribs = (FindReplaceAttribute)attrs[0];
		}

		#endregion

		#region ================== Methods
		
		public virtual bool DetermineVisiblity()
		{
			return true;
		}

		public virtual bool CanReplace() 
		{
			return true;
		}
		
		public virtual string Browse(string initialvalue)
		{
			return string.Empty;
		}

		public virtual string BrowseReplace(string initialvalue)
		{
			return Browse(initialvalue);
		}
		
		public virtual FindReplaceObject[] Find(string value, bool withinselection, bool replace, string replacewith, bool keepselection)
		{
			return new FindReplaceObject[0];
		}

		public override string ToString()
		{
			return attribs.DisplayName;
		}

		public virtual void ObjectSelected(FindReplaceObject[] selection)
		{
		}
		
		public virtual void PlotSelection(IRenderer2D renderer, FindReplaceObject[] selection)
		{
		}

		public virtual void RenderThingsSelection(IRenderer2D renderer, FindReplaceObject[] selection)
		{
		}

		public virtual void RenderOverlaySelection(IRenderer2D renderer, FindReplaceObject[] selection)
		{
		}
		
		public virtual void EditObjects(FindReplaceObject[] selection)
		{
		}

		public virtual void DeleteObjects(FindReplaceObject[] selection)
		{
		}
		
		public virtual void ZoomToSelection(ICollection<FindReplaceObject> selection)
		{
			List<Vector2D> points = new List<Vector2D>();
			RectangleF area = MapSet.CreateEmptyArea();
			
			foreach(FindReplaceObject o in selection) o.AddViewPoints(points);
			
			foreach(Vector2D p in points) area = MapSet.IncreaseArea(area, p);
			
			if(area.Width > area.Height)
			{
				float delta = area.Width - area.Height;
				area.Y -= delta * 0.5f;
				area.Height += delta;
			}
			else
			{
				float delta = area.Height - area.Width;
				area.X -= delta * 0.5f;
				area.Width += delta;
			}
			
			area.Inflate(100f, 100f);
			
			ClassicMode editmode = (General.Editing.Mode as ClassicMode);
			editmode.CenterOnArea(area, 0.6f);
		}
		
		#endregion
	}
}
