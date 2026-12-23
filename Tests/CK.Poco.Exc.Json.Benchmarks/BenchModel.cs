using CK.Core;
using System;
using System.Collections.Generic;

namespace CK.Poco.Exc.Json.Benchmarks;

public partial interface IBenchItem : IPoco
{
    int Id { get; set; }
    string Name { get; set; }
    DateTime At { get; set; }
    decimal Amount { get; set; }
}

public record struct BenchRecord( int X, string Label );

/// <summary>
/// The representative graph of the design: basic fields, a list of Pocos, a dictionary, a record and an object field.
/// </summary>
public partial interface IBenchRoot : IPoco
{
    string Title { get; set; }
    IList<IBenchItem> Items { get; }
    IDictionary<string, int> Counts { get; }
    ref BenchRecord Rec { get; }
    object? Extra { get; set; }
}

static class BenchData
{
    public static void Fill( PocoDirectory directory, IBenchRoot root )
    {
        root.Title = "A representative graph";
        for( int i = 0; i < 10; ++i )
        {
            root.Items.Add( directory.Create<IBenchItem>( it =>
            {
                it.Id = i;
                it.Name = "Item " + i;
                it.At = new DateTime( 2026, 12, 23, 10, i, 0, DateTimeKind.Utc );
                it.Amount = 12.5m * i;
            } ) );
        }
        root.Counts.Add( "one", 1 );
        root.Counts.Add( "two", 2 );
        root.Counts.Add( "three", 3 );
        root.Rec = new BenchRecord( 42, "The record" );
        root.Extra = directory.Create<IBenchItem>( it => { it.Id = 100; it.Name = "Extra"; } );
    }
}
