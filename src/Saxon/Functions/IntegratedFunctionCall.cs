// Ported from net/sf/saxon/functions/IntegratedFunctionCall.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>A call to an integrated extension function (an <see cref="ExtensionFunctionDefinition"/>).</summary>
internal class IntegratedFunctionCall : FunctionCall, ICallable
{
    private readonly StructuredQName _name;
    private SequenceType _resultType = SequenceType.AnySequence;
    private int _state;

    /// <summary>Makes a call.</summary>
    /// <param name="name">The function's name.</param>
    /// <param name="function">The object that evaluates the call.</param>
    public IntegratedFunctionCall(StructuredQName name, ExtensionFunctionCall function)
    {
        _name = name ?? throw new ArgumentNullException(nameof(name));
        Function = function ?? throw new ArgumentNullException(nameof(function));
    }

    /// <summary>Sets the type of the result.</summary>
    /// <param name="resultType">The type.</param>
    public void SetResultType(SequenceType resultType) => _resultType = resultType;

    /// <inheritdoc/>
    public override StructuredQName? FunctionName => _name;

    /// <summary>Null: an integrated function has no function item of its own here.</summary>
    public override IFunctionItem GetTargetFunction(IXPathContext context) => null!;

    /// <summary>The object that evaluates the call.</summary>
    public ExtensionFunctionCall Function { get; }

    private ExtensionFunctionDefinition Definition => Function.Definition!;

