using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Util;
using InovaBank.Domain.Interfaces;
using InovaBank.Domain.Primitives;

namespace InovaBank.Infrastructure.Services.Storage;

public sealed class S3FileStorageService(IAmazonS3 amazonS3, IAmazonS3? publicPresigner = null) : IFileStorageService
{
    private const string BucketName = "inovabank-documents";

    public PresignedUrlResult GenerateUploadUrl(string fileName, string contentType, TimeSpan expiresIn)
    {
        var key = $"documents/{Guid.NewGuid()}-{Path.GetFileName(fileName)}";
        var presigner = publicPresigner ?? amazonS3;
        var serviceUrl = presigner.Config.ServiceURL;
        var useHttp = !string.IsNullOrWhiteSpace(serviceUrl) &&
                      serviceUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase);

        var request = new GetPreSignedUrlRequest
        {
            BucketName = BucketName,
            Key = key,
            Verb = HttpVerb.PUT,
            Expires = DateTime.UtcNow.Add(expiresIn),
            ContentType = contentType,
            Protocol = useHttp ? Protocol.HTTP : Protocol.HTTPS
        };

        var url = presigner.GetPreSignedURL(request);

        return new PresignedUrlResult(url, key);
    }

    public async Task<bool> ExistsAsync(string fileKey, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(fileKey))
            return false;

        var key = fileKey.TrimStart('/');

        try
        {
            await amazonS3.GetObjectMetadataAsync(BucketName, key, ct);
            return true;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    public async Task<(byte[] Content, string ContentType)?> DownloadAsync(string fileKey, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(fileKey))
            return null;

        var key = fileKey.TrimStart('/');

        try
        {
            using var response = await amazonS3.GetObjectAsync(BucketName, key, ct);
            await using var memoryStream = new MemoryStream();
            await response.ResponseStream.CopyToAsync(memoryStream, ct);

            var contentType = string.IsNullOrWhiteSpace(response.Headers.ContentType)
                ? "application/octet-stream"
                : response.Headers.ContentType;

            return (memoryStream.ToArray(), contentType);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task DeleteAsync(string filePath, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return;

        var key = filePath.TrimStart('/');

        var request = new DeleteObjectRequest
        {
            BucketName = BucketName,
            Key = key
        };

        await amazonS3.DeleteObjectAsync(request, ct);
    }

    public async Task EnsureBucketExistsAsync(CancellationToken ct = default)
    {
        var exists = await AmazonS3Util.DoesS3BucketExistV2Async(amazonS3, BucketName);
        if (!exists)
        {
            await amazonS3.PutBucketAsync(new PutBucketRequest { BucketName = BucketName }, ct);
        }

        await amazonS3.PutCORSConfigurationAsync(new PutCORSConfigurationRequest
        {
            BucketName = BucketName,
            Configuration = new CORSConfiguration
            {
                Rules =
                [
                    new CORSRule
                    {
                        AllowedOrigins =
                        [
                            "http://localhost:5173",
                            "http://127.0.0.1:5173",
                            "http://localhost:4173",
                            "http://127.0.0.1:4173"
                        ],
                        AllowedMethods = ["GET", "PUT", "HEAD"],
                        AllowedHeaders = ["*"],
                        ExposeHeaders = ["ETag"]
                    }
                ]
            }
        }, ct);
    }
}
