#region ================== Namespaces

using System;
using System.Drawing;
using System.IO;
using CodeImp.DoomBuilder.Data;

#endregion

namespace CodeImp.DoomBuilder.GZBuilder.Data 
{
	public class EngineInfo : IDisposable
	{
		#region ================== Constants

		public const string DEFAULT_ENGINE_NAME = "Engine with no name";

		#endregion

		#region ================== Variables

		private string testprogramname;
		private string testprogram;
		private Bitmap icon;
		private string additionalparameters;

		public string TestParameters;
		public bool CustomParameters;
		public int TestSkill;
		public bool TestShortPaths;
		public bool TestLinuxPaths;

		private bool isdisposed;

		#endregion

		#region ================== Properties

		public string TestProgramName
		{
			get { return testprogramname; }
			set
			{
				testprogramname = string.IsNullOrWhiteSpace(value) ? DEFAULT_ENGINE_NAME : value;
				CheckProgramName();
			}
		}
		public string TestProgram
		{
			get { return testprogram; }
			set
			{
				if(testprogram == value) return;
				testprogram = value;
				CheckProgramName();
				icon?.Dispose();
				icon = null;
			}
		}
		public string TestGameFolder { get; internal set; } = string.Empty;
		internal DataLocationList Resources { get; set; } = new DataLocationList();
		internal bool IncludeSharedResources { get; set; } = true;
		public Bitmap TestProgramIcon { get { if(icon == null) UpdateIcon(); return icon; } }
		public string AdditionalParameters { get { return additionalparameters; } internal set { additionalparameters = value; } }

		#endregion

		#region ================== Constructors / Disposer

		public EngineInfo()
		{
			testprogramname = DEFAULT_ENGINE_NAME;
		}

		public EngineInfo(EngineInfo other)
		{
			testprogramname = other.TestProgramName;
			testprogram = other.testprogram;
			TestGameFolder = other.TestGameFolder;
			Resources = new DataLocationList(other.Resources);
			IncludeSharedResources = other.IncludeSharedResources;
			TestParameters = other.TestParameters;
			CustomParameters = other.CustomParameters;
			TestSkill = other.TestSkill;
			TestShortPaths = other.TestShortPaths;
			TestLinuxPaths = other.TestLinuxPaths;
			additionalparameters = other.AdditionalParameters;
		}

		public void Dispose()
		{
			if(!isdisposed)
			{
				icon?.Dispose();

				isdisposed = true;
			}
		}

		#endregion

		#region ================== Methods

		private void CheckProgramName() 
		{
			if(testprogramname == DEFAULT_ENGINE_NAME && !String.IsNullOrEmpty(testprogram)) 
			{
				testprogramname = Path.GetFileNameWithoutExtension(testprogram);
			}
		}

		private void UpdateIcon()
		{
			if(icon != null)
			{
				icon.Dispose();
				icon = null;
			}

			if(File.Exists(testprogram))
			{
				Icon i = Icon.ExtractAssociatedIcon(testprogram);
				icon = new Bitmap(i != null ? i.ToBitmap() : Properties.Resources.Question);
			}
			else
			{
				icon = new Bitmap(Properties.Resources.Warning);
			}
		}

		#endregion
	}
}
