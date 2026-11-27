using System.Collections.Generic;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.GZBuilder.Data;

namespace CodeImp.DoomBuilder.ZDoom.Scripting
{
	internal sealed class DecorateParserSE : ZDTextParser
	{
		internal override ScriptType ScriptType { get { return ScriptType.DECORATE; } }
		
		private readonly List<ScriptItem> actors;
		public List<ScriptItem> Actors { get { return actors; } }

		public DecorateParserSE() 
		{
			actors = new List<ScriptItem>();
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
                int startpos = (int)datastream.Position;
                string token = ReadToken();
				if(string.IsNullOrEmpty(token) || token.ToUpperInvariant() != "ACTOR") continue;

				SkipWhitespace(true);
				List<string> definition = new List<string>();
                definition.Add(token);

				do
				{
					token = ReadToken(false);
					if(string.IsNullOrEmpty(token) || token == "{" || token == "}") break;
					definition.Add(token);
				} while(SkipWhitespace(false));

				string name = string.Join(" ", definition.ToArray());
				if(!string.IsNullOrEmpty(name)) actors.Add(new ScriptItem(name, startpos, false));
			}

			actors.Sort(ScriptItem.SortByName);
			return true;
		}
	}
}
