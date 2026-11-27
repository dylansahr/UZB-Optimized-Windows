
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
using System.IO;
using System.Text;
using System.Globalization;
using System.Collections.Generic;

#endregion

namespace CodeImp.DoomBuilder.IO
{
	public sealed class UniversalParser
	{
		#region ================== Constants
		
		

		private const int PM_NOTHING = 0;
		private const int PM_ASSIGNMENT = 1;
		private const int PM_NUMBER = 2;
		private const int PM_STRING = 3;
		private const int PM_KEYWORD = 4;
		
		private const string ERROR_KEYMISSING = "Missing key name in assignment or scope.";
		private const string ERROR_KEYCHARACTERS = "Invalid characters in key name.";
		private const string ERROR_VALUEINVALID = "Invalid value in assignment. Missing a previous terminator symbol?";
		private const string ERROR_VALUETOOBIG = "Value too big.";
		private const string ERROR_KEYWITHOUTVALUE = "Key has no value assigned.";
		private const string ERROR_KEYWORDUNKNOWN = "Unknown keyword in assignment. Missing a previous terminator symbol?";
		
		#endregion
		
		#region ================== Variables
		
		private int cpErrorResult;
		private string cpErrorDescription = "";
		private int cpErrorLine;

		private List<string> warnings = new List<string>();
		
		private UniversalCollection root;

		private const string newline = "\n";
		private StringBuilder key;
		private StringBuilder val;

		private bool strictchecking = true;
		
		#endregion
		
		#region ================== Properties
		
		public int ErrorResult { get { return cpErrorResult; } }
		public string ErrorDescription { get { return cpErrorDescription; } }
		public int ErrorLine { get { return cpErrorLine; } }
		public UniversalCollection Root { get { return root; } }
		public bool StrictChecking { get { return strictchecking; } set { strictchecking = value; } }
		public bool HasWarnings { get { return warnings.Count != 0; } }
		public List<string> Warnings { get { return warnings; } }
		
		#endregion
		
		#region ================== Constructor / Destructor
		
		public UniversalParser()
		{
			NewConfiguration();
			
			GC.SuppressFinalize(this);
		}
		
		public UniversalParser(string filename)
		{
			LoadConfiguration(filename);

			GC.SuppressFinalize(this);
		}
		
		#endregion
		
		#region ================== Private Methods

