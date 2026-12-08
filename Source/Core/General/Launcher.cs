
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
using System.Windows.Forms;
using CodeImp.DoomBuilder.Actions;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Editing;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Windows;

#endregion

namespace CodeImp.DoomBuilder
{
	internal class Launcher : IDisposable
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		private string tempwad;
		private Dictionary<Process, string> processes;
		private bool isdisposed;

		private static Dictionary<int, string> additionalexceptiontext = new Dictionary<int, string>() {
			{ 216,
				"It looks like your test program ({0}) is a DOS executable, which is not compatible with your operating system. Please use an engine that is compatible with your operating system instead."
			},
			{ 1223,
				"It looks like your test program ({0}) was blocked by Microsoft Defender SmartScreen. To unblock the test program you have two options.\n" +
				"\n" +
				"Option 1:\n" +
				"- Run the program manually\n" +
				"- Click on \"More info\"\n" +
				"- Click on \"Run anyway\"\n" +
				"\n" +
				"Option 2:\n" +
				"- Right-click on the program and select \"Properties\"\n" +
				"- In the \"General\" tab check the \"Unblock\" checkbox\n" +
				"- Click OK\n" +
				"\n" +
				"After performing one of these options, please try launching the test again."
			}
		};

		delegate void EngineExitedCallback(Process p);
		
		#endregion

		#region ================== Properties

		public string TempWAD { get { return tempwad; } }

		#endregion

		#region ================== Constructor / Destructor

		public Launcher(MapManager manager)
		{
			CleanTempFile(manager);
			processes = new Dictionary<Process, string>();

			General.Actions.BindMethods(this);
		}

		public void Dispose()
		{
			if(!isdisposed)
			{
				General.Actions.UnbindMethods(this);

				if(processes != null) 
				{
					foreach(KeyValuePair<Process, string> group in processes)
					{
						group.Key.CloseMainWindow();
						group.Key.Close();

						if(File.Exists(group.Value))
						{
							try { File.Delete(group.Value); }
							catch { }
						}
					}
				}
				
				if(File.Exists(tempwad))
				{
					try { File.Delete(tempwad); }
					catch { }
				}
				
				isdisposed = true;
			}
		}

		#endregion

		#region ================== Parameters

		public string ConvertParameters(string parameters, int skill, bool shortpaths, bool linuxpaths)
		{
			return ConvertParameters(parameters, skill, shortpaths, linuxpaths, General.Map.ConfigSettings);
		}

