// New in the port: checks external objects (XdmExternalObject, ObjectValue and the external
// object types) against Saxon-HE's own Java. tools/reference/ExternalReference.java evaluated
// each expression of ExternalReference.inputs.txt with variables bound to external objects and
// wrote the results (or the errors) to ExternalReference.expected.txt (CI's Java job checks that
// file is still what the Java says). This does the same in the port, with .NET classes in place
// of the Java's, and expects the same answers, apart from the differences named below. Each
// program prints the other's names for the types as the same placeholders.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Sagain.Api;
using Sagain.Value;

namespace Sagain.Tests.Api;

public class ExternalReferenceTests
{
    // Where the port answers differently, and why.
    private static readonly Dictionary<string, string> Differences = new()
    {
        // As in Saxonica's .NET product, the left operand of "?" must be maps or arrays: lookups
        // on external objects need Saxon-PE. The Java's Saxon-HE lets an external object through
        // and then fails in Configuration.externalObjectAsMap with an UnsupportedOperationException.
        ["lookup"] = "!XPTY0004 Failed to convert the first operand of '?': Cannot convert (Thing)thing-1 to map(*)",
        // Bug 107: the Java fails with a ClassCastException when the first type is the type of
        // all external objects.
        ["api.thingSubsumesAny"] = "false",
        // The port finds .NET types in the clitype namespace; the Java's platform doesn't
        // (Saxonica's .NET product does).
        ["cliType"] = "true",
    };

    public interface IMarker
    {
    }

    public class Thing : IMarker
    {
        public Thing(int id)
        {
            Id = id;
        }

        public int Id { get; }

        public override string ToString() => "thing-" + Id;

        public override bool Equals(object? obj) => obj is Thing t && t.Id == Id;

        public override int GetHashCode() => Id;
    }

    public class SubThing : Thing
    {
        public SubThing(int id)
            : base(id)
        {
        }

        public override string ToString() => "sub-" + Id;
    }

    private const string Ns = "http://saxon.sf.net/clitype";
    private const string Prefix = "Sagain.Tests.Api.ExternalReferenceTests";

    private static string Names(string s) =>
        s.Replace("Q{" + Ns + "}" + Prefix + "-", "Q{NS}")
            .Replace("Q{" + Ns + "}System.Object", "Q{NS}Object")
            .Replace("clitype:" + Prefix + "+", "TYPE:")
            .Replace("clitype:System.Object", "TYPE:Object")
            .Replace("clitype:" + Prefix + "-", "P:")
            .Replace(Prefix + "+", "")
            .Replace("System.Object", "Object");

    private static string Show(XdmValue v)
    {
        var sb = new StringBuilder();
        foreach (var item in v)
        {
            if (sb.Length > 0)
            {
                sb.Append(" | ");
            }
            if (item is XdmExternalObject)
            {
                sb.Append("ext(").Append(item).Append(')');
            }
            else if (item.IsAtomic())
            {
                sb.Append(item.StringValue);
            }
            else
            {
                sb.Append(item);
            }
        }
        return sb.ToString();
    }

