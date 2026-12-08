using CK.Core;
using CK.TypeCache;
using CK.TypeSet;

namespace CK.Setup;

// Temporary adapter.
#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

public sealed class BinPathGroup
{
    readonly BinPathTypeGroup _typeGroup;
    // Temporary.
    internal IRunningBinPathGroup? _runningGroup;
    // Set by the CoreHandler once the description is closed.
    internal AppDescription? _description;

    internal BinPathGroup( BinPathTypeGroup typeGroup )
    {
        _typeGroup = typeGroup;
    }

    public RunStatus Status => _typeGroup.Success && _runningGroup != null ? RunStatus.Succeed : RunStatus.Failed;

    public bool IsUnifiedPure => _typeGroup.IsUnifiedPure;

    public BinPathTypeGroup TypeGroup => _typeGroup;

    public IPocoTypeSystemBuilder PocoTypeSystemBuilder
    {
        get
        {
            Throw.CheckState( "Empty object pattern not implementedt yet.", _runningGroup?.PocoTypeSystemBuilder != null );
            return _runningGroup.PocoTypeSystemBuilder;
        }
    }

    public IStObjEngineMap EngineMap
    {
        get
        {
            Throw.CheckState( "Empty object pattern not implementedt yet.", _runningGroup?.EngineMap != null );
            return _runningGroup.EngineMap;
        }
    }

    /// <summary>
    /// Gets the description of the App: what the engines computed, for the tools (see <see cref="AppDescription"/>).
    /// </summary>
    public AppDescription Description
    {
        get
        {
            Throw.CheckState( "The run failed before the description of the App was closed.", _description != null );
            return _description;
        }
    }

    public IStObjMap LoadStObjMap( IActivityMonitor monitor )
    {
        Throw.CheckState( "Empty object pattern not implementedt yet.", _runningGroup != null );
        return _runningGroup.LoadStObjMap( monitor );
    }

    public IStObjMap? TryLoadStObjMap( IActivityMonitor monitor )
    {
        Throw.CheckState( "Empty object pattern not implementedt yet.", _runningGroup != null );
        return _runningGroup.TryLoadStObjMap( monitor );
    }
}
