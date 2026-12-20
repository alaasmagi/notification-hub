using Base.Contracts.Message;
using Base.Message.RabbitMQ;
using Contracts.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace External.RabbitMQ;

/// <summary>Consumes email commands with routing-key validation and per-message retry control.</summary>
public class EmailEventConsumer : RabbitMqDeliveryConsumerBase
{
    private readonly EmailQueueOptions _queueOptions;
    private readonly EmailCommandReader _reader;
    private readonly IServiceScopeFactory _scopeFactory;

    public EmailEventConsumer(
        RabbitMqConnectionManager connectionManager,
        EmailQueueOptions queueOptions,
        EmailCommandReader reader,
        IServiceScopeFactory scopeFactory,
        ILogger<EmailEventConsumer> logger)
        : base(connectionManager, logger, queueOptions.QueueName)
    {
        _queueOptions = queueOptions;
        _reader = reader;
        _scopeFactory = scopeFactory;
    }

    protected override ushort PrefetchCount => _queueOptions.PrefetchCount;

    // Let the queue delivery limit bound retries instead of dropping the message.
    protected override MessageDisposition ExceptionDisposition => MessageDisposition.Requeue;

    protected override TimeSpan RequeueDelay => TimeSpan.Zero;

    protected override async Task<MessageDisposition> HandleDeliveryAsync(MessageDelivery delivery,
        CancellationToken cancellationToken)
    {
        var request = _reader.Read(delivery.RoutingKey, delivery.Body);
        if (request is null)
        {
            return MessageDisposition.Reject;
        }

        using var scope = _scopeFactory.CreateScope();
        var processor = scope.ServiceProvider.GetRequiredService<IEmailCommandProcessor>();
        return await processor.ProcessAsync(request, cancellationToken);
    }
}
