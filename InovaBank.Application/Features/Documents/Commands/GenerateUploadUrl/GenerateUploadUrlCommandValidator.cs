using FluentValidation;

namespace InovaBank.Application.Features.Documents.Commands.GenerateUploadUrl;

public sealed class GenerateUploadUrlValidator : AbstractValidator<GenerateUploadUrlCommand>
{
    private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/jpg",
        "image/png",
        "application/pdf"
    };

    public GenerateUploadUrlValidator()
    {
        RuleFor(x => x.FileName)
            .NotEmpty()
            .WithMessage("O nome do arquivo não pode ser vazio.");

        RuleFor(x => x.ContentType)
            .NotEmpty()
            .WithMessage("O tipo de conteúdo não pode ser vazio.")
            .Must(BeAValidContentType)
            .WithMessage("Tipo de conteúdo inválido. Tipos permitidos: image/jpeg, image/jpg, image/png, application/pdf.");
    }

    private static bool BeAValidContentType(string contentType) =>
        AllowedContentTypes.Contains(contentType.Trim());
}
