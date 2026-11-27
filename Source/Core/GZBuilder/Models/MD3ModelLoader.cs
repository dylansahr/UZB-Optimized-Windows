using CodeImp.DoomBuilder.GZBuilder.Data;
using CodeImp.DoomBuilder.Rendering;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CodeImp.DoomBuilder.GZBuilder.Models
{
    internal class MD3ModelLoader : ModelLoader
    {
        internal static ModelLoadResult Load(ref BoundingBoxSizes bbs, Dictionary<int, string> skins, Stream s, int frame)
        {
            long start = s.Position;
            ModelLoadResult result = new ModelLoadResult();

            using (var br = new BinaryReader(s, Encoding.ASCII))
            {
                string magic = ReadString(br, 4);
                if (magic != "IDP3")
                {
                    result.Errors = "unknown header: expected \"IDP3\", but got \"" + magic + "\"";
                    return result;
                }

                int modelVersion = br.ReadInt32();
                if (modelVersion != 15)
                {
                    result.Errors = "expected MD3 version 15, but got " + modelVersion;
                    return result;
                }

                s.Position += 76;
                int numSurfaces = br.ReadInt32();
                s.Position += 12;
                int ofsSurfaces = br.ReadInt32();

                s.Position = ofsSurfaces + start;

                List<int> polyIndecesList = new List<int>();
                List<WorldVertex> vertList = new List<WorldVertex>();

                Dictionary<string, List<List<int>>> polyIndecesListsPerTexture = new Dictionary<string, List<List<int>>>(StringComparer.Ordinal);
                Dictionary<string, List<WorldVertex>> vertListsPerTexture = new Dictionary<string, List<WorldVertex>>(StringComparer.Ordinal);
                Dictionary<string, List<int>> vertexOffsets = new Dictionary<string, List<int>>(StringComparer.Ordinal);
                bool useskins = false;

                for (int c = 0; c < numSurfaces; c++)
                {
                    string skin = "";
                    string error = ReadSurface(ref bbs, ref skin, br, polyIndecesList, vertList, frame);

                    if (!string.IsNullOrEmpty(error))
                    {
                        result.Errors = error;
                        return result;
                    }

                    if (skins == null)
                    {
                        skin = string.Empty;
                    }
                    else if (skins.ContainsKey(c))
                    {
                        skin = skins[c];
                    }

                    if (!string.IsNullOrEmpty(skin))
                    {
                        useskins = true;

                        if (polyIndecesListsPerTexture.ContainsKey(skin))
                        {
                            polyIndecesListsPerTexture[skin].Add(polyIndecesList);
                            vertListsPerTexture[skin].AddRange(vertList.ToArray());
                            vertexOffsets[skin].Add(vertList.Count);
                        }
                        else
                        {
                            polyIndecesListsPerTexture.Add(skin, new List<List<int>> { polyIndecesList });
                            vertListsPerTexture.Add(skin, vertList);
                            vertexOffsets.Add(skin, new List<int> { vertList.Count });
                        }

                        polyIndecesList = new List<int>();
                        vertList = new List<WorldVertex>();
                    }
                }

                if (!useskins)
                {
                    CreateMesh(ref result, vertList, polyIndecesList);
                    result.Skins.Add("");
                }
                else
                {
                    foreach (KeyValuePair<string, List<List<int>>> group in polyIndecesListsPerTexture)
                    {
                        polyIndecesList = new List<int>();
                        int offset = 0;

                        for (int i = 0; i < group.Value.Count; i++)
                        {
                            if (i > 0)
                            {
                                offset += vertexOffsets[group.Key][i - 1];
                                for (int c = 0; c < group.Value[i].Count; c++)
                                    group.Value[i][c] += offset;
                            }
                            polyIndecesList.AddRange(group.Value[i].ToArray());
                        }

                        CreateMesh(ref result, vertListsPerTexture[group.Key], polyIndecesList);
                        result.Skins.Add(group.Key.ToLowerInvariant());
                    }
                }
            }

            return result;
        }

        private static string ReadSurface(ref BoundingBoxSizes bbs, ref string skin, BinaryReader br, List<int> polyIndecesList, List<WorldVertex> vertList, int frame)
        {
            int vertexOffset = vertList.Count;
            long start = br.BaseStream.Position;

            string magic = ReadString(br, 4);
            if (magic != "IDP3") return "error while reading surface. Unknown header: expected \"IDP3\", but got \"" + magic + "\"";

            string name = ReadString(br, 64);
            int flags = br.ReadInt32();
            int numFrames = br.ReadInt32();
            int numShaders = br.ReadInt32();
            int numVerts = br.ReadInt32();
            int numTriangles = br.ReadInt32();
            int ofsTriangles = br.ReadInt32();
            int ofsShaders = br.ReadInt32();
            int ofsST = br.ReadInt32();
            int ofsNormal = br.ReadInt32();
            int ofsEnd = br.ReadInt32();

            if (frame < 0 || frame >= numFrames)
            {
                return "frame " + frame + " is outside of model's frame range [0.." + (numFrames - 1) + "]";
            }

            if (start + ofsTriangles != br.BaseStream.Position)
                br.BaseStream.Position = start + ofsTriangles;

            for (int i = 0; i < numTriangles * 3; i++)
                polyIndecesList.Add(vertexOffset + br.ReadInt32());

            if (start + ofsShaders != br.BaseStream.Position)
                br.BaseStream.Position = start + ofsShaders;

            skin = ReadString(br, 64);

            if (start + ofsST != br.BaseStream.Position)
                br.BaseStream.Position = start + ofsST;

            for (int i = 0; i < numVerts; i++)
            {
                WorldVertex v = new WorldVertex();
                v.c = -1;
                v.u = br.ReadSingle();
                v.v = br.ReadSingle();

                vertList.Add(v);
            }

            long vertoffset = start + ofsNormal + numVerts * 8 * frame;
            if (br.BaseStream.Position != vertoffset) br.BaseStream.Position = vertoffset;

            for (int i = vertexOffset; i < vertexOffset + numVerts; i++)
            {
                WorldVertex v = vertList[i];

                v.y = -(float)br.ReadInt16() / 64;
                v.x = (float)br.ReadInt16() / 64;
                v.z = (float)br.ReadInt16() / 64;

                BoundingBoxTools.UpdateBoundingBoxSizes(ref bbs, v);

                var lat = br.ReadByte() * (2 * Math.PI) / 255.0;
                var lng = br.ReadByte() * (2 * Math.PI) / 255.0;

                v.nx = (float)(Math.Sin(lng) * Math.Sin(lat));
                v.ny = -(float)(Math.Cos(lng) * Math.Sin(lat));
                v.nz = (float)(Math.Cos(lat));

                vertList[i] = v;
            }

            if (start + ofsEnd != br.BaseStream.Position)
                br.BaseStream.Position = start + ofsEnd;
            return "";
        }
    }
}
