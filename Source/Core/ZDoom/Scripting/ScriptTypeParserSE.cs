
#region ================== Namespaces

using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data;

#endregion

namespace CodeImp.DoomBuilder.ZDoom.Scripting
{
	internal sealed class ScriptTypeParserSE : ZDTextParser
	{
		internal override ScriptType ScriptType { get { return scripttype; } }
		private ScriptType scripttype;

		internal ScriptTypeParserSE()
		{
			scripttype = ScriptType.UNKNOWN;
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
                long cpos = datastream.Position;

				if(!string.IsNullOrEmpty(token))
				{
					token = token.ToUpperInvariant();

					if(token == "MODEL")
					{
						SkipWhitespace(true);
						ReadToken();
						SkipWhitespace(true);
						token = ReadToken();

						if(token == "{")
						{
							scripttype = ScriptType.MODELDEF;
							return true;
						}

					}
					else if(token == "SCRIPT")
					{
						SkipWhitespace(true);
						ReadToken();
						SkipWhitespace(true);
						ReadToken();
						SkipWhitespace(true);
						token = ReadToken();

						if(token == "{")
						{
							scripttype = ScriptType.ACS;
							return true;
						}

					}
					else if(token == "ACTOR")
					{
						SkipWhitespace(true);
						ReadToken();

						SkipWhitespace(true);
						token = ReadToken();

						if(token == ":" || token == "{" || (token != null && token.ToUpperInvariant() == "REPLACES"))
						{
							scripttype = ScriptType.DECORATE;
							return true;
						}

						SkipWhitespace(true);
						token = ReadToken();

                        if (token != "{")
                        {
                            SkipWhitespace(true);
                            token = ReadToken();
                        }

						if(token == "{")
						{
							scripttype = ScriptType.DECORATE;
							return true;
						}
					}
                    else if(token == "CLASS" || token == "STRUCT" || token == "ENUM" || token == "EXTEND")
                    {
                        if (token == "EXTEND")
                        {
                            SkipWhitespace(true);
                            token = ReadToken();
                            if (!string.IsNullOrEmpty(token))
                                token = token.ToUpperInvariant();
                        }

                        string otoken = token;

                        SkipWhitespace(true);
                        ReadToken();

                        SkipWhitespace(true);
                        token = ReadToken();

                        if ((otoken != "ENUM" && (token == ":" || token == ";")) || token == "{" || (otoken == "CLASS" && (token != null && token.ToUpperInvariant() == "REPLACES")))
                        {
                            scripttype = ScriptType.ZSCRIPT;
                            return true;
                        }

                        SkipWhitespace(true);
                        token = ReadToken();

                        if (token == "{" || token == ";")
                        {
                            scripttype = ScriptType.ZSCRIPT;
                            return true;
                        }
                        return true;
                    }
				}

                datastream.Position = cpos;
			}

			return false;
		}
	}
}
