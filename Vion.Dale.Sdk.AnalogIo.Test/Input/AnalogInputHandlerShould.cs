using System.Linq;
using Microsoft.Extensions.Logging.Abstractions;
using Vion.Contracts.Hw;
using Vion.Contracts.Hw.Ai;
using Vion.Contracts.Hw.Ao;
using Vion.Contracts.Hw.Di;
using Vion.Contracts.Mqtt;
using Vion.Dale.Sdk.AnalogIo.Input;
using Vion.Dale.Sdk.AnalogIo.Test.TestHelpers;
using Vion.Dale.Sdk.Messages;
using Vion.Dale.Sdk.Mqtt;
using Vion.Dale.Sdk.Utils;

namespace Vion.Dale.Sdk.AnalogIo.Test.Input
{
    /// <summary>
    ///     The handler that carries an analog input from the wire to the blocks bound to it: what it
    ///     subscribes, what it accepts as a payload, and who it forwards to. Driven through its own message
    ///     loop; no broker and no device.
    /// </summary>
    [TestClass]
    public class AnalogInputHandlerShould
    {
        private readonly HandlerHarness _harness = new();

        private readonly AnalogInputHandler _sut = new(NullLogger<AnalogInputHandler>.Instance);

        [TestMethod]
        [TestProperty("spec", "AC-IO-004.1")]
        public void SubscribeStateTopicUnderServiceProviderWildcard()
        {
            // Arrange / Act
            _harness.Send(_sut, new RegisterMqttHandlerRequest());

            // Assert
            var registration = (RegisterMqttHandler)_harness.Sent.Single(sent => sent.Message is RegisterMqttHandler).Message;
            CollectionAssert.AreEqual(new[] { $"/+/+/+{Topics.AiState}" }, registration.TopicGroups.Single().Topics);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-004.1")]
        public void RegisterUnderFamilyRoutingKey()
        {
            // Arrange / Act
            _harness.Send(_sut, new RegisterMqttHandlerRequest());

            // Assert
            var registration = (RegisterMqttHandler)_harness.Sent.Single(sent => sent.Message is RegisterMqttHandler).Message;
            Assert.AreEqual(Topics.Ai, registration.TopicRoutingKey);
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
        [DataRow(4.2)]
        [DataRow(-12.5)]
        public void ForwardStateValueToMappedContract(double value)
        {
            // Arrange
            _harness.Link(_sut);

            // Act
            _harness.Send(_sut, HandlerHarness.MqttMessage(HandlerHarness.StateTopic(Topics.AiState), HandlerHarness.AnalogStatePayload(value)));

            // Assert
            var forwarded = _harness.Forwarded<AnalogInputChanged>().Single();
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
            _harness.Send(_sut, HandlerHarness.MqttMessage(HandlerHarness.StateTopic(Topics.AiState), HandlerHarness.AnalogStatePayload(4.2)));

            // Assert
            Assert.AreEqual(4.2, _harness.Forwarded<AnalogInputChanged>().Single().Data.Value);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-005.2")]
        [DataRow("", DisplayName = "no payload at all")]
        [DataRow("{", DisplayName = "an opening brace alone")]
        [DataRow("""{"value":""", DisplayName = "cut off before the value")]
        [DataRow("null", DisplayName = "a bare null document")]
        [DataRow("not json", DisplayName = "not JSON at all")]
        [DataRow("""{"value":true}""", DisplayName = "a truth value where a real number belongs")]
        [DataRow("""{"value":"4.2"}""", DisplayName = "a real number spelled as a string")]
        [DataRow("""{"value":"NaN"}""", DisplayName = "not a number spelled as a named literal")]
        [DataRow("""{"value":"Infinity"}""", DisplayName = "positive infinity spelled as a named literal")]
        [DataRow("""{"value":"-Infinity"}""", DisplayName = "negative infinity spelled as a named literal")]
        [DataRow("""{"value":4.2,"fault":7}""", DisplayName = "a fault that is not a name")]
        public void ForwardNothingWhenPayloadUndecodable(string document)
        {
            // Arrange — every row carries this topic's own label, so the decode is the only thing left to
            // refuse on.
            _harness.Link(_sut);
            var undecodable = HandlerHarness.Document(document, nameof(AiStatePayload));

            // Act
            _harness.Send(_sut, HandlerHarness.MqttMessage(HandlerHarness.StateTopic(Topics.AiState), undecodable));

            // Assert — the refusal is that nothing reached a block, not that something was logged.
            Assert.IsEmpty(_harness.Forwarded<AnalogInputChanged>());
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-005.5")]
        [DataRow(nameof(AoStatePayload), DisplayName = "the sibling contract's payload type")]
        [DataRow(nameof(DiStatePayload), DisplayName = "the neighbouring family's payload type")]
        public void ForwardNothingWhenSchemaNamesAnotherPayloadType(string schema)
        {
            // Arrange — this topic's own payload under another payload type's label, so the label is the only
            // thing left to refuse on.
            _harness.Link(_sut);
            var mislabelled = HandlerHarness.Labelled(HandlerHarness.AnalogStatePayload(4.2), schema);

            // Act
            _harness.Send(_sut, HandlerHarness.MqttMessage(HandlerHarness.StateTopic(Topics.AiState), mislabelled));

            // Assert
            Assert.IsEmpty(_harness.Forwarded<AnalogInputChanged>());
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-005.5")]
        public void ForwardNothingWhenSchemaMissing()
        {
            // Arrange — the same payload with no label. Every publisher on this wire sets one.
            _harness.Link(_sut);
            var unlabelled = HandlerHarness.Unlabelled(HandlerHarness.AnalogStatePayload(4.2));

            // Act
            _harness.Send(_sut, HandlerHarness.MqttMessage(HandlerHarness.StateTopic(Topics.AiState), unlabelled));

            // Assert
            Assert.IsEmpty(_harness.Forwarded<AnalogInputChanged>());
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-005.3")]
        public void ForwardContractIdentityReadFromTopicRatherThanPayload()
        {
            // Arrange — the document names another endpoint in members beside its value; the topic says
            // sp0/svc0/c0.
            _harness.Link(_sut);
            var document = HandlerHarness.Document("""{"hardwareBlockInstanceId":"hw9","endpointIdentifier":"ep9","value":4.2}""", nameof(AiStatePayload));

            // Act
            _harness.Send(_sut, HandlerHarness.MqttMessage(HandlerHarness.StateTopic(Topics.AiState), document));

            // Assert
            var forwarded = Assert.ContainsSingle(_harness.Forwarded<AnalogInputChanged>());
            Assert.AreEqual(HandlerHarness.BlockContract, forwarded.LogicBlockContractId);
            Assert.AreEqual(4.2, forwarded.Data.Value);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-005.3")]
        [DataRow("""{"value":0,"fault":"Error"}""", 0.0, InputFault.Error)]
        [DataRow("""{"value":1.02,"fault":"OutOfRange"}""", 1.02, InputFault.OutOfRange)]
        public void ForwardFaultBesideValue(string document, double expectedValue, InputFault expectedFault)
        {
            // Arrange
            _harness.Link(_sut);

            // Act
            _harness.Send(_sut, HandlerHarness.MqttMessage(HandlerHarness.StateTopic(Topics.AiState), HandlerHarness.Document(document, nameof(AiStatePayload))));

            // Assert
            var forwarded = Assert.ContainsSingle(_harness.Forwarded<AnalogInputChanged>());
            Assert.AreEqual(expectedValue, forwarded.Data.Value);
            Assert.AreEqual(expectedFault, forwarded.Data.Fault);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-010.2")]
        [DataRow("""{"value":4.2}""", DisplayName = "no fault member")]
        [DataRow("""{"value":4.2,"fault":null}""", DisplayName = "a fault that is null")]
        public void ForwardNoFaultWhenStateCarriesNone(string document)
        {
            // Arrange
            _harness.Link(_sut);

            // Act
            _harness.Send(_sut, HandlerHarness.MqttMessage(HandlerHarness.StateTopic(Topics.AiState), HandlerHarness.Document(document, nameof(AiStatePayload))));

            // Assert
            var forwarded = Assert.ContainsSingle(_harness.Forwarded<AnalogInputChanged>());
            Assert.AreEqual(4.2, forwarded.Data.Value);
            Assert.IsNull(forwarded.Data.Fault);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-005.4")]
        public void ForwardNothingWhenServiceProviderContractUnmapped()
        {
            // Arrange
            _harness.Link(_sut, new ServiceProviderContractId("elsewhere", HandlerHarness.ServiceIdentifier, HandlerHarness.ContractIdentifier));

            // Act
            _harness.Send(_sut, HandlerHarness.MqttMessage(HandlerHarness.StateTopic(Topics.AiState), HandlerHarness.AnalogStatePayload(4.2)));

            // Assert
            Assert.IsEmpty(_harness.Forwarded<AnalogInputChanged>());
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-005.4")]
        public void ForwardNothingWhenStateArrivesBeforeLinking()
        {
            // Arrange — no link at all yet, which is what a retained state message races on start-up.
            var stateMessage = HandlerHarness.MqttMessage(HandlerHarness.StateTopic(Topics.AiState), HandlerHarness.AnalogStatePayload(4.2));

            // Act
            _harness.Send(_sut, stateMessage);
            _harness.Link(_sut);

            // Assert — linking replays nothing, so the block's first value waits for the next message.
            Assert.IsEmpty(_harness.Forwarded<AnalogInputChanged>());
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-007.2")]
        [DataRow(0.0, DisplayName = "zero")]
        [DataRow(4.2, DisplayName = "an ordinary reading")]
        [DataRow(-12.5, DisplayName = "a negative reading")]
        [DataRow(double.MaxValue, DisplayName = "the largest value the type holds")]
        [DataRow(double.Epsilon, DisplayName = "the smallest value above zero")]
        public void ForwardStateValueUnaltered(double value)
        {
            // Arrange — the inbound half of the value rule: nothing between the wire and the block clamps or
            // rounds an extreme reading, so a HAL that reports one is reported to the block.
            _harness.Link(_sut);

            // Act
            _harness.Send(_sut, HandlerHarness.MqttMessage(HandlerHarness.StateTopic(Topics.AiState), HandlerHarness.AnalogStatePayload(value)));

            // Assert
            Assert.AreEqual(value, _harness.Forwarded<AnalogInputChanged>().Single().Data.Value);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-003.3")]
        public void PublishNothingWhenContractMessageArrives()
        {
            // Arrange — an input carries no command, so its handler has no path a block can drive.
            _harness.Link(_sut);

            // Act
            _harness.Send(_sut, new ContractMessage<AnalogInputChanged>(HandlerHarness.BlockContract, new AnalogInputChanged(4.2)));

            // Assert
            Assert.IsEmpty(_harness.Sent);
        }
    }
}