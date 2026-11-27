using System;
using System.Collections;
using System.Collections.Generic;
using CodeImp.DoomBuilder.IO;

namespace CodeImp.DoomBuilder.Config
{
	/// <summary>
	/// Category of generalized type options.
	/// </summary>
	public class GeneralizedCategory
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		private string title;
		private int offset;
		private int length;
		private List<GeneralizedOption> options;
		
		private bool isdisposed;

		#endregion

		#region ================== Properties

		public string Title { get { return title; } }
		public int Offset { get { return offset; } }
		public int Length { get { return length; } }
		public List<GeneralizedOption> Options { get { return options; } }
		public bool IsDisposed { get { return isdisposed; } }
		
		#endregion

		#region ================== Constructor / Disposer

		internal GeneralizedCategory(string structure, string name, Configuration cfg)
		{
			this.options = new List<GeneralizedOption>();
			
			this.title = cfg.ReadSetting(structure + "." + name + ".title", "");
			this.offset = cfg.ReadSetting(structure + "." + name + ".offset", 0);
			this.length = cfg.ReadSetting(structure + "." + name + ".length", 0);
			
			IDictionary opts = cfg.ReadSetting(structure + "." + name, new Hashtable());
			foreach(DictionaryEntry de in opts)
			{
				IDictionary value = de.Value as IDictionary;
				if(value != null)
				{
					this.options.Add(new GeneralizedOption(structure, name, de.Key.ToString(), value));
				}
			}

			if(this.options.Count > 1)
			{
				this.options.Sort(delegate(GeneralizedOption o1, GeneralizedOption o2)
				{
					if(o1.BitsStep > o2.BitsStep) return 1;
					if(o1.BitsStep == o2.BitsStep)
					{
						if(o1 != o2) General.ErrorLogger.Add(ErrorType.Error, "\"" + o1.Name + "\" and \"" + o2.Name + "\" generalized categories have the same bit step (" + o1.BitsStep + ")!");
						return 0;
					}
					return -1;
				});
			}

			GC.SuppressFinalize(this);
		}

		internal void Dispose()
		{
			if(!isdisposed)
			{
				options = null;
				
				isdisposed = true;
			}
		}

		#endregion

		#region ================== Methods

		public override string ToString()
		{
			return title;
		}
		
		#endregion
	}
}