		internal string ConvertParameters(string parameters, int skill, bool shortpaths, bool linuxpaths, ConfigurationInfo settings)
		{
			string outp = parameters;
			DataLocation iwadloc;
			string p_wp = "", p_wf = "";
			string p_ap = "", p_apq = "";
			string p_aa = "", p_aaq = "";
			string p_af = "", p_afq = "";
			string p_l1 = "", p_l2 = "";
			string p_nm = "";
			string f = tempwad;
			
			if(shortpaths) f = General.GetShortFilePath(f);
			else if (linuxpaths) f = General.GetLinuxFilePath(f);
			if(General.Map.Data.FindFirstIWAD(out iwadloc))
			{
				p_wp = iwadloc.location;
				p_wf = Path.GetFileName(p_wp);
				if(shortpaths)
				{
					p_wp = General.GetShortFilePath(p_wp);
					p_wf = General.GetShortFilePath(p_wf);
				}
				else if (linuxpaths)
				{
					p_wp = General.GetLinuxFilePath(p_wp);
					p_wf = General.GetLinuxFilePath(p_wf);
				}
			}
			
			DataLocationList locations = settings.GetMapResources(General.Map.Options.Resources, includeDetected: false);

			if(!string.IsNullOrEmpty(General.Map.FilePathName))
			{
				DataLocation maplocation = new DataLocation(General.Map.IsPackageMap ? DataLocation.RESOURCE_PK3 : DataLocation.RESOURCE_WAD, General.Map.FilePathName, false, false, false, null);
				locations.Remove(maplocation);
				locations.Add(maplocation); 
			}

			foreach(DataLocation dl in locations)
			{
				if((dl.location != iwadloc.location))
				{
					if(!dl.notfortesting)
					{
						if(shortpaths)
						{
							p_ap += General.GetShortFilePath(dl.location) + " ";
							p_apq += "\"" + General.GetShortFilePath(dl.location) + "\" ";
							if (dl.type == DataLocation.RESOURCE_WAD || dl.type == DataLocation.RESOURCE_PK3)
							{
								p_aa += General.GetShortFilePath(dl.location) + " ";
								p_aaq += "\"" + General.GetShortFilePath(dl.location) + "\" ";
							}
							else
							{
								p_af += General.GetShortFilePath(dl.location) + " ";
								p_afq += "\"" + General.GetShortFilePath(dl.location) + "\" ";
							}
						}
						else if (linuxpaths)
						{
							p_ap += General.GetLinuxFilePath(dl.location) + " ";
							p_apq += "\"" + General.GetLinuxFilePath(dl.location) + "\" ";
							if (dl.type == DataLocation.RESOURCE_WAD || dl.type == DataLocation.RESOURCE_PK3)
							{
								p_aa += General.GetLinuxFilePath(dl.location) + " ";
								p_aaq += "\"" + General.GetLinuxFilePath(dl.location) + "\" ";
							}
							else
							{
								p_af += General.GetLinuxFilePath(dl.location) + " ";
								p_afq += "\"" + General.GetLinuxFilePath(dl.location) + "\" ";
							}
						}
						else
						{
							p_ap += dl.location + " ";
							p_apq += "\"" + dl.location + "\" ";
							if (dl.type == DataLocation.RESOURCE_WAD || dl.type == DataLocation.RESOURCE_PK3)
							{
								p_aa += dl.location + " ";
								p_aaq += "\"" + dl.location + "\" ";
							}
							else
							{
								p_af += dl.location + " ";
								p_afq += "\"" + dl.location + "\" ";
							}
						}
					}
				}
			}

			p_ap = p_ap.TrimEnd(' ');
			p_apq = p_apq.TrimEnd(' ');
			p_aa = p_aa.TrimEnd(' ');
			p_aaq = p_aaq.TrimEnd(' ');
			p_af = p_af.TrimEnd(' ');
			p_afq = p_afq.TrimEnd(' ');

			string numstr = "";
			bool first = true;
			foreach(char c in General.Map.Options.CurrentName)
			{
				if(Configuration.NUMBERS.IndexOf(c) > -1)
				{
					numstr += c;
				}
				else
				{
					if(numstr.Length > 0)
					{
						int num;
						int.TryParse(numstr, out num);
						if(first) p_l1 = num.ToString(); else p_l2 = num.ToString();
						numstr = "";
						first = false;
					}
				}
			}
			
			if(numstr.Length > 0)
			{
				int num;
				int.TryParse(numstr, out num);
				if(first) p_l1 = num.ToString(); else p_l2 = num.ToString();
			}

			if(!General.Settings.TestMonsters) p_nm = "-nomonsters";
			
			outp = outp.Replace("%f", "%F");
			outp = outp.Replace("%wp", "%WP");
			outp = outp.Replace("%wf", "%WF");
			outp = outp.Replace("%wP", "%WP");
			outp = outp.Replace("%wF", "%WF");
			outp = outp.Replace("%Wp", "%WP");
			outp = outp.Replace("%Wf", "%WF");
			outp = outp.Replace("%m", "%M");
			outp = outp.Replace("%l1", "%L1");
			outp = outp.Replace("%l2", "%L2");
			outp = outp.Replace("%l", "%L");
			outp = outp.Replace("%ap", "%AP");
			outp = outp.Replace("%aP", "%AP");
			outp = outp.Replace("%Ap", "%AP");
			outp = outp.Replace("%s", "%S");
			outp = outp.Replace("%nM", "%NM");
			outp = outp.Replace("%Nm", "%NM");
			outp = outp.Replace("%nm", "%NM");
			
			outp = outp.Replace("%F", f);
			outp = outp.Replace("%WP", p_wp);
			outp = outp.Replace("%WF", p_wf);
			outp = outp.Replace("%M", General.Map.Options.FullCurrentName);
			outp = outp.Replace("%L1", p_l1);
			outp = outp.Replace("%L2", p_l2);
			outp = outp.Replace("%L", General.Map.Options.CurrentName);
			outp = outp.Replace("\"%AP\"", p_apq);
			outp = outp.Replace("\"%AA\"", p_aaq);
			outp = outp.Replace("\"%AF\"", p_afq);
			outp = outp.Replace("%AP", p_ap);
			outp = outp.Replace("%AA", p_aa);
			outp = outp.Replace("%AF", p_af);
			outp = outp.Replace("%S", skill.ToString());
			outp = outp.Replace("%NM", p_nm);
			
			return outp;
		}

