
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

#region ================== CFG file structure syntax












				



































































































#endregion

#region ================== Namespaces

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Globalization;
using System.Collections;
using System.Collections.Specialized;

#endregion

namespace CodeImp.DoomBuilder.IO
{
	public sealed class Configuration
	{
		#region ================== Constants
		
		public const string DEFAULT_SEPERATOR = ".";
		
		private const string ERROR_KEYMISSING = "Missing key name in assignment or scope.";
		private const string ERROR_KEYSPACES = "Spaces not allowed in key names.";
		private const string ERROR_ASSIGNINVALID = "Invalid assignment. Missing a previous terminator symbol?";
		private const string ERROR_VALUEINVALID = "Invalid value in assignment. Missing a previous terminator symbol?";
		private const string ERROR_VALUETOOBIG = "Value too big.";
		private const string ERROR_KEYWORDUNKNOWN = "Unknown keyword in assignment. Missing a previous terminator symbol?";
		private const string ERROR_UNEXPECTED_END = "Unexpected end of data. Missing a previous terminator symbol?";
		private const string ERROR_UNKNOWN_FUNCTION = "Unknown function call.";
		private const string ERROR_INVALID_ARGS = "Invalid function arguments.";
		private const string ERROR_INCLUDE_UNSUPPORTED = "Include function is not supported in data parsed from stream.";

		public const string NUMBERS = "0123456789"; 
		public const string NUMBERS2 = "0123456789-.&"; 

		#endregion
		
		#region ================== Variables
		
		private bool cpErrorResult;
		private string cpErrorDescription = "";
		private int cpErrorLine;
		private string cpErrorFile = "";
		private static readonly char[] space = new[] { ' ' };
		private static readonly char[] newline = new[] { '\n' };
		
		private IDictionary root;

		private static Dictionary<string, IDictionary> cfgcache = new Dictionary<string, IDictionary>(StringComparer.Ordinal);
		
		#endregion
		
		#region ================== Properties
		
		public bool ErrorResult { get { return cpErrorResult; } }
		public string ErrorDescription { get { return cpErrorDescription; } }
		public int ErrorLine { get { return cpErrorLine; } }
		public string ErrorFile { get { return cpErrorFile; } }
		public IDictionary Root { get { return root; } set { root = value; } }
		public bool Sorted { get { return (root is ListDictionary); } }
		
		#endregion
		
		#region ================== Constructor / Destructor
		
		public Configuration()
		{
			NewConfiguration();
			
			GC.SuppressFinalize(this);
		}
		
		public Configuration(bool sorted)
		{
			NewConfiguration(sorted);

			GC.SuppressFinalize(this);
		}
		
		public Configuration(string filename)
		{
			LoadConfiguration(filename);

			GC.SuppressFinalize(this);
		}
		
		public Configuration(string filename, bool sorted)
		{
			LoadConfiguration(filename, sorted);

			GC.SuppressFinalize(this);
		}
		
		#endregion
		
		#region ================== Private Methods
		
		private static IDictionary Combine(IDictionary d1, IDictionary d2, bool sorted)
		{
			IDictionary result;
			if(sorted) result = new ListDictionary(); else result = new Hashtable();
			
			IDictionaryEnumerator d1e = d1.GetEnumerator();
			while(d1e.MoveNext()) result.Add(d1e.Key, d1e.Value);
			
			IDictionaryEnumerator d2e = d2.GetEnumerator();
			while(d2e.MoveNext())
			{
				if(d2e.Value is IDictionary)
				{
					if(result.Contains(d2e.Key) && (result[d2e.Key] is IDictionary))
					{
						result[d2e.Key] = Combine((IDictionary)result[d2e.Key], (IDictionary)d2e.Value, sorted);
					}
					else
					{
						if(sorted)
						{
							result[d2e.Key] = Combine(new ListDictionary(), (IDictionary)d2e.Value, true);
						}
						else
						{
							result[d2e.Key] = Combine(new Hashtable(), (IDictionary)d2e.Value, false);
						}
					}
				}
				else
				{
					if(result.Contains(d2e.Key))
					{
						result[d2e.Key] = d2e.Value;
					}
					else
					{
						result.Add(d2e.Key, d2e.Value);
					}
				}
			}
			
			return result;
		}
		
