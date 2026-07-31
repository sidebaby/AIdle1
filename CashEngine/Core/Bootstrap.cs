using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace CashEngine.Core
{
    /// <summary>Describes whether a module failure may be skipped during bootstrap.</summary>
    public sealed class ModuleRegistration
    {
        /// <summary>Creates a module registration.</summary>
        public ModuleRegistration(IModule module, bool isRequired = true)
        {
            Module = module ?? throw new ArgumentNullException(nameof(module));
            IsRequired = isRequired;
        }

        /// <summary>Gets the module to initialize.</summary>
        public IModule Module { get; }

        /// <summary>Gets whether initialization failure prevents application startup.</summary>
        public bool IsRequired { get; }
    }

    /// <summary>Describes one module's startup outcome.</summary>
    public sealed class ModuleInitializationResult
    {
        internal ModuleInitializationResult(string moduleName, bool initialized, TimeSpan duration, Exception exception)
        {
            ModuleName = moduleName;
            Initialized = initialized;
            Duration = duration;
            Exception = exception;
        }

        public string ModuleName { get; }
        public bool Initialized { get; }
        public TimeSpan Duration { get; }
        public Exception Exception { get; }
    }

    /// <summary>Provides an immutable profile and outcome report for the latest bootstrap attempt.</summary>
    public sealed class BootstrapReport
    {
        internal BootstrapReport(IReadOnlyList<ModuleInitializationResult> modules, TimeSpan duration)
        {
            Modules = modules;
            Duration = duration;
        }

        public IReadOnlyList<ModuleInitializationResult> Modules { get; }
        public TimeSpan Duration { get; }
        public bool Succeeded => Modules.All(module => module.Initialized);
    }

    /// <summary>Provides platform-specific bootstrap configuration without coupling Core to a storage mechanism.</summary>
    public interface IBootstrapConfigurationLoader : IService
    {
        /// <summary>Loads the configuration used for the current startup.</summary>
        Task<BootstrapConfiguration> LoadAsync(CancellationToken cancellationToken);
    }

    /// <summary>Contains module enablement choices supplied by application configuration.</summary>
    public sealed class BootstrapConfiguration
    {
        private readonly HashSet<string> _disabledModuleNames;

        /// <summary>Creates configuration with the supplied disabled module names.</summary>
        public BootstrapConfiguration(IEnumerable<string> disabledModuleNames = null)
        {
            _disabledModuleNames = new HashSet<string>(disabledModuleNames ?? Array.Empty<string>(), StringComparer.Ordinal);
        }

        /// <summary>Gets whether a module is enabled for this startup.</summary>
        public bool IsModuleEnabled(string moduleName)
        {
            return !_disabledModuleNames.Contains(moduleName);
        }
    }

    /// <summary>
    /// Initializes and shuts down an application's modules in a deterministic order.
    /// </summary>
    public sealed class Bootstrap
    {
        private readonly List<IModule> _modules = new List<IModule>();

        /// <summary>Gets the registry shared by the bootstrapped modules.</summary>
        public ServiceRegistry Services { get; }

        /// <summary>Gets whether modules have been initialized and have not yet been shut down.</summary>
        public bool IsInitialized { get; private set; }

        /// <summary>Gets the profiling report from the latest initialization attempt.</summary>
        public BootstrapReport LastReport { get; private set; }

        /// <summary>Gets the current Core compatibility version.</summary>
        public static readonly Version CoreVersion = new Version(1, 0, 0);

        /// <summary>Initializes a bootstrap with an empty service registry.</summary>
        public Bootstrap()
            : this(new ServiceRegistry())
        {
        }

        /// <summary>Initializes a bootstrap with an existing service registry.</summary>
        /// <param name="services">The application service registry.</param>
        public Bootstrap(ServiceRegistry services)
        {
            Services = services ?? throw new ArgumentNullException(nameof(services));
        }

        /// <summary>
        /// Registers required Core services and initializes modules in the supplied order.
        /// If initialization fails, already initialized modules are shut down in reverse order.
        /// </summary>
        /// <param name="modules">The modules to initialize.</param>
        public void Initialize(params IModule[] modules)
        {
            if (modules == null)
            {
                throw new ArgumentNullException(nameof(modules));
            }

            if (IsInitialized)
            {
                throw new InvalidOperationException("Bootstrap has already been initialized.");
            }

            ValidateModules(modules);
            RegisterCoreServices();

            try
            {
                foreach (IModule module in modules)
                {
                    module.Initialize(Services);
                    _modules.Add(module);
                }

                IsInitialized = true;
            }
            catch (Exception initializationException)
            {
                List<Exception> exceptions = ShutdownInitializedModules();
                if (exceptions.Count == 0)
                {
                    throw;
                }

                exceptions.Insert(0, initializationException);
                throw new AggregateException("Module initialization failed and rollback encountered errors.", exceptions);
            }
        }

        /// <summary>Discovers parameterless module implementations in the supplied assemblies.</summary>
        public static IReadOnlyList<ModuleRegistration> DiscoverModules(params Assembly[] assemblies)
        {
            if (assemblies == null)
                throw new ArgumentNullException(nameof(assemblies));

            List<ModuleRegistration> registrations = new List<ModuleRegistration>();
            foreach (Assembly assembly in assemblies)
            {
                if (assembly == null)
                    throw new ArgumentException("Assemblies cannot contain null.", nameof(assemblies));

                foreach (Type type in assembly.GetTypes().Where(type => typeof(IModule).IsAssignableFrom(type) && !type.IsAbstract && !type.IsInterface))
                {
                    if (type.GetConstructor(Type.EmptyTypes) == null)
                        continue;
                    registrations.Add(new ModuleRegistration((IModule)Activator.CreateInstance(type)));
                }
            }

            return registrations;
        }

        /// <summary>Initializes required and optional modules asynchronously in dependency order.</summary>
        public async Task InitializeAsync(IEnumerable<ModuleRegistration> registrations, CancellationToken cancellationToken = default(CancellationToken))
        {
            if (registrations == null)
                throw new ArgumentNullException(nameof(registrations));
            if (IsInitialized)
                throw new InvalidOperationException("Bootstrap has already been initialized.");

            List<ModuleRegistration> orderedRegistrations = OrderModules(registrations.ToList());
            RegisterCoreServices();
            IBootstrapConfigurationLoader configurationLoader;
            if (Services.TryGet(out configurationLoader))
            {
                BootstrapConfiguration configuration = await configurationLoader.LoadAsync(cancellationToken).ConfigureAwait(false);
                if (configuration == null)
                    throw new InvalidOperationException("Configuration loader returned null.");
                orderedRegistrations = orderedRegistrations.Where(registration => configuration.IsModuleEnabled(registration.Module.Name)).ToList();
            }
            Stopwatch stopwatch = Stopwatch.StartNew();
            List<ModuleInitializationResult> results = new List<ModuleInitializationResult>();

            try
            {
                foreach (ModuleRegistration registration in orderedRegistrations)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    ValidateVersion(registration.Module);
                    Stopwatch moduleStopwatch = Stopwatch.StartNew();
                    try
                    {
                        IAsyncModule asyncModule = registration.Module as IAsyncModule;
                        if (asyncModule != null)
                            await asyncModule.InitializeAsync(Services, cancellationToken).ConfigureAwait(false);
                        else
                            registration.Module.Initialize(Services);
                        _modules.Add(registration.Module);
                        moduleStopwatch.Stop();
                        results.Add(new ModuleInitializationResult(registration.Module.Name, true, moduleStopwatch.Elapsed, null));
                    }
                    catch (Exception exception)
                    {
                        moduleStopwatch.Stop();
                        results.Add(new ModuleInitializationResult(registration.Module.Name, false, moduleStopwatch.Elapsed, exception));
                        if (registration.IsRequired)
                            throw;
                    }
                }

                IsInitialized = true;
            }
            catch
            {
                await ShutdownAsync(cancellationToken).ConfigureAwait(false);
                throw;
            }
            finally
            {
                stopwatch.Stop();
                LastReport = new BootstrapReport(results.AsReadOnly(), stopwatch.Elapsed);
            }
        }

        /// <summary>Shuts down initialized modules asynchronously in reverse dependency order.</summary>
        public async Task ShutdownAsync(CancellationToken cancellationToken = default(CancellationToken))
        {
            List<Exception> exceptions = new List<Exception>();
            for (int index = _modules.Count - 1; index >= 0; index--)
            {
                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    IAsyncModule asyncModule = _modules[index] as IAsyncModule;
                    if (asyncModule != null)
                        await asyncModule.ShutdownAsync(cancellationToken).ConfigureAwait(false);
                    else
                        _modules[index].Shutdown();
                }
                catch (Exception exception)
                {
                    exceptions.Add(exception);
                }
            }

            _modules.Clear();
            IsInitialized = false;
            if (exceptions.Count > 0)
                throw new AggregateException("One or more modules failed to shut down.", exceptions);
        }

        /// <summary>Shuts down initialized modules in reverse initialization order.</summary>
        public void Shutdown()
        {
            if (!IsInitialized && _modules.Count == 0)
            {
                return;
            }

            List<Exception> exceptions = ShutdownInitializedModules();
            IsInitialized = false;

            if (exceptions.Count > 0)
            {
                throw new AggregateException("One or more modules failed to shut down.", exceptions);
            }
        }

        private void RegisterCoreServices()
        {
            EventBus eventBus;
            if (!Services.TryGet(out eventBus))
            {
                Services.Register(new EventBus());
            }

            TickManager tickManager;
            if (!Services.TryGet(out tickManager))
            {
                Services.Register(new TickManager());
            }
        }

        private static void ValidateModules(IEnumerable<IModule> modules)
        {
            HashSet<string> moduleNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (IModule module in modules)
            {
                if (module == null)
                {
                    throw new ArgumentException("Modules cannot contain null.", nameof(modules));
                }

                if (string.IsNullOrWhiteSpace(module.Name))
                {
                    throw new ArgumentException("Every module must have a name.", nameof(modules));
                }

                if (!moduleNames.Add(module.Name))
                {
                    throw new ArgumentException("Module names must be unique.", nameof(modules));
                }
            }
        }

        private static List<ModuleRegistration> OrderModules(List<ModuleRegistration> registrations)
        {
            ValidateModules(registrations.Select(registration => registration.Module));
            Dictionary<Type, ModuleRegistration> byType = registrations.ToDictionary(registration => registration.Module.GetType());
            List<ModuleRegistration> ordered = new List<ModuleRegistration>();
            HashSet<Type> visiting = new HashSet<Type>();
            HashSet<Type> visited = new HashSet<Type>();
            foreach (ModuleRegistration registration in registrations)
                Visit(registration, byType, visiting, visited, ordered);
            return ordered;
        }

        private static void Visit(ModuleRegistration registration, Dictionary<Type, ModuleRegistration> byType, HashSet<Type> visiting, HashSet<Type> visited, List<ModuleRegistration> ordered)
        {
            Type moduleType = registration.Module.GetType();
            if (visited.Contains(moduleType))
                return;
            if (!visiting.Add(moduleType))
                throw new InvalidOperationException("Circular module dependency detected at " + moduleType.FullName + ".");

            IModuleDependencies dependencies = registration.Module as IModuleDependencies;
            if (dependencies != null)
            {
                foreach (Type dependencyType in dependencies.Dependencies ?? Array.Empty<Type>())
                {
                    ModuleRegistration dependency;
                    if (dependencyType == null || !byType.TryGetValue(dependencyType, out dependency))
                        throw new InvalidOperationException("Missing dependency for module " + registration.Module.Name + ".");
                    Visit(dependency, byType, visiting, visited, ordered);
                }
            }

            visiting.Remove(moduleType);
            visited.Add(moduleType);
            ordered.Add(registration);
        }

        private static void ValidateVersion(IModule module)
        {
            IModuleVersion versionedModule = module as IModuleVersion;
            if (versionedModule != null && versionedModule.MinimumCoreVersion != null && versionedModule.MinimumCoreVersion.CompareTo(CoreVersion) > 0)
                throw new InvalidOperationException("Module " + module.Name + " requires a newer Core version.");
        }

        private List<Exception> ShutdownInitializedModules()
        {
            List<Exception> exceptions = new List<Exception>();
            for (int index = _modules.Count - 1; index >= 0; index--)
            {
                try
                {
                    _modules[index].Shutdown();
                }
                catch (Exception exception)
                {
                    exceptions.Add(exception);
                }
            }

            _modules.Clear();
            return exceptions;
        }
    }
}

