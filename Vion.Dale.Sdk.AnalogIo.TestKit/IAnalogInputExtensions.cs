using System;
using Vion.Contracts.Hw;
using Vion.Dale.Sdk.AnalogIo.Input;
using Vion.Dale.Sdk.Core;
using Vion.Dale.Sdk.Messages;
using Vion.Dale.Sdk.TestKit;
using Vion.Dale.Sdk.Utils;

namespace Vion.Dale.Sdk.AnalogIo.TestKit
{
    /// <summary>
    ///     Extension methods to simulate analog input changes in tests.
    /// </summary>
    [PublicApi]
    public static class IAnalogInputExtensions
    {
        /// <summary>
        ///     Raise the InputChanged event on an <see cref="IAnalogInput" /> for tests.
        /// </summary>
        /// <param name="analogInput">The analog input instance to raise the event on.</param>
        /// <param name="value">The new analog input value.</param>
        public static void RaiseInputChanged(this IAnalogInput analogInput, double value)
        {
            Raise(analogInput, new AnalogInputChanged(value));
        }

        /// <summary>
        ///     Raise the InputChanged event on an <see cref="IAnalogInput" /> for tests, with a value that is not good.
        /// </summary>
        /// <param name="analogInput">The analog input instance to raise the event on.</param>
        /// <param name="value">The new analog input value; a service provider sends 0 beside <c>InputFault.Error</c>.</param>
        /// <param name="fault">The fault the input reports for the value.</param>
        public static void RaiseInputChanged(this IAnalogInput analogInput, double value, InputFault fault)
        {
            Raise(analogInput, new AnalogInputChanged(value) { Fault = fault });
        }

        private static void Raise(IAnalogInput analogInput, AnalogInputChanged change)
        {
            if (analogInput == null)
            {
                throw new ArgumentNullException(nameof(analogInput));
            }

            if (analogInput is not AnalogInput analogInputImplementation)
            {
                throw new InvalidOperationException("Unable to raise InputChanged on provided IAnalogInput instance");
            }

            var logicBlockContractId = new LogicBlockContractId(Constants.LogicBlockId, analogInputImplementation.Identifier);
            analogInputImplementation.HandleContractMessage(new ContractMessage<AnalogInputChanged>(logicBlockContractId, change));
        }
    }
}