		private static string EscapedString(string str)
		{
			str = str.Replace("\\", "\\\\");
			str = str.Replace(newline, "\\n");
			str = str.Replace("\r", "\\r");
			str = str.Replace("\t", "\\t");
			str = str.Replace("\"", "\\\"");
			
			return str;
		}
		
		
		private void RaiseError(int line, string description)
		{
			cpErrorResult = 1;
			cpErrorDescription = description;
			cpErrorLine = line + 1;
		}
		
		
		private bool ValidateKey(string key, int errorline)
		{
			if(key.Length == 0)
			{
				if(errorline > -1) RaiseError(errorline, ERROR_KEYMISSING);
				return false;
			}

			if(strictchecking) 
			{
				foreach(char c in key)
				{
					if((c < 'a' || c > 'z') && (c < '0' || c > '9') && c != '_')
					{
						if(errorline > -1) RaiseError(errorline, ERROR_KEYCHARACTERS);
						return false;
					}
				}
			}
			
			return true;
		}
		
		
		private UniversalCollection InputStructure(ref string[] data, ref int pos, ref int line, bool topLevel, string retainedblock = null)
		{
			int pm = PM_NOTHING;
			string fieldname = string.Empty;
			key.Remove(0, key.Length);
			val.Remove(0, val.Length);
			bool escape = false;
			bool endofstruct = false;
			UniversalCollection cs = new UniversalCollection();
			
			while((cpErrorResult == 0) && (endofstruct == false) && line < data.Length)
			{
				if (pos > data[line].Length - 1) 
				{
					pos = 0;
					line++;

					if (line == data.Length)
						break;

					if(string.IsNullOrEmpty(data[line])) continue;
				}

				char c = data[line][pos];
				
				if(pm == PM_NOTHING)
				{
					switch(c)
					{
						case '{':
							string s = key.ToString().Trim().ToLowerInvariant();
							if(ValidateKey(s, line))
							{
								pos++;
								
								if(retainedblock != null && s != retainedblock)
									SkipStructure(data, ref pos, ref line);
								else
									cs.Add(new UniversalEntry(s, InputStructure(ref data, ref pos, ref line, false)));
								
								pos--;
								
								key.Remove(0, key.Length);
							}
							
							break;
							
						case '}':
							endofstruct = true;
							
							break;
							
						case '=':
							fieldname = key.ToString().Trim().ToLowerInvariant();
							if(ValidateKey(fieldname, line))
							{
								pm = PM_ASSIGNMENT;
							}
							
							break;
							
						case ';':
							
							if(ValidateKey(key.ToString().Trim().ToLowerInvariant(), line))
							{
								RaiseError(line, ERROR_KEYWITHOUTVALUE);
							}
							
							break;
							
						case '\n':
							line++;
							pos = -1;
							
							key.Append(" ");
							
							break;
							
						case '\\':
						case '/':
							if(data[line].Substring(pos, 2) == "//")
							{
								pos = data[line].Length - 1;
							}
							else if(data[line].Substring(pos, 2) == "/*")
							{
								int np = data[line].IndexOf("*/", pos);
								if(np > -1)
								{
									pos = np + 1;
								}
								else
								{
									line++;
									while((np = data[line].IndexOf("*/", 0)) == -1) 
									{
										if(line == data.Length - 1) break;
										line++;
									}

									if(np > -1) 
									{
										pos = np + 1;
									}
								}
							}
							
							break;
							
						default:
							if(pos != -1) key.Append(c);

							break;
					}
				}
				else if(pm == PM_ASSIGNMENT)
				{
					if(c == '\"')
					{
						pm = PM_STRING;
					}
					else if(Configuration.NUMBERS2.IndexOf(c) > -1)
					{
						pm = PM_NUMBER;
						
						pos--;
					}
					else if(c == '\n')
					{
						line++;
					}
					else if(c == ';')
					{
						pm = PM_NOTHING;
						
						key.Remove(0, key.Length);
						val.Remove(0, val.Length);
					}
					else if((c != ' ') && (c != '\t'))
					{
						pm = PM_KEYWORD;
						
						pos--;
					}
				}
				else if(pm == PM_NUMBER)
				{
					if(c == ';')
					{
						string s = val.ToString();
						if((s.Length > 2) && s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
						{
							try
							{
								int ival = Convert.ToInt32(s.Substring(2).Trim(), 16);

								UniversalEntry entry = new UniversalEntry(fieldname, ival);
								cs.Add(entry);
							}
							catch(OverflowException)
							{
								try
								{
									long lval = Convert.ToInt64(s.Substring(2).Trim(), 16);

									UniversalEntry entry = new UniversalEntry(fieldname, lval);
									cs.Add(entry);
								}
								catch(OverflowException)
								{
									RaiseError(line, ERROR_VALUETOOBIG);
								}
								catch(FormatException)
								{
									RaiseError(line, ERROR_VALUEINVALID + "\n\nUnrecognized token: \"" + s.Trim() + "\"");
								}
							}
							catch(FormatException)
							{
								RaiseError(line, ERROR_VALUEINVALID + "\n\nUnrecognized token: \"" + s.Trim() + "\"");
							}
						}
						else if(s.IndexOf('.') > -1 || s.IndexOf("e-", StringComparison.OrdinalIgnoreCase) >= 0)
						{
							double fval = 0;
							
							try { fval = Convert.ToDouble(s.Trim(), CultureInfo.InvariantCulture); }
							catch(FormatException)
							{ 
								RaiseError(line, ERROR_VALUEINVALID + "\n\nUnrecognized token: \"" + s.Trim() + "\"");
							}
							
							UniversalEntry entry = new UniversalEntry(fieldname, fval);
							cs.Add(entry);
						}
						else
						{
							try
							{
								int ival = Convert.ToInt32(s.Trim(), CultureInfo.InvariantCulture);
								
								UniversalEntry entry = new UniversalEntry(fieldname, ival);
								cs.Add(entry);
							}
							catch(OverflowException)
							{
								try
								{
									long lval = Convert.ToInt64(s.Trim(), CultureInfo.InvariantCulture);
									
									UniversalEntry entry = new UniversalEntry(fieldname, lval);
									cs.Add(entry);
								}
								catch(OverflowException)
								{
									RaiseError(line, ERROR_VALUETOOBIG);
								}
								catch(FormatException)
								{ 
									RaiseError(line, ERROR_VALUEINVALID + "\n\nUnrecognized token: \"" + s.Trim() + "\"");
								}
							}
							catch(FormatException)
							{ 
								RaiseError(line, ERROR_VALUEINVALID + "\n\nUnrecognized token: \"" + s.Trim() + "\"");
							}
						}
						
						key.Remove(0, key.Length);
						val.Remove(0, val.Length);
						
						pm = PM_NOTHING;
					}
					else if(c == '\n')
					{
						line++;
						pos = -1;
					}
					else
					{
						val.Append(c);
					}
				}
				else if(pm == PM_STRING)
				{
					if(escape)
					{
						switch(c)
						{
							case '\\': val.Append('\\'); break;
							case 'n': val.Append(newline); break;
							case '\"': val.Append('\"'); break;
							case 'r': val.Append('\r'); break;
							case 't': val.Append('\t'); break;
							default:
								if(Configuration.NUMBERS.IndexOf(c) > -1)
								{
									int vv = 0;
									char vc = '0';
									
									string v = data[line].Substring(pos, 3);
									try { vv = Convert.ToInt32(v.Trim(), CultureInfo.InvariantCulture); }
									catch(FormatException)
									{ 
										RaiseError(line, ERROR_VALUEINVALID + "\n\nUnrecognized token: \"" + v.Trim() + "\"");
									}
									
									try { vc = Convert.ToChar(vv, CultureInfo.InvariantCulture); }
									catch(FormatException)
									{ 
										RaiseError(line, ERROR_VALUEINVALID + "\n\nUnrecognized token: \"" + v.Trim() + "\"");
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
						if(c == '\\')
						{
							escape = true;
						}
						else if(c == '\"')
						{
							UniversalEntry entry = new UniversalEntry(fieldname, val.ToString());
							cs.Add(entry);
							
							pm = PM_ASSIGNMENT;

							fieldname = string.Empty;
							key.Remove(0, key.Length);
							val.Remove(0, val.Length);
						}
						else if(c == '\n')
						{
							line++;
							pos = -1;
						}
						else
						{
							val.Append(c);
						}
					}
				}
				else if(pm == PM_KEYWORD)
				{
					if(c == ';')
					{
						switch(val.ToString().Trim().ToLowerInvariant())
						{
							case "true":
								UniversalEntry t = new UniversalEntry(fieldname, true);
								cs.Add(t);
								break;
								
							case "false":
								UniversalEntry f = new UniversalEntry(fieldname, false);
								cs.Add(f);
								break;

                            case "nan":
                                UniversalEntry nan = new UniversalEntry(fieldname, double.NaN);
								warnings.Add("UDMF map data line " + (line+1) + ": value of field " + fieldname + " has a value of NaN (not a number). Field is being dropped permanently.");
                                break;

                            default:
								RaiseError(line, ERROR_KEYWORDUNKNOWN + "\n\nUnrecognized token: \"" + val.ToString().Trim() + "\"");
								break;
						}
						
						pm = PM_NOTHING;
						
						key.Remove(0, key.Length);
						val.Remove(0, val.Length);
					}
					else if(c == '\n')
					{
						line++;
						pos = -1;
					}
					else
					{
						val.Append(c);
					}
				}
				
				pos++;
			}
			
			return cs;
		}
		
		
		private string OutputStructure(UniversalCollection cs, int level, string newline, bool whitespace)
		{
			StringBuilder db = new StringBuilder();
			using(StringWriter writer = new StringWriter(db, CultureInfo.InvariantCulture))
				OutputStructure(cs, level, newline, whitespace, writer);
			return db.ToString();
		}

		private void OutputStructure(UniversalCollection cs, int level, string newline, bool whitespace, TextWriter writer, bool compact = false)
		{
			string leveltabs = "";
			string spacing = "";
			
			if(cs.Count > 0)
			{
				if(whitespace)
				{
					leveltabs = new string('\t', level);
					spacing = " ";
				}
				
				for(int i = 0; i < cs.Count; i++)
				{
					if(cs[i].Value is UniversalCollection)
					{
						UniversalCollection c = (UniversalCollection)cs[i].Value;
						
						if(whitespace) { writer.Write(leveltabs); writer.Write(newline); }
						writer.Write(leveltabs); writer.Write(cs[i].Key);
						if(!compact && !string.IsNullOrEmpty(c.Comment))
						{
							if(whitespace) writer.Write("\t");
							writer.Write("// "); writer.Write(c.Comment);
						}
						if(!compact) writer.Write(newline);
						writer.Write(leveltabs); writer.Write("{");
						if(!compact) writer.Write(newline);
						OutputStructure(c, level + 1, compact ? string.Empty : newline, whitespace, writer, compact);
						writer.Write(leveltabs); writer.Write("}"); writer.Write(newline);
					}
					else if(cs[i].Value is bool)
					{
						writer.Write(leveltabs); writer.Write(cs[i].Key); writer.Write(spacing); writer.Write("="); writer.Write(spacing);
						writer.Write((bool)cs[i].Value ? "true;" : "false;"); writer.Write(newline);
					}
					else if(cs[i].Value is float)
					{
						float f = (float)cs[i].Value;
						writer.Write(leveltabs); writer.Write(cs[i].Key); writer.Write(spacing); writer.Write("=");
						writer.Write(spacing); writer.Write(f.ToString("0.000", CultureInfo.InvariantCulture)); writer.Write(";"); writer.Write(newline);
					}
					else if(cs[i].Value is double)
					{
						double d = (double)cs[i].Value;
						writer.Write(leveltabs); writer.Write(cs[i].Key); writer.Write(spacing); writer.Write("=");
						writer.Write(spacing); writer.Write(d.ToString("0.0##############", CultureInfo.InvariantCulture)); writer.Write(";"); writer.Write(newline);
					}
					else if(cs[i].Value.GetType().IsPrimitive)
					{
						writer.Write(leveltabs); writer.Write(cs[i].Key); writer.Write(spacing); writer.Write("=");
						writer.Write(spacing); writer.Write(String.Format(CultureInfo.InvariantCulture, "{0}", cs[i].Value)); writer.Write(";"); writer.Write(newline);
					}
					else
					{
						writer.Write(leveltabs); writer.Write(cs[i].Key); writer.Write(spacing); writer.Write("=");
						writer.Write(spacing); writer.Write("\""); writer.Write(EscapedString(cs[i].Value.ToString())); writer.Write("\";"); writer.Write(newline);
					}
				}
			}
			
		}
		
		#endregion
		
		#region ================== Public Methods
		
		public void ClearError()
		{
			cpErrorResult = 0;
			cpErrorDescription = "";
			cpErrorLine = 0;
		}
		
		
		public void NewConfiguration()
		{
			root = new UniversalCollection();
		}
		
		
		public bool SaveConfiguration(string filename) { return SaveConfiguration(filename, "\r\n", true); }
		public bool SaveConfiguration(string filename, string newline) { return SaveConfiguration(filename, newline, true); }
		public bool SaveConfiguration(string filename, string newline, bool whitespace)
		{
			if(File.Exists(filename)) File.Delete(filename);
			
			FileStream fstream = File.OpenWrite(filename);
			
			string data = OutputConfiguration(newline, whitespace);
			byte[] baData= Encoding.ASCII.GetBytes(data);
			fstream.Write(baData, 0, baData.Length);
			fstream.Flush();
			fstream.Close();
			
			return cpErrorResult == 0;
		}
		
		
		public string OutputConfiguration() { return OutputConfiguration("\r\n", true); }
		public string OutputConfiguration(string newline) { return OutputConfiguration(newline, true); }
		public string OutputConfiguration(string newline, bool whitespace)
		{
			return OutputStructure(root, 0, newline, whitespace);
		}

		internal void WriteConfiguration(TextWriter writer, string newline, bool whitespace)
		{
			if(writer == null) throw new ArgumentNullException("writer");
			OutputStructure(root, 0, newline, whitespace, writer);
		}

		internal void WriteCompactConfiguration(TextWriter writer)
		{
			OutputStructure(root, 0, "\n", false, writer, true);
		}
		
		
		public bool LoadConfiguration(string filename)
		{
			if(!File.Exists(filename))
			{
				throw(new FileNotFoundException("File not found \"" + filename + "\"", filename));
			}
			else
			{
				List<string> data = new List<string>(100);
				using(FileStream stream = File.OpenRead(filename)) 
				{
					StreamReader reader = new StreamReader(stream, Encoding.ASCII);
					
					while(!reader.EndOfStream) 
					{
						string line = reader.ReadLine();
						if(string.IsNullOrEmpty(line)) continue;
						data.Add(line);
					}
				}

				return InputConfiguration(data.ToArray());
			}
		}
		
		
		public bool InputConfiguration(string[] data)
		{
			return InputConfiguration(data, null);
		}

		internal bool InputConfiguration(string[] data, string retainedblock)
		{
			ClearError();
			
			int pos = 0;
			int line = 0;
			key = new StringBuilder(16);
			val = new StringBuilder(16);
			root = InputStructure(ref data, ref pos, ref line, true, retainedblock);
			
			return (cpErrorResult == 0);
		}

		private void SkipStructure(string[] data, ref int pos, ref int line)
		{
			int depth = 1;
			bool quoted = false;
			bool comment = false;
			for(; line < data.Length; line++, pos = 0)
			{
				string text = data[line];
				for(; pos < text.Length; pos++)
				{
					char c = text[pos];
					if(comment)
					{
						int end = text.IndexOf("*/", pos, StringComparison.Ordinal);
						if(end < 0) break;
						pos = end + 1;
						comment = false;
					}
					else if(quoted)
					{
						if(c == '\\') pos++;
						else if(c == '"') quoted = false;
					}
					else if(c == '/' && pos + 1 < text.Length && text[pos + 1] == '/')
					{
						break;
					}
					else if(c == '/' && pos + 1 < text.Length && text[pos + 1] == '*')
					{
						comment = true;
						pos++;
					}
					else if(c == '"') quoted = true;
					else if(c == '{') depth++;
					else if(c == '}' && --depth == 0)
					{
						pos++;
						return;
					}
				}
			}
			RaiseError(line, "Missing closing brace in TEXTMAP.");
		}
		
		#endregion
	}
}
