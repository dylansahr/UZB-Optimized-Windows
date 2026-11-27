using System;
using System.Net;
using System.IO;

namespace mxd.GZDBUpdater
{
    public delegate void BytesDownloadedEventHandler(ByteArgs e);

    public class ByteArgs : EventArgs
    {
	    public int Downloaded;
	    public int Total;
    }

    static class Webdata
    {
        public static event BytesDownloadedEventHandler BytesDownloaded;

        public static bool SaveWebFile(string url, string file, string targetFolder)
        {
            try
            {
	            MemoryStream memoryStream = DownloadWebFile(Path.Combine(url, file));
	            if(memoryStream == null) return false;

                byte[] downloadedData = memoryStream.ToArray();

                memoryStream.Close();

                FileStream newFile = new FileStream(targetFolder + file, FileMode.Create);
                newFile.Write(downloadedData, 0, downloadedData.Length);
                newFile.Close();

                return !MainForm.AppClosing;
            }
            catch(Exception e)
            {
				MainForm.ErrorDescription = "Failed to download the update...\n" + e.Message;
                return false;
            }
        }

		public static MemoryStream DownloadWebFile(string url)
		{
			WebRequest webReq = WebRequest.Create(url);
			WebResponse webResponse;
			try
			{
				webResponse = webReq.GetResponse();
			}
			catch(Exception e)
			{
				MainForm.ErrorDescription = "Failed to retrieve remote revision info...\n" + e.Message;
				return null;
			}
			Stream dataStream = webResponse.GetResponseStream();

			byte[] dataBuffer = new byte[1024];

			int dataLength = (int)webResponse.ContentLength;

			ByteArgs byteArgs = new ByteArgs();

			byteArgs.Downloaded = 0;
			byteArgs.Total = dataLength;

			if(BytesDownloaded != null) BytesDownloaded(byteArgs);

			MemoryStream memoryStream = new MemoryStream();
			while(!MainForm.AppClosing)
			{
				int bytesFromStream = dataStream.Read(dataBuffer, 0, dataBuffer.Length);
				if(bytesFromStream == 0)
				{
					byteArgs.Downloaded = dataLength;
					byteArgs.Total = dataLength;
					if(BytesDownloaded != null) BytesDownloaded(byteArgs);

					break;
				}
				else 
				{
					memoryStream.Write(dataBuffer, 0, bytesFromStream);

					byteArgs.Downloaded += bytesFromStream;
					byteArgs.Total = dataLength;
					if(BytesDownloaded != null) BytesDownloaded(byteArgs);
				}
			}

			dataStream.Close();

			memoryStream.Position = 0;
			return (MainForm.AppClosing ? null : memoryStream);
		}
    }
}
