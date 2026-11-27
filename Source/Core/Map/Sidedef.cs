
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
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Data;

#endregion

namespace CodeImp.DoomBuilder.Map
{
	public sealed class Sidedef : MapElement
	{
		#region ================== Variables

		private MapSet map;

		private LinkedListNode<Sidedef> sectorlistitem;

		private Linedef linedef;
		
		private Sector sector;

		private int offsetx;
		private int offsety;
		private string texnamehigh;
		private string texnamemid;
		private string texnamelow;
		private long longtexnamehigh;
		private long longtexnamemid;
		private long longtexnamelow;

		private Dictionary<string, bool> flags;

		private int serializedindex;

        private int lastProcessed;
		
		#endregion

		#region ================== Properties

		public MapSet Map { get { return map; } }
		public bool IsFront { get { return (linedef != null) && (this == linedef.Front); } }
		public Linedef Line { get { return linedef; } }
		public Sidedef Other { get { return (this == linedef.Front ? linedef.Back : linedef.Front); } }
		public Sector Sector { get { return sector; } }
		internal Dictionary<string, bool> Flags { get { return flags; } }
		public double Angle { get { return (IsFront ? linedef.Angle : Angle2D.Normalized(linedef.Angle + Angle2D.PI)); } }
		public int OffsetX { get { return offsetx; } set { BeforePropsChange(); offsetx = value; } }
		public int OffsetY { get { return offsety; } set { BeforePropsChange(); offsety = value; } }
		public string HighTexture { get { return texnamehigh; } }
		public string MiddleTexture { get { return texnamemid; } }
		public string LowTexture { get { return texnamelow; } }
		public long LongHighTexture { get { return longtexnamehigh; } }
		public long LongMiddleTexture { get { return longtexnamemid; } }
		public long LongLowTexture { get { return longtexnamelow; } }
		internal int SerializedIndex { get { return serializedindex; } set { serializedindex = value; } }
        internal int LastProcessed { get { return lastProcessed; } set { lastProcessed = value; } }
		
		#endregion

		#region ================== Constructor / Disposer

		internal Sidedef(MapSet map, int listindex, Linedef l, bool front, Sector s)
		{
			this.elementtype = MapElementType.SIDEDEF;
			this.map = map;
			this.listindex = listindex;
			this.texnamehigh = "-";
			this.texnamemid = "-";
			this.texnamelow = "-";
			this.longtexnamehigh = MapSet.EmptyLongName;
			this.longtexnamemid = MapSet.EmptyLongName;
			this.longtexnamelow = MapSet.EmptyLongName;
			this.flags = new Dictionary<string, bool>(StringComparer.Ordinal);
			
			this.linedef = l;
			if(l != null)
			{
				if(front)
					l.AttachFrontP(this);
				else
					l.AttachBackP(this);
			}
			
			SetSectorP(s);
			
			if(map == General.Map.Map)
				General.Map.UndoRedo.RecAddSidedef(this);
			
			GC.SuppressFinalize(this);
		}

		public override void Dispose()
		{
			if(!isdisposed)
			{
				isdisposed = true;

				if(map == General.Map.Map)
					General.Map.UndoRedo.RecRemSidedef(this);

				map.RemoveSidedef(listindex);

				if(linedef != null) linedef.DetachSidedefP(this);
				
				SetSectorP(null);

				sectorlistitem = null;
				linedef = null;
				map = null;
				sector = null;

				isdisposed = false;

				base.Dispose();
			}
		}

		#endregion

		#region ================== Management
		
		protected override void BeforePropsChange()
		{
			if(map == General.Map.Map)
				General.Map.UndoRedo.RecPrpSidedef(this);
		}
		
