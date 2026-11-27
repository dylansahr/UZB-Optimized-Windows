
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
using System.Text;
using System.IO;
using CodeImp.DoomBuilder.Compilers;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Data;
using CodeImp.DoomBuilder.Data.Scripting;
using CodeImp.DoomBuilder.Rendering;

#endregion

namespace CodeImp.DoomBuilder.ZDoom
{
	public abstract class ZDTextParser
	{
		#region ================== Constants

		protected static readonly string RELATIVE_PATH_MARKER = ".." + Path.DirectorySeparatorChar;
		protected static readonly string CURRENT_FOLDER_PATH_MARKER = "." + Path.DirectorySeparatorChar;
		protected static readonly string ALT_RELATIVE_PATH_MARKER = ".." + Path.AltDirectorySeparatorChar;
		protected static readonly string ALT_CURRENT_FOLDER_PATH_MARKER = "." + Path.AltDirectorySeparatorChar;

		#endregion

		#region ================== Variables

		protected string whitespace = "\n \t\r\u00A0\0";
		protected string specialtokens = ":{}+-\n;";
		protected bool skipregions;
		protected bool skipeditorcomments;

		protected Stream datastream;
		protected BinaryReader datareader;
		protected string sourcename;
		protected int sourcelumpindex;
		protected DataLocation datalocation;

		private int errorline;
		private string errordesc;
		private string errorsource;
		private string shorterrorsource;
		protected long prevstreamposition;
		private readonly StringBuilder tokenbuffer = new StringBuilder(32);

		protected string textresourcepath;
		protected readonly Dictionary<string, ScriptResource> scriptresources;
		protected readonly HashSet<string> untrackedtextresources;
		#endregion

		#region ================== Properties

		internal Stream DataStream { get { return datastream; } }
		internal BinaryReader DataReader { get { return datareader; } }
		public int ErrorLine { get { return errorline; } }
		public string ErrorDescription { get { return errordesc; } }
		public string ErrorSource { get { return errorsource; } }
		public bool HasError { get { return (errordesc != null); } }
		internal abstract ScriptType ScriptType { get; }
		internal Dictionary<string, ScriptResource> ScriptResources { get { return scriptresources; } }

		#endregion

		#region ================== Constructor / Disposer

		protected ZDTextParser()
		{
			errordesc = null;
			scriptresources = new Dictionary<string, ScriptResource>(StringComparer.OrdinalIgnoreCase);
			untrackedtextresources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			skipregions = true;
		}

		#endregion

		#region ================== Parsing

		public virtual bool Parse(TextResourceData parsedata, bool clearerrors)
		{
			if (clearerrors) ClearError();

			if (parsedata.Stream == null)
			{
				ReportError("Unable to load \"" + parsedata.Filename.Replace("?", "") + "\"");
				return false;
			}

			if (parsedata.Stream.Length == 0)
			{
				if (!string.IsNullOrEmpty(sourcename) && sourcename != parsedata.Filename)
				{
					LogWarning("Include file \"" + parsedata.Filename.Replace("?", "") + "\" is empty");
				}
				else
				{
					sourcename = parsedata.Filename;
					LogWarning("File is empty");
				}
			}

			datastream = parsedata.Stream;
			datareader = new BinaryReader(parsedata.Stream, Encoding.ASCII);
			sourcename = parsedata.Filename;
			sourcelumpindex = parsedata.LumpIndex;
			datalocation = parsedata.SourceLocation;
			datastream.Seek(0, SeekOrigin.Begin);

			return true;
		}

		protected bool AddTextResource(TextResourceData parsedata)
		{
			if (string.IsNullOrEmpty(parsedata.SourceLocation.location))
			{
				if (parsedata.Trackable) throw new NotSupportedException("Trackable TextResource must have a valid path.");
				return true;
			}

			string path = Path.Combine(parsedata.SourceLocation.location, parsedata.Filename + (parsedata.LumpIndex != -1 ? "#" + parsedata.LumpIndex : ""));
			if (scriptresources.ContainsKey(path) || untrackedtextresources.Contains(path))
				return false;

			if (parsedata.Trackable)
			{
				textresourcepath = path;
				ScriptResource res = new ScriptResource(parsedata, this.ScriptType);
				scriptresources.Add(textresourcepath, res);
			}
			else
			{
				untrackedtextresources.Add(path);
				textresourcepath = string.Empty;
			}

			return true;
		}

