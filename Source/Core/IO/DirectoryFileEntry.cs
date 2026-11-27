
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

using System.IO;

#endregion

namespace CodeImp.DoomBuilder.IO
{
	internal struct DirectoryFileEntry
	{
		public string filename;
		public string filetitle;
		public string extension;
		public string path;
		public string filepathname;
		public string filepathtitle;

		public DirectoryFileEntry(string fullname, string frompath)
		{
			filename = Path.GetFileName(fullname);
			filetitle = Path.GetFileNameWithoutExtension(fullname);
			extension = Path.GetExtension(fullname);
			if(extension.Length > 1)
				extension = extension.Substring(1);
			else
				extension = "";
			path = Path.GetDirectoryName(fullname);
			if(path.Length > (frompath.Length + 1))
				path = path.Substring(frompath.Length + 1) + Path.DirectorySeparatorChar;
			else
				path = "";
			filepathname = Path.Combine(path, filename);
			filepathtitle = Path.Combine(path, filetitle);

			filename = filename.ToLowerInvariant();
			filetitle = filetitle.ToLowerInvariant();
			extension = extension.ToLowerInvariant();
			path = path.ToLowerInvariant();
		}

		public DirectoryFileEntry(string fullname)
		{
			filename = Path.GetFileName(fullname);
			filetitle = Path.GetFileNameWithoutExtension(fullname);
			extension = Path.GetExtension(fullname);
			if(extension.Length > 1)
				extension = extension.Substring(1);
			else
				extension = "";
			path = Path.GetDirectoryName(fullname);
			if(!string.IsNullOrEmpty(path)) path += Path.DirectorySeparatorChar;
			filepathname = Path.Combine(path, filename);
			filepathtitle = Path.Combine(path, filetitle);

			filename = filename.ToLowerInvariant();
			filetitle = filetitle.ToLowerInvariant();
			extension = extension.ToLowerInvariant();
			path = path.ToLowerInvariant();
		}
	}
}
