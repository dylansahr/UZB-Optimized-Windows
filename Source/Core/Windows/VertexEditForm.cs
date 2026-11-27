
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
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;

#endregion

namespace CodeImp.DoomBuilder.Windows
{
	internal partial class VertexEditForm : DelayedForm
	{
		#region ================== Constants

		private const string CLEAR_VALUE = "Unused";

		#endregion

		#region ================== Events

		public event EventHandler OnValuesChanged;

		#endregion
		
		#region ================== Variables

		private ICollection<Vertex> vertices;
		private bool preventchanges;
		private bool undocreated;
		private List<VertexProperties> vertexprops;
		private bool oldmapischanged;

		private struct VertexProperties
		{
			public readonly double X;
			public readonly double Y;
			public readonly double ZCeiling;
			public readonly double ZFloor;

			public VertexProperties(Vertex v) 
			{
				X = v.Position.x;
				Y = v.Position.y;
				ZCeiling = v.ZCeiling;
				ZFloor = v.ZFloor;
			}
		}

		#endregion

		#region ================== Constructor

		public VertexEditForm()
		{
			InitializeComponent();

			if(General.Settings.StoreSelectedEditTab)
			{
				int activetab = General.Settings.ReadSetting("windows." + configname + ".activetab", 0);
				tabs.SelectTab(activetab);
			}

			if(General.Map.FormatInterface.HasCustomFields)
			{ 
				fieldslist.Setup("vertex");

				fieldslist.ListFixedFields(General.Map.Config.VertexFields);
			} 
			else 
			{
				tabs.TabPages.Remove(tabcustom);
				panelHeightControls.Visible = false;
			}

			if (!General.Map.Config.VertexHeightSupport)
				panelHeightControls.Enabled = false;
			
			if(General.Map.FormatInterface.VertexDecimals > 0)
			{
				positionx.AllowDecimal = true;
				positiony.AllowDecimal = true;
				positionx.ButtonStepSmall = 0.1f;
				positiony.ButtonStepSmall = 0.1f;
				positionx.UpdateButtonsTooltip();
				positiony.UpdateButtonsTooltip();

				zceiling.AllowDecimal = true;
				zfloor.AllowDecimal = true;
			}
		}

		#endregion
		
		#region ================== Methods

		public void Setup(ICollection<Vertex> vertices, bool allowPositionChange)
		{
			preventchanges = true;
			oldmapischanged = General.Map.IsChanged;
			
			this.vertices = vertices;
			if(vertices.Count > 1) this.Text = "Edit Vertices (" + vertices.Count + ")";
			vertexprops = new List<VertexProperties>();


			Vertex vc = General.GetByIndex(vertices, 0);

			positionx.Text = vc.Position.x.ToString();
			positiony.Text = vc.Position.y.ToString();

			positionx.Enabled = allowPositionChange;
			positiony.Enabled = allowPositionChange;
			
			if(General.Map.FormatInterface.HasCustomFields)
				fieldslist.SetValues(vc.Fields, true);
			

			foreach(Vertex v in vertices)
			{
				if(positionx.Text != v.Position.x.ToString()) positionx.Text = "";
				if(positiony.Text != v.Position.y.ToString()) positiony.Text = "";

				if(General.Map.FormatInterface.HasCustomFields) 
				{
					fieldslist.SetValues(v.Fields, false);
				}

				vertexprops.Add(new VertexProperties(v));
			}

			if(General.Map.UDMF) 
			{
				zceiling.Text = (double.IsNaN(vc.ZCeiling) ? CLEAR_VALUE : vc.ZCeiling.ToString());
				zfloor.Text = (double.IsNaN(vc.ZFloor) ? CLEAR_VALUE : vc.ZFloor.ToString());

				foreach(Vertex v in vertices) 
				{
					string zc = (double.IsNaN(v.ZCeiling) ? CLEAR_VALUE : v.ZCeiling.ToString());
					string zf = (double.IsNaN(v.ZFloor) ? CLEAR_VALUE : v.ZFloor.ToString());

					if(zceiling.Text != zc)	zceiling.Text = "";
					if(zfloor.Text != zf) zfloor.Text = "";
				}
			}

			preventchanges = false;
		}

		private void MakeUndo()
		{
			if(undocreated) return;
			undocreated = true;

			General.Map.UndoRedo.CreateUndo("Edit " + (vertices.Count > 1 ? vertices.Count + " vertices" : "vertex"));

			if(General.Map.FormatInterface.HasCustomFields)
			{
				foreach(Vertex v in vertices) v.Fields.BeforeFieldsChange();
			}
		}
		
