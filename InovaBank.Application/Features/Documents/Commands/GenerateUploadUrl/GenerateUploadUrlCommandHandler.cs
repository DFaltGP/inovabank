using InovaBank.Domain.Interfaces;
using InovaBank.Domain.Primitives;
using MediatR;

namespace InovaBank.Application.Features.Documents.Commands.GenerateUploadUrl;

public sealed class GenerateUploadUrlHandler(IFileStorageService fileStorageService) : IRequestHandler<GenerateUploadUrlCommand, Result<PresignedUrlResponse>>
{
    public Task<Result<PresignedUrlResponse>> Handle(GenerateUploadUrlCommand request, CancellationToken cancellationToken)
    {
        var result = fileStorageService.GenerateUploadUrl(request.FileName, request.ContentType, TimeSpan.FromMinutes(10));

        var response = new PresignedUrlResponse(result.Url, result.FileKey);

        return Task.FromResult(Result<PresignedUrlResponse>.Success(response));
    }
}