		protected internal bool IsWhitespace(char c)
		{
			return (whitespace.IndexOf(c) > -1);
		}

		private bool IsSpecialToken(char c)
		{
			return (specialtokens.IndexOf(c) > -1);
		}

		protected internal bool IsSpecialToken(string s)
		{
			if (s.Length > 0) return (specialtokens.IndexOf(s[0]) > -1);
			return false;
		}

		protected internal string StripTokenQuotes(string token)
		{
			return StripQuotes(token);
		}

		internal static string StripQuotes(string token)
		{
			if (!string.IsNullOrEmpty(token) && (token[0] == '"'))
				token = token.Substring(1);

			if (!string.IsNullOrEmpty(token) && (token[token.Length - 1] == '"'))
				token = token.Substring(0, token.Length - 1);

			return token;
		}

		internal bool ReadTextureName(out string name) { return ReadTextureName(out name, TextureNamespace.WALLTEXTURE); }
		internal bool ReadTextureName(out string name, TextureNamespace texturenamespace)
		{
			string token = ReadToken(false);
			name = StripQuotes(token);

			if (!string.IsNullOrEmpty(name)
				&& name.Length > DataManager.CLASIC_IMAGE_NAME_LENGTH
				&& name.Length == token.Length)
			{
				ReportError("Long " + texturenamespace.ToString() + " names must be quoted. See \"" + token + "\"");
				return false;
			}

			return true;
		}
		protected internal bool SkipWhitespace(bool skipnewline)
		{ 
			return SkipWhitespace(skipnewline, false);
		}

		protected internal bool SkipWhitespace(bool skipnewline, bool SOC)
		{
			int offset = skipnewline ? 0 : 1;
			char c;
			prevstreamposition = datastream.Position;
			
			do
			{
				if(datastream.Position == datastream.Length) return false;
				c = (char)datareader.ReadByte();

				if ((!SOC && (c == '/' || c == '-')) || (SOC && (c == '#')))
				{
					if(datastream.Position == datastream.Length) return false;
					char c2 = (char)datareader.ReadByte();
					if(c2 == c)
					{
						if(datastream.Position == datastream.Length) return false;
						char c3 = (char)datareader.ReadByte();
						if(skipeditorcomments || c3 != '$')
						{
							char c4 = c3;
							while((c4 != '\n') && (datastream.Position < datastream.Length)) { c4 = (char)datareader.ReadByte(); }
							
							if (datastream.Position == datastream.Length)
								return true;

							c = c4;
						}
						else
						{
							c = c3;
						}
					}
					else if(c2 == '*')
					{
						char c4, c3 = '\0';
						prevstreamposition = datastream.Position;
						do
						{
							if(datastream.Position == datastream.Length)
							{
								string message = ScriptType + " warning in \"" + sourcename + "\", line " + GetCurrentLineNumber() + ". Block comment is not closed.";
								TextResourceErrorItem error = new TextResourceErrorItem(ErrorType.Warning, ScriptType, datalocation, sourcename, sourcelumpindex, GetCurrentLineNumber(), message);
								General.ErrorLogger.Add(error);
								return false;
							}

							c4 = c3;
							c3 = (char)datareader.ReadByte();
						}
						while((c4 != '*') || (c3 != '/'));
						c = ' ';
					}
					else
					{
						datastream.Seek(-1, SeekOrigin.Current);
					}
				}
				else if(skipregions && c == '#')
				{
					long startpos = datastream.Position - 1;
					string s = ReadToken(false).ToLowerInvariant();
					if(s == "region" || s == "endregion")
					{
						char ch = ' ';
						while((ch != '\n') && (datastream.Position < datastream.Length)) { ch = (char)datareader.ReadByte(); }
						c = ch;
					}
					else
					{
						DataStream.Seek(startpos, SeekOrigin.Begin);
						return true;
					}
				}
			}
			while(whitespace.IndexOf(c, offset) > -1);
			
			datastream.Seek(-1, SeekOrigin.Current);
			return true;
		}
		
