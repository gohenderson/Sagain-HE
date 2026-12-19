// Ported from net/sf/saxon/expr/parser/ExpressionTool.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Instruct;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Parser;

/// <summary>Helpers for working with expressions.</summary>
/// <remarks>
/// Not ported: the helpers for XQuery Update (<c>isNotAllowedInUpdatingContext</c>) and
/// streaming (<c>clearStreamabilityData</c>); <c>markTailFunctionCalls</c>, a wrapper for
/// <see cref="Expression.MarkTailFunctionCalls"/>, which callers use directly. Nothing in Saxon-HE calls <c>containsLocalParam</c>,
/// <c>containsSubexpression</c>, <c>computeEvaluationModesForUserFunctionCalls</c>,
/// <c>hasTwoOrMoreOperands</c> or <c>indent</c>, and
/// <c>validateTree</c> is a debugging aid, so they aren't ported either.
/// </remarks>
internal static class ExpressionTool
{
    /// <summary>Evaluates an instruction in push mode, collecting its result as a sequence.</summary>
    /// <param name="exp">The instruction. (The Java takes any expression; only instructions push here.)</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>An iterator over the result.</returns>
    /// <exception cref="Trans.XPathException">A dynamic error.</exception>
    public static ISequenceIterator GetIteratorFromProcessMethod(Instruct.Instruction exp, IXPathContext context)
    {
        if (exp is null || context is null)
        {
            throw new ArgumentNullException(exp is null ? nameof(exp) : nameof(context));
        }
        var controller = context.Controller ?? throw new Trans.NoDynamicContextException("No controller available");
        var seq = controller.AllocateSequenceOutputter();
        exp.Process(new Event.ComplexContentOutputter(seq), context);
        seq.Close();
        return seq.Iterate();
    }

    /// <summary>
    /// The effective boolean value of a sequence, read from an iterator: false for an empty
    /// sequence, true if it starts with a node, and for a single boolean, string or number its
    /// value, non-empty or non-zero (and not NaN). Anything else is an error.
    /// </summary>
    /// <exception cref="XPathException">The sequence has no effective boolean value (FORG0006).</exception>
    public static bool EffectiveBooleanValue(ISequenceIterator iterator)
    {
        if (iterator is null)
        {
            throw new ArgumentNullException(nameof(iterator));
        }
        var first = iterator.Next();
        if (first is null)
        {
            return false;
        }
        switch (first.Genre)
        {
            case Genre.XNode:
            case Genre.JNode:
                iterator.Dispose();
                return true;
            case Genre.Atomic:
                if (first is BooleanValue b)
                {
                    if (iterator.Next() is not null)
                    {
                        iterator.Dispose();
                        EbvError("a sequence of two or more items starting with a boolean");
                    }
                    iterator.Dispose();
                    return b.BoolValue;
                }
                else if (first is StringValue s)
                {
                    if (iterator.Next() is not null)
                    {
                        iterator.Dispose();
                        EbvError("a sequence of two or more items starting with a string ('" + first.StringValue + "')");
                    }
                    return !s.IsEmpty;
                }
                else if (first is NumericValue n)
                {
                    if (iterator.Next() is not null)
                    {
                        iterator.Dispose();
                        EbvError("a sequence of two or more items starting with a numeric value (" + first.StringValue + ")");
                    }
                    return n.CompareTo(0) != 0 && !n.IsNaN;
                }
                else
                {
                    iterator.Dispose();
                    EbvError("a sequence starting with an atomic value of type " + ((AtomicValue)first).ItemType.Description);
                    return false;
                }
            case Genre.Array:
                iterator.Dispose();
                EbvError("a sequence starting with an array item (" + first.ToShortString() + ")");
                return false;
            case Genre.Map:
                iterator.Dispose();
                EbvError("a sequence starting with a map (" + first.ToShortString() + ")");
                return false;
            case Genre.Function:
                iterator.Dispose();
                EbvError("a sequence starting with a function (" + first.ToShortString() + ")");
                return false;
            case Genre.External:
                if (iterator.Next() is not null)
                {
                    iterator.Dispose();
                    EbvError("a sequence of two or more items starting with an external object value");
                }
                return true;
        }
        EbvError("a sequence starting with an item of unknown kind");
        return false;
    }

    /// <summary>The effective boolean value of a single item, or false for null.</summary>
    /// <exception cref="XPathException">The item has no effective boolean value (FORG0006).</exception>
    public static bool EffectiveBooleanValue(IItem? item)
    {
        if (item is null)
        {
            return false;
        }
        // The Java tests for a NodeInfo; every NodeInfo is an XNode (JNodes, XPath 4.0, aren't ported).
        if (item.Genre == Genre.XNode)
        {
            return true;
        }
        if (item is AtomicValue av)
        {
            if (item is BooleanValue b)
            {
                return b.BoolValue;
            }
            if (item is StringValue s)
            {
                return !s.IsEmpty;
            }
            if (item is NumericValue n)
            {
                return n.CompareTo(0) != 0 && !n.IsNaN;
            }
            if (item.Genre == Genre.External)
            {
                return true;
            }
            EbvError("an atomic value of type " + av.PrimitiveType.DisplayName);
            return false;
        }
        // The Java shows the genre's enum name: MAP, FUNCTION and so on.
        EbvError(item.Genre.ToString().ToUpperInvariant());
        return false;
    }

    /// <summary>Throws the error for a value that has no effective boolean value.</summary>
    /// <exception cref="XPathException">Always: FORG0006, a type error.</exception>
    public static void EbvError(string reason) =>
        throw new XPathException("Effective boolean value is not defined for " + reason)
            .WithErrorCode("FORG0006")
            .AsTypeError();

