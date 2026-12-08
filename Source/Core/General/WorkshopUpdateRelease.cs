using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace CodeImp.DoomBuilder
{
	internal sealed class WorkshopUpdateRelease
	{
		internal const string InstallerName = "Ultimate Zone Builder Installer.exe";
		internal static readonly Uri Page = new Uri("https://srb2workshop.org/resources/fixed-ultimate-zone-builder.675/");

		private const int MaxPageSize = 1024 * 1024;
		private const long MaxInstallerSize = 512L * 1024 * 1024;
		internal static readonly Uri InstallerUrl = new Uri(Page, "download");
		private static readonly Regex HistoryRow = new Regex(
			@"<tr\b[^>]*>\s*<td\b[^>]*>\s*[vV]?(?<version>\d+(?:\.\d+){1,3})(?:\s+Preview\s+(?<preview>\d+))?\s*</td>(?:(?!</tr>).)*?href\s*=\s*""/resources/fixed-ultimate-zone-builder\.675/version/(?<id>\d+)/download""",
			RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline, TimeSpan.FromSeconds(1));
		private static readonly Regex StructuredData = new Regex(
			@"<script\b[^>]*\btype\s*=\s*(?:""application/ld\+json""|'application/ld\+json')[^>]*>(?<json>.*?)</script\s*>",
			RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline, TimeSpan.FromSeconds(1));

		internal Version Version { get; }

		private WorkshopUpdateRelease(Version version)
		{
			Version = version;
		}

		internal static HttpClient CreateClient()
		{
			var client = new HttpClient(new HttpClientHandler
			{
				AllowAutoRedirect = false,
				UseCookies = false,
				AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
			});
			client.DefaultRequestHeaders.UserAgent.ParseAdd("UZB-Optimized-Windows");
			client.DefaultRequestHeaders.CacheControl = new CacheControlHeaderValue { NoCache = true };
			return client;
		}

		internal static async Task<WorkshopUpdateRelease> CheckAsync(HttpClient client, Version installed, CancellationToken cancel)
		{
			using(HttpResponseMessage response = await client.GetAsync(Page, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false))
			{
				response.EnsureSuccessStatusCode();
				if(response.Content.Headers.ContentType?.MediaType != "text/html")
					throw new InvalidDataException("SRB2 Workshop did not return the UZB release page.");

				using(var bytes = new MemoryStream())
				{
					await ReadContentAsync(response.Content, bytes, MaxPageSize, cancel).ConfigureAwait(false);
					bytes.Position = 0;
					using(var reader = new StreamReader(bytes))
					{
						Version version = ReadPublishedVersion(reader.ReadToEnd());
						return ComparePublishedVersion(version, installed) > 0 ? new WorkshopUpdateRelease(version) : null;
					}
				}
			}
		}

		private static Version ReadPublishedVersion(string html)
		{
			var serializer = new DataContractJsonSerializer(typeof(ResourceMetadata));
			foreach(Match match in StructuredData.Matches(html))
			{
				ResourceMetadata resource;
				using(var data = new MemoryStream(Encoding.UTF8.GetBytes(match.Groups["json"].Value)))
				{
					try { resource = (ResourceMetadata)serializer.ReadObject(data); }
					catch(SerializationException) { continue; }
				}
				if(resource == null || !Uri.TryCreate(resource.Id, UriKind.Absolute, out Uri page) || page != Page)
					continue;

				string number = resource.Version?.Trim();
				if(string.IsNullOrEmpty(number)) break;
				if(number.StartsWith("v", StringComparison.OrdinalIgnoreCase)) number = number.Substring(1);
				if(Version.TryParse(number, out Version version))
					return version.Build < 0 ? new Version(version.Major, version.Minor, 0) : version;
				break;
			}
			throw new InvalidDataException("The UZB version could not be read from SRB2 Workshop.");
		}

		private static int ComparePublishedVersion(Version published, Version installed)
		{
			if(published.Revision < 0)
				installed = new Version(installed.Major, installed.Minor, Math.Max(0, installed.Build));
			return published.CompareTo(installed);
		}

		internal async Task<string> DownloadAsync(HttpClient client, string path, Version installed, CancellationToken cancel)
		{
			using(var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true))
				await DownloadInstallerAsync(client, InstallerUrl, output, cancel).ConfigureAwait(false);
			return GetVerifiedChecksum(path, installed);
		}

		internal static async Task DownloadInstallerAsync(HttpClient client, Uri source, Stream output, CancellationToken cancel)
		{
			using(HttpResponseMessage response = await client.GetAsync(source, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false))
			{
				if(response.StatusCode != HttpStatusCode.OK)
					throw new IOException("The UZB installer could not be downloaded directly from SRB2 Workshop.");

				var attachment = response.Content.Headers.ContentDisposition;
				string name = (attachment?.FileNameStar ?? attachment?.FileName)?.Trim('"');
				if(!string.Equals(attachment?.DispositionType, "attachment", StringComparison.OrdinalIgnoreCase)
					|| !string.Equals(name, InstallerName, StringComparison.OrdinalIgnoreCase))
					throw new InvalidDataException("The Workshop download is not the UZB Windows installer.");

				await ReadContentAsync(response.Content, output, MaxInstallerSize, cancel).ConfigureAwait(false);
				if(response.Content.Headers.ContentLength is long size && output.Length != size)
					throw new InvalidDataException("The UZB installer download is incomplete.");
			}
		}

		internal static async Task<List<Uri>> FindRepairInstallersAsync(HttpClient client, Version version, int preview,
			CancellationToken cancel)
		{
			var result = new List<Uri>();
			using(HttpResponseMessage response = await client.GetAsync(new Uri(Page, "history"),
				HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false))
			{
				if(response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentType?.MediaType != "text/html")
					return result;
				using(var bytes = new MemoryStream())
				{
					await ReadContentAsync(response.Content, bytes, MaxPageSize, cancel).ConfigureAwait(false);
					string history = Encoding.UTF8.GetString(bytes.GetBuffer(), 0, (int)bytes.Length);
					foreach(Match row in HistoryRow.Matches(history))
					{
						if(!Version.TryParse(row.Groups["version"].Value, out Version listed) || listed.Major != version.Major ||
							listed.Minor != version.Minor || Math.Max(0, listed.Build) != version.Build ||
							(listed.Revision >= 0 && listed.Revision != version.Revision)) continue;
						if(row.Groups["preview"].Success && row.Groups["preview"].Value != preview.ToString(System.Globalization.CultureInfo.InvariantCulture))
							continue;
						result.Add(new Uri(Page, "version/" + row.Groups["id"].Value + "/download"));
						if(result.Count == 4) break;
					}
				}
			}
			return result;
		}

		internal string GetVerifiedChecksum(string path, Version installed)
		{
			using(var input = File.OpenRead(path))
			{
				if(input.Length > MaxInstallerSize || input.ReadByte() != 'M' || input.ReadByte() != 'Z')
					throw new InvalidDataException("The Workshop download is not a Windows executable.");

				var info = FileVersionInfo.GetVersionInfo(path);
				var actual = new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart, info.FilePrivatePart);
				if(info.ProductName?.Trim() != "Ultimate Zone Builder Optimized"
					|| info.FileDescription?.Trim() != "Ultimate Zone Builder Optimized installer"
					|| ComparePublishedVersion(Version, actual) != 0 || ComparePublishedVersion(Version, installed) <= 0)
					throw new InvalidDataException("The installer version does not match the UZB Workshop release.");

				input.Position = 0;
				using(var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(input));
			}
		}

		private static async Task ReadContentAsync(HttpContent content, Stream destination, long limit, CancellationToken cancel)
		{
			if(content.Headers.ContentLength > limit) throw new IOException("The update response is larger than expected.");
			using(Stream source = await content.ReadAsStreamAsync().ConfigureAwait(false))
			{
				byte[] buffer = new byte[65536];
				int count;
				while((count = await source.ReadAsync(buffer, 0, buffer.Length, cancel).ConfigureAwait(false)) > 0)
				{
					if(destination.Length + count > limit) throw new IOException("The update response is larger than expected.");
					await destination.WriteAsync(buffer, 0, count, cancel).ConfigureAwait(false);
				}
			}
		}

		[DataContract]
		private sealed class ResourceMetadata
		{
			[DataMember(Name = "@id")] internal string Id { get; set; }
			[DataMember(Name = "version")] internal string Version { get; set; }
		}
	}
}
