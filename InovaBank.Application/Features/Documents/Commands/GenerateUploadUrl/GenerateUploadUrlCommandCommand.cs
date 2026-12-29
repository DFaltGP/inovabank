using InovaBank.Domain.Primitives;
using MediatR;

namespace InovaBank.Application.Features.Documents.Commands.GenerateUploadUrl;

public record GenerateUploadUrlCommand(string FileName, string ContentType)
    : IRequest<Result<PresignedUrlResponse>>;
