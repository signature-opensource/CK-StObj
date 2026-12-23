using CK.Core;
using NUnit.Framework;
using Shouldly;

namespace CK.StObj.Engine.Tests.PocoVisitor;

[TestFixture]
public class PocoVisitDriverTests
{
    [Test]
    public void InSet_reads_the_flags_as_ExchangeableRuntimeFilter_does()
    {
        new PocoVisitDriver( PocoVisitMode.None ).InSet( 4000 ).ShouldBeTrue();           // default: every type
        var d = new PocoVisitDriver( PocoVisitMode.None, [0b0101, 1] );                  // bits 0, 2 and 32
        d.InSet( 4 ).ShouldBeTrue(); d.InSet( 5 ).ShouldBeTrue(); d.InSet( 2 ).ShouldBeFalse(); d.InSet( 64 ).ShouldBeTrue();
        d.InSet( 4000 ).ShouldBeFalse();                                                // beyond the flags
    }

    [TestCase( PocoVisitMode.None )]
    [TestCase( PocoVisitMode.AllowRefs )]
    [TestCase( PocoVisitMode.AllowCycle )]
    public void a_cycle_never_throws( PocoVisitMode mode )
    {
        var d = new PocoVisitDriver( mode ); var a = new object();
        d.TryEnter( a, out _, out _ ).ShouldBeTrue(); d.Remember( a, "A" );
        d.TryEnter( a, out var rem, out var cyc ).ShouldBeFalse();
        cyc.ShouldBeTrue(); rem.ShouldBe( mode == PocoVisitMode.AllowCycle ? "A" : null );
    }

    [TestCase( PocoVisitMode.None, true )]
    [TestCase( PocoVisitMode.AllowRefs, false )]
    [TestCase( PocoVisitMode.AllowCycle, false )]
    public void a_shared_object_is_remembered_except_in_None( PocoVisitMode mode, bool enteredAgain )
    {
        var d = new PocoVisitDriver( mode ); var a = new object();
        d.TryEnter( a, out _, out _ ); d.Remember( a, "A" ); d.Leave();
        d.TryEnter( a, out var rem, out var cyc ).ShouldBe( enteredAgain );
        cyc.ShouldBeFalse(); rem.ShouldBe( enteredAgain ? null : "A" );
    }
}
