using System.Collections.Generic;

namespace CodeImp.DoomBuilder.Config
{
	internal struct ScriptDocumentSettings
	{
		public Dictionary<int, HashSet<int>> FoldLevels;
		public int CaretPosition;
		public int FirstVisibleLine;
		public string Filename;
		public string ResourceLocation;
		public ScriptType ScriptType;
		public ScriptDocumentTabType TabType;
		public bool IsActiveTab;
		public long Hash;
	}

	public enum ScriptDocumentTabType
	{
		LUMP,
		RESOURCE,
		FILE,
	}
}