		protected internal string ReadToken() { return ReadToken(true, false); }
		protected internal string ReadToken(bool multiline) { return ReadToken(multiline, false); }
		protected internal string ReadToken(bool multiline, bool SOC)
		{
			if(datastream.Position == datastream.Length) return string.Empty;
			
			prevstreamposition = datastream.Position;
			
			StringBuilder token = tokenbuffer.Clear();
			bool quotedstring = false;
			
			char c = (char)datareader.ReadByte();
			while(!IsWhitespace(c) || quotedstring || IsSpecialToken(c))
			{
				if(!multiline && c == '\r')
				{
					datastream.Seek(-1, SeekOrigin.Current);
					return token.ToString();
				}
				
				if(!quotedstring && IsSpecialToken(c))
				{
					if(token.Length == 0)
					{
						token.Append(c);
						break;
					}
					else
					{
						datastream.Seek(-1, SeekOrigin.Current);
						break;
					}
				}
				else
				{
					if(c == '"')
					{
						if(quotedstring) quotedstring = false;
						
						if(token.Length == 0) quotedstring = true;
						
						token.Append(c);

						if(!quotedstring) break;
					}
					else if (!SOC && (c == '/') && !quotedstring)
					{
						if(datastream.Position == datastream.Length) return token.ToString();
						char c2 = (char)datareader.ReadByte();
						if((c2 == '/') || (c2 == '*'))
						{
							datastream.Seek(-2, SeekOrigin.Current);
							break;
						}
						else
						{
							datastream.Seek(-1, SeekOrigin.Current);
							token.Append(c);
						}
					}
					else
					{
						token.Append(c);
					}
				}
				
				if(datastream.Position < datastream.Length)
					c = (char)datareader.Read();
				else
					break;
			}
			
			return token.ToString();
		}

		protected internal string ReadToken(string specialTokens) 
		{
			if(datastream.Position == datastream.Length) return null;

			prevstreamposition = datastream.Position;
			
			string token = "";
			bool quotedstring = false;

			char c = (char)datareader.ReadByte();
			while(!IsWhitespace(c) || quotedstring || specialTokens.IndexOf(c) != -1) 
			{
				if(!quotedstring && specialTokens.IndexOf(c) != -1) 
				{
					if(token.Length == 0) 
					{
						token += c;
						break;
					} 

					datastream.Seek(-1, SeekOrigin.Current);
					break;
				} 
				else 
				{
					if(c == '"') 
					{
						if(quotedstring) quotedstring = false;

						if(token.Length == 0) quotedstring = true;

						token += c;

						if(!quotedstring) break;
					}
					else if((c == '/') && !quotedstring) 
					{
						if(datastream.Position == datastream.Length) return token;
						char c2 = (char)datareader.ReadByte();
						if((c2 == '/') || (c2 == '*')) 
						{
							datastream.Seek(-2, SeekOrigin.Current);
							break;
						} 
						else 
						{
							datastream.Seek(-1, SeekOrigin.Current);
							token += c;
						}
					} 
					else 
					{
						token += c;
					}
				}

				if(datastream.Position < datastream.Length)
					c = (char)datareader.Read();
				else
					break;
			}

			return token;
		}

		protected internal string ReadLine()
		{
			string token = "";

			if(datastream.Position == datastream.Length) return null;

			char c = (char)datareader.ReadByte();
			while(c != '\n')
			{
				token += c;
				
				if(datastream.Position < datastream.Length)
					c = (char)datareader.Read();
				else
					break;
			}

			return token.Trim();
		}

		internal bool NextTokenIs(string expectedtoken) 
		{
			return NextTokenIs(expectedtoken, true);
		}

		internal bool NextTokenIs(string expectedtoken, bool reporterror) 
		{
			if(!SkipWhitespace(true))
			{
				if(reporterror) ReportError("Unexpected end of the structure");
				return false;
			}

			long prevstreamposition = DataStream.Position;

			string token = ReadToken();

			if(string.Compare(token, expectedtoken, true) != 0)
			{
				if(reporterror) ReportError("Expected \"" + expectedtoken + "\", but got \"" + token + "\"");

				DataStream.Seek(prevstreamposition, SeekOrigin.Begin);
				return false;
			}

			return true;
		}

