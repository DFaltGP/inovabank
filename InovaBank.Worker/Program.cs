using Amazon.SimpleNotificationService;
using Amazon.SQS;
using InovaBank.Infrastructure.Persistence.MongoDb;
using InovaBank.Worker.Consumers.Transactions;
using InovaBank.Worker.Consumers.Accounts;
using MassTransit;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSingleton<MongoContext>();

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<AccountCreatedConsumer>();
    x.AddConsumer<AccountClosedConsumer>();
    x.AddConsumer<AccountStatusChangedConsumer>();

    x.AddConsumer<TransactionCreatedConsumer>();
    x.AddConsumer<TransferCreatedConsumer>();

    x.UsingAmazonSqs((context, cfg) =>
    {
        cfg.Host("us-east-1", h =>
        {
            h.AccessKey("test");
            h.SecretKey("test");

            var serviceUrl = builder.Configuration.GetConnectionString("LocalStack");

            h.Config(new AmazonSQSConfig { ServiceURL = serviceUrl });
            h.Config(new AmazonSimpleNotificationServiceConfig { ServiceURL = serviceUrl });
        });

        cfg.ConfigureEndpoints(context);
    });
});

var host = builder.Build();
host.Run();
