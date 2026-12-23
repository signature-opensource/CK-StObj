using CK.Core;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace CK.Poco.Exc.Json;

/// <summary>
/// The Json writer as a Poco visitor: <see cref="PocoDirectory.Visit{TV, TR}"/> with this visitor and the context's
/// <see cref="ExchangeableRuntimeFilter.Flags"/> writes what the generated writer writes.
/// </summary>
public struct PocoJsonWriter : IPocoVisitor<bool>
{
    // The state of a dictionary: its Item slots describe the entries (no envelope). And the state of an entry whose
    // key is a string, written as a property name.
    static readonly object _dictionaryState = new object();
    static readonly object _stringKeyEntryState = new object();

    readonly Utf8JsonWriter _w;
    readonly PocoJsonWriteContext _context;
    readonly PocoJsonExportNames _names;
    readonly bool _withType;
    readonly bool _preEncoded;
    bool _written;
    // Set by EnterSlot when the next node opens a [type name, value] envelope.
    bool _pendingEnvelope;
    bool _rootEnvelope;
    // An entry whose value has an unknown type: nothing is written until Value throws, where the generated writer
    // throws (before the key).
    bool _unknownEntry;
    int _depth;

    /// <summary>
    /// Initializes a writer.
    /// </summary>
    /// <param name="w">The Json writer.</param>
    /// <param name="context">The write context.</param>
    /// <param name="names">The names (<see cref="IPocoDirectoryJsonExportGenerated.ExportNames"/>).</param>
    /// <param name="withType">
    /// True to write the root as a 2-cells array (its type name and its value). This overrides, for the root only,
    /// the <see cref="PocoJsonExportOptions.TypeLess"/> option.
    /// </param>
    public PocoJsonWriter( Utf8JsonWriter w, PocoJsonWriteContext context, PocoJsonExportNames names, bool withType )
    {
        Throw.CheckNotNullArgument( w );
        Throw.CheckNotNullArgument( context );
        Throw.CheckNotNullArgument( names );
        _w = w;
        _context = context;
        _names = names;
        _withType = withType;
        _preEncoded = PocoJsonExportSupport.CanUsePreEncoded( w );
    }

    /// <summary>
    /// Writes a value (null, a Poco, a read-only Poco or any other value of the Poco type system) with this visitor and
    /// the context's runtime filter.
    /// </summary>
    /// <param name="directory">The Poco directory.</param>
    /// <param name="w">The Json writer.</param>
    /// <param name="o">The value to write.</param>
    /// <param name="context">The write context.</param>
    /// <param name="withType">True to write the root as a 2-cells array (its type name and its value).</param>
    /// <returns>True if the value has been written (a null is), false if the type filter excludes it.</returns>
    public static bool Write( PocoDirectory directory, Utf8JsonWriter w, object? o, PocoJsonWriteContext context, bool withType )
    {
        if( o == null )
        {
            w.WriteNullValue();
            return true;
        }
        var v = new PocoJsonWriter( w, context, ((IPocoDirectoryJsonExportGenerated)directory).ExportNames, withType );
        directory.Visit<PocoJsonWriter, bool>( ref v, o, PocoVisitMode.None, context.RuntimeFilter.Flags );
        return v.Written;
    }

    /// <summary>
    /// Gets whether the root has been written: false when the type filter excludes it.
    /// </summary>
    public readonly bool Written => _written;

    /// <inheritdoc/>
    public static bool VisitsValues => true;

    // The root's envelope follows withType, a polymorphic slot's the TypeLess option (the Item slot of a dictionary
    // describes its entry: the entry's Value slot has the envelope).
    readonly bool HasEnvelope( object? state, in PocoSlot s ) => s.Kind == PocoSlotKind.Root
                                                                    ? _withType
                                                                    : s.IsPolymorphic && !_context.Options.TypeLess && state != _dictionaryState;

    /// <inheritdoc/>
    public bool EnterSlot( object? state, in PocoSlot s )
    {
        // A cell whose type is not serializable is not written (its position is lost, as today).
        if( s.Kind == PocoSlotKind.Cell && !_names.IsSerializableCell( s.OwnerTypeIndex, s.Index ) ) return false;
        if( !s.InSet )
        {
            // An unknown runtime type in a field or an entry's value: Value (that has the value) throws, nothing is
            // written before. Elsewhere it is skipped like a filtered one.
            if( s.TypeIndex < 0 && (s.Kind is PocoSlotKind.Field or PocoSlotKind.Value || (s.Kind == PocoSlotKind.Item && state == _dictionaryState)) )
            {
                if( s.Kind == PocoSlotKind.Item ) _unknownEntry = true;
                return true;
            }
            // A cell keeps its position: it is written as null.
            if( s.Kind == PocoSlotKind.Cell ) _w.WriteNullValue();
            return false;
        }
        switch( s.Kind )
        {
            case PocoSlotKind.Root:
                _written = true;
                break;
            case PocoSlotKind.Field:
                _names.WritePropertyName( _w, s.OwnerTypeIndex, s.Index, _context.Options.UseCamelCase, _preEncoded );
                break;
            case PocoSlotKind.Key when _unknownEntry:
                return false;
        }
        _pendingEnvelope = HasEnvelope( state, s );
        return true;
    }

