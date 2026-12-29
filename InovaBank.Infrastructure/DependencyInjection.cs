using Amazon.SimpleNotificationService;
using Amazon.SQS;
using Amazon.S3;
using InovaBank.Domain.Interfaces;
using InovaBank.Infrastructure.Persistence;
using InovaBank.Infrastructure.Persistence.MongoDb;
using InovaBank.Infrastructure.Persistence.Repositories;
using InovaBank.Infrastructure.Services.AI;
using InovaBank.Infrastructure.Services.Cache;
using InovaBank.Infrastructure.Services.ReceitaWs;
using InovaBank.Infrastructure.Services.Storage;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Extensions.Http;
using Polly.Timeout;
using StackExchange.Redis;

namespace InovaBank.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<InovaBankDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("Postgres")));

        services.AddMassTransit(x =>
        {
            x.AddEntityFrameworkOutbox<InovaBankDbContext>(o =>
            {
                o.UsePostgres();
                o.UseBusOutbox();
                o.DisableInboxCleanupService();
            });

            x.AddConfigureEndpointsCallback((context, name, cfg) =>
            {
                cfg.UseEntityFrameworkOutbox<InovaBankDbContext>(context);
            });

            x.UsingAmazonSqs((context, cfg) =>
            {
                cfg.Host("us-east-1", h =>
                {
                    h.AccessKey("test");
                    h.SecretKey("test");

                    var serviceUrl = configuration.GetConnectionString("LocalStack");

                    h.Config(new AmazonSQSConfig { ServiceURL = serviceUrl });
                    h.Config(new AmazonSimpleNotificationServiceConfig { ServiceURL = serviceUrl });
                });

                cfg.ConfigureEndpoints(context);
            });
        });

        services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = configuration.GetConnectionString("Redis");
            options.InstanceName = "InovaBank:";
        });

        services.AddSingleton<IConnectionMultiplexer>(ConnectionMultiplexer.Connect(configuration.GetConnectionString("Redis")!));

        services.AddScoped<ICacheService, RedisCacheService>();

        services.AddHttpClient<IReceitaWsService, ReceitaWsService>(client =>
        {
            client.BaseAddress = new Uri("https://receitaws.com.br/");
        })
        .AddPolicyHandler(
            HttpPolicyExtensions
                .HandleTransientHttpError()
                .Or<TimeoutRejectedException>()
                .Or<TaskCanceledException>()
                .CircuitBreakerAsync(
                    handledEventsAllowedBeforeBreaking: 3,
                    durationOfBreak: TimeSpan.FromSeconds(15))
        )
        .AddPolicyHandler(
            HttpPolicyExtensions
                .HandleTransientHttpError()
                .WaitAndRetryAsync(2, retryAttempt => TimeSpan.FromSeconds(1))
        );

        services.Configure<GeminiOptions>(configuration.GetSection(GeminiOptions.SectionName));

        services.AddHttpClient<GeminiApiClient>((sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<GeminiOptions>>().Value;
            var baseUrl = string.IsNullOrWhiteSpace(options.BaseUrl)
                ? "https://generativelanguage.googleapis.com/"
                : options.BaseUrl;
            var timeoutSeconds = options.TimeoutSeconds > 0 ? options.TimeoutSeconds : 15;

            client.BaseAddress = new Uri(baseUrl);
            client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
        })
        .AddPolicyHandler(
            HttpPolicyExtensions
                .HandleTransientHttpError()
                .Or<TimeoutRejectedException>()
                .Or<TaskCanceledException>()
                .CircuitBreakerAsync(
                    handledEventsAllowedBeforeBreaking: 3,
                    durationOfBreak: TimeSpan.FromSeconds(30))
        )
        .AddPolicyHandler(
            HttpPolicyExtensions
                .HandleTransientHttpError()
                .WaitAndRetryAsync(2, retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)))
        );

        services.AddScoped<ITransactionClassifierService, GeminiTransactionClassifierService>();
        services.AddScoped<IDocumentValidationService, GeminiDocumentValidationService>();

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<InovaBankDbContext>());

        services.AddScoped<IAccountRepository, AccountRepository>();
        services.AddScoped<IAccountReadRepository, AccountReadRepository>();

        services.AddSingleton<IAmazonS3>(sp =>
        {
            var serviceUrl = configuration.GetConnectionString("LocalStack");

            return new AmazonS3Client("test", "test", new AmazonS3Config
            {
                ServiceURL = serviceUrl,
                ForcePathStyle = true
            });
        });
        services.AddScoped<IFileStorageService, S3FileStorageService>();

        services.AddSingleton<MongoContext>();

        return services;
    }
}
