// New in the port: SaxonCS's Saxon.Api.DynamicContext, over the engine's IXPathContext.
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;

namespace Sagain.Api;

/// <summary>The dynamic context of an extension function call: its focus, and the processor.</summary>
public class DynamicContext
{
    internal DynamicContext(IXPathContext context, Processor processor)
    {
        Implementation = context;
        Processor = processor;
    }

    /// <summary>The context item, or null if it is absent.</summary>
    public XdmItem? ContextItem => XdmItem.WrapItem(Implementation.ContextItem);

    /// <summary>The context position, from 1.</summary>
    /// <exception cref="InvalidOperationException">The focus is absent.</exception>
    public int ContextPosition =>
        Implementation.CurrentIterator?.Position ?? throw new InvalidOperationException("The context item is absent");

    /// <summary>The context size: the value of <c>last()</c>.</summary>
    /// <exception cref="SaxonApiException">The focus is absent (XPDY0002).</exception>
    public int ContextSize
    {
        get
        {
            try
            {
                return Implementation.GetLast();
            }
            catch (Sagain.Trans.XPathException e)
            {
                throw new SaxonApiException(e);
            }
        }
    }

    /// <summary>The engine's dynamic context.</summary>
    internal IXPathContext Implementation { get; }

    /// <summary>The processor.</summary>
    public Processor Processor { get; }
}
