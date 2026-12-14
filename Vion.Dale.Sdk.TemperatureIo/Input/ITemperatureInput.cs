using System;
using Vion.Contracts.Hw;
using Vion.Dale.Sdk.Configuration.Contract;
using Vion.Dale.Sdk.Core;

namespace Vion.Dale.Sdk.TemperatureIo.Input
{
    /// <summary>
    ///     Represents a temperature input that can be used to communicate with hardware.
    /// </summary>
    /// <remarks>
    ///     A value is in degrees Celsius, as measured. The value alone never says that it is not good: look at
    ///     <see cref="Fault" /> before using it. Beside <c>InputFault.Error</c> the value is 0 and is not a
    ///     measurement, so a block that skips the check takes it for 0 °C. Beside <c>InputFault.OutOfRange</c> it is
    ///     what was measured, or the range's end where the hardware clamps, so it shows which side; a broken wire can
    ///     look like this. <see cref="InputChanged" /> is raised for such a value too.
    /// </remarks>
    [PublicApi]
    [ServiceProviderContractType("TemperatureInput")]
    public interface ITemperatureInput
    {
        /// <summary>
        ///     Occurs when the temperature input state changes.
        /// </summary>
        event EventHandler<double>? InputChanged;

        /// <summary>
        ///     Why the last value received is not good, or null while it is and before the first one.
        /// </summary>
        InputFault? Fault { get; }
    }
}