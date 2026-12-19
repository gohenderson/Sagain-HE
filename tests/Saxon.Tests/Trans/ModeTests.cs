// New in the port: tests of modes, template rules and the parts around them that
// ModeReferenceTests doesn't reach. Expected answers follow the Java source.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Sxpath;
using Sagain.Trans;
using Sagain.Trans.Rules;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Tests.Trans;

public class ModeTests
{
    private readonly Configuration _config = new();

    private static StructuredQName Qn(string local) => new("", NamespaceUri.Null, local);

    private INodeInfo Doc(string xml) => (INodeInfo)_config.BuildDocumentTree(new StringReader(xml), null).RootNode;

    private Expression XPath(string text) => new XPathEvaluator(_config).CreateExpression(text).InternalExpression;

    private MatchPattern Pattern(string text) => MatchPattern.Make(text, new IndependentContext(_config), null);

    private static List<string> Strings(SequenceCollector seq)
    {
        var list = new List<string>();
        for (var it = seq.Sequence.Iterate(); it.Next() is { } item;)
        {
            list.Add(item.StringValue);
        }
        return list;
    }

    private static ComplexContentOutputter Out(SequenceCollector seq)
    {
        var o = new ComplexContentOutputter(seq);
        o.Open();
        return o;
    }

    private TemplateRule Template(string body)
    {
        var tr = _config.MakeTemplateRule();
        tr.Body = XPath(body);
        tr.StackFrameMap = new SlotManager();
        return tr;
    }

    [Fact]
    public void RuleManagerMakesModesOnDemand()
    {
        var rm = new RuleManager(_config);
        Assert.Same(rm.UnnamedMode, rm.ObtainMode(null, false));
        Assert.Same(rm.UnnamedMode, rm.ObtainMode(Mode.UnnamedModeName, false));
        Assert.Null(rm.ObtainMode(Qn("m"), false));
        var m = rm.ObtainMode(Qn("m"), true)!;
        Assert.Same(m, rm.ObtainMode(Qn("m"), false));
        Assert.Equal("mode m", m.GetModeTitle(false));
        Assert.Equal("The unnamed mode", rm.UnnamedMode.GetModeTitle(true));
        Assert.NotNull(m.DeclaringComponent);
        Assert.Equal(StandardNames.XslMode, m.DeclaringComponent!.ComponentKind);
        Assert.Equal(Visibility.Private, m.DeclaringComponent.Visibility);
        Assert.Throws<ArgumentException>(() => rm.ObtainMode(Mode.OmniModeName, true));
        Assert.Equal(0, rm.AllocateSequenceNumber());
        Assert.Equal(1, rm.AllocateSequenceNumber());
    }

    [Fact]
    public void TransformationAppliesTheInitialMode()
    {
        var rm = new RuleManager(_config);
        var m = rm.ObtainMode(Qn("m"), true)!;
        // A NaN priority means the pattern's default priority (0 for "b", -0.5 for "*").
        RuleManager.RegisterRule(Pattern("b"), Template("'B'"), m, 0, 0, double.NaN, rm.AllocateSequenceNumber(), 0);
        RuleManager.RegisterRule(Pattern("*"), Template("'*'"), m, 0, 0, double.NaN, rm.AllocateSequenceNumber(), 0);
        RuleManager.RegisterRule(Pattern("*"), Template("'unnamed'"), rm.UnnamedMode, 0, 0, double.NaN, rm.AllocateSequenceNumber(), 0);
        rm.ComputeRankings();
        rm.CheckConsistency();
        Assert.Equal(1, m.MaxRank - 1);
        Assert.False(m.IsEmpty);

        var controller = new XsltController(_config, null);
        controller.SetRuleManager(rm);
        Assert.Same(rm.UnnamedMode, controller.InitialMode);
        var doc = Doc("<a><b/><c/></a>");
        var seq = controller.AllocateSequenceOutputter();
        controller.ApplyTemplates(SequenceExtent.From(XPath("/a/*").Iterate(MakeContext(doc))), Out(seq));
        Assert.Equal(["unnamed", "unnamed"], Strings(seq));

        controller.SetInitialMode(Qn("m"));
        Assert.Equal(Qn("m"), controller.InitialModeName);
        seq = controller.AllocateSequenceOutputter();
        controller.ApplyTemplates(SequenceExtent.From(XPath("/a/*").Iterate(MakeContext(doc))), Out(seq));
        Assert.Equal(["B", "*"], Strings(seq));

        var e = Assert.Throws<XPathException>(() => controller.SetInitialMode(Qn("nosuch")));
        Assert.Equal("XTDE0045", e.ErrorCodeQName!.LocalPart);
    }

    private XPathContextMajor MakeContext(INodeInfo doc)
    {
        var context = new Controller(_config, null).NewXPathContext();
        context.CurrentIterator = new Sagain.Tree.Iter.ManualIterator(doc);
        return context;
    }