		protected internal bool ReadSignedFloat(ref float value) { return ReadSignedFloat(ReadToken(false), ref value); }
		protected internal bool ReadSignedFloat(string token, ref float value) 
		{
			int sign = 1;
			if(token == "-") 
			{
				sign = -1;
				token = ReadToken(false);
			}

			float val;
			bool success = float.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out val);
			if(success) value = val * sign;
			return success;
		}

		protected internal bool ReadSignedInt(ref int value) { return ReadSignedInt(ReadToken(false), ref value); }
		protected internal bool ReadSignedInt(string token, ref int value) 
		{
			int sign = 1;
			if(token == "-") 
			{
				sign = -1;
				token = ReadToken(false);
			}

			int val;
			bool success = int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out val);
			if(success) value = val * sign;
			return success;
		}

		protected internal bool ReadByte(ref byte value) { return ReadByte(ReadToken(false), ref value); }
		protected internal bool ReadByte(string token, ref byte value)
		{
			if(token == "-") return false;

			int result;
			if(!int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out result) || result < 0 || result > 255)
			{
				return false;
			}

			value = (byte)result;
			return true;
		}

		public static bool GetColorFromString(string name, out PixelColor color)
		{
			name = StripQuotes(name.Replace(" ", ""));

			bool ishtmlcolor = false;
			if(name.StartsWith("#"))
			{
				ishtmlcolor = true;
				name = name.Remove(0, 1);

				if(name.Length == 3)
				{
					name = name[0].ToString() + name[0] + name[1] + name[1] + name[2] + name[2];
				}
				else if(name.Length != 6)
				{
					color = new PixelColor();
					return true;
				}
			}

			int ci;
			if(int.TryParse(name, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ci))
			{
				color = PixelColor.FromInt(ci).WithAlpha(255);
				return true;
			}

			if(!ishtmlcolor && General.Map.Data.KnownColors.ContainsKey(name))
			{
				color = General.Map.Data.KnownColors[name];
				return true;
			}

            color = new PixelColor();
            return false;
		}

		protected void SkipStructure() { SkipStructure(new HashSet<string>()); }
		protected void SkipStructure(HashSet<string> breakat)
		{
			if(breakat.Count > 0) breakat = new HashSet<string>(breakat, StringComparer.OrdinalIgnoreCase);
			
			string token;
			do
			{
				if(!SkipWhitespace(true)) break;
				token = ReadToken();
				if(string.IsNullOrEmpty(token)) break;
				if(breakat.Contains(token))
				{
					DataStream.Seek(-token.Length - 1, SeekOrigin.Current);
					return;
				}
			}
			while(token != "{");
			int scopelevel = 1;
			do
			{
				if(!SkipWhitespace(true)) break;
				token = ReadToken();
				if(string.IsNullOrEmpty(token)) break;
				if(token == "{") scopelevel++;
				if(token == "}") scopelevel--;
			}
			while(scopelevel > 0);
		}
		
		protected internal void ReportError(string message)
		{
			errordesc = message;
			errorline = (datastream != null ? GetCurrentLineNumber() : CompilerError.NO_LINE_NUMBER);
			
			if(ScriptType == ScriptType.ACS && sourcename.StartsWith("?"))
			{
				shorterrorsource = sourcename.Substring(1);
				errorsource = sourcename;
			}
			else
			{
				shorterrorsource = Path.Combine(datalocation.GetDisplayName(), sourcename).Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
				errorsource = Path.Combine(datalocation.location, sourcename);
			}
			
			if(sourcelumpindex != -1)
			{
				errorsource += ":" + sourcelumpindex;
				shorterrorsource += ":" + sourcelumpindex;
			}
		}

		protected internal void LogWarning(string message) { LogWarning(message, CompilerError.NO_LINE_NUMBER); }
		protected internal virtual void LogWarning(string message, int linenumber)
		{
			int errline = (linenumber != CompilerError.NO_LINE_NUMBER 
				? linenumber 
				: (datastream != null ? GetCurrentLineNumber() : CompilerError.NO_LINE_NUMBER));
			string errsource = (ScriptType == ScriptType.ACS && sourcename.StartsWith("?") ? sourcename.Substring(1) : Path.Combine(datalocation.GetDisplayName(), sourcename));
			if(sourcelumpindex != -1) errsource += ":" + sourcelumpindex;

			message = ScriptType + " warning in \"" + errsource
			          + (errline != CompilerError.NO_LINE_NUMBER ? "\", line " + (errline + 1) : "\"") + ". "
			          + message + ".";

			TextResourceErrorItem error = new TextResourceErrorItem(ErrorType.Warning,
				ScriptType, datalocation,
				(sourcename.StartsWith("?") ? sourcename.Substring(1) : sourcename),
				sourcelumpindex, errline, message);

			General.ErrorLogger.Add(error);
		}

		public void LogError()
		{
			string message = ScriptType + " error in \"" + shorterrorsource
			                 + (errorline != CompilerError.NO_LINE_NUMBER ? "\", line " + (errorline + 1) : "\"") + ". "
			                 + errordesc + ".";
			
			TextResourceErrorItem error = new TextResourceErrorItem(ErrorType.Error,
				ScriptType, datalocation,
				(sourcename.StartsWith("?") ? sourcename.Substring(1) : sourcename),
				sourcelumpindex, errorline, message);

			General.ErrorLogger.Add(error);
		}

		protected void ClearError()
		{
			errordesc = null;
			errorsource = null;
			shorterrorsource = null;
			errorline = CompilerError.NO_LINE_NUMBER;
		}

		protected virtual int GetCurrentLineNumber()
		{
			long pos = datastream.Position;
			long finishpos = (prevstreamposition >= 0 ? Math.Min(prevstreamposition, pos) : pos);
			long readpos = 0;
			int linenumber = -1;

			datastream.Seek(0, SeekOrigin.Begin);
			StreamReader textreader = new StreamReader(datastream, Encoding.ASCII);
			while(readpos < finishpos + 1) 
			{
				string line = textreader.ReadLine();
				if(line == null) break;
				readpos += line.Length + 2;
				linenumber++;
			}

			datastream.Seek(pos, SeekOrigin.Begin);

			return Math.Max(linenumber, 0);
		}

		protected string GetRootedPath(string filename, string includefilename)
		{
			filename = filename.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);

			if(Path.IsPathRooted(filename))
			{
				foreach(DataReader reader in General.Map.Data.Containers)
				{
					if(reader is DirectoryReader && filename.StartsWith(reader.Location.location, StringComparison.OrdinalIgnoreCase))
					{
						filename = filename.Substring(reader.Location.location.Length + 1, filename.Length - reader.Location.location.Length - 1);
						break;
					}
				}
			}
			
			string filepath = Path.GetDirectoryName(filename);
			string result = includefilename.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);

			if(result.StartsWith(RELATIVE_PATH_MARKER) && !string.IsNullOrEmpty(filepath))
			{
				string[] parts = filepath.Split(Path.DirectorySeparatorChar);
				int index = parts.Length - 1;
				int pos;

				while((pos = result.LastIndexOf(RELATIVE_PATH_MARKER, StringComparison.Ordinal)) != -1)
				{
					if(index-- < 0)
					{
						ReportError("Unable to construct rooted path from \"" + includefilename + "\"");
						return string.Empty;
					}

					string start = result.Substring(0, pos);
					string end = result.Substring(pos + RELATIVE_PATH_MARKER.Length, result.Length - pos - RELATIVE_PATH_MARKER.Length);
					result = start + end;
				}

				while(index > -1)
				{
					result = parts[index--] + Path.DirectorySeparatorChar + result;
				}
			}
			else
			{
				if(result.StartsWith(CURRENT_FOLDER_PATH_MARKER))
					result = result.TrimStart(CURRENT_FOLDER_PATH_MARKER.ToCharArray());

				if(!string.IsNullOrEmpty(filepath))
					result = Path.Combine(filepath, result);
			}

			return result;
		}

		public bool CheckInvalidPathChars(string path)
		{
			foreach(char c in path)
			{
				int num = c;
				switch(num)
				{
					case 34: case 60: case 62: case 124:
						ReportError("Unsupported character \"" + c + "\" in path \"" + path + "\"");
						return false;

					default:
						if(num >= 32) continue;
						goto case 34;
				}
			}

			return true;
		}

		#endregion
	}
}
