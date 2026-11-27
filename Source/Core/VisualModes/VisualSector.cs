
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
using System.Buffers;
using System.Collections.Generic;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Rendering;

#endregion

namespace CodeImp.DoomBuilder.VisualModes
{
	public class VisualSector : IRenderResource, IDisposable
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		private readonly List<VisualGeometry> fixedgeometry;
		private readonly List<VisualGeometry> allgeometry;
		private readonly Dictionary<Sidedef, List<VisualGeometry>> sidedefgeometry;
		private VertexBuffer geobuffer;
		private bool updategeo;
		
		private readonly Sector sector;
		
		private bool isdisposed;

		#endregion

		#region ================== Properties

		internal List<VisualGeometry> FixedGeometry { get { return fixedgeometry; } }
		internal List<VisualGeometry> AllGeometry { get { return allgeometry; } }
		internal VertexBuffer GeometryBuffer { get { return geobuffer; } }
		internal bool NeedsUpdateGeo
        {
            get { return updategeo; }
            set { updategeo |= value; }
        }
		
		public bool IsDisposed { get { return isdisposed; } }
		public Sector Sector { get { return sector; } }

		#endregion

		#region ================== Constructor / Disposer

		public VisualSector(Sector s)
		{
			this.sector = s;
			allgeometry = new List<VisualGeometry>();
			fixedgeometry = new List<VisualGeometry>();
			sidedefgeometry = new Dictionary<Sidedef, List<VisualGeometry>>();
			this.sector.UpdateFogColor();

			General.Map.Graphics.RegisterResource(this);
		}

		public virtual void Dispose()
		{
			if(!isdisposed)
			{
				if(geobuffer != null) geobuffer.Dispose();
				geobuffer = null;

				if(General.Map != null && General.Map.Graphics != null)
					General.Map.Graphics.UnregisterResource(this);
				
				isdisposed = true;
			}
		}

		#endregion

		#region ================== Methods

		public virtual void UnloadResource()
		{
			if(geobuffer != null) geobuffer.Dispose();
			geobuffer = null;
            NeedsUpdateGeo = true;
		}

		public virtual void ReloadResource()
		{
		}

		public virtual void UpdateSectorData() { }
		public virtual void UpdateSectorGeometry(bool includeneighbours) { }

		public virtual bool SidedefGeometryReady(Sidedef sd) { return true; }
		public virtual void PrepareSidedefGeometry(Sidedef sd) { }
		
		public void Update(RenderDevice graphics)
		{
			int numverts = 0;
			WorldVertex[] lastvertices = null;

			if(geobuffer != null) geobuffer.Dispose();
			geobuffer = null;

			foreach(VisualGeometry geometry in allgeometry)
			{
				WorldVertex[] vertices = geometry.Vertices;
				if(vertices == null || vertices.Length == 0) continue;
				geometry.VertexOffset = numverts;
				numverts += vertices.Length;
				lastvertices = vertices;
			}

			if(numverts > 0)
			{
				geobuffer = new VertexBuffer();
				if(lastvertices.Length == numverts)
					graphics.SetBufferData(geobuffer, lastvertices);
				else
				{
					WorldVertex[] combined = ArrayPool<WorldVertex>.Shared.Rent(numverts);
					try
					{
						foreach(VisualGeometry geometry in allgeometry)
						{
							WorldVertex[] vertices = geometry.Vertices;
							if(vertices == null || vertices.Length == 0) continue;
							Array.Copy(vertices, 0, combined, geometry.VertexOffset, vertices.Length);
						}
						graphics.SetBufferData(geobuffer, combined, numverts);
					}
					finally { ArrayPool<WorldVertex>.Shared.Return(combined); }
				}
			}

			this.sector.UpdateFogColor();

            updategeo = false;
		}

		/// <summary>
		/// This adds geometry for this sector. If the geometry inherits from VisualSidedef then it
		/// will be added to the SidedefGeometry, otherwise it will be added as FixedGeometry.
		/// </summary>
		public void AddGeometry(VisualGeometry geo)
		{
            NeedsUpdateGeo = true;
			allgeometry.Add(geo);
			if(geo.Sidedef != null)
			{
				if(!sidedefgeometry.ContainsKey(geo.Sidedef))
					sidedefgeometry[geo.Sidedef] = new List<VisualGeometry>(3);
				sidedefgeometry[geo.Sidedef].Add(geo);
			}
			else
			{
				fixedgeometry.Add(geo);
			}
		}

		/// <summary>
		/// Reconciles a surface after its texture finishes loading. Texture dimensions
		/// can make a previously clipped wall appear, or remove its last triangles.
		/// Updating vertices alone does not update these draw/pick collections.
		/// </summary>
		public void SetGeometryPresent(VisualGeometry geo, bool present)
		{
			if(geo == null || !object.ReferenceEquals(geo.Sector, this) || isdisposed) return;
			if(present)
			{
				if(!allgeometry.Contains(geo)) AddGeometry(geo);
				return;
			}

			if(!allgeometry.Remove(geo)) return;
			if(geo.Sidedef == null)
				fixedgeometry.Remove(geo);
			else
			{
				List<VisualGeometry> parts;
				if(sidedefgeometry.TryGetValue(geo.Sidedef, out parts)) parts.Remove(geo);
			}
			NeedsUpdateGeo = true;
		}

		/// <summary>
		/// Removes the currently registered geometry for one sidedef without disposing
		/// its reusable visual objects. A caller can immediately set those objects up
		/// again and add whichever wall parts now exist.
		/// </summary>
		public void RemoveSidedefGeometry(Sidedef sd)
		{
			List<VisualGeometry> geometry;
			if(sd == null || !sidedefgeometry.TryGetValue(sd, out geometry)) return;

			foreach(VisualGeometry g in geometry) allgeometry.Remove(g);
			sidedefgeometry.Remove(sd);
			NeedsUpdateGeo = true;
		}

		/// <summary>
		/// This removes all geometry.
		/// </summary>
		public void ClearGeometry()
		{
			allgeometry.Clear();
			fixedgeometry.Clear();
			sidedefgeometry.Clear();
            NeedsUpdateGeo = true;
		}

		public List<VisualGeometry> GetSidedefGeometry(Sidedef sd)
		{
			if(sidedefgeometry.ContainsKey(sd)) return sidedefgeometry[sd];
			return new List<VisualGeometry>();
		}
		
		#endregion
	}
}
