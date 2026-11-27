#region ================== Namespaces

using System;
using System.Collections.Generic;
using System.Drawing;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.VisualModes;
using CodeImp.DoomBuilder.Windows;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	#region ================== Structs

	internal class SortedVisualSide
	{
		internal readonly BaseVisualGeometrySidedef Side;
		internal readonly Vector2D Start;
		internal readonly Vector2D End;
		internal Rectangle Bounds;
		internal Rectangle GlobalBounds;
		internal readonly Dictionary<SortedVisualSide, bool> NextSides;
		internal readonly Dictionary<SortedVisualSide, bool> PreviousSides;
		internal readonly int Index;
		internal int GroupIndex = -1;
		private static int index;

		private readonly double OffsetX;
		private readonly double OffsetY;
		private readonly double ControlSideOffsetX;
		private readonly double ControlSideOffsetY;
		private readonly double ScaleX;
		private readonly double ScaleY;

		internal SortedVisualSide(BaseVisualGeometrySidedef side)
		{
			Side = side;
			Bounds = BuilderModesTools.GetSidedefPartSize(side);
			Index = index++;

			if(side.Sidedef.Line.Front == side.Sidedef)
			{
				Start = side.Sidedef.Line.Start.Position;
				End = side.Sidedef.Line.End.Position;
			}
			else
			{
				Start = side.Sidedef.Line.End.Position;
				End = side.Sidedef.Line.Start.Position;
			}

			switch(side.GeometryType)
			{
				case VisualGeometryType.WALL_UPPER:
					OffsetX = UniFields.GetFloat(side.Sidedef.Fields, "offsetx_top");
					OffsetY = UniFields.GetFloat(side.Sidedef.Fields, "offsety_top");
					ScaleX = UniFields.GetFloat(side.Sidedef.Fields, "scalex_top", 1.0f);
					ScaleY = UniFields.GetFloat(side.Sidedef.Fields, "scaley_top", 1.0f);
					break;

				case VisualGeometryType.WALL_MIDDLE:
					OffsetX = UniFields.GetFloat(side.Sidedef.Fields, "offsetx_mid");
					OffsetY = UniFields.GetFloat(side.Sidedef.Fields, "offsety_mid");
					ScaleX = UniFields.GetFloat(side.Sidedef.Fields, "scalex_mid", 1.0f);
					ScaleY = UniFields.GetFloat(side.Sidedef.Fields, "scaley_mid", 1.0f);
					break;

				case VisualGeometryType.WALL_MIDDLE_3D:
					Sidedef cs = side.GetControlLinedef().Front;
					ControlSideOffsetX = cs.OffsetX + UniFields.GetFloat(cs.Fields, "offsetx_mid");
					OffsetX = UniFields.GetFloat(side.Sidedef.Fields, "offsetx_mid");
					ControlSideOffsetY = cs.OffsetY + UniFields.GetFloat(cs.Fields, "offsety_mid");
					OffsetY = UniFields.GetFloat(side.Sidedef.Fields, "offsety_mid");
					ScaleX = UniFields.GetFloat(cs.Fields, "scalex_mid", 1.0f);
					ScaleY = UniFields.GetFloat(cs.Fields, "scaley_mid", 1.0f);
					break;

				case VisualGeometryType.WALL_LOWER:
					OffsetX = UniFields.GetFloat(side.Sidedef.Fields, "offsetx_bottom");
					OffsetY = UniFields.GetFloat(side.Sidedef.Fields, "offsety_bottom");
					ScaleX = UniFields.GetFloat(side.Sidedef.Fields, "scalex_bottom", 1.0f);
					ScaleY = UniFields.GetFloat(side.Sidedef.Fields, "scaley_bottom", 1.0f);
					break;
			}

			NextSides = new Dictionary<SortedVisualSide, bool>();
			PreviousSides = new Dictionary<SortedVisualSide, bool>();
		}

		internal void OnTextureFit(FitTextureOptions options)
		{
			options.Bounds = Bounds;
			options.GlobalBounds = GlobalBounds;
			options.InitialOffsetX = OffsetX;
			options.InitialOffsetY = OffsetY;
			options.ControlSideOffsetX = ControlSideOffsetX;
			options.ControlSideOffsetY = ControlSideOffsetY;
			options.InitialScaleX = ScaleX;
			options.InitialScaleY = ScaleY;

			Side.OnTextureFit(options);
		}
	}

	#endregion

	internal static class BuilderModesTools
	{
		#region ================== Sidedef

		internal static Rectangle GetSidedefPartSize(BaseVisualGeometrySidedef side)
		{
			if(side == null || side.Sidedef == null || side.Sidedef.Line == null || side.Vertices == null)
				return Rectangle.Empty;

			float miny = float.MaxValue;
			float maxy = float.MinValue;
			bool hasvertices = false;

			foreach(WorldVertex v in side.Vertices)
			{
				hasvertices = true;
				if(v.z < miny) miny = v.z;
				else if(v.z > maxy) maxy = v.z;
			}
			if(!hasvertices) return Rectangle.Empty;

			return new Rectangle(0, (int)Math.Round(-maxy), Math.Max(1, (int)Math.Round(side.Sidedef.Line.Length)), (int)Math.Round(maxy - miny));
		}

		public static Rectangle GetSidedefPartSize(Sidedef side, VisualGeometryType type) 
		{
			if(side == null || side.Line == null || side.Sector == null) return Rectangle.Empty;
			Rectangle rect = new Rectangle(0, 0, Math.Max(1, (int)Math.Round(side.Line.Length)), 0);

			switch(type) 
			{
				case VisualGeometryType.WALL_LOWER:
					if(side.Other != null && side.Other.Sector != null && side.LowRequired())
					{
						rect.Y = -side.Other.Sector.FloorHeight;
						rect.Height = side.GetLowHeight();
					}
					break;

				case VisualGeometryType.WALL_UPPER:
					if(side.HighRequired()) 
					{
						rect.Y = -side.Sector.CeilHeight;
						rect.Height = side.GetHighHeight();
					} 
					break;

				case VisualGeometryType.WALL_MIDDLE:
					if(side.MiddleRequired())
					{
						rect.Y = -side.Sector.CeilHeight;
					}
					else if(side.Other != null && side.Other.Sector != null)
					{
						rect.Y = -Math.Min(side.Sector.CeilHeight, side.Other.Sector.CeilHeight);
					}
					rect.Height = side.GetMiddleHeight();
					break;

				default:
					throw new NotImplementedException("GetSidedefPartSize: got unsupported geometry type: \"" + type + "\"");
			}

			return rect;
		}

		public static List<SortedVisualSide> SortVisualSides(IEnumerable<BaseVisualGeometrySidedef> tosort)
		{
			List<SortedVisualSide> result = new List<SortedVisualSide>();

			Dictionary<long, List<BaseVisualGeometrySidedef>> sidesbytexture = new Dictionary<long, List<BaseVisualGeometrySidedef>>();
			foreach(BaseVisualGeometrySidedef side in tosort)
			{
				if(side == null || side.Sidedef == null || side.Sidedef.Line == null || side.Triangles == 0) continue;
				long texturelong;
				if(side is VisualLower) texturelong = side.Sidedef.LongLowTexture;
				else if(side is VisualUpper) texturelong = side.Sidedef.LongHighTexture;
				else if(side is VisualMiddle3D)
				{
					Linedef controlline = side.GetControlLinedef();
					if(controlline == null || controlline.Front == null) continue;
					texturelong = controlline.Front.LongMiddleTexture;
				}
				else texturelong = side.Sidedef.LongMiddleTexture;

				if(texturelong == MapSet.EmptyLongName) continue;

				if(!sidesbytexture.ContainsKey(texturelong)) sidesbytexture.Add(texturelong, new List<BaseVisualGeometrySidedef>());
				sidesbytexture[texturelong].Add(side);
			}

			foreach(KeyValuePair<long, List<BaseVisualGeometrySidedef>> pair in sidesbytexture)
			{
				Dictionary<int, List<SortedVisualSide>> strips = ConnectSides(pair.Value);

				foreach(List<SortedVisualSide> group in strips.Values) 
				{
					int minx = int.MaxValue;
					int maxx = int.MinValue;
					int miny = int.MaxValue;
					int maxy = int.MinValue;

					foreach(SortedVisualSide side in group) 
					{
						if(side.Bounds.X < minx) minx = side.Bounds.X;
						if(side.Bounds.X + side.Bounds.Width > maxx) maxx = side.Bounds.X + side.Bounds.Width;
						if(side.Bounds.Y < miny) miny = side.Bounds.Y;
						if(side.Bounds.Y + side.Bounds.Height > maxy) maxy = side.Bounds.Y + side.Bounds.Height;
					}

					Rectangle bounds = new Rectangle(minx, miny, maxx - minx, maxy - miny);

					int offsety = bounds.Y;
					bounds.Y = 0;

					foreach(SortedVisualSide side in group) 
					{
						side.Bounds.Y -= offsety;
						side.GlobalBounds = bounds;
					}

					result.AddRange(group);
				}
			}

			return result;
		}

		internal static double AdjustTextureScale(double current, int increment)
		{
			const double finestep = 0.01;
			if(double.IsNaN(current) || double.IsInfinity(current)) current = 1.0;

			double result = current;
			switch(Math.Abs(increment))
			{
				case 1:
					result = Math.Round(current + Math.Sign(increment) * finestep, 4);
					if(current > 0.0 && result <= 0.0) result = finestep;
					else if(current < 0.0 && result >= 0.0) result = -finestep;
					else if(current == 0.0) result = Math.Sign(increment) * finestep;
					break;

				case 2:
					result = (increment < 0 ? current / 2.0 : current * 2.0);
					break;

				case 3:
					result = -current;
					break;
			}

			if(double.IsNaN(result) || double.IsInfinity(result)) return current;
			if(Math.Abs(result) < finestep) result = (result < 0.0 ? -finestep : finestep);
			return Math.Round(result, 4);
		}

		private static Dictionary<int, List<SortedVisualSide>> ConnectSides(List<BaseVisualGeometrySidedef> allsides)
		{
			Dictionary<int, List<SortedVisualSide>> result = new Dictionary<int, List<SortedVisualSide>>();
			List<SortedVisualSide> sides = new List<SortedVisualSide>(allsides.Count);
			int groupindex = 0;

			foreach(BaseVisualGeometrySidedef side in allsides)
			{
				sides.Add(new SortedVisualSide(side));
			}

			foreach(SortedVisualSide curside in sides)
			{
				if(curside.GroupIndex == -1) curside.GroupIndex = groupindex++;
				
				foreach(SortedVisualSide nextside in sides) 
				{
					if(curside.Index == nextside.Index) continue;
					if(nextside.Start == curside.End && nextside.End != curside.Start) 
					{
						if(!nextside.PreviousSides.ContainsKey(curside)) 
						{
							nextside.PreviousSides.Add(curside, false);
							nextside.GroupIndex = curside.GroupIndex;
						}
						if(!curside.NextSides.ContainsKey(nextside)) 
						{
							curside.NextSides.Add(nextside, false);
							nextside.GroupIndex = curside.GroupIndex;
						}
					}
				}

				foreach(SortedVisualSide prevside in sides) 
				{
					if(curside.Index == prevside.Index) continue;
					if(prevside.End == curside.Start && prevside.Start != curside.End) 
					{
						if(!prevside.NextSides.ContainsKey(curside)) 
						{
							prevside.NextSides.Add(curside, false);
							prevside.GroupIndex = curside.GroupIndex;
						}
						if(!curside.PreviousSides.ContainsKey(prevside)) 
						{
							curside.PreviousSides.Add(prevside, false);
							prevside.GroupIndex = curside.GroupIndex;
						}
					}
				}

				if(!result.ContainsKey(curside.GroupIndex)) result.Add(curside.GroupIndex, new List<SortedVisualSide>());
				result[curside.GroupIndex].Add(curside);
			}

			foreach(KeyValuePair<int, List<SortedVisualSide>> pair in result) 
			{
				SortedVisualSide start = pair.Value[0];
				foreach(SortedVisualSide side in pair.Value) 
				{
					if(side.PreviousSides.Count == 0) {
						start = side;
						break;
					}
				}

				ApplyHorizontalOffset(start, null, true, new Dictionary<int, bool>());
			}

			return result;
		}

		private static void ApplyHorizontalOffset(SortedVisualSide side, SortedVisualSide prevside, bool forward, Dictionary<int, bool> processed) 
		{
			if(!processed.ContainsKey(side.Index))
			{
				if(prevside != null)
				{
					if(forward)
						side.Bounds.X = prevside.Bounds.X + (int)Math.Round(prevside.Side.Sidedef.Line.Length);
					else
						side.Bounds.X = prevside.Bounds.X - (int)Math.Round(side.Side.Sidedef.Line.Length);
				}

				processed.Add(side.Index, false);
			}

			foreach(KeyValuePair<SortedVisualSide, bool> pair in side.NextSides)
			{
				if(!processed.ContainsKey(pair.Key.Index))
					ApplyHorizontalOffset(pair.Key, side, true, processed);
			}

			foreach(KeyValuePair<SortedVisualSide, bool> pair in side.PreviousSides) 
			{
				if(!processed.ContainsKey(pair.Key.Index)) 
					ApplyHorizontalOffset(pair.Key, side, false, processed);
			}
		}

		#endregion

		#region ================== Things

		internal static double GetHigherThingZ(BaseVisualMode mode, SectorData sd, VisualThing thing)
		{
			Vector3D pos = thing.Thing.Position;
			double thingheight = thing.Thing.Height;
			bool absolute = thing.Info.AbsoluteZ || thing.Thing.AbsoluteZ;
			bool hangs = thing.Thing.IsFlipped;
			
			if(absolute && hangs)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Sorry, can't have both 'absolute' and 'hangs' flags...");
				return pos.z;
			}

			IEnumerable<Thing> intersectingthings = GetIntersectingThings(mode, thing.Thing);

			double fz = (absolute ? 0 : sd.Floor.plane.GetZ(pos));
			double cz = sd.Ceiling.plane.GetZ(pos);
			
			if(hangs)
			{
				Vector3D floorpos = new Vector3D(pos, (cz - fz) - pos.z - thingheight);
				double highertingz = GetNextHigherThingZ(mode, intersectingthings, floorpos.z, thingheight);
				double higherfloorz = double.MinValue;

				if(sd.LightLevels.Count > 2)
				{
					foreach(SectorLevel level in sd.LightLevels)
					{
						if(level.type == SectorLevelType.Light || level.type == SectorLevelType.Glow) continue;
						double z = level.plane.GetZ(floorpos) - fz;
						if(level.type == SectorLevelType.Ceiling) z -= thingheight;
						if(z > floorpos.z)
						{
							higherfloorz = z;
							break;
						}
					}
				}

				if(higherfloorz != float.MinValue && highertingz != float.MaxValue)
				{
					return cz - fz - Math.Max(Math.Min(higherfloorz, highertingz), 0) - thingheight; 
				}
				
				if(higherfloorz != float.MinValue)
				{
					return Math.Max(cz - fz - higherfloorz - thingheight, 0); 
				}
				
				if(highertingz != float.MaxValue)
				{
					return Math.Max(cz - fz - highertingz - thingheight, 0); 
				}

				return 0;
			}
			else
			{
				double highertingz = GetNextHigherThingZ(mode, intersectingthings, (absolute ? pos.z - fz : pos.z), thingheight);
				double higherfloorz = double.MinValue;
				
				if(sd.LightLevels.Count > 2)
				{
					foreach(SectorLevel level in sd.LightLevels)
					{
						if(level.type == SectorLevelType.Light || level.type == SectorLevelType.Glow) continue;
						double z = level.plane.GetZ(pos) - fz;
						if(level.type == SectorLevelType.Ceiling) z -= thingheight;
						if(z > pos.z)
						{
							higherfloorz = z;
							break;
						}
					}
				}

				double floorz = sd.Floor.plane.GetZ(pos);
				double ceilpos = cz - floorz - thingheight;
				
				if(higherfloorz != double.MinValue && highertingz != double.MaxValue) ceilpos = Math.Min(ceilpos, Math.Min(higherfloorz, highertingz));
				if(higherfloorz != double.MinValue) ceilpos = Math.Min(ceilpos, higherfloorz);
				if(highertingz != double.MaxValue) ceilpos = Math.Min(ceilpos, highertingz);
				
				return (absolute ? ceilpos + floorz : ceilpos);
			}
		}

		internal static double GetLowerThingZ(BaseVisualMode mode, SectorData sd, VisualThing thing) 
		{
			Vector3D pos = thing.Thing.Position;
			double thingheight = thing.Thing.Height;
			bool absolute = thing.Info.AbsoluteZ || thing.Thing.AbsoluteZ; ;
			bool hangs = thing.Thing.IsFlipped;
			
			if(absolute && hangs)
			{
				General.Interface.DisplayStatus(StatusType.Warning, "Sorry, can't have both 'absolute' and 'hangs' flags...");
				return pos.z;
			}

			IEnumerable<Thing> intersectingthings = GetIntersectingThings(mode, thing.Thing);

			double fz = (absolute ? 0 : sd.Floor.plane.GetZ(pos));
			double cz = sd.Ceiling.plane.GetZ(pos);

			if(hangs) 
			{
				Vector3D floorpos = new Vector3D(pos, (cz - fz) - pos.z - thingheight);
				double lowertingz = GetNextLowerThingZ(mode, intersectingthings, floorpos.z, thingheight);
				double lowerfloorz = double.MaxValue;

				if(sd.LightLevels.Count > 2)
				{
					for(int i = sd.LightLevels.Count - 1; i > -1; i--)
					{
						SectorLevel level = sd.LightLevels[i];
						if(level.type == SectorLevelType.Light || level.type == SectorLevelType.Glow) continue;
						double z = level.plane.GetZ(floorpos) - fz;
						if(level.type == SectorLevelType.Ceiling) z -= thingheight;
						if(z < floorpos.z)
						{
							lowerfloorz = z;
							break;
						}
					}
				}

				double floorz = cz - fz;

				if(lowerfloorz != double.MaxValue && lowertingz != double.MinValue)
				{
					return cz - fz - Math.Min(Math.Max(lowerfloorz, lowertingz), floorz) - thingheight;
				}

				if(lowerfloorz != float.MaxValue)
				{
					return cz - fz - Math.Min(lowerfloorz, floorz) - thingheight;
				}

				if(lowertingz != float.MinValue)
				{
					return cz - fz - Math.Min(lowertingz, floorz) - thingheight;
				}

				return floorz - thingheight;
			} 
			else 
			{
				double lowertingz = GetNextLowerThingZ(mode, intersectingthings, (absolute ? pos.z - fz : pos.z), thingheight);
				double lowerfloorz = double.MaxValue;
				
				if(sd.LightLevels.Count > 2)
				{
					for(int i = sd.LightLevels.Count - 1; i > -1; i--)
					{
						SectorLevel level = sd.LightLevels[i];
						if(level.type == SectorLevelType.Light || level.type == SectorLevelType.Glow) continue;
						double z = level.plane.GetZ(pos) - fz;
						if(level.type == SectorLevelType.Ceiling) z -= thingheight;
						if(z < pos.z)
						{
							lowerfloorz = z;
							break;
						}
					}
				}

				double floorz = sd.Floor.plane.GetZ(pos);
				double floorpos = 0;

				if(lowerfloorz != double.MaxValue && lowertingz != double.MinValue) floorpos = Math.Max(Math.Max(lowerfloorz, lowertingz), floorz);
				if(lowerfloorz != double.MaxValue) floorpos = Math.Max(lowerfloorz, floorz);
				if(lowertingz != double.MinValue) floorpos = Math.Max(lowertingz, floorz);

				return (absolute ? floorpos + floorz : floorpos);
			}
		}

		private static double GetNextHigherThingZ(BaseVisualMode mode, IEnumerable<Thing> things, double thingz, double thingheight)
		{
			double higherthingz = double.MaxValue;
			foreach(Thing t in things)
			{
				double neighbourz = GetAlignedThingZ(mode, t, thingheight);
				if(neighbourz > thingz && neighbourz < higherthingz) higherthingz = neighbourz;
			}
			return higherthingz;
		}

		private static double GetNextLowerThingZ(BaseVisualMode mode, IEnumerable<Thing> things, double thingz, double thingheight)
		{
			double lowerthingz = double.MinValue;
			foreach(Thing t in things)
			{
				double neighbourz = GetAlignedThingZ(mode, t, thingheight);
				if(neighbourz < thingz && neighbourz > lowerthingz) lowerthingz = neighbourz;
			}

			return lowerthingz;
		}

		private static double GetAlignedThingZ(BaseVisualMode mode, Thing t, double targtthingheight)
		{
			ThingTypeInfo info = General.Map.Data.GetThingInfoEx(t.Type);
			if(info != null)
			{
				if(info.AbsoluteZ && t.IsFlipped) return t.Position.z;
				if(info.AbsoluteZ || t.AbsoluteZ)
				{
					SectorData nsd = mode.GetSectorData(t.Sector);
					return t.Position.z - nsd.Floor.plane.GetZ(t.Position) + t.Height;
				}

				if(t.IsFlipped)
				{
					SectorData nsd = mode.GetSectorData(t.Sector);
					return (nsd.Ceiling.plane.GetZ(t.Position) - nsd.Floor.plane.GetZ(t.Position)) - t.Position.z - t.Height - targtthingheight;
				}
			}

			return t.Position.z + t.Height;
		}

		private static IEnumerable<Thing> GetIntersectingThings(VisualMode mode, Thing thing)
		{
			List<Thing> neighbours = new List<Thing>();
			RectangleF bbox = new RectangleF((float)(thing.Position.x - thing.Size), (float)(thing.Position.y - thing.Size), (float)(thing.Size * 2), (float)(thing.Size * 2));
            foreach (var block in mode.BlockMap.GetBlocks(bbox))
            {
                neighbours.AddRange(block.Things);
            }

			List<Thing> intersectingthings = new List<Thing>();
			
			foreach(Thing t in neighbours)
			{
				if(t != thing && t.Sector != null && bbox.IntersectsWith(new RectangleF((float)(t.Position.x - t.Size), (float)(t.Position.y - t.Size), (float)(t.Size * 2), (float)(t.Size * 2))))
					intersectingthings.Add(t);
			}

			return intersectingthings;
		} 

		#endregion

		#region ================== Sectors

		internal static IEnumerable<Sector> GetSectorsAround(BaseVisualMode mode, IEnumerable<Sector> selected)
		{
			HashSet<int> processedsectors = new HashSet<int>();
			HashSet<Vertex> verts = new HashSet<Vertex>();
			List<Sector> result = new List<Sector>();

			foreach(Sector s in selected)
			{
				processedsectors.Add(s.Index);
				foreach(Sidedef side in s.Sidedefs)
				{
					if(!verts.Contains(side.Line.Start)) verts.Add(side.Line.Start);
					if(!verts.Contains(side.Line.End)) verts.Add(side.Line.End);
				}
			}

			foreach(Vertex v in verts)
			{
				foreach(Linedef l in v.Linedefs)
				{
					if(l.Front != null && l.Front.Sector != null && !processedsectors.Contains(l.Front.Sector.Index))
					{
						result.Add(l.Front.Sector);
						processedsectors.Add(l.Front.Sector.Index);

						SectorData sd = mode.GetSectorDataEx(l.Front.Sector);
						if(sd != null && sd.ExtraFloors.Count > 0)
						{
							foreach(Effect3DFloor effect in sd.ExtraFloors)
							{
								if(!processedsectors.Contains(effect.Linedef.Front.Sector.Index))
								{
									result.Add(effect.Linedef.Front.Sector);
									processedsectors.Add(effect.Linedef.Front.Sector.Index);
								}
							}
						}
					}
					if(l.Back != null && l.Back.Sector != null && !processedsectors.Contains(l.Back.Sector.Index))
					{
						result.Add(l.Back.Sector);
						processedsectors.Add(l.Back.Sector.Index);

						SectorData sd = mode.GetSectorDataEx(l.Back.Sector);
						if(sd != null && sd.ExtraFloors.Count > 0)
						{
							foreach(Effect3DFloor effect in sd.ExtraFloors)
							{
								if(!processedsectors.Contains(effect.Linedef.Front.Sector.Index))
								{
									result.Add(effect.Linedef.Front.Sector);
									processedsectors.Add(effect.Linedef.Front.Sector.Index);
								}
							}
						}
					}
				}
			}

			return result;
		}

		#endregion

		#region ================== Texture Floodfill

		public static void FloodfillTextures(BaseVisualMode mode, Sidedef start, HashSet<long> originaltextures, string filltexture, bool resetsidemarks)
		{
			Stack<Tools.SidedefFillJob> todo = new Stack<Tools.SidedefFillJob>(50);

			if(resetsidemarks) General.Map.Map.ClearMarkedSidedefs(false);

			if(SidedefTextureMatch(mode, start, originaltextures, true))
				todo.Push(new Tools.SidedefFillJob { sidedef = start, forward = true });

			while(todo.Count > 0)
			{
				Tools.SidedefFillJob j = todo.Pop();

				if(mode.VisualSectorExists(j.sidedef.Sector))
				{
					BaseVisualSector visualsector = (BaseVisualSector)mode.GetVisualSector(j.sidedef.Sector);
					visualsector.PrepareSidedefGeometry(j.sidedef);
					VisualSidedefParts parts = visualsector.GetSidedefParts(j.sidedef);
					
					if((parts.upper != null && parts.upper.Triangles > 0) && originaltextures.Contains(j.sidedef.LongHighTexture))
						j.sidedef.SetTextureHigh(filltexture);
					if(((parts.middledouble != null && parts.middledouble.Triangles > 0) || (parts.middlesingle != null && parts.middlesingle.Triangles > 0)) && originaltextures.Contains(j.sidedef.LongMiddleTexture))
						j.sidedef.SetTextureMid(filltexture);
					if((parts.lower != null && parts.lower.Triangles > 0) && originaltextures.Contains(j.sidedef.LongLowTexture))
						j.sidedef.SetTextureLow(filltexture);
				}

				j.sidedef.Marked = true;

				if(j.forward)
				{
					Vertex v = j.sidedef.IsFront ? j.sidedef.Line.End : j.sidedef.Line.Start;
					AddSidedefsForFloodfill(mode, todo, v, true, originaltextures);

					v = j.sidedef.IsFront ? j.sidedef.Line.Start : j.sidedef.Line.End;
					AddSidedefsForFloodfill(mode, todo, v, false, originaltextures);
				}
				else
				{
					Vertex v = j.sidedef.IsFront ? j.sidedef.Line.Start : j.sidedef.Line.End;
					AddSidedefsForFloodfill(mode, todo, v, false, originaltextures);

					v = j.sidedef.IsFront ? j.sidedef.Line.End : j.sidedef.Line.Start;
					AddSidedefsForFloodfill(mode, todo, v, true, originaltextures);
				}
			}
		}

		private static void AddSidedefsForFloodfill(BaseVisualMode mode, Stack<Tools.SidedefFillJob> stack, Vertex v, bool forward, HashSet<long> texturelongnames)
		{
			foreach(Linedef ld in v.Linedefs)
			{
				Sidedef side1 = (forward ? ld.Front : ld.Back);
				Sidedef side2 = (forward ? ld.Back : ld.Front);

                if ((side1 != null && side1.Marked) ||
                    (side2 != null && side2.Marked)) continue;

                if ((ld.Start == v) && (side1 != null) && !side1.Marked)
				{
					if(SidedefTextureMatch(mode, side1, texturelongnames, true))
						stack.Push(new Tools.SidedefFillJob { forward = forward, sidedef = side1 });
				}
				else if((ld.End == v) && (side2 != null) && !side2.Marked)
				{
					if(SidedefTextureMatch(mode, side2, texturelongnames, true))
						stack.Push(new Tools.SidedefFillJob { forward = forward, sidedef = side2 });
				}
			}
		}

		#endregion

		#region ================== Texture Alignment

		public static bool SidedefTextureMatch(BaseVisualMode mode, Sidedef sd, HashSet<long> texturelongnames)
		{
			return SidedefTextureMatch(mode, sd, texturelongnames, false);
		}

		public static bool SidedefTextureMatch(BaseVisualMode mode, Sidedef sd, HashSet<long> texturelongnames, bool needgeometry)
		{
			if(sd == null || sd.IsDisposed) return false;

			bool highmatch = texturelongnames.Contains(sd.LongHighTexture);
			bool lowmatch = texturelongnames.Contains(sd.LongLowTexture);
			bool middlematch = texturelongnames.Contains(sd.LongMiddleTexture);

			if(!needgeometry) return highmatch || lowmatch || middlematch;
			if(!mode.VisualSectorExists(sd.Sector)) return false;

			BaseVisualSector visualsector = (BaseVisualSector)mode.GetVisualSector(sd.Sector);
			visualsector.PrepareSidedefGeometry(sd);
			VisualSidedefParts parts = visualsector.GetSidedefParts(sd);

			return (highmatch && parts.upper != null && parts.upper.Triangles > 0) ||
				   (lowmatch && parts.lower != null && parts.lower.Triangles > 0) ||
				   (middlematch && ((parts.middledouble != null && parts.middledouble.Triangles > 0)
				   || (parts.middlesingle != null && parts.middlesingle.Triangles > 0)));
		}

		#endregion
	}
}
