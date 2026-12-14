using System;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Vion.Contracts.Hw;
using Vion.Contracts.Hw.Ti;
using Vion.Contracts.Mqtt;
using Vion.Dale.Sdk.Abstractions;
using Vion.Dale.Sdk.Core;
using Vion.Dale.Sdk.Messages;
using Vion.Dale.Sdk.Utils;

namespace Vion.Dale.Sdk.TemperatureIo.Input
{
    /// <summary>
    ///     Handles communication between logic block temperature inputs and the HAL via MQTT.
    /// </summary>
    [InternalApi]
    [ScenarioWire(Inbound = typeof(TemperatureInputChanged))]
    public partial class TemperatureInputHandler : ServiceProviderHandlerBase
    {
        private readonly ILogger _logger;

        /// <summary>
        ///     Initializes a new instance of the <see cref="TemperatureInputHandler" /> class.
        /// </summary>
        /// <param name="logger">The logger used for logging.</param>
        public TemperatureInputHandler(ILogger<TemperatureInputHandler> logger) : base(logger)
        {
            _logger = logger;
        }

        /// <inheritdoc />
        protected override (string RoutingKey, string[] ActionPaths) GetMqttRegistration()
        {
            return (Topics.Ti, [Topics.TiState]);
        }

        /// <summary>
        ///     Temperature inputs are read-only — no contract messages from logic blocks.
        /// </summary>
        protected override void HandleContractMessage(IContractMessage message)
        {
        }

        /// <inheritdoc />
        protected override void HandleMqttMessage(ServiceProviderMqttMessage message)
        {
            // The label the publisher sets is what separates this contract's payload from its sibling's,
            // and it is judged before the bytes so a foreign payload is refused by name rather than by
            // whatever the decode happens to make of it. Refusing is a warning because the block's input
            // then holds its last value, which nothing else reports.
            if (message.Schema != nameof(TiStatePayload))
            {
                LogRejectedForeignSchema(message.ContractId, message.Schema, message.Topic);
                return;
            }

            TiStatePayload payload;
            try
            {
                payload = message.GetJsonPayload(HwJsonContext.Default.TiStatePayload);
            }
            catch (Exception exception) when (exception is JsonException or InvalidOperationException)
            {
                // An empty, truncated or wrong-typed document throws out of the decode, and a bare `null`
                // one deserializes to nothing and is refused by the read itself. Letting either leave this
                // arm would put a stack trace in the gateway's log for what is an ordinary bad frame, and
                // the actor middleware that caught it would drop the message anyway.
                LogRejectedUndecodablePayload(message.ContractId, message.Topic);
                return;
            }

            LogReceivedStateChange(message.ContractId, payload.Value, payload.Fault, message.CorrelationId, message.Topic);
            ForwardToLogicBlocks(message.ContractId, new TemperatureInputChanged(payload.Value) { Fault = payload.Fault });
        }

        [LoggerMessage(Level = LogLevel.Debug,
                       Message =
                           "Received TI state change (ServiceProviderContractId={ServiceProviderContractId}, Value={Value}, Fault={Fault}, CorrelationId={CorrelationId}, Topic={Topic})")]
        private partial void LogReceivedStateChange(ServiceProviderContractId serviceProviderContractId, double value, InputFault? fault, Guid correlationId, string topic);

        [LoggerMessage(Level = LogLevel.Debug, Message = "Rejected undecodable TI payload (ServiceProviderContractId={ServiceProviderContractId}, Topic={Topic})")]
        private partial void LogRejectedUndecodablePayload(ServiceProviderContractId serviceProviderContractId, string topic);

        [LoggerMessage(Level = LogLevel.Warning,
                       Message =
                           "Dropped a TI state message labelled with another payload type; no value reached any block and this contract's input holds its last value (ServiceProviderContractId={ServiceProviderContractId}, Schema={Schema}, Topic={Topic})")]
        private partial void LogRejectedForeignSchema(ServiceProviderContractId serviceProviderContractId, string? schema, string topic);
    }
}