		private bool CheckSetting(IDictionary dic, string setting, string pathseperator)
		{
			string[] keys = setting.Split(pathseperator.ToCharArray());

			object item = dic;

			foreach(string key in keys)
			{
				if(item is IDictionary)
				{
					if(ValidateKey(key.Trim(), "", -1))
					{
						IDictionary cs = (IDictionary)item;
						
						if(cs.Contains(key))
						{
							item = cs[key];
						}
						else
						{
							return false;
						}
					}
					else
					{
						return false;
					}
				}
				else
				{
					return false;
				}
			}

			return true;
		}
		
		private object ReadAnySetting(string setting, object defaultsetting, string pathseperator) { return ReadAnySetting(root, setting, defaultsetting, pathseperator); }
		private object ReadAnySetting(IDictionary dic, string setting, object defaultsetting, string pathseperator) { return ReadAnySetting(dic, "", -1, setting, defaultsetting, pathseperator); }
		private object ReadAnySetting(IDictionary dic, string file, int line, string setting, object defaultsetting, string pathseperator)
		{
			string[] keys = setting.Split(pathseperator.ToCharArray());
			
			object item = dic;
			
			foreach(string key in keys)
			{
				if(item is IDictionary)
				{
					if(ValidateKey(key.Trim(), file, line))
					{
						IDictionary cs = (IDictionary)item;
						
						if(cs.Contains(key))
						{
							item = cs[key];
						}
						else
						{
							return defaultsetting;
						}
					}
					else
					{
						return defaultsetting;
					}
				}
				else
				{
					return defaultsetting;
				}
			}
			
			return item;
		}
		
		
		private static string EscapedString(string str)
		{
			str = str.Replace("\\", "\\\\");
			str = str.Replace("\n", "\\n");
			str = str.Replace("\r", "\\r");
			str = str.Replace("\t", "\\t");
			str = str.Replace("\"", "\\\"");
			
			return str;
		}
		
		
		private void RaiseError(string file, int line, string description)
		{
			if(!cpErrorResult)
			{
				cpErrorResult = true;
				cpErrorDescription = description;
				cpErrorLine = line;
				cpErrorFile = file;
			}
		}
		
		
		private bool ValidateKey(string key, string file, int errorline)
		{
			bool validateresult;
			
			if(string.IsNullOrEmpty(key))
			{
				if(errorline > -1) RaiseError(file, errorline, ERROR_KEYMISSING);
				validateresult = false;
			}
			else
			{
				if(key.IndexOfAny(space) > -1)
				{
					if(errorline > -1) RaiseError(file, errorline, ERROR_KEYSPACES);
					validateresult = false;
				}
				else
				{
						validateresult = true;
				}
			}
			
			return validateresult;
		}
		
		
		private bool ValidateKeyword(string keyword, string file, int errorline)
		{
			bool validateresult;
			
			if(string.IsNullOrEmpty(keyword))
			{
				if(errorline > -1) RaiseError(file, errorline, ERROR_ASSIGNINVALID);
				validateresult = false;
			}
			else
			{
				if(keyword.IndexOfAny(space) > -1)
				{
					if(errorline > -1) RaiseError(file, errorline, ERROR_ASSIGNINVALID);
					validateresult = false;
				}
				else
				{
					validateresult = true;
				}
			}
			
			return validateresult;
		}
		
		#endregion
		
		#region ================== Parsing
		
		private object ParseAssignment(ref string file, ref string data, ref int pos, ref int line)
		{
			object val = null;
			
			while((pos < data.Length) && !cpErrorResult)
			{
				char c = data[pos++];
				
				if(c == '\"')
				{
					val = ParseString(ref file, ref data, ref pos, ref line);
					if(cpErrorResult) return null;
				}
				else if(NUMBERS2.IndexOf(c.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal) > -1)
				{
					pos--;
					
					val = ParseNumber(ref file, ref data, ref pos, ref line);
					if(cpErrorResult) return null;
				}
				else if(c == '\n')
				{
					line++;
				}
				else if(c == ';')
				{
					return val;
				}
				else if((c != ' ') && (c != '\t'))
				{
					pos--;
					
					val = ParseKeyword(ref file, ref data, ref pos, ref line);
					if(cpErrorResult) return null;
				}
			}
			