		new internal void ReadWrite(IReadWriteStream s)
		{
			if(!s.IsWriting) BeforePropsChange();
			
			base.ReadWrite(s);

			if(s.IsWriting) 
			{
				s.wInt(flags.Count);

				foreach(KeyValuePair<string, bool> f in flags) 
				{
					s.wString(f.Key);
					s.wBool(f.Value);
				}
			} 
			else 
			{
				int c;
				s.rInt(out c);

				flags = new Dictionary<string, bool>(c, StringComparer.Ordinal);
				for(int i = 0; i < c; i++) 
				{
					string t;
					s.rString(out t);
					bool b;
					s.rBool(out b);
					flags.Add(t, b);
				}
			}

			s.rwInt(ref offsetx);
			s.rwInt(ref offsety);
			s.rwString(ref texnamehigh);
			s.rwString(ref texnamemid);
			s.rwString(ref texnamelow);
			s.rwLong(ref longtexnamehigh);
			s.rwLong(ref longtexnamemid);
			s.rwLong(ref longtexnamelow);
		}
		
		public void CopyPropertiesTo(Sidedef s)
		{
			s.BeforePropsChange();
			
			s.offsetx = offsetx;
			s.offsety = offsety;
			s.texnamehigh = texnamehigh;
			s.texnamemid = texnamemid;
			s.texnamelow = texnamelow;
			s.longtexnamehigh = longtexnamehigh;
			s.longtexnamemid = longtexnamemid;
			s.longtexnamelow = longtexnamelow;
			s.flags = new Dictionary<string, bool>(flags);
			base.CopyPropertiesTo(s);
		}

		public void SetSector(Sector newsector)
		{
			if(map == General.Map.Map)
				General.Map.UndoRedo.RecRefSidedefSector(this);
			
			SetSectorP(newsector);
		}

		internal void SetSectorP(Sector newsector)
		{
			if(sector != null && !sector.IsDisposed)
				sector.DetachSidedefP(sectorlistitem);

			sector = newsector;

			if(sector != null && !sector.IsDisposed)
				sectorlistitem = sector.AttachSidedefP(this);

			General.Map.IsChanged = true;
		}

		public void SetLinedef(Linedef ld, bool front)
		{
			if(linedef != null) linedef.DetachSidedefP(this);
			
			if(ld != null)
			{
				if(front)
					ld.AttachFront(this);
				else
					ld.AttachBack(this);
			}
		}

		internal void SetLinedefP(Linedef ld)
		{
			linedef = ld;
		}

		internal void TranslateFromUDMF() 
		{
			if(longtexnamemid != MapSet.EmptyLongName && MiddleRequired()) 
			{
				offsetx += (int)UniFields.GetFloat(this.Fields, "offsetx_mid");
				offsety += (int)UniFields.GetFloat(this.Fields, "offsety_mid");
			}
			else if(longtexnamehigh != MapSet.EmptyLongName && HighRequired()) 
			{
				offsetx += (int)UniFields.GetFloat(this.Fields, "offsetx_top");
				offsety += (int)UniFields.GetFloat(this.Fields, "offsety_top");
			}
			else if(longtexnamelow != MapSet.EmptyLongName && LowRequired()) 
			{
				offsetx += (int)UniFields.GetFloat(this.Fields, "offsetx_bottom");
				offsety += (int)UniFields.GetFloat(this.Fields, "offsety_bottom");
			}
			
			this.Fields.Clear();
			this.Flags.Clear();
		}
		
		#endregion

		#region ================== Methods

		public bool IsFlagSet(string flagname) 
		{
			return (flags.ContainsKey(flagname) && flags[flagname]);
		}

		public void SetFlag(string flagname, bool value) 
		{
			if(!flags.ContainsKey(flagname) || (IsFlagSet(flagname) != value)) 
			{
				BeforePropsChange();
				flags[flagname] = value;
			}
		}

		public Dictionary<string, bool> GetFlags() 
		{
			return new Dictionary<string, bool>(flags);
		}

		public HashSet<string> GetEnabledFlags()
		{
			HashSet<string> result = new HashSet<string>();
			foreach(KeyValuePair<string, bool> group in flags)
				if(group.Value) result.Add(group.Key);
			return result;
		} 

		public void ClearFlags() 
		{
			BeforePropsChange();
			flags.Clear();
		}
		
