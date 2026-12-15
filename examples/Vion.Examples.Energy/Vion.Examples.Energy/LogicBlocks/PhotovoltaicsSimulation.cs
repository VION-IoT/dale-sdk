using System;
using Microsoft.Extensions.Logging;
using Vion.Dale.Sdk.AnalogIo.Output;
using Vion.Dale.Sdk.Core;
using Vion.Examples.Energy.Contracts;
using Vion.Examples.Energy.Services;
using Vion.Examples.Energy.Utils;

namespace Vion.Examples.Energy.LogicBlocks
{
    [LogicBlock(Name = "Photovoltaik Simulation", Icon = "sun-line")]
    [LogicBlockInterfaceBinding(typeof(IObservableElectricitySupplier), Multiplicity = LinkMultiplicity.ExactlyOne)]
    public class PhotovoltaicsSimulation : LogicBlockBase, IObservableElectricitySupplier
    {
        private readonly IGeolocationService _geolocationService;

        private readonly ILogger _logger;

        private readonly IMeteoService _meteoService;

        private readonly TimeProvider _timeProvider;

        private DateTime? _lastUpdateTime;

        private string _locationName = "Winterthur, Switzerland";

        private IMeteoSubscription? _shortwaveRadiationSubscription;

        [ServiceProviderContractBinding(DefaultName = "Auslastung")]
        public IAnalogOutput ActivePowerPercentageOutput { get; private set; }

        [ServiceProperty(Title = "Fläche", Unit = "m²")]
        [Presentation(Group = PropertyGroup.Configuration)]
        public double PanelArea { get; set; } = 100;

        [ServiceProperty(Title = "Wirkungsgrad", Unit = "Faktor")]
        [Presentation(Group = PropertyGroup.Configuration)]
        public double PanelEfficiency { get; set; } = 0.2;

        [ServiceProperty(Title = "Maximale Kurzwellenstrahlung", Unit = "W/m²")]
        [Presentation(Group = PropertyGroup.Configuration)]
        public double MaxShortwaveRadiation { get; set; } = 350;

        [ServiceProperty(Title = "Maximale Wirkleistung", Unit = "kW")]
        [Presentation(Group = PropertyGroup.Status)]
        public double PeakActivePower
        {
            get => PanelArea * PanelEfficiency * MaxShortwaveRadiation / 1000; // Convert W to kW
        }

        [ServiceProperty(Title = "Kurzwellenstrahlung", Unit = "W/m²")]
        [Presentation(Group = PropertyGroup.Status)]
        public double ShortwaveRadiation { get; private set; }

        [ServiceProperty(Title = "Ort")]
        [Presentation(Group = PropertyGroup.Identity)]
        public string LocationName
        {
            get => _locationName;

            set
            {
                if (_locationName != value) // on change
                {
                    _locationName = value;

                    // Update latitude and longitude based on the new location name
                    SetLocationByName(value);
                }
            }
        }

        [ServiceProperty(Title = "Geografische Breite", Unit = "deg")]
        [Persistent]
        [Presentation(Group = PropertyGroup.Identity)]
        public double Latitude { get; private set; } = 47.4991723; // Winterthur, Switzerland latitude

        [ServiceProperty(Title = "Geografishe Länge", Unit = "deg")]
        [Persistent]
        [Presentation(Group = PropertyGroup.Identity)]
        public double Longitude { get; private set; } = 8.7291498; // Winterthur, Switzerland longitude

        [ServiceProperty(Title = "Wirkleistung", Unit = "kW")]
        [ServiceMeasuringPoint]
        [Presentation(Group = PropertyGroup.Status, Importance = Importance.Primary)]
        public double ActivePowerSupplying { get; private set; }

