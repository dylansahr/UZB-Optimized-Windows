using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace CodeImp.DoomBuilder.IO
{
	internal static class SettingsBackup
	{
		private const string Header = "// Ultimate Zone Builder settings backup";
		private const string Footer = "// End of UZB settings backup";

		internal static Configuration Read(string path)
		{
			var settings = new Configuration(true);
			string contents = File.ReadAllText(path);
			if(contents.StartsWith(Header, StringComparison.Ordinal) && !contents.TrimEnd().EndsWith(Footer, StringComparison.Ordinal))
				throw new InvalidDataException("The settings backup is incomplete.");

			if(!settings.InputCompleteConfiguration(contents))
				throw new InvalidDataException("The settings file could not be read near line " + settings.ErrorLine
					+ ". " + settings.ErrorDescription);

			if(!(settings.ReadSettingObject("currentversion", null) is int version) || version <= 0
				|| !(settings.ReadSettingObject("visualfov", null) is int))
				throw new InvalidDataException("Choose an exported UZB settings backup or a saved UZBuilder.cfg file.");

			return settings;
		}

		internal static void Export(string path, string settingsPath, Configuration settings)
		{
			path = Path.GetFullPath(path);
			if(string.Equals(path, settingsPath, StringComparison.OrdinalIgnoreCase)
				|| string.Equals(path, PendingPath(settingsPath), StringComparison.OrdinalIgnoreCase))
				throw new IOException("Choose a separate file for the settings backup.");

			WriteAtomically(path, SnapshotText(settings));
		}

		internal static void StageImport(string settingsPath, Configuration settings)
		{
			WriteAtomically(PendingPath(settingsPath), SnapshotText(settings));
		}

		internal static bool ApplyPendingImport(string settingsPath, out string previousSettingsPath)
		{
			previousSettingsPath = null;
			string pending = PendingPath(settingsPath);
			if(!File.Exists(pending)) return false;
			Read(pending);

			if(File.Exists(settingsPath))
			{
				string stem = Path.GetFileNameWithoutExtension(settingsPath);
				string date = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
				previousSettingsPath = Path.Combine(Path.GetDirectoryName(settingsPath), stem + ".before-import-" + date + ".cfg");
				File.Replace(pending, settingsPath, previousSettingsPath);
			}
			else
			{
				File.Move(pending, settingsPath);
			}

			return true;
		}

		private static string PendingPath(string settingsPath) => settingsPath + ".pending-import";

		private static string SnapshotText(Configuration settings) =>
			Header + "\r\n" + settings.OutputConfiguration() + Footer + "\r\n";

		private static void WriteAtomically(string path, string contents)
		{
			string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
			try
			{
				File.WriteAllText(temporary, contents, new UTF8Encoding(false));
				if(File.Exists(path)) File.Replace(temporary, path, null);
				else File.Move(temporary, path);
			}
			finally
			{
				try { File.Delete(temporary); }
				catch(IOException) { }
				catch(UnauthorizedAccessException) { }
			}
		}

		internal static bool IsFileError(Exception error) =>
			error is IOException || error is UnauthorizedAccessException || error is InvalidDataException;
	}
}
