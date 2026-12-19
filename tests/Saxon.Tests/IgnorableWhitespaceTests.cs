// New in the port: tests of saxon:strip-space="#ignorable" (IgnorableWhitespaceStripper and
// IgnorableSpaceStrippingRule), checked against the Java source.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Api;
using Sagain.Event;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Tests;

public class IgnorableWhitespaceTests
{
    private readonly Configuration _config = new();

    // A complex type with element-only content, as only schema validation gives.
    private sealed class ElementOnlyType : IComplexType
    {
        public string? Name => "elementOnly";
        public NamespaceUri? TargetNamespace => NamespaceUri.Null;
        public int Fingerprint => -1;
        public string DisplayName => "elementOnly";
        public StructuredQName? StructuredQName => null;
        public string EQName => "Q{}elementOnly";
        public bool IsComplexType => true;
        public bool IsSimpleType => false;
        public bool IsAtomicType => false;
        public bool IsAnonymousType => true;
        public int Block => 0;
        public ISchemaType? BaseType => AnyType.Instance;
        public int DerivationMethod => 0;
        public int FinalProhibitions => 0;
        public bool AllowsDerivation(int derivation) => true;
        public bool IsSameType(ISchemaType other) => ReferenceEquals(this, other);
        public string Description => "element-only content";
        public void CheckTypeDerivationIsOk(ISchemaType baseType, int block)
        {
        }
        public string? SystemId => null;
        public bool IsIdType => false;
        public bool IsIdRefType => false;
        public IAtomicSequence Atomize(INodeInfo node) => throw new NotSupportedException();
        public SchemaValidationStatus ValidationStatus => SchemaValidationStatus.Validated;
        public int RedefinitionLevel => 0;
        public ComplexVariety Variety => ComplexVariety.ElementOnly;
        public bool IsSimpleContent => false;
        public bool IsAbstract => false;
        public bool IsComplexContent => true;
        public bool IsAllContent => false;
        public ISimpleType? SimpleContentType => null;
        public bool IsRestricted => true;
        public bool IsEmptyContent => false;
        public bool IsEmptiable => false;
        public bool IsMixedContent => false;
        public bool HasAssertions => false;
        public OpenContentVariety OpenContentMode => OpenContentVariety.Absent;
    }

    private sealed class TextRecorder(PipelineConfiguration pipe) : Sink(pipe)
    {
        public List<string> Text { get; } = [];

        public override void Characters(UnicodeString chars, ILocation location, int properties) =>
            Text.Add(chars.ToString());
    }

    [Fact]
    public void WhitespaceIsStrippedOnlyInElementOnlyContent()
    {
        // Java IgnorableWhitespaceStripper: whitespace text in an element whose type is complex,
        // not simple content and not mixed, is dropped; other text, and all text in untyped
        // elements, is passed on.
        var recorder = new TextRecorder(_config.MakePipelineConfiguration());
        var stripper = IgnorableSpaceStrippingRule.Instance.MakeStripper(recorder)!;
        Assert.IsType<IgnorableWhitespaceStripper>(stripper);
        Assert.True(stripper.UsesTypeAnnotations);
        var elementOnly = new ElementOnlyType();
        stripper.Open();
        stripper.StartDocument(0);
        stripper.Characters(StringView.Of(" "), Loc.None, 0);
        stripper.StartElement(new NoNamespaceName("a"), elementOnly, EmptyAttributeMap.Instance, NamespaceMap.Empty, Loc.None, 0);
        stripper.Characters(StringView.Of(" \n "), Loc.None, 0);
        stripper.Characters(StringView.Of(" x "), Loc.None, 0);
        stripper.StartElement(new NoNamespaceName("b"), Untyped.Instance, EmptyAttributeMap.Instance, NamespaceMap.Empty, Loc.None, 0);
        stripper.Characters(StringView.Of("  "), Loc.None, 0);
        stripper.EndElement();
        stripper.Characters(StringView.Of("\t"), Loc.None, 0);
        stripper.Characters(StringView.Of(""), Loc.None, 0);
        stripper.EndElement();
        stripper.Characters(StringView.Of(" "), Loc.None, 0);
        stripper.EndDocument();
        stripper.Close();
        Assert.Equal([" ", " x ", "  ", " "], recorder.Text);
    }

    [Fact]
    public void TheRuleStripsElementOnlyContentAndPreservesTheRest()
    {
        // Java IgnorableSpaceStrippingRule.isSpacePreserving.
        var name = new NoNamespaceName("a");
        Assert.Equal(Stripper.AlwaysStrip, IgnorableSpaceStrippingRule.Instance.IsSpacePreserving(name, new ElementOnlyType()));
        Assert.Equal(Stripper.AlwaysPreserve, IgnorableSpaceStrippingRule.Instance.IsSpacePreserving(name, Untyped.Instance));
        Assert.Equal(Stripper.AlwaysPreserve, IgnorableSpaceStrippingRule.Instance.IsSpacePreserving(name, AnyType.Instance));
    }

    [Fact]
    public void SourceDocumentAcceptsStripSpaceIgnorable()
    {
        // Java XSLSourceDocument: saxon:strip-space="#ignorable" sets IgnorableSpaceStrippingRule.
        // An untyped document keeps its whitespace, as in Saxon-HE.
        var path = Path.Combine(Path.GetTempPath(), "sagain-ignorable-" + Guid.NewGuid() + ".xml");
        File.WriteAllText(path, "<doc> <x>1</x> </doc>");
        try
        {
            var proc = new Processor();
            var xsl = "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' "
                      + "xmlns:saxon='http://saxon.sf.net/'>"
                      + "<xsl:template name='xsl:initial-template'>"
                      + "<xsl:source-document href='" + new Uri(path).AbsoluteUri + "' saxon:strip-space='#ignorable'>"
                      + "<xsl:value-of select='count(/doc/text())'/>"
                      + "</xsl:source-document></xsl:template></xsl:stylesheet>";
            var tr = proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(xsl), null)).Load30();
            Assert.Equal("2", tr.CallTemplate(null).ToString());
        }
        finally
        {
            File.Delete(path);
        }
    }
}
