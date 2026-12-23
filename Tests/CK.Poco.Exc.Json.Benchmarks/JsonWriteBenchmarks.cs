using BenchmarkDotNet.Attributes;
using CK.Core;
using CK.Testing;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Buffers;
using System.Text.Json;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

namespace CK.Poco.Exc.Json.Benchmarks;

[MemoryDiagnoser]
public class JsonWriteBenchmarks
{
    AutomaticServices _auto;
    bool _hasAuto;
    IBenchRoot _root = null!;
    IImmutablePoco _immutable = null!;
    PocoJsonWriteContext _ctx = null!;
    readonly ArrayBufferWriter<byte> _buffer = new( 4096 );
    Utf8JsonWriter _writer = null!;

    [GlobalSetup]
    public async Task SetupAsync()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( CommonPocoJsonSupport ), typeof( IBenchRoot ), typeof( IBenchItem ) );
        _auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        _hasAuto = true;
        var directory = _auto.Services.GetRequiredService<PocoDirectory>();
        _root = directory.Create<IBenchRoot>( r => BenchData.Fill( directory, r ) );
        _immutable = _root.ToImmutable();
        _ctx = new PocoJsonWriteContext( directory, PocoJsonExportOptions.Default );
        _writer = new Utf8JsonWriter( _buffer, _ctx.Options.WriterOptions );
        Generated();
        using var doc = JsonDocument.Parse( _buffer.WrittenMemory );
        if( doc.RootElement.ValueKind != JsonValueKind.Array ) throw new InvalidOperationException( "Expected the [\"Type\",{...}] envelope." );
        var expected = _buffer.WrittenSpan.ToArray();
        Visitor();
        if( !_buffer.WrittenSpan.SequenceEqual( expected ) ) throw new InvalidOperationException( "Visitor() doesn't write the bytes of Generated()." );
        VisitorImmutable();
        if( !_buffer.WrittenSpan.SequenceEqual( expected ) ) throw new InvalidOperationException( "VisitorImmutable() doesn't write the bytes of Generated()." );
    }

    [GlobalCleanup]
    public async Task CleanupAsync()
    {
        _writer?.Dispose();
        if( _hasAuto ) await _auto.DisposeAsync().ConfigureAwait( false );
    }

    /// <summary>
    /// Today's generated writer, called directly so that this column stays today's code once the entry points run the visitor.
    /// </summary>
    [Benchmark( Baseline = true )]
    public void Generated()
    {
        _buffer.ResetWrittenCount();
        _writer.Reset( _buffer );
        ((PocoJsonExportSupport.IWriter)_root).WriteJson( _writer, _ctx, true );
        _writer.Flush();
    }

    /// <summary>
    /// The root through its WriteJson entry point: the visitor.
    /// </summary>
    [Benchmark]
    public void Visitor()
    {
        _buffer.ResetWrittenCount();
        _writer.Reset( _buffer );
        _root.WriteJson( _writer, _ctx, true );
        _writer.Flush();
    }

    /// <summary>
    /// The root's immutable through its WriteJson entry point: the visitor, without a mutable copy.
    /// </summary>
    [Benchmark]
    public void VisitorImmutable()
    {
        _buffer.ResetWrittenCount();
        _writer.Reset( _buffer );
        _immutable.WriteJson( _writer, _ctx, true );
        _writer.Flush();
    }
}
