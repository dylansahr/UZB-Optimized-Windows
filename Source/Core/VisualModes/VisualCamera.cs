#region ================== Namespaces

using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;

#endregion

namespace CodeImp.DoomBuilder.VisualModes
{
	/// <summary>
	/// This class provides the camera in Visual Mode
	/// </summary>
	public class VisualCamera
	{
		#region ================== Constants

		public const double ANGLE_FROM_MOUSE = 0.0001;
		public const double MAX_ANGLEZ_LOW = 91.0 / Angle2D.PIDEG;
		public const double MAX_ANGLEZ_HIGH = (360.0 - 91.0) / Angle2D.PIDEG;
		public const double THING_Z_OFFSET = 41.0;
		
		#endregion

		#region ================== Variables

		private Vector3D position;
		private Vector3D target;
		private Vector3D movemultiplier;
		private double anglexy, anglez;
		private Sector sector;
		private double gravity = 1.0;
		
		#endregion

		#region ================== Properties

		public Vector3D Position { get { return position; } set { position = value; } }
		public Vector3D Target { get { return target; } }
		public double AngleXY { get { return anglexy; } set { anglexy = value; } }
		public double AngleZ { get { return anglez; } set { anglez = value; } }
		public Sector Sector { get { return sector; } internal set { sector = value; UpdateGravity(); } }
		public Vector3D MoveMultiplier { get { return movemultiplier; } set { movemultiplier = value; } }
		public double Gravity { get { return gravity; } }
		
		#endregion

		#region ================== Constructor / Destructor

		public VisualCamera()
		{
			movemultiplier = new Vector3D(1.0, 1.0, 1.0);
			anglexy = 0.0;
			anglez = Angle2D.PI;
			sector = null;
			
			PositionAtThing();
		}
		
		#endregion

		#region ================== Methods

		internal void ProcessMouseInput(Vector2D delta)
		{
			anglexy -= delta.x * ANGLE_FROM_MOUSE;
			if(General.Settings.InvertYAxis)
				anglez -= delta.y * ANGLE_FROM_MOUSE;
			else
				anglez += delta.y * ANGLE_FROM_MOUSE;

			anglexy = Angle2D.Normalized(anglexy);
			anglez = Angle2D.Normalized(anglez);

			if(anglez < MAX_ANGLEZ_LOW) anglez = MAX_ANGLEZ_LOW;
			if(anglez > MAX_ANGLEZ_HIGH) anglez = MAX_ANGLEZ_HIGH;
		}

		internal void ProcessMovement(Vector3D deltavec)
		{
			Vector3D camvec = Vector3D.FromAngleXYZ(anglexy, anglez) * 100.0;

			position += deltavec;
			
			target = position + camvec;
		}

		public virtual bool PositionAtThing()
		{
			if(General.Settings.GZSynchCameras) return true;
			Thing modething = null;

			foreach(Thing t in General.Map.Map.Things)
			{
				if(t.Type == General.Map.Config.Start3DModeThingType)
				{
					modething = t;
					break;
				}
			}

			if(modething != null)
			{
				modething.DetermineSector();
				double z = modething.Position.z;
				if(modething.Sector != null) z += modething.Sector.FloorHeight;
				
				Vector3D wantedposition = new Vector3D(modething.Position.x, modething.Position.y, z + THING_Z_OFFSET);
				Vector3D delta = position - wantedposition;
				if(delta.GetLength() > 1.0f) position = wantedposition;

				double wantedanglexy = modething.Angle + Angle2D.PI;
				if(anglexy != wantedanglexy)
				{
					anglexy = wantedanglexy;
					anglez = Angle2D.PI;
				}
				return true;
			}

			return false;
		}
		
		public virtual bool ApplyToThing()
		{
			if(General.Settings.GZSynchCameras) return true;
			Thing modething = null;
			
			foreach(Thing t in General.Map.Map.Things)
			{
				if(t.Type == General.Map.Config.Start3DModeThingType)
				{
					modething = t;
					break;
				}
			}

			if(modething != null)
			{
				int z = (int)position.z;
				if(sector != null) z -= sector.FloorHeight;

				modething.Move((int)position.x, (int)position.y, z - THING_Z_OFFSET);
				modething.Rotate(anglexy - Angle2D.PI);
				return true;
			}

			return false;
		}

		private void UpdateGravity() 
		{
			if(!General.Map.UDMF || sector == null) return;
			gravity = sector.Fields.GetValue("gravity", 1.0);
		}
		
		#endregion
	}
}
