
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
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Controls;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.Windows;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	public partial class MenusForm : Form
	{
		#region ================== Variables

		private readonly ToolStripItem[] menus;

		private readonly ToolStripItem[] exportmenuitems;

		private readonly ToolStripItem[] propsmenuitems;

		private readonly ToolStripItem[] buttons;
		private readonly ToolStripMenuItem springguidesmenuitem;
		private readonly ToolStripActionButton springguidesbutton;
		private readonly ToolStripMenuItem springgravitymenuitem;
		private readonly ToolStripMenuItem springgravitynormalitem;
		private readonly ToolStripMenuItem springgravityreverseditem;
		private readonly ContextMenuStrip springgravitycontextmenu;
		private readonly ToolStripMenuItem springgravitycontextnormalitem;
		private readonly ToolStripMenuItem springgravitycontextreverseditem;
		private readonly ToolStripMenuItem resetspringscalemenuitem;

		public struct BrightnessGradientModes
		{
			public const string Sectors = "Sector Brightness";
			public const string Light = "Light Color";
			public const string Fade = "Fade Color";
			public const string LightAndFade = "Light and Fade Colors";
			public const string Floors = "Floor Brightness";
			public const string Ceilings = "Ceiling Brightness";
		}

		internal struct GradientInterpolationModes
		{
			public const string Linear = "Linear";
			public const string EaseInOutSine = "EaseInOutSine";
			public const string EaseInSine = "EaseInSine";
			public const string EaseOutSine = "EaseOutSine";
		}

		#endregion

		#region ================== Properties

		public ToolStripButton ViewSelectionNumbers { get { return buttonselectionnumbers; } }
		public ToolStripButton ViewSelectionEffects { get { return buttonselectioneffects; } }
		public ToolStripSeparator SeparatorSectors1 { get { return separatorsectors1; } }
		public ToolStripSeparator SeparatorSectors2 { get { return separatorsectors2; } }
		public ToolStripSeparator SeparatorSectors3 { get { return separatorsectors3; } }
		public ToolStripActionButton MakeGradientBrightness { get { return buttonbrightnessgradient; } }
		public ToolStripActionButton MakeGradientFloors { get { return buttonfloorgradient; } }
		public ToolStripActionButton MakeGradientCeilings { get { return buttonceilinggradient; } }
		public ToolStripActionButton FlipSelectionV { get { return buttonflipselectionv; } }
		public ToolStripActionButton FlipSelectionH { get { return buttonflipselectionh; } }
		public ToolStripActionButton CurveLinedefs { get { return buttoncurvelinedefs; } }
		public ToolStripActionButton CopyProperties { get { return buttoncopyproperties; } }
		public ToolStripActionButton PasteProperties { get { return buttonpasteproperties; } }
		public ToolStripActionButton PastePropertiesOptions { get { return buttonpastepropertiesoptions; } }
		public ToolStripSeparator SeparatorCopyPaste { get { return seperatorcopypaste; } }
		public ToolStripComboBox GradientModeMenu { get { return gradientModeMenu; } }
		public ToolStripComboBox GradientInterpolationMenu { get { return gradientInterpolationMenu; } }
		public ToolStripButton MarqueSelectTouching { get { return buttonMarqueSelectTouching; } }
		public ToolStripActionButton AlignThingsToWall { get { return buttonAlignThingsToWall; } }
		internal ToolStripActionButton FitTextureWidth { get; private set; }
		public ToolStripButton TextureOffsetLock { get { return buttonTextureOffsetLock; } }
		public ToolStripButton TextureOffset3DFloorLock { get { return buttonTextureOffset3DFloorLock; } } 
		public ToolStripActionButton SyncronizeThingEditButton { get { return syncthingteditbutton; } }
		public ToolStripMenuItem SyncronizeThingEditSectorsItem { get { return syncthingeditsectorsitem; } }
		public ToolStripMenuItem SyncronizeThingEditLinedefsItem { get { return syncthingeditlinedefsitem; } }
		public ToolStripActionButton MakeDoor { get { return buttonMakeDoor; } }

		public ToolStripMenuItem ItemLightRadii { get { return itemlightradii; } }
		public ToolStripMenuItem ItemSoundRadii { get { return itemsoundradii; } }
		public ToolStripButton ButtonLightRadii { get { return buttonlightradii; } }
		public ToolStripButton ButtonSoundRadii { get { return buttonsoundradii; } }

		#endregion

		#region ================== Constructor / Disposer

		public MenusForm()
		{
			InitializeComponent();
			FitTextureWidth = new ToolStripActionButton("Fit Texture Width")
			{
				Name = "buttonfittexturewidth",
				Tag = "visualfittexturewidth",
				ToolTipText = "Fit one texture repeat to the linedef length",
				DisplayStyle = ToolStripItemDisplayStyle.Text
			};
			FitTextureWidth.Click += InvokeTaggedAction;
			using(Stream stream = typeof(MenusForm).Assembly.GetManifestResourceStream(
				"CodeImp.DoomBuilder.BuilderModes.Resources.SpringGuides.png"))
			using(Bitmap sprite = new Bitmap(stream))
				springguidesbutton = new ToolStripActionButton("Show Spring Guides", new Bitmap(sprite))
				{
					Name = "buttonshowspringguides",
					Tag = "togglespringguides",
					ToolTipText = "Show Spring Guides. Right-click for preview gravity.",
					DisplayStyle = ToolStripItemDisplayStyle.Image,
					Visible = false,
					Enabled = false
				};
			springguidesbutton.Click += InvokeTaggedAction;
			springgravitymenuitem = new ToolStripMenuItem("Spring Guide Gravity") { Enabled = false };
			springgravitynormalitem = new ToolStripMenuItem("Normal (down)");
			springgravityreverseditem = new ToolStripMenuItem("Reversed (up)");
			springgravitynormalitem.Click += (sender, args) => BuilderPlug.Me.SetSpringGuideGravity(false);
			springgravityreverseditem.Click += (sender, args) => BuilderPlug.Me.SetSpringGuideGravity(true);
			springgravitymenuitem.DropDownItems.AddRange(new ToolStripItem[] { springgravitynormalitem, springgravityreverseditem });
			springgravitycontextmenu = new ContextMenuStrip();
			springgravitycontextnormalitem = new ToolStripMenuItem("Normal gravity (down)");
			springgravitycontextreverseditem = new ToolStripMenuItem("Reversed gravity (up)");
			springgravitycontextnormalitem.Click += (sender, args) => BuilderPlug.Me.SetSpringGuideGravity(false);
			springgravitycontextreverseditem.Click += (sender, args) => BuilderPlug.Me.SetSpringGuideGravity(true);
			springgravitycontextmenu.Items.AddRange(new ToolStripItem[] { springgravitycontextnormalitem, springgravitycontextreverseditem });
			springguidesbutton.MouseUp += (sender, args) =>
			{
				if(args.Button != MouseButtons.Right || !springguidesbutton.Enabled) return;
				springgravitycontextmenu.Show(Cursor.Position);
			};
			springguidesmenuitem = new ToolStripMenuItem("Show Spring Guides")
			{
				Name = "itemshowspringguides",
				Tag = "togglespringguides"
			};
			springguidesmenuitem.Click += InvokeTaggedAction;
			UpdateSpringGuidesMenu();
			resetspringscalemenuitem = new ToolStripMenuItem("Reset Spring Scale")
			{
				Name = "itemresetspringscale",
				Tag = "resetspringscale"
			};
			resetspringscalemenuitem.Click += InvokeTaggedAction;

			buttonselectionnumbers.Checked = BuilderPlug.Me.ViewSelectionNumbers;
			buttonselectioneffects.Checked = BuilderPlug.Me.ViewSelectionEffects;

			gradientModeMenu.Items.AddRange(new[] { BrightnessGradientModes.Sectors, BrightnessGradientModes.Light, BrightnessGradientModes.Fade, BrightnessGradientModes.LightAndFade, BrightnessGradientModes.Ceilings, BrightnessGradientModes.Floors });
			gradientModeMenu.SelectedIndex = 0;
			gradientInterpolationMenu.Items.AddRange(new[] { GradientInterpolationModes.Linear, GradientInterpolationModes.EaseInOutSine, GradientInterpolationModes.EaseInSine, GradientInterpolationModes.EaseOutSine });
			gradientInterpolationMenu.SelectedIndex = 0;
			
			menus = new ToolStripItem[menustrip.Items.Count];
			for(int i = 0; i < menustrip.Items.Count; i++) menus[i] = menustrip.Items[i];

			exportmenuitems = new ToolStripItem[exportStripMenuItem.DropDownItems.Count];
			for(int i = 0; i < exportStripMenuItem.DropDownItems.Count; i++)
				exportmenuitems[i] = exportStripMenuItem.DropDownItems[i];

			propsmenuitems = new ToolStripItem[] { separatorcopyprops, itemcopyprops, itempasteprops, itempastepropsoptions };

			buttons = new ToolStripItem[globalstrip.Items.Count];
			for(int i = 0; i < globalstrip.Items.Count; i++) buttons[i] = globalstrip.Items[i];


#if MONO_WINFORMS
			menustrip.Items.Clear();
			exportStripMenuItem.DropDownItems.Clear();
			globalstrip.Items.Clear();
			manualstrip.Items.Clear();
			editmenuitem.DropDownItems.Clear();
#endif
		}

		#endregion

		#region ================== Methods

		public void Register()
		{
			General.Interface.AddMenu(springguidesmenuitem, MenuSection.ViewHelpers);
			General.Interface.AddMenu(springgravitymenuitem, MenuSection.ViewHelpers);
			General.Interface.AddButton(springguidesbutton, ToolbarSection.Helpers);
			General.Interface.AddMenu(resetspringscalemenuitem, MenuSection.EditGeometry);

			foreach(ToolStripItem i in menus)
				General.Interface.AddMenu(i);
			
			foreach(ToolStripItem b in buttons)
				General.Interface.AddButton(b);

			foreach(ToolStripItem i in exportmenuitems)
				General.Interface.AddMenu(i, MenuSection.FileExport);

			foreach(ToolStripItem i in propsmenuitems)
				General.Interface.AddMenu(i, MenuSection.EditCopyPaste);
		}

		public void Unregister()
		{
			General.Interface.RemoveMenu(springguidesmenuitem);
			springguidesmenuitem.Dispose();
			General.Interface.RemoveMenu(springgravitymenuitem);
			springgravitymenuitem.Dispose();
			springgravitycontextmenu.Dispose();
			General.Interface.RemoveButton(springguidesbutton);
			if(FitTextureWidth.Owner != null) General.Interface.RemoveButton(FitTextureWidth);
			FitTextureWidth.Dispose();
			springguidesbutton.Image.Dispose();
			springguidesbutton.Dispose();
			General.Interface.RemoveMenu(resetspringscalemenuitem);
			resetspringscalemenuitem.Dispose();

			foreach(ToolStripItem i in menus)
				General.Interface.RemoveMenu(i);

			General.Interface.BeginToolbarUpdate();
			foreach(ToolStripItem b in buttons)
				General.Interface.RemoveButton(b);
			General.Interface.EndToolbarUpdate();

			foreach(ToolStripItem i in exportmenuitems)
				General.Interface.RemoveMenu(i);

			foreach(ToolStripItem i in propsmenuitems)
				General.Interface.RemoveMenu(i);
		}

		internal void UpdateSpringGuidesMenu()
		{
			springguidesmenuitem.Checked = BuilderPlug.Me.ShowSpringGuides;
			springguidesbutton.Checked = BuilderPlug.Me.ShowSpringGuides;
			springgravitynormalitem.Checked = !BuilderPlug.Me.SpringGuideReverseGravity;
			springgravityreverseditem.Checked = BuilderPlug.Me.SpringGuideReverseGravity;
			springgravitycontextnormalitem.Checked = !BuilderPlug.Me.SpringGuideReverseGravity;
			springgravitycontextreverseditem.Checked = BuilderPlug.Me.SpringGuideReverseGravity;
		}

		public void HideAllMenus()
		{
			foreach(ToolStripItem m in menus) m.Visible = false;
		}
		
		public void HideAllMenusExcept(ToolStripMenuItem showthis)
		{
			HideAllMenus();
			showthis.Visible = true;
		}
		
		public void ShowEditingModeMenu(EditMode mode)
		{
			springguidesbutton.Enabled = mode != null;
			springgravitymenuitem.Enabled = mode != null;
			Type sourcemode = typeof(object);
			if(mode != null)
			{
				sourcemode = mode.GetType();

				if(mode.Attributes.Volatile) sourcemode = General.Editing.PreviousStableMode;
			}
			
			bool showcopyprops = true;
			if(sourcemode == typeof(LinedefsMode)) HideAllMenusExcept(linedefsmenu);
			else if(sourcemode == typeof(SectorsMode)) HideAllMenusExcept(sectorsmenu);
			else if(sourcemode == typeof(ThingsMode)) HideAllMenusExcept(thingsmenu);
			else if(sourcemode == typeof(VerticesMode)) HideAllMenusExcept(vertsmenu);
			else
			{
				HideAllMenus();
				showcopyprops = false;
			}

			foreach(ToolStripItem i in propsmenuitems)
				i.Visible = showcopyprops;
		}

		private void InvokeTaggedAction(object sender, EventArgs e)
		{
			General.Interface.InvokeTaggedAction(sender, e);
		}

		private void buttonselectionnumbers_Click(object sender, EventArgs e)
		{
			BuilderPlug.Me.ViewSelectionNumbers = buttonselectionnumbers.Checked;

			BaseClassicMode mode = General.Editing.Mode as BaseClassicMode;
			if(mode != null) mode.OnViewSelectionNumbersChanged(BuilderPlug.Me.ViewSelectionNumbers);

			General.Interface.RedrawDisplay();
			General.Interface.DisplayStatus(StatusType.Info, (buttonselectionnumbers.Checked ?
				"Show selection numbers" :
				"Don't show selection numbers"));
		}

		private void buttonselectioneffects_Click(object sender, EventArgs e) 
		{
			BuilderPlug.Me.ViewSelectionEffects = buttonselectioneffects.Checked;

			BaseClassicMode mode = General.Editing.Mode as BaseClassicMode;
			if(mode != null) mode.OnViewSelectionEffectsChanged(BuilderPlug.Me.ViewSelectionEffects);

			General.Interface.RedrawDisplay();
			General.Interface.DisplayStatus(StatusType.Info, (buttonselectioneffects.Checked ?
				"Show sector tags and effects" :
				"Don't show sector tags and effects"));
		}

		private void buttonMarqueSelectTouching_Click(object sender, EventArgs e) 
		{
			BuilderPlug.Me.MarqueSelectTouching = buttonMarqueSelectTouching.Checked;
			General.Interface.DisplayStatus(StatusType.Info, (buttonMarqueSelectTouching.Checked ? 
				"Select map elements touching selection rectangle" :
				"Select map elements inside of selection rectangle"));
		}

		private void buttonTextureOffsetLock_Click(object sender, EventArgs e) 
		{
			BuilderPlug.Me.LockSectorTextureOffsetsWhileDragging = buttonTextureOffsetLock.Checked;
			General.Interface.DisplayStatus(StatusType.Info, (buttonTextureOffsetLock.Checked ? 
				"Lock texture offsets when dragging sectors" : 
				"Don't lock texture offsets when dragging sectors"));
		}

		private void buttonTextureOffset3DFloorLock_Click(object sender, EventArgs e)
		{
			BuilderPlug.Me.Lock3DFloorSectorTextureOffsetsWhileDragging = buttonTextureOffset3DFloorLock.Checked;
			General.Interface.DisplayStatus(StatusType.Info, (buttonTextureOffset3DFloorLock.Checked ?
				"Lock texture offsets of 3D floors when dragging tagged sectors" :
				"Don't lock texture offsets of 3D floors when dragging tagged sectors"));
		}

		private void linedefsmenu_DropDownOpening(object sender, EventArgs e) 
		{
			aligntexturesitem.Enabled = General.Map.UDMF;
			updatelightfogitem.Enabled = General.Map.UDMF;
		}

		private void gradientMode_DropDownClosed(object sender, EventArgs e) 
		{
			General.Interface.FocusDisplay();
		}

		private void buttonlightradii_Click(object sender, EventArgs e)
		{
			BuilderPlug.Me.ShowLightRadii = !BuilderPlug.Me.ShowLightRadii;
			buttonlightradii.Checked = BuilderPlug.Me.ShowLightRadii;
			itemlightradii.Checked = BuilderPlug.Me.ShowLightRadii;

			General.Interface.DisplayStatus(StatusType.Info, "Light radii are " + (BuilderPlug.Me.ShowLightRadii ? "SHOWN" : "HIDDEN"));
			General.Interface.RedrawDisplay();
		}

		private void buttonsoundradii_Click(object sender, EventArgs e)
		{
			BuilderPlug.Me.ShowSoundRadii = !BuilderPlug.Me.ShowSoundRadii;
			buttonsoundradii.Checked = BuilderPlug.Me.ShowSoundRadii;
			itemsoundradii.Checked = BuilderPlug.Me.ShowSoundRadii;

			General.Interface.DisplayStatus(StatusType.Info, "Sound radii are " + (BuilderPlug.Me.ShowSoundRadii ? "SHOWN" : "HIDDEN"));
			General.Interface.RedrawDisplay();
		}

		#endregion
	}
}
