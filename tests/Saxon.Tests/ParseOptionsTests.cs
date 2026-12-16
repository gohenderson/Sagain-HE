// New in the port: tests of lib.ParseOptions, Sender's use of it, DocumentBuilder's parse options
// and the complex-type members of AnyType and Untyped. The expected values were checked on the
// Java reference build (Saxon-HE 13.1), apart from the Java bugs the port doesn't keep
// (SAXON-BUGS.md, 121 and 122).
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Api;
using Sagain.Event;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Type;
using ParseOptions = Sagain.Lib.ParseOptions;
using TreeModel = Sagain.Om.TreeModel;

namespace Sagain.Tests;

public class ParseOptionsTests
{
    [Fact]
    public void TheDefaultsAreTheJavas()
    {
        var o = new ParseOptions();
        Assert.True(o.IsExpandAttributeDefaults);
        Assert.True(o.IsUseXsiSchemaLocation);
        Assert.Equal(int.MaxValue, o.ValidationErrorLimit);
        Assert.True(o.IsStable);
        Assert.False(o.IsTrusted);
        Assert.False(o.IsCheckEntityReferences);
        Assert.False(o.IsPleaseCloseAfterUse);
        Assert.False(o.IsLineNumbering);
        Assert.False(o.IsLineNumberingSet);
        Assert.False(o.IsContinueAfterValidationErrors);
        Assert.False(o.IsAddCommentsAfterValidationErrors);
        Assert.Equal(Validation.Skip, o.DtdValidationMode);
        Assert.Equal(Validation.Default, o.SchemaValidationMode);
        Assert.Same(TreeModel.TinyTree, o.Model);
        Assert.Equal(Builder.TinyTreeModel, o.TreeModel);
        Assert.Null(o.Filters);
        Assert.Null(o.ErrorReporter);
        Assert.Null(o.TopLevelElement);
        Assert.Null(o.TopLevelType);
        Assert.Equal("", o.ToString());
    }

    [Fact]
    public void EachOptionCanBeSetWithoutChangingTheOriginal()
    {
        var o = new ParseOptions();
        var name = new StructuredQName("", NamespaceUri.Null, "doc");
        var p = o.WithLineNumbering(true)
            .WithPleaseCloseAfterUse(true)
            .WithStable(false)
            .WithTrusted(true)
            .WithCheckEntityReferences(true)
            .WithExpandAttributeDefaults(false)
            .WithUseXsiSchemaLocation(false)
            .WithValidationErrorLimit(7)
            .WithContinueAfterValidationErrors(true)
            .WithAddCommentsAfterValidationErrors(true)
            .WithTopLevelElement(name)
            .WithTopLevelType(Untyped.Instance)
            .WithModel(TreeModel.LinkedTree);
        Assert.True(p.IsLineNumbering);
        Assert.True(p.IsLineNumberingSet);
        Assert.True(p.IsPleaseCloseAfterUse);
        Assert.False(p.IsStable);
        Assert.True(p.IsTrusted);
        Assert.True(p.IsCheckEntityReferences);
        Assert.False(p.IsExpandAttributeDefaults);
        Assert.False(p.IsUseXsiSchemaLocation);
        Assert.Equal(7, p.ValidationErrorLimit);
        Assert.True(p.IsContinueAfterValidationErrors);
        Assert.True(p.IsAddCommentsAfterValidationErrors);
        Assert.Same(name, p.TopLevelElement);
        Assert.Same(Untyped.Instance, p.TopLevelType);
        Assert.Same(TreeModel.LinkedTree, p.Model);
        Assert.Equal(Builder.LinkedTreeModel, p.TreeModel);
        Assert.Equal("", o.ToString());
        Assert.False(o.IsLineNumberingSet);
    }

    [Fact]
    public void SettingAnOptionToTheSameValueGivesTheSameOptions()
    {
        // Java withProperty returns this when the value is already set, and searchCache gives
        // the copy it made before for the same key and value.
        var o = new ParseOptions();
        var a = o.WithLineNumbering(false);
        Assert.Same(a, a.WithLineNumbering(false));
        Assert.Same(a, o.WithLineNumbering(false));
        Assert.NotSame(a, o.WithLineNumbering(true));
        Assert.Same(o, o.WithModel(null));
    }

