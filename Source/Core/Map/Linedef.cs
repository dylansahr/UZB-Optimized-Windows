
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
using System.Linq;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Geometry;
using System.Drawing;
using CodeImp.DoomBuilder.IO;

#endregion

namespace CodeImp.DoomBuilder.Map
{
	public sealed class Linedef : SelectableElement, IMultiTaggedMapElement
	{
		#region ================== Constants

		public const double SIDE_POINT_DISTANCE = 0.01;
		public const int NUM_ARGS = 10;
		public const int NUM_STRING_ARGS = 2;
		public const string SRB2_INVISIBLE_FOF_PREVIEW_ALPHA_FIELD = "user_uzb_invisiblefofalpha";

		#endregion

		#region ================== Variables

		private MapSet map;

		private LinkedListNode<Linedef> startvertexlistitem;
		private LinkedListNode<Linedef> endvertexlistitem;
		private LinkedListNode<Linedef> selecteditem;
		
		private Vertex start;
		private Vertex end;
		
		private Sidedef front;
		private Sidedef back;

		private bool updateneeded;
		private double lengthsq;
		private double lengthsqinv;
		private double length;
		private double lengthinv;
		private double angle;
		private RectangleF rect;
		private bool impassableflag;
		
		private Dictionary<string, bool> flags;
		private ushort rawflags;
		private int action;
		private int activate;
		private List<int> tags;
		private int[] args;
		private bool frontinterior;
		private int colorPresetIndex;

		private int serializedindex;

        private int lastProcessed;
		
		#endregion

		#region ================== Properties

		public MapSet Map { get { return map; } }
		public Vertex Start { get { return start; } }
		public Vertex End { get { return end; } }
		public Sidedef Front { get { return front; } }
		public Sidedef Back { get { return back; } }
		public Line2D Line { get { return new Line2D(start.Position, end.Position); } }
		internal Dictionary<string, bool> Flags { get { return flags; } }
		public ushort RawFlags { get { return rawflags; } }
		public int Action { get { return action; } set { BeforePropsChange(); action = value; UpdateColorPreset(); } }
		public int Activate { get { return activate; } set { BeforePropsChange(); activate = value; UpdateColorPreset(); } }

		public int Tag { get { return tags[0]; } set { BeforePropsChange(); tags[0] = value; if((value < General.Map.FormatInterface.MinTag) || (value > General.Map.FormatInterface.MaxTag)) throw new ArgumentOutOfRangeException("Tag", "Invalid tag number"); } }
		public List<int> Tags { get { return tags; } set { BeforePropsChange(); tags = value; } }
		public double LengthSq { get { return lengthsq; } }
		public double Length { get { return length; } }
		public double LengthInv { get { return lengthinv; } }
		public double Angle { get { return angle; } }
		public int AngleDeg { get { return (int)(angle * Angle2D.PIDEG); } }
		public RectangleF Rect { get { return rect; } }
		public int[] Args { get { return args; } }
		public int GetSRB2InvisibleFOFPreviewAlpha()
		{
			return General.Clamp(Fields.GetValue(SRB2_INVISIBLE_FOF_PREVIEW_ALPHA_FIELD,
				General.Settings.SRB2InvisibleFOFAlpha), 0, 255);
		}
		internal int SerializedIndex { get { return serializedindex; } set { serializedindex = value; } }
        internal int LastProcessed { get { return lastProcessed; } set { lastProcessed = value; } }
        internal bool FrontInterior { get { return frontinterior; } set { frontinterior = value; } }
		internal bool ImpassableFlag { get { return impassableflag; } }
		internal int ColorPresetIndex { get { return colorPresetIndex; } }
		internal bool ExtraFloorFlag;
		
		#endregion

		#region ================== Constructor / Disposer

		internal Linedef(MapSet map, int listindex, Vertex start, Vertex end)
		{
			this.elementtype = MapElementType.LINEDEF;
			this.map = map;
			this.listindex = listindex;
			this.updateneeded = true;
			this.args = new int[NUM_ARGS];
			this.tags = new List<int> { 0 };
			this.flags = new Dictionary<string, bool>(StringComparer.Ordinal);
			this.colorPresetIndex = -1;
			
			this.start = start;
			this.startvertexlistitem = start.AttachLinedefP(this);
			this.end = end;
			this.endvertexlistitem = end.AttachLinedefP(this);
			
			if(map == General.Map.Map)
				General.Map.UndoRedo.RecAddLinedef(this);
			
			GC.SuppressFinalize(this);
		}
		
		public override void Dispose()
		{
			if(!isdisposed)
			{
				isdisposed = true;

				if((front != null) && map.AutoRemove) front.Dispose(); else AttachFrontP(null);
				if((back != null) && map.AutoRemove) back.Dispose(); else AttachBackP(null);
				
				if(map == General.Map.Map)
					General.Map.UndoRedo.RecRemLinedef(this);

				map.RemoveLinedef(listindex);
				
				if(startvertexlistitem != null) start.DetachLinedefP(startvertexlistitem);
				startvertexlistitem = null;
				start = null;
				if(endvertexlistitem != null) end.DetachLinedefP(endvertexlistitem);
				endvertexlistitem = null;
				end = null;
				
				start = null;
				end = null;
				front = null;
				back = null;
				map = null;

				isdisposed = false;

				base.Dispose();
			}
		}

		#endregion

		#region ================== Management
		
		protected override void BeforePropsChange()
		{
			if(map == General.Map.Map)
				General.Map.UndoRedo.RecPrpLinedef(this);
		}
		