        [Persistent]
        [ServiceProperty(Title = "Zählerstand Gesamterzeugung Total", Unit = "kWh")]
        [ServiceMeasuringPoint(Kind = MeasuringPointKind.TotalIncreasing)]
        [Presentation(Group = PropertyGroup.Metric, Importance = Importance.Secondary)]
        public double EnergySuppliedTotal { get; private set; }

        public PhotovoltaicsSimulation(TimeProvider timeProvider, IMeteoService meteoService, IGeolocationService geolocationService, ILogger logger) : base(logger)
        {
            _timeProvider = timeProvider;
            _meteoService = meteoService;
            _geolocationService = geolocationService;
            _logger = logger;
        }

        /// <inheritdoc />
        public ObservableElectricitySupplierContract.DataResponse HandleRequest(ObservableElectricitySupplierContract.DataRequest request)
        {
            return new ObservableElectricitySupplierContract.DataResponse(_timeProvider.GetUtcNow().UtcDateTime, ActivePowerSupplying, EnergySuppliedTotal);
        }

        [Timer(5)]
        public void OnTimer()
        {
            var currentTime = _timeProvider.GetUtcNow().UtcDateTime;
            if (_lastUpdateTime.HasValue)
            {
                _shortwaveRadiationSubscription?.RequestUpdate();

                // Calculate actual power: Area (m²) * Shortwave Radiation (W/m²) * Efficiency
                var newActivePower = PanelArea * ShortwaveRadiation * PanelEfficiency / 1000; // Convert W to kW

                // Calculate energy as integral of power over time
                var energyIncrement = EnergyCalculator.CalculateEnergyIncrement(ActivePowerSupplying, newActivePower, _lastUpdateTime.Value, currentTime);

                EnergySuppliedTotal += energyIncrement;
                ActivePowerSupplying = newActivePower;

                // An analog output takes a share of its range, 0 to 1. The name stays, because topologies map it.
                ActivePowerPercentageOutput.Set(Math.Clamp(PeakActivePower > 0 ? ActivePowerSupplying / PeakActivePower : 0, 0, 1));

                _logger.LogDebug("Energy increment: {EnergyInc:F6} kWh", energyIncrement);

                _logger.LogInformation("Solar radiation: {Radiation} W/m², Active power: {Power:F3} kW, Total energy: {Energy:F3} kWh",
                                       ShortwaveRadiation,
                                       ActivePowerSupplying,
                                       EnergySuppliedTotal);
            }

            _lastUpdateTime = currentTime;

            this.SendStateUpdate(new ObservableElectricitySupplierContract.GridEffectStateUpdate(ActivePowerSupplying * -1));
        }

        /// <inheritdoc />
        protected override void Ready()
        {
            _shortwaveRadiationSubscription = _meteoService.Subscribe(this,
                                                                      Latitude,
                                                                      Longitude,
                                                                      WeatherVariables.ShortwaveRadiation,
                                                                      data =>
                                                                      {
                                                                          ShortwaveRadiation = data.ShortwaveRadiation ?? 0;
                                                                          _logger.LogInformation("Radiation updated: {Radiation} W/m² (from cache: {FromCache})",
                                                                                                 data.ShortwaveRadiation,
                                                                                                 data.FromCache);
                                                                      },
                                                                      error => { _logger.LogError(error, "Failed to get radiation data"); });
        }

        protected override void Starting()
        {
            this.SendStateUpdate(new ObservableElectricitySupplierContract.StateUpdate(PeakActivePower));
        }

        private void SetLocationByName(string cityName)
        {
            _geolocationService.GetCoordinates(this,
                                               cityName,
                                               coordinates =>
                                               {
                                                   Latitude = coordinates.Latitude;
                                                   Longitude = coordinates.Longitude;

                                                   _logger.LogInformation("Location updated to '{CityName}': Lat={Latitude:F6}, Lon={Longitude:F6}", cityName, Latitude, Longitude);
                                               },
                                               error => { _logger.LogError(error, "Error getting coordinates for city '{CityName}'", cityName); });
        }
    }
}