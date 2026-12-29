using InovaBank.Domain.Events.Transactions;
using InovaBank.Domain.Interfaces;
using InovaBank.Infrastructure.Persistence.MongoDb;
using MassTransit;
using MongoDB.Bson;
using MongoDB.Driver;

namespace InovaBank.Worker.Consumers.Transactions;

public sealed class TransactionCreatedConsumer(
    MongoContext _mongoContext,
    ITransactionClassifierService _classifier) : IConsumer<TransactionCreatedEvent>
{
    public async Task Consume(ConsumeContext<TransactionCreatedEvent> context)
    {
        var @event = context.Message;

        var statements = _mongoContext.GetCollection<BsonDocument>("Statements");
        var accounts = _mongoContext.GetCollection<BsonDocument>("Accounts");

        var statementFilter = Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("TransactionId", @event.TransactionId),
            Builders<BsonDocument>.Filter.Eq("AccountId", @event.AccountId));

        var alreadyExists = await statements.Find(statementFilter)
            .Limit(1)
            .AnyAsync(context.CancellationToken);

        if (alreadyExists)
            return;

        var category = await _classifier.ClassifyAsync(@event.Description, context.CancellationToken);

        var statementUpdate = Builders<BsonDocument>.Update
            .SetOnInsert("TransactionId", @event.TransactionId)
            .SetOnInsert("AccountId", @event.AccountId)
            .SetOnInsert("Amount", @event.Amount)
            .SetOnInsert("Type", @event.Type)
            .SetOnInsert("Description", @event.Description)
            .SetOnInsert("Category", category)
            .SetOnInsert("CreatedAt", @event.CreatedAt);

        var upsertResult = await statements.UpdateOneAsync(
            statementFilter,
            statementUpdate,
            new UpdateOptions { IsUpsert = true },
            context.CancellationToken);

        if (upsertResult.UpsertedId is null)
            return;

        var filter = Builders<BsonDocument>.Filter.Eq("AccountId", @event.AccountId);
        var update = Builders<BsonDocument>.Update
            .Inc("Balance", @event.Amount)
            .Set("UpdatedAt", @event.CreatedAt);

        await accounts.UpdateOneAsync(filter, update, cancellationToken: context.CancellationToken);
    }
}
