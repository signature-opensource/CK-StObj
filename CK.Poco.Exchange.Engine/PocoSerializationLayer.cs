using CK.CodeGen;
using CK.Core;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CK.Setup;

/// <summary>
/// The serialization layer of an App: a product of the engine of <see cref="PocoExchangeService"/> (see
/// <see cref="PocoExchangeEngineAttributeImpl"/>) built on the locked Poco type system. It exposes the names of the
/// serializable Poco types and collects the run time filters: "AllSerializable", "AllExchangeable", and the ones that the
/// engines register (an action that takes this product registers its sets, the filters are written once it is closed).
/// <para>
/// It is also the <see cref="IPocoSerializationServiceEngine"/> of the legacy code generators of the App (the JSON
/// serialization, the legacy TypeScript generator that registers its "TypeScript{Name}" filters during the legacy code
/// generation, before the filters are written).
/// </para>
/// </summary>
public sealed class PocoSerializationLayer : IPocoSerializationServiceEngine
{
    readonly IPocoTypeSystem _typeSystem;
    readonly PocoTypeNameMap _nameMap;
    readonly List<(string Name, IPocoTypeSet Set)> _filters;
    int[]? _indexes;
    bool _written;

    /// <summary>
    /// The name of the static function of the generated <c>PocoDirectory_CK</c> that returns a run time filter by its name.
    /// </summary>
    public const string GetExchangeableRuntimeFilterFunctionName = "CK.Core.PocoDirectory_CK.GetExchangeableRuntimeFilter";

    internal PocoSerializationLayer( IActivityMonitor monitor, IPocoTypeSystem typeSystem )
    {
        _typeSystem = typeSystem;
        _nameMap = new PocoTypeNameMap( typeSystem.SetManager.AllSerializable );
        _filters = new List<(string, IPocoTypeSet)>();
        RegisterExchangeableRuntimeFilter( monitor, "AllSerializable", typeSystem.SetManager.AllSerializable );
        RegisterExchangeableRuntimeFilter( monitor, "AllExchangeable", typeSystem.SetManager.AllExchangeable );
    }

    /// <inheritdoc />
    public IPocoTypeSystem TypeSystem => _typeSystem;

    /// <inheritdoc />
    public IPocoTypeNameMap SerializableNames => _nameMap;

    /// <inheritdoc />
    public IPocoTypeSet AllSerializable => _nameMap.TypeSet;

    /// <inheritdoc />
    public IPocoTypeSet AllExchangeable => _typeSystem.SetManager.AllExchangeable;

    /// <inheritdoc />
    public string GetExchangeableRuntimeFilterStaticFunctionName => GetExchangeableRuntimeFilterFunctionName;

    /// <summary>
    /// Gets the run time filters registered so far, in their order.
    /// </summary>
    public IReadOnlyList<(string Name, IPocoTypeSet Set)> RuntimeFilters => _filters;

    /// <summary>
    /// Finds a registered run time filter.
    /// </summary>
    /// <param name="name">The name of the filter (case insensitive).</param>
    /// <returns>Its set, null when no filter has this name.</returns>
    public IPocoTypeSet? FindRuntimeFilter( string name ) => _filters.FirstOrDefault( f => name.Equals( f.Name, StringComparison.OrdinalIgnoreCase ) ).Set;

    /// <inheritdoc />
    /// <remarks>
    /// The filters are written in the generated code once this layer is closed: a registration after it is an error.
    /// </remarks>
    public bool RegisterExchangeableRuntimeFilter( IActivityMonitor monitor, string name, IPocoTypeSet typeSet )
    {
        Throw.CheckNotNullOrWhiteSpaceArgument( name );
        Throw.CheckNotNullArgument( typeSet );
        if( _written )
        {
            monitor.Error( $"Error while registering ExchangeableRuntimeFilter named '{name}': the run time filters are already written in the generated code." );
            return false;
        }
        if( !_nameMap.TypeSet.IsSupersetOf( typeSet ) )
        {
            monitor.Error( $"Error while registering ExchangeableRuntimeFilter named '{name}': its type set contains types that are not in the AllSerializable set." );
            return false;
        }
        var exists = _filters.FirstOrDefault( f => name.Equals( f.Name, StringComparison.OrdinalIgnoreCase ) );
        if( exists.Name != null )
        {
            if( typeSet != exists.Set )
            {
                monitor.Error( $"Trying to register a ExchangeableRuntimeFilter named '{name}' that is already registered with a different type set." );
                return false;
            }
            monitor.Warn( $"The ExchangeableRuntimeFilter named '{name}' has already been registered with the same type set." );
            return true;
        }
        _filters.Add( (name, typeSet) );
        return true;
    }

