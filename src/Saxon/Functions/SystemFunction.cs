// Ported from net/sf/saxon/functions/SystemFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Functions.Registry;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>
/// A built-in function: one of the functions of a <see cref="BuiltInFunctionSet"/>, such as the
/// functions in the <c>fn:</c> namespace. Each function is a subclass; an instance is made for
/// each call, with the function set's <see cref="Details"/> of its signature, its arity and the
/// static context of the call.
/// </summary>
/// <remarks>
/// Not ported: streaming (<c>getStreamerName</c>), <c>dynamicCall</c> and the
/// parameter names of function items (<c>IFunctionWithRetainedParameterNames</c>), which come
/// with function items; nor <c>equals</c>, which compares function items.
/// </remarks>
internal abstract class SystemFunction : AbstractFunction
{
    private int _arity;
    private BuiltInFunctionSet.Entry? _details;
    private RetainedStaticContext? _retainedStaticContext;

    /// <summary>Makes a call on a function in the <c>fn:</c> namespace.</summary>
    /// <param name="name">The function's local name.</param>
    /// <param name="rsc">The static context of the call.</param>
    /// <param name="arguments">The arguments.</param>
    /// <exception cref="ArgumentException">There's no such function.</exception>
    public static Expression MakeCall(string name, RetainedStaticContext rsc, params Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var f = MakeFunction(name, rsc, arguments.Length);
        var expr = f.MakeFunctionCall(arguments);
        expr.SetRetainedStaticContext(rsc);
        return expr;
    }

    /// <summary>
    /// Makes a call on this function. Some functions make a different expression, one that's
    /// quicker to evaluate.
    /// </summary>
    /// <param name="arguments">The arguments.</param>
    public virtual Expression MakeFunctionCall(params Expression[] arguments)
    {
        Expression e = new SystemFunctionCall(this, arguments);
        e.SetRetainedStaticContext(_retainedStaticContext); // may be null, as in the Java
        return e;
    }

    /// <summary>Makes a <see cref="SystemFunctionCall"/> on this function, whatever <see cref="MakeFunctionCall"/> does.</summary>
    /// <param name="arguments">The arguments.</param>
    public SystemFunctionCall MakeTrueFunctionCall(params Expression[] arguments)
    {
        var e = new SystemFunctionCall(this, arguments);
        e.SetRetainedStaticContext(_retainedStaticContext); // may be null, as in the Java
        return e;
    }

    /// <summary>Makes a function in the <c>fn:</c> namespace.</summary>
    /// <param name="name">The function's local name.</param>
    /// <param name="rsc">The static context.</param>
    /// <param name="arity">The number of arguments.</param>
    /// <exception cref="ArgumentException">There's no such function.</exception>
    public static SystemFunction MakeFunction(string name, RetainedStaticContext rsc, int arity)
    {
        if (rsc is null)
        {
            throw new ArgumentNullException(nameof(rsc));
        }
        var version = rsc.PackageData.HostLanguageVersion;
        var fn = rsc.Configuration.MakeSystemFunction(name, arity, version) ?? MakeFunction40(name, rsc, arity);
        fn.RetainedStaticContext = rsc;
        return fn;
    }

    /// <summary>Makes a function in the XPath 4.0 <c>fn:</c> namespace.</summary>
    /// <param name="name">The function's local name.</param>
    /// <param name="rsc">The static context.</param>
    /// <param name="arity">The number of arguments.</param>
    /// <exception cref="ArgumentException">There's no such function (always, in Saxon-HE).</exception>
    public static SystemFunction MakeFunction40(string name, RetainedStaticContext rsc, int arity)
    {
        if (rsc is null)
        {
            throw new ArgumentNullException(nameof(rsc));
        }
        var fn = rsc.Configuration.MakeSystemFunction40(name, arity)
                 ?? throw new ArgumentException(name + "#" + arity);
        fn.RetainedStaticContext = rsc;
        return fn;
    }

    /// <summary>Sets the arity (the function set does, when it makes the function).</summary>
    /// <param name="arity">The number of arguments.</param>
    public void SetArity(int arity) => _arity = arity;

