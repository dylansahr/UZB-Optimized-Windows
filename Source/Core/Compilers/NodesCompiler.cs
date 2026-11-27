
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
using System.Diagnostics;
using System.IO;
using CodeImp.DoomBuilder.Config;
using System.Windows.Forms;

#endregion

namespace CodeImp.DoomBuilder.Compilers
{
	internal sealed class NodesCompiler : Compiler
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		#endregion

		#region ================== Properties

		#endregion

		#region ================== Constructor / Disposer

		public NodesCompiler(CompilerInfo info) : base(info, true)
		{

			GC.SuppressFinalize(this);
		}

		public override void Dispose()
		{
			if(!isdisposed)
			{

				base.Dispose();
			}
		}

		#endregion

		#region ================== Methods

		public override bool Run()
		{
			string args = this.parameters;
			args = args.Replace("%FI", inputfile);
			args = args.Replace("%FO", outputfile);
			
			ProcessStartInfo processinfo = new ProcessStartInfo();
			processinfo.Arguments = args;
			processinfo.FileName = Path.Combine(info.Path, info.ProgramFile);
			processinfo.CreateNoWindow = true;
			processinfo.ErrorDialog = false;
			processinfo.UseShellExecute = false;
			processinfo.WindowStyle = ProcessWindowStyle.Hidden;
			processinfo.WorkingDirectory = this.workingdir;

			processinfo.RedirectStandardError = true;
			processinfo.RedirectStandardOutput = true;
			
			General.WriteLogLine("Running compiler...");
			General.WriteLogLine("Program:    " + processinfo.FileName);
			General.WriteLogLine("Arguments:  " + processinfo.Arguments);

			string outErr = "";
			string outMsg = "";

			Process process = new Process();
			process.StartInfo = processinfo;

			process.OutputDataReceived += (object sender, DataReceivedEventArgs e) => outMsg += e.Data;
			process.ErrorDataReceived += (object sender, DataReceivedEventArgs e) => outErr += e.Data;

			try
			{
				process.Start();
				process.BeginOutputReadLine();
				process.BeginErrorReadLine();
			}
			catch(Exception e)
			{
				General.ShowErrorMessage("Unable to start the compiler (" + info.Name + "). " + e.GetType().Name + ": " + e.Message, MessageBoxButtons.OK);
				return false;
			}

			process.WaitForExit();

			outErr = outErr.Trim().Replace("\b", "");
			outMsg = outMsg.Trim().Replace("\b", "");


			bool errorsInNormalOurput = (outMsg.Length > 0 && outMsg.ToLowerInvariant().IndexOf("error") != -1);
			bool errorsInErrorOutput = (outErr.Length > 0 && outErr.ToLowerInvariant().IndexOf("error") != -1);

			TimeSpan deltatime = TimeSpan.FromTicks(process.ExitTime.Ticks - process.StartTime.Ticks);
			General.WriteLogLine("Compiler process has finished" + (errorsInNormalOurput || errorsInErrorOutput ? " with errors." : "."));
			General.WriteLogLine("Compile time: " + deltatime.TotalSeconds.ToString("########0.00") + " seconds");

			if(process.ExitCode > 0 || errorsInNormalOurput || errorsInErrorOutput) 
			{
				if(errorsInNormalOurput) 
				{
					ReportError(new CompilerError(outMsg));
					General.WriteLogLine("Normal output: " + outMsg);
				}
				if(errorsInErrorOutput) 
				{
					ReportError(new CompilerError(outErr));
					General.WriteLogLine("Error output: " + outErr);
				}
				return false;
			}

			return true;
		}
		
		#endregion
	}
}
