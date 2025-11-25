using DahuaNVR.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using static DahuaNVR.DTO.Videos;

namespace DahuaNVR.Services
{
    public class DahuaNvrServices
    {
        private const string RECORD_SEARCH = "/cgi-bin/mediaFileFind.cgi";
        private const string DEVICE_INFO = "/cgi-bin/magicBox.cgi?action=getSystemInfo";
        private const string FIRMWARE_INFO = "/cgi-bin/magicBox.cgi?action=getSoftwareVersion";
        private const string CHANNEL_TITLE = "/cgi-bin/configManager.cgi?action=getConfig&name=ChannelTitle";
        private const string ENCODE_INFO = "/cgi-bin/configManager.cgi?action=getConfig&name=Encode[0]";
         
        private readonly string _ip;
        private readonly string _user;
        private readonly string _password;

        public DahuaNvrServices(string ip, string user, string password)
        {
            _ip = ip;
            _user = user;
            _password = password;
             
        }
        private async Task<string> SendDigestRequestAsync(string path)
        {
            var client = new HttpClient();
            var requestUri = $"http://{_ip}{path}";

            // 1️⃣ Primer request para obtener el challenge
            var firstResponse = await client.GetAsync(requestUri);
            if (firstResponse.StatusCode != HttpStatusCode.Unauthorized)
            {
                return await firstResponse.Content.ReadAsStringAsync();
            }

            var wwwAuthHeader = firstResponse.Headers.WwwAuthenticate.FirstOrDefault()?.ToString();
            if (string.IsNullOrEmpty(wwwAuthHeader) || !wwwAuthHeader.StartsWith("Digest", StringComparison.OrdinalIgnoreCase))
            {
                return string.Empty;
            }

            // 2️⃣ Generar header Digest
            var digestHeader = DigestAuthHelper.CreateDigestAuthHeaderDahua("GET", path, _user, _password, wwwAuthHeader);

            // 3️⃣ Enviar request con credenciales Digest
            var secondRequest = new HttpRequestMessage(HttpMethod.Get, requestUri);
            secondRequest.Headers.Authorization = digestHeader;

            var finalResponse = await client.SendAsync(secondRequest);
            return await finalResponse.Content.ReadAsStringAsync();
        }
        private static string GetValue(string response, string key)
        {
            var lines = response.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            foreach (var line in lines)
            {
                var parts = line.Split('=', 2);
                if (parts.Length == 2 && parts[0].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                    return parts[1].Trim().Trim('"');
            }
            return string.Empty;
        } 

        // ---------------------------------------------------------------------
        // LOGIN / DEVICE INFO
        // ---------------------------------------------------------------------

        public async Task<bool> Login()
        {
            var response = await SendDigestRequestAsync(DEVICE_INFO);
            return !string.IsNullOrWhiteSpace(response);
        }

        public async Task<string> GetDeviceInfo()
        {
            return await SendDigestRequestAsync(DEVICE_INFO);
        }

        public async Task<string> GetFirmwareInfo()
        {
            return await SendDigestRequestAsync(FIRMWARE_INFO);
        }

        public async Task<string> GetChannelTitles()
        {
            return await SendDigestRequestAsync(CHANNEL_TITLE);
        }

        public async Task<string> GetEncodeInfo()
        {
            return await SendDigestRequestAsync(ENCODE_INFO);
        }

        // ---------------------------------------------------------------------
        // RECORD DAYS SEARCH
        // Dahua API: mediaFileFind.cgi
        // ---------------------------------------------------------------------

        /// <summary>
        /// Obtiene los días del mes donde existen grabaciones
        /// Dahua usa un "Service + Condition + FindNextFile"
        /// </summary>
        public async Task<List<DateTime>> GetRecordDays(int channel)
        {
            var foundDates = new HashSet<DateTime>();

            // 1) START FINDER
            string startBody =
                $"action=startFind&channel={channel}&types=regular&startTime={DateTime.UtcNow.AddDays(-30):yyyy-MM-dd HH:mm:ss}&endTime={DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}";

            var finderResponse = await SendDigestRequestAsync($"{RECORD_SEARCH}?{startBody}");
            string token = ParseValue(finderResponse, "token");

            if (string.IsNullOrWhiteSpace(token))
                return foundDates.ToList();

            // 2) ITERAR FIND NEXT
            while (true)
            {
                var next = await SendDigestRequestAsync($"{RECORD_SEARCH}?action=doFind&token={token}&count=50");
                if (string.IsNullOrWhiteSpace(next) || next.Contains("Ret=0"))
                    break;

                foreach (var dt in ExtractDates(next))
                    foundDates.Add(dt);
            }

            return foundDates.ToList();
        }

        // ---------------------------------------------------------------------
        // TRACK LIST (grabaciones por rango)
        // ---------------------------------------------------------------------
        public async Task<string> DownloadRecordingAsync(string filename, string outputFolder, CancellationToken ct)
        {
            string url = $"http://{_ip}/cgi-bin/mediaFileDownload.cgi?download=1&name={filename}";
            string localPath = Path.Combine(outputFolder, Path.GetFileName(filename));

            Directory.CreateDirectory(outputFolder);

            var client = new HttpClient();

            // 1. Primer request → challenge digest
            var first = await client.GetAsync(url, ct);
            if (first.StatusCode != HttpStatusCode.Unauthorized)
            {
                await using var fs = File.Create(localPath);
                await first.Content.CopyToAsync(fs, ct);
                return localPath;
            }

            string? auth = first.Headers.WwwAuthenticate.FirstOrDefault()?.ToString();
            if (auth == null) throw new Exception("Dahua no envió encabezado digest.");

            var digestHeader = DigestAuthHelper.CreateDigestAuthHeaderDahua("GET", url.Replace($"http://{_ip}", ""), _user, _password, auth);

            var second = new HttpRequestMessage(HttpMethod.Get, url);
            second.Headers.Authorization = digestHeader;

            var final = await client.SendAsync(second, HttpCompletionOption.ResponseHeadersRead, ct);

            final.EnsureSuccessStatusCode();

            await using (var fs = File.Create(localPath))
            {
                await final.Content.CopyToAsync(fs, ct);
            }

            return localPath;
        }

        public async Task<List<Files>> GetTrackList(int channel, DateTime start, DateTime stop)
        {
            var result = new List<Files>();

            string startBody =
                $"action=startFind&channel={channel}&types=regular&startTime={start:yyyy-MM-dd HH:mm:ss}&endTime={stop:yyyy-MM-dd HH:mm:ss}";

            var finderResponse = await SendDigestRequestAsync($"{RECORD_SEARCH}?{startBody}");
            string token = ParseValue(finderResponse, "token");

            if (string.IsNullOrWhiteSpace(token))
                return result;

            while (true)
            {
                var next = await SendDigestRequestAsync($"{RECORD_SEARCH}?action=doFind&token={token}&count=50");
                if (string.IsNullOrWhiteSpace(next) || next.Contains("Ret=0"))
                    break;

                var list = ExtractFiles(next);
                result.AddRange(list);
            }

            return result;
        }

        // ---------------------------------------------------------------------
        // SHARE VIDEO / RTSP
        // ---------------------------------------------------------------------

        public string BuildRtspUrl(string user, string pass, int channel)
        {
            // Dahua normalmente usa substreams:
            // main:   rtsp://user:pass@ip:554/cam/realmonitor?channel=1&subtype=0
            // sub:    rtsp://user:pass@ip:554/cam/realmonitor?channel=1&subtype=1

            return $"rtsp://{user}:{pass}@{_ip}:554/cam/realmonitor?channel={channel}&subtype=0";
        }

        // ---------------------------------------------------------------------
        // HELPERS
        // ---------------------------------------------------------------------

        private static string ParseValue(string input, string key)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            var lines = input.Split('\n');
            foreach (var line in lines)
            {
                if (line.StartsWith(key, StringComparison.OrdinalIgnoreCase))
                {
                    var parts = line.Split('=');
                    if (parts.Length == 2)
                        return parts[1].Trim().Trim('"');
                }
            }
            return string.Empty;
        }

