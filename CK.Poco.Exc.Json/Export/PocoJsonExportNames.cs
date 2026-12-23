using CK.Core;
using System.Text.Json;

namespace CK.Poco.Exc.Json;

/// <summary>
/// The property and type names that the <see cref="PocoJsonWriter"/> writes, built once by the generated code
/// (<see cref="IPocoDirectoryJsonExportGenerated.ExportNames"/>), with their pre-encoded forms.
/// <para>
/// The tables are indexed by <c>typeIndex &gt;&gt; 1</c>: a type and its nullable share their names.
/// </para>
/// </summary>
public sealed class PocoJsonExportNames
{
    readonly string[]?[] _pascalNames;
    readonly string[]?[] _camelNames;
    readonly JsonEncodedText[]?[] _pascalNamesU8;
    readonly JsonEncodedText[]?[] _camelNamesU8;
    readonly string?[] _typeNames;
    readonly JsonEncodedText[] _typeNamesU8;
    readonly int _userMessageIndex;
    readonly int _simpleUserMessageIndex;
    readonly bool[]?[] _serializableCells;

    /// <summary>
    /// Initializes the names.
    /// </summary>
    /// <param name="pascalNames">The property names of the Pocos and named records at <c>[typeIndex &gt;&gt; 1][fieldIndex]</c>, null for the other types.</param>
    /// <param name="camelNames">The same names in camel case.</param>
    /// <param name="serializableCells">
    /// The cells of an anonymous record at <c>[typeIndex &gt;&gt; 1]</c> whose type is serializable, null when they all are.
    /// </param>
    /// <param name="typeNames">The type names at <c>[typeIndex &gt;&gt; 1]</c>, null when the type has no name.</param>
    /// <param name="userMessageIndex">The <c>typeIndex &gt;&gt; 1</c> of UserMessage, -1 when it is not serializable.</param>
    /// <param name="simpleUserMessageIndex">The <c>typeIndex &gt;&gt; 1</c> of SimpleUserMessage, -1 when it is not serializable.</param>
    public PocoJsonExportNames( string[]?[] pascalNames, string[]?[] camelNames, bool[]?[] serializableCells, string?[] typeNames, int userMessageIndex, int simpleUserMessageIndex )
    {
        Throw.CheckNotNullArgument( serializableCells );
        Throw.CheckNotNullArgument( pascalNames );
        Throw.CheckNotNullArgument( camelNames );
        Throw.CheckNotNullArgument( typeNames );
        _pascalNames = pascalNames;
        _serializableCells = serializableCells;
        _camelNames = camelNames;
        _pascalNamesU8 = EncodeAll( pascalNames );
        _camelNamesU8 = EncodeAll( camelNames );
        _typeNames = typeNames;
        _typeNamesU8 = Encode( typeNames );
        _userMessageIndex = userMessageIndex;
        _simpleUserMessageIndex = simpleUserMessageIndex;

        static JsonEncodedText[]?[] EncodeAll( string[]?[] names )
        {
            var r = new JsonEncodedText[]?[names.Length];
            for( int i = 0; i < names.Length; ++i )
            {
                if( names[i] != null ) r[i] = Encode( names[i]! );
            }
            return r;
        }

        // Default when the name is null or must be escaped.
        static JsonEncodedText[] Encode( string?[] names )
        {
            var r = new JsonEncodedText[names.Length];
            for( int i = 0; i < names.Length; ++i )
            {
                var n = names[i];
                if( n != null && PocoJsonExportSupport.IsPreEncodable( n ) ) r[i] = JsonEncodedText.Encode( n );
            }
            return r;
        }
    }

    /// <summary>
    /// Writes the name of a field of a Poco or a named record.
    /// </summary>
    /// <param name="w">The writer.</param>
    /// <param name="ownerTypeIndex">The type index of the Poco or the record.</param>
    /// <param name="fieldIndex">The field index.</param>
    /// <param name="camel">True to write the camel case name.</param>
    /// <param name="preEncoded">True when <see cref="PocoJsonExportSupport.CanUsePreEncoded(Utf8JsonWriter)"/> is true for the writer.</param>
    public void WritePropertyName( Utf8JsonWriter w, int ownerTypeIndex, int fieldIndex, bool camel, bool preEncoded )
    {
        int i = ownerTypeIndex >> 1;
        if( preEncoded )
        {
            var e = (camel ? _camelNamesU8 : _pascalNamesU8)[i]![fieldIndex];
            if( !e.EncodedUtf8Bytes.IsEmpty )
            {
                w.WritePropertyName( e );
                return;
            }
        }
        w.WritePropertyName( (camel ? _camelNames : _pascalNames)[i]![fieldIndex] );
    }

    /// <summary>
    /// Gets whether a cell of an anonymous record is written: a cell whose type is not serializable is not
    /// (whereas a cell whose type is excluded by the runtime filter is written as null).
    /// </summary>
    /// <param name="ownerTypeIndex">The anonymous record's type index.</param>
    /// <param name="cellIndex">The cell index.</param>
    /// <returns>True if the cell is written.</returns>
    public bool IsSerializableCell( int ownerTypeIndex, int cellIndex )
    {
        var c = _serializableCells[ownerTypeIndex >> 1];
        return c == null || c[cellIndex];
    }

    /// <summary>
    /// Gets the name of a type.
    /// </summary>
    /// <param name="typeIndex">The type index.</param>
    /// <returns>The name, null when the type has no name.</returns>
    public string? GetTypeName( int typeIndex ) => _typeNames[typeIndex >> 1];

    /// <summary>
    /// Writes the name of a type as a string value.
    /// </summary>
    /// <param name="w">The writer.</param>
    /// <param name="typeIndex">The type index.</param>
    /// <param name="userMessageAsSimple">True to write the SimpleUserMessage name for a UserMessage.</param>
    /// <param name="preEncoded">True when <see cref="PocoJsonExportSupport.CanUsePreEncoded(Utf8JsonWriter)"/> is true for the writer.</param>
    public void WriteTypeName( Utf8JsonWriter w, int typeIndex, bool userMessageAsSimple, bool preEncoded )
    {
        int i = typeIndex >> 1;
        if( userMessageAsSimple && i == _userMessageIndex ) i = _simpleUserMessageIndex;
        if( preEncoded && !_typeNamesU8[i].EncodedUtf8Bytes.IsEmpty ) w.WriteStringValue( _typeNamesU8[i] );
        else w.WriteStringValue( _typeNames[i] );
    }
}
