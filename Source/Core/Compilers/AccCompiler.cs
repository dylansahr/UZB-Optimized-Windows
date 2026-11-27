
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
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using CodeImp.DoomBuilder.Config;
using System.Windows.Forms;
using System.Text.RegularExpressions;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.ZDoom.Scripting;

#endregion

namespace CodeImp.DoomBuilder.Compilers
{
	internal class AccCompiler : Compiler
	{
		#region ================== Internal classes

		protected class CompileContext { }

		#endregion

		#region ================== Constants

		private const string ACS_ERROR_FILE = "acs.err";

		#endregion

		#region ================== Variables

		private AcsParserSE parser;

		#endregion

		#region ================== Properties

		public bool SourceIsMapScriptsLump;
		internal AcsParserSE Parser { get { return parser; } }

		#endregion

		#region ================== Constructor

		public AccCompiler(CompilerInfo info) : base(info, false)
		{
		}

		public override void Dispose()
		{
			if (!isdisposed)
			{

				base.Dispose();
			}
		}

		#endregion

		#region ================== Methods

		protected virtual CompileContext OnBeforeProcessStart(ProcessStartInfo info)
		{
			return new CompileContext();
		}

		protected virtual void OnCheckError(HashSet<string> includes, ProcessStartInfo processinfo, Process process, CompileContext context)
		{
			int line = 0;

			string errfile = Path.Combine(this.workingdir, ACS_ERROR_FILE);
			if (File.Exists(errfile))
			{
				try
				{
					Regex errlinematcher = new Regex(":[0-9]+: ", RegexOptions.Compiled | RegexOptions.CultureInvariant);

					bool erroradded = false;
					string[] errlines = File.ReadAllLines(errfile);
					string temppath = this.tempdir.FullName + Path.DirectorySeparatorChar.ToString();
					while (line < errlines.Length)
					{
						string linestr = errlines[line];
						Match match = errlinematcher.Match(linestr);
						if (match.Success && (match.Index > 0))
						{
							CompilerError err = new CompilerError();

							string linenr = match.Value.Replace(":", "").Trim();
							if (!int.TryParse(linenr, out err.linenumber))
								err.linenumber = CompilerError.NO_LINE_NUMBER;
							else
								err.linenumber--;

							err.filename = linestr.Substring(0, match.Index).Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);

							if (err.filename.StartsWith(temppath)) err.filename = err.filename.Replace(temppath, string.Empty);

							if (!Path.IsPathRooted(err.filename))
							{
								if (includes.Contains(err.filename))
								{
									foreach (DataReader dr in General.Map.Data.Containers)
									{
										if (dr is DirectoryReader && dr.FileExists(err.filename))
										{
											err.filename = Path.Combine(dr.Location.location, err.filename);
											break;
										}
									}
								}
								else
								{
									err.filename = Path.Combine(processinfo.WorkingDirectory, err.filename);
								}
							}

							err.description = linestr.Substring(match.Index + match.Length).Trim();

							ReportError(err);
							erroradded = true;
						}

						line++;
					}

					if (!erroradded && errlines.Length > 0)
					{
						ReportError(new CompilerError(string.Join(Environment.NewLine, errlines)));
					}
				}
				catch (Exception e)
				{
					ReportError(new CompilerError("Failed to retrieve compiler error report. " + e.GetType().Name + ": " + e.Message));
				}
			}
		}

		public override bool Run()
		{
			Process process;
			string sourcedir = Path.GetDirectoryName(sourcefile);

			parser = new AcsParserSE
			{
				IsMapScriptsLump = SourceIsMapScriptsLump,
				OnInclude = delegate (AcsParserSE se, string includefile, AcsParserSE.IncludeType includetype)
				{
					TextResourceData data = General.Map.Data.GetTextResourceData(includefile);
					if (data == null)
					{
						se.ReportError("Unable to find include file \"" + includefile + "\".");
						return false;
					}

					return se.Parse(data, true, includetype, false);
				}
			};

			string inputfilepath = Path.Combine(this.tempdir.FullName, inputfile);
			using (FileStream stream = File.OpenRead(inputfilepath))
			{
				if (SourceIsMapScriptsLump && stream.Length == 0) return false;

				DataLocation dl = new DataLocation(DataLocation.RESOURCE_DIRECTORY, Path.GetDirectoryName(inputfilepath), false, false, false, null);
				TextResourceData data = new TextResourceData(stream, dl, (SourceIsMapScriptsLump ? inputfile : sourcefile));
				if (!parser.Parse(data, info.Files, true, AcsParserSE.IncludeType.NONE, false))
				{
					if (parser.HasError) ReportError(new CompilerError(parser.ErrorDescription, parser.ErrorSource, parser.ErrorLine));
					return true;
				}
			}

			if (!SourceIsMapScriptsLump && !parser.IsLibrary)
			{
				ReportError(new CompilerError("External ACS files can only be compiled as libraries.", sourcefile));
				return true;
			}

			if (SourceIsMapScriptsLump)
			{
				General.Map.UpdateScriptNames(parser);
			}

			HashSet<string> includes = parser.GetIncludes();
			foreach (string include in includes)
			{
				TextResourceData data = General.Map.Data.GetTextResourceData(include);
				if (data != null && data.Stream != null)
				{
					FileInfo fi = new FileInfo(Path.Combine(this.tempdir.FullName, include));

					if (!fi.Exists)
					{
						General.WriteLogLine("Copying script include: " + include);

						if (!string.IsNullOrEmpty(fi.DirectoryName)) Directory.CreateDirectory(fi.DirectoryName);

						BinaryReader reader = new BinaryReader(data.Stream);
						File.WriteAllBytes(fi.FullName, reader.ReadBytes((int)data.Stream.Length));
					}
				}
			}

			string args = this.parameters;
			args = args.Replace("%FI", inputfile);
			args = args.Replace("%FO", outputfile);
			args = args.Replace("%FS", sourcefile);
			args = args.Replace("%PT", this.tempdir.FullName);
			args = args.Replace("%PS", sourcedir);
			args = args.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

			ProcessStartInfo processinfo = new ProcessStartInfo();
			processinfo.Arguments = args;
			processinfo.FileName = Path.Combine(info.Path, info.ProgramFile);
			processinfo.CreateNoWindow = false;
			processinfo.ErrorDialog = false;
			processinfo.UseShellExecute = true;
			processinfo.WindowStyle = ProcessWindowStyle.Hidden;
			processinfo.WorkingDirectory = this.workingdir;

			CompileContext context = OnBeforeProcessStart(processinfo);

			General.WriteLogLine("Running compiler...");
			General.WriteLogLine("Program:    " + processinfo.FileName);
			General.WriteLogLine("Arguments:  " + processinfo.Arguments);

			try
			{
				process = Process.Start(processinfo);
			}
			catch (Exception e)
			{
				General.ShowErrorMessage("Unable to start the compiler (" + info.Name + "). " + e.GetType().Name + ": " + e.Message, MessageBoxButtons.OK);
				return false;
			}

			process.WaitForExit();
			TimeSpan deltatime = TimeSpan.FromTicks(process.ExitTime.Ticks - process.StartTime.Ticks);
			General.WriteLogLine("Compiler process has finished.");
			General.WriteLogLine("Compile time: " + deltatime.TotalSeconds.ToString("########0.00") + " seconds");

			OnCheckError(includes, processinfo, process, context);

			return true;
		}

		#endregion
	}
}