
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
using System.Drawing;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.GZBuilder.Data;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Types;
using CodeImp.DoomBuilder.VisualModes;
using CodeImp.DoomBuilder.GZBuilder;

#endregion

namespace CodeImp.DoomBuilder.Map
{
	public sealed class Thing : SelectableElement, ITaggedMapElement
	{
		#region ================== Constants

		public const int NUM_ARGS = 10;
		public const int NUM_STRING_ARGS = 2;
		public static readonly HashSet<ThingRenderMode> AlignableRenderModes = new HashSet<ThingRenderMode>
		{
			ThingRenderMode.FLATSPRITE, ThingRenderMode.WALLSPRITE, ThingRenderMode.MODEL
		}; 

		#endregion

		#region ================== Variables

		private MapSet map;

		private Sector sector;

		private LinkedListNode<Thing> selecteditem;
		
		private int type;
        private GZGeneral.LightData dynamiclighttype;
		private Vector3D pos;
		private int angledoom;
		private double anglerad;
		private Dictionary<string, bool> flags;
		private ushort rawflags;
		private int tag;
		private int action;
		private int[] args;
		private double scaleX;
		private double scaleY;
		private SizeF spritescale;
		private float actionscale = 1.0f;
		private int pitch;
		private int roll;
		private double pitchrad;
		private double rollrad;
		private bool highlighted;

		private ThingRenderMode rendermode;
		private bool rollsprite;

		private float size;
		private float rendersize;
		private float height;
		private PixelColor color;
		private bool fixedsize;
		private bool directional;

		private bool recordundo;

        private int lastProcessed;

        #endregion

        #region ================== Properties

        public MapSet Map { get { return map; } }
		public int Type { get { return type; } set { BeforePropsChange(); type = value; } }
        public GZGeneral.LightData DynamicLightType { get { return dynamiclighttype; } internal set { BeforePropsChange(); dynamiclighttype = value; } }
		public Vector3D Position { get { return pos; } }
		public double ScaleX { get { return scaleX; } }
		public double ScaleY { get { return scaleY; } }
		public int Pitch { get { return pitch; } }
		public double PitchRad { get { return pitchrad; } }
		public int Roll { get { return roll; } }
		public double RollRad { get { return rollrad; } }
		public SizeF ActorScale { get { return spritescale; } }
		public float ActionScale { get { return actionscale; } }
		public double Angle { get { return anglerad; } }
		public int AngleDoom { get { return angledoom; } }
		internal Dictionary<string, bool> Flags { get { return flags; } }
		public ushort RawFlags { get { return rawflags; } }
		public int Action { get { return action; } set { BeforePropsChange(); action = value; } }
		public int[] Args { get { return args; } }
		public float Size { get { return size * GetEffectiveObjectScale(); } }
		public float RenderSize { get { return rendersize; } }
		public float Height { get { return height * GetEffectiveObjectScale(); } }
		public PixelColor Color { get { return color; } }
		public bool FixedSize { get { return fixedsize; } }
		public int Tag { get { return tag; } set { BeforePropsChange(); tag = value; if((tag < General.Map.FormatInterface.MinTag) || (tag > General.Map.FormatInterface.MaxTag)) throw new ArgumentOutOfRangeException("Tag", "Invalid tag number"); } }
		public Sector Sector { get { return sector; } }
		public ThingRenderMode RenderMode { get { return rendermode; } }
		public bool IsDirectional { get { return directional; } }
		public bool Highlighted { get { return highlighted; } set { highlighted = value; } }
        internal int LastProcessed { get { return lastProcessed; } set { lastProcessed = value; } }
		public bool Flip { get { return General.Map.UDMF && IsFlagSet("flip"); } }
		public bool AbsoluteZ { get { return General.Map.UDMF && IsFlagSet("absolutez"); } }
		public bool IsFlipped
		{
			get
			{
				ThingTypeInfo ti = General.Map.Data.GetThingInfo(Type);
				return ti.Hangs ^ Flip;
			}
		}
		public bool HasSRB2CoronaPreview
		{
			get
			{
				bool udmf = (General.Map != null && General.Map.UDMF);
				switch(type)
				{
					case 1101:
					case 1119:
					case 1120:
						return udmf ? args[0] != 0 : IsFlagSet("1");

					case 1121:
						return udmf ? ((args[0] & 2) != 0 && (args[0] & 1) == 0)
							: (IsFlagSet("1") && !IsFlagSet("4"));

					default:
						return false;
				}
			}
		}

