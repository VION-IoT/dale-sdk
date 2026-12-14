using System;
using System.Collections.Generic;
using Vion.Contracts.Hw;
using Vion.Dale.Sdk.AnalogIo.Input;
using Vion.Dale.Sdk.AnalogIo.Output;
using Vion.Dale.Sdk.AnalogIo.Test.TestHelpers;

namespace Vion.Dale.Sdk.AnalogIo.Test.Input
{
    /// <summary>
    ///     The face a block holds to read an analog input: what it raises, when, and what it does with a
    ///     message meant for another face.
    /// </summary>
    [TestClass]
    public class AnalogInputShould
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
            ContractHarness.Deliver(input, "ai0", new AnalogInputChanged(4.2));
            ContractHarness.Deliver(input, "ai0", new AnalogInputChanged(4.2));
            ContractHarness.Deliver(input, "ai0", new AnalogInputChanged(-12.5));

            // Assert — no deadband and no de-duplication here, unlike a service property's emission: a block
            // that wants edges compares for itself.
            CollectionAssert.AreEqual(new[] { 4.2, 4.2, -12.5 }, observed);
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
        [DataRow(1.02, InputFault.OutOfRange)]
        public void ReportFaultOfValueWhenInputChangedRaised(double value, InputFault fault)
        {
            // Arrange — the fault is read inside the handler, which is where a block decides whether to use the value.
            var input = _harness.Input();
            (double Value, InputFault? Fault)? observed = null;
            input.InputChanged += (_, raised) => observed = (raised, input.Fault);

            // Act
            ContractHarness.Deliver(input, "ai0", new AnalogInputChanged(value) { Fault = fault });

            // Assert
            Assert.AreEqual((value, fault), observed);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-011.2")]
        public void ReportNoFaultOnceStateCarriesNone()
        {
            // Arrange
            var input = _harness.Input();
            ContractHarness.Deliver(input, "ai0", new AnalogInputChanged(0) { Fault = InputFault.Error });
            InputFault? observed = InputFault.Error;
            input.InputChanged += (_, _) => observed = input.Fault;

            // Act
            ContractHarness.Deliver(input, "ai0", new AnalogInputChanged(4.2));

            // Assert
            Assert.IsNull(observed);
            Assert.IsNull(input.Fault);
        }

        /// <summary>
        ///     A premise test, citing no criterion: an implementation of the two faces written before they knew a fault
        ///     keeps loading through the members' default bodies. It reports no fault, and refuses to drive one rather
        ///     than driving a good value in its place.
        /// </summary>
        [TestMethod]
        public void FallBackToDefaultBodyWhenImplementationKnowsNoFault()
        {
            // Arrange
            IAnalogInput input = new InputWithoutFault();
            IAnalogInputProvider provider = new ProviderWithoutFault();

            // Act / Assert
            Assert.IsNull(input.Fault);
            Assert.ThrowsExactly<NotSupportedException>(() => provider.Drive(0, InputFault.Error));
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
            ContractHarness.Deliver(input, "ai0", new AnalogOutputChanged(4.2));

            // Assert
            Assert.AreEqual(0, raised);
        }

        private sealed class InputWithoutFault : IAnalogInput
        {
            public event EventHandler<double>? InputChanged
            {
                add { }

                remove { }
            }
        }

        private sealed class ProviderWithoutFault : IAnalogInputProvider
        {
            public void Drive(double value)
            {
            }
        }
    }
}