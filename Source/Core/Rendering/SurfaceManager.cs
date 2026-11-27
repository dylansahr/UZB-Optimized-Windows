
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
using System.Drawing;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Map;

#endregion

namespace CodeImp.DoomBuilder.Rendering
{
	internal class SurfaceManager : IRenderResource
	{
		#region ================== Constants
		
		private const int MAX_VERTICES_PER_BUFFER = 30000;
		
		public const int MAX_VERTICES_PER_SECTOR = 6000;
		
		#endregion
		
		#region ================== Variables
		
		private Dictionary<int, SurfaceBufferSet> sets;
		
		private List<VertexBuffer> lockedbuffers;
		
		private Dictionary<ImageData, List<SurfaceEntry>> surfaces;
		private Stack<List<SurfaceEntry>> surfacegrouppool;
		
		private int surfacevertexoffsetmul;
		
		private bool resourcesunloaded;

		#endregion

		#region ================== Properties

		#endregion

		#region ================== Constructor / Disposer
		
		public SurfaceManager()
		{
			sets = new Dictionary<int, SurfaceBufferSet>();
			lockedbuffers = new List<VertexBuffer>();
			surfaces = new Dictionary<ImageData, List<SurfaceEntry>>();
			surfacegrouppool = new Stack<List<SurfaceEntry>>();

			General.Map.Graphics.RegisterResource(this);
		}
		
		public void Dispose()
		{
			if(sets != null)
			{
				General.Map.Graphics.UnregisterResource(this);
				
				foreach(KeyValuePair<int, SurfaceBufferSet> set in sets)
				{
					for(int i = 0; i < set.Value.buffers.Count; i++)
					{
						if(set.Value.buffers[i] != null)
						{
							set.Value.buffers[i].Dispose();
							set.Value.buffers[i] = null;
						}
					}
				}
				
				sets = null;
			}

			if(surfaces != null)
			{
				ResetSurfaceGroups();
				surfacegrouppool.Clear();
				surfaces = null;
				surfacegrouppool = null;
			}
		}
		
		#endregion

		#region ================== Management

		public void UnloadResource()
		{
			resourcesunloaded = true;
			foreach(KeyValuePair<int, SurfaceBufferSet> set in sets)
			{
				for(int i = 0; i < set.Value.buffers.Count; i++)
				{
					if(set.Value.buffers[i] != null)
					{
						set.Value.buffers[i].Dispose();
						set.Value.buffers[i] = null;
					}
				}
			}
			
			lockedbuffers.Clear();
		}

		public void ReloadResource()
		{
			foreach(KeyValuePair<int, SurfaceBufferSet> set in sets)
			{
				for(int i = 0; i < set.Value.buffersizes.Count; i++)
				{
					VertexBuffer b = new VertexBuffer();
                    General.Map.Graphics.SetBufferData(b, set.Value.buffersizes[i], VertexFormat.Flat);

                    foreach (SurfaceEntry e in set.Value.entries)
					{
						if(e.bufferindex == i)
						{
                            General.Map.Graphics.SetBufferSubdata(b, e.vertexoffset, e.floorvertices);
                            General.Map.Graphics.SetBufferSubdata(b, e.vertexoffset + e.floorvertices.Length, e.ceilvertices);
						}
					}

					set.Value.buffers[i] = b;
				}
			}
			
			resourcesunloaded = false;
		}
		
		public void Reset()
		{
			foreach(KeyValuePair<int, SurfaceBufferSet> set in sets)
			{
				foreach(SurfaceEntry entry in set.Value.entries)
				{
					entry.numvertices = -1;
					entry.bufferindex = -1;
				}
				
				foreach(SurfaceEntry entry in set.Value.holes)
				{
					entry.numvertices = -1;
					entry.bufferindex = -1;
				}

				foreach(VertexBuffer vb in set.Value.buffers)
					vb.Dispose();
			}

			sets = new Dictionary<int, SurfaceBufferSet>();
		}

		
		public void AllocateBuffers()
		{
			Dictionary<int, int> sectorverts = new Dictionary<int, int>();
			foreach(Sector s in General.Map.Map.Sectors)
			{
				if(s.Triangles != null)
				{
					int numvertices = s.Triangles.Vertices.Count;
					while(numvertices > 0)
					{
						int vertsinentry = (numvertices > MAX_VERTICES_PER_SECTOR) ? MAX_VERTICES_PER_SECTOR : numvertices;
						
						if(!sectorverts.ContainsKey(vertsinentry))
							sectorverts.Add(vertsinentry, 0);
						sectorverts[vertsinentry]++;

						numvertices -= vertsinentry;
					}
				}
			}
			
			foreach(KeyValuePair<int, int> sv in sectorverts)
			{
				if(sv.Key > 0)
				{
					SurfaceBufferSet set = GetSet(sv.Key);
					
					int neededentries = sv.Value;
					int freeentriesneeded = neededentries - set.entries.Count;

					EnsureFreeBufferSpace(set, freeentriesneeded);
				}
			}
		}

