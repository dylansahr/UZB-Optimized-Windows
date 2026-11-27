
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
using System.Linq;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;
using CodeImp.DoomBuilder.Types;
using CodeImp.DoomBuilder.Windows;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	public class Association
	{
		private HashSet<int> tags;
		private Vector2D center;
		private UniversalType type;
		private int directlinktype;
		private Dictionary<string, List<Line3D>> eventlines;
		private IRenderer2D renderer;
		private SelectableElement element;
		private List<PixelColor> distinctcolors;
		private Font font;
		private Dictionary<string, Vector2D> textwidths;
		private Dictionary<string, List<TextLabel>> textlabels;

		private List<Thing> things;
		private List<Sector> sectors;
		private List<Linedef> linedefs;

		public HashSet<int> Tags { get { return tags; } }
		public Vector2D Center { get { return center; } }
		public UniversalType Type { get { return type; } }
		public int DirectLinkType { get { return directlinktype; } }
		public List<Thing> Things { get { return things; } }
		public List<Sector> Sectors { get { return sectors; } }
		public List<Linedef> Linedefs { get { return linedefs; } }
		public bool IsEmpty { get { return things.Count == 0 && sectors.Count == 0 && linedefs.Count == 0; } }

		public Association(IRenderer2D renderer)
		{
			this.tags = new HashSet<int> { 0 };
			this.renderer = renderer;

			things = new List<Thing>();
			sectors = new List<Sector>();
			linedefs = new List<Linedef>();
			eventlines = new Dictionary<string, List<Line3D>>();

			try
			{
				font = new Font(new FontFamily(General.Settings.TextLabelFontName), General.Settings.TextLabelFontSize, (General.Settings.TextLabelFontBold ? FontStyle.Bold : FontStyle.Regular));
			}
			catch (Exception)
			{
				font = ((MainForm)General.Interface).Font;
			}

			distinctcolors = new List<PixelColor>
			{
				General.Colors.InfoLine,
				PixelColor.FromInt(0x84d5a4).WithAlpha(255),
				PixelColor.FromInt(0xc059cb).WithAlpha(255),
				PixelColor.FromInt(0xd0533d).WithAlpha(255),
				PixelColor.FromInt(0xcea953).WithAlpha(255),
				PixelColor.FromInt(0x91d44b).WithAlpha(255),
				PixelColor.FromInt(0xcd5b89).WithAlpha(255),
				PixelColor.FromInt(0xa8b6c0).WithAlpha(255),
				PixelColor.FromInt(0x797ecb).WithAlpha(255),
				PixelColor.FromInt(0xffed6f).WithAlpha(255),
				PixelColor.FromInt(0xccebc5).WithAlpha(255),
				PixelColor.FromInt(0xbc80bd).WithAlpha(255),
				PixelColor.FromInt(0xfccde5).WithAlpha(255),
				PixelColor.FromInt(0x80b1d3).WithAlpha(255),
				PixelColor.FromInt(0xfdb462).WithAlpha(255),
				PixelColor.FromInt(0xb3de69).WithAlpha(255),
				PixelColor.FromInt(0xfb8072).WithAlpha(255),
				PixelColor.FromInt(0xbebada).WithAlpha(255),
				PixelColor.FromInt(0xffffb3).WithAlpha(255),
				PixelColor.FromInt(0x8dd3c7).WithAlpha(255),
			};
		}

		




		public void Set(SelectableElement element)
		{
			this.element = element;
			things = new List<Thing>();
			sectors = new List<Sector>();
			linedefs = new List<Linedef>();
			eventlines = new Dictionary<string, List<Line3D>>();

			if (element is Sector)
			{
				Sector s = element as Sector;
				center = (s.Labels.Count > 0 ? s.Labels[0].position : new Vector2D(s.BBox.X + s.BBox.Width / 2, s.BBox.Y + s.BBox.Height / 2));

				type = UniversalType.SectorTag;
				tags = new HashSet<int>(s.Tags);
			}
			else if(element is Linedef)
			{
				Linedef ld = element as Linedef;
				center = ld.GetCenterPoint();

				type = UniversalType.LinedefTag;
				tags = new HashSet<int>(ld.Tags);
			}
			else if(element is Thing)
			{
				Thing t = element as Thing;
				center = t.Position;

				ThingTypeInfo ti = General.Map.Data.GetThingInfoEx(t.Type);

				if (ti != null)
					directlinktype = ti.ThingLink;
				else
					directlinktype = 0;

				type = UniversalType.ThingTag;
				tags = new HashSet<int>(new int[] { t.Tag });
			}

			tags.Remove(0);

			GetAssociations();

			textwidths = new Dictionary<string, Vector2D>(eventlines.Count);
			textlabels = new Dictionary<string, List<TextLabel>>(eventlines.Count);

			foreach(KeyValuePair<string, List<Line3D>> kvp in eventlines)
			{
				SizeF size = General.Interface.MeasureString(kvp.Key, font);
				textwidths[kvp.Key] = new Vector2D(size.Width, size.Height);

				textlabels[kvp.Key] = new List<TextLabel>(kvp.Value.Count);

				for (int i = 0; i < kvp.Value.Count; i++)
				{
					TextLabel l = new TextLabel();
					l.AlignX = TextAlignmentX.Center;
					l.AlignY = TextAlignmentY.Middle;
					l.TransformCoords = true;
					l.Text = kvp.Key;

					textlabels[kvp.Key].Add(l);
				}

				textwidths[kvp.Key] = new Vector2D(textlabels[kvp.Key][0].TextSize.Width, textlabels[kvp.Key][0].TextSize.Height);
			}

			SetEventLineColors();
		}

		


		public void Clear()
		{
			tags = new HashSet<int>();
			things = new List<Thing>();
			sectors = new List<Sector>();
			linedefs = new List<Linedef>();
			eventlines = new Dictionary<string, List<Line3D>>();
		}

		


		private void GetAssociations()
		{
			Dictionary<int, HashSet<int>> actiontags = new Dictionary<int, HashSet<int>>();
			bool showforwardlabel = BuilderPlug.Me.EventLineLabelVisibility == 1 || BuilderPlug.Me.EventLineLabelVisibility == 3;
			bool showreverselabel = BuilderPlug.Me.EventLineLabelVisibility == 2 || BuilderPlug.Me.EventLineLabelVisibility == 3;

			if (tags.Count > 0 && element is Linedef)
			{
				Linedef ld = element as Linedef;

				if (ld.Action > 0)
				{
					foreach (Linedef otherlinedef in General.Map.Map.Linedefs)
					{
						if (ld.IsAssociatedWith(otherlinedef))
						{
							linedefs.Add(otherlinedef);

							AddLineToAction(showreverselabel ? GetActionDescription(ld) : string.Empty, center, otherlinedef.GetCenterPoint());
						}
					}
				}
			}

			if (General.Map.Config.LineTagIndicatesSectors)
			{
				if (tags.Count == 0)
					return;

				if (element is Linedef)
				{
					foreach (Sector s in General.Map.Map.Sectors)
					{
						if (tags.Contains(s.Tag))
						{
							Vector2D sectorcenter = (s.Labels.Count > 0 ? s.Labels[0].position : new Vector2D(s.BBox.X + s.BBox.Width / 2, s.BBox.Y + s.BBox.Height / 2));

							sectors.Add(s);

							AddLineToAction(showforwardlabel ? GetActionDescription(element) : string.Empty, center, sectorcenter);
						}
					}
				}
				else if(element is Sector)
				{
					foreach(Linedef ld in General.Map.Map.Linedefs)
					{
						if(tags.Contains(ld.Tag))
						{
							linedefs.Add(ld);

							AddLineToAction(showreverselabel ? GetActionDescription(ld) : string.Empty, ld.GetCenterPoint(), center);
						}
					}
				}

				return;
			}

			if (element is Linedef || element is Thing || element is Sector)
				actiontags = GetTagsByType();

			bool hassectortags = actiontags.ContainsKey((int)UniversalType.SectorTag);
			bool haslinedeftags = actiontags.ContainsKey((int)UniversalType.LinedefTag);
			bool hasthingtag = actiontags.ContainsKey((int)UniversalType.ThingTag);

			Dictionary<UDMFFieldAssociation, List<Sector>> fieldassocsectors = new Dictionary<UDMFFieldAssociation, List<Sector>>();

			foreach (Sector s in General.Map.Map.Sectors)
			{
				bool addforward = false;
				bool addreverse = false;

				if (s == element)
					continue;

				if (hassectortags && actiontags[(int)UniversalType.SectorTag].Overlaps(s.Tags))
					addforward = true;

				if (IsAssociatedToSector(s))
					addreverse = true;

				if (addforward || addreverse)
				{
					Vector2D sectorcenter = (s.Labels.Count > 0 ? s.Labels[0].position : new Vector2D(s.BBox.X + s.BBox.Width / 2, s.BBox.Y + s.BBox.Height / 2));

					sectors.Add(s);

					if (addforward)
						AddLineToAction(showforwardlabel ? GetActionDescription(element) : string.Empty, center, sectorcenter);

					if (addreverse)
						AddLineToAction(showreverselabel ? GetActionDescription(element) : string.Empty, sectorcenter, center);
				}

				foreach (UniversalFieldInfo ufi in General.Map.Config.SectorFields)
				{
					if (ufi.Associations.Count == 0)
						continue;

					UniValue ouv;

					if (element.Fields.TryGetValue(ufi.Name, out ouv))
					{
						foreach (KeyValuePair<string, UDMFFieldAssociation> kvp in ufi.Associations)
						{
							UniValue uv;
							if (s.Fields.TryGetValue(kvp.Key, out uv))
							{
								if(UniValuesMatch(uv, ouv, kvp.Value.Modify, ufi.Default))
								{
									Vector2D sectorcenter = (s.Labels.Count > 0 ? s.Labels[0].position : new Vector2D(s.BBox.X + s.BBox.Width / 2, s.BBox.Y + s.BBox.Height / 2));

									sectors.Add(s);

									if (!fieldassocsectors.ContainsKey(kvp.Value))
										fieldassocsectors.Add(kvp.Value, new List<Sector>());

									fieldassocsectors[kvp.Value].Add(s);
								}
							}
						}
					}
				}
			}

			foreach(UDMFFieldAssociation ufa in fieldassocsectors.Keys)
			{
				if(ufa.ConsolidateEventLines)
				{
					List<Sector> sl = new List<Sector>(fieldassocsectors[ufa]);

					while(sl.Count > 0)
					{
						List<Sector> sgroup = GetTouchingSectors(sl);
						Vector2D p = sgroup[0].Labels[0].position;

						UniValue uv;
						if (sgroup[0].Fields.TryGetValue(ufa.Property, out uv))
						{
							AddLineToAction(ufa.Property + ": " + uv.Value, center, GetCenterLabelFromSectors(sgroup));
						}
					}
				}
			}

			foreach (Linedef ld in General.Map.Map.Linedefs)
			{
				bool addforward = false;
				bool addreverse = false;

				if (haslinedeftags && actiontags[(int)UniversalType.LinedefTag].Overlaps(ld.Tags))
					addforward = true;

				if (IsAssociatedToLinedef(ld))
					addreverse = true;

				if (addforward || addreverse)
				{
					linedefs.Add(ld);

					if (addforward)
						AddLineToAction(showforwardlabel ? GetActionDescription(element) : string.Empty, center, ld.GetCenterPoint());

					if (addreverse)
						AddLineToAction(showreverselabel ? GetActionDescription(ld) : string.Empty, ld.GetCenterPoint(), center);
				}
			}

			if (General.Map.DOOM)
				return;

			foreach(Thing t in General.Map.Map.Things)
			{
				bool addforward = false;
				bool addreverse = false;

				if (hasthingtag && actiontags[(int)UniversalType.ThingTag].Contains(t.Tag) && IsForwardThingTagTarget(t))
					addforward = true;

				if (IsAssociatedToThing(t))
					addreverse = true;

				if (addforward || addreverse)
				{
					things.Add(t);

					if (addforward)
						AddLineToAction(showforwardlabel ? GetActionDescription(element) : string.Empty, center, t.Position);

					if (addreverse)
						AddLineToAction(showreverselabel ? GetActionDescription(t) : string.Empty, t.Position, center);
				}
			}
		}

		




		private List<Sector> GetTouchingSectors(List<Sector> sectors)
		{
			List<Sector> group = new List<Sector>();
			List<Sector> sectorstocheck = new List<Sector>();

			if (sectors.Count == 0)
				return group;

			sectorstocheck.Add(sectors[0]);

			while(sectorstocheck.Count > 0)
			{
				Sector sector = sectorstocheck[0];

				foreach(Sidedef sd in sector.Sidedefs)
				{
					if (sd.Other == null)
						continue;

					Sector oppositesector = sd.Other.Sector;

					if (sectors.Contains(oppositesector) && !group.Contains(oppositesector) && !sectorstocheck.Contains(oppositesector))
						sectorstocheck.Add(oppositesector);
				}

				sectorstocheck.Remove(sector);
				sectors.Remove(sector);
				group.Add(sector);
			}

			return group;
		}

		




		private Vector2D GetCenterLabelFromSectors(List<Sector> sectors)
		{
			if (sectors.Count == 0)
				return new Vector2D(0, 0);

			List<Vector2D> positions = new List<Vector2D>(sectors.Count);
			Vector2D tl = new Vector2D(sectors[0].BBox.Left, sectors[0].BBox.Top);
			Vector2D br = new Vector2D(sectors[0].BBox.Right, sectors[0].BBox.Bottom);

			foreach(Sector s in sectors)
			{
				if (s.BBox.Left < tl.x) tl.x = s.BBox.Left;
				if (s.BBox.Right > br.x) br.x = s.BBox.Right;
				if (s.BBox.Top > tl.y) tl.y = s.BBox.Top;
				if (s.BBox.Bottom < br.y) br.y = s.BBox.Bottom;

				foreach(LabelPositionInfo lpi in s.Labels)
					positions.Add(lpi.position);
			}

			Vector2D center = new Vector2D((tl.x + br.x) / 2, (tl.y + br.y) / 2);

			return positions.OrderBy(p => Vector2D.Distance(p, center)).First();
		}

		



		private Dictionary<int, HashSet<int>> GetTagsByType()
		{
			LinedefActionInfo action = null;
			int[] actionargs = new int[10];
			Dictionary<int, HashSet<int>> actiontags = new Dictionary<int, HashSet<int>>();

			if (element is Linedef)
			{
				Linedef ld = element as Linedef;

				if (ld.Action > 0 && General.Map.Config.LinedefActions.ContainsKey(ld.Action))
					action = General.Map.Config.LinedefActions[ld.Action];

				actionargs = ld.Args;
			}
			else if (element is Thing)
			{
				Thing t = element as Thing;

				if (t.Action > 0 && General.Map.Config.LinedefActions.ContainsKey(t.Action))
					action = General.Map.Config.LinedefActions[t.Action];

				actionargs = t.Args;
			}
			else if (element is Sector)
			{
				Sector s = element as Sector;

				int triggertag = s.Fields.GetValue("triggertag", 0);
				if (triggertag > 0)
				{
					actiontags[(int)UniversalType.LinedefTag] = new HashSet<int>{triggertag};
				}
			}
			else
			{
				return actiontags;
			}

			if (action != null)
			{
				for (int i = 0; i < action.Args.Length; i++)
				{
					if ((action.Args[i].Type == (int)UniversalType.SectorTag ||
						action.Args[i].Type == (int)UniversalType.LinedefTag ||
						action.Args[i].Type == (int)UniversalType.ThingTag) &&
						actionargs[i] > 0)
					{
						if (!actiontags.ContainsKey(action.Args[i].Type))
							actiontags[action.Args[i].Type] = new HashSet<int>();

						actiontags[action.Args[i].Type].Add(actionargs[i]);
					}
				}
			}
			else if (element is Thing && directlinktype >= 0 && Math.Abs(directlinktype) != ((Thing)element).Type)
			{
				Thing t = element as Thing;
				ThingTypeInfo ti = General.Map.Data.GetThingInfoEx(t.Type);

				if (ti != null && directlinktype >= 0 && Math.Abs(directlinktype) != t.Type)
				{
					for (int i = 0; i < ti.Args.Length; i++)
					{
						if (actionargs[i] != 0 &&
							(ti.Args[i].Type == (int)UniversalType.SectorTag ||
							ti.Args[i].Type == (int)UniversalType.LinedefTag ||
							ti.Args[i].Type == (int)UniversalType.ThingTag))
						{
							if (!actiontags.ContainsKey(ti.Args[i].Type))
								actiontags[ti.Args[i].Type] = new HashSet<int>();

							actiontags[ti.Args[i].Type].Add(actionargs[i]);
						}

					}
				}
			}

			return actiontags;
		}

		




		private bool IsForwardThingTagTarget(Thing target)
		{
			LinedefActionInfo action = null;
			int[] actionargs = null;

			if(element is Linedef)
			{
				Linedef line = (Linedef)element;
				if(line.Action > 0 && General.Map.Config.LinedefActions.ContainsKey(line.Action))
					action = General.Map.Config.LinedefActions[line.Action];
				actionargs = line.Args;
			}
			else if(element is Thing)
			{
				Thing thing = (Thing)element;
				if(thing.Action > 0 && General.Map.Config.LinedefActions.ContainsKey(thing.Action))
					action = General.Map.Config.LinedefActions[thing.Action];
				actionargs = thing.Args;
			}

			if(action == null || actionargs == null) return true;

			for(int i = 0; i < action.Args.Length && i < actionargs.Length; i++)
			{
				ArgumentInfo argument = action.Args[i];
				if(argument.Used && argument.Type == (int)UniversalType.ThingTag && actionargs[i] == target.Tag
					&& IsThingTagTargetAllowed(argument, target))
					return true;
			}

			return false;
		}

		private static bool IsThingTagTargetAllowed(ArgumentInfo argument, Thing target)
		{
			if(argument.TargetTypes.Count > 0 && !argument.TargetTypes.Contains(target.Type)) return false;

			if(argument.TargetClasses != null && argument.TargetClasses.Count > 0)
			{
				ThingTypeInfo info = General.Map.Data.GetThingInfoEx(target.Type);
				if(info == null || !argument.TargetClasses.Contains(info.ClassName)) return false;
			}

			return true;
		}

		




		private bool IsAssociatedToLinedef(Linedef linedef)
		{
			if (General.Map.Config.LineTagIndicatesSectors && element is Sector)
			{
				if (linedef.Action > 0 && tags.Overlaps(linedef.Tags))
					return true;
			}

			if ((linedef.Action > 0) && General.Map.Config.LinedefActions.ContainsKey(linedef.Action))
			{
				LinedefActionInfo action = General.Map.Config.LinedefActions[linedef.Action];
				for (int i = 0; i < action.Args.Length; i++)
				{
					if ((action.Args[i].Type == (int)type) && (linedef.Args[i] != 0) && (tags.Contains(linedef.Args[i])))
					{
						if(type == UniversalType.ThingTag && element is Thing
							&& !IsThingTagTargetAllowed(action.Args[i], (Thing)element))
							continue;

						return true;
					}
				}
			}

			return false;
		}

		




		private bool IsAssociatedToThing(Thing thing)
		{
			ThingTypeInfo ti = General.Map.Data.GetThingInfoEx(thing.Type);

			if ((thing.Action > 0) && General.Map.Config.LinedefActions.ContainsKey(thing.Action))
			{
				if (ti != null && directlinktype < 0 && directlinktype != -thing.Type)
					return false;

				LinedefActionInfo action = General.Map.Config.LinedefActions[thing.Action];
				for (int i = 0; i < ti.Args.Length; i++)
				{
					if ((action.Args[i].Type == (int)type) && (tags.Contains(thing.Args[i])))
					{
						if(type == UniversalType.ThingTag && element is Thing
							&& !IsThingTagTargetAllowed(action.Args[i], (Thing)element))
							continue;

						return true;
					}
				}

				if (ti != null && directlinktype == thing.Type && tags.Contains(thing.Tag))
				{
					return true;
				}
			}
			else if (thing.Action == 0)
			{
				if (ti != null && directlinktype >= 0 && Math.Abs(directlinktype) != thing.Type)
				{
					for (int i = 0; i < ti.Args.Length; i++)
					{
						if ((ti.Args[i].Type == (int)type) && (tags.Contains(thing.Args[i])))
							return true;
					}
				}
			}

			return false;
		}

		




		private bool IsAssociatedToSector(Sector sector)
		{
			int triggertag = sector.Fields.GetValue("triggertag", 0);

			if (triggertag > 0 && element is Linedef)
			{
				Linedef l = element as Linedef;

				if (l.Tags.Contains(triggertag))
					return true;
			}

			return false;
		}

		




		private string GetActionDescription(SelectableElement se)
		{
			int action = 0;
			int[] actionargs = new int[10];

			if (se is Thing)
			{
				action = ((Thing)se).Action;
				actionargs = ((Thing)se).Args;
			}
			else if(se is Linedef)
			{
				action = ((Linedef)se).Action;
				actionargs = ((Linedef)se).Args;
			}

			if (action > 0)
			{
				LinedefActionInfo lai = General.Map.Config.GetLinedefActionInfo(action);
				List<string> argdescription = new List<string>();

				string description = lai.Index + ": " + lai.Title;

				if (BuilderPlug.Me.EventLineLabelStyle == 0 || General.Map.Config.LineTagIndicatesSectors)
					return description;

				for (int i=0; i < Linedef.NUM_ARGS; i++)
				{
					if(lai.Args[i].Used)
					{
						string argstring = "";

						if(BuilderPlug.Me.EventLineLabelStyle == 2)
							argstring = lai.Args[i].Title + ": ";

						EnumItem ei = lai.Args[i].Enum.GetByEnumIndex(actionargs[i].ToString());

						if (ei != null && BuilderPlug.Me.EventLineLabelStyle == 2)
							argstring += ei.ToString();
						else
							argstring += actionargs[i].ToString();

						argdescription.Add(argstring);
					}
				}

				description += " (" + string.Join(", ", argdescription) + ")";

				return description;
			}
			else if(se is Thing)
			{
				List<string> argdescription = new List<string>();
				ThingTypeInfo ti = General.Map.Data.GetThingInfoEx(((Thing)se).Type);

				for (int i = 0; i < Thing.NUM_ARGS; i++)
				{
					if (ti.Args[i].Used)
					{
						string argstring = "";

						if (BuilderPlug.Me.EventLineLabelStyle == 2)
							argstring = ti.Args[i].Title + ": ";

						EnumItem ei = ti.Args[i].Enum.GetByEnumIndex(actionargs[i].ToString());

						if (ei != null && BuilderPlug.Me.EventLineLabelStyle == 2)
							argstring += ei.ToString();
						else
							argstring += actionargs[i].ToString();

						argdescription.Add(argstring);
					}
				}

				if(argdescription.Count > 0)
					return string.Join(", ", argdescription);
			}

			return string.Empty;
		}

		


		private void SetEventLineColors()
		{
			int colorindex = 0;

			foreach(KeyValuePair<string, List<TextLabel>> kvp in textlabels)
			{
				foreach (Line3D l in eventlines[kvp.Key])
					l.Color = distinctcolors[colorindex];

				foreach (TextLabel l in kvp.Value)
					l.Color = distinctcolors[colorindex];

				if(BuilderPlug.Me.EventLineDistinctColors)
					if (++colorindex >= distinctcolors.Count)
						colorindex = 0;
			}
		}

		





		private void AddLineToAction(string action, Vector2D start, Vector2D end)
		{
			if (action == null)
				return;

			if (!eventlines.ContainsKey(action))
				eventlines[action] = new List<Line3D>();

			eventlines[action].Add(new Line3D(start, end, true));
		}

		





		private Vector2D GetLabelPosition(Vector2D start, Vector2D end)
		{
			Vector2D lt = General.Map.Renderer2D.DisplayToMap(new Vector2D(0.0, General.Interface.Display.Size.Height));
			Vector2D rb = General.Map.Renderer2D.DisplayToMap(new Vector2D(General.Interface.Display.Size.Width, 0.0));
			RectangleF viewport = new RectangleF((float)lt.x, (float)lt.y, (float)(rb.x - lt.x), (float)(rb.y - lt.y));
			bool startvisible = viewport.Contains((float)start.x, (float)start.y);
			bool endvisible = viewport.Contains((float)end.x, (float)end.y);

			if ((!startvisible && endvisible) || (startvisible && !endvisible))
			{
				Line2D drawnline = new Line2D(start, end);
				Line2D[] viewportsides = new[] {
					new Line2D(lt, rb.x, lt.y),
					new Line2D(lt.x, rb.y, rb.x, rb.y),
					new Line2D(lt, lt.x, rb.y),
					new Line2D(rb.x, lt.y, rb.x, rb.y),
				};

				foreach (Line2D side in viewportsides)
				{
					double u;
					if (!startvisible && side.GetIntersection(drawnline, out u))
					{
						start = drawnline.GetCoordinatesAt(u);
						break;
					}

					if (!endvisible && side.GetIntersection(drawnline, out u))
					{
						end = drawnline.GetCoordinatesAt(u);
						break;
					}
				}
			}

			Vector2D delta = end - start;
			return new Vector2D(start.x + delta.x * 0.5, start.y + delta.y * 0.5);
		}

		





		List<Vector2D> MergePositions(List<Vector2D> positions, Vector2D distance)
		{
			List<Vector2D> allpositions = positions.OrderBy(o => o.x).ToList();
			List<Vector2D> newpositions = new List<Vector2D>(positions.Count);
			Vector2D mergedistance = distance / renderer.Scale * 1.5;

			while (allpositions.Count > 0)
			{
				Vector2D curposition = allpositions[0];
				allpositions.RemoveAt(0);

				bool hasclosepositions = true;

				while(hasclosepositions)
				{
					List<Vector2D> closepositions = allpositions.Where(o => Math.Abs(curposition.x - o.x) < mergedistance.x && Math.Abs(curposition.y - o.y) < mergedistance.y).ToList();

					if (closepositions.Count > 0)
					{
						Vector2D tl = curposition;
						Vector2D br = curposition;

						foreach (Vector2D v in closepositions)
						{
							if (v.x < tl.x) tl.x = v.x;
							if (v.x > br.x) br.x = v.x;
							if (v.y > tl.y) tl.y = v.y;
							if (v.y < br.y) br.y = v.y;

							allpositions.Remove(v);
						}

						curposition.x = tl.x + (br.x - tl.x) / 2.0;
						curposition.y = tl.y + (br.y - tl.y) / 2.0;
					}
					else
					{
						newpositions.Add(curposition);
						hasclosepositions = false;
						allpositions.Reverse();
					}
				}
			}

			return newpositions;
		}

		






		private bool UniValuesMatch(UniValue uv1, UniValue uv2, UDMFFieldAssociationModifier ufam, object def)
		{
			if (uv1.Type != uv2.Type)
				return false;

			switch ((UniversalType)uv1.Type)
			{
				case UniversalType.AngleRadians:
				case UniversalType.AngleDegreesFloat:
				case UniversalType.Float:
					double d1 = (double)uv1.Value;
					double d2 = (double)uv2.Value;

					if(ufam == UDMFFieldAssociationModifier.Absolute)
					{
						d1 = Math.Abs(d1);
						d2 = Math.Abs(d2);
					}

					if (d1 == d2)
						return true;

					break;

				case UniversalType.AngleDegrees:
				case UniversalType.AngleByte:
				case UniversalType.Color:
				case UniversalType.EnumBits:
				case UniversalType.EnumOption:
				case UniversalType.Integer:
				case UniversalType.LinedefTag:
				case UniversalType.LinedefType:
				case UniversalType.SectorEffect:
				case UniversalType.SectorTag:
				case UniversalType.ThingTag:
				case UniversalType.ThingType:
					int i1 = (int)uv1.Value;
					int i2 = (int)uv2.Value;

					if (ufam == UDMFFieldAssociationModifier.Absolute)
					{
						i1 = Math.Abs(i1);
						i2 = Math.Abs(i2);
					}

					if (i1 == i2 && i1 != (int)def)
						return true;

					break;

				case UniversalType.Boolean:
					if ((bool)uv1.Value == (bool)uv2.Value)
						return true;
					break;

				case UniversalType.Flat:
				case UniversalType.String:
				case UniversalType.Texture:
				case UniversalType.EnumStrings:
				case UniversalType.ThingClass:
					if ((string)uv1.Value == (string)uv2.Value)
						return true;
					break;
			}

			return false;
		}

		




		public static bool SectorHasUDMFFieldAssociations(Sector sector)
		{
			if (sector == null || sector.IsDisposed || sector.Fields == null)
				return false;

			foreach (UniversalFieldInfo ufi in General.Map.Config.SectorFields)
			{
				if (sector.Fields.ContainsKey(ufi.Name))
					return true;
			}

			return false;
		}

		



		public void Render()
		{
			bool showlabels = BuilderPlug.Me.EventLineLabelVisibility > 0;

			foreach (Thing t in things)
				renderer.RenderThing(t, General.Colors.Indication, General.Settings.ActiveThingsAlpha);

			foreach(Sector s in sectors)
			{
				int highlightedColor = General.Colors.Highlight.WithAlpha(128).ToInt();
				FlatVertex[] verts = new FlatVertex[s.FlatVertices.Length];
				s.FlatVertices.CopyTo(verts, 0);
				for (int i = 0; i < verts.Length; i++) verts[i].c = highlightedColor;
				renderer.RenderGeometry(verts, null, true);
			}

			if (General.Settings.GZShowEventLines)
			{
				List<Line3D> lines = new List<Line3D>(eventlines.Count);
				List<ITextLabel> labels = new List<ITextLabel>(eventlines.Count);

				foreach(KeyValuePair<string, List<Line3D>> kvp in eventlines)
				{
					bool emptylabel = string.IsNullOrEmpty(kvp.Key);
					List<Vector2D> allpositions = new List<Vector2D>(kvp.Value.Count);

					foreach (Line3D line in kvp.Value)
					{
						if (showlabels && !emptylabel)
							allpositions.Add(GetLabelPosition(line.Start, line.End));

						lines.Add(line);
					}

					if (showlabels && !emptylabel)
					{
						List<Vector2D> positions = MergePositions(allpositions, textwidths[kvp.Key]);
						int labelcounter = 0;

						foreach (Vector2D pos in positions)
						{
							textlabels[kvp.Key][labelcounter].Location = pos;
							labels.Add(textlabels[kvp.Key][labelcounter]);
							labelcounter++;
						}
					}
				}

				renderer.RenderArrows(lines);

				if (showlabels)
					renderer.RenderText(labels);
			}
		}

		


		public void Plot()
		{
			foreach(Linedef ld in linedefs)
				if(!ld.IsDisposed) renderer.PlotLinedef(ld, General.Colors.Indication);

			foreach (Sector s in sectors)
				if(!s.IsDisposed) renderer.PlotSector(s, General.Colors.Indication);
		}

		public static bool operator ==(Association a, Association b)
		{
			if(!(a is Association) || !(b is Association)) return false;
			return (a.type == b.type) && a.tags.SetEquals(b.tags);
		}

		public static bool operator !=(Association a, Association b)
		{
			if(!(a is Association) || !(b is Association)) return true;
			return (a.type != b.type) || !a.tags.SetEquals(b.tags);
		}

		public override int GetHashCode() 
		{
			return base.GetHashCode();
		}

		public override bool Equals(object obj) 
		{
			if(!(obj is Association)) return false;

			Association b = (Association)obj;
			return (type == b.type) && tags.SetEquals(b.tags);
		}
	}
}