    /// <inheritdoc />
    public int GetSerializableIndex( IPocoType t )
    {
        Throw.CheckNotNullArgument( t );
        _indexes ??= CreateIndexes();
        int idx = _indexes[t.Index >> 1];
        if( idx == 0 ) Throw.ArgumentException( nameof( t ), $"Poco type '{t}' is not serializable." );
        return t.IsNullable ? -idx : idx;
    }

    int[] CreateIndexes()
    {
        var indexes = new int[_typeSystem.AllNonNullableTypes.Count];
        // Skip the 0 by preindexing i.
        int i = 0;
        foreach( var type in _typeSystem.SetManager.AllSerializable.NonNullableTypes )
        {
            indexes[type.Index >> 1] = ++i;
        }
        return indexes;
    }

    /// <summary>
    /// Writes the run time filters in the generated <c>PocoDirectory_CK</c>: its <see cref="IPocoDirectoryExchangeGenerated"/>
    /// implementation (the filters, by name) and the creation of the filters in its constructor (the filters that have the
    /// same content share their flags). No filter can be registered after this.
    /// </summary>
    /// <param name="pocoDirectory">The generated <c>PocoDirectory_CK</c>.</param>
    internal void WriteRuntimeFilters( ITypeScope pocoDirectory )
    {
        Throw.DebugAssert( !_written );
        _written = true;
        pocoDirectory.Definition.BaseTypes.Add( new ExtendedTypeName( "CK.Core.IPocoDirectoryExchangeGenerated" ) );
        using( pocoDirectory.Region() )
        {
            pocoDirectory.Append( "public static readonly ExchangeableRuntimeFilter[] _exRTFilter = new ExchangeableRuntimeFilter[" )
                         .Append( _filters.Count )
                         .Append( "];" ).NewLine();

            pocoDirectory.Append( "public static ExchangeableRuntimeFilter GetExchangeableRuntimeFilter( string name )" )
                         .OpenBlock()
                         .Append( "foreach( var f in _exRTFilter ) if( f.Name == name ) return f;" ).NewLine()
                         .Append( @"return Throw.ArgumentException<ExchangeableRuntimeFilter>( nameof(name), $""ExchangeableRuntimeFilter named '{name}' not found. Availables are: {_exRTFilter.Select( f => f.Name ).Concatenate()}."" );" )
                         .CloseBlock();

            pocoDirectory.Append( "IReadOnlyCollection<ExchangeableRuntimeFilter> IPocoDirectoryExchangeGenerated.RuntimeFilters => _exRTFilter;" ).NewLine()
                         .Append( "ExchangeableRuntimeFilter IPocoDirectoryExchangeGenerated.GetRuntimeFilter( string name ) => GetExchangeableRuntimeFilter( name );" ).NewLine();
        }
        var ctor = pocoDirectory.FindOrCreateFunction( "internal PocoDirectory_CK()" );
        ctor.GeneratedByComment();
        var indexed = _filters.Select( ( f, idx ) => (Idx: idx, f.Name, f.Set) ).ToList();
        var shared = indexed.GroupBy( f => indexed.Take( f.Idx ).FirstOrDefault( x => x.Set.SameContentAs( f.Set ), f ) );
        var sharedPart = ctor.CreatePart();
        foreach( var g in shared )
        {
            if( g.Count() == 1 )
            {
                foreach( var f in g )
                {
                    ctor.Append( "_exRTFilter[" ).Append( f.Idx ).Append( "] = " )
                        .Append( "new ExchangeableRuntimeFilter( this, " )
                        .AppendSourceString( f.Name ).Append( ", " )
                        .AppendArray( f.Set.FlagArray )
                        .Append( " );" ).NewLine();
                }
            }
            else
            {
                sharedPart.Append( "var excSetFlags" ).Append( g.Key.Idx ).Append( " = " ).AppendArray( g.Key.Set.FlagArray ).Append( ";" ).NewLine();
                foreach( var f in g )
                {
                    ctor.Append( "_exRTFilter[" ).Append( f.Idx ).Append( "] = " )
                        .Append( "new ExchangeableRuntimeFilter( this, " )
                        .AppendSourceString( f.Name )
                        .Append( ", excSetFlags" ).Append( g.Key.Idx ).Append( " );" ).NewLine();
                }
            }
        }
    }
}
