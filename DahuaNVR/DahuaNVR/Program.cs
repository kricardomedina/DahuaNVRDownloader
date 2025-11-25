// Program.cs
using DahuaNVR.Helpers;
using DahuaNVR.Services;
using System;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

class Program
{
 
    
    static async Task Main(string[] args)
    {
        // --- CONFIG NVR DAHUA (AJUSTA A TU ENTORNO) ---
        string nvrIp       = "192.168.8.108"; // IP del NVR
        int    nvrHttpPort = 80;              // Puerto HTTP del NVR
        string nvrUser     = "admin";
        string nvrPassword = "BnextObserve#2025";

        int channel = 4;  // canal de la cámara
        int subtype = 0;  // 0 = main stream, 1 = substream, etc.

        // Rango de tiempo que quieres extraer
        DateTime start = new DateTime(2025, 11, 24, 0, 0, 0);
        DateTime end   = new DateTime(2025, 11, 24, 10, 5, 0);

        // Carpeta local donde se guardará el clip
        string downloadFolder = Path.Combine(AppContext.BaseDirectory, "downloads");

        // --- CONFIG AZURE BLOB STORAGE ---
        string azureConnectionString = "DefaultEndpointsProtocol=..."; // PON AQUÍ TU CONNECTION STRING
        string containerName         = "videos-nvr";
         
        var uploader   = new AzureBlobUploader(azureConnectionString, containerName);
        var service = new DahuaNvrServices(
                ip: nvrIp ,
                user:nvrUser,
                password: nvrPassword
     
        );
        var cts = new CancellationTokenSource();

        try
        { 

            Console.WriteLine("Buscando grabaciones...");

            var videos = await service.GetTrackList(channel, start, end);

            if (!videos.Any())
            {
                Console.WriteLine("No hay grabaciones en ese rango.");
                return;
            }

            var firstVideo = videos.First();
            Console.WriteLine($"Archivo encontrado: {firstVideo.filename}");

            Console.WriteLine("Descargando clip...");

            string localPath = await service.DownloadRecordingAsync(
                firstVideo.filename,
                downloadFolder,
                cts.Token
            );

            Console.WriteLine($"Clip descargado: {localPath}");

            // Crear path dentro del blob
            string blobPath = $"grabaciones/{DateTime.UtcNow:yyyy/MM/dd}/{Path.GetFileName(localPath)}";

            Console.WriteLine("Subiendo clip a Azure Blob Storage...");

            var blobUri = await uploader.UploadFileAsync(localPath, blobPath);

            Console.WriteLine("Subida completa.");
            Console.WriteLine("URL:");
            Console.WriteLine(blobUri);
        }
        catch (Exception ex)
        {
            Console.WriteLine("ERROR:");
            Console.WriteLine(ex.Message);
        }
    }
}
