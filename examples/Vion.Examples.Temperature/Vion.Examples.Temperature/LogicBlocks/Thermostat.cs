using Microsoft.Extensions.Logging;
using Vion.Contracts.Hw;
using Vion.Dale.Sdk.Core;
using Vion.Dale.Sdk.DigitalIo.Output;
using Vion.Dale.Sdk.TemperatureIo.Input;

namespace Vion.Examples.Temperature.LogicBlocks
{
    [LogicBlock(Name = "Thermostat", Icon = "temp-hot-line")]
    public class Thermostat : LogicBlockBase
    {
        private readonly ILogger _logger;

        private bool _inputReceived;

        private double _setpoint = 21;

        public ITemperatureInput TemperatureInput { get; set; }

        public IDigitalOutput HeaterOutput { get; set; }

        [ServiceProperty(Title = "Solltemperatur", Unit = "°C")]
        [Presentation(Group = PropertyGroup.Configuration)]
        public double Setpoint
        {
            get => _setpoint;

            set
            {
                _setpoint = value;
                if (_inputReceived)
                {
                    UpdateHeater();
                }
            }
        }

        /// <summary>The last good reading; a value that is not good does not replace it.</summary>
        [ServiceProperty(Title = "Temperatur", Unit = "°C")]
        [Presentation(Group = PropertyGroup.Status, Importance = Importance.Primary)]
        public double Temperature { get; private set; }

        [ServiceProperty(Title = "Fehler Temperatur")]
        [Presentation(Group = PropertyGroup.Status, Importance = Importance.Primary)]
        public InputFault? TemperatureFault { get; private set; }

        [ServiceProperty(Title = "Heizt")]
        [Presentation(Group = PropertyGroup.Status, Importance = Importance.Primary)]
        public bool IsHeating { get; private set; }

        public Thermostat(ILogger logger) : base(logger)
        {
            _logger = logger;
        }

        /// <inheritdoc />
        protected override void Ready()
        {
            TemperatureInput.InputChanged += TemperatureInput_InputChanged;
        }

        private void TemperatureInput_InputChanged(object sender, double celsius)
        {
            // The event fires for a value that is not good too, and the value alone does not say so: beside
            // InputFault.Error it is 0, not a measurement. A thermostat that skipped this check would read it
            // as 0 °C and heat without end on a broken sensor.
            TemperatureFault = TemperatureInput.Fault;
            if (TemperatureFault == null)
            {
                Temperature = celsius;
            }

            _inputReceived = true;
            UpdateHeater();
        }

        private void UpdateHeater()
        {
            IsHeating = TemperatureFault == null && Temperature < Setpoint;
            _logger.LogInformation("Setting heater output to {Value}", IsHeating);
            HeaterOutput.Set(IsHeating);
        }
    }
}