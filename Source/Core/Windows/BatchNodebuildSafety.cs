using System.IO;
using System.Text;

namespace CodeImp.DoomBuilder.Windows
{
	internal static class BatchNodebuildSafety
	{
		private static readonly char[] LineBreaks = { '\r', '\n' };

		internal static byte[] NormalizeUdmfTextmap(Stream stream)
		{
			if(stream == null) return new byte[0];
			stream.Position = 0;
			string text;
			using(StreamReader reader = new StreamReader(stream, Encoding.UTF8, true, 4096, true))
				text = reader.ReadToEnd();
			stream.Position = 0;

			StringBuilder normalized = new StringBuilder(text.Length);
			int start = 0;
			while(start < text.Length)
			{
				int end = text.IndexOfAny(LineBreaks, start);
				if(end < 0) end = text.Length;
				while(start < end && (text[start] == ' ' || text[start] == '\t')) start++;
				normalized.Append(text, start, end - start);
				if(end == text.Length) break;
				normalized.Append('\n');
				start = end + 1;
				if(text[end] == '\r' && start < text.Length && text[start] == '\n') start++;
			}

			return Encoding.UTF8.GetBytes(normalized.ToString());
		}
	}
}
