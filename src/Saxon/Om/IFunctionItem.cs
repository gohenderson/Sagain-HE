// Ported from net/sf/saxon/om/FunctionItem.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Type;

namespace Saxon.Om;

/// <summary>A function item: an item that can be called (and the base of maps and arrays).</summary>
/// <remarks>
/// Not ported: <c>deepEquals</c> (it comes with <c>deep-equal()</c>), <c>getAnnotations</c> (XPath has no function annotations; XQuery's come with
/// XQuery), <c>deepEqual40</c> (XPath 4.0) and <c>export</c> (SEF files).
/// </remarks>
public interface IFunctionItem : IItem, ICallable
{
    /// <summary>Whether this is a map.</summary>
    bool IsMap { get; }

    /// <summary>Whether this is an array.</summary>
    bool IsArray { get; }

    /// <summary>The function's type.</summary>
    IFunctionItemType FunctionItemType { get; }

    /// <summary>The function's name, or null for an anonymous function.</summary>
    StructuredQName? FunctionName { get; }

    /// <summary>The number of arguments.</summary>
    int Arity { get; }

    /// <summary>Whether the function takes any number of arguments of one type (<c>concat</c>).</summary>
    bool IsSequenceVariadic { get; }

    /// <summary>The role each argument plays.</summary>
    OperandRole[] GetOperandRoles();

    /// <summary>Makes the dynamic context in which the function is called.</summary>
    /// <param name="callingContext">The caller's context.</param>
    /// <param name="originator">What makes the call, or null.</param>
    IXPathContext MakeNewContext(IXPathContext callingContext, IContextOriginator? originator);

    /// <summary>A description of the function, for messages.</summary>
    string Description { get; }

    /// <summary>Whether the result is known to match the declared result type, so needn't be checked.</summary>
    bool IsTrustedResultType { get; }
}
