using InovaBank.Domain.Events.Transactions;
using InovaBank.Infrastructure.Persistence.MongoDb;
using MassTransit;
using MongoDB.Bson;
using MongoDB.Driver;

namespace InovaBank.Worker.Consumers.Transactions;

public sealed class TransferCreatedConsumer(MongoContext _mongoContext) : IConsumer<TransferCreatedEvent>
{
    public async Task Consume(ConsumeContext<TransferCreatedEvent> context)
    {
        var @event = context.Message;
        var statements = _mongoContext.GetCollection<BsonDocument>("Statements");
        var accounts = _mongoContext.GetCollection<BsonDocument>("Accounts");

        var debitInserted = await UpsertStatementAsync(
            statements,
            @event.TransactionId,
            @event.SourceAccountId,
            -@event.Amount,
            "TransferenciaEnviada",
            @event.Description,
            @event.CreatedAt,
            context.CancellationToken);

        if (debitInserted)
            await UpdateAccountBalanceAsync(@event.SourceAccountId, -@event.Amount, @event.CreatedAt, accounts, context.CancellationToken);

        var creditInserted = await UpsertStatementAsync(
            statements,
            @event.TransactionId,
            @event.DestinationAccountId,
            @event.Amount,
            "TransferenciaRecebida",
            @event.Description,
            @event.CreatedAt,
            context.CancellationToken);

        if (creditInserted)
            await UpdateAccountBalanceAsync(@event.DestinationAccountId, @event.Amount, @event.CreatedAt, accounts, context.CancellationToken);
    }

    private static async Task<bool> UpsertStatementAsync(
        IMongoCollection<BsonDocument> statements,
        Guid transactionId,
        Guid accountId,
        decimal amount,
        string type,
        string description,
        DateTime createdAt,
        CancellationToken ct)
    {
        var filter = Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("TransactionId", transactionId),
            Builders<BsonDocument>.Filter.Eq("AccountId", accountId),
            Builders<BsonDocument>.Filter.Eq("Type", type));

        var update = Builders<BsonDocument>.Update
            .SetOnInsert("TransactionId", transactionId)
            .SetOnInsert("AccountId", accountId)
            .SetOnInsert("Amount", amount)
            .SetOnInsert("Type", type)
            .SetOnInsert("Description", description)
            .SetOnInsert("CreatedAt", createdAt);

        var result = await statements.UpdateOneAsync(
            filter,
            update,
            new UpdateOptions { IsUpsert = true },
            ct);

        return result.UpsertedId is not null;
    }

    private static Task UpdateAccountBalanceAsync(
        Guid accountId,
        decimal amount,
        DateTime updatedAt,
        IMongoCollection<BsonDocument> collection,
        CancellationToken ct) =>
        collection.UpdateOneAsync(
            Builders<BsonDocument>.Filter.Eq("AccountId", accountId),
            Builders<BsonDocument>.Update
                .Inc("Balance", amount)
                .Set("UpdatedAt", updatedAt),
            cancellationToken: ct);
}
