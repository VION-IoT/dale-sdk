using Moq;
using Vion.Dale.Sdk.TemperatureIo.Input;
using Vion.Dale.Sdk.TestKit;

namespace Vion.Dale.Sdk.TemperatureIo.TestKit.Test
{
    /// <summary>The verify helper this kit ships, with the tolerance rules of its comparison.</summary>
    [TestClass]
    public class LogicBlockTestContextExtensionsShould
    {
        private LogicBlockTestContext<SampleProviderLogicBlock> _context = null!;

        private SampleProviderLogicBlock _provider = null!;

        [TestInitialize]
        public void Initialize()
        {
            _provider = LogicBlockTestHelper.Create<SampleProviderLogicBlock>();
            _context = _provider.InitializeForTest();
        }

        [TestMethod]
        [TestProperty("spec", "AC-TKIT-007.1")]
        [DataRow(0.0)]
        [DataRow(21.4)]
        [DataRow(-12.5)]
        public void AssertInputProviderDroveValue(double value)
        {
            // Arrange / Act
            _provider.Measure(value);

            // Assert
            _context.VerifyTemperatureInputDriven(_provider.TemperatureInputProvider, value);
        }

        [TestMethod]
        [TestProperty("spec", "AC-TKIT-007.1")]
        public void MatchAnyFaceAndAnyValueWhenNoneNamed()
        {
            // Arrange / Act
            _provider.Measure(21.4);
            _provider.BreakSensor();

            // Assert
            _context.VerifyTemperatureInputDriven(times: Times.Exactly(2));
        }

        [TestMethod]
        [TestProperty("spec", "AC-TKIT-007.1")]
        public void CountNothingWhenBlockDroveNothing()
        {
            // Arrange / Act / Assert
            _context.VerifyTemperatureInputDriven(_provider.TemperatureInputProvider, times: Times.Never());
        }

        [TestMethod]
        [TestProperty("spec", "AC-TKIT-007.1")]
        public void RefuseInputProviderFaceOfForeignImplementation()
        {
            // Arrange / Act / Assert
            var thrown = Assert.ThrowsExactly<TestKitVerificationException>(() => _context.VerifyTemperatureInputDriven(new Mock<ITemperatureInputProvider>().Object));
            StringAssert.Contains(thrown.Message, "Unable to assert temperature input provider drive");
        }

        [TestMethod]
        [TestProperty("spec", "AC-TKIT-007.2")]
        [DataRow(3.5, 3.5, 0.0, DisplayName = "the exact value at no tolerance")]
        [DataRow(3.5, 3.9, 0.5, DisplayName = "inside the tolerance")]
        [DataRow(3.5, 4.0, 0.5, DisplayName = "exactly the tolerance apart")]
        [DataRow(3.5, 1e300, double.PositiveInfinity, DisplayName = "any value at an infinite tolerance")]
        [DataRow(-0.0, 0.0, 0.0, DisplayName = "a signed zero against an unsigned one")]
        [DataRow(double.NaN, double.NaN, 0.0, DisplayName = "not a number")]
        [DataRow(double.PositiveInfinity, double.PositiveInfinity, 0.0, DisplayName = "positive infinity")]
        [DataRow(double.NegativeInfinity, double.NegativeInfinity, 0.0, DisplayName = "negative infinity")]
        public void MatchValueWithinTolerance(double driven, double expected, double tolerance)
        {
            // Arrange
            _provider.Measure(driven);

            // Act / Assert
            _context.VerifyTemperatureInputDriven(_provider.TemperatureInputProvider, expected, tolerance);
        }

        [TestMethod]
        [TestProperty("spec", "AC-TKIT-007.2")]
        [DataRow(4.0, DisplayName = "a near miss")]
        [DataRow(3.4, DisplayName = "a near miss below")]
        public void RejectOtherValueAtDefaultTolerance(double expected)
        {
            // Arrange
            _provider.Measure(3.5);

            // Act / Assert
            Assert.ThrowsExactly<TestKitVerificationException>(() => _context.VerifyTemperatureInputDriven(_provider.TemperatureInputProvider, expected));
        }

        [TestMethod]
        [TestProperty("spec", "AC-TKIT-007.2")]
        public void RejectValueOutsideExplicitTolerance()
        {
            // Arrange
            _provider.Measure(3.5);

            // Act / Assert
            Assert.ThrowsExactly<TestKitVerificationException>(() => _context.VerifyTemperatureInputDriven(_provider.TemperatureInputProvider, 4.1, 0.5));
        }

        [TestMethod]
        [TestProperty("spec", "AC-TKIT-007.3")]
        [DataRow(double.NaN, "NaN")]
        [DataRow(-1.0, "-1")]
        public void RefuseNegativeOrNonFiniteTolerance(double tolerance, string rendered)
        {
            // Arrange
            _provider.Measure(3.5);

            // Act / Assert
            var thrown = Assert.ThrowsExactly<TestKitVerificationException>(() => _context.VerifyTemperatureInputDriven(_provider.TemperatureInputProvider, 3.5, tolerance));
            Assert.AreEqual($"A verification tolerance must be a number of at least zero, but was {rendered}.", thrown.Message);
        }
    }
}
