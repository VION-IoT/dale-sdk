using System.Linq;
using Microsoft.Extensions.Logging.Abstractions;
using Vion.Contracts.Mqtt;
using Vion.Dale.Sdk.Messages;
using Vion.Dale.Sdk.Mqtt;
using Vion.Dale.Sdk.TemperatureIo.Input;
using Vion.Dale.Sdk.TemperatureIo.Test.TestHelpers;

namespace Vion.Dale.Sdk.TemperatureIo.Test.Input
{
    /// <summary>
    ///     The handler of the provider face. It exists to be declared, not to run: a production host leaves it
    ///     out by its marking and the development host stands in for it. What it must not do is claim a topic —
    ///     the routing key it would claim is empty, which is the hazard the marking exists to avoid.
    /// </summary>
    [TestClass]
    public class TemperatureInputProviderHandlerShould
    {
        private readonly HandlerHarness _harness = new();

        private readonly TemperatureInputProviderHandler _sut = new(NullLogger<TemperatureInputProviderHandler>.Instance);

        [TestMethod]
        [TestProperty("spec", "AC-IO-004.3")]
        public void SubscribeNothingUnderEmptyRoutingKey()
        {
            // Arrange / Act
            _harness.Send(_sut, new RegisterMqttHandlerRequest());

            // Assert — a host waits on the answer, so subscribing to nothing must not withhold it.
            var registration = (RegisterMqttHandler)_harness.Sent.Single(sent => sent.Message is RegisterMqttHandler).Message;
            Assert.AreEqual(string.Empty, registration.TopicRoutingKey);
            Assert.IsEmpty(registration.TopicGroups.Single().Topics);
            Assert.IsInstanceOfType<RegisterMqttHandlerResponse>(_harness.Responses.Single());
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-004.3")]
        public void DecodeNothingWhenMqttMessageArrives()
        {
            // Arrange
            _harness.Link(_sut);

            // Act
            _harness.Send(_sut, HandlerHarness.MqttMessage(HandlerHarness.StateTopic(Topics.TiState), HandlerHarness.TemperatureStatePayload(21.4)));

            // Assert
            Assert.IsEmpty(_harness.Sent);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-003.3")]
        public void PublishNothingWhenContractMessageArrives()
        {
            // Arrange
            _harness.Link(_sut);

            // Act
            _harness.Send(_sut, new ContractMessage<TemperatureInputChanged>(HandlerHarness.BlockContract, new TemperatureInputChanged(21.4)));

            // Assert
            Assert.IsEmpty(_harness.Sent);
        }
    }
}
