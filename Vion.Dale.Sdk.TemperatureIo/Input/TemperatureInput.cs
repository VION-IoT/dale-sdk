using System;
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
    ///     Represents a temperature input that can be used to communicate with hardware.
    /// </summary>
    [InternalApi]
    public partial class TemperatureInput : LogicBlockContractBase, ITemperatureInput
    {
        private readonly ILogger<TemperatureInput> _logger;

        /// <inheritdoc />
        public override string ContractHandlerActorName { get; protected set; } = nameof(TemperatureInputHandler);

        /// <summary>
        ///     Initializes a new instance of the <see cref="TemperatureInput" /> class.
        /// </summary>
        /// <param name="identifier">The unique identifier for this temperature input.</param>
        /// <param name="actorContext">The actor context used for communication with the HAL handler.</param>
        /// <param name="logger">The logger instance.</param>
        public TemperatureInput(string identifier, IActorContext actorContext, ILogger<TemperatureInput> logger) : base(identifier, actorContext)
        {
            _logger = logger;
        }

        /// <summary>
        ///     Occurs when the temperature input state changes.
        /// </summary>
        public event EventHandler<double>? InputChanged;

        /// <inheritdoc />
        public InputFault? Fault { get; private set; }

        /// <inheritdoc />
        public override void HandleContractMessage(IContractMessage contractMessage)
        {
            switch (contractMessage)
            {
                case ContractMessage<TemperatureInputChanged> m:
                    LogTemperatureInputChangedReceived(LogicBlockContractId, m.Data.Value, m.Data.Fault);

                    // Set before the event is raised, so a handler reads the fault of the value it was given.
                    Fault = m.Data.Fault;
                    InputChanged?.Invoke(this, m.Data.Value);
                    break;
            }
        }

        [LoggerMessage(Level = LogLevel.Debug, Message = "Temperature input changed received (LogicBlockContractId={LogicBlockContractId}, Value={Value}, Fault={Fault})")]
        private partial void LogTemperatureInputChangedReceived(LogicBlockContractId logicBlockContractId, double value, InputFault? fault);
    }
}