		public void RemoveUnneededTextures(bool removemiddle) { RemoveUnneededTextures(removemiddle, false, false); }
		public void RemoveUnneededTextures(bool removemiddle, bool force, bool shiftmiddle)
		{
			bool changed = false;

			if(force || ((linedef.Tag == 0) && (linedef.Action == 0) && (sector.Tag == 0) &&
				((Other == null) || (Other.sector.Tag == 0))))
			{
				if(General.Settings.AutoClearSidedefTextures && !HighRequired(true))
				{
					BeforePropsChange();
					changed = true;
					this.texnamehigh = "-";
					this.longtexnamehigh = MapSet.EmptyLongName;
					General.Map.IsChanged = true;
				} 
				else if(shiftmiddle && this.longtexnamehigh == MapSet.EmptyLongName && HighRequired())
				{
					SetTextureHigh(this.texnamemid);
					changed = true;
				}

				if(General.Settings.AutoClearSidedefTextures && !LowRequired(true))
				{
					if(!changed)
					{
						BeforePropsChange();
						changed = true;
					}
					this.texnamelow = "-";
					this.longtexnamelow = MapSet.EmptyLongName;
					General.Map.IsChanged = true;
				}
				else if(shiftmiddle && this.longtexnamelow == MapSet.EmptyLongName && LowRequired())
				{
					SetTextureLow(this.texnamemid);
					changed = true;
				}
			}

			if(!MiddleRequired() && removemiddle) 
			{
				if(!changed) BeforePropsChange();
				this.texnamemid = "-";
				this.longtexnamemid = MapSet.EmptyLongName;
				General.Map.IsChanged = true;
			}
		}
		
		/// <summary>
		/// This checks if a texture is required
		/// </summary>
		public bool HighRequired() { return HighRequired(false); }

		public bool HighRequired(bool considerSlopeRounding)
		{
			Sidedef other = Other;
			if(other == null || other.sector.HasSkyCeiling || sector == other.sector) return false;

			Plane ceiling = Sector.GetCeilingPlane(sector);
			Plane otherceiling = Sector.GetCeilingPlane(other.sector);
			double startdifference = ceiling.GetZ(Line.Start.Position) - otherceiling.GetZ(Line.Start.Position);
			double enddifference = ceiling.GetZ(Line.End.Position) - otherceiling.GetZ(Line.End.Position);

			if(double.IsNaN(startdifference) || double.IsNaN(enddifference)) return true;
			return startdifference > 0.000001 || enddifference > 0.000001
				|| (considerSlopeRounding && HasSlopeRoundingSeam(false, startdifference, enddifference));
		}

		/// <summary>
		/// This checks if a texture is required
		/// </summary>
		public bool MiddleRequired()
		{
			return (Other == null);
		}

		/// <summary>
		/// Checks whether to warn about an empty middle texture.
		/// </summary>
		public bool MiddleRequiredForWarning()
		{
			if(!MiddleRequired()) return false;
			if(!string.Equals(General.Map.Config.EngineName, "srb2", StringComparison.OrdinalIgnoreCase)
				|| sector.FloorHeight != sector.CeilHeight || sector.Effect != 0) return true;

			foreach(int tag in sector.Tags)
				if(tag != 0) return true;
			foreach(Sidedef side in sector.Sidedefs)
				if(side.Line.Action != 0) return true;

			Plane floor = Sector.GetFloorPlane(sector);
			Plane ceiling = Sector.GetCeilingPlane(sector);
			double startheight = ceiling.GetZ(Line.Start.Position) - floor.GetZ(Line.Start.Position);
			double endheight = ceiling.GetZ(Line.End.Position) - floor.GetZ(Line.End.Position);
			return !(Math.Abs(startheight) <= 0.000001 && Math.Abs(endheight) <= 0.000001);
		}

		/// <summary>
		/// This checks if a texture is required
		/// </summary>
		public bool LowRequired() { return LowRequired(false); }

