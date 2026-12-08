using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading.Tasks;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.IO;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Plugins;

namespace CodeImp.DoomBuilder.Windows
{
	internal static class BatchMapCheckWorker
	{
		internal const string Argument = "-batchcheck";
		private const string RequestFile = "request.json";
		private const string ResourcesFile = "resources.cfg";
		private const string FailureFile = "failure.txt";

		internal static string SourceLabel(BatchNodebuildMap map)
		{
			string source = Path.GetFileName(map.FilePath);
			return map.ArchiveEntry == null ? source : source + " / " + map.ArchiveEntry;
		}

		internal static bool HasRequest(string directory)
		{
			return File.Exists(Path.Combine(directory, RequestFile));
		}

		internal static BatchMapCheckRequest Prepare(List<BatchNodebuildMap> maps)
		{
			var request = new BatchMapCheckRequest
			{
				DirectoryPath = Path.Combine(Path.GetTempPath(), "uzb-map-check-" + Guid.NewGuid().ToString("N")),
				Maps = maps.Select(map => new BatchMapCheckInput
				{
					Path = map.FilePath,
					Name = map.MapName,
					Entry = map.ArchiveEntry,
					IsUdmf = map.IsUdmf
				}).ToList()
			};

			Directory.CreateDirectory(request.DirectoryPath);
			try
			{
				General.SaveBatchCheckSettings(request.DirectoryPath);

				if(General.Map != null)
				{
					var cfg = new Configuration(true);
					var resources = new DataLocationList(General.Map.Options.Resources.Where(location =>
						!string.Equals(location.location, General.Map.FilePathName, StringComparison.OrdinalIgnoreCase)
						&& !string.Equals(location.location, General.Map.WorkingFilePathName, StringComparison.OrdinalIgnoreCase)));
					resources.WriteToConfig(cfg, "resources");
					if(!cfg.SaveConfiguration(Path.Combine(request.DirectoryPath, ResourcesFile)))
						throw new IOException("Could not copy the active map's resource settings.");
				}

				WriteJson(Path.Combine(request.DirectoryPath, RequestFile), request);
				return request;
			}
			catch
			{
				DeleteWorkspace(request.DirectoryPath);
				throw;
			}
		}

		internal static BatchMapCheckOutcome Start(BatchMapCheckRequest request, BackgroundWorker worker)
		{
			try
			{
				// Keep each map and its checks in a separate process and leave capacity for the editor.
				int workerCount = Math.Max(1, Math.Min(3, Math.Min(request.Maps.Count / 3, (Environment.ProcessorCount - 1) / 4)));
				if(workerCount == 1) return CheckPartition(request, worker, 0, 1);

				var outcomes = new BatchMapCheckOutcome[workerCount];
				Parallel.For(0, workerCount, index =>
				{
					try
					{
						var partition = PreparePartition(request, index, workerCount);
						outcomes[index] = CheckPartition(partition, worker, index, workerCount);
					}
					catch(Exception ex)
					{
						outcomes[index] = new BatchMapCheckOutcome { Error = ex.Message };
					}
				});
				return new BatchMapCheckOutcome
				{
					Canceled = outcomes.Any(outcome => outcome.Canceled),
					Error = outcomes.Select(outcome => outcome.Error).FirstOrDefault(error => error != null)
				};
			}
			finally { DeleteWorkspace(request.DirectoryPath); }
		}

		private static BatchMapCheckRequest PreparePartition(BatchMapCheckRequest request, int firstMapIndex, int workerCount)
		{
			var partition = new BatchMapCheckRequest
			{
				DirectoryPath = Path.Combine(request.DirectoryPath, "worker-" + firstMapIndex),
				Maps = new List<BatchMapCheckInput>()
			};
			for(int i = firstMapIndex; i < request.Maps.Count; i += workerCount) partition.Maps.Add(request.Maps[i]);
			Directory.CreateDirectory(partition.DirectoryPath);
			File.Copy(Path.Combine(request.DirectoryPath, General.SETTINGS_FILE),
				Path.Combine(partition.DirectoryPath, General.SETTINGS_FILE));
			string resources = Path.Combine(request.DirectoryPath, ResourcesFile);
			if(File.Exists(resources)) File.Copy(resources, Path.Combine(partition.DirectoryPath, ResourcesFile));
			WriteJson(Path.Combine(partition.DirectoryPath, RequestFile), partition);
			return partition;
		}

