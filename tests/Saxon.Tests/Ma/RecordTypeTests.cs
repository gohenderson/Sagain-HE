// New in the port: tests of record types, shaped maps and Java's random numbers, below
// fn:random-number-generator (whose answers are in the reference tests,
// XPathReference.inputs.txt). Each expected result was checked against the Java (Saxon-HE
// 13.1's RecordType and RandomNumberGenerator, and java.util.Random).

using Sagain.Functions.Hof;
using Sagain.Ma.Map;
using Sagain.Numerics;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Tests.Ma;

public class RecordTypeTests
{
    private static RecordType Abz() => RecordType.NonExtensible(
        new RecordType.Field("b", SequenceType.SingleInteger, false),
        new RecordType.Field("a", SequenceType.SingleString, false),
        new RecordType.Field("z z", BuiltInAtomicType.Double.ZeroOrOne(), true));

    [Fact]
    public void JavaRandomGivesJavasNumbers()
    {
        var r = new JavaRandom(42);
        Assert.Equal(0.7275636800328681, r.NextDouble());
        Assert.Equal(-5843495416241995736L, r.NextLong());
        Assert.Equal(70, r.NextInt(100));
        Assert.Equal(4, r.NextInt(7));
        Assert.Equal(17, r.NextInt(64));
        Assert.Equal(1519796918, r.NextInt(int.MaxValue));
        var r2 = new JavaRandom(-1L);
        Assert.Equal(0.26894263088050496, r2.NextDouble());
        Assert.Equal(226341162490527646L, r2.NextLong());
        Assert.Equal(2, r2.NextInt(3));
    }

    [Fact]
    public void RecordTypesAreWrittenAsTheJavaWritesThem()
    {
        Assert.Equal("record(number as xs:double, next as (function() as map(xs:string, item())), "
                     + "permute as (function(item()*) as item()*), *)", RandomNumberGenerator.ReturnType.ToString());
        Assert.Equal("record(b as xs:integer, a as xs:string, \"z z\"? as xs:double?)", Abz().ToString());
        Assert.Equal("xs:anyAtomicType?", Abz().ResultType.ToString());
    }

    // The Java reports the first field that doesn't match in its HashMap's order, where "a"
    // comes before "b".
    [Fact]
    public void MismatchesAreExplainedInTheJavasOrder()
    {
        MapItem m = new SingleEntryMap(new StringValue("b"), new StringValue("x"), 31);
        m = m.Put(new StringValue("a"), new Int64Value(1));
        Assert.Equal("Field a has value 1 which does not match the required type xs:string. "
                     + "The supplied value is of type xs:integer", Abz().ExplainMismatch(m));
        Assert.Equal(["a", "b", "z z"], Abz().FieldsInJavaHashOrder);
    }

    [Fact]
    public void RecordTypesRelateToMapTypesAsInTheJava()
    {
        var t = Abz();
        var rng = RandomNumberGenerator.ReturnType;
        Assert.Equal(Affinity.SubsumedBy, t.Relationship(MapType.AnyMapType));
        Assert.Equal(Affinity.SubsumedBy, t.Relationship(new MapType(BuiltInAtomicType.String, SequenceType.AnySequence)));
        Assert.Equal(Affinity.Overlaps, t.Relationship(new MapType(BuiltInAtomicType.String, SequenceType.SingleAtomic)));
        Assert.Equal(Affinity.Disjoint, t.Relationship(rng));
        Assert.Equal(Affinity.Disjoint, rng.Relationship(t));
        Assert.Equal(Affinity.Overlaps, rng.Relationship(new MapType(BuiltInAtomicType.String, SequenceType.SingleItem)));
        Assert.Equal(Affinity.SubsumedBy,
            new MapType(BuiltInAtomicType.String, SequenceType.SingleItem).Relationship(MapType.AnyMapType));
        Assert.Equal(Affinity.Overlaps,
            new MapType(BuiltInAtomicType.String, SequenceType.SingleItem).Relationship(rng));
    }

    [Fact]
    public void AShapedMapKeepsItsKeysInOrder()
    {
        var shape = new Shape(new Sagain.Str.Twine8("x"), new Sagain.Str.Twine8("y"));
        var m = shape.Make(new Int64Value(1), new Int64Value(2));
        Assert.Equal(["x", "y"], m.KeyValuePairs().Select(kvp => kvp.Key.StringValue));
        Assert.Equal(2, m.Size);
        Assert.Null(m.Get("z"));
        Assert.Equal("3", m.Put(new StringValue("y"), new Int64Value(3)).Get(new StringValue("y"))!.Head()!.StringValue);
        Assert.Equal(1, m.Remove(new StringValue("x")).Size);
        Assert.Equal(3, m.Put(new StringValue("z"), new Int64Value(3)).Size);
    }
}
