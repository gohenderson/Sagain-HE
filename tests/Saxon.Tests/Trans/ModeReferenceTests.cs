// New in the port: checks modes and template rules against Saxon-HE's own Java.
// tools/reference/ModeReference.java built the modes and template rules in
// ModeReference.inputs.txt with Saxon's Java classes, applied templates, and wrote what each
// "apply" line produced to ModeReference.expected.txt (CI's Java job checks that file is still
// what the Java says). This does the same on the port and expects the same answers. Keep the
// two in step: the format of the inputs is described in ModeReference.java.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text;
using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Pattern.NodeTest;
using Sagain.Sxpath;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Tests.Trans;

public class ModeReferenceTests
{
    private static readonly string[] Vars = ["p", "q", "r", "t"];

    private static string Esc(string s) =>
        s.Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t");

    private static string Err(XPathException e) =>
        "!" + (e.ErrorCodeQName is null ? "" : e.ErrorCodeQName.LocalPart) + " " + e.Message;

    private sealed class Test
    {
        private readonly Configuration _config;
        private readonly IndependentContext _env;
        private readonly XPathEvaluator _evaluator;
        private readonly Dictionary<string, SimpleMode> _modes = [];
        private readonly Dictionary<string, NamedTemplate> _named = [];
        private bool _finished;
        private int _sequence;

        public Test(Configuration config)
        {
            _config = config;
            _env = new IndependentContext(config);
            foreach (var v in Vars)
            {
                _env.DeclareVariable(NamespaceUri.Null, v);
            }
            _evaluator = new XPathEvaluator(config) { StaticContext = _env };
        }

        public INodeInfo? Doc { get; set; }

        private static StructuredQName Qn(string name) => new("", NamespaceUri.Null, name);

        public SimpleMode Mode(string name)
        {
            if (!_modes.TryGetValue(name, out var m))
            {
                m = new SimpleMode(name == "#unnamed" ? Sagain.Trans.Mode.UnnamedModeName : Qn(name));
                m.MakeDeclaringComponent(Visibility.Private);
                _modes[name] = m;
            }
            return m;
        }

        private NamedTemplate NamedTemplate(string name)
        {
            if (!_named.TryGetValue(name, out var t))
            {
                t = new NamedTemplate(Qn(name));
                t.MakeDeclaringComponent(Visibility.Private);
                _named[name] = t;
            }
            return t;
        }

        private Expression XPath(string text) => _evaluator.CreateExpression(text).InternalExpression;

        private static int SlotOf(string name) => Array.IndexOf(Vars, name) is var i and >= 0
            ? i
            : throw new ArgumentException("Unknown variable " + name);

        private void Params(Expression parent, string[] f, int from, List<WithParam> normal, List<WithParam> tunnel)
        {
            for (var i = from; i < f.Length; i++)
            {
                var s = f[i];
                var isTunnel = s.StartsWith("^", StringComparison.Ordinal);
                if (isTunnel)
                {
                    s = s.Substring(1);
                }
                var eq = s.IndexOf('=');
                var wp = new WithParam { VariableQName = Qn(s.Substring(0, eq)), RequiredType = SequenceType.AnySequence };
                wp.SetSelectExpression(parent, XPath(s.Substring(eq + 1)));
                (isTunnel ? tunnel : normal).Add(wp);
            }
        }