		private static BatchMapCheckOutcome CheckPartition(BatchMapCheckRequest request, BackgroundWorker worker,
			int firstMapIndex, int workerCount)
		{
			if(worker.CancellationPending) return new BatchMapCheckOutcome { Canceled = true };
			using(Process process = Process.Start(new ProcessStartInfo
			{
				FileName = System.Windows.Forms.Application.ExecutablePath,
				Arguments = Argument + " \"" + request.DirectoryPath + "\"",
				UseShellExecute = false,
				CreateNoWindow = true
			}))
			{
				if(process == null) throw new IOException("Could not start the analysis process.");
				try
				{
					int next = 0;
					while(!process.WaitForExit(100) && !worker.CancellationPending)
						next = ReadCompletedReports(request, worker, next, firstMapIndex, workerCount);

					bool canceled = worker.CancellationPending && !process.HasExited;
					if(canceled) StopProcess(process);
					next = ReadCompletedReports(request, worker, next, firstMapIndex, workerCount);
					if(next == request.Maps.Count) return new BatchMapCheckOutcome();

					string failure = Path.Combine(request.DirectoryPath, FailureFile);
					return new BatchMapCheckOutcome
					{
						Canceled = canceled,
						Error = File.Exists(failure) ? File.ReadAllText(failure)
							: process.ExitCode != 0 ? "The analysis process exited with code " + process.ExitCode + "." : null
					};
				}
				finally { StopProcess(process); }
			}
		}

		private static int ReadCompletedReports(BatchMapCheckRequest request, BackgroundWorker worker,
			int next, int firstMapIndex, int workerCount)
		{
			List<(int Index, BatchMapCheckReport Report)> reports = null;
			try
			{
				while(next < request.Maps.Count)
				{
					string path = ReportPath(request.DirectoryPath, next);
					if(!File.Exists(path)) break;
					var report = ReadJson<BatchMapCheckReport>(path);
					if(reports == null) reports = new List<(int, BatchMapCheckReport)>();
					reports.Add((firstMapIndex + next * workerCount, report));
					next++;
				}
			}
			finally
			{
				if(reports != null) worker.ReportProgress(0, reports);
			}
			return next;
		}

		private static void StopProcess(Process process)
		{
			if(process.HasExited) return;
			try { process.Kill(); }
			catch(InvalidOperationException) when(process.HasExited) { }
			process.WaitForExit();
		}

		private static void DeleteWorkspace(string directory)
		{
			if(!Directory.Exists(directory)) return;
			try { Directory.Delete(directory, true); }
			catch(IOException) { }
			catch(UnauthorizedAccessException) { }
		}

		internal static void WriteFailure(string directory, Exception error)
		{
			General.WriteLogLine("Batch analysis stopped. " + error);
			File.WriteAllText(Path.Combine(directory, FailureFile), error.Message);
		}

		internal static void Run(string directory)
		{
			var request = ReadJson<BatchMapCheckRequest>(Path.Combine(directory, RequestFile));
			string resourcespath = Path.Combine(directory, ResourcesFile);
			var fallback = File.Exists(resourcespath)
				? new DataLocationList(new Configuration(resourcespath, true), "resources") : new DataLocationList();
			for(int index = 0; index < request.Maps.Count; index++)
			{
				var report = CheckMap(request.Maps[index], fallback);
				string path = ReportPath(directory, index);
				WriteJson(path + ".tmp", report);
				File.Move(path + ".tmp", path);
			}
		}

