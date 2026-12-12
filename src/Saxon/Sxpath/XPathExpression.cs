// Ported from net/sf/saxon/sxpath/XPathExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Expr.Instruct;
using Saxon.Om;
using Saxon.Trans;

namespace Saxon.Sxpath;

/// <summary>
/// A compiled free-standing XPath expression, made by <see cref="XPathEvaluator.CreateExpression"/>.
/// It can be evaluated many times, each with its own <see cref="XPathDynamicContext"/>.
/// </summary>
/// <remarks>
/// Not yet ported: the overload that takes a <c>Controller</c>, and expressions made from
/// patterns.
/// </remarks>
public class XPathExpression
{
    private readonly IStaticContext _env;
    private readonly Expression _expression;
    private SlotManager _stackFrameMap = SlotManager.Empty;
    private int _numberOfExternalVariables;

    /// <summary>Creates the compiled expression.</summary>
    /// <param name="env">The static context it was compiled with.</param>
    /// <param name="exp">The expression tree.</param>
    /// <param name="exec">The executable.</param>
    protected internal XPathExpression(IStaticContext env, Expression exp, Executable exec)
    {
        _expression = exp;
        _env = env;
        Executable = exec;
    }

    /// <summary>The executable.</summary>
    public Executable Executable { get; }

    /// <summary>Sets the slots of the stack frame.</summary>
    /// <param name="map">The slot manager.</param>
    /// <param name="numberOfExternalVariables">How many of the slots are external variables.</param>
    protected internal void SetStackFrameMap(SlotManager map, int numberOfExternalVariables)
    {
        _stackFrameMap = map;
        _numberOfExternalVariables = numberOfExternalVariables;
    }

    /// <summary>Makes a dynamic context with no context item.</summary>
    /// <returns>The dynamic context.</returns>
    public XPathDynamicContext CreateDynamicContext()
    {
        var context = new XPathContextMajor(null, Executable);
        context.OpenStackFrame(_stackFrameMap);
        return new XPathDynamicContext(_env.RequiredContextItemType, context, _stackFrameMap);
    }

    /// <summary>Makes a dynamic context with a context item.</summary>
    /// <param name="contextItem">The context item, or null.</param>
    /// <returns>The dynamic context.</returns>
    /// <exception cref="XPathException">The item doesn't match the required context item type.</exception>
    public XPathDynamicContext CreateDynamicContext(IItem? contextItem)
    {
        CheckContextItemType(contextItem);
        var context = new XPathContextMajor(contextItem, Executable);
        context.OpenStackFrame(_stackFrameMap);
        return new XPathDynamicContext(_env.RequiredContextItemType, context, _stackFrameMap);
    }

    /// <summary>
    /// Makes a dynamic context within an existing controller, which it shares (its document
    /// pool, resolvers and implicit timezone, for instance).
    /// </summary>
    /// <param name="controller">The controller, or null for the same as <see cref="CreateDynamicContext(IItem?)"/>.</param>
    /// <param name="contextItem">The context item, or null.</param>
    /// <returns>The dynamic context.</returns>
    /// <exception cref="XPathException">The item doesn't match the required context item type.</exception>
    public XPathDynamicContext CreateDynamicContext(Controller? controller, IItem? contextItem)
    {
        CheckContextItemType(contextItem);
        if (controller is null)
        {
            return CreateDynamicContext(contextItem);
        }
        var context = controller.NewXPathContext();
        context.OpenStackFrame(_stackFrameMap);
        var dc = new XPathDynamicContext(_env.RequiredContextItemType, context, _stackFrameMap);
        if (contextItem is not null)
        {
            dc.SetContextItem(contextItem);
        }
        return dc;
    }

    private void CheckContextItemType(IItem? contextItem)
    {
        if (contextItem is not null)
        {
            var type = _env.RequiredContextItemType;
            if (!type.Matches(contextItem))
            {
                throw new XPathException("Supplied context item does not match required context item type " + type);
            }
        }
    }

    /// <summary>Evaluates the expression lazily.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <returns>An iterator over the result.</returns>
    /// <exception cref="XPathException">A dynamic error, or an external variable with no value.</exception>
    public ISequenceIterator Iterate(XPathDynamicContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        context.CheckExternalVariables(_stackFrameMap, _numberOfExternalVariables);
        return _expression.MakeElaborator().ElaborateForPull()(context.XPathContextObject);
    }

    /// <summary>Evaluates the expression into a list.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The items of the result.</returns>
    /// <exception cref="XPathException">A dynamic error.</exception>
    /// <remarks>As in the Java, this doesn't check that every external variable has a value.</remarks>
    public IList<IItem> Evaluate(XPathDynamicContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var list = new List<IItem>(20);
        using var iter = _expression.Iterate(context.XPathContextObject);
        for (var item = iter.Next(); item is not null; item = iter.Next())
        {
            list.Add(item);
        }
        return list;
    }

    /// <summary>Evaluates the expression and returns its first item, or null.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The first item, or null if the result is empty.</returns>
    /// <exception cref="XPathException">A dynamic error.</exception>
    public IItem? EvaluateSingle(XPathDynamicContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        using var iter = _expression.Iterate(context.XPathContextObject);
        return iter.Next();
    }

    /// <summary>The effective boolean value of the expression.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The effective boolean value.</returns>
    /// <exception cref="XPathException">A dynamic error, or a value with no effective boolean value (<c>FORG0006</c>).</exception>
    public bool EffectiveBooleanValue(XPathDynamicContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        return _expression.MakeElaborator().ElaborateForBoolean()(context.XPathContextObject);
    }

    /// <summary>The compiled expression tree.</summary>
    public Expression InternalExpression => _expression;
}