        private Expression Instruction(string text)
        {
            var f = text.Split('~');
            switch (f[0])
            {
                case "xp":
                    return XPath(f[1]);
                case "at":
                    {
                        var current = f[1] == "#current";
                        var at = new ApplyTemplates(XPath(f[2]), current, false, false, false, current ? null : Mode(f[1]), null);
                        var normal = new List<WithParam>();
                        var tunnel = new List<WithParam>();
                        Params(at, f, 3, normal, tunnel);
                        at.ActualParams = normal;
                        at.TunnelParams = tunnel;
                        return at;
                    }
                case "nm":
                case "ai":
                    {
                        ApplyNextMatchingTemplate inst = f[0] == "nm" ? new NextMatch(false) : new ApplyImports();
                        var normal = new List<WithParam>();
                        var tunnel = new List<WithParam>();
                        Params(inst, f, 1, normal, tunnel);
                        inst.ActualParams = normal;
                        inst.TunnelParams = tunnel;
                        return inst;
                    }
                case "ct":
                    {
                        var ct = new CallTemplate(NamedTemplate(f[1]), Qn(f[1]), false, false);
                        var normal = new List<WithParam>();
                        var tunnel = new List<WithParam>();
                        Params(ct, f, 2, normal, tunnel);
                        ct.SetActualParameters(normal, tunnel);
                        return ct;
                    }
                case "param":
                    {
                        var lp = new LocalParam
                        {
                            VariableQName = Qn(f[1]),
                            SlotNumber = SlotOf(f[1]),
                            RequiredType = SequenceType.AnySequence,
                            IsTunnelParam = f[2].Contains('t'),
                            IsRequiredParam = f[2].Contains('r'),
                        };
                        if (f[3] != "-")
                        {
                            lp.SelectExpression = XPath(f[3]);
                        }
                        return lp;
                    }
                default:
                    throw new ArgumentException("Unknown instruction " + f[0]);
            }
        }

        public Expression Body(string text)
        {
            var list = text.Split([" ;; "], StringSplitOptions.None).Select(Instruction).ToList();
            return list.Count == 1 ? list[0] : new Block(list.ToArray());
        }

        public MatchPattern Pattern(string text)
        {
            var pat = MatchPattern.Make(text, _env, null);
            var visitor = ExpressionVisitor.Make(_env);
            var cisi = _config.MakeContextItemStaticInfo(AnyItemType.Instance, Optionality.Optional);
            pat = pat.TypeCheckPattern(visitor, cisi);
            return pat.OptimizePattern(visitor, cisi);
        }

        public void AddRule(string[] f)
        {
            var m = Mode(f[1]);
            var tr = new TemplateRule();
            var pat = Pattern(f[5]);
            tr.MatchPattern = pat;
            tr.Body = Body(f[6]);
            tr.StackFrameMap = _env.GetStackFrameMap();
            var prio = f[4] == "NaN" ? pat.DefaultPriority : double.Parse(f[4], CultureInfo.InvariantCulture);
            m.AddRule(pat, tr, int.Parse(f[2], CultureInfo.InvariantCulture), int.Parse(f[3], CultureInfo.InvariantCulture),
                prio, _sequence++, 0);
        }

        public void AddNamed(string[] f) => NamedTemplate(f[1]).Body = Body(f[2]);

        private void Finish()
        {
            if (_finished)
            {
                return;
            }
            _finished = true;
            var frame = _env.GetStackFrameMap();
            foreach (var t in _named.Values)
            {
                t.StackFrameMap = frame;
            }
            foreach (var m in _modes.Values)
            {
                m.ResolveProperties(new Sagain.Trans.Rules.RuleManager(new Configuration()));
                m.ComputeRankings(0);
                m.AllocateAllPatternSlots();
            }
        }

        public string Apply(string modeName, string select)
        {
            Finish();
            var m = Mode(modeName);
            var controller = new Controller(_config, null);
            var context = controller.NewXPathContext();
            context.OpenStackFrame(_env.GetStackFrameMap());
            context.CurrentIterator = new ManualIterator(Doc!);
            var iter = XPath(select).Iterate(context);
            var seq = controller.AllocateSequenceOutputter();
            var output = new ComplexContentOutputter(seq);
            output.Open();
            var c2 = context.NewContext();
            c2.TrackFocus(iter);
            c2.SetCurrentMode(m.DeclaringComponent);
            c2.SetCurrentComponent(m.DeclaringComponent);
            m.ApplyTemplates(null, null, null, output, c2, Loc.None);
            output.Close();
            var sb = new StringBuilder();
            var first = true;
            for (var it = seq.Sequence.Iterate(); it.Next() is { } item;)
            {
                sb.Append(first ? "" : ", ");
                Show(item, sb);
                first = false;
            }
            return sb.ToString();
        }
    }

