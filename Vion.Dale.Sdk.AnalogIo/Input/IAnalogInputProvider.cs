using System;
using Vion.Contracts.Hw;
using Vion.Dale.Sdk.Configuration.Contract;
using Vion.Dale.Sdk.Core;

namespace Vion.Dale.Sdk.AnalogIo.Input
{
    /// <summary>
    ///     The provider side of an analog input: a simulator binds it to drive the value a
    ///     <see cref="IAnalogInput" /> observes.
    /// </summary>
    /// <remarks>
    ///     Development and bench surface only. It stands in for the hardware an analog input would read, so a
    ///     configuration binding it is refused by the production runtime — bind it from simulator blocks, never
    ///     from a block meant to run on a device. Call <see cref="Drive(double)" /> whenever the simulated signal
    ///     changes; the direction is one-way, so there is nothing to receive back. A value is on the scale of
    ///     <see cref="IAnalogInput" />: 0 to 1 of the signal's range.
    /// </remarks>
    [PublicApi]
    [ServiceProviderContractType("AnalogInputProvider", Consumers = LinkMultiplicity.ZeroOrOne, DevelopmentOnly = true)]
    public interface IAnalogInputProvider
    {
        /// <summary>Drives the value the analog input observes.</summary>
        /// <param name="value">The value the simulated signal now carries.</param>
        void Drive(double value);

        /// <summary>Drives a value that is not good, with the reason the analog input reports beside it.</summary>
        /// <param name="value">The value beside the fault: 0 beside <c>InputFault.Error</c>, as a service provider sends it.</param>
        /// <param name="fault">Why the value is not good.</param>
        /// <exception cref="NotSupportedException">The implementation cannot drive a fault.</exception>
        void Drive(double value, InputFault fault)
        {
            // Falling back to Drive(value) would hand the input a good value in place of the fault.
            throw new NotSupportedException("This analog input provider cannot drive a fault.");
        }
    }
}