    [Fact]
    public void ANullErrorReporterIsAStandardOne()
    {
        Assert.IsType<StandardErrorReporter>(new ParseOptions().WithErrorReporter(null).ErrorReporter);
    }

    [Fact]
    public void ToStringNamesTheOptionsSetAsTheJavaDoes()
    {
        Assert.Equal("LINE_NUMBERING=true ", new ParseOptions().WithLineNumbering(true).ToString());
        Assert.Equal("SCHEMA_VALIDATION=0 ", new ParseOptions().WithSchemaValidationMode(Validation.Default).ToString());
    }

    [Fact]
    public void WithTreeModelSetsTheModel()
    {
        // Java bug 121: withTreeModel writes a key nothing reads, so getModel stays the tiny tree.
        var o = new ParseOptions().WithTreeModel(Builder.LinkedTreeModel);
        Assert.Same(TreeModel.LinkedTree, o.Model);
        Assert.Equal(Builder.LinkedTreeModel, o.TreeModel);
    }

    [Fact]
    public void MergeTakesTheOtherOptionsTreeModel()
    {
        // Java bug 121: merge copies the other's tree model under the same unread key.
        var merged = new ParseOptions().Merge(new ParseOptions().WithModel(TreeModel.LinkedTree));
        Assert.Same(TreeModel.LinkedTree, merged.Model);
        Assert.Same(TreeModel.TinyTreeCondensed,
            new ParseOptions().WithModel(TreeModel.TinyTreeCondensed).Merge(new ParseOptions()).Model);
    }

    [Fact]
    public void MergeAddsCommentsAfterValidationErrorsIfEitherAsks()
    {
        // Java bug 122: merge sets useXsiSchemaLocation instead, giving addComments=false and
        // useXsi=true for these options.
        var other = new ParseOptions().WithAddCommentsAfterValidationErrors(true).WithUseXsiSchemaLocation(false);
        var merged = new ParseOptions().Merge(other);
        Assert.True(merged.IsAddCommentsAfterValidationErrors);
        Assert.False(merged.IsUseXsiSchemaLocation);
    }

    [Fact]
    public void MergeKeepsWhatTheJavaKeeps()
    {
        // As on the Java: filters=2 line=true close=true stable=true trusted=false
        // checkEnt=false expand=false limit=7 continue=false.
        FilterFactory f1 = r => r;
        FilterFactory f2 = r => r;
        var other = new ParseOptions().WithFilter(f2).WithLineNumbering(true).WithPleaseCloseAfterUse(true)
            .WithStable(false).WithTrusted(true).WithCheckEntityReferences(true)
            .WithExpandAttributeDefaults(false).WithValidationErrorLimit(7)
            .WithContinueAfterValidationErrors(true);
        var merged = new ParseOptions().WithFilter(f1).Merge(other);
        Assert.Equal([f1, f2], merged.Filters!);
        Assert.True(merged.IsLineNumbering);
        Assert.True(merged.IsPleaseCloseAfterUse);
        Assert.True(merged.IsStable);
        Assert.False(merged.IsTrusted);
        Assert.False(merged.IsCheckEntityReferences);
        Assert.False(merged.IsExpandAttributeDefaults);
        Assert.Equal(7, merged.ValidationErrorLimit);
        Assert.False(merged.IsContinueAfterValidationErrors);
        Assert.Equal(3, new ParseOptions().WithValidationErrorLimit(5)
            .Merge(new ParseOptions().WithValidationErrorLimit(3)).ValidationErrorLimit);
    }

    [Fact]
    public void ApplyDefaultsFillsInTheConfigurationsOptions()
    {
        // As on the Java, with STRIP_WHITESPACE=all: dtd=4 schema=0 lineSet=true line=false,
        // an error reporter, and the configuration's stripping rule.
        var proc = new Processor();
        proc.SetProperty(Sagain.Api.Feature.STRIP_WHITESPACE, "all");
        var o = new ParseOptions().ApplyDefaults(proc.Implementation);
        Assert.Equal(Validation.Skip, o.DtdValidationMode);
        Assert.Equal(Validation.Default, o.SchemaValidationMode);
        Assert.True(o.IsLineNumberingSet);
        Assert.False(o.IsLineNumbering);
        Assert.NotNull(o.ErrorReporter);
        Assert.Same(AllElementsSpaceStrippingRule.Instance, o.SpaceStrippingRule);

        var kept = new ParseOptions().WithLineNumbering(true).WithSpaceStrippingRule(NoElementsSpaceStrippingRule.Instance)
            .ApplyDefaults(proc.Implementation);
        Assert.True(kept.IsLineNumbering);
        Assert.Same(NoElementsSpaceStrippingRule.Instance, kept.SpaceStrippingRule);
    }