		private static BatchMapCheckReport CheckMap(BatchMapCheckInput input, DataLocationList fallback)
		{
			var report = new BatchMapCheckReport();
			General.ErrorLogger.Clear();
			try
			{
				string sidecar = input.Entry == null ? Path.ChangeExtension(input.Path, ".dbs")
					: MapPackageSession.GetSettingsPath(input.Path, input.Entry);
				var settings = File.Exists(sidecar) ? new Configuration(sidecar, true) : new Configuration(true);
				if(settings.ErrorResult)
					throw new InvalidDataException("Map settings could not be read: " + settings.ErrorDescription);

				string format = input.IsUdmf ? "UniversalMapSetIO" : "DoomMapSetIO";
				string name = settings.ReadSetting("gameconfig", "");
				var configs = General.Configs.Where(info => string.Equals(info.FormatInterface, format, StringComparison.OrdinalIgnoreCase));
				var config = configs.FirstOrDefault(info => string.Equals(info.Filename, name, StringComparison.OrdinalIgnoreCase))
					?? configs.FirstOrDefault(info => info.Enabled) ?? configs.FirstOrDefault();
				if(config == null) throw new InvalidDataException("No installed game configuration matches this map's format.");

				var options = new MapOptions(settings, input.Name, config.Configuration.ReadSetting("longtexturenames", false))
				{
					ConfigFile = config.Filename,
					PackageEntry = input.Entry
				};
				if(string.IsNullOrEmpty(options.ScriptCompiler)) options.ScriptCompiler = config.DefaultScriptCompiler;
				if(options.Resources.Count == 0) options.CopyResources(fallback);

				General.WithBatchAnalysisMap(input.Path, options, () =>
				{
					foreach(Plugin plugin in General.Plugins.Plugins)
					{
						report.Checks += plugin.Plug.OnBatchMapCheck(
							(title, detail) => report.Issues.Add(new BatchMapCheckMessage(title, detail)),
							(title, detail) =>
							{
								report.Error = "One or more Map Analysis checks failed.";
								report.Notes.Add(new BatchMapCheckMessage(title, detail));
							});
					}
				});
				if(report.Checks == 0 && report.Error == null)
					report.Error = "No enabled Map Analysis checks apply to this map.";
			}
			catch(Exception ex)
			{
				General.WriteLogLine("Batch analysis failed for " + input.Name + ". " + ex);
				report.Error = ex.Message;
			}

			foreach(ErrorItem item in General.ErrorLogger.GetErrors(0))
			{
				string category = item.Type == ErrorType.Error ? "Load error" : "Load warning";
				string title = item.Description.Split(new[] { '\r', '\n' }, 2)[0];
				report.Notes.Add(new BatchMapCheckMessage(category + " — " + title, item.Description));
			}
			return report;
		}

		private static string ReportPath(string directory, int index)
		{
			return Path.Combine(directory, "map-" + index + ".json");
		}

		private static void WriteJson<T>(string file, T value)
		{
			using(FileStream stream = File.Open(file, FileMode.CreateNew, FileAccess.Write))
				new DataContractJsonSerializer(typeof(T)).WriteObject(stream, value);
		}

		private static T ReadJson<T>(string file)
		{
			using(FileStream stream = File.OpenRead(file))
				return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(stream);
		}
	}

	[DataContract]
	internal sealed class BatchMapCheckRequest
	{
		internal string DirectoryPath;
		[DataMember] internal List<BatchMapCheckInput> Maps;
	}

	[DataContract]
	internal sealed class BatchMapCheckInput
	{
		[DataMember] internal string Path;
		[DataMember] internal string Name;
		[DataMember] internal string Entry;
		[DataMember] internal bool IsUdmf;
	}

	[DataContract]
	internal sealed class BatchMapCheckReport
	{
		[DataMember] internal int Checks;
		[DataMember] internal string Error;
		[DataMember] internal List<BatchMapCheckMessage> Issues = new List<BatchMapCheckMessage>();
		[DataMember] internal List<BatchMapCheckMessage> Notes = new List<BatchMapCheckMessage>();
		internal bool Canceled;
		internal bool Complete { get { return !Canceled && Error == null && Checks > 0; } }

		internal string Status
		{
			get
			{
				if(Canceled) return "Canceled";
				if(!Complete) return "Check incomplete";
				return Issues.Count == 0 ? "No issues found" : Issues.Count + (Issues.Count == 1 ? " issue" : " issues");
			}
		}
	}

	[DataContract]
	internal sealed class BatchMapCheckMessage
	{
		[DataMember] internal readonly string Title;
		[DataMember] internal readonly string Detail;

		internal BatchMapCheckMessage(string title, string detail)
		{
			Title = title;
			Detail = detail;
		}

		public override string ToString() { return Title; }
	}

	internal sealed class BatchMapCheckOutcome
	{
		internal string Error;
		internal bool Canceled;
	}
}