			RaiseError(file, line, ERROR_UNEXPECTED_END);
			return null;
		}
		
		
		private string ParseString(ref string file, ref string data, ref int pos, ref int line)
		{
			var val = new StringBuilder();
			
			bool escape = false;
			
			while((pos < data.Length) && !cpErrorResult)
			{
				char c = data[pos++];
				
				if(escape)
				{
					switch(c)
					{
						case '\\': val.Append("\\"); break;
						case 'n': val.Append("\n"); break;
						case '\"': val.Append("\""); break;
						case 'r': val.Append("\r"); break;
						case 't': val.Append("\t"); break;
						default:

							if(NUMBERS.IndexOf(c.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal) > -1)
							{
								int vv;
								char vc;

								string v = data.Substring(pos, 3);
								try { vv = Convert.ToInt32(v.Trim(), CultureInfo.InvariantCulture); }
								catch(FormatException)
								{
									RaiseError(file, line, ERROR_VALUEINVALID);
									return null;
								}

								try { vc = Convert.ToChar(vv, CultureInfo.InvariantCulture); }
								catch(FormatException)
								{
									RaiseError(file, line, ERROR_VALUEINVALID);
									return null;
								}

								val.Append(vc);
							}
							else
							{
								val.Append(c);
							}

							break;
					}

					escape = false;
				}
				else
				{
					switch(c)
					{ 
						case '\\':
							escape = true;
							break;

						case '\"':
							return val.ToString();

						case '\n':
							line++;
							break;

						default:
							val.Append(c);
							break;
					}
				}
			}
			
			RaiseError(file, line, ERROR_UNEXPECTED_END);
			return null;
		}
		
		
		private object ParseNumber(ref string file, ref string data, ref int pos, ref int line)
		{
			string val = "";
			
			while((pos < data.Length) && !cpErrorResult)
			{
				char c = data[pos++];
				
				if((c == ';') || (c == ',') || (c == ')'))
				{
					pos--;
					
					if(val.IndexOf("f", StringComparison.Ordinal) > -1)
					{
						float fval;
						
						try { fval = Convert.ToSingle(val.Trim().Replace("f", ""), CultureInfo.InvariantCulture); }
						catch(FormatException)
						{
							RaiseError(file, line, ERROR_VALUEINVALID);
							return null;
						}
						return fval;
					}
					else if(val.IndexOf(".", StringComparison.Ordinal) > -1)
					{
						double dval;

						try { dval = Convert.ToDouble(val.Trim(), CultureInfo.InvariantCulture); }
						catch(FormatException)
						{
							RaiseError(file, line, ERROR_VALUEINVALID);
							return null;
						}
						return dval;
					}
					else
					{
						try
						{
							int ival = Convert.ToInt32(val.Trim(), CultureInfo.InvariantCulture);
							return ival;
						}
						catch(OverflowException)
						{
							try
							{
								long lval = Convert.ToInt64(val.Trim(), CultureInfo.InvariantCulture);
								return lval;
							}
							catch(OverflowException)
							{
								RaiseError(file, line, ERROR_VALUETOOBIG);
								return null;
							}
							catch(FormatException)
							{
								RaiseError(file, line, ERROR_VALUEINVALID);
								return null;
							}
						}
						catch(FormatException)
						{
							RaiseError(file, line, ERROR_VALUEINVALID);
							return null;
						}
					}
				}
				else if(c == '\n')
				{
					line++;
				}
				else
				{
					val += c.ToString(CultureInfo.InvariantCulture);
				}
			}
			
			RaiseError(file, line, ERROR_UNEXPECTED_END);
			return null;
		}
		
		
		private object ParseKeyword(ref string file, ref string data, ref int pos, ref int line)
		{
			string val = "";
			