		private void EnsureFreeBufferSpace(SurfaceBufferSet set, int freeentries)
		{
			VertexBuffer vb = null;
			
			int addentries = freeentries - set.holes.Count;

			int bufferindex = set.buffers.Count - 1;

			int verticesperentry = set.numvertices * 2;
			int maxentriesperbuffer = MAX_VERTICES_PER_BUFFER / verticesperentry;

			if((bufferindex > -1) && (set.buffersizes[bufferindex] >= (maxentriesperbuffer * verticesperentry)))
				bufferindex = -1;
			
			while(addentries > 0)
			{
				if((bufferindex == -1) || (bufferindex > (set.buffers.Count - 1)))
				{
					int bufferentries = (addentries > maxentriesperbuffer) ? maxentriesperbuffer : addentries;

					int buffernumvertices = bufferentries * verticesperentry;

					if(!resourcesunloaded)
					{
						vb = new VertexBuffer();
                        General.Map.Graphics.SetBufferData(vb, buffernumvertices, VertexFormat.Flat);

						set.buffers.Add(vb);
					}
					else
					{
						set.buffers.Add(null);
					}
					
					set.buffersizes.Add(buffernumvertices);
					for(int i = 0; i < bufferentries; i++)
						set.holes.Add(new SurfaceEntry(set.numvertices, set.buffers.Count - 1, i * verticesperentry));

					addentries -= bufferentries;
				}
				else
				{
					if((set.buffers[bufferindex] != null) && !resourcesunloaded)
						set.buffers[bufferindex].Dispose();

					List<SurfaceEntry> theseentries = new List<SurfaceEntry>();
					foreach(SurfaceEntry e in set.entries)
					{
						if(e.bufferindex == bufferindex)
							theseentries.Add(e);
					}

					int bufferentries = ((theseentries.Count + addentries) > maxentriesperbuffer) ? maxentriesperbuffer : (theseentries.Count + addentries);

					int buffernumvertices = bufferentries * verticesperentry;

					if(!resourcesunloaded)
					{
						vb = new VertexBuffer();
                        General.Map.Graphics.SetBufferData(vb, buffernumvertices, VertexFormat.Flat);
                    }

                    int vertexoffset = 0;
					foreach(SurfaceEntry e in theseentries)
					{
						if(!resourcesunloaded)
						{
							General.Map.Graphics.SetBufferSubdata(vb, vertexoffset, e.floorvertices);
							General.Map.Graphics.SetBufferSubdata(vb, vertexoffset + e.floorvertices.Length, e.ceilvertices);
						}

						e.vertexoffset = vertexoffset;

						vertexoffset += verticesperentry;
					}

					if(!resourcesunloaded)
					{
						set.buffers[bufferindex] = vb;
					}
					else
					{
						set.buffers[bufferindex] = null;
					}

					set.buffersizes[bufferindex] = buffernumvertices;
					set.holes.Clear();
					for(int i = 0; i < bufferentries - theseentries.Count; i++)
						set.holes.Add(new SurfaceEntry(set.numvertices, bufferindex, i * verticesperentry + vertexoffset));

					addentries -= bufferentries;
				}

				bufferindex = set.buffers.Count;
			}
		}
		
