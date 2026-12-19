// Ported from net/sf/saxon/functions/CallableFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Functions;

/// <summary>A function item whose implementation is a delegate (Java's <c>CallableDelegate.Lambda</c>).</summary>
/// <remarks>Not ported: annotations and tags.</remarks>
internal class CallableFunction : AbstractFunction
{
    private readonly Func<IXPathContext, ISequence[], ISequence> _callable;
    private readonly SymbolicName.F _name;
    private readonly IFunctionItemType _type;
    private string? _description;

    /// <summary>Creates the function.</summary>
    /// <param name="name">Its name and arity.</param>
    /// <param name="callable">The implementation.</param>
    /// <param name="type">Its type.</param>
    public CallableFunction(SymbolicName.F name, Func<IXPathContext, ISequence[], ISequence> callable, IFunctionItemType type)
    {
        _name = name ?? throw new ArgumentNullException(nameof(name));
        _callable = callable ?? throw new ArgumentNullException(nameof(callable));
        _type = type ?? throw new ArgumentNullException(nameof(type));
    }

    /// <summary>Creates an anonymous function.</summary>
    /// <param name="callable">The implementation.</param>
    /// <param name="type">Its type.</param>
    public CallableFunction(Func<IXPathContext, ISequence[], ISequence> callable, SpecificFunctionType type)
        : this(new SymbolicName.F(new StructuredQName("", NamespaceUri.Anonymous, "anon"), (type ?? throw new ArgumentNullException(nameof(type))).Arity),
               callable, type)
    {
    }

    /// <summary>Gives the function a description, for messages; returns it.</summary>
    /// <param name="description">The description.</param>
    public CallableFunction WithDescription(string description)
    {
        _description = description;
        return this;
    }

    /// <inheritdoc/>
    public override IFunctionItemType FunctionItemType => _type;

    /// <inheritdoc/>
    public override StructuredQName? FunctionName => _name.ComponentName;

    /// <inheritdoc/>
    public override string Description =>
        _description ?? (FunctionName is not null ? "function " + FunctionName : "anonymous function of type " + FunctionItemType);

    /// <inheritdoc/>
    public override int Arity => _name.Arity;

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments) => _callable(context, arguments);

    /// <inheritdoc/>
    /// <remarks>Tags aren't ported, so this always fails, as the Java does for an untagged function.</remarks>
    public override void Export(ExpressionPresenter output) =>
        throw new NotSupportedException("An untagged CallableFunction is a transient value that cannot be exported. " +
            "It may be possible to fix this by calling XsltCompiler.setCompileForExport(true).");
}
