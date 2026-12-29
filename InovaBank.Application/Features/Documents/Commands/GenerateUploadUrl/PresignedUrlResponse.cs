namespace InovaBank.Application.Features.Documents.Commands.GenerateUploadUrl;

public record PresignedUrlResponse(string UploadUrl, string FileKey);
