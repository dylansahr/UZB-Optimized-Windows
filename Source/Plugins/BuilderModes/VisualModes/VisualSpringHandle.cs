using System;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.VisualModes;

namespace CodeImp.DoomBuilder.BuilderModes
{
	// A visual-mode editing handle, never a map thing or serialized geometry.
	internal sealed class VisualSpringHandle : NullVisualEventReceiver, IVisualPickable
	{
		private readonly BaseVisualMode mode;
		public Thing Spring { get; private set; }
		public bool IsHeightHandle { get; private set; }
		public Vector3D Position { get; private set; }
		public override MapElement3D AsMapElement3D { get { return new Thing3D(Spring); } }

		public VisualSpringHandle(BaseVisualMode mode, Thing spring, bool height = true)
		{
			this.mode = mode;
			Spring = spring;
			IsHeightHandle = height;
		}

		public void Update(SRB2SpringTrajectoryResult trajectory)
		{
			Position = (IsHeightHandle ? trajectory.HeightTarget : trajectory.HandleTarget)
				+ new Vector3D(0.0, 0.0, trajectory.RenderZOffset);
		}

		public bool PickFastReject(Vector3D from, Vector3D to, Vector3D dir)
		{
			return BuilderPlug.Me.ShowSpringGuides && Spring != null && !Spring.IsDisposed;
		}

		public bool PickAccurate(Vector3D from, Vector3D to, Vector3D dir, ref double u_ray)
		{
			if(!PickFastReject(from, to, dir)) return false;
			Vector3D ray = to - from;
			double lengthsq = ray.GetLengthSq();
			if(lengthsq <= 0.0001) return false;
			double fraction = Vector3D.DotProduct(Position - from, ray) / lengthsq;
			if(fraction <= 0.0 || fraction >= u_ray) return false;
			double radius = Math.Max(10.0, (Position - from).GetLength() * 0.012);
			if((from + ray * fraction - Position).GetLengthSq() > radius * radius) return false;
			u_ray = fraction;
			return true;
		}

		public override void OnSelectBegin() { mode.LockTarget(); }

		public override void OnSelectEnd()
		{
			Selected = !Selected;
			if(Selected) mode.AddSelectedObject(this);
			else mode.RemoveSelectedObject(this);
			mode.UnlockTarget();
			mode.SpringHandleSelectionChanged();
		}

		public override void OnEditBegin() { mode.BeginSpringHeightDrag(this); }
		public override void OnEditEnd() { mode.EndSpringHeightDrag(); }
		public override void OnResetTextureOffset() { mode.ResetSpringScale(Spring); }
		public override void OnResetLocalTextureOffset() { mode.ResetSpringScale(Spring); }
		public override void OnChangeTargetHeight(int amount)
		{
			if(IsHeightHandle) mode.AdjustSpringHandleHeight(this, Position.z + amount, true);
		}
	}
}
