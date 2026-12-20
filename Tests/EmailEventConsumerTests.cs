using System.Text;
using Base.Contracts.Message;
using Base.Message.RabbitMQ;
using Contracts.Application;
using Domain;
using DTO.External.RabbitMQ.Mappers;
using External.RabbitMQ;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace Tests;

public class EmailEventConsumerTests
{
    private const string Reset = """
        {"messageId":"6f1c2e4a-0b7d-4c55-9a3e-2d8f1b0c9e71","source":"identity-hub","tenant":"food-app","action":"password-reset",
        "timestamp":"2026-10-30T12:00:00Z","contentVersion":"1.0",
        "content":{"to":"user@example.com","languageCode":"et","model":{"userName":"Test User"}}}
        """;

    [Theory]
    [InlineData(MessageDisposition.Ack)]
    [InlineData(MessageDisposition.Requeue)]
    [InlineData(MessageDisposition.Reject)]
    public async Task ValidDelivery_ReturnsProcessorDisposition(MessageDisposition disposition)
    {
        var processor = new Mock<IEmailCommandProcessor>();
        processor.Setup(x => x.ProcessAsync(It.IsAny<SendTemplatedEmailRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(disposition);
        var consumer = Consumer(processor.Object);

        Assert.Equal(disposition, await consumer.HandleAsync("identity-hub.food-app.password-reset", Reset));
        processor.Verify(x => x.ProcessAsync(
            It.Is<SendTemplatedEmailRequest>(r => r.MessageId == "6f1c2e4a-0b7d-4c55-9a3e-2d8f1b0c9e71"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UnreadableDelivery_IsRejectedWithoutProcessing()
    {
        var processor = new Mock<IEmailCommandProcessor>();
        var consumer = Consumer(processor.Object);

        Assert.Equal(MessageDisposition.Reject, await consumer.HandleAsync("identity-hub.wrong.password-reset", Reset));
        processor.VerifyNoOtherCalls();
    }

    [Fact]
    public void RetrySettings_KeepImmediateRequeueOnFailure()
    {
        var consumer = Consumer(Mock.Of<IEmailCommandProcessor>());

        Assert.Equal(MessageDisposition.Requeue, consumer.OnException);
        Assert.Equal(TimeSpan.Zero, consumer.Delay);
        Assert.Equal((ushort)3, consumer.Prefetch);
    }

    private static TestConsumer Consumer(IEmailCommandProcessor processor)
    {
        var services = new ServiceCollection().AddScoped(_ => processor).BuildServiceProvider();
        return new TestConsumer(
            new RabbitMqConnectionManager(
                new RabbitMqOptions { Host = "localhost", Username = "guest", Password = "guest", Exchange = "" },
                NullLogger<RabbitMqConnectionManager>.Instance),
            new EmailQueueOptions { QueueName = "notification-hub.email", PrefetchCount = 3 },
            new EmailCommandReader(new EmailCommandDtoMapper(), NullLogger<EmailCommandReader>.Instance),
            services.GetRequiredService<IServiceScopeFactory>());
    }

    private class TestConsumer(
        RabbitMqConnectionManager connectionManager,
        EmailQueueOptions queueOptions,
        EmailCommandReader reader,
        IServiceScopeFactory scopeFactory)
        : EmailEventConsumer(connectionManager, queueOptions, reader, scopeFactory, NullLogger<EmailEventConsumer>.Instance)
    {
        public MessageDisposition OnException => ExceptionDisposition;
        public TimeSpan Delay => RequeueDelay;
        public ushort Prefetch => PrefetchCount;

        public Task<MessageDisposition> HandleAsync(string routingKey, string json)
            => HandleDeliveryAsync(new MessageDelivery { RoutingKey = routingKey, Body = Encoding.UTF8.GetBytes(json) },
                CancellationToken.None);
    }
}