		public bool LowRequired(bool considerSlopeRounding)
		{
			Sidedef other = Other;
			if(other == null || other.sector.HasSkyFloor || sector == other.sector) return false;

			Plane floor = Sector.GetFloorPlane(sector);
			Plane otherfloor = Sector.GetFloorPlane(other.sector);
			double startdifference = floor.GetZ(Line.Start.Position) - otherfloor.GetZ(Line.Start.Position);
			double enddifference = floor.GetZ(Line.End.Position) - otherfloor.GetZ(Line.End.Position);

			if(double.IsNaN(startdifference) || double.IsNaN(enddifference)) return true;
			return startdifference < -0.000001 || enddifference < -0.000001
				|| (considerSlopeRounding && HasSlopeRoundingSeam(true, startdifference, enddifference));
		}

		public bool HighRequiredForWarning() { return WallRequiredForWarning(false); }

		public bool LowRequiredForWarning() { return WallRequiredForWarning(true); }

		private bool WallRequiredForWarning(bool lower)
		{
			if(!string.Equals(General.Map.Config.EngineName, "srb2", StringComparison.OrdinalIgnoreCase))
				return lower ? LowRequired() : HighRequired();

			Sidedef other = Other;
			if(other == null || sector == other.sector) return false;
			if(lower ? other.sector.HasSkyFloor : other.sector.HasSkyCeiling) return false;

			Vector2D start = Line.Start.Position;
			Vector2D end = Line.End.Position;
			Plane floor = Sector.GetFloorPlane(sector);
			Plane ceiling = Sector.GetCeilingPlane(sector);
			Plane neighbor = lower ? Sector.GetFloorPlane(other.sector) : Sector.GetCeilingPlane(other.sector);
			double floorstart = floor.GetZ(start), floorend = floor.GetZ(end);
			double ceilingstart = ceiling.GetZ(start), ceilingend = ceiling.GetZ(end);
			double wallstart = lower ? neighbor.GetZ(start) - floorstart : ceilingstart - neighbor.GetZ(start);
			double wallend = lower ? neighbor.GetZ(end) - floorend : ceilingend - neighbor.GetZ(end);

			return HasExposedWall(ceilingstart - floorstart, ceilingend - floorend, wallstart, wallend);
		}

		public static bool HasExposedWall(double openingstart, double openingend, double wallstart, double wallend)
		{
			double first = 0.0, last = 1.0;
			return ClipExposedSpan(openingstart, openingend, ref first, ref last)
				&& ClipExposedSpan(wallstart, wallend, ref first, ref last);
		}

		private static bool ClipExposedSpan(double start, double end, ref double first, ref double last)
		{
			const double epsilon = 0.000001;
			if(double.IsNaN(start) || double.IsNaN(end) || double.IsInfinity(start) || double.IsInfinity(end)) return false;
			if(start <= epsilon && end <= epsilon) return false;
			if(start <= epsilon) first = Math.Max(first, (epsilon - start) / (end - start));
			if(end <= epsilon) last = Math.Min(last, (epsilon - start) / (end - start));
			return first < last;
		}

		private bool HasSlopeRoundingSeam(bool floor, double startdifference, double enddifference)
		{
			if(Math.Abs(startdifference) > 1.0 / 64.0 && Math.Abs(enddifference) > 1.0 / 64.0)
				return false;

			return HasLineSlope(sector, floor) || HasLineSlope(Other.sector, floor);
		}

		private static bool HasLineSlope(Sector target, bool floor)
		{
			foreach(Sidedef side in target.Sidedefs)
			{
				if(side.Line.Action == 700 && side.Other != null
					&& side.Line.Args[floor ? 0 : 1] == (side.IsFront ? 1 : 2)
					&& (floor ? target.FloorHeight != side.Other.Sector.FloorHeight
						: target.CeilHeight != side.Other.Sector.CeilHeight))
					return true;
			}

			return false;
		}

		/// <summary>
		/// This returns the height of the upper wall part. Returns 0 when no upper part exists.
		/// </summary>
		public int GetHighHeight()
		{
			Sidedef other = this.Other;
			if(other != null)
			{
				int top = this.sector.CeilHeight;
				int bottom = other.sector.CeilHeight;
				int height = top - bottom;
				return (height > 0) ? height : 0;
			}

			return 0;
		}

