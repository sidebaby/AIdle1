using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CashEngine.Core
{
    /// <summary>
    /// Defines a self-contained CashEngine module with an explicit lifecycle.
    /// </summary>
    public interface IModule
    {
        /// <summary>Gets the stable name used to identify this module during bootstrap.</summary>
        string Name { get; }

        /// <summary>Initializes the module with the application's service registry.</summary>
        /// <param name="services">Services made available to the application.</param>
        void Initialize(ServiceRegistry services);

        /// <summary>Releases resources acquired during initialization.</summary>
        void Shutdown();
    }

    /// <summary>Declares module types that must initialize before the implementing module.</summary>
    public interface IModuleDependencies
    {
        /// <summary>Gets the required module types.</summary>
        IReadOnlyList<Type> Dependencies { get; }
    }

    /// <summary>Provides asynchronous lifecycle operations for modules that need them.</summary>
    public interface IAsyncModule
    {
        /// <summary>Initializes the module asynchronously.</summary>
        Task InitializeAsync(ServiceRegistry services, CancellationToken cancellationToken);

        /// <summary>Shuts down the module asynchronously.</summary>
        Task ShutdownAsync(CancellationToken cancellationToken);
    }

    /// <summary>Declares the minimum compatible CashEngine Core version for a module.</summary>
    public interface IModuleVersion
    {
        /// <summary>Gets the minimum compatible Core version.</summary>
        Version MinimumCoreVersion { get; }
    }
}