		#endregion

		#region ================== mxd. Realtime Events

		private void positionx_WhenTextChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();

			if(string.IsNullOrEmpty(positionx.Text)) 
			{
				int i = 0;
				foreach(Vertex v in vertices) v.Move(new Vector2D(vertexprops[i++].X, v.Position.y));
			}
			else 
			{ 
				int i = 0;
				foreach(Vertex v in vertices)
				{
					double px = positionx.GetResultFloat(vertexprops[i++].X);

					v.Move(new Vector2D(Math.Max(General.Map.FormatInterface.MinCoordinate, Math.Min(General.Map.FormatInterface.MaxCoordinate, px)), v.Position.y));
				}
			}

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void positiony_WhenTextChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();

			if(string.IsNullOrEmpty(positiony.Text)) 
			{
				int i = 0;
				foreach(Vertex v in vertices) v.Move(new Vector2D(v.Position.x, vertexprops[i++].Y));
			}
			else 
			{ 
				int i = 0;
				foreach(Vertex v in vertices)
				{
					double py = positiony.GetResultFloat(vertexprops[i++].Y);

					v.Move(new Vector2D(v.Position.x, Math.Max(General.Map.FormatInterface.MinCoordinate, Math.Min(General.Map.FormatInterface.MaxCoordinate, py))));
				}
			}

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void zceiling_WhenTextChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();
			int i = 0;

			if(string.IsNullOrEmpty(zceiling.Text)) 
			{
				foreach(Vertex v in vertices) v.ZCeiling = vertexprops[i++].ZCeiling;

			} 
			else if(zceiling.Text == CLEAR_VALUE)
			{ 
				foreach(Vertex v in vertices) v.ZCeiling = float.NaN;

			} 
			else
			{ 
				foreach(Vertex v in vertices)
					v.ZCeiling = zceiling.GetResultFloat(vertexprops[i++].ZCeiling);
			}

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void zfloor_WhenTextChanged(object sender, EventArgs e) 
		{
			if(preventchanges) return;
			MakeUndo();
			int i = 0;

			if(string.IsNullOrEmpty(zfloor.Text)) 
			{
				foreach(Vertex v in vertices)
					v.ZFloor = vertexprops[i++].ZFloor;
			
			} 
			else if(zfloor.Text == CLEAR_VALUE)
			{
				foreach(Vertex v in vertices) v.ZFloor = float.NaN;
			} 
			else
			{ 
				foreach(Vertex v in vertices)
					v.ZFloor = zfloor.GetResultFloat(vertexprops[i++].ZFloor);
			}

			General.Map.IsChanged = true;
			if(OnValuesChanged != null) OnValuesChanged(this, EventArgs.Empty);
		}

		private void clearZFloor_Click(object sender, EventArgs e) 
		{
			zfloor.Text = CLEAR_VALUE;
		}

		private void clearZCeiling_Click(object sender, EventArgs e) 
		{
			zceiling.Text = CLEAR_VALUE;
		}

		#endregion

		#region ================== Events

		private void apply_Click(object sender, EventArgs e)
		{
			MakeUndo();
			
			if(General.Map.FormatInterface.HasCustomFields) 
			{
				foreach(Vertex v in vertices) fieldslist.Apply(v.Fields);
			}
			
			General.Map.IsChanged = true;
			if(OnValuesChanged != null)	OnValuesChanged(this, EventArgs.Empty);
			
			this.DialogResult = DialogResult.OK;
			this.Close();
		}

		private void cancel_Click(object sender, EventArgs e)
		{
			if (undocreated)
			{
				General.Map.UndoRedo.WithdrawUndo();

				if (General.Map.IsChanged && oldmapischanged == false)
					General.Map.ForceMapIsChangedFalse();
			}
			
			this.DialogResult = DialogResult.Cancel;
			this.Close();
		}

		private void tabcustom_MouseEnter(object sender, EventArgs e) 
		{
			fieldslist.Focus();
		}

		private void VertexEditForm_FormClosing(object sender, FormClosingEventArgs e) 
		{
			General.Settings.WriteSetting("windows." + configname + ".activetab", tabs.SelectedIndex);
		}

		private void VertexEditForm_HelpRequested(object sender, HelpEventArgs hlpevent)
		{
			General.ShowHelp("w_vertexedit.html");
			hlpevent.Handled = true;
		}

		#endregion
	}
}