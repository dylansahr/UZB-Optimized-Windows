
#region ================== Copyright (c) 2012 Pascal vd Heiden

/*
 * Copyright (c) 2012 Pascal vd Heiden, www.codeimp.com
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
using System.Globalization;
using System.IO;
using CodeImp.DoomBuilder.Plugins.VisplaneExplorer.Properties;
using CodeImp.DoomBuilder.Windows;

#endregion

namespace CodeImp.DoomBuilder.Plugins.VisplaneExplorer
{
	public class BuilderPlug : Plug
	{
		#region ================== Variables

		private static BuilderPlug me;
		private VPOManager vpo;
		private InterfaceForm interfaceform;

		private Palette[] palettes;
		
		#endregion

		#region ================== Properties
		
		public override string Name { get { return "VisplaneExplorer"; } }
		internal static VPOManager VPO { get { return me.vpo; } }
		internal static InterfaceForm InterfaceForm { get { return me.interfaceform; } }
		internal static Palette[] Palettes { get { return me.GetPalettes(); } }
		public override int MinimumRevision { get { return 2411; } }
		
		#endregion

		#region ================== Initialize / Dispose

		public override void OnInitialize()
		{
			base.OnInitialize();

			me = this;
		}

		public static void InitVPO()
		{
			if(me.interfaceform == null) me.interfaceform = new InterfaceForm();

			if(me.vpo == null) me.vpo = new VPOManager();
		}

		public override void OnClosePreferences(PreferencesController controller)
		{
			base.OnClosePreferences(controller);
			ApplyUserColors();
		}

		public override void Dispose()
		{
			if(!IsDisposed)
			{
				if(interfaceform != null)
				{
					interfaceform.Dispose();
					interfaceform = null;
				}

				if(vpo != null)
				{
					vpo.Dispose();
					vpo = null;
				}

				me = null;

				base.Dispose();
			}
		}

		#endregion

		#region ================== Methods

		private Palette[] GetPalettes()
		{
			if(palettes == null)
			{
				palettes = new Palette[(int)ViewStats.NumStats];
				palettes[(int)ViewStats.Visplanes] = new Palette(Resources.Visplanes_pal);
				palettes[(int)ViewStats.Drawsegs] = new Palette(Resources.Drawsegs_pal);
				palettes[(int)ViewStats.Solidsegs] = new Palette(Resources.Solidsegs_pal);
				palettes[(int)ViewStats.Openings] = new Palette(Resources.Openings_pal);
				palettes[(int)ViewStats.Heatmap] = new Palette(Resources.Heatmap_pal);
				ApplyUserColors();
			}
			return palettes;
		}

		private void ApplyUserColors()
		{
			if(palettes == null)
			{
				GetPalettes();
				return;
			}
			
			foreach(Palette p in palettes) p.SetColor(Tile.POINT_VOID_B, General.Colors.Background.WithAlpha(0).ToInt());
		}

		public static string MakeTempFilename(string extension)
		{
			string filename;

			do
			{
				filename = Path.Combine(General.TempPath, MurmurHash2.Hash(DateTime.Now.Ticks.ToString(CultureInfo.InvariantCulture)) + extension);
			}
			while(File.Exists(filename) || Directory.Exists(filename));

			return filename;
		}

		#endregion
	}
}
