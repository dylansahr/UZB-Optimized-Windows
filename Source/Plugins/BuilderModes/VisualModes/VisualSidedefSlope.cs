using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeImp.DoomBuilder.BuilderModes;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;

namespace CodeImp.DoomBuilder.VisualModes
{
	internal class VisualSidedefSlope : BaseVisualSlope
	{
		#region ================== Variables

		private readonly Sidedef sidedef;

		#endregion

		#region ================== Constants

		private const int SIZE = 8;

		#endregion

		#region ================== Properties

		public Sidedef Sidedef { get { return sidedef; } }
		public int NormalizedAngleDeg { get { return (sidedef.Line.AngleDeg >= 180) ? (sidedef.Line.AngleDeg - 180) : sidedef.Line.AngleDeg; } }
		public override MapElement3D AsMapElement3D { get => new SidedefSlope3D(Sidedef, up, Level.extrafloor?.Linedef); }

		#endregion

		#region ================== Constructor / Destructor

		public VisualSidedefSlope(BaseVisualMode mode, SectorLevel level, Sidedef sidedef, bool up) : base(mode, level, up)
		{
			this.sidedef = sidedef;
			type = VisualSlopeType.Line;

			Update();

			GC.SuppressFinalize(this);
		}

		#endregion

		#region ================== Methods

		public Vector3D GetCenterPoint()
		{
			Vector2D p = sidedef.Line.GetCenterPoint();
			return new Vector3D(p, level.plane.GetZ(p));
		}

		public override void Update()
		{
			plane = new Plane(level.plane.Normal, level.plane.Offset - 0.1f);

			if (!up)
				plane = plane.GetInverted();

			UpdatePosition();

			length = new Line3D(new Vector3D(sidedef.Line.Line.v1, plane.GetZ(sidedef.Line.Line.v1)), new Vector3D(sidedef.Line.Line.v2, plane.GetZ(sidedef.Line.Line.v2))).GetDelta().GetLength();
		}

		



		public override bool PickFastReject(Vector3D from, Vector3D to, Vector3D dir)
		{
			if (sidedef.IsDisposed || sidedef.Sector.IsDisposed)
				return false;

			RectangleF bbox = sidedef.Sector.BBox;

			if ((up && plane.Distance(from) > 0.0f) || (!up && plane.Distance(from) < 0.0f))
			{
				if (plane.GetIntersection(from, to, ref pickrayu))
				{
					if (pickrayu > 0.0f)
					{
						pickintersect = from + (to - from) * pickrayu;

						return ((pickintersect.x >= bbox.Left) && (pickintersect.x <= bbox.Right) &&
								(pickintersect.y >= bbox.Top) && (pickintersect.y <= bbox.Bottom));
					}
				}
			}

			return false;
		}

		



		public override bool PickAccurate(Vector3D from, Vector3D to, Vector3D dir, ref double u_ray)
		{
			u_ray = pickrayu;

			Sidedef sd = MapSet.NearestSidedef(sidedef.Sector.Sidedefs, pickintersect);
			if (sd == sidedef) {
				double side = sd.Line.SideOfLine(pickintersect);

				if ((side <= 0.0f && sd.IsFront) || (side > 0.0f && !sd.IsFront))
					return true;
			}

			return false;
		}

		



		public void UpdatePosition()
		{
			bool invertline = false;

			if (up)
			{
				if (level.extrafloor != null && level.type == SectorLevelType.Ceiling)
				{
					if (sidedef.IsFront)
						invertline = true;
				}
				else
				{
					if (!sidedef.IsFront)
						invertline = true;
				}
			}
			else
			{
				if (level.extrafloor != null && level.type == SectorLevelType.Floor)
				{
					if (!sidedef.IsFront)
						invertline = true;
				}
				else
				{
					if (sidedef.IsFront)
						invertline = true;
				}
			}

			if (invertline)
				SetPosition(new Line2D(sidedef.Line.End.Position, sidedef.Line.Start.Position), level.plane);
			else
				SetPosition(sidedef.Line.Line, level.plane);
		}

		