		public float SRB2CoronaOffset
		{
			get
			{
				float objectscale = GetEffectiveObjectScale();
				switch(type)
				{
					case 1101: return 20.0f * objectscale;
					case 1119: return 42.0f * objectscale;
					case 1120: return 176.0f * objectscale;
					case 1121: return Height + 20.0f * objectscale;
					default: return 0.0f;
				}
			}
		}

		public float SRB2CoronaScale
		{
			get { return GetEffectiveObjectScale() * ((type == 1101 || type == 1121) ? 3.0f : 1.0f); }
		}

		#endregion

		#region ================== Constructor / Disposer

		internal Thing(MapSet map, int listindex, bool recordundo = true)
		{
			this.elementtype = MapElementType.THING;
			this.map = map;
			this.listindex = listindex;
			this.flags = new Dictionary<string, bool>(StringComparer.Ordinal);
			this.args = new int[NUM_ARGS];
			this.scaleX = 1.0f;
			this.scaleY = 1.0f;
			this.spritescale = new SizeF(1.0f, 1.0f);
			this.recordundo = recordundo;
			
			if(map == General.Map.Map && recordundo)
				General.Map.UndoRedo.RecAddThing(this);
			
			GC.SuppressFinalize(this);
		}

		public override void Dispose()
		{
			if(!isdisposed)
			{
				if(map == General.Map.Map && recordundo)
					General.Map.UndoRedo.RecRemThing(this);

				map.RemoveThing(listindex);
				
				map = null;
				sector = null;

				base.Dispose();
			}
		}

		#endregion

		#region ================== Management
		
		protected override void BeforePropsChange()
		{
			if(map == General.Map.Map)
				General.Map.UndoRedo.RecPrpThing(this);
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
				int c; s.rInt(out c);

				flags = new Dictionary<string, bool>(c, StringComparer.Ordinal);
				for(int i = 0; i < c; i++)
				{
					string t; s.rString(out t);
					bool b; s.rBool(out b);
					flags.Add(t, b);
				}
			}
			
			s.rwInt(ref type);
			s.rwVector3D(ref pos);
			s.rwInt(ref angledoom);
			s.rwInt(ref pitch);
			s.rwInt(ref roll);
			s.rwDouble(ref scaleX);
			s.rwDouble(ref scaleY);
			s.rwInt(ref tag);
			s.rwInt(ref action);
			for(int i = 0; i < args.Length; i++) s.rwInt(ref args[i]);

			if(!s.IsWriting) 
			{
				anglerad = Angle2D.DoomToReal(angledoom);
				UpdateCache();
			}
		}

		public void CopyPropertiesTo(Thing t)
		{
			t.BeforePropsChange();
			
			t.type = type;
            t.dynamiclighttype = dynamiclighttype;
			t.anglerad = anglerad;
			t.angledoom = angledoom;
			t.roll = roll;
			t.pitch = pitch;
			t.rollrad = rollrad;
			t.pitchrad = pitchrad;
			t.scaleX = scaleX;
			t.scaleY = scaleY;
			t.spritescale = spritescale;
			t.actionscale = actionscale;
			t.pos = pos;
			t.flags = new Dictionary<string,bool>(flags);
			t.rawflags = rawflags;
			t.tag = tag;
			t.action = action;
			t.args = (int[])args.Clone();
			t.size = size;
			t.rendersize = rendersize;
			t.height = height;
			t.color = color;
			t.directional = directional;
			t.fixedsize = fixedsize;
			t.rendermode = rendermode;
			t.rollsprite = rollsprite;

			base.CopyPropertiesTo(t);
		}

		/// <summary>
		/// Updates the raw flag bit map from the flags dictionary. Has to be called before the flags in the game config changed. Has to be called in conjunction with UpdateFlagsFromRawFlags.
		/// </summary>
		internal void UpdateRawFlagsFromFlags()
		{
			foreach (KeyValuePair<string, bool> f in flags)
			{
				if (ushort.TryParse(f.Key, out ushort fnum))
				{
					rawflags &= (ushort)~fnum;

					if (f.Value)
						rawflags |= fnum;
				}
			}
		}

