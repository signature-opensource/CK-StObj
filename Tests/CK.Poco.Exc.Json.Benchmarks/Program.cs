using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;

namespace CK.Poco.Exc.Json.Benchmarks;

public static class Program
{
    // In process: CK.Testing finds its folders from AppContext.BaseDirectory, and the engine's assembly is loaded here.
    // The stack's CI packages (CK.Abstractions, CK.Engine.Configuration) are Debug builds: every column loads the same ones.
    public static void Main( string[] args )
        => BenchmarkSwitcher.FromAssembly( typeof( Program ).Assembly )
                            .Run( args, DefaultConfig.Instance
                                                     .WithOptions( ConfigOptions.DisableOptimizationsValidator )
                                                     .AddJob( Job.Default.WithToolchain( InProcessEmitToolchain.Instance ) ) );
}
