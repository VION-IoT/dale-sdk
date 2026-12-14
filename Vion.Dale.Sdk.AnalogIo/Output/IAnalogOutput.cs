using System;
using Vion.Dale.Sdk.Configuration.Contract;
using Vion.Dale.Sdk.Core;

namespace Vion.Dale.Sdk.AnalogIo.Output
{
    /// <summary>
    ///     Represents an analog output that can be used to communicate with hardware.
    /// </summary>
    /// <remarks>
    ///     A value is a share of the signal's nominal range: 0 is its lower end and 1 its upper end, so on a 0 to 10 V
    ///     output 0 is 0 V and 1 is 10 V. On a range through zero, such as -10 to 10 V, 0 is 0 V and the value runs
    ///     from -1 to 1. Keep a value inside the range: a service provider refuses one outside it, and the block is
    ///     not told.
    /// </remarks>
    [PublicApi]
    [ServiceProviderContractType("AnalogOutput", Consumers = LinkMultiplicity.ZeroOrOne)]
    public interface IAnalogOutput
    {
        /// <summary>
        ///     Occurs when the analog output state changes.
        /// </summary>
        event EventHandler<double>? OutputChanged;

        /// <summary>
        ///     Sets the analog output to the specified value.
        /// </summary>
        /// <param name="value">The value to set the analog output to.</param>
        void Set(double value);
    }
}