
#region ================== Copyright (c) 2009 Boris Iwanski

/*
 * Copyright (c) 2009 Boris Iwanski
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

using System.Collections.Generic;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Plugins;
using CodeImp.DoomBuilder.Actions;

#endregion

namespace CodeImp.DoomBuilder.StairSectorBuilderMode
{

	internal class ToastMessages
	{
		public static readonly string ENGAGEFAILED = "engagefailed";
	}

	public class BuilderPlug : Plug
	{
        public struct Prefab
        {
            public string name;

            public int numberofsectors;
            public int innervertexmultiplier;
            public int outervertexmultiplier;
            public int stairtype;

            public int sectordepth;
            public int spacing;
            public bool frontside;
            public bool singlesteps;
			public bool distinctsectors;
            public bool singledirection;
			public bool distinctbaseheights;

            public int flipping;

            public int numberofcontrolpoints;

            public bool applyfloormod;
            public int floormod;
			public int floorbase;
            public bool applyceilingmod;
            public int ceilingmod;
			public int ceilingbase;

            public bool applyfloortexture;
            public string floortexture;
            public bool applyceilingtexture;
            public string ceilingtexture;

            public bool applyuppertexture;
            public string uppertexture;
			public bool upperunpegged;
			public bool applymiddletexture;
			public string middletexture;
            public bool applylowertexture;
            public string lowertexture;
			public bool lowerunpegged;
        }

		private static BuilderPlug me;

		public static BuilderPlug Me { get { return me; } }

        private List<Prefab> prefabs;

        public List<Prefab> Prefabs { get { return prefabs; } }

		public override int MinimumRevision { get { return 1310; } }

		public override void OnInitialize()
		{
			base.OnInitialize();

            General.Actions.BindMethods(this);

            prefabs = new List<Prefab>();


            me = this;

			General.ToastManager.RegisterToast(ToastMessages.ENGAGEFAILED, "Stair Sector Builder Mode starting failed", "When no linedefs or sectors are selected when entering Stair Sector Builder Mode");
		}

		public override void Dispose()
		{
			base.Dispose();

            General.Actions.UnbindMethods(this);
        }

        #region ================== Actions

		[BeginAction("selectsectorsoutline")]
		public void SelectSectorsOutline()
		{
			if(General.Map.Map.SelectedSectorsCount == 0) return;

			List<Sector> sectors = new List<Sector>(General.Map.Map.GetSelectedSectors(true));

			General.Editing.ChangeMode("LinedefsMode");

			foreach(Linedef ld in General.Map.Map.GetSelectedLinedefs(true))
			{
				if(sectors.Contains(ld.Front.Sector) && ld.Back != null && sectors.Contains(ld.Back.Sector))
				{
					ld.Selected = false;
					ld.Marked = false;
				}
			}

			General.Editing.Mode.UpdateSelectionInfo();
			General.Interface.RedrawDisplay();
		}

        #endregion

		#region ================== Methods

		#endregion
	}
}