		/// <summary>
		/// This returns the height of the middle wall part.
		/// </summary>
		public int GetMiddleHeight()
		{
			Sidedef other = this.Other;
			if(other != null)
			{
				int top = Math.Min(this.Sector.CeilHeight, other.Sector.CeilHeight);
				int bottom = Math.Max(this.Sector.FloorHeight, other.Sector.FloorHeight);
				int height = top - bottom;
				return (height > 0) ? height : 0;
			}
			else
			{
				int top = this.Sector.CeilHeight;
				int bottom = this.Sector.FloorHeight;
				int height = top - bottom;
				return (height > 0) ? height : 0;
			}
		}

		/// <summary>
		/// This returns the height of the lower wall part. Returns 0 when no lower part exists.
		/// </summary>
		public int GetLowHeight()
		{
			Sidedef other = this.Other;
			if(other != null)
			{
				int top = other.sector.FloorHeight;
				int bottom = this.sector.FloorHeight;
				int height = top - bottom;
				return (height > 0) ? height : 0;
			}

			return 0;
		}
		
		public uint GetChecksum()
		{
			CRC crc = new CRC();
			crc.Add(sector.FixedIndex);
			crc.Add(offsetx);
			crc.Add(offsety);
			crc.Add(longtexnamehigh);
			crc.Add(longtexnamelow);
			crc.Add(longtexnamemid);
			return (uint)(crc.Value & 0x00000000FFFFFFFF);
		}

		public void AddTexturesTo(Sidedef s)
		{
			int copyoffsets = 0;

			if(s == null) return;

			s.BeforePropsChange();

			if((texnamehigh.Length > 0) && (texnamehigh != "-"))
			{
				s.texnamehigh = texnamehigh;
				s.longtexnamehigh = longtexnamehigh;

				copyoffsets += 1;

				if(General.Map.UDMF)
				{
					UniFields.SetFloat(s.Fields, "offsetx_top", Fields.GetValue("offsetx_top", 0.0), 0.0);
					UniFields.SetFloat(s.Fields, "offsety_top", Fields.GetValue("offsety_top", 0.0), 0.0);
					UniFields.SetFloat(s.Fields, "scalex_top",  Fields.GetValue("scalex_top", 1.0), 1.0);
					UniFields.SetFloat(s.Fields, "scaley_top",  Fields.GetValue("scaley_top", 1.0), 1.0);
				}
			}

			if((texnamemid.Length > 0) && (texnamemid != "-"))
			{
				s.texnamemid = texnamemid;
				s.longtexnamemid = longtexnamemid;

				copyoffsets += 2;

				if(General.Map.UDMF)
				{
					UniFields.SetFloat(s.Fields, "offsetx_mid", Fields.GetValue("offsetx_mid", 0.0), 0.0);
					UniFields.SetFloat(s.Fields, "offsety_mid", Fields.GetValue("offsety_mid", 0.0), 0.0);
					UniFields.SetFloat(s.Fields, "scalex_mid",  Fields.GetValue("scalex_mid", 1.0), 1.0);
					UniFields.SetFloat(s.Fields, "scaley_mid",  Fields.GetValue("scaley_mid", 1.0), 1.0);
				}
			}

			if((texnamelow.Length > 0) && (texnamelow != "-"))
			{
				s.texnamelow = texnamelow;
				s.longtexnamelow = longtexnamelow;

				copyoffsets += 1;

				if(General.Map.UDMF)
				{
					UniFields.SetFloat(s.Fields, "offsetx_bottom", Fields.GetValue("offsetx_bottom", 0.0), 0.0);
					UniFields.SetFloat(s.Fields, "offsety_bottom", Fields.GetValue("offsety_bottom", 0.0), 0.0);
					UniFields.SetFloat(s.Fields, "scalex_bottom",  Fields.GetValue("scalex_bottom", 1.0), 1.0);
					UniFields.SetFloat(s.Fields, "scaley_bottom",  Fields.GetValue("scaley_bottom", 1.0), 1.0);
				}
			}

			if(copyoffsets >= 2)
			{
				s.offsetx = offsetx;
				s.offsety = offsety;
			}

			General.Map.IsChanged = true;
		}