		public override VisualSlope GetSmartPivotHandle()
		{
			List<IVisualEventReceiver> selectedsectors = mode.GetSelectedObjects(true, false, false, false, false);

			if (selectedsectors.Count == 0 && BuilderPlug.Me.UseOppositeSmartPivotHandle && sidedef.Sector.Sidedefs.Count == 3)
			{
				foreach(VisualVertexSlope vvs in mode.VertexSlopeHandles[sidedef.Sector])
				{
					if (vvs.Level == level && !vvs.Vertex.Linedefs.Contains(sidedef.Line))
						return vvs;
				}
			}

			VisualSlope handle = this;
			List<VisualSidedefSlope> potentialhandles = new List<VisualSidedefSlope>();

			if (selectedsectors.Count == 0)
			{
				foreach (VisualSidedefSlope checkhandle in mode.SidedefSlopeHandles[sidedef.Sector])
				{
					if (checkhandle != this && checkhandle.Level == level)
						potentialhandles.Add(checkhandle);
				}
			}
			else
			{
				HashSet<Sector> sectors = new HashSet<Sector>();

				foreach (BaseVisualGeometrySector bvgs in selectedsectors)
					sectors.Add(bvgs.Sector.Sector);

				foreach (Sector s in sectors)
					foreach (VisualSidedefSlope checkhandle in mode.SidedefSlopeHandles[s])
					{
						if (checkhandle != this)
							foreach (BaseVisualGeometrySector bvgs in selectedsectors)
								if (bvgs.Level == checkhandle.Level)
									potentialhandles.Add(checkhandle);
					}
			}

			List<VisualSidedefSlope> anglediffsortedhandles = potentialhandles.OrderBy(h => Math.Abs(NormalizedAngleDeg - h.NormalizedAngleDeg)).ToList();

			if (anglediffsortedhandles.Count > 0)
				handle = anglediffsortedhandles.Where(h => h.NormalizedAngleDeg == anglediffsortedhandles[0].NormalizedAngleDeg).OrderByDescending(h => Math.Abs(sidedef.Line.Line.GetDistanceToLine(h.sidedef.Line.GetCenterPoint(), false))).First();

			if (handle == this)
				return null;

			return handle;
		}

		public static void ApplySlope(SectorLevel level, Plane plane, BaseVisualMode mode)
		{
			bool applytoceiling = false;
			bool reset = false;
			int height = 0;
			

			Vector2D center = new Vector2D(level.sector.BBox.X + level.sector.BBox.Width / 2,
											   level.sector.BBox.Y + level.sector.BBox.Height / 2);

			if (level.extrafloor != null)
			{
				if (level.type == SectorLevelType.Floor)
					applytoceiling = true;
			}
			else
			{
				if (level.type == SectorLevelType.Ceiling)
					applytoceiling = true;
			}

			double diff = Math.Abs(Math.Round(plane.d) - plane.d);
			if (plane.Normal.z == 1.0 && diff < 0.000000001)
			{
				reset = true;
				height = -Convert.ToInt32(plane.d);
			}

			if (applytoceiling)
			{
				if (reset)
				{
					level.sector.CeilHeight = height;
					level.sector.CeilSlope = new Vector3D();
					level.sector.CeilSlopeOffset = double.NaN;
				}
				else
				{
					Plane downplane = plane.GetInverted();
					level.sector.CeilSlope = downplane.Normal;
					level.sector.CeilSlopeOffset = downplane.Offset;
				}
			}
			else
			{
				if (reset)
				{
					level.sector.FloorHeight = height;
					level.sector.FloorSlope = new Vector3D();
					level.sector.FloorSlopeOffset = double.NaN;
				}
				else
				{
					level.sector.FloorSlope = plane.Normal;
					level.sector.FloorSlopeOffset = plane.Offset;
				}
			}

			BaseVisualSector vs;
			if (mode.VisualSectorExists(level.sector))
			{
				vs = (BaseVisualSector)mode.GetVisualSector(level.sector);
			}
			else
			{
				vs = mode.CreateBaseVisualSector(level.sector);
			}

			if (vs != null) vs.UpdateSectorGeometry(true);
		}

		



		public override Vector3D GetPivotPoint()
		{
			return new Vector3D(sidedef.Line.Line.GetCoordinatesAt(0.5), level.plane.GetZ(sidedef.Line.Line.GetCoordinatesAt(0.5)));
		}

		public List<Vector3D> GetPivotPoints()
		{
			return new List<Vector3D>()
			{
				new Vector3D(sidedef.Line.Start.Position, level.plane.GetZ(sidedef.Line.Start.Position)),
				new Vector3D(sidedef.Line.End.Position, level.plane.GetZ(sidedef.Line.End.Position))
			};
		}

		#endregion

		#region ================== Events

