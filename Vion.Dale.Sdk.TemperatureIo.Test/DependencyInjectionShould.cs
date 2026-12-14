using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Vion.Dale.Sdk.TemperatureIo.Input;

namespace Vion.Dale.Sdk.TemperatureIo.Test
{
    /// <summary>
    ///     What the package asks a host's container for. The runtime discovers this by reflection at plugin
    ///     load and resolves a handler per actor, so both the set of types and their lifetime are the contract.
    /// </summary>
    [TestClass]
    public class DependencyInjectionShould
    {
        private readonly ServiceCollection _services = [];

        private readonly DependencyInjection _sut = new();

        [TestMethod]
        [TestProperty("spec", "AC-IO-009.1")]
        public void RegisterHandlerOfHardwareFaceOnly()
        {
            // Arrange / Act
            _sut.ConfigureServices(_services);

            // Assert — the provider face's handler is deliberately absent: a production host's scan skips it by
            // its marking and the development host stands in for it, so nothing resolves one.
            CollectionAssert.AreEquivalent(new[] { typeof(TemperatureInputHandler) }, _services.Select(descriptor => descriptor.ServiceType).ToList());
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-009.1")]
        public void RegisterHandlerPerActor()
        {
            // Arrange / Act
            _sut.ConfigureServices(_services);

            // Assert — a handler owns per-contract state for as long as its actor lives; a shared instance
            // would carry one actor's state into another's.
            Assert.IsTrue(_services.All(descriptor => descriptor.Lifetime == ServiceLifetime.Transient));
        }
    }
}