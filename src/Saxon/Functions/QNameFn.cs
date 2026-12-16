// Ported from net/sf/saxon/functions/QNameFn.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:QName()</c>.</summary>
internal class QNameFn : SystemFunction
{
    /// <summary>Makes a QName from a namespace URI and a lexical QName.</summary>
    /// <param name="namespace">The namespace URI, or null for none.</param>
    /// <param name="lexical">The lexical QName.</param>
    /// <exception cref="XPathException">The lexical QName isn't valid (FOCA0002).</exception>
    public static QNameValue ExpandedQName(StringValue? @namespace, StringValue lexical)
    {
        if (lexical is null)
        {
            throw new ArgumentNullException(nameof(lexical));
        }
        var uri = @namespace?.StringValue;
        try
        {
            var parts = NameChecker.GetQNameParts(lexical.StringValue);
            if (parts[0].Length != 0 && !NameChecker.IsValidNCName(parts[0]))
            {
                throw new XPathException("Malformed prefix in QName: '" + parts[0] + '\'', "FOCA0002");
            }
            return new QNameValue(parts[0], NamespaceUri.Of(uri), parts[1], BuiltInAtomicType.QName, true);
        }
        catch (QNameException e)
        {
            throw new XPathException(e.Message, "FOCA0002");
        }
        catch (XPathException err) when (StackGuard.PassOn(err.ReplacingErrorCode("FORG0001", "FOCA0002")))
        {
            throw;
        }
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        return ExpandedQName((StringValue?)arguments[0].Head(), (StringValue)arguments[1].Head()!);
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new QNameFnElaborator();

    /// <summary>Evaluates <c>QName()</c>.</summary>
    private sealed class QNameFnElaborator : ItemElaborator
    {
        public override ItemEvaluator ElaborateForItem()
        {
            var sfc = (SystemFunctionCall)Expression;
            var qNameFormat = sfc.RetainedStaticContext!.PackageData.HostLanguageVersion >= 40
                ? StructuredQName.Qupl
                : StructuredQName.Qul;
            if (sfc.Arity == 2)
            {
                var arg0Eval = sfc.GetArg(0).MakeElaborator().ElaborateForItem();
                var arg1Eval = sfc.GetArg(1).MakeElaborator().ElaborateForItem();
                return context => ExpandedQName((StringValue?)arg0Eval(context), (StringValue)arg1Eval(context)!);
            }
            else
            {
                var arg0Eval = sfc.GetArg(0).MakeElaborator().ElaborateForItem();
                INamespaceResolver resolver = sfc.RetainedStaticContext!;
                return context =>
                {
                    var input = arg0Eval(context);
                    if (input is null)
                    {
                        return null;
                    }
                    var qn = StructuredQName.FromLexicalQName(input.StringValue, false, qNameFormat, resolver);
                    return new QNameValue(qn, BuiltInAtomicType.QName);
                };
            }
        }
    }
}
