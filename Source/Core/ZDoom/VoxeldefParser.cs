#region ================== Namespaces

using System;
using System.Collections.Generic;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.GZBuilder.Data;
using CodeImp.DoomBuilder.Rendering;

#endregion

namespace CodeImp.DoomBuilder.ZDoom
{
	public sealed class VoxeldefParser : ZDTextParser
	{
		internal override ScriptType ScriptType { get { return ScriptType.VOXELDEF; } }
		
		private Dictionary<string, ModelData> entries;
		internal Dictionary<string, ModelData> Entries { get { return entries; } }

		public override bool Parse(TextResourceData data, bool clearerrors) 
		{
			entries = new Dictionary<string, ModelData>(StringComparer.Ordinal);
			
			if(!base.AddTextResource(data))
			{
				if(clearerrors) ClearError();
				return true;
			}

			if(!base.Parse(data, clearerrors)) return false;

			List<string> spriteNames = new List<string>();
			string modelName = string.Empty;
			string prevToken = string.Empty;

			while(SkipWhitespace(true)) 
			{
				string token = ReadToken().ToLowerInvariant();
				if(string.IsNullOrEmpty(token)) continue;

				if(token == ",")
				{ 
					if(!string.IsNullOrEmpty(prevToken) && !spriteNames.Contains(prevToken)) spriteNames.Add(prevToken);
					prevToken = StripQuotes(token).ToUpperInvariant();
				} 
				else if(token == "=")
				{ 
					if(!string.IsNullOrEmpty(prevToken) && !spriteNames.Contains(prevToken)) spriteNames.Add(prevToken);

					SkipWhitespace(true);
					token = ReadToken();

					if(string.IsNullOrEmpty(token)) 
					{
						ReportError("Expected voxel name");
						return false;
					}

					modelName = StripQuotes(token).ToUpperInvariant();
				} 
				else if(token == "{")
				{
					ModelData mde = new ModelData { IsVoxel = true };
					float scale = 1.0f;

					while(SkipWhitespace(true)) 
					{
						token = ReadToken().ToLowerInvariant();
						if(string.IsNullOrEmpty(token)) continue;

						if(token == "}")
						{ 
							if(!string.IsNullOrEmpty(modelName) && spriteNames.Count > 0) 
							{
								mde.ModelNames.Add(modelName);
								mde.SetTransform(Matrix.RotationZ((float)Angle2D.DegToRad(mde.AngleOffset)), Matrix.Identity, new Vector3f(scale));

								foreach(string s in spriteNames)
								{
									entries[s] = mde;
								}

								modelName = string.Empty;
								prevToken = string.Empty;
								spriteNames.Clear();
							}

							break;
						} 
						else if(token == "overridepalette")
						{
							mde.OverridePalette = true;
						} 
						else if(token == "angleoffset")
						{
							if(!NextTokenIs("=")) return false;

							token = ReadToken();
							if(!ReadSignedFloat(token, ref mde.AngleOffset))
							{
								ReportError("Expected AngleOffset value, but got \"" + token + "\"");
								return false;
							}
						} 
						else if(token == "scale") 
						{
							if(!NextTokenIs("=")) return false;

							token = ReadToken();
							if(!ReadSignedFloat(token, ref scale)) 
							{
								ReportError("Expected Scale value, but got \"" + token + "\"");
								return false;
							}
						}

						prevToken = StripQuotes(token).ToUpperInvariant();
					}
				} 
				else 
				{
					prevToken = StripQuotes(token).ToUpperInvariant();
				}
			}

			return entries.Count > 0;
		}
	}
}
