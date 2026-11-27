using System.IO;

namespace CodeImp.DoomBuilder.ZDoom
{

    public sealed class DecorateStateStructure : StateStructure
    {
        #region ================== DECORATE State Structure parsing

        internal DecorateStateStructure(ActorStructure actor, ZDTextParser zdparser)
        {
            DecorateParser parser = (DecorateParser)zdparser;
            string lasttoken = "";

            while (parser.SkipWhitespace(true))
            {
                string token = parser.ReadToken().ToLowerInvariant();

                if ((token == "loop") || (token == "stop") || (token == "wait") || (token == "fail"))
                {
                        
                    long cpos = parser.DataStream.Position;
                    parser.SkipWhitespace(false);
                    string newline = parser.ReadToken();
                    parser.DataStream.Position = cpos;
                    if (newline == "\n")
                    {
                        lasttoken = token;
                        continue;
                    }
                }

                if (token == "goto")
                {
                    gotostate = new DecorateStateGoto(actor, parser);
                    if (parser.HasError) return;
                }
                else if (token == ":")
                {
                    if (!string.IsNullOrEmpty(lasttoken))
                        parser.DataStream.Seek(-(lasttoken.Length + 1), SeekOrigin.Current);

                    goto endofallthings;
                }
                else if (token == "{")
                {
                    int bracelevel = 1;
                    while (!string.IsNullOrEmpty(token) && bracelevel > 0)
                    {
                        parser.SkipWhitespace(false);
                        token = parser.ReadToken();
                        switch (token)
                        {
                            case "{": bracelevel++; break;
                            case "}": bracelevel--; break;
                        }
                    }
                }
                else if (token == "}")
                {
                    parser.DataStream.Seek(-1, SeekOrigin.Current);

                    goto endofallthings;
                }
                else
                {
                    token = parser.StripTokenQuotes(token);
                    if (string.IsNullOrEmpty(token))
                    {
                        parser.ReportError("Expected sprite name");
                        return;
                    }

                    parser.SkipWhitespace(true);
                    string spriteframes = parser.StripTokenQuotes(parser.ReadToken());
                    if (string.IsNullOrEmpty(spriteframes))
                    {
                        parser.ReportError("Expected sprite frame");
                        return;
                    }

                    if (spriteframes == ":")
                    {
                        parser.DataStream.Seek(-(token.Length + 1), SeekOrigin.Current);

                        goto endofallthings;
                    }

                    FrameInfo info = new FrameInfo();
                    if (spriteframes.Length > 0)
                    {
                        if (token.Length != 4)
                        {
                            parser.LogWarning("Invalid sprite name \"" + token.ToUpperInvariant() + "\". Sprite names must be exactly 4 characters long");
                        }
                        else
                        {
                            string spritename = (token + spriteframes[0]).ToUpperInvariant();

                            if ( !spritename.StartsWith("----") && !spritename.Contains("#"))
                            {
                                info.Sprite = spritename;
                                int duration = -1;
                                parser.SkipWhitespace(false);
                                string durationstr = parser.ReadToken();
                                if (durationstr == "-")
                                    durationstr += parser.ReadToken();
                                if (string.IsNullOrEmpty(durationstr) || durationstr == "\n")
                                {
                                    parser.ReportError("Expected frame duration");
                                    return;
                                }
                                if (!int.TryParse(durationstr.Trim(), out duration))
                                    parser.DataStream.Seek(-(durationstr.Length), SeekOrigin.Current);
                                info.Duration = duration;
                                sprites.Add(info);
                            }
                        }
                    }

                    parser.SkipWhitespace(false);
                    string t = parser.ReadToken();
                    while (!string.IsNullOrEmpty(t) && t != "\n")
                    {
                        if (t == "bright")
                        {
                            info.Bright = true;
                        }
                        else if (t == "light")
                        {
                            if (!parser.NextTokenIs("(")) return;

                            if (!parser.SkipWhitespace(true))
                            {
                                parser.ReportError("Unexpected end of the structure");
                                return;
                            }

                            info.LightName = parser.StripTokenQuotes(parser.ReadToken());
                            if (string.IsNullOrEmpty(info.LightName))
                            {
                                parser.ReportError("Expected dynamic light name");
                                return;
                            }

                            if (!parser.SkipWhitespace(true))
                            {
                                parser.ReportError("Unexpected end of the structure");
                                return;
                            }

                            if (!parser.NextTokenIs(")"))
                            {
                                parser.ReportError("Expected closing parenthesis in Light()");
                                return;
                            }
                        }
                        else if (t == "{")
                        {
                            parser.DataStream.Seek(-1, SeekOrigin.Current);

                            break;
                        }
                        else if (t == "(")
                        {
                            int bracelevel = 1;
                            while (!string.IsNullOrEmpty(token) && bracelevel > 0)
                            {
                                parser.SkipWhitespace(true);
                                token = parser.ReadToken();
                                switch (token)
                                {
                                    case "(": bracelevel++; break;
                                    case ")": bracelevel--; break;
                                }
                            }
                        }
                        else if (t == "}")
                        {
                            parser.DataStream.Seek(-1, SeekOrigin.Current);

                            goto endofallthings;
                        }

                        parser.SkipWhitespace(false);
                        t = parser.ReadToken().ToLowerInvariant();
                    }
                }

                lasttoken = token;
            }

        endofallthings:

            TrimLeft();
        }

        #endregion
    }
}
