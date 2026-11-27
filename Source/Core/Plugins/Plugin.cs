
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
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

#endregion

namespace CodeImp.DoomBuilder.Plugins
{
	internal class Plugin : IDisposable
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		private Assembly asm;
		private Type[] exportedtypes;
		
		private Plug plug;
		
		private readonly string name;
		
		private bool isdisposed;

		#endregion

		#region ================== Properties

		public Assembly Assembly { get { return asm; } }
		public Plug Plug { get { return plug; } }
		public string Name { get { return name; } }
		public bool IsDisposed { get { return isdisposed; } }

		#endregion

		#region ================== Constructor / Disposer

		public Plugin(string filename)
		{
			string shortfilename = Path.GetFileName(filename);
			name = Path.GetFileNameWithoutExtension(filename);
			General.WriteLogLine("Loading plugin \"" + name + "\" from \"" + shortfilename + "\"...");

			try
			{
				asm = Assembly.LoadFrom(filename);
			}
			catch(Exception e)
			{
				General.ErrorLogger.Add(ErrorType.Error, "Could not load plugin \"" + shortfilename + "\", the DLL file could not be read. This file is not supposed to be in the Plugins subdirectory." + Environment.NewLine + Environment.NewLine + "Exception details: " + Environment.NewLine + e.ToString());
				throw new InvalidProgramException();
			}
			
			Type[] plugclasses = FindClasses(typeof(Plug));
			Type t = (plugclasses.Length > 0 ? plugclasses[0] : null);
			if(t != null)
			{
				if(plugclasses.Length > 1)
				{
					General.ErrorLogger.Add(ErrorType.Warning, "Plugin \"" + shortfilename + "\" has more than one Plug class. The following class is used to create in instance: " + t.FullName);
				}
				
				plug = CreateObject<Plug>(t);
				plug.Plugin = this;

				int thisrevision = General.ThisAssembly.GetName().Version.Revision;

				if(plug.StrictRevisionMatching && plug.MinimumRevision != thisrevision)
				{
					string message = shortfilename + " plugin's assembly version (" + plug.MinimumRevision + ") doesn't match main module version (" + thisrevision + ").";
					if(General.ShowWarningMessage(message + Environment.NewLine +
												  "It's strongly recommended to update the editor." + Environment.NewLine + 
												  "Program stability is not guaranteed." + Environment.NewLine + Environment.NewLine +
					                              "Continue anyway?", MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button2, false) == DialogResult.No)
					{
						General.WriteLogLine("Quiting on " + shortfilename + " module version mismatch");
						General.Exit(General.Map != null);
						return;
					}
					else
					{
						General.ErrorLogger.Add(ErrorType.Warning, message);
						throw new InvalidProgramException();
					}
				}

				if((thisrevision != 0) && (plug.MinimumRevision > thisrevision))
				{
					General.ErrorLogger.Add(ErrorType.Error, "Could not load plugin \"" + shortfilename + "\", the Plugin is made for Ultimate Doom Builder R" + plug.MinimumRevision + " or newer and you are running R" + thisrevision + ".");
					throw new InvalidProgramException();
				}
			}
			else
			{
				General.ErrorLogger.Add(ErrorType.Error, "Could not load plugin \"" + shortfilename + "\", plugin is missing the Plug class. This file is not supposed to be in the Plugins subdirectory.");
				throw new InvalidProgramException();
			}
			
			GC.SuppressFinalize(this);
		}

		public void Dispose()
		{
			if(!isdisposed)
			{
				plug.Dispose();
				plug = null;
				asm = null;
				exportedtypes = null;
				
				isdisposed = true;
			}
		}

		#endregion

		#region ================== Methods
		
		public Stream GetResourceStream(string resourcename)
		{
			resourcename = "." + resourcename;
			string[] resnames = asm.GetManifestResourceNames();
			foreach(string rn in resnames)
			{
				if(rn.EndsWith(resourcename, StringComparison.OrdinalIgnoreCase))
				{
					return asm.GetManifestResourceStream(rn);
				}
			}

			return null;
		}
		
		public Type[] FindClasses(Type t)
		{
			List<Type> found = new List<Type>();

			if(exportedtypes == null) exportedtypes = asm.GetExportedTypes();
			foreach(Type it in exportedtypes)
			{
				if(t.IsAssignableFrom(it)) found.Add(it);
			}

			return found.ToArray();
		}

		public Type FindSingleClass(Type t)
		{
			Type[] types = FindClasses(t);
			return (types.Length > 0 ? types[0] : null);
		}
		
		public T CreateObject<T>(Type t, params object[] args)
		{
			return CreateObjectA<T>(t, args);
		}

		public T CreateObjectA<T>(Type t, object[] args)
		{
			try
			{
				return (T)asm.CreateInstance(t.FullName, false, BindingFlags.Default, null, args, CultureInfo.CurrentCulture, new object[0]);
			}
			catch(TargetInvocationException e)
			{
				string error = "Failed to create class instance \"" + t.Name + "\" from plugin \"" + name + "\".";
				General.ShowErrorMessage(error + Environment.NewLine + Environment.NewLine + "See the error log for more details", MessageBoxButtons.OK, false);
				General.WriteLogLine(error + " " + e.InnerException.GetType().Name + " at target: " 
					+ e.InnerException.Message + Environment.NewLine + "Stacktrace: " + e.InnerException.StackTrace.Trim());
				return default(T);
			}
			catch(Exception e)
			{
				string error = "Failed to create class instance \"" + t.Name + "\" from plugin \"" + name + "\".";
				General.ShowErrorMessage(error + Environment.NewLine + Environment.NewLine + "See the error log for more details", MessageBoxButtons.OK, false);
				General.WriteLogLine(error + " " + e.GetType().Name + ": " + e.Message + Environment.NewLine
					+ "Stacktrace: " + e.StackTrace.Trim());
				return default(T);
			}
		}

		#endregion
	}
}
