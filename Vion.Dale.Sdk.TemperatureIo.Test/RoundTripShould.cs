using System.Linq;
using Microsoft.Extensions.Logging.Abstractions;
using Vion.Contracts.Hw;
using Vion.Contracts.Mqtt;
using Vion.Dale.Sdk.Messages;
using Vion.Dale.Sdk.TemperatureIo.Input;
using Vion.Dale.Sdk.TemperatureIo.Test.TestHelpers;

namespace Vion.Dale.Sdk.TemperatureIo.Test
{
    /// <summary>
    ///     The round-trips of the temperature input, each driven end to end: what a provider drives or the wire
    ///     carries is delivered as the message its handler declares, and the input raises its event with what
    ///     arrived. The delivery hop the DevHost or the runtime performs is the test's Act.
    ///     <para>
    ///         Cross-tier: the same drive, with a fault and without, is proven at Tier 1 by the SmokeHost's
    ///         <c>input-fault.scenario.json</c> over a live host; this suite owns the in-process half.
    ///     </para>
    /// </summary>
    [TestClass]
    public class RoundTripShould
    {
        private readonly ContractHarness _harness = new();

        [TestMethod]
        [TestProperty("spec", "AC-IO-002.3")]
        [DataRow(0.0)]
        [DataRow(21.4)]
        [DataRow(-12.5)]
        public void DeliverDrivenValueToInput(double driven)
        {
            // Arrange
            var provider = _harness.InputProvider();
            var input = _harness.Input();
            double? observed = null;
            input.InputChanged += (_, value) => observed = value;

            // Act
            provider.Drive(driven);
            ContractHarness.Deliver(input, "ti0", _harness.Sent.OfType<ContractMessage<TemperatureInputChanged>>().Single().Data);

            // Assert
            Assert.AreEqual(driven, observed);
            Assert.IsNull(input.Fault);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-010.4")]
        [DataRow(0.0, InputFault.Error)]
        [DataRow(850.1, InputFault.OutOfRange)]
        public void DeliverDrivenFaultToInput(double driven, InputFault fault)
        {
            // Arrange
            var provider = _harness.InputProvider();
            var input = _harness.Input();
            (double Value, InputFault? Fault)? observed = null;
            input.InputChanged += (_, value) => observed = (value, input.Fault);

            // Act
            provider.Drive(driven, fault);
            ContractHarness.Deliver(input, "ti0", _harness.Sent.OfType<ContractMessage<TemperatureInputChanged>>().Single().Data);

            // Assert
            Assert.AreEqual((driven, fault), observed);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-002.4")]
        [DataRow(0.0)]
        [DataRow(21.4)]
        [DataRow(-12.5)]
        public void DeliverStateFromWireToInput(double state)
        {
            // Arrange
            var handlerHarness = new HandlerHarness();
            var handler = new TemperatureInputHandler(NullLogger<TemperatureInputHandler>.Instance);
            handlerHarness.Link(handler);
            var input = _harness.Input();
            double? observed = null;
            input.InputChanged += (_, value) => observed = value;

            // Act
            handlerHarness.Send(handler, HandlerHarness.MqttMessage(HandlerHarness.StateTopic(Topics.TiState), HandlerHarness.TemperatureStatePayload(state)));
            ContractHarness.Deliver(input, "ti0", handlerHarness.Forwarded<TemperatureInputChanged>().Single().Data);

            // Assert
            Assert.AreEqual(state, observed);
        }
    }
}
