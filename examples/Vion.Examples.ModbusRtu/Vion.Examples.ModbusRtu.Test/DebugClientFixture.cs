using System;
using Microsoft.Extensions.DependencyInjection;
using Vion.Dale.Sdk.Modbus.Core;
using Vion.Dale.Sdk.Modbus.Core.Conversion;
using Vion.Dale.Sdk.TestKit;
using Vion.Examples.ModbusRtu.LogicBlocks;

namespace Vion.Examples.ModbusRtu.Test
{
    /// <summary>
    ///     Builds a <see cref="ModbusRtuDebugClient" /> with the converter the runtime would inject, resolved
    ///     from the SDK's own registrations rather than constructed directly, so the block decodes with exactly
    ///     the implementation production uses.
    /// </summary>
    internal sealed class DebugClientFixture : IDisposable
    {
        private readonly ServiceProvider _serviceProvider;

        public ModbusRtuDebugClient Sut { get; }

        public DebugClientFixture()
        {
            _serviceProvider = new ServiceCollection().AddDaleModbusCoreSdk().BuildServiceProvider();
            Sut = new ModbusRtuDebugClient(_serviceProvider.GetRequiredService<IModbusDataConverter>(), LogicBlockTestHelper.CreateLoggerMock().Object);
        }

        public void Dispose()
        {
            _serviceProvider.Dispose();
        }
    }
}