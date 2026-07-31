using System;
using System.Collections.Generic;

namespace CashEngine.Core
{
    /// <summary>
    /// Stores explicitly registered application services for one CashEngine application instance.
    /// </summary>
    public sealed class ServiceRegistry
    {
        private readonly Dictionary<Type, IService> _services = new Dictionary<Type, IService>();

        /// <summary>Registers a service under its declared service type.</summary>
        /// <typeparam name="TService">The type through which callers resolve the service.</typeparam>
        /// <param name="service">The service instance to register.</param>
        /// <exception cref="InvalidOperationException">Thrown when that service type is already registered.</exception>
        public void Register<TService>(TService service)
            where TService : class, IService
        {
            if (service == null)
            {
                throw new ArgumentNullException(nameof(service));
            }

            Type serviceType = typeof(TService);
            if (_services.ContainsKey(serviceType))
            {
                throw new InvalidOperationException("A service is already registered for " + serviceType.FullName + ".");
            }

            _services.Add(serviceType, service);
        }

        /// <summary>Replaces an existing service, or registers it if no service of that type exists.</summary>
        /// <typeparam name="TService">The type through which callers resolve the service.</typeparam>
        /// <param name="service">The replacement service instance.</param>
        public void Replace<TService>(TService service)
            where TService : class, IService
        {
            if (service == null)
            {
                throw new ArgumentNullException(nameof(service));
            }

            _services[typeof(TService)] = service;
        }

        /// <summary>Attempts to retrieve a registered service.</summary>
        /// <typeparam name="TService">The service type.</typeparam>
        /// <param name="service">The registered service when found; otherwise <c>null</c>.</param>
        /// <returns><c>true</c> when a service is registered for <typeparamref name="TService"/>.</returns>
        public bool TryGet<TService>(out TService service)
            where TService : class, IService
        {
            IService registeredService;
            if (_services.TryGetValue(typeof(TService), out registeredService))
            {
                service = (TService)registeredService;
                return true;
            }

            service = null;
            return false;
        }

        /// <summary>Retrieves a registered service.</summary>
        /// <typeparam name="TService">The service type.</typeparam>
        /// <exception cref="InvalidOperationException">Thrown when no service is registered for the requested type.</exception>
        public TService Get<TService>()
            where TService : class, IService
        {
            TService service;
            if (!TryGet(out service))
            {
                throw new InvalidOperationException("No service is registered for " + typeof(TService).FullName + ".");
            }

            return service;
        }

        /// <summary>Removes a registered service.</summary>
        /// <typeparam name="TService">The service type to remove.</typeparam>
        /// <returns><c>true</c> when a service was removed.</returns>
        public bool Unregister<TService>()
            where TService : class, IService
        {
            return _services.Remove(typeof(TService));
        }
    }
}
