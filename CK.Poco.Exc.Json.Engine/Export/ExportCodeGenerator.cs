using CK.CodeGen;
using CK.Core;
using System.Collections.Generic;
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
        return true;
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
        foreach( var type in _nameMap.TypeSystem.AllNonNullableTypes )
        {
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
                     .Append( camel.ToString() ).Append( "}, _typeNames, _userMessageTypeIndex, _simpleUserMessageTypeIndex );" ).NewLine();
    }

    void SupportPocoDirectoryJsonExportGenerated( ITypeScope pocoDirectory )
    {
        pocoDirectory.Definition.BaseTypes.Add( new ExtendedTypeName( "CK.Core.IPocoDirectoryJsonExportGenerated" ) );
        var wAny = pocoDirectory
                        .CreateFunction( "bool CK.Core.IPocoDirectoryJsonExportGenerated.WriteAnyJson( " +
                                                    "System.Text.Json.Utf8JsonWriter w, " +
                                                    "object? o, " +
                                                    "Poco.Exc.Json.PocoJsonWriteContext wCtx )" );

        wAny.GeneratedByComment()
            .Append( "return " ).Append( _exporterType.FullName ).Append( ".WriteAny( w, o, wCtx );" );

        var wPoco = pocoDirectory
                        .CreateFunction( "bool CK.Core.IPocoDirectoryJsonExportGenerated.WriteJson( " +
                                                    "System.Text.Json.Utf8JsonWriter w, " +
                                                    "IPoco? o," +
                                                    "Poco.Exc.Json.PocoJsonWriteContext wCtx, " +
                                                    "bool withType )" );

        pocoDirectory.Append( "CK.Poco.Exc.Json.PocoJsonExportNames CK.Core.IPocoDirectoryJsonExportGenerated.ExportNames => " )
                     .Append( _exporterType.FullName ).Append( ".ExportNames;" ).NewLine();

        wPoco.GeneratedByComment()
            .Append( """
                if( o == null )
                {
                    w.WriteNullValue();
                    return true;
                }
                return System.Runtime.CompilerServices.Unsafe.As<PocoJsonExportSupport.IWriter>( o ).WriteJson( w, wCtx, withType );
                """ );
    }

}
