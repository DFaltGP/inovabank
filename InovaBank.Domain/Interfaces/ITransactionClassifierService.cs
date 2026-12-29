namespace InovaBank.Domain.Interfaces;

public interface ITransactionClassifierService
{
    Task<string> ClassifyAsync(string description, CancellationToken ct = default);
}