		public void UpdateSurfaces(SurfaceEntryCollection entries, SurfaceUpdate update)
		{
			if((entries.Count > 0) && (entries.totalvertices != update.numvertices))
			{
				FreeSurfaces(entries);
				entries.Clear();
			}
			
			if((entries.Count == 0) && (update.numvertices > 0))
			{
				#if DEBUG
				if((update.floorvertices == null) || (update.ceilvertices == null))
					General.Fail("We need both floor and ceiling vertices when the number of vertices changes!");
				#endif
				
				int vertsremaining = update.numvertices;
				while(vertsremaining > 0)
				{
					int vertsinentry = (vertsremaining > MAX_VERTICES_PER_SECTOR) ? MAX_VERTICES_PER_SECTOR : vertsremaining;

					SurfaceBufferSet set = GetSet(vertsinentry);

					EnsureFreeBufferSpace(set, 1);

					SurfaceEntry e = set.holes[set.holes.Count - 1];
					set.holes.RemoveAt(set.holes.Count - 1);
					set.entries.Add(e);
					
					e.floorvertices = new FlatVertex[vertsinentry];
					e.ceilvertices = new FlatVertex[vertsinentry];
					Array.Copy(update.floorvertices, update.numvertices - vertsremaining, e.floorvertices, 0, vertsinentry);
					Array.Copy(update.ceilvertices, update.numvertices - vertsremaining, e.ceilvertices, 0, vertsinentry);
					e.floortexture = update.floortexture;
					e.ceiltexture = update.ceiltexture;
					e.hidden = update.hidden;
                    e.desaturation = update.desaturation;
					
					entries.Add(e);
					vertsremaining -= vertsinentry;
				}
			}
			else
			{
				int vertsremaining = update.numvertices;
				foreach(SurfaceEntry e in entries)
				{
					if(update.floorvertices != null)
					{
						Array.Copy(update.floorvertices, update.numvertices - vertsremaining, e.floorvertices, 0, e.numvertices);
						e.floortexture = update.floortexture;
					}

					if(update.ceilvertices != null)
					{
						Array.Copy(update.ceilvertices, update.numvertices - vertsremaining, e.ceilvertices, 0, e.numvertices);
						e.ceiltexture = update.ceiltexture;
					}

					e.hidden = update.hidden;
                    e.desaturation = update.desaturation;

                    vertsremaining -= e.numvertices;
				}
			}

			entries.totalvertices = update.numvertices;
			
			foreach(SurfaceEntry e in entries)
			{
				SurfaceBufferSet set = GetSet(e.numvertices);

				e.UpdateBBox();
				
				if(!resourcesunloaded)
				{
					VertexBuffer vb = set.buffers[e.bufferindex];
                    General.Map.Graphics.SetBufferSubdata(vb, e.vertexoffset, e.floorvertices);
                    General.Map.Graphics.SetBufferSubdata(vb, e.vertexoffset + e.floorvertices.Length, e.ceilvertices);
				}
			}
		}

		public void FreeSurfaces(SurfaceEntryCollection entries)
		{
			foreach(SurfaceEntry e in entries)
			{
				if((e.numvertices > 0) && (e.bufferindex > -1))
				{
					SurfaceBufferSet set = sets[e.numvertices];
					set.entries.Remove(e);
					SurfaceEntry newentry = new SurfaceEntry(e);
					set.holes.Add(newentry);
				}
				e.numvertices = -1;
				e.bufferindex = -1;
			}
		}
		
		public void UnlockBuffers()
		{
			if(!resourcesunloaded)
			{
				lockedbuffers.Clear();
			}
		}
		
		private SurfaceBufferSet GetSet(int numvertices)
		{
			SurfaceBufferSet set;
			
			if(!sets.ContainsKey(numvertices))
			{
				set = new SurfaceBufferSet();
				set.numvertices = numvertices;
				set.buffers = new List<VertexBuffer>();
				set.buffersizes = new List<int>();
				set.entries = new List<SurfaceEntry>();
				set.holes = new List<SurfaceEntry>();
				sets.Add(numvertices, set);
			}
			else
			{
				set = sets[numvertices];
			}

			return set;
		}
		
		#endregion
		
		#region ================== Rendering
		
