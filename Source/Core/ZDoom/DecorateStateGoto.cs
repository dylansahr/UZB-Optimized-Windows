namespace CodeImp.DoomBuilder.ZDoom
{
    internal sealed class DecorateStateGoto : StateGoto
    {
        #region ================== DECORATE State Goto parsing

        internal DecorateStateGoto(ActorStructure actor, ZDTextParser parser)
        {
            string firsttarget = "";
            string secondtarget = "";
            bool commentreached = false;
            bool offsetreached = false;
            string offsetstr = "";
            int cindex = 0;

            string line = parser.ReadLine();

            while ((cindex < line.Length) && ((line[cindex] == ' ') || (line[cindex] == '\t')))
                cindex++;

            while ((cindex < line.Length) && (line[cindex] != ':'))
            {
                if (line[cindex] == '/')
                {
                    if ((cindex + 1 < line.Length) && ((line[cindex + 1] == '/') || (line[cindex + 1] == '*')))
                    {
                        commentreached = true;
                        break;
                    }
                }

                if ((line[cindex] == ' ') || (line[cindex] == '\t'))
                    break;

                if (line[cindex] == '+')
                {
                    cindex++;
                    offsetreached = true;
                    break;
                }

                if (line[cindex] != '"')
                    firsttarget += line[cindex];

                cindex++;
            }

            if (!commentreached && !offsetreached)
            {
                while ((cindex < line.Length) && ((line[cindex] == ' ') || (line[cindex] == '\t')))
                    cindex++;

                while (cindex < line.Length)
                {
                    if (line[cindex] == '/')
                    {
                        if ((cindex + 1 < line.Length) && ((line[cindex + 1] == '/') || (line[cindex + 1] == '*')))
                        {
                            commentreached = true;
                            break;
                        }
                    }

                    if ((line[cindex] == ' ') || (line[cindex] == '\t'))
                        break;

                    if (line[cindex] == '+')
                    {
                        cindex++;
                        offsetreached = true;
                        break;
                    }

                    if ((line[cindex] != '"') && (line[cindex] != ':'))
                        secondtarget += line[cindex];

                    cindex++;
                }
            }

            if (!offsetreached)
            {
                while ((cindex < line.Length) && ((line[cindex] == ' ') || (line[cindex] == '\t')))
                    cindex++;

                if ((cindex < line.Length) && (line[cindex] == '+'))
                {
                    cindex++;
                    offsetreached = true;
                }
            }

            if (offsetreached)
            {
                while (cindex < line.Length)
                {
                    if (line[cindex] == '/')
                    {
                        if ((cindex + 1 < line.Length) && ((line[cindex + 1] == '/') || (line[cindex + 1] == '*')))
                        {
                            commentreached = true;
                            break;
                        }
                    }

                    if ((line[cindex] == ' ') || (line[cindex] == '\t'))
                        break;

                    if ((line[cindex] != '"') && (line[cindex] != ':'))
                        offsetstr += line[cindex];

                    cindex++;
                }
            }


            if (string.IsNullOrEmpty(secondtarget))
            {
                classname = actor.ClassName;
                statename = firsttarget.ToLowerInvariant().Trim();
            }
            else
            {
                classname = firsttarget.ToLowerInvariant().Trim();
                statename = secondtarget.ToLowerInvariant().Trim();
            }

            if (offsetstr.Length > 0)
                int.TryParse(offsetstr, out spriteoffset);

            if ((classname == "super") && (actor.BaseClass != null))
                classname = actor.BaseClass.ClassName;
        }

        #endregion
    }
}
