// Ported from net/sf/saxon/om/FunctionItem.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Type;

namespace Sagain.Om;

/// <summary>A function item: an item that can be called (and the base of maps and arrays).</summary>
/// <remarks>
/// Not ported: <c>deepEquals</c> (Saxon's own deep equality, <c>SaxonDeepEqual</c>, which only
/// the DOM wrapper uses), <c>getAnnotations</c> (in Saxon-HE the only annotation handler accepts every
/// assertion in a function test, and <c>fn:function-annotations</c> is XPath 4.0's).
/// </remarks>
internal interface IFunctionItem : IItem, ICallable
{
    /// <summary>Writes the function item to an expression presenter, as part of an exported
    /// expression tree.</summary>
    /// <param name="output">The presenter.</param>
    /// <exception cref="Trans.XPathException">The item can't be exported.</exception>
    void Export(Trace.ExpressionPresenter output);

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

    /// <summary>
    /// Whether this function item is deep-equal to another, under the rules of
    /// <c>deep-equal()</c> (Java <c>deepEqual40</c>, which serves every version).
    /// </summary>
    /// <param name="other">The other function item.</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="options">The settings of the comparison.</param>
    /// <exception cref="Trans.XPathException">The items can't be compared (FOTY0015 for functions before XPath 4.0).</exception>
    bool DeepEqual40(IFunctionItem other, Expr.IXPathContext context, Functions.DeepEqual.DeepEqualOptions options);
}
