// Ported from net/sf/saxon/functions/hof/DynamicPartialApply.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Saxon.Expr;
using Saxon.Expr.Elab;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Trace;
using Saxon.Trans;
using Saxon.Tree.Iter;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Functions.Hof;

/// <summary>
/// A partial function application, such as <c>substring(?, 2)</c> or <c>$f(1, ?)</c>: it
/// delivers a new function with some of the arguments of a function item bound.
/// </summary>
internal class DynamicPartialApply : Expression
{
    private readonly Operand _functionItemOperand;
    private readonly Operand[] _operanda;

    /// <summary>Creates the expression.</summary>
    /// <param name="functionItem">The expression giving the function item(s).</param>
    /// <param name="arguments">The arguments, with a <see cref="PlaceHolder"/> for each <c>?</c>.</param>
    public DynamicPartialApply(Expression functionItem, Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        _functionItemOperand = new Operand(this, functionItem, OperandRole.Inspect);
        AdoptChildExpression(functionItem);
        _operanda = new Operand[arguments.Length];
        for (var i = 0; i < arguments.Length; i++)
        {
            var argCopy = arguments[i];
            _operanda[i] = new Operand(this, argCopy, OperandRole.Navigate);
            AdoptChildExpression(argCopy);
        }
    }

    /// <summary>The expression giving the function item(s).</summary>
    public Expression BaseExpression
    {
        get => _functionItemOperand.ChildExpression;
        set => _functionItemOperand.ChildExpression = value;
    }

    /// <summary>The number of <c>?</c> arguments.</summary>
    public int NumberOfPlaceHolders
    {
        get
        {
            var n = 0;
            foreach (var o in _operanda)
            {
                if (o.ChildExpression is PlaceHolder)
                {
                    n++;
                }
            }
            return n;
        }
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        TypeCheckChildren(visitor, contextInfo);
        var baseType = BaseExpression.ItemType;
        var tc = visitor.Configuration.GetTypeChecker(false);
        var baseName = "saxon:call";
        if (BaseExpression is FunctionLiteral literal)
        {
            var name = literal.FunctionItem.FunctionName;
            if (name is not null && !name.HasUri(NamespaceUri.Anonymous))
            {
                baseName = name.DisplayName;
            }
        }
        var diagnosticName = baseName;
        for (var i = 0; i < _operanda.Length; i++)
        {
            var op = _operanda[i];
            var arg = op.ChildExpression;
            if (arg is not PlaceHolder && baseType is SpecificFunctionType sft && i < sft.Arity)
            {
                var pos = i;
                RoleDiagnostic ArgRole() => new(RoleDiagnostic.PartialApply, diagnosticName, pos);
                var requiredArgType = sft.ArgumentTypes[i];
                var a3 = tc.StaticTypeCheck(arg, requiredArgType, ArgRole, visitor);
                if (a3 != arg)
                {
                    op.ChildExpression = a3;
                }
            }
        }
        RoleDiagnostic Role() => new(RoleDiagnostic.DynamicFunction, BaseExpression.ToShortString(), 0);
        BaseExpression = tc.StaticTypeCheck(BaseExpression, SequenceType.FunctionItemSequence, Role, visitor);
        return this;
    }

    /// <inheritdoc/>
    public override IItemType ItemType
    {
        get
        {
            var baseItemType = BaseExpression.ItemType;
            var resultType = SequenceType.AnySequence;
            if (baseItemType is SpecificFunctionType sft)
            {
                resultType = sft.ResultType;
            }
            var argTypes = new SequenceType[NumberOfPlaceHolders];
            if (baseItemType is SpecificFunctionType sft2)
            {
                for (int i = 0, j = 0; i < _operanda.Length; i++)
                {
                    if (_operanda[i].ChildExpression is PlaceHolder)
                    {
                        argTypes[j++] = sft2.ArgumentTypes[i];
                    }
                }
            }
            else
            {
                for (var i = 0; i < argTypes.Length; i++)
                {
                    argTypes[i] = SequenceType.AnySequence;
                }
            }
            return new SpecificFunctionType(argTypes, resultType);
        }
    }

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() => StaticProperty.ComputedFunction;

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands()
    {
        // The Java's ConcatenatingIterable: the function item, then the arguments.
        yield return _functionItemOperand;
        foreach (var o in _operanda)
        {
            yield return o;
        }
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod;

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other)
    {
        if (other is not DynamicPartialApply pa2)
        {
            return false;
        }
        if (!BaseExpression.IsEqual(pa2.BaseExpression))
        {
            return false;
        }
        if (_operanda.Length != pa2._operanda.Length)
        {
            return false;
        }
        for (var i = 0; i < _operanda.Length; i++)
        {
            if (!_operanda[i].Equals(pa2._operanda[i]))
            {
                return false;
            }
        }
        return true;
    }