		new internal void ReadWrite(IReadWriteStream s)
		{
			if(!s.IsWriting)
			{
				BeforePropsChange();
				updateneeded = true;
			}
			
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

			s.rwInt(ref action);
			s.rwInt(ref activate);

			if(s.IsWriting)
			{
				s.wInt(tags.Count);
				foreach(int tag in tags) s.wInt(tag);
			}
			else
			{
				int c; s.rInt(out c);
				tags = new List<int>(c);
				for(int i = 0; i < c; i++) 
				{
					int t; s.rInt(out t);
					tags.Add(t);
				}
			}

			for(int i = 0; i < args.Length; i++) s.rwInt(ref args[i]);

			if(!s.IsWriting) UpdateColorPreset();
		}

		internal bool ReadUndoProperties(DeserializerStream stream)
		{
			Dictionary<string, bool> previousflags = flags;
			UniFields previousfields = Fields;
			List<int> previoustags = tags;
			int[] previousargs = (int[])args.Clone();
			int previousaction = action;
			int previousactivate = activate;

			ReadWrite(stream);

			if(action != previousaction || activate != previousactivate || !tags.SequenceEqual(previoustags)
				|| !args.SequenceEqual(previousargs) || Fields.Count != previousfields.Count)
				return false;
			foreach(KeyValuePair<string, UniValue> field in previousfields)
			{
				if(!Fields.TryGetValue(field.Key, out UniValue value)
					|| value.Type != field.Value.Type || !Equals(value.Value, field.Value.Value))
					return false;
			}

			string upper = General.Map.Config.UpperUnpeggedFlag;
			string lower = General.Map.Config.LowerUnpeggedFlag;
			foreach(string flag in previousflags.Keys.Concat(flags.Keys))
			{
				if(flag == upper || flag == lower) continue;
				if((previousflags.TryGetValue(flag, out bool wasSet) && wasSet) != IsFlagSet(flag)) return false;
			}
			return true;
		}

		public void SetStartVertex(Vertex v)
		{
			if(map == General.Map.Map)
				General.Map.UndoRedo.RecRefLinedefStart(this);
			
			if(startvertexlistitem != null) start.DetachLinedefP(startvertexlistitem);
			startvertexlistitem = null;
			start = v;
			if(start != null) startvertexlistitem = start.AttachLinedefP(this);
			this.updateneeded = true;
		}

		public void SetEndVertex(Vertex v)
		{
			if(map == General.Map.Map)
				General.Map.UndoRedo.RecRefLinedefEnd(this);

			if(endvertexlistitem != null) end.DetachLinedefP(endvertexlistitem);
			endvertexlistitem = null;
			end = v;
			if(end != null) endvertexlistitem = end.AttachLinedefP(this);
			this.updateneeded = true;
		}

		internal void DetachVertexP(Vertex v)
		{
			if(v == start)
			{
				if(startvertexlistitem != null) start.DetachLinedefP(startvertexlistitem);
				startvertexlistitem = null;
				start = null;
			}
			else if(v == end)
			{
				if(endvertexlistitem != null) end.DetachLinedefP(endvertexlistitem);
				endvertexlistitem = null;
				end = null;
			}
			else 
				throw new Exception("Specified Vertex is not attached to this Linedef.");
		}
		
		public void CopyPropertiesTo(Linedef l)
		{
			l.BeforePropsChange();
			
			l.action = action;
			l.args = (int[])args.Clone();
			l.flags = new Dictionary<string, bool>(flags);
			l.rawflags = rawflags;
			l.tags = new List<int>(tags);
			l.updateneeded = true;
			l.activate = activate;
			l.impassableflag = impassableflag;
			l.UpdateColorPreset();
			base.CopyPropertiesTo(l);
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
			foreach (string fname in General.Map.Config.LinedefFlags.Keys)
			{
				if (ushort.TryParse(fname, out ushort fnum))
				{
					flags[fname] = (rawflags & fnum) == fnum;
				}
			}
		}

		internal void AttachFront(Sidedef s)
		{
			if(map == General.Map.Map)
				General.Map.UndoRedo.RecRefLinedefFront(this);
			
			AttachFrontP(s);
		}
		
		internal void AttachFrontP(Sidedef s)
		{
			front = s;
			if(front != null) front.SetLinedefP(this);
			updateneeded = true;
		}

		internal void AttachBack(Sidedef s)
		{
			if(map == General.Map.Map)
				General.Map.UndoRedo.RecRefLinedefBack(this);

			AttachBackP(s);
		}
		
		internal void AttachBackP(Sidedef s)
		{
			back = s;
			if(back != null) back.SetLinedefP(this);
			updateneeded = true;
		}

		internal void DetachSidedefP(Sidedef s)
		{
			if(front == s)
			{
				if(front != null) front.SetLinedefP(null);
				front = null;
				updateneeded = true;
			}
			else if(back == s)
			{
				if(back != null) back.SetLinedefP(null);
				back = null;
				updateneeded = true;
			}
		}
		
		public void UpdateCache()
		{
			if(updateneeded)
			{
				Vector2D delta = end.Position - start.Position;

				lengthsq = delta.GetLengthSq();
				length = Math.Sqrt(lengthsq);
				if(length > 0.0) lengthinv = 1.0 / length; else lengthinv = 1.0 / 0.0000000001;
				if(lengthsq > 0.0) lengthsqinv = 1.0 / lengthsq; else lengthsqinv = 1.0 / 0.0000000001;
				angle = delta.GetAngle();
				double l = Math.Min(start.Position.x, end.Position.x);
				double t = Math.Min(start.Position.y, end.Position.y);
				double r = Math.Max(start.Position.x, end.Position.x);
				double b = Math.Max(start.Position.y, end.Position.y);
				rect = new RectangleF((float)l, (float)t, (float)(r - l), (float)(b - t));
				
				impassableflag = IsFlagSet(General.Map.Config.ImpassableFlag);

				UpdateColorPreset();
				
				updateneeded = false;
			}
		}