    /// <inheritdoc/>
    protected override void CheckArguments(ExpressionVisitor visitor)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var definition = Definition;
        CheckArgumentCount(definition.MinimumNumberOfArguments, definition.MaximumNumberOfArguments);
        var args = Arity;
        var declaredArgumentTypes = definition.ArgumentTypes;
        if (declaredArgumentTypes is null || (args != 0 && declaredArgumentTypes.Length == 0))
        {
            throw new XPathException("Integrated function " + _name.DisplayName + " failed to declare its argument types");
        }
        var actualArgumentTypes = new SequenceType[args];
        var tc = visitor.Configuration.GetTypeChecker(false);
        for (var i = 0; i < args; i++)
        {
            var pos = i;
            RoleDiagnostic Role() => new(RoleDiagnostic.Function, _name.DisplayName, pos);
            SetArg(i, tc.StaticTypeCheck(
                GetArg(i),
                i < declaredArgumentTypes.Length
                    ? declaredArgumentTypes[i]
                    : declaredArgumentTypes[declaredArgumentTypes.Length - 1],
                Role,
                visitor));
            actualArgumentTypes[i] = SequenceType.MakeSequenceType(GetArg(i).ItemType, GetArg(i).Cardinality);
        }
        _resultType = definition.GetResultType(actualArgumentTypes);
        if (_state == 0)
        {
            Function.SupplyStaticContext(visitor.StaticContext, 0, GetArguments());
        }
        _state++;
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var exp = base.TypeCheck(visitor, contextInfo);
        if (exp is IntegratedFunctionCall ifc)
        {
            var exp2 = ifc.Function.Rewrite(visitor.StaticContext, GetArguments());
            if (exp2 is null)
            {
                return exp;
            }
            ExpressionTool.CopyLocationInfo(this, exp2);
            return exp2.Simplify().TypeCheck(visitor, contextInfo).Optimize(visitor, contextInfo);
        }
        return exp;
    }

    /// <summary>Returns the call: an extension function is never evaluated at compile time.</summary>
    public override Expression PreEvaluate(ExpressionVisitor visitor) => this;

    /// <inheritdoc/>
    public override IItemType ItemType =>
        Definition.TrustResultType ? _resultType.PrimaryType : AnyItemType.Instance;

    /// <inheritdoc/>
    protected override int ComputeCardinality() =>
        Definition.TrustResultType ? _resultType.Cardinality : StaticProperty.AllowsZeroOrMore;

    /// <inheritdoc/>
    public override int IntrinsicDependencies => Definition.DependsOnFocus ? StaticProperty.DependsOnFocus : 0;

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() =>
        Definition.HasSideEffects ? StaticProperty.HasSideEffects : StaticProperty.NoNodesNewlyCreated;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var copy = new IntegratedFunctionCall(_name, Function);
        var args = new Expression[Arity];
        for (var i = 0; i < args.Length; i++)
        {
            args[i] = GetArg(i).Copy(rebindings);
        }
        copy.SetArguments(args);
        copy._resultType = _resultType;
        copy._state = _state;
        ExpressionTool.CopyLocationInfo(this, copy);
        return copy;
    }

    private ISequence[] EvaluateArguments(IXPathContext context)
    {
        var argValues = new ISequence[Arity];
        for (var i = 0; i < argValues.Length; i++)
        {
            argValues[i] = SequenceTool.ToLazySequence(GetArg(i).Iterate(context));
        }
        return argValues;
    }

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var definition = Definition;
        var argValues = EvaluateArguments(context);
        RoleDiagnostic Role() => new(RoleDiagnostic.FunctionResult, _name.DisplayName, 0);
        var config = context.Configuration;
        var th = config.TypeHierarchy;
        ISequenceIterator result;
        try
        {
            result = Function.Call(context, argValues).Iterate();
        }
        catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(Location)))
        {
            throw;
        }
        if (!definition.TrustResultType)
        {
            var card = _resultType.Cardinality;
            if (card != StaticProperty.AllowsZeroOrMore)
            {
                result = new CardinalityCheckingIterator(result, card, Role, Location);
            }
            var type = _resultType.PrimaryType;
            if (!ReferenceEquals(type, AnyItemType.Instance))
            {
                result = new ItemMappingIterator(result, item =>
                {
                    if (!type.Matches(item))
                    {
                        var msg = Role().ComposeErrorMessage(type, item, th);
                        throw new XPathException(msg, "XPTY0004").WithLocation(Location);
                    }
                    return item;
                }, true);
            }
            if (th.Relationship(type, AnyXNodeType.Instance) != Affinity.Disjoint)
            {
                result = new ItemMappingIterator(result, new ConfigurationCheckingFunction(config).MapItem, true);
            }
        }
        return result;
    }

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var definition = Definition;
        var argValues = EvaluateArguments(context);
        var role = new RoleDiagnostic(RoleDiagnostic.FunctionResult, _name.DisplayName, 0);
        var config = context.Configuration;
        var th = config.TypeHierarchy;
        IItem? result;
        try
        {
            result = Function.Call(context, argValues).Head();
        }
        catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(Location)))
        {
            throw;
        }
        if (!definition.TrustResultType)
        {
            var type = _resultType.PrimaryType;
            if (result is null ? !Value.Cardinality.AllowsZero(_resultType.Cardinality) : !type.Matches(result))
            {
                var msg = role.ComposeErrorMessage(type, result!, th);
                throw new XPathException(msg, "XPTY0004").WithLocation(Location);
            }
            if (result is INodeInfo node && !config.IsCompatible(node.Configuration))
            {
                throw new XPathException(
                    "Node returned by extension function was created with an incompatible Configuration", SaxonErrorCode.SXXP0004);
            }
        }
        return result;
    }

    /// <inheritdoc/>
    public override bool EffectiveBooleanValue(IXPathContext context)
    {
        var argValues = EvaluateArguments(context);
        try
        {
            return Function.EffectiveBooleanValue(context, argValues);
        }
        catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(Location)))
        {
            throw;
        }
    }

    /// <inheritdoc/>
    public ISequence Call(IXPathContext context, ISequence[] arguments) => Function.Call(context, arguments);

    /// <summary>Checks that a node returned by an extension function belongs to a compatible configuration.</summary>
    public sealed class ConfigurationCheckingFunction
    {
        private readonly Configuration _config;

        /// <summary>A check against a configuration.</summary>
        /// <param name="config">The configuration.</param>
        public ConfigurationCheckingFunction(Configuration config) => _config = config;

        /// <summary>Returns the item, after checking it.</summary>
        /// <param name="item">The item.</param>
        /// <exception cref="XPathException">SXXP0004: the node's configuration isn't compatible.</exception>
        public IItem? MapItem(IItem item)
        {
            if (item is INodeInfo node && !_config.IsCompatible(node.Configuration))
            {
                throw new XPathException(
                    "Node returned by extension function was created with an incompatible Configuration", SaxonErrorCode.SXXP0004);
            }
            return item;
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("ifCall", this);
        output.EmitAttribute("name", FunctionName!);
        output.EmitAttribute("type", _resultType.ToAlphaCode());
        foreach (var o in Operands())
        {
            o.ChildExpression.Export(output);
        }
        output.EndElement();
    }
}
