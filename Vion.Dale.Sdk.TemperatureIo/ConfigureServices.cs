using Microsoft.Extensions.DependencyInjection;
using Vion.Dale.Sdk.TemperatureIo.Input;
using Vion.Dale.Sdk.Core;

namespace Vion.Dale.Sdk.TemperatureIo
{
    /// <summary>
    ///     Registers the temperature input handler with the Dale runtime's service container.
    ///     Discovered by the runtime via reflection at plugin load time — consumers do not call this directly.
    /// </summary>
    [InternalApi]
    public class DependencyInjection : IConfigureServices
    {
        /// <inheritdoc />
        public void ConfigureServices(IServiceCollection serviceCollection)
        {
            serviceCollection.AddTransient<TemperatureInputHandler>();
        }
    }
}