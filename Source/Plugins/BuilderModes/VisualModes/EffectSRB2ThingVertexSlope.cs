#region === Copyright (c) 2010 Pascal van der Heiden ===

using System.Collections.Generic;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal class EffectSRB2ThingVertexSlope : SectorEffect
	{
		private List<Thing> things;

		private bool slopefloor;

		public EffectSRB2ThingVertexSlope(SectorData data, List<Thing> sourcethings, bool floor) : base(data)
		{
			things = sourcethings;
			slopefloor = floor;

			if(data.Mode.VisualSectorExists(data.Sector))
			{
				BaseVisualSector vs = (BaseVisualSector)data.Mode.GetVisualSector(data.Sector);
				vs.UpdateSectorGeometry(true);
			}
		}

		public override void Update()
		{
			Vector3D[] verts = new Vector3D[3];
			int index = 0;
			foreach (Thing t in things)
			{
				ThingData td = data.Mode.GetThingData(t);
				td.AddUpdateSector(data.Sector, true);
				verts[index] = t.Position;
				if (t.Args[0] == 0)
				{
					t.DetermineSector(data.Mode.BlockMap);
					if (t.Sector != null)
					{
						verts[index].z += t.Sector.FloorHeight;
						if(t.Sector != data.Sector)
							data.Mode.GetSectorData(t.Sector).AddUpdateSector(data.Sector, true);
					}
				}
				index++;
				if (index > 2) break;
			}

			if (slopefloor)
				data.Floor.plane = new Plane(verts[0], verts[1], verts[2], true);
			else
				data.Ceiling.plane = new Plane(verts[0], verts[2], verts[1], false);
		}
	}
}
