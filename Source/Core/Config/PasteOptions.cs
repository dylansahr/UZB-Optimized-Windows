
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

using CodeImp.DoomBuilder.IO;

#endregion

namespace CodeImp.DoomBuilder.Config
{
	public class PasteOptions
	{
		#region ================== Constants
		
		public const int TAGS_KEEP = 0;
		public const int TAGS_RENUMBER = 1;
		public const int TAGS_REMOVE = 2;
		
		#endregion
		
		#region ================== Variables
		
		private int changetags;
		private bool removeactions;
		
		#endregion
		
		#region ================== Properties
		
		public int ChangeTags { get { return changetags; } set { changetags = value; } }
		public bool RemoveActions { get { return removeactions; } set { removeactions = value; } }
		
		#endregion
		
		#region ================== Constructor / Disposer
		
		public PasteOptions()
		{
		}
		
		public PasteOptions(PasteOptions p)
		{
			this.changetags = p.changetags;
			this.removeactions = p.removeactions;
		}
		
		#endregion
		
		#region ================== Methods
		
		public PasteOptions Copy()
		{
			return new PasteOptions(this);
		}
		
		internal void ReadConfiguration(Configuration cfg, string path)
		{
			changetags = cfg.ReadSetting(path + ".changetags", 0);
			removeactions = cfg.ReadSetting(path + ".removeactions", false);
		}
		
		internal void WriteConfiguration(Configuration cfg, string path)
		{
			cfg.WriteSetting(path + ".changetags", changetags);
			cfg.WriteSetting(path + ".removeactions", removeactions);
		}
		
		#endregion
	}
}
