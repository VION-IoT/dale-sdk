using Vion.Contracts.Hw;
using Vion.Dale.Sdk.Configuration.Contract;
using Vion.Dale.Sdk.Core;

namespace Vion.Dale.Sdk.TemperatureIo.Input
{
    /// <summary>
    ///     The provider side of a temperature input: a simulator binds it to drive the value a
    ///     <see cref="ITemperatureInput" /> observes.
    /// </summary>
    /// <remarks>
    ///     Development and bench surface only. It stands in for the hardware a temperature input would read, so a
    ///     configuration binding it is refused by the production runtime — bind it from simulator blocks, never
    ///     from a block meant to run on a device. Call <see cref="Drive(double)" /> whenever the simulated signal
    ///     changes; the direction is one-way, so there is nothing to receive back. A value is in degrees
    ///     Celsius.
    /// </remarks>
    [PublicApi]
    [ServiceProviderContractType("TemperatureInputProvider", Consumers = LinkMultiplicity.ZeroOrOne, DevelopmentOnly = true)]
    public interface ITemperatureInputProvider
    {
        /// <summary>Drives the value the temperature input observes.</summary>
        /// <param name="value">The temperature the simulated sensor now measures, in degrees Celsius.</param>
        void Drive(double value);

        /// <summary>Drives a value that is not good, with the reason the temperature input reports beside it.</summary>
        /// <param name="value">The value beside the fault: 0 beside <c>InputFault.Error</c>, as a service provider sends it.</param>
        /// <param name="fault">Why the value is not good.</param>
        void Drive(double value, InputFault fault);
    }
}