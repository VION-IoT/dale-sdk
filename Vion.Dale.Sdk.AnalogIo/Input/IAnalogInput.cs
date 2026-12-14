using System;
using Vion.Contracts.Hw;
using Vion.Dale.Sdk.Configuration.Contract;
using Vion.Dale.Sdk.Core;

namespace Vion.Dale.Sdk.AnalogIo.Input
{
    /// <summary>
    ///     Represents an analog input that can be used to communicate with hardware.
    /// </summary>
    /// <remarks>
    ///     A value is a share of the signal's nominal range: 0 is its lower end and 1 its upper end, so on a 4 to 20 mA
    ///     input 0 is 4 mA and 1 is 20 mA. On a range through zero, such as -10 to 10 V, 0 is 0 V and the value runs
    ///     from -1 to 1. A reading past the range arrives as measured, such as 1.02. What 0 and 1 stand for, such as
    ///     0 to 10 bar, is the block's to know, and so is a sensor whose span is not the terminal's. The value alone
    ///     never says that it is not good: look at <see cref="Fault" /> before using it. Beside
    ///     <c>InputFault.Error</c> the value is 0 and is not a measurement. Beside <c>InputFault.OutOfRange</c> it is
    ///     what was measured, or the range's end where the hardware clamps, so it shows which side; a broken wire can
    ///     look like this. <see cref="InputChanged" /> is raised for such a value too.
    /// </remarks>
    [PublicApi]
    [ServiceProviderContractType("AnalogInput")]
    public interface IAnalogInput
    {
        /// <summary>
        ///     Occurs when the analog input state changes.
        /// </summary>
        event EventHandler<double>? InputChanged;

        /// <summary>
        ///     Why the last value received is not good, or null while it is and before the first one.
        /// </summary>
        InputFault? Fault
        {
            get => null;
        }
    }
}