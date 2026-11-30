using CK.CodeGen;
using CK.Core;
using CK.Engine.ReaDI;
using Microsoft.CodeAnalysis.CSharp;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;

namespace CK.Setup;

/// <summary>
/// The actions of CK.Engine itself: it opens the Apps and, once an App is closed, signs, saves and compiles its source code.
/// </summary>
[ReaDI]
sealed class CoreHandler
{
    /// <summary>
    /// Opens the Apps, the unified one first.
    /// </summary>
    [ReaDI]
    public ImmutableArray<AppGenContext> OpenApps( GenContext gen ) => gen.Apps;

    /// <summary>
    /// The values burnt in the code of an App: the ones of the App builder (the values of a group are the same in its
    /// BinPaths), completed by the handlers that take it, closed by the map generator.
    /// </summary>
    [ReaDI]
    public CompiledConfigurationBuilder CreateCompiledConfiguration( AppGenContext app )
    {
        // The purely unified group has no BinPath of its own (and no map).
        if( app.IsUnifiedPure ) return new CompiledConfigurationBuilder( new Dictionary<string, string?>(), Array.Empty<string>() );
        var configuration = app.Group.Configurations[0];
        return new CompiledConfigurationBuilder( configuration.CompiledValues, configuration.CompiledLocks );
    }

    /// <summary>
    /// Signs, saves (the <c>G0.cs</c>) and compiles (or parses) the source code of an App, according to
    /// the <see cref="IRunningBinPathGroup.SaveSource"/> and <see cref="IRunningBinPathGroup.CompileOption"/>.
    /// The source code of the purely unified App is not used.
    /// </summary>
    [ReaDI]
    public void Emit( IActivityMonitor monitor, Closed<AppGenContext> closed, LegacyAppCode legacy )
    {
        var app = closed.Value;
        if( app.IsUnifiedPure )
        {
            monitor.Info( "Purely unified group: its source code is not used." );
            return;
        }
        bool hasError = false;
        using( monitor.OnError( () => hasError = true ) )
        {
            if( EmitSourceCode( monitor, app, legacy.Group, out var runSignature ) )
            {
                legacy.SetRunSignature( runSignature );
                return;
            }
        }
        // A failure of the action is an error logged during its call.
        if( !hasError ) monitor.Error( $"Failed to emit the source code of the {app}." );
    }

    static bool EmitSourceCode( IActivityMonitor monitor, AppGenContext app, IRunningBinPathGroup group, out SHA1Value runSignature )
    {
        Throw.DebugAssert( !app.IsUnifiedPure && group.GeneratedSource != null && group.GeneratedAssembly != null );
        runSignature = group.RunSignature;
        try
        {
            if( !group.SaveSource
                && group.CompileOption == CompileOption.None
                && !runSignature.IsZero )
            {
                monitor.Info( "Configured GenerateSourceFile is false, CompileOption is None and SHA1 is known: nothing more to do." );
                return true;
            }
            ICodeWorkspace ws = app.Code;

            // Trick to avoid allocating the big string code more than once: the hash is first computed on the source
            // without the signature header, a part is injected at the top of the file (before anything else) and
            // the final big string is built only once.
            if( runSignature.IsZero )
            {
                using( var s = new HashStream( System.Security.Cryptography.HashAlgorithmName.SHA1 ) )
                using( var w = new StreamWriter( s ) )
                {
                    ws.WriteGlobalSource( w );
                    w.Flush();
                    runSignature = new SHA1Value( s.GetFinalResult().AsSpan() );
                }
                monitor.Info( $"Computed file signature: {runSignature}." );
            }
            else
            {
                monitor.Info( $"Using provided file signature: {runSignature}." );
            }

            // Injects the SHA1 signature at the top.
            ws.Global.BeforeNamespace.CreatePart( top: true ).Append( @"[assembly: CK.StObj.Signature( " )
                                                             .AppendSourceString( runSignature.ToString() )
                                                             .Append( " )]" );

            // The source code is available if SaveSource is true.
            string? code = null;

            // If asked to do so, we always save it, even if parsing or compilation fails
            // but only if the current G0.cs has not the same signature: this preserves any
            // manual modifications to the file so that code generation can be perfected before
            // being integrated back into the engine code.
            if( group.SaveSource
                && group.GeneratedSource.GetSignature( monitor ) != runSignature )
            {
                code = ws.GetGlobalSource();
                group.GeneratedSource.CreateOrUpdate( monitor, code );
            }
            if( group.CompileOption == CompileOption.None )
            {
                monitor.Info( "Configured CompileOption is None: nothing more to do." );
                return true;
            }
            code ??= ws.GetGlobalSource();

            var targetPath = group.CompileOption == CompileOption.Compile
                                ? group.GeneratedAssembly.Path
                                : default;
            using( monitor.OpenInfo( group.CompileOption == CompileOption.Compile
                                        ? $"Compiling source code (using C# v12.0 language version) and saving to '{targetPath}'."
                                        : "Only parsing source code, using C# v12.0 language version (skipping compilation)." ) )
            {
                var result = CodeGenerator.Generate( code,
                                                     targetPath.IsEmptyPath ? null : targetPath,
                                                     ws.AssemblyReferences,
                                                     new CSharpParseOptions( LanguageVersion.CSharp12 ) );

                result.LogResult( monitor );
                if( result.Success )
                {
                    if( group.CompileOption == CompileOption.Compile )
                    {
                        group.GeneratedAssembly.CreateOrUpdateSignatureFile( runSignature );
                    }
                }
                else
                {
                    monitor.Debug( code );
                    monitor.CloseGroup( "Failed" );
                }
                return result.Success;
            }
        }
        catch( Exception ex )
        {
            monitor.Error( "While generating final source code.", ex );
            return false;
        }
    }
}
