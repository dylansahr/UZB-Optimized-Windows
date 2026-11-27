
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
using System.Windows.Forms;
using CodeImp.DoomBuilder.Windows;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.Actions;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Geometry;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	public abstract class BaseClassicMode : ClassicMode
	{
		#region ================== Variables

		protected bool paintselectpressed;
		protected bool marqueSelectionIncludesThings;
		
		#endregion

		#region ================== Properties

		#endregion

		#region ================== Constructor / Disposer

		protected BaseClassicMode()
		{

			GC.SuppressFinalize(this);
		}

		public override void Dispose()
		{
			if(!isdisposed)
			{

				base.Dispose();
			}
		}

		#endregion

		#region ================== Methods

		public override void OnMapElementsChanged()
		{
			base.OnMapElementsChanged();
			OnScriptRunEnd();
			General.Map.Renderer2D.UpdateExtraFloorFlag();
			General.Interface.RefreshInfo();
		}

		public override bool OnCopyBegin()
		{
			General.Map.Map.MarkAllSelectedGeometry(true, false, true, true, false);

			return (General.Map.Map.GetMarkedVertices(true).Count > 0) ||
				   (General.Map.Map.GetMarkedThings(true).Count > 0);
		}
		
		public override bool OnPasteBegin(PasteOptions options)
		{
			return true;
		}
		
		public override void OnPasteEnd(PasteOptions options)
		{
			General.Map.Map.ClearAllSelected();
			General.Map.Map.SelectMarkedGeometry(true, true);
			General.Map.Renderer2D.UpdateExtraFloorFlag();
			
			EditSelectionMode editmode = new EditSelectionMode();
			editmode.Pasting = true;
			editmode.UpdateSlopes = false;
			editmode.PasteOptions = options;
			General.Editing.ChangeMode(editmode);
		}

		public override void OnMouseDoubleClick(MouseEventArgs e)
		{
			base.OnMouseDoubleClick(e);

			int k = 0;
			if(e.Button == MouseButtons.Left) k = (int)Keys.LButton;
			if(e.Button == MouseButtons.Middle) k = (int)Keys.MButton;
			if(e.Button == MouseButtons.Right) k = (int)Keys.RButton;
			if(e.Button == MouseButtons.XButton1) k = (int)Keys.XButton1;
			if(e.Button == MouseButtons.XButton2) k = (int)Keys.XButton2;
			
			if(General.Actions.GetActionByName("builder_classicselect").KeyMatches(k))
			{
				Actions.Action a = General.Actions.GetActionByName("builder_classicedit");
				if(a != null) a.Invoke();
			}
		}

		protected override void OnUpdateMultiSelection() 
		{
			base.OnUpdateMultiSelection();
			marqueSelectionIncludesThings = General.Interface.AltState;
		}

		protected override MarqueSelectionMode GetMultiSelectionMode()
		{
			if(General.Interface.CtrlState && General.Interface.ShiftState)
				return MarqueSelectionMode.INTERSECT;

			if(General.Interface.CtrlState)
				return MarqueSelectionMode.SUBTRACT;

			if(General.Interface.ShiftState ^ BuilderPlug.Me.AdditiveSelect)
				return MarqueSelectionMode.ADD;
			
			return MarqueSelectionMode.SELECT;
		}

		public override void OnMapTestEnd(bool testFromCurrentPosition) 
		{
			base.OnMapTestEnd(testFromCurrentPosition);
			General.Interface.RedrawDisplay();
		}

		protected void PlaceThingsAtPositions(List<Vector2D> positions) 
		{
			if(positions.Count < 1) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action requires selection of some description!");
				return;
			}

			General.Map.UndoRedo.CreateUndo("Place " + (positions.Count > 1 ? "things" : "thing"));
			List<Thing> things = new List<Thing>();

			foreach(Vector2D pos in positions) 
			{
				Thing t = General.Map.Map.CreateThing();
				if(t != null) 
				{
					General.Settings.ApplyDefaultThingSettings(t);
					t.Move(pos);
					t.UpdateConfiguration();
					t.Selected = true;
					t.SnapToAccuracy();
					things.Add(t);
				}
			}

			if(things.Count < 1) 
			{
				General.Interface.DisplayStatus(StatusType.Warning, "This action requires selection of some description!");
				General.Map.UndoRedo.WithdrawUndo();
				return;
			}

			General.Interface.OnEditFormValuesChanged += thingEditForm_OnValuesChanged;
			if(General.Interface.ShowEditThings(things) == DialogResult.Cancel) 
			{
				General.Map.UndoRedo.WithdrawUndo();
			} 
			else 
			{
				General.Interface.DisplayStatus(StatusType.Info, "Placed " + things.Count + " things.");
			}
			General.Interface.OnEditFormValuesChanged -= thingEditForm_OnValuesChanged;
		}

		protected static void DeleteThings(ICollection<Thing> things)
		{
			if(things.Count == 0) return;

			General.Map.Map.BeginAddRemove();

			foreach(Thing t in things)
			{
				ThingTypeInfo info = General.Map.Data.GetThingInfo(t.Type);
				string targetclass = string.Empty;
				int targetarg = -1;

				switch(info.ClassName.ToLowerInvariant())
				{
					case "interpolationpoint":
						if(t.Tag != 0 && t.Args[3] != 0)
						{
							targetclass = "interpolationpoint";
							targetarg = 3;
						}
						break;

					case "patrolpoint":
						if(t.Tag != 0 && t.Args[0] != 0)
						{
							targetclass = "patrolpoint";
							targetarg = 0;
						}
						break;
				}

				if(!string.IsNullOrEmpty(targetclass) && targetarg > -1)
				{
					General.Map.Map.EndAddRemove();

					foreach(Thing other in General.Map.Map.Things)
					{
						if(other.Index == t.Index)
							continue;
						info = General.Map.Data.GetThingInfo(other.Type);
						if(info.ClassName.ToLowerInvariant() == targetclass && other.Args[targetarg] == t.Tag)
						{
							other.Move(other.Position);
							other.Args[targetarg] = t.Args[targetarg];
							break;
						}
					}

					General.Map.Map.BeginAddRemove();
				}

				t.Dispose();
			}

			General.Map.Map.EndAddRemove();
		}

		public virtual void OnViewSelectionNumbersChanged(bool enabled) { }
		public virtual void OnViewSelectionEffectsChanged(bool enabled) { }
		
		#endregion

		#region ================== Events (mxd)

		private void thingEditForm_OnValuesChanged(object sender, EventArgs e) 
		{
			General.Map.ThingsFilter.Update();

			General.Interface.RedrawDisplay();
		}

		#endregion

		#region ================== Actions

		[BeginAction("placevisualstart")]
		public void PlaceVisualStartThing()
		{
			Thing thingfound = null;
			
			if(this.Attributes.Volatile) return;
			
			if(!mouseinside) return;
			
			General.Interface.DisplayStatus(StatusType.Action, "Placed Visual Mode camera start thing.");
			
			List<Thing> things = new List<Thing>(General.Map.Map.Things);
			foreach(Thing t in things)
			{
				if(t.Type == General.Map.Config.Start3DModeThingType)
				{
					if(thingfound == null)
					{
						t.Move(mousemappos);
						thingfound = t;
					}
					else
					{
						t.Dispose();
					}
				}
			}
			
			if(thingfound == null)
			{
				Thing t = General.Map.Map.CreateThing();
				if(t != null)
				{
					t.Type = General.Map.Config.Start3DModeThingType;
					t.Move(mousemappos);
					t.UpdateConfiguration();
					General.Map.ThingsFilter.Update();
					thingfound = t;
				}
			}

			if(thingfound != null)
			{
				thingfound.DetermineSector();
				if(thingfound.Position.z < 0.0f) thingfound.Move(thingfound.Position.x, thingfound.Position.y, 0.0f);
				if(thingfound.Sector != null)
				{
					if((thingfound.Position.z + 50.0f) > (thingfound.Sector.CeilHeight - thingfound.Sector.FloorHeight))
						thingfound.Move(thingfound.Position.x, thingfound.Position.y,
							thingfound.Sector.CeilHeight - thingfound.Sector.FloorHeight - 50.0f);
				}
			}
			
			General.Map.VisualCamera.PositionAtThing();
			
			General.Interface.RedrawDisplay();
		}

		[BeginAction("classicpaintselect")]
		protected virtual void OnPaintSelectBegin() 
		{
			paintselectpressed = true;
		}

		[EndAction("classicpaintselect")]
		protected virtual void OnPaintSelectEnd() 
		{
			paintselectpressed = false;
		}

		[BeginAction("syncedthingedit")]
		public void ToggleSyncronizedThingsEdit()
		{
			BuilderPlug.Me.SyncronizeThingEdit = !BuilderPlug.Me.SyncronizeThingEdit;
			General.Interface.DisplayStatus(StatusType.Info, (BuilderPlug.Me.SyncronizeThingEdit ?
				"Things editing is SYNCRONIZED" :
				"Things editing is not syncronized"));

			BuilderPlug.Me.MenusForm.SyncronizeThingEditButton.Checked = BuilderPlug.Me.SyncronizeThingEdit;
			BuilderPlug.Me.MenusForm.SyncronizeThingEditLinedefsItem.Checked = BuilderPlug.Me.SyncronizeThingEdit;
			BuilderPlug.Me.MenusForm.SyncronizeThingEditSectorsItem.Checked = BuilderPlug.Me.SyncronizeThingEdit;
		}

		#endregion
	}
}
