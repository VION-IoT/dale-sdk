using System;
using Moq;
using Vion.Contracts.Hw;
using Vion.Dale.Sdk.TemperatureIo.Input;
using Vion.Dale.Sdk.TestKit;

namespace Vion.Dale.Sdk.TemperatureIo.TestKit.Test
{
    /// <summary>The raise helper this kit ships, for a good value and for one with a fault beside it.</summary>
    [TestClass]
    public class ITemperatureInputExtensionsShould
    {
        private SampleLogicBlock _sut = null!;

        [TestInitialize]
        public void Initialize()
        {
            _sut = LogicBlockTestHelper.Create<SampleLogicBlock>();
            _sut.InitializeForTest();
        }

        [TestMethod]
        [TestProperty("spec", "AC-TKIT-006.1")]
        [DataRow(0.0)]
        [DataRow(21.4)]
        [DataRow(-12.5)]
        public void RaiseInputChangedCarryingValue(double value)
        {
            // Arrange — the input starts on a fault, so a raise that left it behind would show.
            _sut.TemperatureInput.RaiseInputChanged(0, InputFault.Error);
            _sut.Readings.Clear();

            // Act
            _sut.TemperatureInput.RaiseInputChanged(value);

            // Assert
            CollectionAssert.AreEqual(new (double, InputFault?)[] { (value, null) }, _sut.Readings);
        }

        [TestMethod]
        [TestProperty("spec", "AC-TKIT-006.1")]
        [DataRow(0.0, InputFault.Error)]
        [DataRow(850.1, InputFault.OutOfRange)]
        public void RaiseInputChangedWithFaultBesideValue(double value, InputFault fault)
        {
            // Arrange / Act
            _sut.TemperatureInput.RaiseInputChanged(value, fault);

            // Assert
            CollectionAssert.AreEqual(new (double, InputFault?)[] { (value, fault) }, _sut.Readings);
        }

        [TestMethod]
        [TestProperty("spec", "AC-TKIT-006.2")]
        public void RefuseNullInputFace()
        {
            // Arrange / Act / Assert
            Assert.ThrowsExactly<ArgumentNullException>(() => ((ITemperatureInput)null!).RaiseInputChanged(1.0));
            Assert.ThrowsExactly<ArgumentNullException>(() => ((ITemperatureInput)null!).RaiseInputChanged(0, InputFault.Error));
        }

        [TestMethod]
        [TestProperty("spec", "AC-TKIT-006.2")]
        public void RefuseInputFaceOfForeignImplementation()
        {
            // Arrange / Act / Assert
            var thrown = Assert.ThrowsExactly<InvalidOperationException>(() => new Mock<ITemperatureInput>().Object.RaiseInputChanged(1.0));
            StringAssert.Contains(thrown.Message, "Unable to raise InputChanged");
        }
    }
}
