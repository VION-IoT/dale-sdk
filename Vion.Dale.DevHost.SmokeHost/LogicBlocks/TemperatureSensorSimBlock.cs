using Microsoft.Extensions.Logging;
using Vion.Contracts.Hw;
using Vion.Dale.Sdk.Core;
using Vion.Dale.Sdk.TemperatureIo.Input;

namespace Vion.Dale.DevHost.SmokeHost.LogicBlocks
{
    /// <summary>
    ///     The fixture's simulated temperature sensor: it drives what <see cref="Measured" /> says, or an error while
    ///     <see cref="Broken" /> is on. Edge-only from a timer, like <see cref="IdealIoBlock" />.
    /// </summary>
    [LogicBlock(Name = "Temperature Sensor Sim", Icon = "cpu-line")]
    public class TemperatureSensorSimBlock : LogicBlockBase
    {
        private (double Celsius, bool Broken)? _lastDriven;

        [ServiceProviderContractBinding(DefaultName = "Fühler")]
        public ITemperatureInputProvider SensorChannel { get; private set; }

        [ServiceProperty(Title = "Gemessene Temperatur", Unit = "°C")]
        [Presentation(Group = PropertyGroup.Configuration, Importance = Importance.Primary)]
        public double Measured { get; set; } = 20;

        [ServiceProperty(Title = "Fühler defekt")]
        [Presentation(Group = PropertyGroup.Configuration, Importance = Importance.Primary)]
        public bool Broken { get; set; }

        public TemperatureSensorSimBlock(ILogger logger) : base(logger)
        {
        }

        [Timer(1)]
        public void OnTick()
        {
            if (_lastDriven == (Measured, Broken))
            {
                return;
            }

            _lastDriven = (Measured, Broken);
            if (Broken)
            {
                SensorChannel.Drive(0, InputFault.Error);
            }
            else
            {
                SensorChannel.Drive(Measured);
            }
        }

        /// <inheritdoc />
        protected override void Ready()
        {
        }
    }
}