			while((pos < data.Length) && !cpErrorResult)
			{
				char c = data[pos++];
				
				if((c == ';') || (c == ',') || (c == ')'))
				{
					pos--;
					
					if(ValidateKeyword(val.Trim(), file, line))
					{
						switch(val.Trim().ToLowerInvariant())
						{
							case "true": return true;
							case "false": return false;
							case "null": return null;
							default: RaiseError(file, line, ERROR_KEYWORDUNKNOWN + "\nUnrecognized token: \"" + val.Trim().ToLowerInvariant() + "\"");
								return null;
						}
					}
				}
				else if(c == '\n')
				{
					line++;
				}
				else
				{
					val += c.ToString(CultureInfo.InvariantCulture);
				}
			}
			
			RaiseError(file, line, ERROR_UNEXPECTED_END);
			return null;
		}
		
		
		private void FunctionInclude(IDictionary cs, List<object> args, ref string file, int line)
		{
			string data;
			
			if(string.IsNullOrEmpty(file)) RaiseError(file, line, ERROR_INCLUDE_UNSUPPORTED);
			if(args.Count < 1) RaiseError(file, line, ERROR_INVALID_ARGS);
			if(!(args[0] is string)) RaiseError(file, line, ERROR_INVALID_ARGS + " Expected a string for argument 1.");
			if((args.Count > 1) && !(args[1] is string)) RaiseError(file, line, ERROR_INVALID_ARGS + " Expected a string for argument 2.");
			string filename = Path.GetFileName(file);
			if(string.IsNullOrEmpty(filename)) RaiseError(file, line, "Invalid include statement: file name is missing.");
			else if(args[0].ToString().ToUpperInvariant() == filename.ToUpperInvariant()) RaiseError(file, line, "A file cannot call include() on itself.");
			if(cpErrorResult) return;
			
			string includefile = Path.GetDirectoryName(file) + Path.DirectorySeparatorChar + args[0];
            includefile = includefile.Replace('\\', '/');

            if (cfgcache.ContainsKey(includefile)) 
			{
				IDictionary cinc = cfgcache[includefile];
				
				if((args.Count > 1) && !string.IsNullOrEmpty(args[1].ToString())) 
				{
					IDictionary def;
					if(cs is ListDictionary) def = new ListDictionary(); else def = new Hashtable();
					if(CheckSetting(cinc, args[1].ToString(), DEFAULT_SEPERATOR)) 
					{
						cinc = (IDictionary)ReadAnySetting(cinc, file, line, args[1].ToString(), def, DEFAULT_SEPERATOR);
					} 
					else 
					{
						RaiseError(file, line, "Include missing structure \"" + args[1] + "\" in file \"" + includefile + "\"");
						return;
					}
				}

				IDictionary newcs = Combine(cs, cinc, (cs is ListDictionary));
				cs.Clear();
				foreach(DictionaryEntry de in newcs) cs.Add(de.Key, de.Value);
				return;
			}
			
			try
			{
				FileStream fstream = File.OpenRead(includefile);
				byte[] fbuffer = new byte[fstream.Length];
				fstream.Read(fbuffer, 0, fbuffer.Length);
				fstream.Close();
				
				data = Encoding.UTF8.GetString(fbuffer);
			}
			catch(Exception e)
			{
				RaiseError(file, line, "Unable to include file \"" + includefile + "\". " + e.GetType().Name + ": " + e.Message);
				return;
			}
			
			data = data.Replace("\r", "");
			data = data.Replace("\t", "");
			
			IDictionary inc;
			if(cs is ListDictionary) inc = new ListDictionary(); else inc = new Hashtable();
			int npos = 0, nline = 1;
			InputStructure(inc, ref includefile, ref data, ref npos, ref nline);
			if(!cpErrorResult)
			{
				cfgcache.Add(includefile, inc);
				
				if((args.Count > 1) && !string.IsNullOrEmpty(args[1].ToString()))
				{
					IDictionary def;
					if(cs is ListDictionary) def = new ListDictionary(); else def = new Hashtable();
					if(CheckSetting(inc, args[1].ToString(), DEFAULT_SEPERATOR))
					{
						inc = (IDictionary)ReadAnySetting(inc, file, line, args[1].ToString(), def, DEFAULT_SEPERATOR);
					}
					else
					{
						RaiseError(file, line, "Include missing structure \"" + args[1] + "\" in file \"" + includefile + "\"");
						return;
					}
				}
				
				IDictionary newcs = Combine(cs, inc, (cs is ListDictionary));
				cs.Clear();
				foreach(DictionaryEntry de in newcs) cs.Add(de.Key, de.Value);
			}
		}
		
		
		private void ParseFunction(IDictionary cs, ref string file, ref string data, ref int pos, ref int line, ref string functionname)
		{
			List<object> args = new List<object>();
			while((pos < data.Length) && !cpErrorResult)
			{
				char c = data[pos++];
				
				if(c == ')')
				{
					switch(functionname.Trim().ToLowerInvariant())
					{
						case "include":
							FunctionInclude(cs, args, ref file, line);
							return;
							
						default:
							RaiseError(file, line, ERROR_UNKNOWN_FUNCTION);
							return;
					}
				}

				if(c == '\"')
				{
					object val = ParseString(ref file, ref data, ref pos, ref line);
					if(cpErrorResult) return;
					args.Add(val);
				}
				else if(NUMBERS2.IndexOf(c.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal) > -1)
				{
					pos--;
					
					object val = ParseNumber(ref file, ref data, ref pos, ref line);
					if(cpErrorResult) return;
					args.Add(val);
				}
				else if(c == '\n')
				{
					line++;
				}
				else if(c == ',')
				{
				}
				else if((c != ' ') && (c != '\t'))
				{
					pos--;
					
					object val = ParseKeyword(ref file, ref data, ref pos, ref line);
					if(cpErrorResult) return;
					args.Add(val);
				}
			}
			
			RaiseError(file, line, ERROR_UNEXPECTED_END);
		}
		
		
		private void InputStructure(IDictionary cs, ref string file, ref string data, ref int pos, ref int line,
			bool complete = false, int depth = 0)
		{
			if(complete && depth > 128)
			{
				RaiseError(file, line, "Configuration structures are nested too deeply.");
				return;
			}
			string key = "";
			
			while((pos < data.Length) && !cpErrorResult)
			{
				char c = data[pos++];
				
				switch(c)
				{
					case '{':
						
						if(ValidateKey(key.Trim(), file, line))
						{
							IDictionary cs2;
							if(cs is ListDictionary) cs2 = new ListDictionary(); else cs2 = new Hashtable();
							InputStructure(cs2, ref file, ref data, ref pos, ref line, complete, depth + 1);
							if(cs.Contains(key.Trim()) && (cs[key.Trim()] is IDictionary))
								cs[key.Trim()] = Combine((IDictionary)cs[key.Trim()], cs2, (cs is ListDictionary));
							else
								cs[key.Trim()] = cs2;
							key = "";
						}
						break;
						
					case '}':
						if(complete && (depth == 0 || !string.IsNullOrWhiteSpace(key)))
							RaiseError(file, line, "Unexpected closing brace.");
						return;
						
					case '(':
						if(complete) RaiseError(file, line, "Settings backups cannot contain configuration functions.");
						else ParseFunction(cs, ref file, ref data, ref pos, ref line, ref key);
						key = "";
						break;
						
					case '=':
						
						if(ValidateKey(key.Trim(), file, line))
						{
							object val = ParseAssignment(ref file, ref data, ref pos, ref line);
							if(!cpErrorResult)
							{
								cs[key.Trim()] = val;
								key = "";
							}
						}
						break;
						
					case ';':
						
						if(!string.IsNullOrEmpty(key))
						{
							if(ValidateKey(key.Trim(), file, line))
							{
								cs[key.Trim()] = null;
								key = "";
							}
						}
						break;
						
					case '\n':
						
						line++;
						
						key += " ";
						break;
						
					case '\\':
					case '/':
						
						pos--;
						
						if(pos + 1 < data.Length && data[pos] == '/' && data[pos + 1] == '/')
						{
							int np = data.IndexOf("\n", pos, StringComparison.Ordinal);
							
							if(np > -1)
							{
								line++;
								
								pos = np + 1;
							}
							else
							{
								pos = data.Length + 1;
							}
						}
						else if(pos + 1 < data.Length && data[pos] == '/' && data[pos + 1] == '*')
						{
							int np = data.IndexOf("*/", pos, StringComparison.Ordinal);
							
							if(np > -1)
							{
								string blockdata = data.Substring(pos, np - pos + 2);
								line += (blockdata.Split(newline).Length - 1);
								
								pos = np + 2;
							}
							else
							{
								if(complete) RaiseError(file, line, ERROR_UNEXPECTED_END);
								pos = data.Length + 1;
							}
						}
						else
						{
							if(complete) RaiseError(file, line, ERROR_VALUEINVALID);
							pos++;
						}
						break;
						
					default:
						
						key += c.ToString(CultureInfo.InvariantCulture);
						break;
				}
			}

			if(complete && (depth != 0 || !string.IsNullOrWhiteSpace(key)))
				RaiseError(file, line, ERROR_UNEXPECTED_END);
		}
		