    /// <summary>Throws the error for a value that has no effective boolean value, naming the expression.</summary>
    /// <param name="reason">What the value is.</param>
    /// <param name="cause">The expression whose value it is, if known.</param>
    /// <exception cref="XPathException">Always: FORG0006, a type error.</exception>
    public static void EbvError(string reason, Expression? cause) =>
        throw new XPathException("Effective boolean value is not defined for " + reason)
            .WithErrorCode("FORG0006")
            .AsTypeError()
            .WithFailingExpression(cause);

    /// <summary>
    /// The expression unordered (<see cref="Expression.Unordered"/>) if its items are all of
    /// one type, so that their order can't matter to a predicate; otherwise unchanged.
    /// </summary>
    /// <param name="exp">The expression.</param>
    /// <param name="forStreaming">Whether optimizing for streaming.</param>
    public static Expression UnsortedIfHomogeneous(Expression exp, bool forStreaming)
    {
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        if (exp is Literal)
        {
            return exp; // fast exit
        }
        return exp.ItemType is AnyItemType ? exp : exp.Unordered(false, forStreaming);
    }

    /// <summary>
    /// Parses an expression and simplifies it. (The Java asks the configuration for a parser,
    /// which in Saxon-HE is always an <see cref="XPathParser"/>.)
    /// </summary>
    /// <param name="expression">The text containing the expression.</param>
    /// <param name="env">The static context.</param>
    /// <param name="start">The offset where the expression starts.</param>
    /// <param name="finished">When the expression ends, such as <see cref="Tokenizer.EndOfInput"/>.</param>
    /// <param name="codeInjector">The code injector given to the parser, or null.</param>
    /// <returns>The simplified expression.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    public static Expression Make(string expression, IStaticContext env, int start, Func<Tokenizer, bool> finished,
                                  ICodeInjector? codeInjector = null)
    {
        if (env is null)
        {
            throw new ArgumentNullException(nameof(env));
        }
        var parser = new XPathParser(env);
        if (codeInjector is not null)
        {
            parser.CodeInjector = codeInjector;
        }
        var exp = parser.Parse(expression, start, finished, env);
        SetDeepRetainedStaticContext(exp, env.MakeRetainedStaticContext());
        return exp.Simplify();
    }

    /// <summary>
    /// Sets the retained static context on an expression and its descendants that have none
    /// (a descendant that has one passes its own on to its descendants).
    /// </summary>
    /// <param name="exp">The expression.</param>
    /// <param name="rsc">The retained static context.</param>
    public static void SetDeepRetainedStaticContext(Expression exp, RetainedStaticContext? rsc)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        if (exp.LocalRetainedStaticContext is null)
        {
            exp.SetRetainedStaticContextLocally(rsc);
        }
        else
        {
            rsc = exp.LocalRetainedStaticContext;
        }
        foreach (var o in exp.Operands())
        {
            SetDeepRetainedStaticContext(o.ChildExpression, rsc);
        }
    }

    /// <summary>
    /// Copies the location and retained static context of one expression to another that
    /// doesn't have them yet.
    /// </summary>
    /// <param name="from">The expression to copy from (null does nothing).</param>
    /// <param name="to">The expression to copy to (null does nothing).</param>
    public static void CopyLocationInfo(Expression? from, Expression? to)
    {
        if (from is not null && to is not null)
        {
            if (ReferenceEquals(to.Location, Loc.None))
            {
                to.SetLocation(from.Location);
            }
            if (to.LocalRetainedStaticContext is null)
            {
                to.SetRetainedStaticContextLocally(from.LocalRetainedStaticContext);
            }
        }
    }

    /// <summary>Whether <paramref name="b"/> is <paramref name="a"/> or one of its descendants.</summary>
    /// <param name="a">The possible ancestor.</param>
    /// <param name="b">The possible descendant.</param>
    public static bool Contains(Expression a, Expression? b)
    {
        var temp = b;
        while (temp is not null)
        {
            if (ReferenceEquals(temp, a))
            {
                return true;
            }
            temp = temp.ParentExpression;
        }
        return false;
    }

    /// <summary>Whether an expression contains a reference to a local variable bound outside it.</summary>
    /// <param name="exp">The expression.</param>
    public static bool ContainsLocalVariableReference(Expression exp) =>
        Contains(exp, false, e =>
            e is LocalVariableReference vref &&
            !(vref.Binding is Expression binding && Contains(exp, binding)));

    /// <summary>Whether an expression or any of its descendants satisfies a condition.</summary>
    /// <param name="exp">The expression.</param>
    /// <param name="sameFocusOnly">Whether to look only at descendants with the same focus.</param>
    /// <param name="predicate">The condition.</param>
    public static bool Contains(Expression exp, bool sameFocusOnly, Func<Expression, bool> predicate)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        if (predicate is null)
        {
            throw new ArgumentNullException(nameof(predicate));
        }
        if (predicate(exp))
        {
            return true;
        }
        foreach (var info in exp.Operands())
        {
            if ((info.HasSameFocus || !sameFocusOnly) && Contains(info.ChildExpression, sameFocusOnly, predicate))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Whether a descendant is evaluated repeatedly within an ancestor.</summary>
    /// <param name="child">The descendant.</param>
    /// <param name="ancestor">The ancestor (null to go to the root).</param>
    public static bool IsLoopingSubexpression(Expression child, Expression? ancestor)
    {
        if (child is null)
        {
            throw new ArgumentNullException(nameof(child));
        }
        while (true)
        {
            var parent = child.ParentExpression;
            if (parent is null)
            {
                return false;
            }
            if (HasLoopingSubexpression(parent, child))
            {
                return true;
            }
            if (ReferenceEquals(parent, ancestor))
            {
                return false;
            }
            child = parent;
        }
    }

    /// <summary>
    /// Whether a variable reference is evaluated repeatedly for each evaluation of its binding
    /// (so the variable is worth keeping in memory rather than inlined).
    /// </summary>
    /// <param name="reference">The reference.</param>
    /// <param name="binding">The variable's binding.</param>
    public static bool IsLoopingReference(VariableReference reference, IBinding? binding)
    {
        if (reference is null)
        {
            throw new ArgumentNullException(nameof(reference));
        }
        Expression child = reference;
        var parent = child.ParentExpression;
        while (true)
        {
            if (parent is null)
            {
                return true;
            }
            if (parent is Flwor.FlworExpression flwor)
            {
                if (binding is not null && flwor.HasVariableBinding(binding))
                {
                    // The variable is declared in one of the clauses of the FLWOR expression
                    return flwor.HasLoopingVariableReference(binding);
                }
                // The variable is declared outside the FLWOR expression
                if (HasLoopingSubexpression(parent, child))
                {
                    return true;
                }
                child = parent;
                parent = child.ParentExpression;
                continue;
            }
            if (parent.ExpressionName == "tryCatch")
            {
                // Not actually a loop, but a simple way to prevent inlining of variables (QT3 try-007).
                return true;
            }
            if (parent is Instruct.ForEachGroup && binding is not null && parent.HasVariableBinding(binding))
            {
                return false;
            }
            if (HasLoopingSubexpression(parent, child))
            {
                return true;
            }
            if (binding is not null && parent.HasVariableBinding(binding))
            {
                return false;
            }
            child = parent;
            parent = child.ParentExpression;
        }
    }

    /// <summary>Whether a child of an expression is evaluated repeatedly.</summary>
    /// <param name="parent">The parent.</param>
    /// <param name="child">The child.</param>
    public static bool HasLoopingSubexpression(Expression parent, Expression child)
    {
        if (parent is null)
        {
            throw new ArgumentNullException(nameof(parent));
        }
        foreach (var info in parent.Operands())
        {
            if (ReferenceEquals(info.ChildExpression, child))
            {
                return info.IsEvaluatedRepeatedly;
            }
        }
        return false;
    }

    /// <summary>
    /// The nearest ancestor that sets the context document for an expression (the focus, unless
    /// the new focus is in the same document), or null if none does.
    /// </summary>
    /// <param name="exp">The expression.</param>
    public static Expression? GetContextDocumentSettingContainer(Expression exp)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        var child = exp;
        var parent = child.ParentExpression;
        while (parent is not null)
        {
            if (parent is IContextSwitchingExpression switcher && child == switcher.ActionExpression &&
                switcher.SelectExpression.HasSpecialProperty(StaticProperty.ContextDocumentNodeset))
            {
                parent.ResetLocalStaticProperties();
                _ = parent.SpecialProperties;
                return GetContextDocumentSettingContainer(parent);
            }
            var o = FindOperand(parent, child) ?? throw new InvalidOperationException("Child not found among its parent's operands");
            if (!o.HasSameFocus)
            {
                return parent;
            }
            child = parent;
            parent = child.ParentExpression;
        }
        return null;
    }

    /// <summary>
    /// Replaces the subexpressions a selector picks, anywhere in a subtree, with a replacement
    /// expression (or copies of it).
    /// </summary>
    /// <param name="exp">The root of the subtree.</param>
    /// <param name="selector">Picks the subexpressions to replace.</param>
    /// <param name="replacement">The replacement.</param>
    /// <param name="mustCopy">Whether the replacement must be copied even the first time it's used.</param>
    /// <returns>Whether anything was replaced.</returns>
    public static bool ReplaceSelectedSubexpressions(Expression exp, Func<Expression, bool> selector, Expression replacement, bool mustCopy)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        var replaced = false;
        foreach (var o in exp.Operands())
        {
            if (replaced)
            {
                mustCopy = true;
            }
            var child = o.ChildExpression;
            if (selector(child))
            {
                o.ChildExpression = mustCopy ? replacement.Copy(new RebindingMap()) : replacement;
                replaced = true;
            }
            else
            {
                replaced |= ReplaceSelectedSubexpressions(child, selector, replacement, mustCopy);
            }
        }
        return replaced;
    }

    /// <summary>Replaces every reference to a variable within a subtree.</summary>
    /// <param name="exp">The root of the subtree.</param>
    /// <param name="binding">The variable.</param>
    /// <param name="replacement">The expression to use in place of each reference.</param>
    /// <param name="mustCopy">Whether the replacement must be copied before use.</param>
    public static void ReplaceVariableReferences(Expression exp, IBinding binding, Expression replacement, bool mustCopy)
    {
        var changed = ReplaceSelectedSubexpressions(exp,
            child => child is VariableReference v && ReferenceEquals(v.Binding, binding), replacement, mustCopy);
        if (changed)
        {
            ResetPropertiesWithinSubtree(exp);
        }
    }

    /// <summary>
    /// Forgets the static properties of every expression in a subtree, records again the
    /// references to local variables, and repairs the parent pointers.
    /// </summary>
    /// <param name="exp">The root of the subtree.</param>
    public static void ResetPropertiesWithinSubtree(Expression exp)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        exp.ResetLocalStaticProperties();
        if (exp is LocalVariableReference reference && reference.Binding is Assignation binding)
        {
            binding.AddReference(reference, reference.IsInLoop);
        }
        foreach (var o in exp.Operands())
        {
            ResetPropertiesWithinSubtree(o.ChildExpression);
            o.ChildExpression.ParentExpression = exp;
        }
    }

    /// <summary>
    /// Optimizes the body of a component (a template, function or global variable) of a
    /// stylesheet.
    /// </summary>
    /// <remarks>
    /// The Java can also promote subexpressions to global variables (<c>extractGlobals</c>), which
    /// only Saxon-EE's optimizer does.
    /// </remarks>
    /// <param name="body">The body.</param>
    /// <param name="compilation">The compilation (not used: it is for extracting globals).</param>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="cisi">The context item's static type.</param>
    /// <param name="extractGlobals">Whether to promote subexpressions to global variables (ignored).</param>
    /// <returns>The optimized body.</returns>
    /// <exception cref="XPathException">A static error.</exception>
