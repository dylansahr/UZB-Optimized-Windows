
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
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data.Scripting;

#endregion

namespace CodeImp.DoomBuilder.Types
{
	public class TypesManager : IDisposable
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		private Dictionary<int, TypeHandlerAttribute> handlertypes;

		private Dictionary<ScriptType, ScriptHandlerAttribute> scripthandlertypes;

		private bool isdisposed;

		#endregion

		#region ================== Properties

		public bool IsDisposed { get { return isdisposed; } }

		#endregion

		#region ================== Constructor / Disposer

		public TypesManager()
		{
			handlertypes = new Dictionary<int, TypeHandlerAttribute>();
			scripthandlertypes = new Dictionary<ScriptType, ScriptHandlerAttribute>();

			Type[] types = General.ThisAssembly.GetTypes();
			foreach(Type tp in types)
			{
				if(tp.IsClass && !tp.IsAbstract && !tp.IsArray)
				{
					if(Attribute.IsDefined(tp, typeof(TypeHandlerAttribute), false))
					{
						object[] attribs = tp.GetCustomAttributes(typeof(TypeHandlerAttribute), false);
						TypeHandlerAttribute attr = (attribs[0] as TypeHandlerAttribute);
						attr.Type = tp;
						handlertypes.Add(attr.Index, attr);
					}
					else if(Attribute.IsDefined(tp, typeof(ScriptHandlerAttribute), false))
					{
						object[] attribs = tp.GetCustomAttributes(typeof(ScriptHandlerAttribute), false);
						ScriptHandlerAttribute attr = (attribs[0] as ScriptHandlerAttribute);
						attr.Type = tp;
						scripthandlertypes[attr.ScriptType] = attr;
					}
				}
			}
			
			GC.SuppressFinalize(this);
		}

		public void Dispose()
		{
			if(!isdisposed)
			{
				handlertypes.Clear();
				
				isdisposed = true;
			}
		}

		#endregion

		#region ================== Methods

		public TypeHandler GetArgumentHandler(ArgumentInfo arginfo)
		{
			Type t = typeof(NullHandler);
			TypeHandlerAttribute ta = null;
			
			if(handlertypes.ContainsKey(arginfo.Type))
			{
				ta = handlertypes[arginfo.Type];
				t = ta.Type;
			}

			TypeHandler th = (TypeHandler)General.ThisAssembly.CreateInstance(t.FullName);
			th.SetupArgument(ta, arginfo);
			return th;
		}

		public TypeHandler GetFieldHandler(int type, object defaultsetting)
		{
			Type t = typeof(NullHandler);
			TypeHandlerAttribute ta = null;

			if(handlertypes.ContainsKey(type))
			{
				ta = handlertypes[type];
				t = ta.Type;
			}

			TypeHandler th = (TypeHandler)General.ThisAssembly.CreateInstance(t.FullName);
			th.SetupField(ta, null);
			th.SetValue(defaultsetting);
			return th;
		}

		public TypeHandler GetFieldHandler(UniversalFieldInfo fieldinfo)
		{
			Type t = typeof(NullHandler);
			TypeHandlerAttribute ta = null;

			if(handlertypes.ContainsKey(fieldinfo.Type))
			{
				ta = handlertypes[fieldinfo.Type];
				t = ta.Type;
			}

			TypeHandler th = (TypeHandler)General.ThisAssembly.CreateInstance(t.FullName);
			th.SetupField(ta, fieldinfo);
			th.SetValue(fieldinfo.Default);
			return th;
		}
		
		public TypeHandlerAttribute[] GetCustomUseAttributes()
		{
			List<TypeHandlerAttribute> attribs = new List<TypeHandlerAttribute>();
			foreach(KeyValuePair<int, TypeHandlerAttribute> ta in handlertypes)
				if(ta.Value.IsCustomUsable) attribs.Add(ta.Value);
			return attribs.ToArray();
		}

		public TypeHandlerAttribute GetNamedAttribute(string name)
		{
			foreach(KeyValuePair<int, TypeHandlerAttribute> ta in handlertypes)
			{
				if(ta.Value.Name == name) return ta.Value;
			}

			return null;
		}

		public TypeHandlerAttribute GetAttribute(int type)
		{
			return (handlertypes.ContainsKey(type) ? handlertypes[type] : null);
		}

		public ScriptHandler GetScriptHandler(ScriptType type)
		{
			Type t = typeof(ScriptHandler);

			if(scripthandlertypes.ContainsKey(type))
			{
				t = scripthandlertypes[type].Type;
			}

			ScriptHandler th = (ScriptHandler)General.ThisAssembly.CreateInstance(t.FullName);
			return th;
		}
		
		#endregion
	}
}