		#endregion

		#region ================== Writing

		private static string OutputStructure(IDictionary cs, int level, string newline, bool whitespace)
		{
			string leveltabs = "";
			string spacing = "";
			StringBuilder db = new StringBuilder("");
			
			if(cs.Count > 0)
			{
				if(whitespace)
				{
					for(int i = 0; i < level; i++) leveltabs += "\t";
					spacing = " ";
				}
				
				IDictionaryEnumerator de = cs.GetEnumerator();
				
				for(int i = 0; i < cs.Count; i++)
				{
					de.MoveNext();
					
					if(de.Value == null)
					{
						db.Append(leveltabs); db.Append(de.Key); db.Append(";"); db.Append(newline);
					}
					else if(de.Value is IDictionary)
					{
						if(whitespace) { db.Append(leveltabs); db.Append(newline); }
						db.Append(leveltabs); db.Append(de.Key); db.Append(newline);
						db.Append(leveltabs); db.Append("{"); db.Append(newline);
						db.Append(OutputStructure((IDictionary)de.Value, level + 1, newline, whitespace));
						db.Append(leveltabs); db.Append("}"); db.Append(newline);
					}
					else if(de.Value is bool)
					{
						if((bool)de.Value)
						{
							db.Append(leveltabs); db.Append(de.Key); db.Append(spacing);
							db.Append("="); db.Append(spacing); db.Append("true;"); db.Append(newline);
						}
						else
						{
							db.Append(leveltabs); db.Append(de.Key); db.Append(spacing);
							db.Append("="); db.Append(spacing); db.Append("false;"); db.Append(newline);
						}
					}
					else if(de.Value is float)
					{
						db.Append(leveltabs); db.Append(de.Key); db.Append(spacing); db.Append("=");
						db.Append(spacing); db.Append(String.Format(CultureInfo.InvariantCulture, "{0}", de.Value)); db.Append("f;"); db.Append(newline);
					}
					else if(de.Value.GetType().IsPrimitive)
					{
						db.Append(leveltabs); db.Append(de.Key); db.Append(spacing); db.Append("=");
						db.Append(spacing); db.Append(String.Format(CultureInfo.InvariantCulture, "{0}", de.Value)); db.Append(";"); db.Append(newline);
					}
					else
					{
						db.Append(leveltabs); db.Append(de.Key); db.Append(spacing); db.Append("=");
						db.Append(spacing); db.Append("\""); db.Append(EscapedString(de.Value.ToString())); db.Append("\";"); db.Append(newline);
					}
				}
			}
			
			return db.ToString();
		}
		