        private static IEnumerable<DateTime> ExtractDates(string response)
        {
            var lines = response.Split('\n');
            foreach (var line in lines)
            {
                if (line.StartsWith("StartTime", StringComparison.OrdinalIgnoreCase))
                {
                    var parts = line.Split('=');
                    if (parts.Length == 2 && DateTime.TryParse(parts[1].Trim(), out var dt))
                        yield return dt.Date;
                }
            }
        }

        private static IEnumerable<Files> ExtractFiles(string response)
        {
            var list = new List<Files>();

            var blocks = response.Split("File=", StringSplitOptions.RemoveEmptyEntries);
            foreach (var block in blocks)
            {
                if (!block.Contains("StartTime"))
                    continue;

                var start = ParseDate(block, "StartTime");
                var end = ParseDate(block, "EndTime");
                var name = ParseValue(block, "FileName");

                list.Add(new Files
                {
                    filename = name ?? "",
                    StarTime = start,
                    StopTime = end,
                    filesize = "0"
                });
            }

            return list;
        }

        private static DateTime ParseDate(string block, string key)
        {
            var lines = block.Split('\n');
            foreach (var line in lines)
            {
                if (line.StartsWith(key, StringComparison.OrdinalIgnoreCase))
                {
                    var parts = line.Split('=');
                    if (parts.Length == 2 && DateTime.TryParse(parts[1].Trim(), out var dt))
                        return dt;
                }
            }
            return DateTime.MinValue;
        }
    }
}
