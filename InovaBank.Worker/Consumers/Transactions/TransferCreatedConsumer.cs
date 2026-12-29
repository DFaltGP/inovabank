using InovaBank.Domain.Events.Transactions;
using InovaBank.Domain.Interfaces;
using InovaBank.Infrastructure.Persistence.MongoDb;
using MassTransit;
using MongoDB.Bson;
using MongoDB.Driver;

namespace InovaBank.Worker.Consumers.Transactions;

public sealed class TransferCreatedConsumer(
    MongoContext _mongoContext,
    ITransactionClassifierService _classifier) : IConsumer<TransferCreatedEvent>
{
    public async Task Consume(ConsumeContext<TransferCreatedEvent> context)
    {
        var @event = context.Message;
        var statements = _mongoContext.GetCollection<BsonDocument>("Statements");
        var accounts = _mongoContext.GetCollection<BsonDocument>("Accounts");

        var debitFilter = BuildStatementFilter(@event.TransactionId, @event.SourceAccountId, "TransferenciaEnviada");
        var creditFilter = BuildStatementFilter(@event.TransactionId, @event.DestinationAccountId, "TransferenciaRecebida");

        var debitExists = await statements.Find(debitFilter).Limit(1).AnyAsync(context.CancellationToken);
        var creditExists = await statements.Find(creditFilter).Limit(1).AnyAsync(context.CancellationToken);

        if (debitExists && creditExists)
            return;

        var category = await _classifier.ClassifyAsync(@event.Description, context.CancellationToken);

        if (!debitExists)
        {
            var debitInserted = await UpsertStatementAsync(
                statements,
                debitFilter,
                @event.TransactionId,
                @event.SourceAccountId,
                -@event.Amount,
                "TransferenciaEnviada",
                @event.Description,
                category,
                @event.CreatedAt,
                context.CancellationToken);

            if (debitInserted)
                await UpdateAccountBalanceAsync(@event.SourceAccountId, -@event.Amount, @event.CreatedAt, accounts, context.CancellationToken);
        }

        if (!creditExists)
        {
            var creditInserted = await UpsertStatementAsync(
                statements,
                creditFilter,
                @event.TransactionId,
                @event.DestinationAccountId,
                @event.Amount,
                "TransferenciaRecebida",
                @event.Description,
                category,
                @event.CreatedAt,
                context.CancellationToken);

            if (creditInserted)
                await UpdateAccountBalanceAsync(@event.DestinationAccountId, @event.Amount, @event.CreatedAt, accounts, context.CancellationToken);
        }
    }

    private static FilterDefinition<BsonDocument> BuildStatementFilter(
        Guid transactionId,
        Guid accountId,
        string type) =>
        Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("TransactionId", transactionId),
            Builders<BsonDocument>.Filter.Eq("AccountId", accountId),
            Builders<BsonDocument>.Filter.Eq("Type", type));

    private static async Task<bool> UpsertStatementAsync(
        IMongoCollection<BsonDocument> statements,
        FilterDefinition<BsonDocument> filter,
        Guid transactionId,
        Guid accountId,
        decimal amount,
        string type,
        string description,
        string category,
        DateTime createdAt,
        CancellationToken ct)
    {
        var update = Builders<BsonDocument>.Update
            .SetOnInsert("TransactionId", transactionId)
            .SetOnInsert("AccountId", accountId)
            .SetOnInsert("Amount", amount)
            .SetOnInsert("Type", type)
            .SetOnInsert("Description", description)
            .SetOnInsert("Category", category)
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