		/// <summary>
		/// Updates the flags dictionary from the raw flags. Has to be called after the flags in the game config changed. Has to be called in conjunction with UpdateRawFlagsFromFlags.
		/// </summary>
		internal void UpdateFlagsFromRawFlags()
		{
			foreach (string fname in General.Map.Config.ThingFlags.Keys)
			{
				if (ushort.TryParse(fname, out ushort fnum))
				{
					flags[fname] = (rawflags & fnum) == fnum;
				}
			}
		}

		public void DetermineSector()
		{
			sector = map.GetSectorByCoordinates(pos);
		}

		/// <summary>
		/// Determines what sector a thing is in, given a blockmap
		/// </summary>
		/// <param name="blockmap">The blockmap to use</param>
		public void DetermineSector(BlockMap<BlockEntry> blockmap)
		{
			BlockEntry be = blockmap.GetBlockAt(pos);
			List<Sector> sectors = new List<Sector>(1);

			foreach (Sector s in be.Sectors)
				if (s.Intersect(pos))
					sectors.Add(s);

			if(sectors.Count == 0)
			{
				sector = null;
			}
			else if (sectors.Count == 1)
			{
				sector = sectors[0];
			}
			else
			{
				HashSet<Linedef> linedefs = new HashSet<Linedef>(sectors[0].Sidedefs.Count * sectors.Count);

				foreach (Sector s in sectors)
					foreach (Sidedef sd in s.Sidedefs)
						linedefs.Add(sd.Line);

				Linedef nearest = MapSet.NearestLinedef(linedefs, pos);
				double d = nearest.SideOfLine(pos);

				if (d <= 0.0 && nearest.Front != null)
					sector = nearest.Front.Sector;
				else if (nearest.Back != null)
					sector = nearest.Back.Sector;
				else
					sector = null;
			}
		}

		public void DetermineSector(VisualBlockMap blockmap)
		{
             sector = blockmap.GetSectorAt(pos);
		}

		internal void TranslateToUDMF()
		{
			int bits = 0;
			int flagbit;
			foreach(KeyValuePair<string, bool> f in flags)
				if(int.TryParse(f.Key, out flagbit) && f.Value) bits |= flagbit;

			flags.Clear();
			foreach(FlagTranslation f in General.Map.Config.ThingFlagsTranslation)
			{
				if((bits & f.Flag) == f.Flag)
				{
					bits &= ~f.Flag;
					for(int i = 0; i < f.Fields.Count; i++)
						flags[f.Fields[i]] = f.FieldValues[i];
				}
				else
				{
					for(int i = 0; i < f.Fields.Count; i++)
						flags[f.Fields[i]] = !f.FieldValues[i];
				}
			}
		}

		internal void TranslateFromUDMF()
		{
			this.Fields.Clear();
			scaleX = 1.0f;
			scaleY = 1.0f;
			pitch = 0;
			pitchrad = 0;
			roll = 0;
			rollrad = 0;
			
			Dictionary<string, bool> oldfields = new Dictionary<string, bool>(flags);

			flags.Clear();
			foreach(KeyValuePair<string, string> f in General.Map.Config.ThingFlags)
			{
				int flagbit;
				if(int.TryParse(f.Key, out flagbit))
				{
					foreach(FlagTranslation ft in General.Map.Config.ThingFlagsTranslation)
					{
						if(ft.Flag == flagbit)
						{
							bool fieldsmatch = true;
							for(int i = 0; i < ft.Fields.Count; i++)
							{
								if(!oldfields.ContainsKey(ft.Fields[i]) || (oldfields[ft.Fields[i]] != ft.FieldValues[i]))
								{
									fieldsmatch = false;
									break;
								}
							}

							if(fieldsmatch)
							{
								flags.Add(f.Key, true);
								break;
							}
						}
					}
				}
			}
		}

		protected override void DoSelect()
		{
			base.DoSelect();
			selecteditem = map.SelectedThings.AddLast(this);
		}

		protected override void DoUnselect()
		{
			base.DoUnselect();
			if(selecteditem.List != null) selecteditem.List.Remove(selecteditem);
			selecteditem = null;
		}
		
		#endregion
		
		#region ================== Changes

		public void Move(Vector3D newpos)
		{
			if (newpos != pos)
			{
				BeforePropsChange();

				this.pos = newpos;

				if (type != General.Map.Config.Start3DModeThingType)
					General.Map.IsChanged = true;
			}
		}

