#region === Copyright (c) 2010 Pascal van der Heiden ===

using System.Collections.Generic;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal class EffectThingVertexSlope : SectorEffect
	{
		private List<Thing> things;
		
		private bool slopefloor;
		
		public EffectThingVertexSlope(SectorData data, List<Thing> sourcethings, bool floor) : base(data)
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
			foreach(Sidedef sd in data.Sector.Sidedefs)
			{
				Vertex v = sd.IsFront ? sd.Line.End : sd.Line.Start;
				
				if(slopefloor)
					verts[index] = new Vector3D(v.Position.x, v.Position.y, data.Floor.plane.GetZ(v.Position));
				else
					verts[index] = new Vector3D(v.Position.x, v.Position.y, data.Ceiling.plane.GetZ(v.Position));

				if(General.Map.UDMF) 
				{
					if((slopefloor && !double.IsNaN(v.ZFloor)) || !double.IsNaN(v.ZCeiling)) 
					{
						index++;
						continue;
					}
				}
				
				foreach(Thing t in things)
				{
					if((Vector2D)t.Position == v.Position)
					{
						ThingData td = data.Mode.GetThingData(t);
						td.AddUpdateSector(data.Sector, true);
						verts[index] = t.Position;
					}
				}
				
				index++;
			}
			
			if(slopefloor)
				data.Floor.plane = new Plane(verts[0], verts[1], verts[2], true);
			else
				data.Ceiling.plane = new Plane(verts[0], verts[2], verts[1], false);
		}
	}
}