    [Fact]
    public void ContextItemRequirementsOfATemplateRule()
    {
        var doc = Doc("<a/>");
        var tr = Template("name()");
        tr.SetContextItemRequirements(NodeKindTypeOfDocument(), Optionality.Required);
        var context = MakeContext(doc);
        context.CurrentIterator = new Sagain.Tree.Iter.ManualIterator(((INodeInfo)XPath("/a").EvaluateItem(context)!));
        var seq = new Controller(_config, null).AllocateSequenceOutputter();
        var e = Assert.Throws<XPathException>(() => tr.Apply(Out(seq), context));
        Assert.Equal("XTTE0590", e.ErrorCodeQName!.LocalPart);
        Assert.True(e.IsTypeError);

        // use="absent": the body has no focus
        var absent = Template("name()");
        absent.SetContextItemRequirements(AnyItemType.Instance, Optionality.Prohibited);
        Assert.True(absent.IsAbsentFocus);
        e = Assert.Throws<XPathException>(() => absent.Apply(Out(seq), context));
        Assert.Equal("XPDY0002", e.ErrorCodeQName!.LocalPart);
    }

    private static Sagain.Type.GNode.NodeKindType NodeKindTypeOfDocument() => Sagain.Type.GNode.NodeKindType.Document;

    [Fact]
    public void ContextItemRequirementsOfANamedTemplate()
    {
        var t = new NamedTemplate(Qn("n")) { Body = XPath("'ok'"), StackFrameMap = new SlotManager() };
        t.SetContextItemRequirements(AnyItemType.Instance, Optionality.Required);
        Assert.Equal(new SymbolicName(StandardNames.XslTemplate, Qn("n")), t.SymbolicName);
        var context = new Controller(_config, null).NewXPathContext();
        var seq = new Controller(_config, null).AllocateSequenceOutputter();
        var e = Assert.Throws<XPathException>(() => t.Expand(Out(seq), context));
        Assert.Equal("XTTE3090", e.ErrorCodeQName!.LocalPart);
        t.SetContextItemRequirements(AnyItemType.Instance, Optionality.Optional);
        t.Expand(Out(seq), context);
        Assert.Equal(["ok"], Strings(seq));
    }

    [Fact]
    public void ParameterSetReplacesAndGrows()
    {
        var p = new ParameterSet(1);
        for (var i = 0; i < 12; i++)
        {
            p.Put(Qn("v" + i), Int64Value.MakeIntegerValue(i), i % 2 == 0);
        }
        Assert.Equal(12, p.Count);
        p.Put(Qn("v3"), StringValue.MakeStringValue("x"), true);
        Assert.Equal(12, p.Count);
        Assert.Equal(3, p.GetIndex(Qn("v3")));
        Assert.Equal("x", ((IItem)p.GetValue(3)).StringValue);
        Assert.True(p.IsTypeChecked(3));
        Assert.False(p.IsTypeChecked(1));
        Assert.Equal(-1, p.GetIndex(Qn("nosuch")));
        Assert.Equal(Qn("v11"), p.ParameterNames[11]);
        var copy = new ParameterSet(p, 2);
        Assert.Equal(12, copy.Count);
        p.Clear();
        Assert.Equal(0, p.Count);
        Assert.Equal(12, copy.Count);
    }

    [Fact]
    public void ExplicitPropertiesTakeTheHighestPrecedence()
    {
        var m = new SimpleMode(Qn("m"));
        m.SetExplicitProperty("on-no-match", "deep-copy", 1);
        m.SetExplicitProperty("on-no-match", "fail", 2);
        m.SetExplicitProperty("on-no-match", "shallow-skip", 0);
        m.SetExplicitProperty("on-multiple-match", "fail", 0);
        m.ResolveProperties(new RuleManager(new Configuration()));
        Assert.Same(FailRuleSet.Instance, m.BuiltInRuleSet);
        Assert.Equal(RecoveryPolicy.DoNotRecover, m.RecoveryPolicy);
        Assert.Equal("fail", m.GetPropertyValue("on-no-match"));
        Assert.True(m.IsCopyNamespaces);
        Assert.Equal(RecoveryPolicy.RecoverSilently, RecoveryPolicyExtensions.FromString("recoverSilently"));
        Assert.Throws<ArgumentException>(() => RecoveryPolicyExtensions.FromString("x"));
    }

    [Fact]
    public void BuiltInRuleSetsDescribeTheirActions()
    {
        Assert.Equal([BuiltInRules.ApplyTemplatesToChildren], TextOnlyCopyRuleSet.Instance.GetActionForParentNodes(SaxonType.Element));
        Assert.Equal([BuiltInRules.ShallowCopy, BuiltInRules.ApplyTemplatesToAttributes, BuiltInRules.ApplyTemplatesToChildren],
            ShallowCopyRuleSet.GetInstance(true).GetActionForParentNodes(SaxonType.Element));
        Assert.Equal([BuiltInRules.DeepCopy], DeepCopyRuleSet.GetInstance(false).GetActionForParentNodes(SaxonType.Element));
        Assert.Equal([BuiltInRules.DeepSkip], DeepSkipRuleSet.Instance.GetActionForParentNodes(SaxonType.Element));
        Assert.Equal([BuiltInRules.ApplyTemplatesToChildren], DeepSkipRuleSet.Instance.GetActionForParentNodes(SaxonType.Document));
        Assert.Equal([BuiltInRules.Fail], new RuleSetWithWarnings(FailRuleSet.Instance).GetActionForParentNodes(SaxonType.Element));
        Assert.Equal("shallow-skip", ShallowSkipRuleSet.Instance.Name);
    }
}