    // A node or atomic value, written out as the Java writes it.
    private static void Show(IItem item, StringBuilder sb)
    {
        if (item is not INodeInfo node)
        {
            sb.Append('\'').Append(item.StringValue).Append('\'');
            return;
        }
        switch (node.NodeKind)
        {
            case SaxonType.Document:
                sb.Append("#doc[");
                Children(node, sb);
                sb.Append(']');
                break;
            case SaxonType.Element:
                sb.Append('<').Append(node.DisplayName);
                var atts = node.IterateAttributeAxis(AnyGNode.Instance);
                for (var a = atts.Next(); a is not null; a = atts.Next())
                {
                    sb.Append(' ').Append(((INodeInfo)a).DisplayName).Append("=\"").Append(a.StringValue).Append('"');
                }
                sb.Append('>');
                Children(node, sb);
                sb.Append("</").Append(node.DisplayName).Append('>');
                break;
            case SaxonType.Attribute:
                sb.Append('@').Append(node.DisplayName).Append("=\"").Append(node.StringValue).Append('"');
                break;
            case SaxonType.Text:
                sb.Append('"').Append(node.StringValue).Append('"');
                break;
            case SaxonType.Comment:
                sb.Append("<!--").Append(node.StringValue).Append("-->");
                break;
            case SaxonType.ProcessingInstruction:
                sb.Append("<?").Append(node.LocalPart).Append(' ').Append(node.StringValue).Append("?>");
                break;
            case SaxonType.Namespace:
                sb.Append("ns:").Append(node.LocalPart).Append('=').Append(node.StringValue);
                break;
            default:
                sb.Append('?');
                break;
        }
    }

    private static void Children(INodeInfo node, StringBuilder sb)
    {
        var kids = node.IterateChildAxis(AnyGNode.Instance);
        for (var k = kids.Next(); k is not null; k = kids.Next())
        {
            Show(k, sb);
        }
    }

    internal static IEnumerable<string> Run(Configuration config, IEnumerable<string> lines)
    {
        var test = new Test(config);
        foreach (var line in lines)
        {
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
            {
                continue;
            }
            var f = line.Split('\t');
            string? result = null;
            try
            {
                switch (f[0])
                {
                    case "test":
                        test = new Test(config);
                        break;
                    case "doc":
                        test.Doc = (INodeInfo)config.BuildDocumentTree(new StringReader(f[1]), null).RootNode;
                        break;
                    case "mode":
                        var m = test.Mode(f[1]);
                        for (var i = 2; i < f.Length; i++)
                        {
                            var eq = f[i].IndexOf('=');
                            m.SetExplicitProperty(f[i].Substring(0, eq), f[i].Substring(eq + 1), 0);
                        }
                        break;
                    case "rule":
                        test.AddRule(f);
                        break;
                    case "named":
                        test.AddNamed(f);
                        break;
                    case "apply":
                        result = test.Apply(f[1], f[2]);
                        break;
                    default:
                        throw new ArgumentException(f[0]);
                }
            }
            catch (XPathException e)
            {
                result = Err(e);
            }
            yield return result is null ? Esc(line) : Esc(line) + "\t" + Esc(result);
        }
    }

    [Fact]
    public void ThePortAnswersAsTheJavaDoes()
    {
        var dir = Path.Combine(TestFiles.RepoRoot(), "tests/Saxon.Tests/Trans");
        var expected = File.ReadAllLines(Path.Combine(dir, "ModeReference.expected.txt"), Encoding.UTF8);
        var inputs = File.ReadAllLines(Path.Combine(dir, "ModeReference.inputs.txt"), Encoding.UTF8);
        var actual = Run(new Configuration(), inputs).ToList();
        var mismatches = new List<string>();
        var count = 0;
        for (var i = 0; i < Math.Max(expected.Length, actual.Count); i++)
        {
            var e = i < expected.Length ? expected[i] : "(nothing)";
            var a = i < actual.Count ? actual[i] : "(nothing)";
            if (e != a)
            {
                count++;
                if (mismatches.Count < 60)
                {
                    mismatches.Add($"line {i + 1}\n  Java: {e}\n  port: {a}");
                }
            }
        }
        Assert.True(count == 0, $"{count} differences from the Java:\n" + string.Join("\n", mismatches));
    }
}