    /// <inheritdoc/>
    public bool Enter( in PocoNode n, out object? state )
    {
        state = null;
        if( _pendingEnvelope )
        {
            _pendingEnvelope = false;
            _w.WriteStartArray();
            WriteTypeName( n.TypeIndex );
            if( _depth == 0 ) _rootEnvelope = true;
        }
        switch( n.Kind )
        {
            case PocoNodeKind.Poco:
            case PocoNodeKind.Record:
                _w.WriteStartObject();
                break;
            case PocoNodeKind.AnonymousRecord:
            case PocoNodeKind.Collection:
                _w.WriteStartArray();
                break;
            case PocoNodeKind.Dictionary:
                // A string key is a property name; any other key gives [[k,v],...].
                state = _dictionaryState;
                if( n.HasStringKeys ) _w.WriteStartObject();
                else _w.WriteStartArray();
                break;
            default:
                Throw.DebugAssert( n.Kind == PocoNodeKind.Entry );
                if( n.HasStringKeys ) state = _stringKeyEntryState;
                else if( !_unknownEntry ) _w.WriteStartArray();
                break;
        }
        ++_depth;
        return true;
    }

    /// <inheritdoc/>
    public void Value<T>( object? state, in PocoSlot s, in T value )
    {
        _pendingEnvelope = false;
        if( value is null )
        {
            // A null where an object is required is an error in a field or a dictionary value (the generated writer
            // throws a NullReferenceException there); a collection item or a record cell is written as null.
            if( s.IsPolymorphic && (s.TypeIndex & 1) == 0 && s.Kind is PocoSlotKind.Field or PocoSlotKind.Value )
            {
                _w.ThrowJsonException( "A non nullable value is null." );
            }
            _w.WriteNullValue();
            return;
        }
        if( s.TypeIndex < 0 ) _w.ThrowJsonException( $"Non serializable type: {value.GetType()}" );
        if( s.Kind == PocoSlotKind.Key && state == _stringKeyEntryState )
        {
            // Written raw: no camel case.
            _w.WritePropertyName( Unsafe.As<string>( value ) );
            return;
        }
        bool envelope = HasEnvelope( state, s );
        if( envelope )
        {
            _w.WriteStartArray();
            WriteTypeName( s.TypeIndex );
        }
        WriteValue( value );
        if( envelope ) _w.WriteEndArray();
    }

    /// <inheritdoc/>
    public readonly void Child( object? state, in PocoSlot s, bool child )
    {
        // The root's envelope is closed by Leave: Child is not called for the root.
        if( HasEnvelope( state, s ) ) _w.WriteEndArray();
    }

    /// <inheritdoc/>
    public bool Leave( scoped in PocoNode n, object? state )
    {
        switch( n.Kind )
        {
            case PocoNodeKind.Poco:
            case PocoNodeKind.Record:
                _w.WriteEndObject();
                break;
            case PocoNodeKind.AnonymousRecord:
            case PocoNodeKind.Collection:
                _w.WriteEndArray();
                break;
            case PocoNodeKind.Dictionary:
                if( n.HasStringKeys ) _w.WriteEndObject();
                else _w.WriteEndArray();
                break;
            default:
                if( !n.HasStringKeys ) _w.WriteEndArray();
                break;
        }
        if( --_depth == 0 && _rootEnvelope )
        {
            _rootEnvelope = false;
            _w.WriteEndArray();
        }
        return true;
    }

    /// <inheritdoc/>
    public readonly bool Reference( scoped in PocoNode n, object? remembered, bool isCycle )
    {
        // In PocoVisitMode.None, Reference is only called for a cycle.
        return Throw.InvalidOperationException<bool>( $"A cycle cannot be written in Json: '{_names.GetTypeName( n.TypeIndex )}' is met again." );
    }

    readonly void WriteTypeName( int typeIndex ) => _names.WriteTypeName( _w, typeIndex, _context.Options.UserMessageFormat != UserMessageSimplifiedFormat.None, _preEncoded );