		public override string ToString()
		{
#if DEBUG
			return "Sidedef " + listindex + (marked ? " (marked)" : "") + " (Line " + linedef.Index + (linedef.Marked ? " (marked)" : "") + ", Sector " + sector.Index + (sector.Marked ? " (marked)" : "") + ")";
#else
			return "Sidedef " + listindex;
#endif
		}

		
		#endregion

		#region ================== Changes

		public void Update(int offsetx, int offsety, string thigh, string tmid, string tlow) 
		{
			Update(offsetx, offsety, thigh, tmid, tlow, new Dictionary<string, bool>(StringComparer.Ordinal));
		}

		public void Update(int offsetx, int offsety, string thigh, string tmid, string tlow, Dictionary<string, bool> flags)
		{
			BeforePropsChange();
			
			this.offsetx = offsetx;
			this.offsety = offsety;
			this.flags = new Dictionary<string, bool>(flags);

			texnamemid = string.IsNullOrEmpty(tmid) ? "-" : tmid;
			longtexnamemid = Lump.MakeLongName(tmid);

			texnamelow = string.IsNullOrEmpty(tlow) ? "-" : tlow;
			longtexnamelow = Lump.MakeLongName(tlow);

			texnamehigh = string.IsNullOrEmpty(thigh) ? "-" : thigh;
			longtexnamehigh = Lump.MakeLongName(texnamehigh);

			General.Map.IsChanged = true;
		}

		public void SetTextureHigh(string name)
		{
			BeforePropsChange();
			
			texnamehigh = string.IsNullOrEmpty(name) ? "-" : name;
			longtexnamehigh = Lump.MakeLongName(name);
			General.Map.IsChanged = true;
		}

		public void SetTextureMid(string name)
		{
			BeforePropsChange();
			
			texnamemid = string.IsNullOrEmpty(name) ? "-" : name;
			longtexnamemid = Lump.MakeLongName(name);
			General.Map.IsChanged = true;
		}

		public void SetTextureLow(string name)
		{
			BeforePropsChange();
			
			texnamelow = string.IsNullOrEmpty(name) ? "-" : name;
			longtexnamelow = Lump.MakeLongName(name);
			General.Map.IsChanged = true;
		}

		public void SetUdmfTextureOffsetX(int offset) 
		{
			this.Fields.BeforeFieldsChange();

			if(longtexnamehigh != MapSet.EmptyLongName && General.Map.Data.GetTextureExists(texnamehigh)) 
			{
				ImageData texture = General.Map.Data.GetTextureImage(texnamehigh);
				double scaleTop = Fields.GetValue("scalex_top", 1.0);

				double value = Fields.GetValue("offsetx_top", 0.0);
				double result = Math.Round(value + offset * scaleTop);
				if(texture.IsImageLoaded) result %= texture.Width;
				UniFields.SetFloat(Fields, "offsetx_top", result);
			}

			if(longtexnamemid != MapSet.EmptyLongName && General.Map.Data.GetTextureExists(texnamemid)) 
			{
				ImageData texture = General.Map.Data.GetTextureImage(texnamemid);
				double scaleMid = Fields.GetValue("scalex_mid", 1.0);

				double value = Fields.GetValue("offsetx_mid", 0.0);
				double result = Math.Round(value + offset * scaleMid);
				if(texture.IsImageLoaded) result %= texture.Width;
				UniFields.SetFloat(Fields, "offsetx_mid", result);
			}

			if(longtexnamelow != MapSet.EmptyLongName && General.Map.Data.GetTextureExists(texnamelow)) 
			{
				ImageData texture = General.Map.Data.GetTextureImage(texnamelow);
				double scaleLow = Fields.GetValue("scalex_bottom", 1.0);

				double value = Fields.GetValue("offsetx_bottom", 0.0);
				double result = Math.Round(value + offset * scaleLow);
				if(texture.IsImageLoaded) result %= texture.Width;
				UniFields.SetFloat(Fields, "offsetx_bottom", result);
			}
		}
		
		#endregion
	}
}
