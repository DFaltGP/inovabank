using InovaBank.Domain.Interfaces;
using InovaBank.Domain.Primitives;
using MediatR;

namespace InovaBank.Application.Features.Documents.Commands.ValidateDocument;

public sealed class ValidateDocumentHandler(
    IFileStorageService fileStorageService,
    IDocumentValidationService documentValidationService)
    : IRequestHandler<ValidateDocumentCommand, Result<DocumentValidationResult>>
{
    public async Task<Result<DocumentValidationResult>> Handle(
        ValidateDocumentCommand request,
        CancellationToken cancellationToken)
    {
        var file = await fileStorageService.DownloadAsync(request.FileKey, cancellationToken);
        if (file is null)
            return Result<DocumentValidationResult>.Failure("Documento não encontrado no armazenamento.", 404);

        var verdict = await documentValidationService.ValidateAsync(
            file.Value.Content,
            file.Value.ContentType,
            request.Cnpj,
            request.RazaoSocial,
            cancellationToken);

        return Result<DocumentValidationResult>.Success(verdict);
    }
}