    // The basic types, as the generated writer writes them (an enum arrives as its underlying type).
    readonly void WriteValue<T>( in T value )
    {
        var w = _w;
        if( typeof( T ) == typeof( int ) ) w.WriteNumberValue( As<T, int>( value ) );
        else if( typeof( T ) == typeof( string ) ) w.WriteStringValue( Unsafe.As<string>( value ) );
        else if( typeof( T ) == typeof( bool ) ) w.WriteBooleanValue( As<T, bool>( value ) );
        else if( typeof( T ) == typeof( uint ) ) w.WriteNumberValue( As<T, uint>( value ) );
        else if( typeof( T ) == typeof( short ) ) w.WriteNumberValue( As<T, short>( value ) );
        else if( typeof( T ) == typeof( ushort ) ) w.WriteNumberValue( As<T, ushort>( value ) );
        else if( typeof( T ) == typeof( byte ) ) w.WriteNumberValue( As<T, byte>( value ) );
        else if( typeof( T ) == typeof( sbyte ) ) w.WriteNumberValue( As<T, sbyte>( value ) );
        else if( typeof( T ) == typeof( double ) ) w.WriteNumberValue( As<T, double>( value ) );
        else if( typeof( T ) == typeof( float ) ) w.WriteNumberValue( As<T, float>( value ) );
        else if( typeof( T ) == typeof( long ) ) w.WriteStringValue( As<T, long>( value ).ToString( NumberFormatInfo.InvariantInfo ) );
        else if( typeof( T ) == typeof( ulong ) ) w.WriteStringValue( As<T, ulong>( value ).ToString( NumberFormatInfo.InvariantInfo ) );
        else if( typeof( T ) == typeof( decimal ) ) w.WriteStringValue( As<T, decimal>( value ).ToString( NumberFormatInfo.InvariantInfo ) );
        else if( typeof( T ) == typeof( Guid ) ) w.WriteStringValue( As<T, Guid>( value ) );
        else if( typeof( T ) == typeof( DateTime ) ) w.WriteStringValue( As<T, DateTime>( value ) );
        else if( typeof( T ) == typeof( DateTimeOffset ) ) w.WriteStringValue( As<T, DateTimeOffset>( value ) );
        // See JsonCodeWriterMap: "R" keeps every digit, a TimeSpan is its ticks.
        else if( typeof( T ) == typeof( BigInteger ) ) w.WriteStringValue( As<T, BigInteger>( value ).ToString( "R", NumberFormatInfo.InvariantInfo ) );
        else if( typeof( T ) == typeof( TimeSpan ) ) w.WriteStringValue( As<T, TimeSpan>( value ).Ticks.ToString( NumberFormatInfo.InvariantInfo ) );
        else if( typeof( T ) == typeof( char ) ) w.WriteStringValue( new ReadOnlySpan<char>( in As<T, char>( value ) ) );
        else if( typeof( T ) == typeof( UserMessage ) )
        {
            var format = _context.Options.UserMessageFormat;
            if( format == UserMessageSimplifiedFormat.String ) GlobalizationJsonHelper.WriteAsString( w, in As<T, UserMessage>( value ) );
            else GlobalizationJsonHelper.WriteAsJsonArray( w, in As<T, UserMessage>( value ), format == UserMessageSimplifiedFormat.Simple );
        }
        else if( typeof( T ) == typeof( SimpleUserMessage ) )
        {
            if( _context.Options.UserMessageFormat == UserMessageSimplifiedFormat.String ) GlobalizationJsonHelper.WriteAsString( w, in As<T, SimpleUserMessage>( value ) );
            else GlobalizationJsonHelper.WriteAsJsonArray( w, in As<T, SimpleUserMessage>( value ) );
        }
        else if( typeof( T ) == typeof( FormattedString ) ) GlobalizationJsonHelper.WriteAsJsonArray( w, in As<T, FormattedString>( value ) );
        else if( value is byte[] bytes ) w.WriteBase64StringValue( bytes );
        // The read-only form of a byte array (held by an object of a read-only Poco).
        else if( value is IReadOnlyList<byte> roBytes ) w.WriteBase64StringValue( [.. roBytes] );
        else if( value is MCString mc ) GlobalizationJsonHelper.WriteAsJsonArray( w, mc );
        else if( value is CodeString cs ) GlobalizationJsonHelper.WriteAsJsonArray( w, cs );
        else if( value is ExtendedCultureInfo c ) w.WriteStringValue( c.Name );
        else Throw.NotSupportedException( $"Non serializable type: {value!.GetType().ToCSharpName( false )}" );

        static ref readonly TTo As<TFrom, TTo>( in TFrom v ) => ref Unsafe.As<TFrom, TTo>( ref Unsafe.AsRef( in v ) );
    }
}
