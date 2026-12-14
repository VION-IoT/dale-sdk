using System.Linq;
using Microsoft.Extensions.Logging.Abstractions;
using Vion.Contracts.Hw;
using Vion.Contracts.Hw.Ti;
using Vion.Contracts.Hw.Ai;
using Vion.Contracts.Mqtt;
using Vion.Dale.Sdk.TemperatureIo.Input;
using Vion.Dale.Sdk.TemperatureIo.Test.TestHelpers;
using Vion.Dale.Sdk.Messages;
using Vion.Dale.Sdk.Mqtt;
using Vion.Dale.Sdk.Utils;

namespace Vion.Dale.Sdk.TemperatureIo.Test.Input
{
    /// <summary>
    ///     The handler that carries a temperature input from the wire to the blocks bound to it: what it
    ///     subscribes, what it accepts as a payload, and who it forwards to. Driven through its own message
    ///     loop; no broker and no device.
    /// </summary>
    [TestClass]
    public class TemperatureInputHandlerShould
    {
        private readonly HandlerHarness _harness = new();

        private readonly TemperatureInputHandler _sut = new(NullLogger<TemperatureInputHandler>.Instance);

        [TestMethod]
        [TestProperty("spec", "AC-IO-004.1")]
        public void SubscribeStateTopicUnderServiceProviderWildcard()
        {
            // Arrange / Act
            _harness.Send(_sut, new RegisterMqttHandlerRequest());

            // Assert
            var registration = (RegisterMqttHandler)_harness.Sent.Single(sent => sent.Message is RegisterMqttHandler).Message;
            CollectionAssert.AreEqual(new[] { $"/+/+/+{Topics.TiState}" }, registration.TopicGroups.Single().Topics);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-004.1")]
        public void RegisterUnderFamilyRoutingKey()
        {
            // Arrange / Act
            _harness.Send(_sut, new RegisterMqttHandlerRequest());

            // Assert
            var registration = (RegisterMqttHandler)_harness.Sent.Single(sent => sent.Message is RegisterMqttHandler).Message;
            Assert.AreEqual(Topics.Ti, registration.TopicRoutingKey);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-004.2")]
        public void RegisterAgainWhenRegistrationRequestRepeats()
        {
            // Arrange
            _harness.Send(_sut, new RegisterMqttHandlerRequest());

            // Act — the request a runtime re-issues after a broker reconnect.
            _harness.Send(_sut, new RegisterMqttHandlerRequest());

            // Assert
            Assert.AreEqual(2, _harness.Sent.Count(sent => sent.Message is RegisterMqttHandler));
            Assert.AreEqual(2, _harness.Responses.OfType<RegisterMqttHandlerResponse>().Count());
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-005.1")]
        [DataRow(0.0)]
        [DataRow(21.4)]
        [DataRow(-12.5)]
        public void ForwardStateValueToMappedContract(double value)
        {
            // Arrange
            _harness.Link(_sut);

            // Act
            _harness.Send(_sut, HandlerHarness.MqttMessage(HandlerHarness.StateTopic(Topics.TiState), HandlerHarness.TemperatureStatePayload(value)));

            // Assert
            var forwarded = _harness.Forwarded<TemperatureInputChanged>().Single();
            Assert.AreEqual(HandlerHarness.BlockContract, forwarded.LogicBlockContractId);
            Assert.AreEqual(value, forwarded.Data.Value);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-005.1")]
        public void ForwardStateValueWhenPayloadDecodes()
        {
            // Arrange — delivery is the rule this carries; it stands here as the guard's positive control, so
            // the refusals below cannot be read as "the guard refuses everything".
            _harness.Link(_sut);

            // Act
            _harness.Send(_sut, HandlerHarness.MqttMessage(HandlerHarness.StateTopic(Topics.TiState), HandlerHarness.TemperatureStatePayload(21.4)));

            // Assert
            Assert.AreEqual(21.4, _harness.Forwarded<TemperatureInputChanged>().Single().Data.Value);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-005.2")]
        [DataRow("", DisplayName = "no payload at all")]
        [DataRow("{", DisplayName = "an opening brace alone")]
        [DataRow("""{"value":""", DisplayName = "cut off before the value")]
        [DataRow("null", DisplayName = "a bare null document")]
        [DataRow("not json", DisplayName = "not JSON at all")]
        [DataRow("""{"value":true}""", DisplayName = "a truth value where a real number belongs")]
        [DataRow("""{"value":"21.4"}""", DisplayName = "a real number spelled as a string")]
        [DataRow("""{"value":"NaN"}""", DisplayName = "not a number spelled as a named literal")]
        [DataRow("""{"value":"Infinity"}""", DisplayName = "positive infinity spelled as a named literal")]
        [DataRow("""{"value":"-Infinity"}""", DisplayName = "negative infinity spelled as a named literal")]
        [DataRow("""{"value":21.4,"fault":7}""", DisplayName = "a fault that is not a name")]
        public void ForwardNothingWhenPayloadUndecodable(string document)
        {
            // Arrange — every row carries this topic's own label, so the decode is the only thing left to
            // refuse on.
            _harness.Link(_sut);
            var undecodable = HandlerHarness.Document(document, nameof(TiStatePayload));

            // Act
            _harness.Send(_sut, HandlerHarness.MqttMessage(HandlerHarness.StateTopic(Topics.TiState), undecodable));

            // Assert — the refusal is that nothing reached a block, not that something was logged.
            Assert.IsEmpty(_harness.Forwarded<TemperatureInputChanged>());
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-005.5")]
        [DataRow(nameof(AiStatePayload), DisplayName = "the neighbouring family's payload type")]
        public void ForwardNothingWhenSchemaNamesAnotherPayloadType(string schema)
        {
            // Arrange — this topic's own payload under another payload type's label, so the label is the only
            // thing left to refuse on.
            _harness.Link(_sut);
            var mislabelled = HandlerHarness.Labelled(HandlerHarness.TemperatureStatePayload(21.4), schema);

            // Act
            _harness.Send(_sut, HandlerHarness.MqttMessage(HandlerHarness.StateTopic(Topics.TiState), mislabelled));

            // Assert
            Assert.IsEmpty(_harness.Forwarded<TemperatureInputChanged>());
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-005.5")]
        public void ForwardNothingWhenSchemaMissing()
        {
            // Arrange — the same payload with no label. Every publisher on this wire sets one.
            _harness.Link(_sut);
            var unlabelled = HandlerHarness.Unlabelled(HandlerHarness.TemperatureStatePayload(21.4));

            // Act
            _harness.Send(_sut, HandlerHarness.MqttMessage(HandlerHarness.StateTopic(Topics.TiState), unlabelled));

            // Assert
            Assert.IsEmpty(_harness.Forwarded<TemperatureInputChanged>());
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-005.3")]
        public void ForwardContractIdentityReadFromTopicRatherThanPayload()
        {
            // Arrange — the document names another endpoint in members beside its value; the topic says
            // sp0/svc0/c0.
            _harness.Link(_sut);
            var document = HandlerHarness.Document("""{"hardwareBlockInstanceId":"hw9","endpointIdentifier":"ep9","value":21.4}""", nameof(TiStatePayload));

            // Act
            _harness.Send(_sut, HandlerHarness.MqttMessage(HandlerHarness.StateTopic(Topics.TiState), document));

            // Assert
            var forwarded = Assert.ContainsSingle(_harness.Forwarded<TemperatureInputChanged>());
            Assert.AreEqual(HandlerHarness.BlockContract, forwarded.LogicBlockContractId);
            Assert.AreEqual(21.4, forwarded.Data.Value);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-005.3")]
        [DataRow("""{"value":0,"fault":"Error"}""", 0.0, InputFault.Error)]
        [DataRow("""{"value":850.1,"fault":"OutOfRange"}""", 850.1, InputFault.OutOfRange)]
        public void ForwardFaultBesideValue(string document, double expectedValue, InputFault expectedFault)
        {
            // Arrange
            _harness.Link(_sut);

            // Act
            _harness.Send(_sut, HandlerHarness.MqttMessage(HandlerHarness.StateTopic(Topics.TiState), HandlerHarness.Document(document, nameof(TiStatePayload))));

            // Assert
            var forwarded = Assert.ContainsSingle(_harness.Forwarded<TemperatureInputChanged>());
            Assert.AreEqual(expectedValue, forwarded.Data.Value);
            Assert.AreEqual(expectedFault, forwarded.Data.Fault);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-011.2")]
        [DataRow("""{"value":21.4}""", DisplayName = "no fault member")]
        [DataRow("""{"value":21.4,"fault":null}""", DisplayName = "a fault that is null")]
        public void ForwardNoFaultWhenStateCarriesNone(string document)
        {
            // Arrange
            _harness.Link(_sut);

            // Act
            _harness.Send(_sut, HandlerHarness.MqttMessage(HandlerHarness.StateTopic(Topics.TiState), HandlerHarness.Document(document, nameof(TiStatePayload))));

            // Assert
            var forwarded = Assert.ContainsSingle(_harness.Forwarded<TemperatureInputChanged>());
            Assert.AreEqual(21.4, forwarded.Data.Value);
            Assert.IsNull(forwarded.Data.Fault);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-005.4")]
        public void ForwardNothingWhenServiceProviderContractUnmapped()
        {
            // Arrange
            _harness.Link(_sut, new ServiceProviderContractId("elsewhere", HandlerHarness.ServiceIdentifier, HandlerHarness.ContractIdentifier));

            // Act
            _harness.Send(_sut, HandlerHarness.MqttMessage(HandlerHarness.StateTopic(Topics.TiState), HandlerHarness.TemperatureStatePayload(21.4)));

            // Assert
            Assert.IsEmpty(_harness.Forwarded<TemperatureInputChanged>());
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-005.4")]
        public void ForwardNothingWhenStateArrivesBeforeLinking()
        {
            // Arrange — no link at all yet, which is what a retained state message races on start-up.
            var stateMessage = HandlerHarness.MqttMessage(HandlerHarness.StateTopic(Topics.TiState), HandlerHarness.TemperatureStatePayload(21.4));

            // Act
            _harness.Send(_sut, stateMessage);
            _harness.Link(_sut);

            // Assert — linking replays nothing, so the block's first value waits for the next message.
            Assert.IsEmpty(_harness.Forwarded<TemperatureInputChanged>());
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-007.2")]
        [DataRow(0.0, DisplayName = "zero")]
        [DataRow(21.4, DisplayName = "an ordinary reading")]
        [DataRow(-12.5, DisplayName = "a negative reading")]
        [DataRow(double.MaxValue, DisplayName = "the largest value the type holds")]
        [DataRow(double.Epsilon, DisplayName = "the smallest value above zero")]
        public void ForwardStateValueUnaltered(double value)
        {
            // Arrange — the inbound half of the value rule: nothing between the wire and the block clamps or
            // rounds an extreme reading, so a HAL that reports one is reported to the block.
            _harness.Link(_sut);

            // Act
            _harness.Send(_sut, HandlerHarness.MqttMessage(HandlerHarness.StateTopic(Topics.TiState), HandlerHarness.TemperatureStatePayload(value)));

            // Assert
            Assert.AreEqual(value, _harness.Forwarded<TemperatureInputChanged>().Single().Data.Value);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-003.3")]
        public void PublishNothingWhenContractMessageArrives()
        {
            // Arrange — an input carries no command, so its handler has no path a block can drive.
            _harness.Link(_sut);

            // Act
            _harness.Send(_sut, new ContractMessage<TemperatureInputChanged>(HandlerHarness.BlockContract, new TemperatureInputChanged(21.4)));

            // Assert
            Assert.IsEmpty(_harness.Sent);
        }
    }
}