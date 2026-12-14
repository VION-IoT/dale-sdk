using System;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Vion.Dale.Sdk.AnalogIo.TestKit;
using Vion.Dale.Sdk.Core;
using Vion.Dale.Sdk.TestKit;
using Vion.Examples.Energy.LogicBlocks;
using Vion.Examples.Energy.Services;
using Xunit;

namespace Vion.Examples.Energy.Test
{
    public class PhotovoltaicsSimulationShould
    {
        private readonly Mock<IMeteoService> _meteoServiceMock = new();

        private readonly PhotovoltaicsSimulation _sut;

        private readonly LogicBlockTestContext<PhotovoltaicsSimulation> _testContext;

        private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026,
                                                                                 1,
                                                                                 1,
                                                                                 12,
                                                                                 0,
                                                                                 0,
                                                                                 TimeSpan.Zero));

        private Action<WeatherData>? _updateWeather;

        public PhotovoltaicsSimulationShould()
        {
            _meteoServiceMock.Setup(service => service.Subscribe(It.IsAny<LogicBlockBase>(),
                                                                 It.IsAny<double>(),
                                                                 It.IsAny<double>(),
                                                                 WeatherVariables.ShortwaveRadiation,
                                                                 It.IsAny<Action<WeatherData>>(),
                                                                 It.IsAny<Action<Exception>?>()))
                             .Callback((LogicBlockBase _,
                                        double _,
                                        double _,
                                        WeatherVariables _,
                                        Action<WeatherData> update,
                                        Action<Exception>? _) => _updateWeather = update)
                             .Returns(new Mock<IMeteoSubscription>().Object);

            _sut = new PhotovoltaicsSimulation(_timeProvider, _meteoServiceMock.Object, new Mock<IGeolocationService>().Object, LogicBlockTestHelper.CreateLoggerMock().Object);
            _testContext = _sut.InitializeForTest();
        }

        // The default panel peaks at 7 kW, reached at 350 W/m².
        [Theory]
        [InlineData(175, 0.5)]
        [InlineData(700, 1)]
        public void OnTimer_SetActivePowerOutputToShareOfPeakPower(double radiation, double expectedShare)
        {
            // Arrange
            _sut.OnTimer();
            _updateWeather!(new WeatherData { ShortwaveRadiation = radiation });
            _timeProvider.Advance(TimeSpan.FromSeconds(5));

            // Act
            _sut.OnTimer();

            // Assert
            _testContext.VerifyAnalogOutputSet(_sut.ActivePowerPercentageOutput, expectedShare, 0.001);
        }
    }
}