/// Future Improvement
/// Add memory usage per module during initialization.

/// Future Improvement
/// Record dependency chain for every initialized module.

/// Future Improvement
/// Store initialization order explicitly.

/// Future Improvement
/// Record optional/required status.

/// Future Improvement
/// Add startup warnings collection.

/// Future Improvement
/// Support exporting BootstrapReport to JSON.
/// 
/// Future Improvement
/// Publish BootstrapStarted.

/// Future Improvement
/// Publish ModuleInitializing.

/// Future Improvement
/// Publish ModuleInitialized.

/// Future Improvement
/// Publish ModuleFailed.

/// Future Improvement
/// Publish BootstrapCompleted.

/// Future Improvement
/// Publish BootstrapShutdownStarted.

/// Future Improvement
/// Publish BootstrapShutdownCompleted.
/// 
/// Future Improvement
/// Add IProgress<float> support for loading screens.

/// Future Improvement
/// Report current module index.

/// Future Improvement
/// Report percentage completed.

/// Future Improvement
/// Report current module name.
/// 
/// Future Improvement
/// Allow retry policy for optional modules.

/// Future Improvement
/// Allow delayed initialization.

/// Future Improvement
/// Support deferred module loading.
/// 
/// Future Improvement
/// Add startup profile support (Development, Debug, Release).

/// Future Improvement
/// Support platform-specific module enablement.

/// Future Improvement
/// Support environment overrides.

/// Future Improvement
/// Add configuration versioning.
/// 
/// Future Improvement
/// Replace manual registration with CoreModuleRegistrar.

/// Future Improvement
/// Allow service registration extensions.

/// Future Improvement
/// Support automatic service discovery.