using CK.Core;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace CK.Setup;

/// <summary>
/// Legacy setup time service that exposes the Reflection.Emit stub types of the Poco families: for each
/// <see cref="IPrimaryPocoType"/>, the Poco class (that implements all the interfaces of the family) and
/// the Poco factory class (the <see cref="IPocoFactory"/> real object).
/// <para>
/// Code generators use these stubs to locate the generated classes (typically with
/// <see cref="DynamicAssemblyExtension.FindOrCreateAutoImplementedClass(CK.CodeGen.INamespaceScope, IActivityMonitor, Type)"/>).
/// </para>
/// <para>
/// This is available from <see cref="DynamicAssemblyExtension.GetPocoStubs(IDynamicAssembly)"/> and in
/// the <see cref="IGeneratedBinPath.ServiceContainer"/> of the <see cref="ICodeGenerationContext.CurrentRun"/>.
/// </para>
/// </summary>
public sealed class PocoStubs
{
    readonly IPocoTypeSystemBuilder _typeSystemBuilder;
    readonly IReadOnlyDictionary<IPrimaryPocoType, (Type PocoClass, Type PocoFactoryClass)> _stubs;

    /// <summary>
    /// Initializes a new <see cref="PocoStubs"/>. This is called by the engine.
    /// </summary>
    /// <param name="typeSystemBuilder">The type system builder that contains the primary Poco types.</param>
    /// <param name="stubs">The stub types indexed by their non nullable primary Poco type.</param>
    public PocoStubs( IPocoTypeSystemBuilder typeSystemBuilder,
                      IReadOnlyDictionary<IPrimaryPocoType, (Type PocoClass, Type PocoFactoryClass)> stubs )
    {
        Throw.CheckNotNullArgument( typeSystemBuilder );
        Throw.CheckNotNullArgument( stubs );
        _typeSystemBuilder = typeSystemBuilder;
        _stubs = stubs;
    }

    /// <summary>
    /// Gets the Poco class stub type: it implements all the interfaces of the family (its name is the
    /// <see cref="IPocoType.ImplTypeName"/> of the <paramref name="primary"/>).
    /// </summary>
    /// <param name="primary">The primary Poco type (nullable or not).</param>
    /// <returns>The Poco class stub type.</returns>
    public Type GetPocoClass( IPrimaryPocoType primary ) => Get( primary ).PocoClass;

    /// <summary>
    /// Gets the Poco factory class stub type: it implements <see cref="IPocoFactory"/> and
    /// the <see cref="IPocoFactory{T}"/> of all the IPoco interfaces of the family.
    /// </summary>
    /// <param name="primary">The primary Poco type (nullable or not).</param>
    /// <returns>The Poco factory class stub type.</returns>
    public Type GetPocoFactoryClass( IPrimaryPocoType primary ) => Get( primary ).PocoFactoryClass;

    /// <summary>
    /// Tries to find the primary Poco type and the Poco class stub of a "concrete" IPoco interface
    /// (the primary interface or a secondary one).
    /// </summary>
    /// <param name="pocoInterface">The IPoco interface.</param>
    /// <param name="primary">The non nullable primary Poco type on success.</param>
    /// <param name="pocoClass">The Poco class stub on success.</param>
    /// <returns>True on success, false if the interface is not a concrete IPoco interface (it may be an abstract one).</returns>
    public bool TryFind( Type pocoInterface,
                         [NotNullWhen( true )] out IPrimaryPocoType? primary,
                         [NotNullWhen( true )] out Type? pocoClass )
    {
        Throw.CheckNotNullArgument( pocoInterface );
        primary = _typeSystemBuilder.FindByType( pocoInterface ) switch
        {
            IPrimaryPocoType p => p.NonNullable,
            ISecondaryPocoType s => s.PrimaryPocoType.NonNullable,
            _ => null
        };
        if( primary != null && _stubs.TryGetValue( primary, out var stubs ) )
        {
            pocoClass = stubs.PocoClass;
            return true;
        }
        primary = null;
        pocoClass = null;
        return false;
    }

    (Type PocoClass, Type PocoFactoryClass) Get( IPrimaryPocoType primary )
    {
        Throw.CheckNotNullArgument( primary );
        if( !_stubs.TryGetValue( primary.NonNullable, out var stubs ) )
        {
            Throw.ArgumentException( nameof( primary ), $"No Poco stubs found for '{primary}'." );
        }
        return stubs;
    }
}
