using System.Collections.Generic;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Vion.Dale.Sdk.Abstractions;
using Vion.Dale.Sdk.Configuration.Contract;
using Vion.Dale.Sdk.TemperatureIo.Input;
using Vion.Dale.Sdk.Messages;
using Vion.Dale.Sdk.Utils;

namespace Vion.Dale.Sdk.TemperatureIo.Test.TestHelpers
{
    /// <summary>
    ///     Stands a contract face up the way the runtime does — an identity, then a linked handler actor — and
    ///     records what it sends.
    /// </summary>
    internal sealed class ContractHarness
    {
        internal const string BlockIdValue = "lb0";

        private readonly Mock<IActorReference> _handlerActorMock = new();

        internal Mock<IActorContext> ActorContextMock { get; } = new();

        /// <summary>Every message a face handed the context, in order.</summary>
        internal List<object> Sent { get; } = [];

        internal ContractHarness()
        {
            ActorContextMock.Setup(context => context.SendTo(It.IsAny<IActorReference>(), It.IsAny<object>(), It.IsAny<Dictionary<string, string>?>()))
                            .Callback<IActorReference, object, Dictionary<string, string>?>((_, message, _) => Sent.Add(message));
        }

        internal TemperatureInput Input(string identifier = "ti0")
        {
            return Wire(new TemperatureInput(identifier, ActorContextMock.Object, NullLogger<TemperatureInput>.Instance), identifier);
        }

        internal TemperatureInputProvider InputProvider(string identifier = "tip0")
        {
            return Wire(new TemperatureInputProvider(identifier, ActorContextMock.Object, NullLogger<TemperatureInputProvider>.Instance), identifier);
        }

        /// <summary>Hands a face the message its handler would deliver.</summary>
        internal static void Deliver<TData>(LogicBlockContractBase contract, string identifier, TData data)
            where TData : struct
        {
            contract.HandleContractMessage(new ContractMessage<TData>(new LogicBlockContractId(new LogicBlockId(BlockIdValue), identifier), data));
        }

        private TContract Wire<TContract>(TContract contract, string identifier)
            where TContract : LogicBlockContractBase
        {
            contract.SetLogicBlockContractId(new LogicBlockContractId(new LogicBlockId(BlockIdValue), identifier));
            contract.SetLinkedContractHandler(_handlerActorMock.Object);

            return contract;
        }
    }
}