    private static List<string> RunAll(IEnumerable<string> lines)
    {
        var p = new Processor(false);
        var output = new List<string>();
        foreach (var line in lines)
        {
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
            {
                continue;
            }
            var f = line.Split('\t');
            var expr = f[1].Replace("{T}", "Q{" + Ns + "}" + Prefix + "-Thing")
                .Replace("{S}", "Q{" + Ns + "}" + Prefix + "-SubThing")
                .Replace("{M}", "Q{" + Ns + "}" + Prefix + "-IMarker")
                .Replace("{O}", "Q{" + Ns + "}System.Object");
            string result;
            try
            {
                var xpc = p.NewXPathCompiler();
                foreach (var v in new[] { "t", "t2", "u", "s" })
                {
                    xpc.DeclareVariable(new QName(v));
                }
                var sel = xpc.Compile(expr).Load();
                sel.SetVariable(new QName("t"), new XdmExternalObject(new Thing(1)));
                sel.SetVariable(new QName("t2"), new XdmExternalObject(new Thing(1)));
                sel.SetVariable(new QName("u"), new XdmExternalObject(new Thing(2)));
                sel.SetVariable(new QName("s"), new XdmExternalObject(new SubThing(3)));
                result = Show(sel.Evaluate());
            }
            catch (SaxonApiException e)
            {
                result = "!" + (e.ErrorCode is null ? "" : e.ErrorCode.LocalName) + " " + e.Message;
            }
            catch (NotSupportedException e)
            {
                result = "!UnsupportedOperationException " + e.Message;
            }
            catch (Exception e)
            {
                result = "!" + e.GetType().Name + " " + e.Message;
            }
            output.Add(f[0] + ": " + Names(result).Replace("\\", "\\\\").Replace("\r", "\\r").Replace("\n", "\\n"));
        }
        var itf = new ItemTypeFactory(p);
        var any = itf.GetItemType(new XdmExternalObject(new Thing(1)));
        var thing = itf.GetExternalObjectType(typeof(Thing));
        var sub = itf.GetExternalObjectType(typeof(SubThing));
        Api(output, "api.anySubsumesThing", () => any.Subsumes(thing));
        Api(output, "api.thingSubsumesAny", () => thing.Subsumes(any));
        Api(output, "api.anySubsumesAny", () => any.Subsumes(itf.GetItemType(new XdmExternalObject(new Thing(2)))));
        Api(output, "api.itemSubsumesAny", () => XdmAnyItemType.Instance.Subsumes(any));
        Api(output, "api.anySubsumesString", () => any.Subsumes(XdmAtomicType.String));
        Api(output, "api.thingSubsumesSub", () => thing.Subsumes(sub));
        Api(output, "api.subSubsumesThing", () => sub.Subsumes(thing));
        Api(output, "api.thingType", () => thing.ToString());
        Api(output, "api.matchesThing", () => thing.Matches(new XdmExternalObject(new Thing(1))));
        Api(output, "api.matchesSub", () => thing.Matches(new XdmExternalObject(new SubThing(1))));
        Api(output, "api.subMatchesThing", () => sub.Matches(new XdmExternalObject(new Thing(1))));
        Api(output, "api.matchesString", () => thing.Matches(new XdmAtomicValue("thing-1")));
        Api(output, "api.anyMatches", () => any.Matches(new XdmExternalObject(new SubThing(1))));
        Api(output, "api.factoryObject", () => Show(itf.GetExternalObject(new Thing(5))));
        Api(output, "api.equals", () => new XdmExternalObject(new Thing(1)).Equals(new XdmExternalObject(new Thing(1))));
        Api(output, "api.notEquals", () => new XdmExternalObject(new Thing(1)).Equals(new XdmExternalObject(new Thing(2))));
        Api(output, "api.hash", () => new XdmExternalObject(new Thing(7)).GetHashCode());
        Api(output, "api.object", () => ((Thing)new XdmExternalObject(new Thing(8)).ExternalObject).Id);
        Api(output, "api.wrapped", () => new XdmExternalObject(new XdmExternalObject(new Thing(9)).UnderlyingValue).ExternalObject);
        Api(output, "api.stringValue", () => new XdmExternalObject(new Thing(4)).StringValue);
        Api(output, "api.isAtomic", () => new XdmExternalObject(new Thing(4)).IsAtomic());
        Api(output, "api.resultClass", () =>
        {
            var c = p.NewXPathCompiler();
            c.DeclareVariable(new QName("x"));
            var sel = c.Compile("$x").Load();
            sel.SetVariable(new QName("x"), new XdmExternalObject(new Thing(1)));
            return sel.EvaluateSingle()!.GetType().Name;
        });
        return output;
    }

    // As the Java's String.valueOf, with the exception's Java name.
    private static void Api(List<string> output, string name, Func<object> call)
    {
        string result;
        try
        {
            result = call() switch
            {
                bool b => b ? "true" : "false",
                int i => i.ToString(System.Globalization.CultureInfo.InvariantCulture),
                var o => o.ToString() ?? "null",
            };
        }
        catch (InvalidCastException)
        {
            result = "!ClassCastException";
        }
        catch (Exception e)
        {
            result = "!" + e.GetType().Name;
        }
        output.Add(name + ": " + Names(result));
    }

    [Fact]
    public void ExternalObjectsBehaveAsInTheJava()
    {
        var dir = Path.Combine(TestFiles.RepoRoot(), "tests", "Sagain.Tests", "Api");
        var got = RunAll(File.ReadAllLines(Path.Combine(dir, "ExternalReference.inputs.txt")));
        var expected = File.ReadAllLines(Path.Combine(dir, "ExternalReference.expected.txt"));
        Assert.Equal(expected.Length, got.Count);
        var failures = new List<string>();
        for (var i = 0; i < expected.Length; i++)
        {
            var key = expected[i].Substring(0, expected[i].IndexOf(": ", StringComparison.Ordinal));
            var want = expected[i];
            if (Differences.TryGetValue(key, out var diff))
            {
                Assert.NotEqual(want, key + ": " + diff);
                want = key + ": " + diff;
            }
            if (got[i] != want)
            {
                failures.Add("expected " + want + "\n     got " + got[i]);
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }
}
