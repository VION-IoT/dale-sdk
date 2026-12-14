using System;
using Vion.Contracts.Hw;
using Vion.Dale.Sdk.TemperatureIo.Input;
using Vion.Dale.Sdk.Core;
using Vion.Dale.Sdk.Messages;
using Vion.Dale.Sdk.TestKit;
using Vion.Dale.Sdk.Utils;

namespace Vion.Dale.Sdk.TemperatureIo.TestKit
{
    /// <summary>
    ///     Extension methods to simulate temperature input changes in tests.
    /// </summary>
    [PublicApi]
    public static class ITemperatureInputExtensions
    {
        /// <summary>
        ///     Raise the InputChanged event on an <see cref="ITemperatureInput" /> for tests.
        /// </summary>
        /// <param name="temperatureInput">The temperature input instance to raise the event on.</param>
        /// <param name="value">The new temperature in degrees Celsius.</param>
        public static void RaiseInputChanged(this ITemperatureInput temperatureInput, double value)
        {
            Raise(temperatureInput, new TemperatureInputChanged(value));
        }

        /// <summary>
        ///     Raise the InputChanged event on an <see cref="ITemperatureInput" /> for tests, with a value that is not good.
        /// </summary>
        /// <param name="temperatureInput">The temperature input instance to raise the event on.</param>
        /// <param name="value">The new temperature in degrees Celsius; a service provider sends 0 beside <c>InputFault.Error</c>.</param>
        /// <param name="fault">The fault the input reports for the value.</param>
        public static void RaiseInputChanged(this ITemperatureInput temperatureInput, double value, InputFault fault)
        {
            Raise(temperatureInput, new TemperatureInputChanged(value) { Fault = fault });
        }

        private static void Raise(ITemperatureInput temperatureInput, TemperatureInputChanged change)
        {
            if (temperatureInput == null)
            {
                throw new ArgumentNullException(nameof(temperatureInput));
            }

            if (temperatureInput is not TemperatureInput temperatureInputImplementation)
            {
                throw new InvalidOperationException("Unable to raise InputChanged on provided ITemperatureInput instance");
            }

            var logicBlockContractId = new LogicBlockContractId(Constants.LogicBlockId, temperatureInputImplementation.Identifier);
            temperatureInputImplementation.HandleContractMessage(new ContractMessage<TemperatureInputChanged>(logicBlockContractId, change));
        }
    }
}