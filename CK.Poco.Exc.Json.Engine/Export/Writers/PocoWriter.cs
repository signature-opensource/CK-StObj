using CK.CodeGen;
using CK.Core;
using System.Collections.Generic;
using System.Linq;

namespace CK.Setup.PocoJson;



sealed class PocoWriter : JsonCodeWriter
{
    readonly IPrimaryPocoType _type;

    public PocoWriter( ExportCodeWriterMap map, IPrimaryPocoType type )
        : base( map )
    {
        _type = type;
    }

    public override void RawWrite( ICodeWriter writer, string variableName )
    {
        writer.Append( "((PocoJsonExportSupport.IWriter)" ).Append( variableName ).Append( ").WriteJson( w, wCtx );" );
    }

    protected override void GenerateSupportCode( IActivityMonitor monitor,
                                                 ICSCodeGenerationContext generationContext,
                                                 ExportCodeWriterMap writers,
                                                 ITypeScope exporterType,
                                                 ITypeScope pocoDirectoryType )
    {
        // Each Poco class is a PocoJsonExportSupport.IWriter.
        var pocoClass = generationContext.GeneratedCode.FindOrCreateAutoImplementedClass( monitor, generationContext.Assembly.GetPocoStubs().GetPocoClass( _type ) );
        pocoClass.Definition.BaseTypes.Add( new ExtendedTypeName( "PocoJsonExportSupport.IWriter" ) );

        using( pocoClass.Region() )
        {
            var typeName = writers.NameMap.GetName( _type );
            bool preEncodedTypeName = IsPreEncodable( typeName );
            if( preEncodedTypeName )
            {
                pocoClass.Append( "static readonly System.Text.Json.JsonEncodedText _jT = System.Text.Json.JsonEncodedText.Encode( " )
                         .AppendSourceString( typeName ).Append( " );" ).NewLine();
            }
            GenerateEncodedNames( pocoClass, writers, _type.Fields.Where( f => f.FieldAccess != PocoFieldAccessKind.AbstractReadOnly ) );
            // The Write method.
            pocoClass.Append( "public bool WriteJson( System.Text.Json.Utf8JsonWriter w, CK.Poco.Exc.Json.PocoJsonWriteContext wCtx, bool withType )" )
                     .OpenBlock()
                     .Append( "if( wCtx.RuntimeFilter.Contains(" ).Append( _type.Index >> 1 ).Append( ") )" )
                     .OpenBlock()
                     .Append( "bool u8 = CK.Core.PocoJsonExportSupport.CanUsePreEncoded( w );" ).NewLine()
                     .Append( "if( withType )" )
                     .OpenBlock()
                     .Append( "w.WriteStartArray();" ).NewLine()
                     .Append( preEncodedTypeName ? "if( u8 ) w.WriteStringValue( _jT ); else " : "" )
                     .Append( "w.WriteStringValue(" ).AppendSourceString( typeName ).Append( ");" ).NewLine()
                     .CloseBlock()
                     .Append( "DoWriteJson( w, wCtx, u8 );" ).NewLine()
                     .Append( "if( withType ) w.WriteEndArray();" ).NewLine()
                     .Append( "return true;" )
                     .CloseBlock()
                     .Append( "return false;" )
                     .CloseBlock();

            pocoClass.Append( "public bool WriteJson( System.Text.Json.Utf8JsonWriter w, CK.Poco.Exc.Json.PocoJsonWriteContext wCtx )" )
                     .OpenBlock()
                     .Append( "if( wCtx.RuntimeFilter.Contains(" ).Append( _type.Index >> 1 ).Append( ") )" )
                     .OpenBlock()
                     .Append( "DoWriteJson( w, wCtx, CK.Core.PocoJsonExportSupport.CanUsePreEncoded( w ) );" ).NewLine()
                     .Append( "return true;" ).NewLine()
                     .CloseBlock()
                     .Append( "return false;" ).NewLine()
                     .CloseBlock();

            pocoClass.Append( "void DoWriteJson( System.Text.Json.Utf8JsonWriter w, CK.Poco.Exc.Json.PocoJsonWriteContext wCtx, bool u8 )" )
                     .OpenBlock()
                     .Append( "w.WriteStartObject();" ).NewLine()
                     .Append( writer =>
                     {
                         foreach( var f in _type.Fields )
                         {
                             if( f.FieldAccess != PocoFieldAccessKind.AbstractReadOnly
                                 && writers.NameMap.TypeSet.Contains( f.Type ) )
                             {
                                 Throw.DebugAssert( "If the field is a struct, it is by ref: we don't need a copy even for records.",
                                                    f.Type is not IRecordPocoType r || f.FieldAccess == PocoFieldAccessKind.IsByRef );
                                 GenerateWriteField( writer, writers, f, f.PrivateFieldName, requiresCopy: false );
                             }
                         }
                     } )
                     .Append( "w.WriteEndObject();" ).NewLine()
                     .CloseBlock();
            var toString = FunctionDefinition.Parse( "public override string ToString()" );
            if( pocoClass.FindFunction( toString.Key, false ) == null )
            {
                pocoClass.CreateFunction( toString )
                         .Append( "=> PocoJsonExportExtensions.ToString( this, CK.Poco.Exc.Json.PocoJsonExportOptions.ToStringDefault, false );" );
            }
        }
    }

