// Ported from net/sf/saxon/functions/AbstractFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Om;
using Saxon.Value;

namespace Saxon.Functions;

/// <summary>The base class of functions: what every function has.</summary>
/// <remarks>
/// In the Java this is a function item (<c>FunctionItem</c>, an item that can be called).
/// Function items come with higher-order functions (ARCHITECTURE.md), so here it is only what a
/// function call needs: the function's name, arity and signature, and the call itself. The
/// signature is <see cref="ArgumentTypes"/> and <see cref="ResultType"/>, which stand in for the
/// Java's <c>getFunctionItemType()</c>.
/// </remarks>
public abstract class AbstractFunction : ICallable
{
    private readonly object _lock = new();
    private string? _uuid;

    /// <summary>A unique identifier for this function (for function identity).</summary>
    public virtual string UniqueIdentifier
    {
        get
        {
            lock (_lock)
            {
                return _uuid ??= Guid.NewGuid().ToString();
            }
        }
    }

    /// <summary>The function's name, or null for an anonymous function.</summary>
    public abstract StructuredQName? FunctionName { get; }

    /// <summary>The number of arguments.</summary>
    public abstract int Arity { get; }

    /// <summary>Whether the function takes any number of arguments of one type (<c>concat</c>).</summary>
    public virtual bool IsSequenceVariadic => false;

    /// <summary>The required type of each argument.</summary>
    public abstract SequenceType[] ArgumentTypes { get; }

    /// <summary>The declared type of the result.</summary>
    public abstract SequenceType ResultType { get; }

    /// <summary>A description of the function, for messages.</summary>
    public abstract string Description { get; }

    /// <summary>The role each argument plays: by default, navigation.</summary>
    public virtual OperandRole[] GetOperandRoles()
    {
        var roles = new OperandRole[Arity];
        for (var i = 0; i < roles.Length; i++)
        {
            roles[i] = new OperandRole(0, OperandUsage.Navigation);
        }
        return roles;
    }

    /// <summary>Whether the result is known to match the declared result type, so needn't be checked.</summary>
    public virtual bool IsTrustedResultType => false;

    /// <inheritdoc/>
    public abstract ISequence Call(IXPathContext context, ISequence[] arguments);

    /// <summary>A short description, for messages.</summary>
    public virtual string ToShortString() => Description;
}
