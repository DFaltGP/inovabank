using InovaBank.Domain.Primitives;
using MediatR;

namespace InovaBank.Application.Features.Documents.Commands.ValidateDocument;

public sealed record ValidateDocumentCommand(
    string FileKey,
    string Cnpj,
    string RazaoSocial) : IRequest<Result<DocumentValidationResult>>;