		#endregion
		
		#region ================== Public Methods
		
		public void ClearError()
		{
			cpErrorResult = false;
			cpErrorDescription = "";
			cpErrorLine = 0;
			cpErrorFile = "";
		}
		
		
		public void NewConfiguration() { NewConfiguration(false); }
		public void NewConfiguration(bool sorted)
		{
			if(sorted) root = new ListDictionary(); else root = new Hashtable();
		}
		
		public bool SettingExists(string setting) { return CheckSetting(root, setting, DEFAULT_SEPERATOR); }
		public bool SettingExists(string setting, string pathseperator) { return CheckSetting(root, setting, pathseperator); }
		
		public string ReadSetting(string setting, string defaultsetting) { object r = ReadAnySetting(setting, defaultsetting, DEFAULT_SEPERATOR); if(r != null) return r.ToString(); else return null; }
		public string ReadSetting(string setting, string defaultsetting, string pathseperator) { object r = ReadAnySetting(setting, defaultsetting, pathseperator); if(r != null) return r.ToString(); else return null; }
		public int ReadSetting(string setting, int defaultsetting) { return Convert.ToInt32(ReadAnySetting(setting, defaultsetting, DEFAULT_SEPERATOR), CultureInfo.InvariantCulture); }
		public int ReadSetting(string setting, int defaultsetting, string pathseperator) { return Convert.ToInt32(ReadAnySetting(setting, defaultsetting, pathseperator), CultureInfo.InvariantCulture); }
		public float ReadSetting(string setting, float defaultsetting) { return Convert.ToSingle(ReadAnySetting(setting, defaultsetting, DEFAULT_SEPERATOR), CultureInfo.InvariantCulture); }
		public float ReadSetting(string setting, float defaultsetting, string pathseperator) { return Convert.ToSingle(ReadAnySetting(setting, defaultsetting, pathseperator), CultureInfo.InvariantCulture); }
		public double ReadSetting(string setting, double defaultsetting) { return Convert.ToDouble(ReadAnySetting(setting, defaultsetting, DEFAULT_SEPERATOR), CultureInfo.InvariantCulture); }
		public double ReadSetting(string setting, double defaultsetting, string pathseperator) { return Convert.ToDouble(ReadAnySetting(setting, defaultsetting, pathseperator), CultureInfo.InvariantCulture); }
		public short ReadSetting(string setting, short defaultsetting) { return Convert.ToInt16(ReadAnySetting(setting, defaultsetting, DEFAULT_SEPERATOR), CultureInfo.InvariantCulture); }
		public short ReadSetting(string setting, short defaultsetting, string pathseperator) { return Convert.ToInt16(ReadAnySetting(setting, defaultsetting, pathseperator), CultureInfo.InvariantCulture); }
		public long ReadSetting(string setting, long defaultsetting) { return Convert.ToInt64(ReadAnySetting(setting, defaultsetting, DEFAULT_SEPERATOR), CultureInfo.InvariantCulture); }
		public long ReadSetting(string setting, long defaultsetting, string pathseperator) { return Convert.ToInt64(ReadAnySetting(setting, defaultsetting, pathseperator), CultureInfo.InvariantCulture); }
		public bool ReadSetting(string setting, bool defaultsetting) { return Convert.ToBoolean(ReadAnySetting(setting, defaultsetting, DEFAULT_SEPERATOR), CultureInfo.InvariantCulture); }
		public bool ReadSetting(string setting, bool defaultsetting, string pathseperator) { return Convert.ToBoolean(ReadAnySetting(setting, defaultsetting, pathseperator), CultureInfo.InvariantCulture); }
		public byte ReadSetting(string setting, byte defaultsetting) { return Convert.ToByte(ReadAnySetting(setting, defaultsetting, DEFAULT_SEPERATOR), CultureInfo.InvariantCulture); }
		public byte ReadSetting(string setting, byte defaultsetting, string pathseperator) { return Convert.ToByte(ReadAnySetting(setting, defaultsetting, pathseperator), CultureInfo.InvariantCulture); }
		public IDictionary ReadSetting(string setting, IDictionary defaultsetting) { return (IDictionary)ReadAnySetting(setting, defaultsetting, DEFAULT_SEPERATOR); }
		public IDictionary ReadSetting(string setting, IDictionary defaultsetting, string pathseperator) { return (IDictionary)ReadAnySetting(setting, defaultsetting, pathseperator); }

