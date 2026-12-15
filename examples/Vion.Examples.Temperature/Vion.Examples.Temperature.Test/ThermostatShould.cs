using System;
using System.Collections.Generic;
using Moq;
using Vion.Contracts.Hw;
using Vion.Dale.Sdk.DigitalIo.TestKit;
using Vion.Dale.Sdk.TemperatureIo.TestKit;
using Vion.Dale.Sdk.TestKit;
using Vion.Examples.Temperature.LogicBlocks;
using Xunit;

namespace Vion.Examples.Temperature.Test
{
    public class ThermostatShould
    {
        public ThermostatShould()
        {
            _sut = new Thermostat(LogicBlockTestHelper.CreateLoggerMock().Object);
            _testContext = _sut.CreateTestContext().Build();
        }

        private readonly LogicBlockTestContext<Thermostat> _testContext;

        private readonly Thermostat _sut;

        public static IEnumerable<object[]> Faults()
        {
            foreach (var fault in Enum.GetValues(typeof(InputFault)))
            {
                yield return new[] { fault };
            }
        }

        [Theory]
        [InlineData(21)]
        [InlineData(25)]
        public void TemperatureInput_AtOrAboveSetpoint_TurnHeaterOff(double celsius)
        {
            // Arrange
            _sut.Setpoint = 21;

            // Act
            _sut.TemperatureInput.RaiseInputChanged(celsius);

            // Assert
            _testContext.VerifyDigitalOutputSet(_sut.HeaterOutput, false);
            Assert.False(_sut.IsHeating);
        }

        [Theory]
        [MemberData(nameof(Faults))]
        public void TemperatureInput_WithFault_TurnHeaterOff(InputFault fault)
        {
            // Arrange
            _sut.Setpoint = 21;
            _sut.TemperatureInput.RaiseInputChanged(18.5);
            _testContext.ClearRecordedMessages();

            // Act
            _sut.TemperatureInput.RaiseInputChanged(0, fault);

            // Assert
            _testContext.VerifyDigitalOutputSet(_sut.HeaterOutput, false);
            Assert.False(_sut.IsHeating);
        }

        [Theory]
        [MemberData(nameof(Faults))]
        public void TemperatureInput_WithFaultBeforeFirstGoodValue_TurnHeaterOff(InputFault fault)
        {
            // Arrange
            _sut.Setpoint = 21;

            // Act
            _sut.TemperatureInput.RaiseInputChanged(0, fault);

            // Assert
            _testContext.VerifyDigitalOutputSet(_sut.HeaterOutput, false);
            Assert.False(_sut.IsHeating);
        }

        [Theory]
        [MemberData(nameof(Faults))]
        public void TemperatureInput_WithFault_ShowFault(InputFault fault)
        {
            // Arrange

            // Act
            _sut.TemperatureInput.RaiseInputChanged(0, fault);

            // Assert
            Assert.Equal(fault, _sut.TemperatureFault);
        }

        [Fact]
        public void Setpoint_RaisedAboveTemperature_TurnHeaterOn()
        {
            // Arrange
            _sut.Setpoint = 21;
            _sut.TemperatureInput.RaiseInputChanged(23);
            _testContext.ClearRecordedMessages();

            // Act
            _sut.Setpoint = 25;

            // Assert
            _testContext.VerifyDigitalOutputSet(_sut.HeaterOutput, true);
        }

        [Fact]
        public void Setpoint_RaisedWhileFaulted_KeepHeaterOff()
        {
            // Arrange
            _sut.Setpoint = 21;
            _sut.TemperatureInput.RaiseInputChanged(18.5);
            _sut.TemperatureInput.RaiseInputChanged(0, InputFault.Error);
            _testContext.ClearRecordedMessages();

            // Act
            _sut.Setpoint = 25;

            // Assert
            _testContext.VerifyDigitalOutputSet(_sut.HeaterOutput, true, Times.Never());
        }

        [Fact]
        public void Setpoint_SetBeforeAnyInput_NotTouchHeater()
        {
            // Arrange

            // Act
            _sut.Setpoint = 25;

            // Assert
            _testContext.VerifyDigitalOutputSet(_sut.HeaterOutput, times: Times.Never());
        }

        [Fact]
        public void TemperatureInput_BelowSetpoint_TurnHeaterOn()
        {
            // Arrange
            _sut.Setpoint = 21;

            // Act
            _sut.TemperatureInput.RaiseInputChanged(18.5);

            // Assert
            _testContext.VerifyDigitalOutputSet(_sut.HeaterOutput, true);
            Assert.True(_sut.IsHeating);
        }

        [Fact]
        public void TemperatureInput_GoodValueAfterFault_ClearFaultAndHeatBelowSetpoint()
        {
            // Arrange
            _sut.Setpoint = 21;
            _sut.TemperatureInput.RaiseInputChanged(0, InputFault.Error);
            _testContext.ClearRecordedMessages();

            // Act
            _sut.TemperatureInput.RaiseInputChanged(18.5);

            // Assert
            Assert.Null(_sut.TemperatureFault);
            _testContext.VerifyDigitalOutputSet(_sut.HeaterOutput, true);
        }

        [Fact]
        public void TemperatureInput_RisingToSetpoint_TurnHeaterOff()
        {
            // Arrange
            _sut.Setpoint = 21;
            _sut.TemperatureInput.RaiseInputChanged(18.5);
            _testContext.ClearRecordedMessages();

            // Act
            _sut.TemperatureInput.RaiseInputChanged(21);

            // Assert
            _testContext.VerifyDigitalOutputSet(_sut.HeaterOutput, false);
        }

        [Fact]
        public void TemperatureInput_WithFault_KeepLastGoodTemperature()
        {
            // Arrange
            _sut.TemperatureInput.RaiseInputChanged(18.5);

            // Act
            _sut.TemperatureInput.RaiseInputChanged(0, InputFault.Error);

            // Assert
            Assert.Equal(18.5, _sut.Temperature);
        }
    }
}