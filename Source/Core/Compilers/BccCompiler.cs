using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace CodeImp.DoomBuilder.Compilers
{
	internal class BccCompiler : AccCompiler
	{
		public BccCompiler(CompilerInfo info) : base(info) { }

		protected override CompileContext OnBeforeProcessStart(ProcessStartInfo info)
		{
			info.UseShellExecute = false;
			info.CreateNoWindow = true;
			info.RedirectStandardError = true;
			info.RedirectStandardOutput = true;
			return new CompileContext();
		}

		protected override void OnCheckError(HashSet<string> includes, ProcessStartInfo processinfo, Process process, CompileContext context)
		{
			if (process.ExitCode != 0)
			{
				bool foundAnyErrors = false;
				string[] errorLines = process.StandardOutput.ReadToEnd().Split('\n');

				foreach (string rawErrorLine in errorLines)
				{
					string[] rawError = rawErrorLine.Split(new char[] { ':' }, 4);
					if (rawError.Length != 4)
						continue;
					string errorFile = rawError[0];
					int errorLine;
					if (!int.TryParse(rawError[1], out errorLine))
						continue;
					errorLine--;
					string errorContent = rawError[3].Trim();

					string temppath = this.tempdir.FullName + Path.DirectorySeparatorChar.ToString();
					if (errorFile.StartsWith(temppath)) errorFile = errorFile.Replace(temppath, string.Empty);

					if (!Path.IsPathRooted(errorFile))
					{
						if (includes.Contains(errorFile))
						{
							foreach (DataReader dr in General.Map.Data.Containers)
							{
								if (dr is DirectoryReader && dr.FileExists(errorFile))
								{
									errorFile = Path.Combine(dr.Location.location, errorFile);
									break;
								}
							}
						}
						else
						{
							errorFile = Path.Combine(processinfo.WorkingDirectory, errorFile);
						}
					}

					CompilerError err = new CompilerError();
					err.linenumber = errorLine;
					err.filename = errorFile;
					err.description = errorContent;

					ReportError(err);
					foundAnyErrors = true;
				}

				if (!foundAnyErrors)
					ReportError(new CompilerError(string.Join(Environment.NewLine, errorLines)));
			}
		}
	}
}