#pragma warning disable IDE0060 // Parameters kept from the Java signature
    public static Expression OptimizeComponentBody(Expression body, Style.Compilation? compilation, ExpressionVisitor visitor,
        ContextItemStaticInfo cisi, bool extractGlobals)
#pragma warning restore IDE0060
    {
        if (body is null)
        {
            throw new ArgumentNullException(nameof(body));
        }
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var opt = visitor.ObtainOptimizer();
        if (opt.IsOptionSet(OptimizerOptions.Miscellaneous))
        {
            ResetPropertiesWithinSubtree(body);
            body = body.Optimize(visitor, cisi);
            body.ParentExpression = null;
            if (opt.IsOptionSet(OptimizerOptions.LoopLifting))
            {
                body = LoopLifter.Process(body, visitor, cisi);
            }
        }
        else
        {
            body = AvoidDocumentSort(body);
        }
        if (!visitor.IsOptimizeForStreaming)
        {
            body = opt.EliminateCommonSubexpressions(body);
        }
        body.RestoreParentPointers();
        return body;
    }

    private static Expression AvoidDocumentSort(Expression exp)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        if (exp is Sort.DocumentSorter sorter)
        {
            var @base = sorter.BaseExpression;
            return @base.HasSpecialProperty(StaticProperty.OrderedNodeset) ? @base : exp;
        }
        else if (exp is Sort.ConditionalSorter conditional)
        {
            var docSorter = conditional.DocumentSorter;
            var eliminatedSorter = AvoidDocumentSort(docSorter);
            if (!ReferenceEquals(eliminatedSorter, docSorter))
            {
                return eliminatedSorter;
            }
        }
        foreach (var o in exp.Operands())
        {
            o.ChildExpression = AvoidDocumentSort(o.ChildExpression);
        }
        return exp;
    }

    /// <summary>The nearest ancestor that sets the focus for an expression, or null if none does.</summary>
    /// <param name="exp">The expression.</param>
    public static Expression? GetFocusSettingContainer(Expression exp)
    {
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        var child = exp;
        var parent = child.ParentExpression;
        while (parent is not null)
        {
            var o = FindOperand(parent, child) ?? throw new InvalidOperationException("Child not found among its parent's operands");
            if (!o.HasSameFocus)
            {
                return parent;
            }
            child = parent;
            parent = child.ParentExpression;
        }
        return null;
    }

    /// <summary>
    /// Whether evaluating an expression might change the XSLT context: call
    /// <c>xsl:result-document</c>, apply or call templates, or use <c>regex-group()</c> or
    /// <c>current-group()</c>.
    /// </summary>
    /// <param name="exp">The expression.</param>
    public static bool ChangesXsltContext(Expression exp)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        if (exp is ResultDocument or CallTemplate or ApplyTemplates or NextMatch or ApplyImports or DynamicFunctionCall
            || exp.IsCallOn<RegexGroup>() || exp.IsCallOn<CurrentGroup>())
        {
            return true;
        }
        foreach (var o in exp.Operands())
        {
            if (ChangesXsltContext(o.ChildExpression))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Replaces each reference to a variable with a copy of an expression.</summary>
    /// <param name="expr">The expression to search.</param>
    /// <param name="binding">The variable.</param>
    /// <param name="replacement">The expression to put in place of the references.</param>
    /// <returns>Whether any reference was replaced.</returns>
    /// <remarks>
    /// References inside a try/catch aren't replaced, unless the replacement is a literal: an
    /// error in the variable's value would otherwise be caught by the catch clause (XSLT 3.0
    /// test try-029).
    /// </remarks>
    public static bool InlineVariableReferences(Expression expr, IBinding binding, Expression replacement)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        if (expr is null)
        {
            throw new ArgumentNullException(nameof(expr));
        }
        if (replacement is null)
        {
            throw new ArgumentNullException(nameof(replacement));
        }
        if (expr is TryCatch && replacement is not Literal)
        {
            return false;
        }
        var found = false;
        foreach (var o in expr.Operands())
        {
            var child = o.ChildExpression;
            if (child is VariableReference vr && ReferenceEquals(vr.Binding, binding))
            {
                Expression copy;
                try
                {
                    copy = replacement.Copy(new RebindingMap());
                    CopyLocationInfo(child, copy);
                }
                catch (NotSupportedException)
                {
                    // If we can't make a copy, return the original. This is safer than it seems,
                    // because on the paths where this happens, we are merely moving the expression from
                    // one place to another, not replicating it
                    copy = replacement;
                }
                o.ChildExpression = copy;
                found = true;
            }
            else
            {
                found |= InlineVariableReferences(child, binding, replacement);
            }
        }
        if (found)
        {
            expr.ResetLocalStaticProperties();
        }
        return found;
    }

    /// <summary>
    /// Whether an expression refers to a variable, binds one, or calls a function or template
    /// (a user function, <c>xsl:call-template</c>, <c>xsl:apply-templates</c>,
    /// <c>xsl:apply-imports</c>, <c>function-lookup</c> or <c>apply</c>).
    /// </summary>
    /// <param name="exp">The expression to search.</param>
    public static bool RefersToVariableOrFunction(Expression exp) =>
        Contains(exp, false, e => e is VariableReference
                                  || e is UserFunctionCall
                                  || e is IBinding
                                  || e is CallTemplate
                                  || e is ApplyTemplates
                                  || e is ApplyImports
                                  || IsCallOnSystemFunction(e, "function-lookup")
                                  || e.IsCallOn<ApplyFn>());

    /// <summary>Whether an expression is a static call on a function with a local name.</summary>
    /// <param name="e">The expression.</param>
    /// <param name="localName">The function's local name.</param>
    public static bool IsCallOnSystemFunction(Expression e, string localName) =>
        e is StaticFunctionCall sfc && sfc.FunctionName is { } name && name.LocalPart == localName;

    /// <summary>Points the references to one variable binding at another.</summary>
    /// <param name="exp">The expression to search.</param>
    /// <param name="oldBinding">The binding the references point to now.</param>
    /// <param name="newBinding">The binding they're to point to.</param>
    public static void RebindVariableReferences(Expression exp, IBinding oldBinding, IBinding newBinding)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        if (exp is VariableReference vr)
        {
            if (ReferenceEquals(vr.Binding, oldBinding))
            {
                vr.Fixup(newBinding);
            }
        }
        else
        {
            foreach (var o in exp.Operands())
            {
                RebindVariableReferences(o.ChildExpression, oldBinding, newBinding);
            }
        }
    }

    /// <summary>Forgets the static properties of an expression and its ancestors.</summary>
    /// <param name="exp">The expression.</param>
    /// <exception cref="InvalidOperationException">The parent chain loops.</exception>
    public static void ResetStaticProperties(Expression? exp)
    {
        var i = 0;
        while (exp is not null)
        {
            exp.ResetLocalStaticProperties();
            exp = exp.ParentExpression;
            if (i++ > 100000)
            {
                throw new InvalidOperationException("Loop in parent expression chain");
            }
        }
    }

    /// <summary>Whether two objects are equal, or both null.</summary>
    /// <param name="x">One.</param>
    /// <param name="y">The other.</param>
    public static bool EqualOrNull(object? x, object? y) => x is null ? y is null : x.Equals(y);

    /// <summary>
    /// Allocates slot numbers to the range variables declared in an expression and its
    /// descendants, and tells references their variable's slot.
    /// </summary>
    /// <param name="exp">The expression.</param>
    /// <param name="nextFree">The next free slot number.</param>
    /// <param name="frame">The slot manager to record the variables in, or null.</param>
    /// <returns>The next free slot number after this expression's.</returns>
    /// <exception cref="InvalidOperationException">A variable reference's binding has been deleted.</exception>
    public static int AllocateSlots(Expression exp, int nextFree, Instruct.SlotManager? frame)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        if (exp is Assignation assignation)
        {
            assignation.SlotNumber = nextFree;
            var count = assignation.RequiredSlots;
            nextFree += count;
            if (frame is not null)
            {
                frame.AllocateSlotNumber(assignation.VariableQName, assignation);
                if (count == 2)
                {
                    var pos = ((ForExpression)exp).PositionVariable!;
                    frame.AllocateSlotNumber(pos.VariableQName, pos);
                }
            }
        }
        if (exp is Instruct.LocalParam { SlotNumber: < 0 } param)
        {
            param.SlotNumber = nextFree++;
        }
        if (exp is Flwor.FlworExpression flwor)
        {
            foreach (var c in flwor.ClauseList)
            {
                foreach (var b in c.RangeVariables)
                {
                    b.SlotNumber = nextFree++;
                    frame?.AllocateSlotNumber(b.VariableQName, b);
                }
            }
        }
        if (exp is VariableReference var)
        {
            var binding = var.Binding;
            if (exp is LocalVariableReference lvr && binding is ILocalBinding lb)
            {
                lvr.SlotNumber = lb.LocalSlotNumber;
            }
            if (binding is Assignation decl && decl.LocalSlotNumber < 0)
            {
                throw new InvalidOperationException(
                    "*** Internal Saxon error: local variable encountered whose binding has been deleted (variable " +
                    decl.VariableName + ")");
            }
        }
        if (exp is Pattern.MatchPattern pattern)
        {
            nextFree = pattern.AllocateSlots(frame!, nextFree);
        }
        else
        {
            foreach (var o in exp.Operands())
            {
                nextFree = AllocateSlots(o.ChildExpression, nextFree, frame);
            }
        }
        return nextFree;
    }

    /// <summary>Whether an expression depends on the focus (context item, position or size).</summary>
    /// <param name="exp">The expression.</param>
    public static bool DependsOnFocus(Expression exp) =>
        ((exp ?? throw new ArgumentNullException(nameof(exp))).Dependencies & StaticProperty.DependsOnFocus) != 0;

    /// <summary>Evaluates an expression eagerly, to a grounded value.</summary>
    /// <param name="exp">The expression.</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The value.</returns>
    /// <exception cref="XPathException">A dynamic error.</exception>
    public static IGroundedValue EagerEvaluate(Expression exp, IXPathContext context)
    {
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        return exp.MakeElaborator().Eagerly().Evaluate(context).Materialize();
    }

    /// <summary>Whether an expression refers to any of a list of variables.</summary>
    /// <param name="exp">The expression.</param>
    /// <param name="bindingList">The variables' bindings.</param>
    public static bool DependsOnVariable(Expression exp, IReadOnlyList<IBinding>? bindingList) =>
        bindingList is { Count: > 0 } &&
        Contains(exp, false, e =>
        {
            if (e is VariableReference vr)
            {
                foreach (var binding in bindingList)
                {
                    if (ReferenceEquals(vr.Binding, binding))
                    {
                        return true;
                    }
                }
            }
            return false;
        });

    /// <summary>Adds the variables an expression refers to to a list (each once).</summary>
    /// <param name="e">The expression.</param>
    /// <param name="list">The list.</param>
    public static void GatherReferencedVariables(Expression e, IList<IBinding> list)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        if (e is null)
        {
            throw new ArgumentNullException(nameof(e));
        }
        if (list is null)
        {
            throw new ArgumentNullException(nameof(list));
        }
        if (e is VariableReference vr)
        {
            var binding = vr.Binding;
            if (binding is not null && !list.Contains(binding))
            {
                list.Add(binding);
            }
        }
        else
        {
            foreach (var o in e.Operands())
            {
                if (!o.OperandRole.IsInChoiceGroup)
                {
                    GatherReferencedVariables(o.ChildExpression, list);
                }
            }
        }
    }

    /// <summary>Adds the user-defined functions an expression calls or refers to directly to a list (each once).</summary>
    /// <param name="e">The expression.</param>
    /// <param name="list">The list.</param>
    public static void GatherCalledFunctions(Expression e, IList<Instruct.UserFunction> list)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        if (e is null)
        {
            throw new ArgumentNullException(nameof(e));
        }
        if (list is null)
        {
            throw new ArgumentNullException(nameof(list));
        }
        if (e is UserFunctionCall ufc)
        {
            var function = ufc.Function!;
            if (!list.Contains(function))
            {
                list.Add(function);
            }
        }
        else if (e is Functions.Hof.UserFunctionReference ufr)
        {
            var function = ufr.NominalTarget;
            if (!list.Contains(function))
            {
                list.Add(function);
            }
        }
        else
        {
            foreach (var o in e.Operands())
            {
                GatherCalledFunctions(o.ChildExpression, list);
            }
        }
    }

    /// <summary>Adds the names and arities of the user-defined functions an expression calls directly to a list.</summary>
    /// <param name="e">The expression.</param>
    /// <param name="list">The list.</param>
    public static void GatherCalledFunctionNames(Expression e, IList<SymbolicName.F> list)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        if (e is null)
        {
            throw new ArgumentNullException(nameof(e));
        }
        if (list is null)
        {
            throw new ArgumentNullException(nameof(list));
        }
        if (e is UserFunctionCall ufc)
        {
            list.Add(ufc.SymbolicName);
        }
        else
        {
            foreach (var o in e.Operands())
            {
                GatherCalledFunctionNames(o.ChildExpression, list);
            }
        }
    }

    /// <summary>Adds the references to a variable within an expression to a list.</summary>
    /// <param name="exp">The expression.</param>
    /// <param name="binding">The variable's binding.</param>
    /// <param name="list">The list.</param>
    public static void GatherVariableReferences(Expression exp, IBinding binding, IList<VariableReference> list)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        if (list is null)
        {
            throw new ArgumentNullException(nameof(list));
        }
        if (exp is VariableReference vr && ReferenceEquals(vr.Binding, binding))
        {
            list.Add(vr);
        }
        else
        {
            foreach (var o in exp.Operands())
            {
                GatherVariableReferences(o.ChildExpression, binding, list);
            }
        }
    }

    /// <summary>
    /// Visits an expression and its descendants, depth first, until the action returns true.
    /// </summary>
    /// <param name="root">The expression.</param>
    /// <param name="result">An object the action can use to collect results.</param>
    /// <param name="action">The action: given each expression and the result object, returns true to stop.</param>
    /// <returns>As the Java: false, even when the action stopped the walk below the root.</returns>
    public static bool ProcessExpressionTree(Expression root, object? result, Func<Expression, object?, bool> action)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        if (root is null)
        {
            throw new ArgumentNullException(nameof(root));
        }
        if (action is null)
        {
            throw new ArgumentNullException(nameof(action));
        }
        var done = action(root, result);
        if (!done)
        {
            foreach (var o in root.Operands())
            {
                done = ProcessExpressionTree(o.ChildExpression, result, action);
                if (done)
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>
    /// Roughly how many times a variable is referenced within an expression: a reference in a
    /// loop counts 10, and a filtered reference makes it <see cref="FilterExpression.Filtered"/>.
    /// </summary>
    /// <param name="exp">The expression.</param>
    /// <param name="binding">The variable's binding.</param>
    /// <param name="inLoop">Whether the expression is in a loop.</param>
    public static int GetReferenceCount(Expression exp, IBinding binding, bool inLoop)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        var rcount = 0;
        if (exp is VariableReference vr && ReferenceEquals(vr.Binding, binding))
        {
            if (vr.IsFiltered)
            {
                return FilterExpression.Filtered;
            }
            rcount += inLoop ? 10 : 1;
        }
        else if ((exp.Dependencies & StaticProperty.DependsOnLocalVariables) == 0)
        {
            return 0;
        }
        else
        {
            foreach (var info in exp.Operands())
            {
                var childLoop = inLoop || info.IsEvaluatedRepeatedly;
                rcount += GetReferenceCount(info.ChildExpression, binding, childLoop);
                if (rcount >= FilterExpression.Filtered)
                {
                    break;
                }
            }
        }
        return rcount;
    }

    /// <summary>The number of expressions in a tree.</summary>
    /// <param name="exp">The expression.</param>
    public static int ExpressionSize(Expression exp)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        var total = 1;
        foreach (var o in (exp ?? throw new ArgumentNullException(nameof(exp))).Operands())
        {
            total += ExpressionSize(o.ChildExpression);
        }
        return total;
    }

    /// <summary>The operand of a parent that holds a given child, or null.</summary>
    /// <param name="parentExpression">The parent.</param>
    /// <param name="childExpression">The child.</param>
    public static Operand? FindOperand(Expression parentExpression, Expression childExpression)
    {
        foreach (var o in (parentExpression ?? throw new ArgumentNullException(nameof(parentExpression))).Operands())
        {
            if (ReferenceEquals(o.ChildExpression, childExpression))
            {
                return o;
            }
        }
        return null;
    }

    /// <summary>
    /// Makes a path expression <c>start/step</c>, rewriting <c>a/(b/c)</c> as <c>(a/b)/c</c>
    /// where both <c>b</c> and <c>c</c> are axis steps (perhaps with predicates), which often
    /// avoids a sort, and <c>/..</c> as the empty sequence.
    /// </summary>
    /// <param name="start">The left operand.</param>
    /// <param name="step">The right operand.</param>
    /// <remarks>
    /// The Java tests for <c>GeneralizedAxisExpression</c>, which also covers XPath 4.0's
    /// <c>AxisGetExpression</c>; that isn't ported, so the port tests for <see cref="AxisExpression"/>.
    /// </remarks>
    public static Expression MakePathExpression(Expression start, Expression step)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        if (start is RootExpression && step is AxisExpression { Axis: AxisInfo.Parent })
        {
            return Literal.MakeEmptySequence();
        }
        var expr = new SlashExpression(start, step);
        if (step is SlashExpression stepPath &&
            IsFilteredAxisPath(stepPath.SelectExpression) && IsFilteredAxisPath(stepPath.ActionExpression))
        {
            expr.Start = MakePathExpression(start, stepPath.SelectExpression);
            expr.Step = stepPath.ActionExpression;
        }
        return expr;
    }

    private static bool IsFilteredAxisPath(Expression exp) => UnfilteredExpression(exp, true) is AxisExpression;

    /// <summary>The expression with its filters (non-positional ones, unless allowed) taken off.</summary>
    /// <param name="exp">The expression.</param>
    /// <param name="allowPositional">Whether to take off positional filters too.</param>
    public static Expression UnfilteredExpression(Expression exp, bool allowPositional)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        if (exp is FilterExpression filter && (allowPositional || !filter.IsFilterIsPositional))
        {
            return UnfilteredExpression(filter.SelectExpression, allowPositional);
        }
        if (exp is TailExpression tail && allowPositional)
        {
            return UnfilteredExpression(tail.BaseExpression, allowPositional);
        }
        if (exp is SingleItemFilter sif && allowPositional)
        {
            return UnfilteredExpression(sif.BaseExpression, allowPositional);
        }
        return exp;
    }

    /// <summary>
    /// The axis an expression navigates by, after its filters are taken off: an axis step's
    /// axis, or the common axis of a union, intersection or difference of steps; otherwise -1.
    /// </summary>
    /// <param name="exp">The expression.</param>
    public static int GetAxisNavigation(Expression exp)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        var unfiltered = UnfilteredExpression(exp, true);
        if (unfiltered is AxisExpression ae)
        {
            return ae.Axis;
        }
        if (unfiltered is VennExpression venn)
        {
            var v1 = GetAxisNavigation(venn.LhsExpression);
            var v2 = GetAxisNavigation(venn.RhsExpression);
            if (v1 == v2)
            {
                return v1;
            }
        }
        return -1;
    }

    /// <summary>Whether an expression calls a function of a given name.</summary>
    /// <param name="exp">The expression.</param>
    /// <param name="qName">The function's name.</param>
    /// <param name="sameFocusOnly">Whether to look only at subexpressions with the same focus.</param>
    public static bool CallsFunction(Expression exp, StructuredQName qName, bool sameFocusOnly) =>
        Contains(exp, sameFocusOnly, e => e is FunctionCall fc && qName.Equals(fc.FunctionName));

    /// <summary>
    /// Replaces the calls to <c>current()</c> in an XSLT expression: a call that is the whole
    /// expression, or has the same focus, by <c>.</c>; any others by a reference to a variable
    /// bound to the current item around the expression.
    /// </summary>
    /// <param name="exp">The expression.</param>
    /// <returns>The expression, or a replacement for it.</returns>
    public static Expression ResolveCallsToCurrentFunction(Expression exp)
    {
        if (exp.IsCallOn<Functions.Current>())
        {
            var cie = new ContextItemExpression();
            CopyLocationInfo(exp, cie);
            return cie;
        }
        if (CallsFunction(exp, Functions.Current.FnCurrent, true))
        {
            ReplaceTrivialCallsToCurrent(exp);
        }
        if (CallsFunction(exp, Functions.Current.FnCurrent, false))
        {
            var let = new LetExpression
            {
                VariableQName = new StructuredQName("vv", NamespaceUri.SaxonGeneratedVariable,
                    "current" + exp.GetHashCode().ToString(System.Globalization.CultureInfo.InvariantCulture)),
                RequiredType = SequenceType.SingleItem,
                Sequence = new CurrentItemExpression(),
            };
            ReplaceCallsToCurrent(exp, let);
            let.Action = exp;
            return let;
        }
        return exp;
    }

    /// <summary>Replaces the calls to <c>current()</c> with the same focus as an expression by <c>.</c>.</summary>
    /// <param name="expr">The expression.</param>
    /// <returns>Whether any call was replaced.</returns>
    public static bool ReplaceTrivialCallsToCurrent(Expression expr)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        var found = false;
        foreach (var o in expr.Operands())
        {
            if (o.HasSameFocus)
            {
                var child = o.ChildExpression;
                if (child.IsCallOn<Functions.Current>())
                {
                    var var = new CurrentItemExpression();
                    CopyLocationInfo(child, var);
                    o.ChildExpression = var;
                    found = true;
                }
                else
                {
                    found = ReplaceTrivialCallsToCurrent(child);
                }
            }
        }
        if (found)
        {
            expr.ResetLocalStaticProperties();
        }
        return found;
    }

    /// <summary>Replaces the calls to <c>current()</c> in an expression by references to a variable.</summary>
    /// <param name="expr">The expression.</param>
    /// <param name="binding">The variable.</param>
    /// <returns>Whether any call was replaced.</returns>
    public static bool ReplaceCallsToCurrent(Expression expr, ILocalBinding binding)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        var found = false;
        foreach (var o in expr.Operands())
        {
            var child = o.ChildExpression;
            if (child.IsCallOn<Functions.Current>())
            {
                var var = new LocalVariableReference(binding);
                CopyLocationInfo(child, var);
                o.ChildExpression = var;
                binding.AddReference(var, true);
                found = true;
            }
            else
            {
                found = ReplaceCallsToCurrent(child, binding);
            }
        }
        if (found)
        {
            expr.ResetLocalStaticProperties();
        }
        return found;
    }

    /// <summary>The current directory, as a URI ending in "/".</summary>
    /// <returns>The current directory's URI, or null if it can't be found.</returns>
    public static string? GetCurrentDirectory()
    {
        string dir;
        try
        {
            dir = Environment.CurrentDirectory;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }
        if (!dir.EndsWith("/", StringComparison.Ordinal))
        {
            dir += '/';
        }
        return Resource.JavaFile.ToUri(dir);
    }

    /// <summary>
    /// The base URI of an expression, kept on the expression tree for when it's evaluated: the
    /// static context's base URI, or the current directory if it has none.
    /// </summary>
    /// <param name="env">The static context.</param>
    /// <param name="locator">Where the expression is, for an error message.</param>
    /// <param name="fail">Whether to throw when the base URI isn't a valid URI; otherwise null is
    /// returned.</param>
    /// <returns>The base URI, or null.</returns>
    /// <exception cref="XPathException">The base URI isn't a valid URI, and <paramref name="fail"/> is true.</exception>
    public static JavaUri? GetBaseUri(IStaticContext env, Sagain.Api.ILocation? locator, bool fail)
    {
        JavaUri? expressionBaseUri = null;
        string? @base = null;
        try
        {
            @base = env.StaticBaseUri;
            if (@base is null)
            {
                @base = GetCurrentDirectory();
            }
            if (!string.IsNullOrEmpty(@base))
            {
                expressionBaseUri = new JavaUri(@base!);
            }
        }
        catch (FormatException)
        {
            // perhaps escaping special characters will fix the problem
            var esc = IriToUri.DoIriToUri(Str.StringView.Tidy(@base!)).ToString();
            try
            {
                expressionBaseUri = new JavaUri(esc);
            }
            catch (FormatException)
            {
                // don't fail unless the base URI is actually needed (it usually isn't)
                expressionBaseUri = null;
            }
            if (expressionBaseUri is null && fail)
            {
                throw new XPathException("The base URI " + Err.Wrap(env.StaticBaseUri, Err.Uri) +
                                         " is not a valid URI").WithLocation(locator);
            }
        }
        return expressionBaseUri;
    }

    /// <summary>The expression's display form, in parentheses if it has operands.</summary>
    /// <param name="exp">The expression.</param>
    public static string Parenthesize(Expression exp)
    {
        using var ops = (exp ?? throw new ArgumentNullException(nameof(exp))).Operands().GetEnumerator();
        return ops.MoveNext() ? "(" + exp + ")" : exp.ToString();
    }

    /// <summary>The expression's short display form, in parentheses if it has two or more operands.</summary>
    /// <param name="exp">The expression.</param>
    public static string ParenthesizeShort(Expression exp) =>
        HasTwoOrMoreOperands(exp ?? throw new ArgumentNullException(nameof(exp)))
            ? "(" + exp.ToShortString() + ")"
            : exp.ToShortString();

    private static bool HasTwoOrMoreOperands(Expression exp)
    {
        using var ops = exp.Operands().GetEnumerator();
        return ops.MoveNext() && ops.MoveNext();
    }
    /// <summary>
    /// Passes an expression and its subexpressions to a code injector, bottom up, so that they
    /// can be wrapped for tracing.
    /// </summary>
    /// <param name="exp">The expression.</param>
    /// <param name="injector">The code injector.</param>
    /// <returns>The expression to use in its place.</returns>
    public static Expression InjectCode(Expression exp, ICodeInjector injector)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        if (exp is Flwor.FlworExpression flwor)
        {
            flwor.InjectCode(injector);
        }
        else if (exp is TraceExpression trace)
        {
            foreach (var o in trace.Child.Operands())
            {
                if (!o.OperandRole.IsConstrainedClass)
                {
                    o.ChildExpression = InjectCode(o.ChildExpression, injector);
                }
            }
        }
        else
        {
            foreach (var o in exp.Operands())
            {
                if (!o.OperandRole.IsConstrainedClass)
                {
                    o.ChildExpression = InjectCode(o.ChildExpression, injector);
                }
            }
        }
        return injector.Inject(exp);
    }

    /// <summary>
    /// Whether a node constructor is local: whether its result goes straight into the content of
    /// another node being constructed, rather than being returned as a node in its own right.
    /// </summary>
    /// <param name="child">The expression.</param>
    /// <returns>True if it's a node constructor whose result is only used inside a parent node
    /// constructor.</returns>
    public static bool IsLocalConstructor(Expression child)
    {
        if (child is not (Instruct.ParentNodeConstructor or Instruct.SimpleNodeConstructor))
        {
            return false;
        }
        var parent = child.ParentExpression;
        while (parent is not null)
        {
            if (parent is Instruct.ParentNodeConstructor)
            {
                return true;
            }
            var o = FindOperand(parent, child);
            if (o is null || o.Usage != OperandUsage.Transmission)
            {
                return false;
            }
            child = parent;
            parent = parent.ParentExpression;
        }
        return false;
    }
}
