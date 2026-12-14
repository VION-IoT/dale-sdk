using Microsoft.Extensions.Logging;
using Vion.Contracts.Hw;
using Vion.Dale.Sdk.Core;
using Vion.Dale.Sdk.TemperatureIo.Input;

namespace Vion.Dale.Sdk.TemperatureIo.TestKit.Test
{
    /// <summary>A simulator block: it drives the temperature it is told to measure, or a broken sensor.</summary>
    public class SampleProviderLogicBlock : LogicBlockBase
    {
        public ITemperatureInputProvider TemperatureInputProvider { get; set; } = null!;

        public SampleProviderLogicBlock(ILogger logger) : base(logger)
        {
        }

        public void Measure(double celsius)
        {
            TemperatureInputProvider.Drive(celsius);
        }

        public void BreakSensor()
        {
            TemperatureInputProvider.Drive(0, InputFault.Error);
        }

        protected override void Ready()
        {
        }
    }
}
