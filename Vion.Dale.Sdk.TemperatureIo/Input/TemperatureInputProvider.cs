using Microsoft.Extensions.Logging;
using Vion.Contracts.Hw;
using Vion.Dale.Sdk.Abstractions;
using Vion.Dale.Sdk.Configuration.Contract;
using Vion.Dale.Sdk.Core;
using Vion.Dale.Sdk.Messages;
using Vion.Dale.Sdk.Utils;

namespace Vion.Dale.Sdk.TemperatureIo.Input
{
    /// <summary>
    ///     The provider side of a temperature input, bound by a simulator standing in for the hardware.
    /// </summary>
    [InternalApi]
    public partial class TemperatureInputProvider : LogicBlockContractBase, ITemperatureInputProvider
    {
        private readonly ILogger<TemperatureInputProvider> _logger;

        /// <inheritdoc />
        public override string ContractHandlerActorName { get; protected set; } = nameof(TemperatureInputProviderHandler);

        /// <summary>
        ///     Initializes a new instance of the <see cref="TemperatureInputProvider" /> class.
        /// </summary>
        /// <param name="identifier">The unique identifier for this temperature input provider.</param>
        /// <param name="actorContext">The actor context used for communication with the handler.</param>
        /// <param name="logger">The logger instance.</param>
        public TemperatureInputProvider(string identifier, IActorContext actorContext, ILogger<TemperatureInputProvider> logger) : base(identifier, actorContext)
        {
            _logger = logger;
        }

        /// <inheritdoc />
        public void Drive(double value)
        {
            Send(new TemperatureInputChanged(value));
        }

        /// <inheritdoc />
        public void Drive(double value, InputFault fault)
        {
            Send(new TemperatureInputChanged(value) { Fault = fault });
        }

        /// <summary>
        ///     Temperature input providers are write-only — no contract messages arrive from the consumer.
        /// </summary>
        public override void HandleContractMessage(IContractMessage contractMessage)
        {
        }

        private void Send(TemperatureInputChanged change)
        {
            LogSendingTemperatureInputChange(LogicBlockContractId, change.Value, change.Fault);
            SendToContractHandler(new ContractMessage<TemperatureInputChanged>(LogicBlockContractId, change));
        }

        [LoggerMessage(Level = LogLevel.Debug, Message = "Sending temperature input change (LogicBlockContractId={LogicBlockContractId}, Value={Value}, Fault={Fault})")]
        private partial void LogSendingTemperatureInputChange(LogicBlockContractId logicBlockContractId, double value, InputFault? fault);
    }
}