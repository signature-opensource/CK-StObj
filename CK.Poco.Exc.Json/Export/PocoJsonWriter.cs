using CK.Core;
using System;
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
    readonly Utf8JsonWriter _w;
    readonly PocoJsonWriteContext _context;
    readonly PocoJsonExportNames _names;
    readonly bool _withType;
    readonly bool _preEncoded;
    bool _written;
    // Set by EnterSlot when the next node opens a [type name, value] envelope.
    bool _pendingEnvelope;
    bool _rootEnvelope;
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
    /// Gets whether the root has been written: false when the type filter excludes it.
    /// </summary>
    public readonly bool Written => _written;

    /// <inheritdoc/>
    public static bool VisitsValues => true;

    // The root's envelope follows withType, a polymorphic slot's the TypeLess option.
    readonly bool HasEnvelope( in PocoSlot s ) => s.Kind == PocoSlotKind.Root ? _withType : s.IsPolymorphic && !_context.Options.TypeLess;

    /// <inheritdoc/>
    public bool EnterSlot( object? state, in PocoSlot s )
    {
        if( !s.InSet )
        {
            // A cell keeps its position: it is written as null.
            if( s.Kind == PocoSlotKind.Cell ) _w.WriteNullValue();
            return false;
        }
        if( s.Kind == PocoSlotKind.Root ) _written = true;
        else if( s.Kind == PocoSlotKind.Field ) _names.WritePropertyName( _w, s.OwnerTypeIndex, s.Index, _context.Options.UseCamelCase, _preEncoded );
        _pendingEnvelope = HasEnvelope( s );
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
                _w.WriteStartArray();
                break;
            default:
                // shortcut: Task 9 of the part 0 plan writes the collections, dictionaries and entries.
                return Throw.NotSupportedException<bool>( n.Kind.ToString() );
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
            _w.WriteNullValue();
            return;
        }
        bool envelope = HasEnvelope( s );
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
        if( HasEnvelope( s ) ) _w.WriteEndArray();
    }

    /// <inheritdoc/>
    public bool Leave( scoped in PocoNode n, object? state )
    {
        if( n.Kind == PocoNodeKind.AnonymousRecord ) _w.WriteEndArray();
        else _w.WriteEndObject();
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
        // shortcut: Task 9 of the part 0 plan names the type met again.
        return Throw.InvalidOperationException<bool>( "A cycle cannot be written in Json." );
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
        else if( value is MCString mc ) GlobalizationJsonHelper.WriteAsJsonArray( w, mc );
        else if( value is CodeString cs ) GlobalizationJsonHelper.WriteAsJsonArray( w, cs );
        else if( value is ExtendedCultureInfo c ) w.WriteStringValue( c.Name );
        else Throw.NotSupportedException( $"Non serializable type: {value!.GetType().ToCSharpName( false )}" );

        static ref readonly TTo As<TFrom, TTo>( in TFrom v ) => ref Unsafe.As<TFrom, TTo>( ref Unsafe.AsRef( in v ) );
    }
}
