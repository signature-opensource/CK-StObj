using CK.CodeGen;
using CK.Core;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace CK.Setup.PocoJson;

sealed partial class ExportCodeGenerator
{
    readonly ITypeScope _exporterType;
    readonly IPocoTypeNameMap _nameMap;
    readonly ICSCodeGenerationContext _generationContext;

    public ExportCodeGenerator( ITypeScope exporterType,
                                IPocoTypeNameMap nameMap,
                                ICSCodeGenerationContext generationContext )
    {
        _exporterType = exporterType;
        _nameMap = nameMap;
        _generationContext = generationContext;
    }

    public bool Run( IActivityMonitor monitor )
    {
        ITypeScope pocoDirectory = _generationContext.GeneratedCode.FindOrCreateAutoImplementedClass( monitor, typeof( PocoDirectory ) );
        SupportPocoDirectoryJsonExportGenerated( pocoDirectory );
        var writerMap = new JsonCodeWriterMap( _nameMap );
        if( !writerMap.Run( monitor, _generationContext, _exporterType, pocoDirectory ) ) return false;
        GenerateExportNames();
        GenerateImmutableToString( monitor );
        return true;
    }

    /// <summary>
    /// The read-only class of a Poco writes itself with the ToStringDefault options, as its mutable class does.
    /// </summary>
    void GenerateImmutableToString( IActivityMonitor monitor )
    {
        var toString = FunctionDefinition.Parse( "public override string ToString()" );
        var stubs = _generationContext.Assembly.GetPocoStubs();
        foreach( var p in _nameMap.TypeSystem.AllNonNullableTypes.OfType<IPrimaryPocoType>() )
        {
            var tRO = _generationContext.GeneratedCode.FindOrCreateAutoImplementedClass( monitor, stubs.GetPocoClass( p ) ).FindType( "Immutable_CK" );
            if( tRO != null && tRO.FindFunction( toString.Key, false ) == null )
            {
                tRO.CreateFunction( toString )
                   .Append( "=> CK.Core.PocoJsonExportExtensions.ToString( this, CK.Poco.Exc.Json.PocoJsonExportOptions.ToStringDefault, false );" );
            }
        }
    }

    /// <summary>
    /// Writes the <c>ExportNames</c> of the exporter, after the <c>_typeNames</c> that the AnyWriter writes (a static
    /// field initializer can only use the fields above it): the property names of the Pocos and named records of the
    /// serializable set, at <c>[index >> 1][field index]</c>.
    /// </summary>
    void GenerateExportNames()
    {
        var pascal = new StringBuilder();
        var camel = new StringBuilder();
        var cells = new StringBuilder();
        foreach( var type in _nameMap.TypeSystem.AllNonNullableTypes )
        {
            // The generated writer skips the cells whose type is not serializable: the visitor must know them.
            if( type is IRecordPocoType { IsAnonymous: true } a
                && _nameMap.TypeSet.Contains( a )
                && !a.Fields.All( f => _nameMap.TypeSet.Contains( f.Type ) ) )
            {
                cells.Append( "new bool[] {" ).AppendJoin( ',', a.Fields.Select( f => _nameMap.TypeSet.Contains( f.Type ) ? "true" : "false" ) ).Append( "}," );
            }
            else
            {
                cells.Append( "null," );
            }
            IEnumerable<IPocoField>? fields = !_nameMap.TypeSet.Contains( type )
                                                ? null
                                                : type switch
                                                {
                                                    IPrimaryPocoType p => p.Fields,
                                                    IRecordPocoType { IsAnonymous: false } r => r.Fields,
                                                    _ => null
                                                };
            if( fields == null )
            {
                pascal.Append( "null," );
                camel.Append( "null," );
                continue;
            }
            pascal.Append( "new string[] {" );
            camel.Append( "new string[] {" );
            int i = 0;
            foreach( var f in fields )
            {
                Throw.DebugAssert( "The field index is its position.", f.Index == i++ );
                pascal.Append( f.Name.ToSourceString() ).Append( ',' );
                camel.Append( System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName( f.Name ).ToSourceString() ).Append( ',' );
            }
            pascal.Append( "}," );
            camel.Append( "}," );
        }
        _exporterType.Append( "internal static readonly CK.Poco.Exc.Json.PocoJsonExportNames ExportNames = new CK.Poco.Exc.Json.PocoJsonExportNames( new string[]?[] {" )
                     .Append( pascal.ToString() ).Append( "}, new string[]?[] {" )
                     .Append( camel.ToString() ).Append( "}, new bool[]?[] {" )
                     .Append( cells.ToString() ).Append( "}, _typeNames, _userMessageTypeIndex, _simpleUserMessageTypeIndex );" ).NewLine();
    }

    void SupportPocoDirectoryJsonExportGenerated( ITypeScope pocoDirectory )
    {
        pocoDirectory.Definition.BaseTypes.Add( new ExtendedTypeName( "CK.Core.IPocoDirectoryJsonExportGenerated" ) );
        var wAny = pocoDirectory
                        .CreateFunction( "bool CK.Core.IPocoDirectoryJsonExportGenerated.WriteAnyJson( " +
                                                    "System.Text.Json.Utf8JsonWriter w, " +
                                                    "object? o, " +
                                                    "Poco.Exc.Json.PocoJsonWriteContext wCtx )" );

        // The root of WriteAnyJson has its type unless TypeLess.
        wAny.GeneratedByComment()
            .Append( "return CK.Poco.Exc.Json.PocoJsonWriter.Write( this, w, o, wCtx, !wCtx.Options.TypeLess );" );

        var wPoco = pocoDirectory
                        .CreateFunction( "bool CK.Core.IPocoDirectoryJsonExportGenerated.WriteJson( " +
                                                    "System.Text.Json.Utf8JsonWriter w, " +
                                                    "IPoco? o," +
                                                    "Poco.Exc.Json.PocoJsonWriteContext wCtx, " +
                                                    "bool withType )" );

        pocoDirectory.Append( "CK.Poco.Exc.Json.PocoJsonExportNames CK.Core.IPocoDirectoryJsonExportGenerated.ExportNames => " )
                     .Append( _exporterType.FullName ).Append( ".ExportNames;" ).NewLine();

        wPoco.GeneratedByComment()
            .Append( "return CK.Poco.Exc.Json.PocoJsonWriter.Write( this, w, o, wCtx, withType );" );
    }

}
