using FluentValidation;
using InovaBank.Domain.ValueObjects;

namespace InovaBank.Application.Features.Accounts.Commands.OpenAccount;

public sealed class OpenAccountValidator : AbstractValidator<OpenAccountCommand>
{
    public OpenAccountValidator()
    {
        RuleFor(x => x.Cnpj)
            .NotEmpty().WithMessage("O CNPJ é obrigatório.")
            .Must(Cnpj.IsValid).WithMessage("CNPJ em formato inválido.");

        RuleFor(x => x.Agencia)
            .NotEmpty().WithMessage("A agência é obrigatória.")
            .Length(4).WithMessage("A agência deve ter 4 dígitos.");

        RuleFor(x => x.ImagemDocumento)
            .NotEmpty().WithMessage("A chave do documento no S3 é obrigatória.")
            .MaximumLength(250).WithMessage("A chave do documento deve ter no máximo 250 caracteres.")
            .Must(BeAValidDocumentKey).WithMessage("A chave do documento deve estar no formato 'documents/<arquivo>'.");
    }

    private static bool BeAValidDocumentKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return false;

        var normalized = key.TrimStart('/');
        return normalized.StartsWith("documents/", StringComparison.Ordinal)
            && !normalized.Contains("..", StringComparison.Ordinal);
    }
}