    /// <summary>
    /// A name made of [A-Za-z0-9_.] is never escaped by the encoders that <see cref="PocoJsonExportSupport.CanUsePreEncoded"/> accepts.
    /// </summary>
    internal static bool IsPreEncodable( string name )
    {
        if( name.Length == 0 ) return false;
        foreach( var c in name )
        {
            if( !char.IsAsciiLetterOrDigit( c ) && c != '_' && c != '.' ) return false;
        }
        return true;
    }

    /// <summary>
    /// Emits the pre-encoded property names (both casings) that <see cref="GenerateWriteField"/> writes, once per scope.
    /// This must be called in the type scope, before the method that writes the fields.
    /// </summary>
    internal static void GenerateEncodedNames( ITypeScope code, ExportCodeWriterMap writers, IEnumerable<IPocoField> fields )
    {
        foreach( var f in fields )
        {
            if( writers.NameMap.TypeSet.Contains( f.Type ) && IsPreEncodable( f.Name ) && code.Memory.TryAdd( "CK.PocoJson.U8:" + f.Name, null ) )
            {
                code.Append( "static readonly System.Text.Json.JsonEncodedText _jP_" ).Append( f.Name )
                    .Append( " = System.Text.Json.JsonEncodedText.Encode( " ).AppendSourceString( f.Name ).Append( " ), _jC_" ).Append( f.Name )
                    .Append( " = System.Text.Json.JsonEncodedText.Encode( " ).AppendSourceString( System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName( f.Name ) )
                    .Append( " );" ).NewLine();
            }
        }
    }

    internal static void GenerateWriteField( ITypeScope code, ExportCodeWriterMap writers, IPocoField f, string implFieldName, bool requiresCopy )
    {
        Throw.DebugAssert( writers.NameMap.TypeSet.Contains( f.Type ) );
        if( f.Type.IsPolymorphic )
        {
            if( f.Type.IsNullable )
            {
                code.Append( "if( " ).Append( implFieldName ).Append( " == null )" )
                .OpenBlock();
                GenerateWritePropertyName( code, f.Name );
                code.Append( "w.WriteNullValue();" )
                    .CloseBlock()
                    .Append( "else" )
                    .OpenBlock();
            }
            // A read-only Poco (in an object field) is written as its mutable twin.
            code.Append( "object oW = " ).Append( implFieldName ).Append( " is IImmutablePoco roW ? (object)roW.ToMutable() : " ).Append( implFieldName ).Append( ";" ).NewLine()
                .Append( "int index = PocoDirectory_CK.NonNullableFinalTypes.GetValueOrDefault( oW.GetType(), -1 );" ).NewLine()
                .Append( """if( index < 0 ) w.ThrowJsonException( $"Non serializable type: {oW.GetType()}" );""" ).NewLine()
                .Append( "if( wCtx.RuntimeFilter.Contains( index >> 1 ) )" )
                .OpenBlock();
            GenerateWritePropertyName( code, f.Name );
            code.Append( "CK.Poco.Exc.JsonGen.Exporter.WriteNonNullableFinalType( w, wCtx, index, oW );" )
                .CloseBlock();

            if( f.Type.IsNullable ) code.CloseBlock();
        }
        else
        {
            code.Append( "if( wCtx.RuntimeFilter.Contains(" ).Append( f.Type.Index >> 1 ).Append( ") )" )
                .OpenBlock();
            GenerateWritePropertyName( code, f.Name );
            if( requiresCopy )
            {
                var local = "loc" + f.Name;
                code.Append( "var " ).Append( local ).Append( " = " ).Append( implFieldName ).Append( ";" ).NewLine();
                implFieldName = local;
            }
            writers.GetWriter( f.Type ).GenerateWrite( code, f.Type, implFieldName );
            code.CloseBlock();
        }
    }

    // Requires a "bool u8" in scope (see PocoJsonExportSupport.CanUsePreEncoded) and GenerateEncodedNames.
    static void GenerateWritePropertyName( ICodeWriter writer, string name )
    {
        if( IsPreEncodable( name ) )
        {
            writer.Append( "if( u8 ) w.WritePropertyName( wCtx.Options.UseCamelCase ? _jC_" ).Append( name )
                  .Append( " : _jP_" ).Append( name ).Append( " ); else " );
        }
        writer.Append( "w.WritePropertyName( wCtx.Options.UseCamelCase ? " )
              .AppendSourceString( System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName( name ) )
              .Append( " : " )
              .AppendSourceString( name )
              .Append( " );" ).NewLine();
    }

}