		public void NeedUpdate()
		{
			updateneeded = true;

			if(front != null) front.Sector.UpdateNeeded = true;
			if(back != null) back.Sector.UpdateNeeded = true;
		}
		
		internal void TranslateToUDMF(Type previousmapformatinterfacetype)
		{
			int bits = activate;
			int flagbit;
			foreach(KeyValuePair<string, bool> f in flags)
				if(int.TryParse(f.Key, out flagbit) && f.Value) bits |= flagbit;
			
			flags.Clear();

			if(action != 0 && activate == 0 && !string.IsNullOrEmpty(General.Map.Config.DefaultLinedefActivationFlag)) 
				flags[General.Map.Config.DefaultLinedefActivationFlag] = true;

			foreach(FlagTranslation f in General.Map.Config.LinedefFlagsTranslation)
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
					{
						if(!flags.ContainsKey(f.Fields[i]))
							flags[f.Fields[i]] = !f.FieldValues[i];
					}
				}
			}

			if(previousmapformatinterfacetype == typeof(HexenMapSetIO)) 
			{
				switch(Action) 
				{
					case 121:
						tags[0] = args[0] + args[4] * 256;

						ConvertArgToFlags(1);

						action = 0;
						for(int i = 0; i < args.Length; i++) args[i] = 0;
						break;

					case 208:
						tags[0] = args[0];

						ConvertArgToFlags(3);
						break;

					case 1: ConvertArgToTag(3, true); break;
					case 5: ConvertArgToTag(4, true); break;
					case 181: ConvertArgToTag(2, true); break;
					case 215: ConvertArgToTag(0, true); break;
					case 222: ConvertArgToTag(0, false); break;

					case 160:
						if((args[1] & 8) == 8)
						{
							tags[0] = args[4];
							args[1] &= ~8;
						}
						else
						{
							args[0] += args[4] * 256;
						}

						args[4] = 0;
						break;
				}
			}

			impassableflag = IsFlagSet(General.Map.Config.ImpassableFlag);