    [Fact]
    public void CloseClosesAStreamSourcesStreamAndReader()
    {
        var stream = new MemoryStream([1]);
        ParseOptions.Close(new StreamSource(stream, null));
        Assert.False(stream.CanRead);
        var reader = new StringReader("x");
        ParseOptions.Close(AugmentedSource.MakeAugmentedSource(new StreamSource(reader, null)));
        Assert.Throws<ObjectDisposedException>(() => reader.Peek());
    }

    private sealed class Tag(IReceiver next, string name, List<string> log) : ProxyReceiver(next)
    {
        public override void Open()
        {
            log.Add(name);
            base.Open();
        }
    }

    [Fact]
    public void SenderAppliesTheFiltersInOrderAfterTheAugmentedSourcesOwnAndThenCloses()
    {
        // Java Sender.send: the options' filters, then (merged in after them) the augmented
        // source's; the first sees the events first.
        var proc = new Processor();
        var config = proc.Implementation;
        var log = new List<string>();
        var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("<a> <b/> </a>"));
        var source = AugmentedSource.MakeAugmentedSource(new StreamSource(stream, null));
        source.AddFilter(r => new Tag(r, "augmented", log));
        var options = new ParseOptions()
            .WithFilter(r => new Tag(r, "first", log))
            .WithFilter(r => new Tag(r, "second", log))
            .WithSpaceStrippingRule(AllElementsSpaceStrippingRule.Instance)
            .WithPleaseCloseAfterUse(true);
        var builder = TreeModel.TinyTree.MakeBuilder(config.MakePipelineConfiguration());
        Sender.Send(source, builder, options);
        Assert.Equal(["first", "second", "augmented"], log);
        var doc = new XdmNode(builder.CurrentRoot!);
        Assert.Single(doc.Children().Single().Children());
        Assert.False(stream.CanRead);
    }

    [Fact]
    public void ADocumentBuilderUsesTheConfigurationsStrippingWhenItsPolicyIsUnspecified()
    {
        // As on the Java: with STRIP_WHITESPACE=all, <a> <b/> </a> has 1 child, or 3 with the
        // NONE policy.
        var proc = new Processor();
        proc.SetProperty(Sagain.Api.Feature.STRIP_WHITESPACE, "all");
        var builder = proc.NewDocumentBuilder();
        var doc = builder.Build(new StringReader("<a> <b/> </a>"));
        Assert.Single(doc.Children().Single().Children());
        builder.WhitespacePolicy = WhitespacePolicy.PreserveAll;
        doc = builder.Build(new StringReader("<a> <b/> </a>"));
        Assert.Equal(3, doc.Children().Single().Children().Count());
    }

    [Fact]
    public void AnyTypeAndUntypedAnswerAsTheJavaDoes()
    {
        // As on the Java: abstract=false complex=true all=false simpleType=null
        // restricted=(false for anyType, true for untyped) emptyContent=false emptiable=true
        // mixed=true assertions=false open=ABSENT.
        foreach (IComplexType t in new IComplexType[] { AnyType.Instance, Untyped.Instance })
        {
            Assert.False(t.IsAbstract);
            Assert.True(t.IsComplexContent);
            Assert.False(t.IsAllContent);
            Assert.Null(t.SimpleContentType);
            Assert.False(t.IsEmptyContent);
            Assert.True(t.IsEmptiable);
            Assert.True(t.IsMixedContent);
            Assert.False(t.HasAssertions);
            Assert.Equal(OpenContentVariety.Absent, t.OpenContentMode);
        }
        Assert.False(AnyType.Instance.IsRestricted);
        Assert.True(Untyped.Instance.IsRestricted);
    }
}
