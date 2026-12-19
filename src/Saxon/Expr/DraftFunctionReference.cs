// Ported from net/sf/saxon/expr/DraftFunctionReference.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Functions.Registry;
using Sagain.Om;
using Sagain.Query;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// A named function reference in XQuery (<c>local:f#1</c>), before it's bound: it may come
/// before the function is declared, so it's bound when the expression is simplified.
/// </summary>
internal class DraftFunctionReference : DraftExpression
{
    private readonly string _lexicalName;
    private readonly QueryModule _queryModule;
    private readonly int _arity;

    /// <summary>A function reference to bind later.</summary>
    /// <param name="lexicalName">The function's name, as written.</param>
    /// <param name="env">The module the reference is in.</param>
    /// <param name="arity">The arity.</param>
    public DraftFunctionReference(string lexicalName, QueryModule env, int arity)
    {
        _lexicalName = lexicalName ?? throw new ArgumentNullException(nameof(lexicalName));
        _queryModule = env ?? throw new ArgumentNullException(nameof(env));
        _arity = arity;
    }

    /// <inheritdoc/>
    public override int IntrinsicDependencies => StaticProperty.DependsOnUserFunctions;

    /// <inheritdoc/>
    public override bool IsUpdatingExpression => false;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings) => new DraftFunctionReference(_lexicalName, _queryModule, _arity);

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => throw CannotExecute();

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => throw CannotExecute();

    /// <inheritdoc/>
    public override string ExpressionName => "NamedFunctionRef";

    /// <inheritdoc/>
    public override string ToString() => _lexicalName + "#" + _arity;

    /// <inheritdoc/>
    public override string ToShortString() => ToString();

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod;

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => throw CannotExecute();

    private InvalidOperationException CannotExecute() =>
        new("Internal error. Function reference " + ToShortString() + " has not been resolved.");

    /// <summary>Binds the reference to its function, now that every function is declared.</summary>
    /// <returns>The function reference.</returns>
    /// <exception cref="XPathException">XPST0017: there's no such function.</exception>
    public override Expression Simplify()
    {
        StructuredQName qName;
        var lib = _queryModule.FunctionLibrary;
        if (NameChecker.IsValidNCName(_lexicalName))
        {
            if (_queryModule.XPathVersion >= 40)
            {
                var sn = new SymbolicName.F(new StructuredQName("", NamespaceUri.Null, _lexicalName), _arity);
                qName = lib.GetFunctionItem(sn, _queryModule) is not null
                    ? sn.ComponentName
                    : new StructuredQName("", _queryModule.DefaultFunctionNamespace, _lexicalName);
            }
            else
            {
                qName = new StructuredQName("", _queryModule.DefaultFunctionNamespace, _lexicalName);
            }
        }
        else
        {
            var qp = new QNameParser(RetainedStaticContext).WithAcceptEQName(true, _queryModule.XPathVersion);
            qName = qp.Parse(_lexicalName, NamespaceUri.Null);
        }
        if (_queryModule.Configuration.IsDisabledFunction(qName))
        {
            throw new XPathException("Function " + qName.EQName + " has been disabled in this Saxon Configuration", "XPST0017")
                .WithLocation(Location);
        }
        var symName = new SymbolicName.F(qName, _arity);
        var foundFunction = lib.GetFunctionItem(symName, _queryModule) ??
            throw new XPathException("Function " + qName.EQName + "#" + _arity + " not found", "XPST0017")
                .AsStaticError().WithLocation(Location);
        if (foundFunction is IContextAccessorFunction { DependsOnContext: true })
        {
            var lookup = XPath31FunctionSet.Instance.MakeFunction("function-lookup", 2);
            lookup.RetainedStaticContext = _queryModule.MakeRetainedStaticContext();
            return lookup.MakeFunctionCall(
                Literal.MakeLiteral(new QNameValue(qName, BuiltInAtomicType.QName)),
                Literal.MakeLiteral(Int64Value.MakeIntegerValue(_arity)));
        }
        var reference = XPathParser.MakeNamedFunctionReference(qName, foundFunction);
        ExpressionTool.CopyLocationInfo(this, reference);
        return reference;
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output) => throw CannotExecute();
}