		public object ReadSettingObject(string setting, object defaultsetting) { return ReadAnySetting(setting, defaultsetting, DEFAULT_SEPERATOR); }
		
		
		public bool WriteSetting(string setting, object settingvalue) { return WriteSetting(setting, settingvalue, DEFAULT_SEPERATOR); }
		public bool WriteSetting(string setting, object settingvalue, string pathseperator)
		{
			IDictionary cs;
			
			string[] keys = setting.Split(pathseperator.ToCharArray());
			string finalkey = keys[keys.Length - 1];
			
			object item = root;
			
			for(int i = 0; i < (keys.Length - 1); i++)
			{
				if(ValidateKey(keys[i].Trim(), "", -1))
				{
					cs = (IDictionary)item;
					
					if(cs.Contains(keys[i]))
					{
						if(cs[keys[i]] is IDictionary)
						{
							item = cs[keys[i]];
						}
						else
						{
							return false;
						}
					}
					else
					{
						IDictionary ncs;
						if(root is ListDictionary) ncs = new ListDictionary(); else ncs = new Hashtable();
						cs.Add(keys[i], ncs);
						
						item = cs[keys[i]];
					}
				}
				else
				{
					return false;
				}
			}
			
			cs = (IDictionary)item;
			
			if(cs.Contains(finalkey))
			{
				cs[finalkey] = settingvalue;
			}
			else
			{
				cs.Add(finalkey, settingvalue);
			}
			
			return true;
		}
		
		
		public bool DeleteSetting(string setting) { return DeleteSetting(setting, DEFAULT_SEPERATOR); }
		public bool DeleteSetting(string setting, string pathseperator)
		{
			IDictionary cs;
			
			string[] keys = setting.Split(pathseperator.ToCharArray());
			string finalkey = keys[keys.Length - 1];
			
			object item = root;
			
			for(int i = 0; i < (keys.Length - 1); i++)
			{
				if(ValidateKey(keys[i].Trim(), "", -1))
				{
					cs = (IDictionary)item;
					
					if(cs.Contains(keys[i]))
					{
						if(cs[keys[i]] is IDictionary)
						{
							item = cs[keys[i]];
						}
						else
						{
							return false;
						}
					}
					else
					{
						IDictionary ncs;
						if(root is ListDictionary) ncs = new ListDictionary(); else ncs = new Hashtable();
						cs.Add(keys[i], ncs);
						
						item = cs[keys[i]];
					}
				}
				else
				{
					return false;
				}
			}
			
			cs = (IDictionary)item;
			
			if(cs.Contains(finalkey))
			{
				cs.Remove(finalkey);
				
				return true;
			}
			else
			{
				return false;
			}
		}
		
		
		public bool SaveConfiguration(string filename) { return SaveConfiguration(filename, "\r\n", true); }
		public bool SaveConfiguration(string filename, string newline) { return SaveConfiguration(filename, newline, true); }
		public bool SaveConfiguration(string filename, string newline, bool whitespace)
		{
			if(File.Exists(filename)) File.Delete(filename);
			
			FileStream fstream = File.OpenWrite(filename);
			
			string data = OutputConfiguration(newline, whitespace);
			byte[] baData= Encoding.UTF8.GetBytes(data);
			fstream.Write(baData, 0, baData.Length);
			fstream.Flush();
			fstream.Close();
			
			return !cpErrorResult;
		}
		
		
		public string OutputConfiguration() { return OutputConfiguration("\r\n", true); }
		public string OutputConfiguration(string newline) { return OutputConfiguration(newline, true); }
		public string OutputConfiguration(string newline, bool whitespace)
		{
			return OutputStructure(root, 0, newline, whitespace);
		}
		
		
		public bool LoadConfiguration(string filename) { return LoadConfiguration(filename, false); }
		public bool LoadConfiguration(string filename, bool sorted)
		{
			if(!File.Exists(filename))
			{
				throw(new FileNotFoundException("File not found \"" + filename + "\"", filename));
			}
			else
			{
				FileStream fstream = File.OpenRead(filename);
				byte[] fbuffer = new byte[fstream.Length];
				fstream.Read(fbuffer, 0, fbuffer.Length);
				fstream.Close();
				
				string data = Encoding.UTF8.GetString(fbuffer);
				
				return InputConfiguration(filename, data, sorted);
			}
		}
		
		
		public bool InputConfiguration(string data) { return InputConfiguration(data, false); }
		public bool InputConfiguration(string data, bool sorted) { return InputConfiguration("", data, sorted); }
		internal bool InputCompleteConfiguration(string data) { return InputConfiguration("", data, true, true); }
		private bool InputConfiguration(string file, string data, bool sorted, bool complete = false)
		{
			data = data.Replace("\r", "");
			data = data.Replace("\t", "");
			
			ClearError();
			
			if(sorted) root = new ListDictionary(); else root = new Hashtable();
			int pos = 0, line = 1;
			InputStructure(root, ref file, ref data, ref pos, ref line, complete);
			
			return !cpErrorResult;
		}
		
		#endregion
	}
}
