using System.IO;
using System.Text;

namespace CodeImp.DoomBuilder.Windows
{
	internal static class BatchNodebuildSafety
	{
		// ZDBSP's UDMF -c pass normalizes the indentation of generated id fields even
		// when it changes no map data. Compare selected TEXTMAP lumps after removing
		// leading indentation only, so that harmless rewrite is accepted while names,
		// values, comments, ordering, trailing text, and every non-TEXTMAP lump remain
		// protected byte-for-byte.
		internal static byte[] NormalizeUdmfTextmap(Stream stream)
		{
			if(stream == null) return new byte[0];
			stream.Position = 0;
			string text;
			using(StreamReader reader = new StreamReader(stream, Encoding.UTF8, true, 4096, true))
				text = reader.ReadToEnd();
			stream.Position = 0;

			text = text.Replace("\r\n", "\n").Replace('\r', '\n');
			string[] lines = text.Split('\n');
			StringBuilder normalized = new StringBuilder(text.Length);
			for(int i = 0; i < lines.Length; i++)
			{
				normalized.Append(lines[i].TrimStart(' ', '\t'));
				if(i + 1 < lines.Length) normalized.Append('\n');
			}

			return Encoding.UTF8.GetBytes(normalized.ToString());
		}
	}
}
