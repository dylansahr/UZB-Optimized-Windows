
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

using CodeImp.DoomBuilder.Map;
using System.Windows.Forms;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	internal interface IVisualEventReceiver
	{
		bool Selected { get; }
		MapElement3D AsMapElement3D { get; }

		void OnSelectBegin();
		void OnSelectEnd();
		void OnEditBegin();
		void OnEditEnd();
		void OnMouseMove(MouseEventArgs e);
		void OnChangeTargetHeight(int amount);
		void OnChangeTargetBrightness(bool up, bool local);
		bool OnChangeTextureOffset(int horizontal, int vertical, bool doSurfaceAngleCorrection);
		void OnChangeScale(int incrementX, int incrementY);
		void OnResetTextureOffset();
		void OnResetLocalTextureOffset();
		void OnSelectTexture();
		void OnCopyTexture();
		void OnPasteTexture();
		void OnCopyTextureOffsets();
		void OnPasteTextureOffsets();
		void OnCopyProperties();
		void OnPasteProperties(bool usecopysettings);
		void OnTextureAlign(bool alignx, bool aligny);
		void OnTextureFit(FitTextureOptions options);
		void OnTextureFloodfill();
		void OnToggleUpperUnpegged();
		void OnToggleLowerUnpegged();
		void OnTogglePegMidtexture();
		void OnToggleSlopeSkew();
		void OnProcess(long deltatime);
		void OnInsert();
		void OnDelete();
		void OnPaintSelectBegin();
		void OnPaintSelectEnd();

		void ApplyTexture(string texture);
		void ApplyUpperUnpegged(bool set);
		void ApplyLowerUnpegged(bool set);
		void ApplyLineFlag(string flag, string name);

		string GetTextureName();
		void SelectNeighbours(bool select, bool matchtexture, bool matchheight, bool stopatselected);
	}
}
