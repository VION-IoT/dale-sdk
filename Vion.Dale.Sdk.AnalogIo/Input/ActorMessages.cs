using Vion.Contracts.Hw;
using Vion.Dale.Sdk.Core;

namespace Vion.Dale.Sdk.AnalogIo.Input
{
    /// <summary>
    ///     Message from the <see cref="AnalogInputHandler" /> to a LogicBlock IO to notify about an analog input change.
    /// </summary>
    [PublicApi]
    public readonly record struct AnalogInputChanged(double Value)
    {
        /// <summary>Why the value is not good, or null while it is.</summary>
        public InputFault? Fault { get; init; }
    }
}