		public override void OnChangeTargetHeight(int amount)
		{
			VisualSlope pivothandle = null;
			List<IVisualEventReceiver> selectedsectors = mode.GetSelectedObjects(true, false, false, false, false);
			List<SectorLevel> levels = new List<SectorLevel>();

			if (selectedsectors.Count == 0)
				levels.Add(level);
			else
			{
				foreach (BaseVisualGeometrySector bvgs in selectedsectors)
					levels.Add(bvgs.Level);

				if (!levels.Contains(level))
					levels.Add(level);
			}

			foreach (KeyValuePair<Sector, List<VisualSlope>> kvp in mode.AllSlopeHandles)
			{
				foreach (VisualSlope handle in kvp.Value)
				{
					if (handle.Pivot)
					{
						pivothandle = handle;
						break;
					}
				}
			}

			if(pivothandle == this)
			{
				General.Interface.DisplayStatus(Windows.StatusType.Warning, "Slope handle to modify can't be the same as the pivot handle");
				return;
			}

			if(pivothandle == null)
				pivothandle = GetSmartPivotHandle();

			if (pivothandle == null)
				return;

			Vector3D p1 = new Vector3D(sidedef.Line.Start.Position, level.plane.GetZ(sidedef.Line.Start.Position) + amount);
			Vector3D p2 = new Vector3D(sidedef.Line.End.Position, level.plane.GetZ(sidedef.Line.End.Position) + amount);
			Vector3D p3 = pivothandle.GetPivotPoint();

			Plane plane = new Plane(p1, p2, p3, true);

			if (Math.Abs(plane.a) == 1.0 || Math.Abs(plane.b) == 1.0)
			{
				General.Interface.DisplayStatus(Windows.StatusType.Warning, "Resulting plane is completely vertical, which is impossible. Aborting");
				return;
			}

			mode.CreateUndo("Change slope");

			foreach (SectorLevel l in levels)
				ApplySlope(l, plane, mode);

			mode.SetActionResult("Changed slope.");
		}

		private static Vertex GetSharedVertex(Linedef a, Linedef b)
		{
			if (a.Start == b.Start || a.Start == b.End)
				return a.Start;
			else if (a.End == b.Start || a.End == b.End)
				return a.End;
			else
				return null;
		}

		private static double GetDirectionlessAngleDiff(double a, double b)
		{
			double d = Math.Abs(b - a);
			return d < Angle2D.PI ? d : Angle2D.PI2 - d;
		}

		public override void OnMouseMove(MouseEventArgs e)
		{
			if (mode.PaintSelectPressed && mode.PaintSelectType == this.GetType() && mode.Highlighted != this)
			{
				bool selecting;
				if (General.Interface.ShiftState ^ BuilderPlug.Me.AdditivePaintSelect)
					selecting = true;
				else if (General.Interface.CtrlState)
					selecting = false;
				else
					selecting = !selected;

				if (selecting && !selected)
				{
					var last1 = mode.LastPaintSelectedObject1 as VisualSidedefSlope;
					var last2 = mode.LastPaintSelectedObject2 as VisualSidedefSlope;

					if (last1 == null)
						return;

					if (last2 != null && GetSharedVertex(sidedef.Line, last2.sidedef.Line) != null)
					{
						double oldDiff = GetDirectionlessAngleDiff(last2.sidedef.Line.Angle, last1.sidedef.Line.Angle);
						double newDiff = GetDirectionlessAngleDiff(last2.sidedef.Line.Angle, sidedef.Line.Angle);
						if (newDiff > oldDiff)
							return;

						last1.selected = false;
						mode.RemoveSelectedObject(last1);

						last1 = mode.LastPaintSelectedObject1 as VisualSidedefSlope;
						last2 = mode.LastPaintSelectedObject2 as VisualSidedefSlope;
					}

					if (GetSharedVertex(sidedef.Line, last1.sidedef.Line) == null)
						return;

					var newSector = mode.GetSelectedObjects(false, false, false, false, true)
						.All(o => !(o is VisualSidedefSlope s && (s.sidedef.Sector == sidedef.Sector || s.sidedef.Sector == sidedef.Other?.Sector)));
					if (!newSector)
						return;

					if (Math.Abs(Angle2D.Difference(last1.Sidedef.Angle, Sidedef.Angle)) >= Angle2D.PI)
						return;

					selected = true;
					mode.AddSelectedObject(this);
				}
				else if (!selecting && selected)
				{
					selected = false;
					mode.RemoveSelectedObject(this);
				}
			}
		}

		public override void OnPaintSelectBegin()
		{
			mode.PaintSelectType = this.GetType();

			if (General.Interface.ShiftState ^ BuilderPlug.Me.AdditivePaintSelect)
			{
				if (!selected)
				{
					selected = true;
					mode.AddSelectedObject(this);
				}
			}
			else if (General.Interface.CtrlState)
			{
				if (selected)
				{
					selected = false;
					mode.RemoveSelectedObject(this);
				}
			}
			else
			{
				if (selected)
					mode.RemoveSelectedObject(this);
				else
					mode.AddSelectedObject(this);

				selected = !selected;
			}
		}

		#endregion
	}
}
