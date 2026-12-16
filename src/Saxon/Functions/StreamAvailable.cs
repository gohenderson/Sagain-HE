// Ported from net/sf/saxon/functions/StreamAvailable.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>
/// XSLT's <c>stream-available()</c>: whether a document can be read, tested by parsing it
/// until its first element start tag. (Java <c>StreamAvailable</c>.)
/// </summary>
internal class StreamAvailable : SystemFunction, ICallable
{
    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        // The argument is declared xs:string?, but the Java reads it with head().getStringValue(),
        // and so fails with a NullPointerException on an empty sequence (bug 98). The port
        // returns false: there is no document to read.
        var arg = arguments[0].Head();
        if (arg is null)
        {
            return BooleanValue.False;
        }
        return BooleanValue.Get(IsAvailable(arg.StringValue, context));
    }

    private bool IsAvailable(string uri, IXPathContext context)
    {
        try
        {
            var tester = new StreamTester(context.Configuration.MakePipelineConfiguration());
            DocumentFn.SendDoc(uri, StaticBaseUriString, RetainedStaticContext.PackageData, context, null, tester, new Lib.ParseOptions());
        }
        catch (QuitParsingException)
        {
            return true;
        }
        catch (XPathException)
        {
            return false;
        }
        return false;
    }

    private sealed class StreamTester(PipelineConfiguration pipe) : ProxyReceiver(new Sink(pipe))
    {
        public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
            NamespaceMap namespaces, ILocation location, int properties) =>
            throw new QuitParsingException(false);
    }
}
