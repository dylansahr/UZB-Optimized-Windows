using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace CodeImp.DoomBuilder
{
	public static class SHA256Hash
	{
		private static SHA256 hasher = SHA256.Create();

		public static string Get(Stream stream)
		{
			stream.Position = 0;

			byte[] data = hasher.ComputeHash(stream);

			stream.Position = 0;

			StringBuilder hash = new StringBuilder();

			for (int i = 0; i < data.Length; i++) hash.Append(data[i].ToString("x2"));

			return hash.ToString();
		}

		/// <summary>
		/// Computes the SHA256 hash of a string.
		/// </summary>
		/// <param name="input">The string to compute the SHA256 hash of</param>
		/// <returns>The SHA256 hash as a string</returns>
		public static string Get(string input)
		{
			byte[] bytes = hasher.ComputeHash(Encoding.ASCII.GetBytes(input));
			return string.Concat(Array.ConvertAll(bytes, x => x.ToString("x2")));
		}
	}
}

