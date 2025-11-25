// AzureBlobUploader.cs
using System;
using System.IO;
using System.Threading.Tasks;
using Azure.Storage.Blobs;

public class AzureBlobUploader
{
    private readonly BlobContainerClient _containerClient;

    /// <param name="connectionString">Connection string de la Storage Account</param>
    /// <param name="containerName">Nombre del contenedor (ej. "videos-nvr")</param>
    public AzureBlobUploader(string connectionString, string containerName)
    {
        _containerClient = new BlobContainerClient(connectionString, containerName);
    }

    /// <summary>
    /// Sube un archivo local a Azure Blob Storage.
    /// </summary>
    /// <param name="localPath">Ruta del archivo local (ej. C:\temp\video.dav)</param>
    /// <param name="blobPath">Ruta dentro del contenedor (ej. "grabaciones/2025/11/21/video.dav")</param>
    /// <returns>URI público (o accesible) del blob</returns>
    public async Task<Uri> UploadFileAsync(string localPath, string blobPath)
    {
        if (!File.Exists(localPath))
            throw new FileNotFoundException("El archivo local no existe.", localPath);

        // Crea el contenedor si no existe
        await _containerClient.CreateIfNotExistsAsync();

        var blobClient = _containerClient.GetBlobClient(blobPath);

        using (var stream = File.OpenRead(localPath))
        {
            await blobClient.UploadAsync(stream, overwrite: true);
        }

        return blobClient.Uri;
    }
}