    /// <inheritdoc/>
    public override bool IsSequenceVariadic => (Details.Properties & BuiltInFunctionSet.Seqv) != 0;

    /// <summary>The cost of the call, apart from its arguments.</summary>
    public virtual int NetCost => 1;

    /// <summary>
    /// An expression that does the same as a call on this function with these arguments,
    /// but more quickly, or null if there's none. By default, the function's result for an empty
    /// argument, if that's known and an argument is empty.
    /// </summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    /// <param name="arguments">The arguments, already optimized.</param>
    /// <exception cref="XPathException">A static error.</exception>
    public virtual Expression? MakeOptimizedFunctionCall(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo,
                                                         params Expression[] arguments)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var opt = visitor.ObtainOptimizer();
        return opt.IsOptionSet(OptimizerOptions.ConstantFolding) ? FixArguments(arguments) : null;
    }

    /// <summary>
    /// The result of the call as a literal, if an argument is empty and the function's result
    /// for that is known; otherwise null.
    /// </summary>
    /// <param name="arguments">The arguments.</param>
    public virtual Expression? FixArguments(params Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        for (var i = 0; i < Arity; i++)
        {
            if (Literal.IsEmptySequence(arguments[i]) && ResultIfEmpty(i) is not null)
            {
                return Literal.MakeLiteral(Details.ResultIfEmpty[i]!.Materialize());
            }
        }
        return null;
    }

    /// <summary>The result of the function when an argument is empty, or null if that isn't fixed.</summary>
    /// <param name="arg">The argument's position (from 0).</param>
    protected virtual ISequence? ResultIfEmpty(int arg) => Details.ResultIfEmpty[arg];

    /// <summary>The static context of the call (namespaces, base URI, default collation).</summary>
    public virtual RetainedStaticContext RetainedStaticContext
    {
        get => _retainedStaticContext ?? throw new InvalidOperationException("No static context for " + this);
        set => _retainedStaticContext = value;
    }

    /// <summary>The static context, or null if none has been set.</summary>
    public RetainedStaticContext? LocalRetainedStaticContext => _retainedStaticContext;

    /// <summary>Whether the function depends on the context item.</summary>
    public bool DependsOnContextItem => (Details.Properties & (BuiltInFunctionSet.CItem | BuiltInFunctionSet.CDoc)) != 0;

    /// <summary>The function set's details of the function's signature and properties.</summary>
    public BuiltInFunctionSet.Entry Details
    {
        get => _details ?? throw new InvalidOperationException("No details for " + GetType().Name);
        set => _details = value;
    }

    /// <inheritdoc/>
    public override StructuredQName FunctionName => Details.Name;

    /// <inheritdoc/>
    public override string Description => Details.Name.DisplayName;

    /// <inheritdoc/>
    public override int Arity => _arity;

    /// <inheritdoc/>
    public override OperandRole[] GetOperandRoles()
    {
        var roles = new OperandRole[Arity];
        OperandUsage[] usages;
        if (IsSequenceVariadic)
        {
            usages = new OperandUsage[Arity];
            for (var i = 0; i < usages.Length; i++)
            {
                usages[i] = Details.Usage[0];
            }
        }
        else
        {
            usages = Details.Usage;
        }
        for (var i = 0; i < Arity; i++)
        {
            roles[i] = new OperandRole(0, usages[i], GetRequiredType(i));
        }
        return roles;
    }

    /// <summary>
    /// Lets the function use what type checking knows about its arguments; called once they
    /// have been type-checked. By default, does nothing.
    /// </summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextItemType">What is known about the context item.</param>
    /// <param name="arguments">The arguments.</param>
    /// <exception cref="XPathException">A static error.</exception>
    public virtual void SupplyTypeInformation(ExpressionVisitor visitor, ContextItemStaticInfo contextItemType,
                                              Expression[] arguments)
    {
    }

    /// <summary>The error code for an argument of the wrong type.</summary>
    public virtual string ErrorCodeForTypeErrors => "XPTY0004";

    /// <summary>The required type of an argument.</summary>
    /// <param name="arg">The argument's position (from 0).</param>
    public virtual SequenceType GetRequiredType(int arg)
    {
        if (_details is null)
        {
            return SequenceType.AnySequence;
        }
        return IsSequenceVariadic ? _details.ParamTypes[0]! : _details.ParamTypes[arg]!;
    }

    /// <summary>The declared item type of the result.</summary>
    public virtual IItemType ResultItemType => Details.ItemType!;

    /// <inheritdoc/>
    public override SequenceType ResultType => SequenceType.MakeSequenceType(ResultItemType, Details.Cardinality);

    /// <summary>The function's type, from its signature.</summary>
    public override IFunctionItemType FunctionItemType
    {
        get
        {
            var resultType = SequenceType.MakeSequenceType(ResultItemType, Details.Cardinality);
            var paramTypes = Details.ParamTypes;
            var args = new SequenceType[_arity];
            for (var i = 0; i < _arity && i < paramTypes.Length; i++)
            {
                args[i] = paramTypes[i]!;
            }
            return new SpecificFunctionType(args, resultType);
        }
    }

    /// <summary>
    /// Whether this is the same function as another: the same name and arity, unless it depends
    /// on the focus or the static context (then only itself).
    /// </summary>
    /// <param name="obj">The other.</param>
    public override bool Equals(object? obj) =>
        ReferenceEquals(this, obj) || (obj is SystemFunction other &&
                                       FunctionName.Equals(other.FunctionName) &&
                                       Arity == other.Arity &&
                                       (Details.Properties & (BuiltInFunctionSet.Focus | BuiltInFunctionSet.DependsOnStaticContext)) == 0);

    /// <inheritdoc/>
    public override int GetHashCode() => base.GetHashCode();

    /// <inheritdoc/>
    public override string UniqueIdentifier =>
        (Details.Properties & (BuiltInFunctionSet.Focus | BuiltInFunctionSet.DependsOnStaticContext)) == 0
            ? Description
            : base.UniqueIdentifier;

    /// <inheritdoc/>
    public override SequenceType[] ArgumentTypes
    {
        get
        {
            var paramTypes = Details.ParamTypes;
            var result = new SequenceType[_arity];
            for (var i = 0; i < _arity; i++)
            {
                result[i] = i < paramTypes.Length ? paramTypes[i]! : null!;
            }
            return result;
        }
    }

    /// <summary>The item type of the result of a call with these arguments.</summary>
    /// <param name="args">The arguments.</param>
    public virtual IItemType GetResultItemType(Expression[] args)
    {
        if (args is null)
        {
            throw new ArgumentNullException(nameof(args));
        }
        if ((Details.Properties & BuiltInFunctionSet.AsArg0) != 0)
        {
            return args[0].ItemType;
        }
        if ((Details.Properties & BuiltInFunctionSet.AsNumArg0) != 0)
        {
            var actual = args[0].ItemType.AtomizedItemType.PrimitiveItemType;
            return ReferenceEquals(actual, BuiltInAtomicType.UntypedAtomic) ? BuiltInAtomicType.Double : actual;
        }
        return Details.ItemType!;
    }

    /// <summary>The cardinality of the result of a call with these arguments.</summary>
    /// <param name="args">The arguments.</param>
    public virtual int GetCardinality(Expression[] args)
    {
        if (args is null)
        {
            throw new ArgumentNullException(nameof(args));
        }
        var c = Details.Cardinality;
        if (c == BuiltInFunctionSet.Opt && (Details.Properties & BuiltInFunctionSet.Card0) != 0 &&
            !Cardinality.AllowsZero(args[0].Cardinality))
        {
            return StaticProperty.ExactlyOne;
        }
        return c;
    }

    /// <summary>The special properties of a call with these arguments (<see cref="StaticProperty"/>).</summary>
    /// <param name="arguments">The arguments.</param>
    public virtual int GetSpecialProperties(Expression[] arguments)
    {
        if ((Details.Properties & BuiltInFunctionSet.New) != 0)
        {
            return StaticProperty.AllNodesNewlyCreated;
        }
        var p = StaticProperty.NoNodesNewlyCreated;
        if ((Details.Properties & BuiltInFunctionSet.Side) != 0)
        {
            p |= StaticProperty.HasSideEffects;
        }
        return p;
    }

    /// <summary>The context item, which must be a node.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">XPDY0002 if it's absent, XPTY0004 if it isn't a node.</exception>
    protected INodeInfo GetContextNode(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var item = context.ContextItem;
        if (item is null)
        {
            var err = new XPathException("Context item for " + FunctionName + "() is absent", "XPDY0002");
            err.MaybeSetContext(context);
            throw err;
        }
        if (item is not INodeInfo node)
        {
            var err = new XPathException("Context item for " + FunctionName + "() is not a node", "XPTY0004");
            err.MaybeSetContext(context);
            throw err;
        }
        return node;
    }

    /// <summary>
    /// Lets the function check or rewrite a call on it, after type checking; returns the
    /// call to use. By default, the call itself.
    /// </summary>
    /// <param name="caller">The call.</param>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    /// <exception cref="XPathException">A static error.</exception>
    public virtual Expression TypeCheckCaller(FunctionCall caller, ExpressionVisitor visitor, ContextItemStaticInfo contextInfo) =>
        caller;

    /// <inheritdoc/>
    public override bool IsTrustedResultType => true;

    /// <summary>The static base URI of the call.</summary>
    public string? StaticBaseUriString => RetainedStaticContext.StaticBaseUriString;

    /// <inheritdoc/>
    public override string ToShortString() => FunctionName.DisplayName + '#' + Arity;

    /// <summary>Makes a dynamic call to a supplied argument function (a convenience for implementations).</summary>
    /// <param name="f">The function.</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="args">The actual arguments.</param>
    /// <returns>The result of the call.</returns>
    /// <exception cref="XPathException">A dynamic error within the function.</exception>
    public static ISequence DynamicCall(IFunctionItem f, IXPathContext context, params ISequence[] args) =>
        (f ?? throw new ArgumentNullException(nameof(f))).Call(context, args);

    /// <inheritdoc/>
    public override string ToString() => FunctionName.DisplayName + '#' + Arity;

    /// <summary>The string value of an optional string argument: empty if the argument is.</summary>
    /// <param name="supplied">The argument.</param>
    protected static UnicodeString GetUniStringArg(ISequence supplied)
    {
        if (supplied is null)
        {
            throw new ArgumentNullException(nameof(supplied));
        }
        var item = (StringValue?)supplied.Head();
        return item is null ? EmptyUnicodeString.Instance : item.UnicodeStringValue;
    }

    /// <summary>The function's own elaborator for a call on it, or null to use the call's default.</summary>
    public virtual Elaborator? GetElaborator() => null;

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("fnRef");
        var qName = FunctionName;
        output.EmitAttribute("name", qName.HasUri(NamespaceUri.Fn) ? qName.LocalPart : qName.EQName);
        output.EmitAttribute("arity", Arity);
        if ((Details.Properties & BuiltInFunctionSet.DependsOnStaticContext) != 0)
        {
            output.EmitRetainedStaticContext(RetainedStaticContext!, null);
        }
        output.EndElement();
    }

    /// <summary>Writes any attributes of a call on this function that the export needs.</summary>
    /// <param name="output">The presenter.</param>
    public virtual void ExportAttributes(ExpressionPresenter output)
    {
    }

    /// <summary>Reads back the attributes that <see cref="ExportAttributes"/> wrote, when an
    /// SEF file is loaded.</summary>
    /// <param name="attributes">The attributes of the call's element, by local name.</param>
    /// <exception cref="Trans.XPathException">The attributes are wrong.</exception>
    public virtual void ImportAttributes(IReadOnlyDictionary<string, string> attributes)
    {
    }

    /// <summary>Writes any extra arguments of a call on this function that the export needs.</summary>
    /// <param name="call">The call.</param>
    /// <param name="output">The presenter.</param>
    public virtual void ExportAdditionalArguments(SystemFunctionCall call, ExpressionPresenter output)
    {
    }
}
