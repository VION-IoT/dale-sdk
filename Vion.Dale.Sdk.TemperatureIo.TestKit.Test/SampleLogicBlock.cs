using System.Collections.Generic;
using Microsoft.Extensions.Logging;
using Vion.Contracts.Hw;
using Vion.Dale.Sdk.Core;
using Vion.Dale.Sdk.TemperatureIo.Input;

namespace Vion.Dale.Sdk.TemperatureIo.TestKit.Test
{
    /// <summary>The consumer-side fixture: it records what its input reported, with the fault it read beside it.</summary>
    public class SampleLogicBlock : LogicBlockBase
    {
        public ITemperatureInput TemperatureInput { get; set; } = null!;

        /// <summary>Every value the input's change event carried, with the fault the input reported at that moment.</summary>
        public List<(double Value, InputFault? Fault)> Readings { get; } = [];

        public SampleLogicBlock(ILogger logger) : base(logger)
        {
        }

        protected override void Ready()
        {
            TemperatureInput.InputChanged += (_, value) => Readings.Add((value, TemperatureInput.Fault));
        }
    }
}
