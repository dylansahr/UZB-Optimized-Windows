using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Types;
using ScintillaNET;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace CodeImp.DoomBuilder.ZDoom
{

	public sealed class SOCMobjStructure : ActorStructure
	{
		#region ================== SOC Mobj Structure parsing
		
		internal SOCMobjStructure(ZDTextParser zdparser, string objname)
		{
			classname = string.Empty;

			SOCParser parser = (SOCParser)zdparser;

			if (string.IsNullOrEmpty(objname))
			{
				parser.ReportError("SOC object structure has no object name or map thing number");
				return;
			}
			else
				props["$title"] = new List<string> { objname };

			parser.ReadLine();

			while (parser.SkipWhitespace(false, true))
			{
				string token = parser.ReadToken();
				token = token.ToLowerInvariant();

				if (token == "\n")
				{
					break;
				}

				if (token.Contains("$"))
				{
					token = token.ToLowerInvariant().Trim(new char[] { '#' });

					switch (token)
					{
						case "$wallsprite":
						case "$flatsprite":
						case "$spawnceiling":
							flags[token.Substring(1)] = true;
							parser.ReadLine();
							break;
						case "$name":
							token = "$title";
							goto default;
						default:
							props[token] = new List<string> { parser.SkipWhitespace(false, true) ? parser.ReadLine() : "" };
							break;
					}
				}
				else
				{
					string tokenname = token;
					parser.SkipWhitespace(false, true);
					token = parser.ReadToken();

					if (token != "=")
					{
						parser.ReportError("Invalid SOC object parameter definition, missing =");
						return;
					}

					parser.SkipWhitespace(true, true);
					token = parser.ReadLine();

					int comment = token.IndexOf('#');
					if (comment >= 0)
						token = token.Substring(0, comment);

					tokenname = tokenname.ToLowerInvariant();

					List<string> values = new List<string>() { token.TrimEnd(new char[] { ',' }) };

					switch (tokenname)
					{
						case "scale":
							props["xscale"] = values;
							props["yscale"] = values;
							break;
						case "doomednum":
						case "mapthingnum":
							if (!int.TryParse(values[0], out doomednum))
								doomednum = 0;
							goto default;
						case "height":
						case "radius":
							props[tokenname] = new List<string>() { ReadFracunit(values[0], parser) };
							break;
						default:
							props[tokenname] = values;
							break;
					}
				}
			}

			ParseCustomArguments();
		}

		#endregion
	}
}
