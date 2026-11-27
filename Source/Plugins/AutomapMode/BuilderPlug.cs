
#region ================== Copyright (c) 2016 Boris Iwanski

/*
 * Copyright (c) 2016 Boris Iwanski https://github.com/biwa/automapmode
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

using CodeImp.DoomBuilder.Plugins;

#endregion

namespace CodeImp.DoomBuilder.AutomapMode
{

	public class BuilderPlug : Plug
	{
		#region ================== Variables

		private float highlightrange;

		private static BuilderPlug me;

		#endregion

		#region ================== Properties

		public float HighlightRange { get { return highlightrange; } }
		public string SecretFlag { get { return General.Map.UDMF ? "secret" : "32"; } }
		public string HiddenFlag { get { return General.Map.UDMF ? "dontdraw" : "128"; } }

		public override int MinimumRevision { get { return 2651; } }

		public static BuilderPlug Me { get { return me; } }

		#endregion

		#region ================== Methods

		public override void OnInitialize()
		{
			base.OnInitialize();

			General.Actions.BindMethods(this);


			me = this;

			LoadSettings();
		}

		public override void OnMapOpenEnd()
		{
			AutomapMode mode = General.Editing.Mode as AutomapMode;
			if(mode != null)
			{
				mode.UpdateValidLinedefs();
				mode.UpdateSecretSectors();
			}
			
			base.OnMapOpenEnd();
		}

		public override void OnMapNewEnd()
		{
			AutomapMode mode = General.Editing.Mode as AutomapMode;
			if(mode != null)
			{
				mode.UpdateValidLinedefs();
				mode.UpdateSecretSectors();
			}
			
			base.OnMapNewEnd();
		}

		public override void Dispose()
		{
			base.Dispose();

			General.Actions.UnbindMethods(this);
		}

		private void LoadSettings()
		{
			highlightrange = General.Settings.ReadPluginSetting("buildermodes", "highlightrange", 20);
		}

		#endregion
	}
}