		public void Move(Vector2D newpos)
		{
			Vector3D p = new Vector3D(newpos.x, newpos.y, pos.z);

			if (p != pos)
			{
				BeforePropsChange();

				this.pos = p;

				if (type != General.Map.Config.Start3DModeThingType)
					General.Map.IsChanged = true;
			}
		}

		public void Move(double x, double y, double zoffset)
		{
			Move(new Vector3D(x, y, zoffset));
		}
		
		public void Rotate(double newangle)
		{
			BeforePropsChange();
			
			this.anglerad = newangle;
			this.angledoom = Angle2D.RealToDoom(newangle);
			
			if(type != General.Map.Config.Start3DModeThingType)
				General.Map.IsChanged = true;
		}
		
		public void Rotate(int newangle)
		{
			BeforePropsChange();
			
			anglerad = Angle2D.DoomToReal(newangle);
			angledoom = newangle;
			
			if(type != General.Map.Config.Start3DModeThingType)
				General.Map.IsChanged = true;
		}

		public void SetPitch(int newpitch)
		{
			BeforePropsChange();

			pitch = General.ClampAngle(newpitch);

            switch (rendermode)
			{
				case ThingRenderMode.MODEL:
					double pmult = General.Map.Config.BuggyModelDefPitch ? 1 : -1;
                    ModelData md = General.Map.Data.ModeldefEntries[type];
                    if (md.InheritActorPitch || md.UseActorPitch)
                        pitchrad = Angle2D.DegToRad(pmult * (md.InheritActorPitch ? -pitch : pitch));
                    else
                        pitchrad = 0;
					break;

				case ThingRenderMode.FLATSPRITE:
					pitchrad = Angle2D.DegToRad(pitch);
					break;

				default:
					pitchrad = 0;
					break;
			}

			if(type != General.Map.Config.Start3DModeThingType)
				General.Map.IsChanged = true;
		}

		public void SetRoll(int newroll)
		{
			BeforePropsChange();

			roll = General.ClampAngle(newroll);
			rollrad = ((rollsprite || (rendermode == ThingRenderMode.MODEL && General.Map.Data.ModeldefEntries[type].UseActorRoll))
				? Angle2D.DegToRad(roll) : 0);

			if(type != General.Map.Config.Start3DModeThingType)
				General.Map.IsChanged = true;
		}

		public void SetScale(double scalex, double scaley)
		{
			BeforePropsChange();

			scaleX = scalex;
			scaleY = scaley;

			if(type != General.Map.Config.Start3DModeThingType)
				General.Map.IsChanged = true;
		}
		
		public void Update(int type, double x, double y, double zoffset, int angle, int pitch, int roll, double scaleX, double scaleY,
						   Dictionary<string, bool> flags, ushort rawflags, int tag, int action, int[] args)
		{
			this.type = type;
			this.anglerad = Angle2D.DoomToReal(angle);
			this.angledoom = angle;
			this.pitch = pitch;
			this.roll = roll;
			this.scaleX = (scaleX == 0 ? 1.0f : scaleX);
			this.scaleY = (scaleY == 0 ? 1.0f : scaleY);
			this.flags = new Dictionary<string, bool>(flags);
			this.rawflags = rawflags;
			this.tag = tag;
			this.action = action;
			this.args = new int[NUM_ARGS];
			args.CopyTo(this.args, 0);
			this.Move(x, y, zoffset);

			UpdateCache();
		}
		
		public void UpdateConfiguration()
		{
			ThingTypeInfo ti = General.Map.Data.GetThingInfo(type);

            dynamiclighttype = GZGeneral.GetGZLightTypeByClass(ti.Actor);
            if (dynamiclighttype == null)
                dynamiclighttype = ti.DynamicLightType;
			size = ti.Radius;
			rendersize = ti.RenderRadius;
			height = ti.Height;
			fixedsize = ti.FixedSize;
			spritescale = ti.SpriteScale;
			actionscale = ti.ActionScale;

			for(int i = 0; i < ti.Args.Length; i++)
			{
				if(ti.Args[i] == null) continue;
				if(ti.Args[i].Type == (int)UniversalType.ThingRadius && args[i] > 0)
					size = args[i];
				else if(ti.Args[i].Type == (int)UniversalType.ThingHeight && args[i] > 0)
					height = args[i];
			}
			
			if((ti.Color >= 0) && (ti.Color < ColorCollection.NUM_THING_COLORS))
			{
				color = General.Colors.Colors[ti.Color + ColorCollection.THING_COLORS_OFFSET];
			}
			else
			{
				color = General.Colors.Colors[ColorCollection.THING_COLORS_OFFSET];
			}
			
			directional = ti.Arrow;
			rendermode = ti.RenderMode;
			rollsprite = ti.RollSprite;
			UpdateCache();
		}