		#endregion

		#region ================== Test

		[BeginAction("testmap")]
		public void Test()
		{
			TestAtSkill(General.Map.ConfigSettings.TestSkill, false);
		}

		[BeginAction("testmapfromview")]
		public void TestFromView() 
		{
			TestAtSkill(General.Map.ConfigSettings.TestSkill, true);
		}
		
		public void TestAtSkill(int skill) { TestAtSkill(skill, false); }
		public void TestAtSkill(int skill, bool testfromcurrentposition)
		{
			if(!ValidateSRB2VertexSlopesBeforeTest()) return;

			string testprogram = General.Map.ConfigSettings.TestProgram;
			string gamefolder = General.Map.Config.SupportsSeparateTestGameFolder
				? General.Map.ConfigSettings.TestGameFolder.Trim()
				: string.Empty;
			string launcherror = GetTestLaunchError(testprogram, gamefolder);
			if(launcherror != null)
			{
				Cursor.Current = Cursors.Default;
				DialogResult result = General.ShowWarningMessage(launcherror + "\n\nWould you like to open the Testing settings now?", MessageBoxButtons.YesNo);
				if(result == DialogResult.Yes)
				{
					General.MainWindow.ShowConfigurationPage(2);
				}
				return;
			}

			if(!General.Editing.Mode.OnMapTestBegin(testfromcurrentposition)) return;

			Cursor oldcursor = Cursor.Current;

			if(!General.Map.ConfigSettings.CustomParameters)
			{
				General.Map.ConfigSettings.TestParameters = General.Map.Config.TestParameters;
				General.Map.ConfigSettings.TestShortPaths = General.Map.Config.TestShortPaths;
				General.Map.ConfigSettings.TestLinuxPaths = General.Map.Config.TestLinuxPaths;
			}
			
			if(File.Exists(tempwad) && !processes.ContainsValue(tempwad))
			{
				try { File.Delete(tempwad); }
				catch { }
			}
			
			Cursor.Current = Cursors.WaitCursor;
			tempwad = General.MakeTempFilename(General.Map.TempPath, "wad");
			General.Plugins.OnMapSaveBegin(SavePurpose.Testing);
			if(General.Map.SaveMap(tempwad, SavePurpose.Testing))
			{
				bool canceled = false;

				if (General.Map.Errors.Count == 0)
				{
					if (!string.IsNullOrWhiteSpace(General.Map.Options.TestPreCommand.Commands))
					{
						if (!General.Map.ExecuteExternalCommand(General.Map.Options.TestPreCommand, tempwad))
						{
							General.WriteLogLine("Testing was canceled when executing the testing pre command.");

							General.MainWindow.DisplayStatus(StatusType.Warning, "Testing was canceled.");
							canceled = true;
						}
					}

					if (!canceled)
					{
						string args = ConvertParameters(General.Map.ConfigSettings.TestParameters, skill, General.Map.ConfigSettings.TestShortPaths, General.Map.ConfigSettings.TestLinuxPaths);

						if (!string.IsNullOrWhiteSpace(General.Map.ConfigSettings.TestAdditionalParameters))
							args += " " + General.Map.ConfigSettings.TestAdditionalParameters;

						ProcessStartInfo processinfo = CreateTestProcessStartInfo(testprogram, args, gamefolder);
						General.WriteLogLine("Running test program: " + processinfo.FileName);
						General.WriteLogLine("Working directory: " + processinfo.WorkingDirectory);
						General.WriteLogLine("Program parameters:  " + processinfo.Arguments);
						General.MainWindow.DisplayStatus(StatusType.Info, "Launching " + processinfo.FileName + "...");

						try
						{
							Process process = Process.Start(processinfo);
							processes.Add(process, tempwad);
							process.Exited += ProcessOnExited;
							process.EnableRaisingEvents = true;
							Cursor.Current = oldcursor;
						}
						catch (Exception e)
						{
							string additionaltext = string.Empty;

							if (e is System.ComponentModel.Win32Exception w32e)
							{
								additionaltext = string.Format(additionalexceptiontext.TryGetValue(w32e.NativeErrorCode, out var tmp) ? ("\n\n" + tmp) : string.Empty, testprogram);
							}

							General.ShowErrorMessage("Unable to start the test program, " + e.GetType().Name + ": " + e.Message + additionaltext, MessageBoxButtons.OK);
						}

					}
				}
				else
				{
					General.MainWindow.DisplayStatus(StatusType.Warning, "Unable to test the map due to script errors.");
				}
			}
			General.Plugins.OnMapSaveEnd(SavePurpose.Testing);
			General.Editing.Mode.OnMapTestEnd(testfromcurrentposition);
		}