			UpdateColorPreset();
		}
		
		internal void TranslateFromUDMF()
		{
			this.Fields.Clear();
			ExtraFloorFlag = false;
			
			Dictionary<string, bool> oldfields = new Dictionary<string, bool>(flags);

			flags.Clear();
			foreach(KeyValuePair<string, string> f in General.Map.Config.LinedefFlags)
			{
				int flagbit;
				if(int.TryParse(f.Key, out flagbit))
				{
					foreach(FlagTranslation ft in General.Map.Config.LinedefFlagsTranslation)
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
			
			foreach(LinedefActivateInfo a in General.Map.Config.LinedefActivates)
			{
				bool foundactivation = false;
				foreach(FlagTranslation ft in General.Map.Config.LinedefFlagsTranslation)
				{
					if(ft.Flag == a.Index)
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
							activate = a.Index;
							foundactivation = true;
							break;
						}
					}
				}
				if(foundactivation) break;
			}

			if(General.Map.FormatInterface is HexenMapSetIO)
			{
				switch(action)
				{
					case 208:
						if(tags[0] < General.Map.FormatInterface.MinArgument || tags[0] > General.Map.FormatInterface.MaxArgument)
						{
							string message = "Linedef " + Index + ": unable to convert Tag (" + tags[0] + ") to LineID because it's outside of supported argument range [" + General.Map.FormatInterface.MinArgument + ".." + General.Map.FormatInterface.MaxArgument + "].";
							General.ErrorLogger.Add(new MapElementErrorItem(ErrorType.Warning, this, message));
						}
						else
						{
							args[0] = tags[0];
						}

						ConvertFlagsToArg(oldfields, 3);
						break;

					case 1: ConvertTagToArg(3); break;
					case 5: ConvertTagToArg(4); break;
					case 181: ConvertTagToArg(2); break;
					case 215: ConvertTagToArg(0); break;
					case 222: ConvertTagToArg(0); break;

					case 160:
						if(args[0] > General.Map.FormatInterface.MaxArgument)
						{
							int hitag = args[0] / 256;
							int lotag = args[0] % 256;

							args[0] = lotag;
							args[4] = hitag;

							if(tags[0] != 0)
							{
								string message = "Linedef " + Index + ": unable to convert Tag (" + tags[0] + ") to LineID, because target sector tag (arg0) is greater than " + General.Map.FormatInterface.MaxArgument + ".";
								General.ErrorLogger.Add(new MapElementErrorItem(ErrorType.Warning, this, message));
							}
						}
						else if(args[0] < General.Map.FormatInterface.MinArgument) 
						{
							string message = "Linedef " + Index + ": unable to convert arg0 (" + args[0] + "), because it's outside of supported argument range [" + General.Map.FormatInterface.MinArgument + ".." + General.Map.FormatInterface.MaxArgument + "].";
							General.ErrorLogger.Add(new MapElementErrorItem(ErrorType.Warning, this, message));
						} 
						else if(tags[0] > General.Map.FormatInterface.MinArgument)
						{
							if(tags[0] > General.Map.FormatInterface.MaxArgument)
							{
								string message = "Linedef " + Index + ": unable to convert Tag (" + tags[0] + ") to LineID, because linedef tag is greater than " + General.Map.FormatInterface.MaxArgument + ".";
								General.ErrorLogger.Add(new MapElementErrorItem(ErrorType.Warning, this, message));
							}
							else
							{
								args[4] = tags[0];
								args[1] |= 8;
							}
						}
						break;

					default:
						if(tags[0] > General.Map.FormatInterface.MaxArgument)
						{
							if(action != 0)
							{
								string message = "Linedef " + Index + ": unable to convert Tag (" + tags[0] + ") to LineID, because linedef already has an action.";
								General.ErrorLogger.Add(new MapElementErrorItem(ErrorType.Warning, this, message));
							}
							else
							{
								int hiid = tags[0] / 256;
								int loid = tags[0] % 256;

								action = 121;
								args[0] = loid;
								args[4] = hiid;
								ConvertFlagsToArg(oldfields, 1);
							}
						} 
						else if(tags[0] < General.Map.FormatInterface.MinArgument) 
						{
							string message = "Linedef " + Index + ": unable to convert Tag (" + tags[0] + ") to LineID, because it's outside of supported argument range [" + General.Map.FormatInterface.MinArgument + ".." + General.Map.FormatInterface.MaxArgument + "].";
							General.ErrorLogger.Add(new MapElementErrorItem(ErrorType.Warning, this, message));
						}
						break;
				}

				tags[0] = 0;
			}

			impassableflag = IsFlagSet(General.Map.Config.ImpassableFlag);

			UpdateColorPreset();
		}

		private void ConvertArgToTag(int argnum, bool cleararg) 
		{
			tags[0] = args[argnum];

			if(cleararg) args[argnum] = 0;
		}

		private void ConvertTagToArg(int argnum) 
		{
			if(tags[0] < General.Map.FormatInterface.MinArgument || tags[0] > General.Map.FormatInterface.MaxArgument)
			{
				General.ErrorLogger.Add(ErrorType.Warning, "Linedef " + Index + ": unable to convert Tag (" + tags[0] + ") to LineID because it's outside of supported argument range [" + General.Map.FormatInterface.MinArgument + ".." + General.Map.FormatInterface.MaxArgument + "].");
			}
			else
			{
				args[argnum] = tags[0];
			}
		}

		private void ConvertArgToFlags(int argnum) 
		{
			if(args[argnum] == 0) return;

			if((args[argnum] & 1) == 1) flags["zoneboundary"] = true;
			if((args[argnum] & 2) == 2) flags["jumpover"] = true;
			if((args[argnum] & 4) == 4) flags["blockfloaters"] = true;
			if((args[argnum] & 8) == 8) flags["clipmidtex"] = true;
			if((args[argnum] & 16) == 16) flags["wrapmidtex"] = true;
			if((args[argnum] & 32) == 32) flags["midtex3d"] = true;
			if((args[argnum] & 64) == 64) flags["checkswitchrange"] = true;
			if((args[argnum] & 128) == 128) flags["firstsideonly"] = true;

			args[argnum] = 0;
		}

		private void ConvertFlagsToArg(Dictionary<string, bool> oldflags, int argnum)
		{
			int bits = 0;
			if(oldflags.ContainsKey("zoneboundary") && oldflags["zoneboundary"]) bits &= 1;
			if(oldflags.ContainsKey("jumpover") && oldflags["jumpover"]) bits &= 2;
			if(oldflags.ContainsKey("blockfloaters") && oldflags["blockfloaters"]) bits &= 4;
			if(oldflags.ContainsKey("clipmidtex") && oldflags["clipmidtex"]) bits &= 8;
			if(oldflags.ContainsKey("wrapmidtex") && oldflags["wrapmidtex"]) bits &= 16;
			if(oldflags.ContainsKey("midtex3d") && oldflags["midtex3d"]) bits &= 32;
			if(oldflags.ContainsKey("checkswitchrange") && oldflags["checkswitchrange"]) bits &= 64;
			if(oldflags.ContainsKey("firstsideonly") && oldflags["firstsideonly"]) bits &= 128;
			
			args[argnum] = bits;
		}

		protected override void DoSelect()
		{
			base.DoSelect();
			selecteditem = map.SelectedLinedefs.AddLast(this);
		}

		protected override void DoUnselect()
		{
			base.DoUnselect();
			if(selecteditem.List != null) selecteditem.List.Remove(selecteditem);
			selecteditem = null;
		}
		
		#endregion
		
		#region ================== Methods

		public bool HasActionPlaneAlign()
		{
			return Action > 0 && General.Map.Config.GetLinedefActionInfo(Action).Id?.ToLowerInvariant() == "plane_align";
		}

		public bool HasSkyTransfer()
		{
			return HasSkyTransferStaticInit() ||
				General.Map.Config.GetLinedefActionInfo(Action).ErrorCheckerExemptions.RequiresUpperTexture;
		}

		public bool HasSkyTransferStaticInit()
		{
			return General.Map.Config.GetLinedefActionInfo(Action).Id?.ToLowerInvariant() == "static_init" &&
				Args[1] == 255;
		}

		public bool IsAssociatedWith(Linedef ld)
		{
			LinedefActionInfo actioninfo;

			return this != ld &&
				Action > 0 &&
				ld.Tag > 0 &&
				tags.Contains(ld.Tag) &&
				(actioninfo = General.Map.Config.GetLinedefActionInfo(Action)).LineToLineTag &&
				(!actioninfo.LineToLineSameAction || Action == ld.Action);
		}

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

				if(flagname == General.Map.Config.ImpassableFlag) impassableflag = value;

				UpdateColorPreset();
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
			impassableflag = false;

			UpdateColorPreset();
		}
		
		public void FlipVertices()
		{
			General.Map.Map.AutoRemove = false;

			Vertex oldstart = start;
			Vertex oldend = end;
			SetStartVertex(oldend);
			SetEndVertex(oldstart);

			General.Map.Map.AutoRemove = true;
			
			frontinterior = !frontinterior;

			NeedUpdate();
			General.Map.IsChanged = true;
		}

		public void FlipSidedefs()
		{
			FlipSidedefs(false);
		}
		public void FlipSidedefs(bool correctsectors)
		{
			Sidedef oldfront = front;
			Sidedef oldback = back;
			AttachFront(oldback);
			AttachBack(oldfront);

			if (correctsectors)
			{
				Sector old = back.Sector;
				back.SetSector(front.Sector);
				front.SetSector(old);
			}

			General.Map.IsChanged = true;
		}
		
		public Vector2D GetSidePoint(bool front)
		{
			Vector2D n = new Vector2D();
			n.x = (end.Position.x - start.Position.x) * lengthinv * SIDE_POINT_DISTANCE;
			n.y = (end.Position.y - start.Position.y) * lengthinv * SIDE_POINT_DISTANCE;

			if(front)
			{
				n.x = -n.x;
				n.y = -n.y;
			}

			Vector2D p = new Vector2D();
			p.x = start.Position.x + (end.Position.x - start.Position.x) * 0.5 - n.y;
			p.y = start.Position.y + (end.Position.y - start.Position.y) * 0.5 + n.x;

			return p;
		}

		public Vector2D GetCenterPoint()
		{
			return start.Position + (end.Position - start.Position) * 0.5;
		}
		
		public void ApplySidedFlags()
		{
			if((front != null) && (back != null))
			{
				SetFlag(General.Map.Config.SingleSidedFlag, false);
				SetFlag(General.Map.Config.DoubleSidedFlag, true);
			}
			else
			{
				SetFlag(General.Map.Config.SingleSidedFlag, true);
				SetFlag(General.Map.Config.DoubleSidedFlag, false);
			}
			
			General.Map.IsChanged = true;
		}

		public List<Vector2D> GetGridIntersections()
		{
			return GetGridIntersections(0.0);
		}

		
		public List<Vector2D> GetGridIntersections(double gridrotation, double gridoriginx = 0.0, double gridoriginy = 0.0) 
		{
			return GetGridIntersections(new Vector2D(), gridrotation, gridoriginx, gridoriginy);
		}

		public List<Vector2D> GetGridIntersections(Vector2D gridoffset, double gridrotation = 0.0, double gridoriginx = 0.0, double gridoriginy = 0.0)
		{
			List<Vector2D> coords = new List<Vector2D>();
			Vector2D v = new Vector2D();
			double minx, maxx, miny, maxy;
			bool reversex, reversey;

			Vector2D v1 = start.Position;
			Vector2D v2 = end.Position;

			bool transformed = Math.Abs(gridrotation) > 1e-4 || Math.Abs(gridoriginx) > 1e-4 || Math.Abs(gridoriginy) > 1e-4;
			if (transformed)
			{
				v1 = (v1 - new Vector2D(gridoriginx, gridoriginy)).GetRotated(-gridrotation);
				v2 = (v2 - new Vector2D(gridoriginx, gridoriginy)).GetRotated(-gridrotation);
			}
			
			if(v1.x > v2.x)
			{
				minx = v2.x;
				maxx = v1.x;
				reversex = true;
			}
			else
			{
				minx = v1.x;
				maxx = v2.x;
				reversex = false;
			}

			if(v1.y > v2.y)
			{
				miny = v2.y;
				maxy = v1.y;
				reversey = true;
			}
			else
			{
				miny = v1.y;
				maxy = v2.y;
				reversey = false;
			}

			double gx = General.Map.Grid.GetHigher(minx) + gridoffset.x;
			if(gx < maxx)
			{
				for(; gx < maxx; gx += General.Map.Grid.GridSizeF)
				{
					double u = (gx - minx) / (maxx - minx);
					if(reversex) u = 1.0 - u;
					v.x = gx;
					v.y = v1.y + (v2.y - v1.y) * u;
					coords.Add(v);
				}
			}

			double gy = General.Map.Grid.GetHigher(miny) + gridoffset.y;
			if(gy < maxy)
			{
				for(; gy < maxy; gy += General.Map.Grid.GridSizeF)
				{
					double u = (gy - miny) / (maxy - miny);
					if(reversey) u = 1.0 - u;
					v.x = v1.x + (v2.x - v1.x) * u;
					v.y = gy;
					coords.Add(v);
				}
			}

			if (transformed)
			{
				for (int i = 0; i < coords.Count; i++)
				{
					coords[i] = coords[i].GetRotated(gridrotation) + new Vector2D(gridoriginx, gridoriginy);
				}
			}
			
			return coords;
		}
		
		public Vector2D NearestOnLine(Vector2D pos)
		{
			double u = Line2D.GetNearestOnLine(start.Position, end.Position, pos);
			if(u < 0.0) u = 0.0; else if(u > 1.0) u = 1.0;
			return Line2D.GetCoordinatesAt(start.Position, end.Position, u);
		}

		public double SafeDistanceToSq(Vector2D p, bool bounded)
		{
			Vector2D v1 = start.Position;
			Vector2D v2 = end.Position;

			double u = ((p.x - v1.x) * (v2.x - v1.x) + (p.y - v1.y) * (v2.y - v1.y)) * lengthsqinv;

			if (bounded)
			{
				double endpointinset = SIDE_POINT_DISTANCE * lengthinv;
				if(endpointinset >= 0.5)
				{
					u = Math.Max(0, Math.Min(1.0, u));
				}
				else
				{
					u = Math.Max(endpointinset, Math.Min(1.0 - endpointinset, u));
				}
			}


			double ldx = p.x - (v1.x + u * (v2.x - v1.x));
			double ldy = p.y - (v1.y + u * (v2.y - v1.y));
			return ldx * ldx + ldy * ldy;
		}

		public double SafeDistanceTo(Vector2D p, bool bounded)
		{
			return Math.Sqrt(SafeDistanceToSq(p, bounded));
		}

		public double DistanceToSq(Vector2D p, bool bounded)
		{
			Vector2D v1 = start.Position;
			Vector2D v2 = end.Position;

			double u = ((p.x - v1.x) * (v2.x - v1.x) + (p.y - v1.y) * (v2.y - v1.y)) * lengthsqinv;

			if(bounded) if(u < 0.0) u = 0.0; else if(u > 1.0) u = 1.0;
			
			Vector2D i = v1 + u * (v2 - v1);

			double ldx = p.x - i.x;
			double ldy = p.y - i.y;
			return ldx * ldx + ldy * ldy;
		}

		public double DistanceTo(Vector2D p, bool bounded)
		{
			return Math.Sqrt(DistanceToSq(p, bounded));
		}

		public double SideOfLine(Vector2D p)
		{
			Vector2D v1 = start.Position;
			Vector2D v2 = end.Position;
			
			return (p.y - v1.y) * (v2.x - v1.x) - (p.x - v1.x) * (v2.y - v1.y);
		}

		public Linedef Split(Vertex v)
		{
			Sidedef nsd;

			Linedef nl = map.CreateLinedef(v, end);
			if(nl == null) return null;
			CopyPropertiesTo(nl);
			SetEndVertex(v);
			nl.Selected = this.Selected;
			nl.marked = this.marked;
			nl.ExtraFloorFlag = this.ExtraFloorFlag;
			
			if(front != null)
			{
				nsd = map.CreateSidedef(nl, true, front.Sector);
				if(nsd == null) return null;
				front.CopyPropertiesTo(nsd);
				nsd.Marked = front.Marked;
			}

			if(back != null)
			{
				nsd = map.CreateSidedef(nl, false, back.Sector);
				if(nsd == null) return null;
				back.CopyPropertiesTo(nsd);
				nsd.Marked = back.Marked;
			}

			AdjustSplitCoordinates(this, nl, General.Settings.SplitLineBehavior);

			General.Map.IsChanged = true;
			return nl;
		}
		
		public bool Join(Linedef other)
		{
			bool otherwas2s = ((other.Front != null) && (other.Back != null));
			bool thiswas2s = ((this.Front != null) && (this.Back != null));
			
			Sector otherfs = (other.front != null ? other.front.Sector : null);
			Sector otherbs = (other.back != null ? other.back.Sector : null);
			Sector thisfs = (this.front != null ? this.front.Sector : null);
			Sector thisbs = (this.back != null ? this.back.Sector : null);

			if((thisfs == null) && (thisbs == null))
			{
			}
			else if((otherfs == null) && (otherbs == null))
			{
				if(this.Start == other.Start)
				{
					if(!JoinChangeSidedefs(other, true, front)) return false;
					if(!JoinChangeSidedefs(other, false, back)) return false;
				}
				else
				{
					if(!JoinChangeSidedefs(other, false, front)) return false;
					if(!JoinChangeSidedefs(other, true, back)) return false;
				}

				this.CopyPropertiesTo(other);
			}
			else
			{
				if((otherfs != null) && (otherfs == thisfs))
				{
					if(other.front != null) other.front.AddTexturesTo(this.back);
					if(this.front != null) this.front.AddTexturesTo(other.back);

					if(!JoinChangeSidedefs(other, true, back)) return false;
				}
				else if((otherbs != null) && (otherbs == thisbs))
				{
					if(other.back != null) other.back.AddTexturesTo(this.front);
					if(this.back != null) this.back.AddTexturesTo(other.front);

					if(!JoinChangeSidedefs(other, false, front)) return false;
				}
				else if((otherfs != null) && (otherfs == thisbs))
				{
					if(other.front != null) other.front.AddTexturesTo(this.front);
					if(this.back != null) this.back.AddTexturesTo(other.back);

					if(!JoinChangeSidedefs(other, true, front)) return false;
				}
				else if((otherbs != null) && (otherbs == thisfs))
				{
					if(other.back != null) other.back.AddTexturesTo(this.back);
					if(this.front != null) this.front.AddTexturesTo(other.front);

					if(!JoinChangeSidedefs(other, false, back)) return false;
				}
				else
				{
					if(other.back == null)
					{
						if(this.start == other.end)
						{
							if(this.back != null) this.back.AddTexturesTo(other.front);

							if(!JoinChangeSidedefs(other, false, front)) return false;
						}
						else
						{
							if(this.front != null) this.front.AddTexturesTo(other.front);

							if(!JoinChangeSidedefs(other, false, back)) return false;
						}
					}
					else if(this.back == null)
					{
						if(other.start == this.end)
						{
							if(otherbs == null)
							{
								if(other.back != null) other.back.AddTexturesTo(this.front);

								if(!JoinChangeSidedefs(other, false, front)) return false;
							}
						}
						else
						{
							if(otherfs == null)
							{
								if(other.front != null) other.front.AddTexturesTo(this.front);

								if(!JoinChangeSidedefs(other, true, front)) return false;
							}
						}
					}
					else
					{
						if(this.start == other.end)
						{
							if(other.back != null) other.back.AddTexturesTo(this.front);
							if(this.back != null) this.back.AddTexturesTo(other.front);

							if(!JoinChangeSidedefs(other, false, front)) return false;
						}
						else
						{
							if(other.back != null) other.back.AddTexturesTo(this.back);
							if(this.front != null) this.front.AddTexturesTo(other.front);

							if(!JoinChangeSidedefs(other, false, back)) return false;
						}
					}
				}
				
				if( (!otherwas2s && (other.Front != null && other.Back != null)) ||
					 (otherwas2s && (other.Front == null || other.Back == null)) )
					other.ApplySidedFlags();
				
				if(other.front != null) other.front.RemoveUnneededTextures(!(otherwas2s && thiswas2s));
				if(other.back != null) other.back.RemoveUnneededTextures(!(otherwas2s && thiswas2s));
			}
			
			if(this.Selected) other.Selected = true;
			if(this.marked) other.marked = true;
			
			this.Dispose();
			General.Map.IsChanged = true;
			return true;
		}
		
		private bool JoinChangeSidedefs(Linedef target, bool front, Sidedef newside)
		{
			if(front)
			{
				if(target.front != null) target.front.Dispose();
			}
			else
			{
				if(target.back != null) target.back.Dispose();
			}
			
			if(newside != null)
			{
				Sidedef sd = map.CreateSidedef(target, front, newside.Sector);
				if(sd == null) return false;
				newside.CopyPropertiesTo(sd);
				sd.Marked = newside.Marked;
			}

			return true;
		}

		internal void UpdateColorPreset() 
		{
			for(int i = 0; i < General.Map.ConfigSettings.LinedefColorPresets.Length; i++) 
			{
				if(General.Map.ConfigSettings.LinedefColorPresets[i].Matches(this)) 
				{
					colorPresetIndex = i;
					return;
				}
			}
			colorPresetIndex = -1;
		}

		/// <summary>
		/// Changes the linedef's index to a new index.
		/// </summary>
		/// <param name="newindex">The new index to set</param>
		public void ChangeIndex(int newindex)
		{
			General.Map.UndoRedo.RecIndexLinedef(Index, newindex);
			map?.ChangeLindefIndex(Index, newindex);
		}

		public override string ToString()
		{
#if DEBUG
			string starttext = (start != null ? " (" + start : string.Empty);
			string endtext = (end != null ? ", " + end + ")" : string.Empty);
			return "Linedef " + listindex + (marked ? " (marked)" : "") + starttext + endtext;
#else
			return "Linedef " + listindex;
#endif
		}
		
		#endregion

		#region ================== Changes
		
		public void Update(Dictionary<string, bool> flags, ushort rawflags, int activate, List<int> tags, int action, int[] args)
		{
			BeforePropsChange();
			
			this.flags = new Dictionary<string, bool>(flags);
			this.rawflags = rawflags;
			this.tags = new List<int>(tags);
			this.activate = activate;
			this.action = action;
			this.args = new int[NUM_ARGS];
			args.CopyTo(this.args, 0);
			this.updateneeded = true;
		}

		private static void AdjustSplitCoordinates(Linedef oldline, Linedef newline, SplitLineBehavior splitlinebehavior) 
		{
			switch(splitlinebehavior) 
			{
				case SplitLineBehavior.Interpolate:
					if(oldline.back != null) 
					{
						if((oldline.back.MiddleRequired() && oldline.back.LongMiddleTexture != MapSet.EmptyLongName) || oldline.back.HighRequired() || oldline.back.LowRequired()) 
						{
							int distance = (int)Vector2D.Distance(newline.start.Position, newline.end.Position);
							if(General.Map.UDMF && General.Map.Config.UseLocalSidedefTextureOffsets) 
							{
								if(distance != 0) oldline.back.SetUdmfTextureOffsetX(distance);
							} 
							else 
							{
								oldline.back.OffsetX += distance;
							}
						}
					}

					if(newline.front != null && ((newline.front.MiddleRequired() || newline.front.LongMiddleTexture != MapSet.EmptyLongName) || newline.front.HighRequired() || newline.front.LowRequired())) 
					{
						int distance = (int)Vector2D.Distance(oldline.start.Position, oldline.end.Position);
						if(General.Map.UDMF && General.Map.Config.UseLocalSidedefTextureOffsets) 
						{
							if(distance != 0) newline.front.SetUdmfTextureOffsetX(distance);
						} 
						else 
						{
							newline.front.OffsetX += distance;
						}
					}

					if((oldline.front != null) && (newline.front != null)) 
					{
						ImageData texture = null;

						if(newline.front.MiddleRequired() && newline.front.LongMiddleTexture != MapSet.EmptyLongName && General.Map.Data.GetTextureExists(newline.front.LongMiddleTexture)) 
							texture = General.Map.Data.GetTextureImage(newline.front.MiddleTexture);
						else if(newline.front.HighRequired() && newline.front.LongHighTexture != MapSet.EmptyLongName && General.Map.Data.GetTextureExists(newline.front.LongHighTexture)) 
							texture = General.Map.Data.GetTextureImage(newline.front.HighTexture);
						else if(newline.front.LowRequired() && newline.front.LongLowTexture != MapSet.EmptyLongName && General.Map.Data.GetTextureExists(newline.front.LongLowTexture)) 
							texture = General.Map.Data.GetTextureImage(newline.front.LowTexture);

						if(texture != null && texture.IsImageLoaded) 
							newline.front.OffsetX %= texture.Width;
					}

					if((oldline.back != null) && (newline.back != null)) 
					{
						ImageData texture = null;

						if(newline.back.MiddleRequired() && newline.back.LongMiddleTexture != MapSet.EmptyLongName && General.Map.Data.GetTextureExists(newline.back.LongMiddleTexture))
							texture = General.Map.Data.GetTextureImage(newline.back.MiddleTexture);
						else if(newline.back.HighRequired() && newline.back.LongHighTexture != MapSet.EmptyLongName && General.Map.Data.GetTextureExists(newline.back.LongHighTexture))
							texture = General.Map.Data.GetTextureImage(newline.back.HighTexture);
						else if(newline.back.LowRequired() && newline.back.LongLowTexture != MapSet.EmptyLongName && General.Map.Data.GetTextureExists(newline.back.LongLowTexture))
							texture = General.Map.Data.GetTextureImage(newline.back.LowTexture);

						if(texture != null && texture.IsImageLoaded) 
							newline.back.OffsetX %= texture.Width;
					}

					break;

				case SplitLineBehavior.CopyXY:
					if((oldline.front != null) && (newline.front != null)) 
					{
						newline.front.OffsetX = oldline.front.OffsetX;
						newline.front.OffsetY = oldline.front.OffsetY;

						if(General.Map.UDMF && General.Map.Config.UseLocalSidedefTextureOffsets) 
						{
							UniFields.SetFloat(newline.front.Fields, "offsetx_top", oldline.front.Fields.GetValue("offsetx_top", 0.0));
							UniFields.SetFloat(newline.front.Fields, "offsetx_mid", oldline.front.Fields.GetValue("offsetx_mid", 0.0));
							UniFields.SetFloat(newline.front.Fields, "offsetx_bottom", oldline.front.Fields.GetValue("offsetx_bottom", 0.0));

							UniFields.SetFloat(newline.front.Fields, "offsety_top", oldline.front.Fields.GetValue("offsety_top", 0.0));
							UniFields.SetFloat(newline.front.Fields, "offsety_mid", oldline.front.Fields.GetValue("offsety_mid", 0.0));
							UniFields.SetFloat(newline.front.Fields, "offsety_bottom", oldline.front.Fields.GetValue("offsety_bottom", 0.0));
						}
					}

					if((oldline.back != null) && (newline.back != null)) 
					{
						newline.back.OffsetX = oldline.back.OffsetX;
						newline.back.OffsetY = oldline.back.OffsetY;

						if(General.Map.UDMF && General.Map.Config.UseLocalSidedefTextureOffsets) 
						{
							UniFields.SetFloat(newline.back.Fields, "offsetx_top", oldline.back.Fields.GetValue("offsetx_top", 0.0));
							UniFields.SetFloat(newline.back.Fields, "offsetx_mid", oldline.back.Fields.GetValue("offsetx_mid", 0.0));
							UniFields.SetFloat(newline.back.Fields, "offsetx_bottom", oldline.back.Fields.GetValue("offsetx_bottom", 0.0));

							UniFields.SetFloat(newline.back.Fields, "offsety_top", oldline.back.Fields.GetValue("offsety_top", 0.0));
							UniFields.SetFloat(newline.back.Fields, "offsety_mid", oldline.back.Fields.GetValue("offsety_mid", 0.0));
							UniFields.SetFloat(newline.back.Fields, "offsety_bottom", oldline.back.Fields.GetValue("offsety_bottom", 0.0));
						}
					}
					break;

				case SplitLineBehavior.ResetXCopyY:
					if((oldline.front != null) && (newline.front != null)) 
					{
						newline.front.OffsetX = 0;
						newline.front.OffsetY = oldline.front.OffsetY;

						if(General.Map.UDMF && General.Map.Config.UseLocalSidedefTextureOffsets) 
						{
							UniFields.SetFloat(newline.front.Fields, "offsetx_top", 0.0);
							UniFields.SetFloat(newline.front.Fields, "offsetx_mid", 0.0);
							UniFields.SetFloat(newline.front.Fields, "offsetx_bottom", 0.0);
						}
					}

					if((oldline.back != null) && (newline.back != null)) 
					{
						newline.back.OffsetX = 0;
						newline.back.OffsetY = oldline.back.OffsetY;

						if(General.Map.UDMF && General.Map.Config.UseLocalSidedefTextureOffsets) 
						{
							UniFields.SetFloat(newline.back.Fields, "offsetx_top", 0.0);
							UniFields.SetFloat(newline.back.Fields, "offsetx_mid", 0.0);
							UniFields.SetFloat(newline.back.Fields, "offsetx_bottom", 0.0);

							UniFields.SetFloat(newline.back.Fields, "offsety_top", oldline.back.Fields.GetValue("offsety_top", 0.0));
							UniFields.SetFloat(newline.back.Fields, "offsety_mid", oldline.back.Fields.GetValue("offsety_mid", 0.0));
							UniFields.SetFloat(newline.back.Fields, "offsety_bottom", oldline.back.Fields.GetValue("offsety_bottom", 0.0));
						}
					}
					break;

				case SplitLineBehavior.ResetXY:
					if(newline.front != null) 
					{
						newline.front.OffsetX = 0;
						newline.front.OffsetY = 0;

						if(General.Map.UDMF && General.Map.Config.UseLocalSidedefTextureOffsets) 
						{
							UniFields.SetFloat(newline.front.Fields, "offsetx_top", 0.0);
							UniFields.SetFloat(newline.front.Fields, "offsetx_mid", 0.0);
							UniFields.SetFloat(newline.front.Fields, "offsetx_bottom", 0.0);

							UniFields.SetFloat(newline.front.Fields, "offsety_top", 0.0);
							UniFields.SetFloat(newline.front.Fields, "offsety_mid", 0.0);
							UniFields.SetFloat(newline.front.Fields, "offsety_bottom", 0.0);
						}
					}

					if(newline.back != null) 
					{
						newline.back.OffsetX = 0;
						newline.back.OffsetY = 0;

						if(General.Map.UDMF && General.Map.Config.UseLocalSidedefTextureOffsets) 
						{
							UniFields.SetFloat(newline.back.Fields, "offsetx_top", 0.0);
							UniFields.SetFloat(newline.back.Fields, "offsetx_mid", 0.0);
							UniFields.SetFloat(newline.back.Fields, "offsetx_bottom", 0.0);

							UniFields.SetFloat(newline.back.Fields, "offsety_top", 0.0);
							UniFields.SetFloat(newline.back.Fields, "offsety_mid", 0.0);
							UniFields.SetFloat(newline.back.Fields, "offsety_bottom", 0.0);
						}
					}
					break;
			}
		}

		#endregion
	}
}
