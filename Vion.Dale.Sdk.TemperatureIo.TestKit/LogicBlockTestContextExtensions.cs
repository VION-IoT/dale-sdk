using System;
using System.Globalization;
using Moq;
using Vion.Dale.Sdk.TemperatureIo.Input;
using Vion.Dale.Sdk.Core;
using Vion.Dale.Sdk.TestKit;

namespace Vion.Dale.Sdk.TemperatureIo.TestKit
{
    /// <summary>
    ///     Extension methods to verify temperature input messages in test contexts.
    /// </summary>
    [PublicApi]
    public static class LogicBlockTestContextExtensions
    {
        /// <summary>
        ///     Assert that the specified temperature input provider drove the given value.
        /// </summary>
        /// <typeparam name="TLogicBlock">The type of logic block being tested.</typeparam>
        /// <param name="testContext">The test context for the logic block.</param>
        /// <param name="temperatureInputProvider">The temperature input provider to verify, or null to verify any.</param>
        /// <param name="value">The expected temperature in degrees Celsius, or null to skip value verification.</param>
        /// <param name="tolerance">The inclusive tolerance for the value comparison; the default of 0 means exact equality.</param>
        /// <param name="times">The expected number of drives, or null for once.</param>
        public static void VerifyTemperatureInputDriven<TLogicBlock>(this LogicBlockTestContext<TLogicBlock> testContext,
                                                                     ITemperatureInputProvider? temperatureInputProvider = null,
                                                                     double? value = null,
                                                                     double tolerance = 0,
                                                                     Times? times = null)
            where TLogicBlock : LogicBlockBase
        {
            string? identifier = null;
            if (temperatureInputProvider != null)
            {
                if (temperatureInputProvider is not TemperatureInputProvider temperatureInputProviderImplementation)
                {
                    throw new TestKitVerificationException("Unable to assert temperature input provider drive");
                }

                identifier = temperatureInputProviderImplementation.Identifier;
            }

            EnsureUsableTolerance(tolerance);
            testContext.VerifyContractMessageSent<TemperatureInputChanged>("TemperatureInputProvider", identifier, m => Matches(m.Value, value, tolerance), times);
        }

        /// <summary>
        ///     Bit equality first, then the tolerance band. The difference comparison alone is false for a
        ///     non-number against itself and for either infinity against itself at every tolerance, and a
        ///     block can write any of the three — so a value it wrote has to be assertable. A signed zero
        ///     matches an unsigned one either way.
        /// </summary>
        private static bool Matches(double actual, double? expected, double tolerance)
        {
            return expected == null || actual.Equals(expected.Value) || Math.Abs(actual - expected.Value) <= tolerance;
        }

        /// <summary>
        ///     A tolerance is a width, so it is a number of at least zero. A non-number or a negative one
        ///     makes the band empty and rejects even an exact value, which no caller can mean; an infinite
        ///     tolerance is a legal width that admits every finite value.
        /// </summary>
        private static void EnsureUsableTolerance(double tolerance)
        {
            if (double.IsNaN(tolerance) || tolerance < 0)
            {
                throw new TestKitVerificationException(string.Format(CultureInfo.InvariantCulture,
                                                                     "A verification tolerance must be a number of at least zero, but was {0}.",
                                                                     tolerance));
            }
        }
    }
}