using FluentValidation;
using InovaBank.Domain.ValueObjects;

namespace InovaBank.Application.Features.Documents.Commands.ValidateDocument;

public sealed class ValidateDocumentValidator : AbstractValidator<ValidateDocumentCommand>
{
    public ValidateDocumentValidator()
    {
        RuleFor(x => x.FileKey)
            .NotEmpty()
            .WithMessage("A chave do arquivo não pode ser vazia.")
            .MaximumLength(250)
            .WithMessage("A chave do arquivo deve ter no máximo 250 caracteres.")
            .Must(key => key is not null && key.StartsWith("documents/", StringComparison.Ordinal))
            .WithMessage("A chave do arquivo deve iniciar com 'documents/'.")
            .Must(key => key is not null && !key.Contains("..", StringComparison.Ordinal))
            .WithMessage("A chave do arquivo não pode conter '..'.");

        RuleFor(x => x.Cnpj)
            .NotEmpty()
            .WithMessage("O CNPJ não pode ser vazio.")
            .Must(Cnpj.IsValid)
            .WithMessage("CNPJ inválido.");

        RuleFor(x => x.RazaoSocial)
            .NotEmpty()
            .WithMessage("A razão social não pode ser vazia.")
            .MaximumLength(200)
            .WithMessage("A razão social deve ter no máximo 200 caracteres.");
    }
}
