using System;
using System.Linq;
using System.Reflection;
using Vion.Contracts.Hw;
using Vion.Dale.Sdk.Abstractions;
using Vion.Dale.Sdk.Configuration.Contract;
using Vion.Dale.Sdk.Core;
using Vion.Dale.Sdk.TemperatureIo.Input;
using Vion.Dale.Sdk.TemperatureIo.Test.TestHelpers;

namespace Vion.Dale.Sdk.TemperatureIo.Test
{
    /// <summary>
    ///     What the package declares, read off the shipped assembly rather than off the source: the members
    ///     each face carries, the message type the two sides of the pair share, the contract-type names a
    ///     platform matches a binding on, and the API classification of every public type.
    /// </summary>
    [TestClass]
    public class PackageSurfaceShould
    {
        private static readonly Assembly Package = typeof(ITemperatureInput).Assembly;

        [TestMethod]
        [TestProperty("spec", "AC-IO-001.1")]
        public void GiveInputFaceOneChangeEventAndFaultAndNoOperation()
        {
            // Arrange / Act
            var face = typeof(ITemperatureInput);

            // Assert
            CollectionAssert.AreEqual(new[] { nameof(ITemperatureInput.InputChanged) }, face.GetEvents().Select(declared => declared.Name).ToList());
            CollectionAssert.AreEqual(new[] { (nameof(ITemperatureInput.Fault), typeof(InputFault?)) },
                                      face.GetProperties().Select(declared => (declared.Name, declared.PropertyType)).ToList());
            Assert.IsEmpty(face.GetMethods().Where(declared => !declared.IsSpecialName));
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-001.1")]
        public void GiveInputProviderFaceOneOperationAndNoEvent()
        {
            // Arrange / Act
            var face = typeof(ITemperatureInputProvider);

            // Assert — write-only: a simulator drives the signal, with a fault or without, and hears nothing back.
            Assert.IsEmpty(face.GetEvents());
            CollectionAssert.AreEqual(new[] { nameof(ITemperatureInputProvider.Drive), nameof(ITemperatureInputProvider.Drive) },
                                      face.GetMethods().Where(declared => !declared.IsSpecialName).Select(declared => declared.Name).ToList());
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-001.3")]
        [DataRow(typeof(ITemperatureInput), "TemperatureInput")]
        [DataRow(typeof(ITemperatureInputProvider), "TemperatureInputProvider")]
        public void NameContractTypeOnFace(Type face, string expectedContractType)
        {
            // Arrange / Act
            var declaration = face.GetCustomAttribute<ServiceProviderContractTypeAttribute>();

            // Assert — the platform matches a binding to its handler through this string, so it is an
            // identifier and not a label.
            Assert.IsNotNull(declaration);
            Assert.AreEqual(expectedContractType, declaration.ServiceProviderContractType);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-003.1")]
        public void AddressHandlerNamedOnEachFace()
        {
            // Arrange
            var harness = new ContractHarness();

            // Act
            var handlerNames = new[] { harness.Input().ContractHandlerActorName, harness.InputProvider().ContractHandlerActorName };

            // Assert — the name is how the runtime and the development host find the actor servicing the contract.
            CollectionAssert.AreEqual(new[] { nameof(TemperatureInputHandler), nameof(TemperatureInputProviderHandler) }, handlerNames);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-007.1")]
        public void CarryValueAndFaultOnMessage()
        {
            // Arrange / Act
            var properties = typeof(TemperatureInputChanged).GetProperties();

            // Assert — the unit is the contract's own, so none rides along.
            CollectionAssert.AreEquivalent(new[]
                                           {
                                               (nameof(TemperatureInputChanged.Value), typeof(double)), (nameof(TemperatureInputChanged.Fault), typeof(InputFault?)),
                                           },
                                           properties.Select(declared => (declared.Name, declared.PropertyType)).ToList());
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-008.1")]
        [DataRow(typeof(ITemperatureInputProvider), LinkMultiplicity.ZeroOrOne, DisplayName = "an input provider accepts one consumer")]
        [DataRow(typeof(ITemperatureInput), LinkMultiplicity.ZeroOrMore, DisplayName = "an input is unconstrained")]
        public void DeclareConsumerLimitOnEachFace(Type face, LinkMultiplicity expectedConsumers)
        {
            // Arrange / Act
            var declaration = face.GetCustomAttribute<ServiceProviderContractTypeAttribute>();

            // Assert
            Assert.IsNotNull(declaration);
            Assert.AreEqual(expectedConsumers, declaration.Consumers);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-008.2")]
        public void MarkProviderFaceAndItsHandlerAsDevelopmentSurface()
        {
            // Arrange — the two declarations have no compiler-enforced link, so this is what holds them in step.
            var developmentOnlyFaces = Package.GetExportedTypes()
                                              .Where(declared => declared.GetCustomAttribute<ServiceProviderContractTypeAttribute>()?.DevelopmentOnly == true)
                                              .Select(declared => declared.Name);
            var markedHandlers = Package.GetTypes().Where(declared => declared.GetCustomAttribute<DevelopmentOnlyHandlerAttribute>() is not null).Select(declared => declared.Name);

            // Act / Assert
            CollectionAssert.AreEquivalent(new[] { nameof(ITemperatureInputProvider) }, developmentOnlyFaces.ToList());
            CollectionAssert.AreEquivalent(new[] { nameof(TemperatureInputProviderHandler) }, markedHandlers.ToList());
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-008.3")]
        public void InvertConsumerHandlerDeclarationOnProviderHandler()
        {
            // Arrange
            var consumer = typeof(TemperatureInputHandler).GetCustomAttribute<ScenarioWireAttribute>();
            var provider = typeof(TemperatureInputProviderHandler).GetCustomAttribute<ScenarioWireAttribute>();

            // Act / Assert — one message type, exchanged between the two sides.
            Assert.IsNotNull(consumer);
            Assert.IsNotNull(provider);
            Assert.AreEqual(typeof(TemperatureInputChanged), consumer.Inbound);
            Assert.AreEqual(consumer.Inbound, provider.Outbound);
            Assert.IsNull(consumer.Outbound);
            Assert.IsNull(provider.Inbound);
        }

        [TestMethod]
        [TestProperty("spec", "AC-IO-009.2")]
        public void ClassifyEveryPublicTypeAsPublishedOrInternal()
        {
            // Arrange / Act
            var unclassified = Package.GetExportedTypes()
                                      .Where(declared => declared.GetCustomAttribute<PublicApiAttribute>() is null && declared.GetCustomAttribute<InternalApiAttribute>() is null)
                                      .Select(declared => declared.FullName)
                                      .ToList();

            // Assert
            Assert.IsEmpty(unclassified);
        }
    }
}
