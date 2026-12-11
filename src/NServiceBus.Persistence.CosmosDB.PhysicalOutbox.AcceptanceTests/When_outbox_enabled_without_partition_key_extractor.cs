namespace NServiceBus.AcceptanceTests;

using System;
using System.Threading.Tasks;
using AcceptanceTesting;
using EndpointTemplates;
using NServiceBus.AcceptanceTesting.Support;
using NUnit.Framework;
using Transport;

[TestFixture]
public class When_outbox_enabled_without_partition_key_extractor : NServiceBusAcceptanceTest
{
    [Test]
    public async Task Should_find_saga_started_by_earlier_message()
    {
        var runSettings = new RunSettings();
        runSettings.DoNotRegisterDefaultPartitionKeyProvider();

        Context context = await Scenario.Define<Context>()
            .WithEndpoint<Endpoint>(b => b.When(s => s.SendLocal(new StartOrder { OrderId = Guid.NewGuid() })))
            .Done(c => c.ContinueOrderHandled)
            .Run(runSettings)
            .ConfigureAwait(false);

        Assert.That(context.ContinueOrderHandled, Is.True,
            "ContinueOrder should correlate to the saga started by StartOrder");
    }

    public class Context : ScenarioContext
    {
        public bool ContinueOrderHandled { get; set; }
    }

    public class Endpoint : EndpointConfigurationBuilder
    {
        public Endpoint() =>
            EndpointSetup<DefaultServer>(config =>
            {
                config.EnableOutbox();
                config.ConfigureTransport().TransportTransactionMode = TransportTransactionMode.ReceiveOnly;
            });

        class OrderSaga(Context testContext) : Saga<OrderSaga.OrderSagaData>,
            IAmStartedByMessages<StartOrder>,
            IHandleMessages<ContinueOrder>
        {
            protected override void ConfigureHowToFindSaga(SagaPropertyMapper<OrderSagaData> mapper) =>
                mapper.MapSaga(s => s.OrderId)
                    .ToMessage<StartOrder>(m => m.OrderId)
                    .ToMessage<ContinueOrder>(m => m.OrderId);

            public Task Handle(StartOrder message, IMessageHandlerContext context)
            {
                Data.OrderId = message.OrderId;
                return context.SendLocal(new ContinueOrder { OrderId = message.OrderId });
            }

            public Task Handle(ContinueOrder message, IMessageHandlerContext context)
            {
                testContext.ContinueOrderHandled = true;
                MarkAsComplete();
                return Task.CompletedTask;
            }

            public class OrderSagaData : ContainSagaData
            {
                public Guid OrderId { get; set; }
            }
        }
    }

    public class StartOrder : IMessage
    {
        public Guid OrderId { get; set; }
    }

    public class ContinueOrder : IMessage
    {
        public Guid OrderId { get; set; }
    }
}