		internal void RenderSectorFloors(RectangleF viewport, bool skipHidden)
		{
			ResetSurfaceGroups();
			surfacevertexoffsetmul = 0;
			
			foreach(KeyValuePair<int, SurfaceBufferSet> set in sets)
			{
				foreach(SurfaceEntry entry in set.Value.entries)
				{
					if(SurfaceEntryIsVisible(entry, viewport, skipHidden))
						AddSurfaceEntryForRendering(entry, entry.floortexture);
				}
			}
		}
		
		internal void RenderSectorCeilings(RectangleF viewport, bool skipHidden)
		{
			ResetSurfaceGroups();
			surfacevertexoffsetmul = 1;
			
			foreach(KeyValuePair<int, SurfaceBufferSet> set in sets)
			{
				foreach(SurfaceEntry entry in set.Value.entries)
				{
					if(SurfaceEntryIsVisible(entry, viewport, skipHidden))
						AddSurfaceEntryForRendering(entry, entry.ceiltexture);
				}
			}
		}

		internal void RenderSectorBrightness(RectangleF viewport, bool skipHidden)
		{
			ResetSurfaceGroups();
			surfacevertexoffsetmul = 0;
			
			foreach(KeyValuePair<int, SurfaceBufferSet> set in sets)
			{
				foreach(SurfaceEntry entry in set.Value.entries)
				{
					if(SurfaceEntryIsVisible(entry, viewport, skipHidden))
						AddSurfaceEntryForRendering(entry, 0);
				}
			}
		}

		private bool SurfaceEntryIsVisible(SurfaceEntry entry, RectangleF viewport, bool skipHidden)
		{
			if (skipHidden && entry.hidden)
				return false;

			return entry.bbox.IntersectsWith(viewport);
		}

		private void ResetSurfaceGroups()
		{
			foreach(List<SurfaceEntry> group in surfaces.Values)
			{
				group.Clear();
				surfacegrouppool.Push(group);
			}

			surfaces.Clear();
		}

		private void AddSurfaceEntryForRendering(SurfaceEntry entry, long longimagename)
		{
			ImageData img;
			if(longimagename == 0)
			{
				img = General.Map.Data.WhiteTexture;
			}
			else
			{
				if(longimagename == MapSet.EmptyLongName) 
				{
					img = General.Map.Data.MissingTexture3D;
				}
				else 
				{
					img = General.Map.Data.GetFlatImage(longimagename);

					if(img is UnknownImage)
					{
						img = General.Map.Data.UnknownTexture3D;
					}
					else
					{
						if(!img.IsImageLoaded || img.LoadFailed) 
						{
							img = General.Map.Data.WhiteTexture;
						}
					}
				}
			}
			
			List<SurfaceEntry> group;
			if(!surfaces.TryGetValue(img, out group))
			{
				group = (surfacegrouppool.Count > 0) ? surfacegrouppool.Pop() : new List<SurfaceEntry>();
				surfaces.Add(img, group);
			}

			group.Add(entry);
		}
		
		internal void RenderSectorSurfaces(RenderDevice graphics)
		{
			if(!resourcesunloaded)
			{
				ShaderName pass = (Renderer.FullBrightness && General.Map.Renderer2D.ViewMode != ViewMode.Brightness) ? ShaderName.display2d_fullbright : ShaderName.display2d_normal;
				foreach(KeyValuePair<ImageData, List<SurfaceEntry>> imgsurfaces in surfaces)
				{
                    graphics.SetShader(pass);
                    graphics.SetTexture(imgsurfaces.Key.Texture);
					
					VertexBuffer lastbuffer = null;
					foreach(SurfaceEntry entry in imgsurfaces.Value)
					{
                        graphics.SetUniform(UniformName.desaturation, (float)entry.desaturation);
                        
						SurfaceBufferSet set = sets[entry.numvertices];
						if(set.buffers[entry.bufferindex] != lastbuffer)
						{
							lastbuffer = set.buffers[entry.bufferindex];
							graphics.SetVertexBuffer(lastbuffer);
						}

						graphics.Draw(PrimitiveType.TriangleList, entry.vertexoffset + (entry.numvertices * surfacevertexoffsetmul), entry.numvertices / 3);
					}
				}
                graphics.SetUniform(UniformName.desaturation, 0.0f);
            }
		}
		
		#endregion
	}
}
