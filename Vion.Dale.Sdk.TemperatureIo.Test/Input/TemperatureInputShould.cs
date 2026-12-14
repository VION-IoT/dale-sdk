using System.Collections.Generic;
using Vion.Contracts.Hw;
using Vion.Dale.Sdk.TemperatureIo.Input;
using Vion.Dale.Sdk.TemperatureIo.Test.TestHelpers;

namespace Vion.Dale.Sdk.TemperatureIo.Test.Input
{
    /// <summary>
    ///     The face a block holds to read a temperature input: what it raises, when, and what it does with a
    ///     message meant for another face.
    /// </summary>
    [TestClass]
    public class TemperatureInputShould
    {
        private readonly ContractHarness _harness = new();

        [TestMethod]
        [TestProperty("spec", "AC-IO-002.7")]
        public void RaiseInputChangedForEveryDeliveryIncludingRepeatedValue()
        {
            // Arrange
            var input = _harness.Input();
            var observed = new List<double>();
            input.InputChanged += (_, value) => observed.Add(value);

            // Act
            ContractHarness.Deliver(input, "ti0", new TemperatureInputChanged(21.4));
            ContractHarness.Deliver(input, "ti0", new TemperatureInputChanged(21.4));
            ContractHarness.Deliver(input, "ti0", new TemperatureInputChanged(-12.5));

            // Assert — no deadband and no de-duplication here, unlike a service property's emission: a block
            // that wants edges compares for itself.
            CollectionAssert.AreEqual(new[] { 21.4, 21.4, -12.5 }, observed);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-011.3")]
        public void ReportNoFaultBeforeFirstState()
        {
            // Arrange / Act
            var input = _harness.Input();

            // Assert
            Assert.IsNull(input.Fault);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-011.1")]
        [DataRow(0.0, InputFault.Error)]
        [DataRow(850.1, InputFault.OutOfRange)]
        public void ReportFaultOfValueWhenInputChangedRaised(double value, InputFault fault)
        {
            // Arrange — the fault is read inside the handler, which is where a block decides whether to use the value.
            var input = _harness.Input();
            (double Value, InputFault? Fault)? observed = null;
            input.InputChanged += (_, raised) => observed = (raised, input.Fault);

            // Act
            ContractHarness.Deliver(input, "ti0", new TemperatureInputChanged(value) { Fault = fault });

            // Assert
            Assert.AreEqual((value, fault), observed);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-011.2")]
        public void ReportNoFaultOnceStateCarriesNone()
        {
            // Arrange
            var input = _harness.Input();
            ContractHarness.Deliver(input, "ti0", new TemperatureInputChanged(0) { Fault = InputFault.Error });
            InputFault? observed = InputFault.Error;
            input.InputChanged += (_, _) => observed = input.Fault;

            // Act
            ContractHarness.Deliver(input, "ti0", new TemperatureInputChanged(21.4));

            // Assert
            Assert.IsNull(observed);
            Assert.IsNull(input.Fault);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-003.3")]
        public void RaiseNothingWhenDeliveredMessageBelongsToAnotherFace()
        {
            // Arrange
            var input = _harness.Input();
            var raised = 0;
            input.InputChanged += (_, _) => raised++;

            // Act
            ContractHarness.Deliver(input, "ti0", new ForeignMessage(21.4));

            // Assert
            Assert.AreEqual(0, raised);
        }

        private readonly record struct ForeignMessage(double Value);
    }
}