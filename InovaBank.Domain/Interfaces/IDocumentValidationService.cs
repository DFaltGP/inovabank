using InovaBank.Domain.Primitives;

namespace InovaBank.Domain.Interfaces;

public interface IDocumentValidationService
{
    Task<DocumentValidationResult> ValidateAsync(
        byte[] documentBytes,
        string contentType,
        string expectedCnpj,
        string expectedRazaoSocial,
        CancellationToken ct = default);
}
