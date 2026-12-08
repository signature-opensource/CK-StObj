using CK.Core;
using CK.TypeCache;
using CK.TypeSet;

namespace CK.Setup;

// Not necessarily definitive adapter.
#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

public sealed partial class EngineResult
{
    /// <summary>
    /// Captures the result of a BinPath.
    /// </summary>
    public sealed class BinPath
    {
        readonly EngineResult _owner;
        readonly BinPathConfiguration _configuration;
        readonly BinPathGroup _group;

        internal BinPath( EngineResult owner, BinPathConfiguration c, BinPathGroup group )
        {
            _owner = owner;
            _configuration = c;
            _group = group;
        }

        /// <summary>
        /// Gets whether this BinPath succeed or failed.
        /// </summary>
        public RunStatus Status => _group.Status;

        public EngineResult Owner => _owner;

        public string Name => _configuration.Name;

        public BinPathConfiguration Configuration => _configuration;

        public BinPathTypeGroup TypeGroup => _group.TypeGroup;

        public IPocoTypeSystemBuilder PocoTypeSystemBuilder
        {
            get
            {
                Throw.CheckState( Owner.Status is not RunStatus.Failed );
                return _group.PocoTypeSystemBuilder;
            }
        }

        public IStObjEngineMap EngineMap
        {
            get
            {
                Throw.CheckState( Owner.Status is not RunStatus.Failed );
                return _group.EngineMap;
            }
        }

        /// <summary>
        /// Gets the description of the App: what the engines computed, for the tools (see <see cref="AppDescription"/>).
        /// The App builder writes it in the "architecture.json" and the "architecture.md" of the host.
        /// </summary>
        public AppDescription Description
        {
            get
            {
                Throw.CheckState( Owner.Status is not RunStatus.Failed );
                return _group.Description;
            }
        }

        public IStObjMap LoadMap( IActivityMonitor monitor )
        {
            Throw.CheckState( Owner.Status is not RunStatus.Failed );
            return _group.LoadStObjMap( monitor );
        }

        public IStObjMap? TryLoadMap( IActivityMonitor monitor )
        {
            Throw.CheckState( Owner.Status is not RunStatus.Failed );
            return _group.TryLoadStObjMap( monitor );
        }

        public BinPathGroup Group => _group;
    }

}
