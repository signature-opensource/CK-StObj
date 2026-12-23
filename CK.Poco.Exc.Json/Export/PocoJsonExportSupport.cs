using CK.Poco.Exc.Json;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace CK.Core;

/// <summary>
/// Supports Json serialization for <see cref="IPoco"/> types.
/// </summary>
public static class PocoJsonExportSupport
{
    /// <summary>
    /// This interface is automatically supported by IPoco.
    /// The WriteJson extension methods (<see cref="PocoJsonExportExtensions"/>) exposes it.
    /// </summary>
    public interface IWriter
    {
        /// <summary>
        /// Writes this IPoco as Json if it is allowed by the context's <see cref="PocoJsonExportOptions.TypeFilterName"/>.
        /// <para>
        /// This is a low-level method:
        /// <list type="bullet">
        ///     <item>The <paramref name="writer"/> should have been initialized with the context's <see cref="PocoJsonExportOptions.WriterOptions"/>.</item>
        ///     <item>The <see cref="Utf8JsonWriter.Flush()"/> is not called.</item>
        /// </list>
        /// </para>
        /// </summary>
        /// <param name="writer">The Json writer.</param>
        /// <param name="context">Writer context.</param>
        /// <param name="withType">
        /// When true, a 2-cells array contains the Poco's name first and then the Poco's value.
        /// When false, the Poco's value object is directly written.
        /// <para>
        /// This overrides (for the root object only), the <see cref="PocoJsonExportOptions.TypeLess"/>
        /// option.
        /// </para>
        /// </param>
        /// <returns>True if this Poco has been written, false it it has been filtered out by <see cref="PocoJsonExportOptions.TypeFilterName"/>.</returns>
        bool WriteJson( Utf8JsonWriter writer, PocoJsonWriteContext context, bool withType );

        /// <summary>
        /// Writes this IPoco as Json without its type if it is allowed by the context's <see cref="PocoJsonExportOptions.TypeFilterName"/>.
        /// <para>
        /// This is a low-level method:
        /// <list type="bullet">
        ///     <item>The <paramref name="writer"/> should have been initialized with the context's <see cref="PocoJsonExportOptions.WriterOptions"/>.</item>
        ///     <item>The <see cref="Utf8JsonWriter.Flush()"/> is not called.</item>
        /// </list>
        /// </para>
        /// </summary>
        /// <param name="writer">The Json writer.</param>
        /// <param name="context">Writer context.</param>
        /// <returns>True if this Poco has been written, false it it has been filtered out by <see cref="PocoJsonExportOptions.TypeFilterName"/>.</returns>
        bool WriteJson( Utf8JsonWriter writer, PocoJsonWriteContext context );
    }

    /// <summary>
    /// Gets whether this writer writes a name pre-encoded as a <see cref="JsonEncodedText"/> exactly as it writes
    /// the name's string: its encoder is null, <see cref="JavaScriptEncoder.Default"/> or
    /// <see cref="JavaScriptEncoder.UnsafeRelaxedJsonEscaping"/>.
    /// <para>
    /// This holds only for names made of [A-Za-z0-9_.]: none of these encoders escapes them.
    /// </para>
    /// </summary>
    /// <param name="writer">The Json writer.</param>
    /// <returns>True if pre-encoded names can be written.</returns>
    public static bool CanUsePreEncoded( Utf8JsonWriter writer )
    {
        var e = writer.Options.Encoder;
        return e == null || e == JavaScriptEncoder.Default || e == JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
    }

    /// <summary>
    /// Gets whether a name can be pre-encoded: a name made of [A-Za-z0-9_.] is never escaped by the encoders that
    /// <see cref="CanUsePreEncoded"/> accepts.
    /// </summary>
    /// <param name="name">The property or type name.</param>
    /// <returns>True if the name is not empty and made of [A-Za-z0-9_.].</returns>
    public static bool IsPreEncodable( string name )
    {
        if( name.Length == 0 ) return false;
        foreach( var c in name )
        {
            if( !char.IsAsciiLetterOrDigit( c ) && c != '_' && c != '.' ) return false;
        }
        return true;
    }
}
