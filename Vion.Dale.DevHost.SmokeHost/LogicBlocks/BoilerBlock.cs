using Microsoft.Extensions.Logging;
using Vion.Contracts.Hw;
using Vion.Dale.Sdk.Core;
using Vion.Dale.Sdk.TemperatureIo.Input;

namespace Vion.Dale.DevHost.SmokeHost.LogicBlocks
{
    /// <summary>
    ///     The fixture's <b>temperature</b> consumer: it heats while its boiler is too cold, and stops as soon as the
    ///     sensor reports a fault. The value beside an error is 0, so a block that read the value alone would heat on
    ///     a broken sensor.
    /// </summary>
    [LogicBlock(Name = "Boiler", Icon = "temp-hot-line")]
    public class BoilerBlock : LogicBlockBase
    {
        private const double TargetCelsius = 60;

        [ServiceProviderContractBinding(DefaultName = "Boilertemperatur")]
        public ITemperatureInput Sensor { get; private set; }

        /// <summary>The last good reading; a faulted value does not replace it.</summary>
        [ServiceProperty(Title = "Boilertemperatur", Unit = "°C")]
        [Presentation(Group = PropertyGroup.Status, Importance = Importance.Primary)]
        public double Temperature { get; private set; }

        [ServiceProperty(Title = "Fehler Boilertemperatur")]
        [Presentation(Group = PropertyGroup.Status)]
        public InputFault? TemperatureFault { get; private set; }

        [ServiceProperty(Title = "Heizt")]
        [Presentation(Group = PropertyGroup.Status, Importance = Importance.Primary)]
        public bool IsHeating { get; private set; }

        public BoilerBlock(ILogger logger) : base(logger)
        {
        }

        /// <inheritdoc />
        protected override void Ready()
        {
            Sensor.InputChanged += (_, celsius) =>
                                   {
                                       TemperatureFault = Sensor.Fault;
                                       if (TemperatureFault != null)
                                       {
                                           IsHeating = false;
                                           return;
                                       }

                                       Temperature = celsius;
                                       IsHeating = celsius < TargetCelsius;
                                   };
        }
    }
}
