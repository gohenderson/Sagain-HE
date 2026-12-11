// New in the port: tests of Java overrides that the port had left out and now keeps
// (found by the port report's dropped-override check), each checked against the Java source.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Saxon.Expr;
using Saxon.Expr.Instruct;
using Saxon.Expr.Parser;
using Saxon.Functions;
using Saxon.Om;
using Saxon.Style;
using Saxon.Value;

namespace Saxon.Tests;

public class OverrideTests
{
    private readonly Configuration _config = new();

    [Fact]
    public void ABlockBindsTheParametersItDeclares()
    {
        // Java Block.hasVariableBinding: true for a LocalParam among its children.
        var param = new LocalParam();
        var other = new LocalParam();
        var block = new Block([param, Literal.MakeLiteral(new StringValue("x"))]);
        Assert.True(block.HasVariableBinding(param));
        Assert.False(block.HasVariableBinding(other));
    }

    [Fact]
    public void DocGivesOneExistingDocumentInOrder()
    {
        // Java Doc.getSpecialProperties.
        var doc = SystemFunction.MakeFunction("doc", new RetainedStaticContext(_config), 1);
        var props = doc.GetSpecialProperties([Literal.MakeLiteral(new StringValue("a.xml"))]);
        Assert.Equal(StaticProperty.OrderedNodeset | StaticProperty.PeerNodeset |
                     StaticProperty.NoNodesNewlyCreated | StaticProperty.SingleDocumentNodeset, props);
    }

    [Fact]
    public void FunctionLookupKeepsAStylesheetsUnusedFunctions()
    {
        // Java FunctionLookup.makeFunctionCall.
        var pack = new StylesheetPackage(_config);
        var lookup = SystemFunction.MakeFunction("function-lookup", new RetainedStaticContext(_config, pack), 2);
        Assert.False(pack.IsRetainUnusedFunctions);
        lookup.MakeFunctionCall(Literal.MakeLiteral(new QNameValue("", NamespaceUri.Fn, "true")),
                                Literal.MakeLiteral(Int64Value.MakeIntegerValue(0)));
        Assert.True(pack.IsRetainUnusedFunctions);
    }

    [Fact]
    public void CallsNameWhatTheyCallForTraces()
    {
        // Java UserFunctionCall.getObjectName and getProperty("target"), CallTemplate.getObjectName.
        var name = new StructuredQName("f", "urn:f", "g");
        var call = new UserFunctionCall();
        call.SetFunctionName(name);
        Assert.Equal(name, call.ObjectName);
        Assert.Null(call.GetProperty("target"));
        var t = new StructuredQName("", "", "t");
        Assert.Equal(t, new CallTemplate(new NamedTemplate(t), t, false, false).ObjectName);
        Assert.Null(new CallTemplate(null, t, false, false).ObjectName);
    }
}
