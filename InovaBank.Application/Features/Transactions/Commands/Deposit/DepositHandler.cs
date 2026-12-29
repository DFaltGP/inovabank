using InovaBank.Domain.Events.Transactions;
using InovaBank.Domain.Interfaces;
using InovaBank.Domain.Primitives;
using MediatR;
using MassTransit;

namespace InovaBank.Application.Features.Transactions.Commands.Deposit;

public sealed class DepositHandler(
    IAccountRepository _repository,
    IUnitOfWork _unityOfWork,
    ICacheService _cache,
    IPublishEndpoint _publishEndpoint) : IRequestHandler<DepositCommand, Result<Unit>>
{
    public async Task<Result<Unit>> Handle(DepositCommand request, CancellationToken ct)
    {
        string idempotencyKey = $"idempotency:deposit:{request.IdempotencyKey}";

        var acquired = await _cache.SetIfNotExistsAsync(idempotencyKey, true, TimeSpan.FromMinutes(2), ct);

        if (!acquired)
            return Result<Unit>.Failure("Transação já processada ou em andamento", 409);

        var guidId = Guid.Parse(request.AccountId);

        Result<Unit> operationResult;
        try
        {
            operationResult = await _unityOfWork.ExecuteInTransactionAsync(async token =>
            {
                var account = await _repository.GetByIdForUpdateAsync(guidId, token);
                if (account is null)
                    return Result<Unit>.Failure("Conta não encontrada.", 404);

                var result = account.Credit(request.Valor, request.Moeda, request.Descricao);
                if (result.IsFailure)
                    return Result<Unit>.Failure(result.Error!, result.StatusCode);

                var transaction = account.Transactions.Last();

                await _publishEndpoint.Publish(new TransactionCreatedEvent(
                    transaction.Id,
                    account.Id,
                    transaction.Amount,
                    transaction.Currency,
                    transaction.Type.ToString(),
                    transaction.Description,
                    transaction.CreatedAt
                ), token);

                await _unityOfWork.SaveChangesAsync(token);

                return Result<Unit>.Success(Unit.Value);
            }, ct);
        }
        catch
        {
            await _cache.RemoveAsync(idempotencyKey, ct);
            throw;
        }

        if (operationResult.IsFailure)
        {
            await _cache.RemoveAsync(idempotencyKey, ct);
            return operationResult;
        }

        await _cache.SetAsync(idempotencyKey, true, TimeSpan.FromHours(24), ct);

        return operationResult;
    }
}