		private static string GetTestLaunchError(string testprogram, string gamefolder)
		{
			if(string.IsNullOrEmpty(testprogram)) return "Choose a test program for the current game configuration.";
			if(!File.Exists(testprogram)) return "The test program could not be found.";
			if(string.IsNullOrEmpty(gamefolder)) return null;
			if(!string.Equals(Path.GetExtension(testprogram), ".exe", StringComparison.OrdinalIgnoreCase))
				return "Choose an SRB2 executable (.exe) to use with a separate game folder.";
			if(!Directory.Exists(gamefolder)) return "The selected SRB2 game folder could not be found.";

			foreach(string filename in new[] { "srb2.pk3", "zones.pk3", "characters.pk3", "config.cfg" })
			{
				if(!File.Exists(Path.Combine(gamefolder, filename)))
					return "The selected SRB2 game folder is missing " + filename + ". Choose the folder you normally play from.";
			}

			return null;
		}

		private static ProcessStartInfo CreateTestProcessStartInfo(string testprogram, string arguments, string gamefolder)
		{
			var processinfo = new ProcessStartInfo(testprogram, arguments)
			{
				WorkingDirectory = Path.GetDirectoryName(testprogram),
				UseShellExecute = true
			};

			if(gamefolder.Length > 0)
			{
				processinfo.FileName = Path.GetFullPath(testprogram);
				processinfo.WorkingDirectory = Path.GetFullPath(gamefolder);
				processinfo.UseShellExecute = false;
				processinfo.EnvironmentVariables["SRB2WADDIR"] = processinfo.WorkingDirectory;
			}

			return processinfo;
		}

		private static bool ValidateSRB2VertexSlopesBeforeTest()
		{
			foreach(CodeImp.DoomBuilder.Map.Linedef line in General.Map.Map.Linedefs)
			{
				List<int> missing = SRB2MapValidation.GetMissingSlopeVertexSlots(line);
				if(missing.Count == 0) continue;

				List<string> details = new List<string>();
				foreach(int slot in missing)
					details.Add("vertex " + (slot + 1) + " (tag " + line.Args[slot + 1] + ")");

				General.ShowWarningMessage(
					"The map cannot be tested because SRB2 vertex-slope linedef " + line.Index
					+ " is missing " + string.Join(", ", details.ToArray()) + ".\n\n"
					+ "Add the referenced type 750 Slope Vertex thing(s), or edit/remove that slope linedef. "
					+ "The Issue Checker can locate every broken vertex-slope reference.",
					MessageBoxButtons.OK);
				return false;
			}

			return true;
		}

		private void TestingFinished(Process process) 
		{
			TimeSpan deltatime = TimeSpan.FromTicks(process.ExitTime.Ticks - process.StartTime.Ticks);
			General.WriteLogLine("Testing with \"" + process.StartInfo.FileName + "\" has finished.");
			General.WriteLogLine("Run time: " + deltatime.TotalSeconds.ToString("###########0.00") + " seconds");

			string closedtempfile = processes[process];
			processes.Remove(process);

			if(processes.Count > 0)
			{
				if(File.Exists(closedtempfile))
				{
					try { File.Delete(closedtempfile); }
					catch { }
				}
				return; 
			}
			
			General.MainWindow.DisplayReady();

			CleanTempFile(General.Map);

			if(General.Map != null)
			{
				if(General.Editing.Mode is ClassicMode)
				{
					General.MainWindow.RedrawDisplay();
				}
			}

			General.MainWindow.FocusDisplay();
		}

		private void ProcessOnExited(object sender, EventArgs e)
		{
			General.MainWindow.Invoke(new EngineExitedCallback(TestingFinished), new[] { sender });
		}

		private void CleanTempFile(MapManager manager)
		{
			try { File.Delete(tempwad); }
			catch { }
			
			tempwad = General.MakeTempFilename(manager.TempPath, "wad");
			File.WriteAllText(tempwad, "");
		}

		#endregion
	}
}