		internal void UpdateCache()
		{
			if(General.Map.Data == null) return;

			if(General.Map.Data.ModeldefEntries.ContainsKey(type))
			{
				ModelData md = General.Map.Data.ModeldefEntries[type];
				if((md.LoadState == ModelLoadState.None && General.Map.Data.ProcessModel(type)) || md.LoadState != ModelLoadState.None)
					rendermode = (General.Map.Data.ModeldefEntries[type].IsVoxel ? ThingRenderMode.VOXEL : ThingRenderMode.MODEL);
			} 
            else
            {
                ThingTypeInfo ti = General.Map.Data.GetThingInfo(Type);
                rendermode = (ti != null) ? ti.RenderMode : ThingRenderMode.NORMAL;
            }

			switch(rendermode)
			{
				case ThingRenderMode.MODEL:
                    float pmult = General.Map.Config.BuggyModelDefPitch ? 1 : -1;
                    ModelData md = General.Map.Data.ModeldefEntries[type];
					rollrad = (md.UseActorRoll ? Angle2D.DegToRad(roll) : 0);
					pitchrad = ((md.InheritActorPitch || md.UseActorPitch) ? Angle2D.DegToRad(pmult * (md.InheritActorPitch ? -pitch : pitch)) : 0);
					break;

				case ThingRenderMode.FLATSPRITE:
					rollrad = Angle2D.DegToRad(roll);
					pitchrad = Angle2D.DegToRad(pitch);
					break;

				case ThingRenderMode.WALLSPRITE:
					rollrad = Angle2D.DegToRad(roll);
					pitchrad = 0;
					break;

				case ThingRenderMode.NORMAL:
					rollrad = (rollsprite ? Angle2D.DegToRad(roll) : 0);
					pitchrad = 0;
					break;

				case ThingRenderMode.VOXEL:
					rollrad = 0;
					pitchrad = 0;
					break;

				default: throw new NotImplementedException("Unknown ThingRenderMode");
			}
		}
		
		#endregion

		#region ================== Methods
		
		public bool IsFlagSet(string flagname)
		{
			return flags.ContainsKey(flagname) && flags[flagname];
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
			return new Dictionary<string,bool>(flags);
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
		
		public void SnapToGrid()
		{
			this.Move(General.Map.Grid.SnappedToGrid(pos));
		}

		public void SnapToAccuracy()
		{
			SnapToAccuracy(!General.Settings.SnapToInteger);
		}

		public void SnapToAccuracy(bool usepreciseposition)
		{
			Vector3D newpos = new Vector3D(Math.Round(pos.x, (usepreciseposition ? General.Map.FormatInterface.VertexDecimals : 0)),
										   Math.Round(pos.y, (usepreciseposition ? General.Map.FormatInterface.VertexDecimals : 0)),
										   Math.Round(pos.z, (usepreciseposition ? General.Map.FormatInterface.VertexDecimals : 0)));
			this.Move(newpos);
		}
		
		public double DistanceToSq(Vector2D p)
		{
			return Vector2D.DistanceSq(p, pos);
		}

		public double DistanceTo(Vector2D p)
		{
			return Vector2D.Distance(p, pos);
		}

		/// <summary>
		/// Changes the thing's index to a new index.
		/// </summary>
		/// <param name="newindex">The new index to set</param>
		public void ChangeIndex(int newindex)
		{
			General.Map.UndoRedo.RecIndexThing(Index, newindex);
			map?.ChangeThingIndex(Index, newindex);
		}

		public float GetObjectScale()
		{
			return (float)UniFields.GetFloat(this.Fields, "mobjscale", 1.0f) * General.Map.Data.MapInfo.ObjectScale;
		}

		public float GetEffectiveObjectScale()
		{
			return GetObjectScale() * actionscale;
		}

		#endregion
	}
}