    /// <inheritdoc/>
    protected override int ComputeHashCode()
    {
        var h = 0x236b92a0;
        var i = 0;
        foreach (var o in Operands())
        {
            var e = o.ChildExpression;
            h ^= e is PlaceHolder ? i++ : e.GetHashCode();
        }
        return h;
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.AllowsZeroOrMore;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var boundArgumentsCopy = new Expression[_operanda.Length];
        for (var i = 0; i < _operanda.Length; i++)
        {
            boundArgumentsCopy[i] = _operanda[i].ChildExpression.Copy(rebindings);
        }
        var exp = new DynamicPartialApply(BaseExpression.Copy(rebindings), boundArgumentsCopy);
        ExpressionTool.CopyLocationInfo(this, exp);
        return exp;
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        var buff = new StringBuilder(64);
        bool par;
        using (var ops = BaseExpression.Operands().GetEnumerator())
        {
            par = ops.MoveNext();
        }
        if (par)
        {
            buff.Append('(').Append(BaseExpression).Append(')');
        }
        else
        {
            buff.Append(BaseExpression);
        }
        buff.Append('(');
        for (var i = 0; i < _operanda.Length; i++)
        {
            // The Java tests for a null operand, which never happens, so a placeholder shows as
            // the PlaceHolder's own text.
            buff.Append(_operanda[i].ChildExpression);
            if (i != _operanda.Length - 1)
            {
                buff.Append(", ");
            }
        }
        buff.Append(')');
        return buff.ToString();
    }

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => MakeElaborator().ElaborateForPull()(context);

    /// <inheritdoc/>
    public override string ExpressionName => "partialApply";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new DynamicPartialApplyElaborator();

    private sealed class DynamicPartialApplyElaborator : PullElaborator
    {
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (DynamicPartialApply)Expression;
            var functionEval = expr.BaseExpression.MakeElaborator().ElaborateForPull();
            var len = expr._operanda.Length;
            var boundArgumentsEvaluators = new ISequenceEvaluator?[len];
            var phCount = expr.NumberOfPlaceHolders;
            var mapping = new int[phCount];
            for (var i = 0; i < len; i++)
            {
                if (expr._operanda[i].ChildExpression is PlaceHolder ph)
                {
                    mapping[ph.PlaceHolderSequence] = i;
                }
                else
                {
                    boundArgumentsEvaluators[i] = expr._operanda[i].ChildExpression.MakeElaborator().Eagerly();
                }
            }
            return context =>
            {
                var fnIter = functionEval(context);
                var result = new List<IItem>();
                while (fnIter.Next() is IFunctionItem fn)
                {
                    var f = fn;
                    if (f.Arity != len)
                    {
                        throw new XPathException(
                            "The number of arguments supplied in the partial function application is " + len +
                            ", but the arity of the function item is " + f.Arity, "XPTY0004");
                    }
                    if (f is IContextAccessorFunction icaf)
                    {
                        f = icaf.BindContext(context);
                    }
                    var values = new ISequence?[len];
                    for (var i = 0; i < boundArgumentsEvaluators.Length; i++)
                    {
                        if (boundArgumentsEvaluators[i] is { } eval)
                        {
                            values[i] = eval.Evaluate(context);
                        }
                    }
                    result.Add(new CurriedFunction(f, values, mapping));
                }
                return new ListIterator<IItem>(result);
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("partialApply", this);
        BaseExpression.Export(output);
        foreach (var o in _operanda)
        {
            var e = o.ChildExpression;
            if (e is PlaceHolder ph)
            {
                output.StartElement("null", this);
                output.EmitAttribute("at", ph.PlaceHolderSequence);
                output.EndElement();
            }
            else
            {
                e.Export(output);
            }
        }
        output.EndElement();
    }
}
