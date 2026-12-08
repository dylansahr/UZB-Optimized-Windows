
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

using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Globalization;
using System.Linq;
using CodeImp.DoomBuilder.IO;

#endregion

namespace CodeImp.DoomBuilder.Data
{
	public sealed class DataLocationList : List<DataLocation>
	{
		#region ================== Constructors

		public DataLocationList()
		{
		}

		public DataLocationList(IEnumerable<DataLocation> list) : base(list)
		{
		}

		internal DataLocationList(Configuration cfg, string path)
		{
			IDictionary resinfo = cfg.ReadSetting(path, new ListDictionary());
			foreach(DictionaryEntry rl in resinfo)
			{
				IDictionary rlinfo = rl.Value as IDictionary;
				if(rlinfo != null)
				{
					DataLocation res = new DataLocation();

					if(rlinfo.Contains("type") && (rlinfo["type"] is int)) res.type = (int)rlinfo["type"];
					if(rlinfo.Contains("location") && (rlinfo["location"] is string)) res.location = (string)rlinfo["location"];
					if(rlinfo.Contains("option1") && (rlinfo["option1"] is int)) res.option1 = General.Int2Bool((int)rlinfo["option1"]);
					if(rlinfo.Contains("option2") && (rlinfo["option2"] is int)) res.option2 = General.Int2Bool((int)rlinfo["option2"]);
					if(rlinfo.Contains("notfortesting") && (rlinfo["notfortesting"] is int)) res.notfortesting = General.Int2Bool((int)rlinfo["notfortesting"]);

					if (rlinfo.Contains("requiredarchives") && rlinfo["requiredarchives"] is string) res.requiredarchives = ((string)rlinfo["requiredarchives"]).Split(',').ToList();
					else res.requiredarchives = null;

					Add(res);
				}
			}
		}
		
		#endregion

		#region ================== Methods

		public static DataLocationList Combined(DataLocationList a, DataLocationList b)
		{
			DataLocationList result = new DataLocationList(a);

			foreach(DataLocation dl in b)
			{
				result.Remove(dl);
				result.Add(dl);
			}

			return result;
		}

		internal void WriteToConfig(Configuration cfg, string path)
		{
			cfg.WriteSetting(path, ToConfig());
		}

		internal IDictionary ToConfig()
		{
			IDictionary resinfo = new ListDictionary();
			for(int i = 0; i < this.Count; i++)
			{
				IDictionary rlinfo = new ListDictionary();
				rlinfo.Add("type", this[i].type);
				rlinfo.Add("location", this[i].location);
				rlinfo.Add("option1", General.Bool2Int(this[i].option1));
				rlinfo.Add("option2", General.Bool2Int(this[i].option2));
				rlinfo.Add("notfortesting", General.Bool2Int(this[i].notfortesting));

				if (this[i].requiredarchives != null) rlinfo.Add("requiredarchives", string.Join(",", this[i].requiredarchives.ToArray()));

				resinfo.Add("resource" + i.ToString(CultureInfo.InvariantCulture), rlinfo);
			}
			
			return resinfo;
		}

		internal bool MatchesResources(DataLocationList other)
		{
			if(Count != other.Count) return false;
			for(int i = 0; i < Count; i++)
			{
				DataLocation first = this[i];
				DataLocation second = other[i];
				if(!first.Equals(second) || first.type != second.type || first.option1 != second.option1
					|| first.option2 != second.option2 || first.notfortesting != second.notfortesting) return false;
			}
			return true;
		}

		public bool IsValid()
		{
			foreach(DataLocation location in this) if(!location.IsValid()) return false;
			return true;
		}
		
		#endregion
	}
}
