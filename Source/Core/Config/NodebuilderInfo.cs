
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
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Compilers;

#endregion

namespace CodeImp.DoomBuilder.Config
{
	internal class NodebuilderInfo : IComparable<NodebuilderInfo>
	{
		internal const string AutomaticName = "zdbsp_auto";
		private const int LargeTextmapBytes = 1024 * 1024;
		private const int LargeBinaryLinedefBytes = 8192 * 14;
		#region ================== Constants

		#endregion

		#region ================== Variables

		private readonly string name;
		private readonly string title;
		private readonly string description;
		private readonly CompilerInfo compiler;
		private readonly string parameters;
		private readonly bool specialoutputfile;
		
		#endregion

		#region ================== Properties

		public string Name { get { return name; } }
		public string Title { get { return title; } }
		public string Description { get { return description; } }
		public CompilerInfo Compiler { get { return compiler; } }
		public string Parameters { get { return parameters; } }
		public bool HasSpecialOutputFile { get { return specialoutputfile; } }

		#endregion

		#region ================== Constructor / Disposer

		public NodebuilderInfo(string filename, string name, Configuration cfg)
		{
			General.WriteLogLine("Registered nodebuilder configuration \"" + name + "\" from \"" + filename + "\"");
			
			this.name = name;
			this.compiler = null;
			this.title = cfg.ReadSetting("nodebuilders." + name + ".title", "<untitled configuration>");
			this.description = cfg.ReadSetting("nodebuilders." + name + ".description", "No additional guidance is available for this node builder.");
			string compilername = cfg.ReadSetting("nodebuilders." + name + ".compiler", "");
			this.parameters = cfg.ReadSetting("nodebuilders." + name + ".parameters", "");
			
			this.specialoutputfile = this.parameters.Contains("%FO");
			
			foreach(CompilerInfo c in General.Compilers)
			{
				if(c.Name == compilername)
				{
					this.compiler = c;
					break;
				}
			}
			
			if(this.compiler == null) throw new Exception("Compiler \"" + compilername + "\" is not defined");
		}

		public NodebuilderInfo()
		{
			this.name = "";
			this.compiler = null;
			this.title = "[do not build nodes]";
			this.description = "Saves without playable BSP nodes. Use only for special troubleshooting.";
			this.parameters = "";
			this.specialoutputfile = false;
		}
		
		#endregion

		#region ================== Methods

		public int CompareTo(NodebuilderInfo other)
		{
			return String.Compare(name, other.name, StringComparison.Ordinal);
		}
		
		public override string ToString()
		{
			return title;
		}
		
		public Compiler CreateCompiler()
		{
			return compiler.Create();
		}

		internal static string GetAutomaticProfileName(bool udmf, bool large)
		{
			string prefix = Environment.OSVersion.Platform == PlatformID.Unix ? "zdbsp-linux_" : "zdbsp_";
			return prefix + (udmf ? "udmf_" : "") + (large ? "large" : "normal");
		}

		internal static bool IsLargeMap(WAD wad, string mapName, bool udmf)
		{
			int header = wad.FindLumpIndex(mapName);
			int geometryIndex = header + (udmf ? 1 : 2);
			if(header < 0 || geometryIndex >= wad.Lumps.Count) return false;
			Lump geometry = wad.Lumps[geometryIndex];
			return udmf ? geometry.Name == "TEXTMAP" && geometry.Length >= LargeTextmapBytes
				: geometry.Name == "LINEDEFS" && geometry.Length >= LargeBinaryLinedefBytes;
		}
		
		#endregion
	}
}
