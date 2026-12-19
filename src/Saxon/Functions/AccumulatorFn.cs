// Ported from net/sf/saxon/functions/AccumulatorFn.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Accum;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Type;

namespace Sagain.Functions;

/// <summary>
/// The XSLT functions <c>accumulator-before()</c> and <c>accumulator-after()</c>, which get an
/// accumulator's value at the context node.
/// </summary>
internal abstract class AccumulatorFn : SystemFunction, IContextAccessorFunction
{
    /// <summary>When the value is taken: after the node's descendants, before them, or not said.</summary>
    public enum Phase
    {
        /// <summary>After the node's descendants (<c>accumulator-after</c>).</summary>
        After,

        /// <summary>Before the node's descendants (<c>accumulator-before</c>).</summary>
        Before,

        /// <summary>Not said.</summary>
        Unspecified,
    }

    /// <summary>When the function takes the value (Java <c>getPhase</c>; <c>Phase</c> is the enum).</summary>
    public abstract Phase FunctionPhase { get; }

    // The Java keeps a ManualIterator; the port keeps the item, as an iterator is disposable.
    private IItem? _boundContextItem;
    private bool _isBound;

    /// <summary>Always true: the functions read the context node.</summary>
    public bool DependsOnContext => true;

    private ISequence GetAccumulatorValue(string name, Phase phase, IXPathContext context)
    {
        var registry = RetainedStaticContext!.PackageData.AccumulatorRegistry;
        var accumulator = GetAccumulator(name, registry);
        var node = context.ContextItem;
        if (node is null)
        {
            throw new XPathException("No context item for evaluation of accumulator function", "XTDE3350", context);
        }
        if (node is not INodeInfo nodeInfo)
        {
            throw new XPathException("Context item for evaluation of accumulator function must be a node", "XTTE3360", context);
        }
        var kind = nodeInfo.NodeKind;
        if (kind == SaxonType.Attribute || kind == SaxonType.Namespace)
        {
            throw new XPathException(
                "Context item for evaluation of accumulator function must not be an attribute or namespace node",
                "XTTE3360", context);
        }
        var streamedAccVal = registry!.GetStreamingAccumulatorValue(nodeInfo, accumulator, phase);
        if (streamedAccVal is not null)
        {
            return streamedAccVal;
        }
        var root = nodeInfo.TreeInfo;
        var controller = (XsltController)context.Controller!;
        if (!accumulator.IsUniversallyApplicable && !controller.AccumulatorManager.IsApplicable(root, accumulator))
        {
            throw new XPathException("Accumulator " + name + " is not applicable to the current document", "XTDE3362");
        }
        var manager = controller.AccumulatorManager;
        var data = manager.GetAccumulatorData(root, accumulator, context);
        return data.GetValue(nodeInfo, phase == Phase.After);
    }

    private Accumulator GetAccumulator(string name, AccumulatorRegistry? registry)
    {
        var rsc = RetainedStaticContext!;
        var qNameFormat = rsc.PackageData.HostLanguageVersion >= 40 ? StructuredQName.Qupl : StructuredQName.Qul;
        StructuredQName qName;
        try
        {
            qName = StructuredQName.FromLexicalQName(name, false, qNameFormat, rsc);
        }
        catch (XPathException err)
        {
            throw new XPathException("Invalid accumulator name: " + err.Message, "XTDE3340");
        }
        var accumulator = registry?.GetAccumulator(qName);
        if (accumulator is null)
        {
            throw new XPathException("Accumulator " + name + " has not been declared", "XTDE3340");
        }
        return accumulator;
    }

    /// <summary>The accumulator's declared item type, when the name is a string literal.</summary>
    /// <param name="args">The arguments.</param>
    public override IItemType GetResultItemType(Expression[] args)
    {
        try
        {
            if (args[0] is StringLiteral lit)
            {
                var registry = RetainedStaticContext!.PackageData.AccumulatorRegistry;
                return GetAccumulator(lit.Stringify(), registry).Type!.PrimaryType;
            }
        }
        catch (Exception)
        {
            // fall through, as in the Java
        }
        return base.GetResultItemType(args);
    }

    /// <summary>The accumulator's declared cardinality, when the name is a string literal.</summary>
    /// <param name="args">The arguments.</param>
    public override int GetCardinality(Expression[] args)
    {
        try
        {
            if (args[0] is StringLiteral lit)
            {
                var registry = RetainedStaticContext!.PackageData.AccumulatorRegistry;
                return GetAccumulator(lit.Stringify(), registry).Type!.Cardinality;
            }
        }
        catch (Exception)
        {
            // fall through, as in the Java
        }
        return base.GetCardinality(args);
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (_isBound)
        {
            var minor = context.NewMinorContext();
            minor.CurrentIterator = new ManualIterator(_boundContextItem);
            context = minor;
        }
        var name = arguments[0].Head()!.StringValue;
        return GetAccumulatorValue(name, FunctionPhase, context);
    }

    /// <summary>Binds the function to the context item, for a function item.</summary>
    /// <param name="context">The dynamic context.</param>
    public IFunctionItem BindContext(IXPathContext context)
    {
        _boundContextItem = context.ContextItem;
        _isBound = true;
        return this;
    }

    /// <summary>The function <c>accumulator-before()</c>.</summary>
    public sealed class AccumulatorBefore : AccumulatorFn
    {
        /// <inheritdoc/>
        public override Phase FunctionPhase => Phase.Before;
    }

    /// <summary>The function <c>accumulator-after()</c>.</summary>
    public sealed class AccumulatorAfter : AccumulatorFn
    {
        /// <inheritdoc/>
        public override Phase FunctionPhase => Phase.After;
    }
}
