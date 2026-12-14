using Vion.Contracts.Hw;
using Vion.Dale.Sdk.Core;

namespace Vion.Dale.Sdk.TemperatureIo.Input
{
    /// <summary>
    ///     Message from the <see cref="TemperatureInputHandler" /> to a LogicBlock IO to notify about a temperature input
    ///     change.
    /// </summary>
    [PublicApi]
    public readonly record struct TemperatureInputChanged(double Value)
    {
        /// <summary>Why the value is not good, or null while it is.</summary>
        public InputFault? Fault { get; init; }
    }
}