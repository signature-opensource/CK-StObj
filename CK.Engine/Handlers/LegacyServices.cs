using CK.Core;
using System;
using System.Collections.Generic;

namespace CK.Setup;

/// <summary>
/// The services that the legacy code generators of an App need: a product of the App (<see cref="LegacyBridge.CreateServices"/>)
/// that any action can fill, closed by <see cref="LegacyBridge.GenerateCode"/> that adds them to the service container of
/// the legacy code generation of the App (the <see cref="IPocoTypeSystem"/> among others).
/// <para>
/// This feeds the legacy generators with products: a legacy generator that waits for a service never retries for it.
/// </para>
/// </summary>
public sealed class LegacyServices
{
    readonly List<(Type Type, object Service)> _services = new();

    internal LegacyServices() { }

    /// <summary>
    /// Gets the services added so far.
    /// </summary>
    public IReadOnlyList<(Type Type, object Service)> Services => _services;

    /// <summary>
    /// Adds a service. A service type can be added once.
    /// </summary>
    /// <typeparam name="T">The service type.</typeparam>
    /// <param name="service">The service.</param>
    public void Add<T>( T service ) where T : class => Add( typeof( T ), service );

    /// <summary>
    /// Adds a service. A service type can be added once.
    /// </summary>
    /// <param name="serviceType">The service type.</param>
    /// <param name="service">The service: it must be assignable to the <paramref name="serviceType"/>.</param>
    public void Add( Type serviceType, object service )
    {
        Throw.CheckNotNullArgument( serviceType );
        Throw.CheckNotNullArgument( service );
        Throw.CheckArgument( serviceType.IsInstanceOfType( service ) );
        Throw.CheckArgument( "A service type can be added once.", !_services.Exists( s => s.Type == serviceType ) );
        _services.Add( (serviceType, service) );
    }

    internal void AddTo( ISimpleServiceContainer container )
    {
        foreach( var (type, service) in _services ) container.Add( type, service );
    }
}
