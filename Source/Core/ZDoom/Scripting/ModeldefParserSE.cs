
#region ================== Namespaces

using System.Collections.Generic;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.GZBuilder.Data;

#endregion

namespace CodeImp.DoomBuilder.ZDoom.Scripting
{
	internal sealed class ModeldefParserSE : ZDTextParser 
	{
		internal override ScriptType ScriptType { get { return ScriptType.MODELDEF; } }
		
		private readonly List<ScriptItem> models;
		internal List<ScriptItem> Models { get { return models; } }

		public ModeldefParserSE() 
		{
			models = new List<ScriptItem>();
		}

		public override bool Parse(TextResourceData data, bool clearerrors) 
		{
			if(!base.AddTextResource(data))
			{
				if(clearerrors) ClearError();
				return true;
			}

			if(!base.Parse(data, clearerrors)) return false;

			while(SkipWhitespace(true)) 
			{
				string token = ReadToken();
				if(string.IsNullOrEmpty(token) || token.ToUpperInvariant() != "MODEL") continue; 

				SkipWhitespace(true);
				int startpos = (int)datastream.Position;
				string modelname = ReadToken();

				SkipWhitespace(true);
				token = ReadToken();

				if(token == "{") 
				{
					ScriptItem i = new ScriptItem(modelname, startpos, false);
					models.Add(i);
				}

				while(SkipWhitespace(true))
				{
					token = ReadToken();
					if(string.IsNullOrEmpty(token) || token == "}") break;
				}
			}

			models.Sort(ScriptItem.SortByName);
			return true;
		}
	}
}
