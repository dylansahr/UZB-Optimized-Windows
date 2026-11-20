using System.Text;
using CodeImp.DoomBuilder.Windows;

namespace Builder.Tests
{
	public class BatchNodebuildSafetyTests
	{
		private static byte[] Normalize(string text)
		{
			using MemoryStream stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
			return BatchNodebuildSafety.NormalizeUdmfTextmap(stream);
		}

		[Fact]
		public void UdmfSafetyIgnoresOnlyLeadingIndentationAndLineEndings()
		{
			const string before = "namespace = \"srb2\";\r\nthing\r\n{\r\n\tid = 0;\r\n\tx = 64.0;\r\n}\r\n";
			const string after = "namespace = \"srb2\";\nthing\n{\n  id = 0;\n x = 64.0;\n}\n";

			Assert.Equal(Normalize(before), Normalize(after));
		}

		[Fact]
		public void UdmfSafetyStillRejectsAValueChange()
		{
			const string before = "thing\n{\n\tid = 0;\n}\n";
			const string after = "thing\n{\nid = 1;\n}\n";

			Assert.NotEqual(Normalize(before), Normalize(after));
		}
	}
}
