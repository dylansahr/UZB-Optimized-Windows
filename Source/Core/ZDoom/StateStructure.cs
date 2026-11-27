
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

using System.Collections.Generic;

#endregion

namespace CodeImp.DoomBuilder.ZDoom
{
	public class StateStructure
	{
		#region ================== FrameInfo (mxd)

		public class FrameInfo
		{
			public string Sprite;
			public string LightName;
			public bool Bright;
            public int Duration;

            public bool IsEmpty()
            {
                return (Sprite.StartsWith("TNT1") || Duration == 0);
            }
		}
		
		#endregion

		#region ================== Variables
		
		internal List<FrameInfo> sprites;
		internal StateGoto gotostate;
		
		#endregion

		#region ================== Properties

		public int SpritesCount { get { return sprites.Count; } }

		#endregion

		#region ================== Constructor / Disposer

		internal StateStructure()
		{
			this.gotostate = null;
			this.sprites = new List<FrameInfo>();
		}

		internal StateStructure(string spritename) 
		{
			this.gotostate = null;
			this.sprites = new List<FrameInfo> { new FrameInfo { Sprite = spritename } };
		}

		#endregion

		#region ================== Methods

        protected void TrimLeft()
        {
            int firstNonEmpty = -1;
            for (int i = 0; i < sprites.Count; i++)
            {
                if (!sprites[i].IsEmpty())
                {
                    firstNonEmpty = i;
                    break;
                }
            }

            if (firstNonEmpty > 0)
                sprites.RemoveRange(0, firstNonEmpty);
        }
		
		public FrameInfo GetSprite(int index)
		{
			return GetSprite(index, new HashSet<StateStructure>());
		}
		
		private FrameInfo GetSprite(int index, HashSet<StateStructure> prevstates)
		{
			if(index < sprites.Count) return sprites[index];
			
			if(gotostate != null)
			{
				ActorStructure a = General.Map.Data.GetZDoomActor(gotostate.ClassName);
				if(a != null)
				{
					StateStructure s = a.GetState(gotostate.StateName);
					if((s != null) && !prevstates.Contains(s))
					{
						prevstates.Add(this);
						return s.GetSprite(gotostate.SpriteOffset, prevstates);
					}
				}
			}
			
			if(sprites.Count > 0)
			{
				return sprites[0];
			}
			
			return new FrameInfo();
		}
		
		#endregion
	}
}
