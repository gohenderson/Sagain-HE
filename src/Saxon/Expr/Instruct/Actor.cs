// Ported from net/sf/saxon/expr/instruct/Actor.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Api;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Trans;

namespace Saxon.Expr.Instruct;

/// <summary>
/// What a function, template or global variable has in common: a body, a stack frame and a
/// location.
/// </summary>
/// <remarks>
/// In part: XSLT's components, binding slots and visibility come with XSLT, and the push
/// evaluator with serialization. In the Java an actor owns its body as an
/// <c>ExpressionOwner</c>, and is its own <c>Location</c>.
/// </remarks>
public abstract class Actor : ILocation
{
    private Expression? _body;

    /// <summary>The actor's symbolic name (its kind, name and arity).</summary>
    public abstract SymbolicName SymbolicName { get; }

    /// <summary>The actor's name.</summary>
    public StructuredQName ComponentName => SymbolicName.ComponentName;

    /// <summary>The package (static information shared by the expressions) it belongs to.</summary>
    public PackageData? PackageData { get; set; }

    /// <summary>The body.</summary>
    public Expression? Body
    {
        get => _body;
        set
        {
            _body = value;
            if (value is not null)
            {
                value.ParentExpression = null;
            }
        }
    }

    /// <summary>The stack frame's layout: the slots of the local variables and parameters.</summary>
    public SlotManager? StackFrameMap { get; set; }

    /// <summary>The static context kept for evaluation.</summary>
    public RetainedStaticContext? RetainedStaticContext { get; set; }

    /// <summary>The location.</summary>
    public ILocation Location => this;

    /// <inheritdoc/>
    public int LineNumber { get; set; }

    /// <inheritdoc/>
    public int ColumnNumber { get; set; }

    /// <inheritdoc/>
    public string? SystemId { get; set; }

    /// <inheritdoc/>
    public string? PublicId => null;

    /// <inheritdoc/>
    public ILocation SaveLocation() => this;
}
