using InovaBank.Domain.Primitives;

namespace InovaBank.Domain.Interfaces;

public interface IFileStorageService
{
    PresignedUrlResult GenerateUploadUrl(string fileName, string contentType, TimeSpan expiresIn);
    Task<bool> ExistsAsync(string fileKey, CancellationToken ct = default);
    Task<(byte[] Content, string ContentType)?> DownloadAsync(string fileKey, CancellationToken ct = default);
    Task DeleteAsync(string filePath, CancellationToken ct = default);
    Task EnsureBucketExistsAsync(CancellationToken ct = default);
}
