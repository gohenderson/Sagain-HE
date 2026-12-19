// Ported from net/sf/saxon/functions/TypeAvailable.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>XSLT's <c>type-available()</c>.</summary>
/// <remarks>
/// Saxon-HE imports no schemas, so only the built-in types are available, and .NET types in
/// the <c>clitype</c> namespace, where the Java has Java classes in the <c>java-type</c>
/// namespace (which are never available here).
/// </remarks>
internal class TypeAvailable : SystemFunction
{
    /// <summary>Whether a type is available (Java <c>typeAvailable</c>, the name of the class here).</summary>
    private bool IsTypeAvailable(string lexicalName, Configuration config)
    {
        StructuredQName qName;
        try
        {
            if (lexicalName.IndexOf(':') < 0 && !lexicalName.StartsWith("Q{", StringComparison.Ordinal))
            {
                var defaultNs = RetainedStaticContext.GetUriForPrefix("", true) ?? NamespaceUri.Null;
                qName = new StructuredQName("", defaultNs, lexicalName);
            }
            else
            {
                qName = StructuredQName.FromLexicalQName(lexicalName, false, StructuredQName.Qupl, RetainedStaticContext);
            }
        }
        catch (XPathException e) when (StackGuard.PassOn(e.WithErrorCode("XTDE1428")))
        {
            throw;
        }
        if (qName.HasUri(NamespaceUri.DotNetType))
        {
            return DotNetExternalObjectType.FindType(
                DotNetExternalObjectType.LocalNameToTypeName(qName.LocalPart)) is not null;
        }
        if (!qName.HasUri(NamespaceUri.Schema))
        {
            return false;
        }
        var type = BuiltInType.GetSchemaTypeByLocalName(qName.LocalPart);
        if (type is null)
        {
            return false;
        }
        return config.XsdVersion != Configuration.Xsd10
               || type is not BuiltInAtomicType atomic
               || atomic.IsAllowedInXsd10;
    }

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
        var lexicalQName = arguments[0].Head()!.StringValue;
        return BooleanValue.Get(IsTypeAvailable(lexicalQName, context.Configuration));
    }

    /// <summary>A literal answer when the name is a literal.</summary>
    public override Expression MakeFunctionCall(params Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        try
        {
            if (arguments[0] is StringLiteral literal)
            {
                return Literal.MakeLiteral(BooleanValue.Get(IsTypeAvailable(literal.Stringify(), RetainedStaticContext.Configuration)));
            }
        }
        catch (XPathException)
        {
            // left to run time
        }
        return base.MakeFunctionCall(arguments);
    }
}
