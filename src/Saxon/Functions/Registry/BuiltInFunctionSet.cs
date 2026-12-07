// Ported from net/sf/saxon/functions/registry/BuiltInFunctionSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Functions.Registry;

/// <summary>
/// A set of built-in functions, such as XPath 3.1's <c>fn:</c> functions: for each name and
/// arity, the function's signature, its properties and the class that implements it.
/// </summary>
/// <remarks>
/// <para>
/// The subclasses register each function with a populator, which fills in its
/// <see cref="Entry"/> the first time the function is used. A function whose implementation
/// isn't ported yet is registered with <see cref="NotPorted"/>, which throws
/// <see cref="NotSupportedException"/> when a call on it is compiled.
/// </para>
/// <para>
/// Not ported: record types (<c>field</c>), an XPath 4.0 feature.
/// </para>
/// </remarks>
public abstract class BuiltInFunctionSet : IFunctionLibrary
{
    /// <summary>The empty sequence, as a function's result when an argument is empty.</summary>
    public static readonly ISequence Empty = EmptySequence.Instance;

    /// <summary>Cardinality exactly one.</summary>
    public const int One = StaticProperty.AllowsOne;

    /// <summary>Cardinality zero or one.</summary>
    public const int Opt = StaticProperty.AllowsZeroOrOne;

    /// <summary>Cardinality zero or more.</summary>
    public const int Star = StaticProperty.AllowsZeroOrMore;

    /// <summary>Cardinality one or more.</summary>
    public const int Plus = StaticProperty.AllowsOneOrMore;

    /// <summary>The result has the same type as the first argument.</summary>
    public const int AsArg0 = 1;

    /// <summary>The result has the same numeric primitive type as the first argument.</summary>
    public const int AsNumArg0 = 2;

    /// <summary>Depends on the context item.</summary>
    public const int CItem = 4;

    /// <summary>Depends on the static base URI.</summary>
    public const int Base = 8;

    /// <summary>Depends on the namespace context.</summary>
    public const int Ns = 16;

    /// <summary>Depends on the default collation.</summary>
    public const int DColl = 32;

    /// <summary>Depends on the default language.</summary>
    public const int DLang = 64;

    /// <summary>The result is a subset of the value of the first argument.</summary>
    public const int Filter = 256;

    /// <summary>Not to be evaluated at compile time.</summary>
    public const int Late = 512;

    /// <summary>The order of the first argument doesn't matter.</summary>
    public const int Uo = 1024;

    /// <summary>Depends on the context position.</summary>
    public const int Posn = 1024 * 2;

    /// <summary>Depends on the context size.</summary>
    public const int Last = 1024 * 4;

    /// <summary>Has side effects.</summary>
    public const int Side = 1024 * 8;

    /// <summary>Depends on the context document.</summary>
    public const int CDoc = 1024 * 16;

    /// <summary>The result is empty only if the first argument is.</summary>
    public const int Card0 = 1024 * 32;

    /// <summary>All the nodes in the result are newly created.</summary>
    public const int New = 1024 * 64;

    /// <summary>The function controls the optimization of its arguments.</summary>
    public const int Ctrl = 1024 * 128;

    /// <summary>Takes any number of arguments of one type, like <c>concat</c> in XPath 4.0.</summary>
    public const int Seqv = 1024 * 256;

    /// <summary>Depends on the static context: base URI, namespaces or default collation.</summary>
    public const int DependsOnStaticContext = Base | Ns | DColl;

    /// <summary>Depends on the focus.</summary>
    public const int Focus = CItem | Posn | Last | CDoc;

    /// <summary>The argument's usage is inspection.</summary>
    protected const int Ins = 1 << 24;

    /// <summary>The argument's usage is absorption (implied when its type is atomic).</summary>
    protected const int Abs = 1 << 25;

    /// <summary>The argument's usage is transmission (its nodes can be in the result).</summary>
    protected const int Tra = 1 << 26;

    /// <summary>The argument's usage is navigation (the function navigates from its nodes).</summary>
    protected const int Nav = 1 << 27;

    private readonly Dictionary<string, Entry> _functionTable = new(200);
    private readonly Dictionary<string, int> _sequenceVariadicFunctions = new(10);

    /// <summary>A populator for a function that isn't ported yet: it throws when the function is used.</summary>
    /// <param name="what">What the function needs, for the message.</param>
    protected static Func<Entry, Entry> NotPorted(string what) =>
        e => throw new NotSupportedException(
            e.Name.DisplayName + "#" + e.MinArity + " isn't ported yet (it needs " + what + ")");

    /// <summary>Adds every function of another set (in the same namespace) to this one.</summary>
    /// <param name="importee">The other set.</param>
    public void ImportFunctionSet(BuiltInFunctionSet importee)
    {
        if (importee is null)
        {
            throw new ArgumentNullException(nameof(importee));
        }
        if (!ReferenceEquals(importee.Namespace, Namespace))
        {
            throw new ArgumentException(importee.Namespace.ToString(), nameof(importee));
        }
        foreach (var kv in importee._functionTable)
        {
            _functionTable[kv.Key] = kv.Value;
        }
        foreach (var kv in importee._sequenceVariadicFunctions)
        {
            _sequenceVariadicFunctions[kv.Key] = kv.Value;
        }
    }

    /// <summary>The details of a function, or null if there's none with that name and arity.</summary>
    /// <param name="name">The local name.</param>
    /// <param name="arity">The arity, or -1 for any.</param>
    public Entry? GetFunctionDetails(string name, int arity)
    {
        if (arity == -1)
        {
            for (var i = 0; i < 20; i++)
            {
                var found = GetFunctionDetails(name, i);
                if (found is not null)
                {
                    return found;
                }
            }
            return null;
        }
        var key = name + "#" + arity;
        if (_functionTable.TryGetValue(key, out var entry))
        {
            return entry;
        }
        if (_sequenceVariadicFunctions.TryGetValue(name, out var minArity) && arity >= minArity)
        {
            key = name + "#" + (minArity + 1);
            return _functionTable.TryGetValue(key, out var e) ? e : null;
        }
        return null;
    }

    /// <inheritdoc/>
    public Expression? Bind(SymbolicName.F symbolicName, Expression[] staticArgs,
                            IDictionary<StructuredQName, int>? keywords, IStaticContext env, IList<string> reasons)
    {
        if (symbolicName is null)
        {
            throw new ArgumentNullException(nameof(symbolicName));
        }
        if (env is null)
        {
            throw new ArgumentNullException(nameof(env));
        }
        if (reasons is null)
        {
            throw new ArgumentNullException(nameof(reasons));
        }
        var functionName = symbolicName.ComponentName;
        var arity = symbolicName.Arity;
        var localName = functionName.LocalPart;
        var entry = GetFunctionDetails(localName, arity);
        if (functionName.HasUri(Namespace) && entry is not null)
        {
            entry.EnsurePopulated();
            if ((entry.Properties & Seqv) != 0)
            {
                if (env.XPathVersion < 40 && localName == "concat" && staticArgs.Length < 2)
                {
                    reasons.Add("concat() prior to XPath 4.0 requires at least two arguments");
                    return null;
                }
            }
            else if ((keywords is not null && keywords.Count != 0) || staticArgs.Length < entry.MaxArity)
            {
                staticArgs = MakeExpandedArgumentArray(staticArgs, keywords, entry);
            }
            var rsc = new RetainedStaticContext(env);
            try
            {
                var fn = MakeFunction(localName, staticArgs.Length);
                fn.RetainedStaticContext = rsc;
                var f = fn.MakeFunctionCall(staticArgs);
                // (The Java makes a true function call here if an argument is a "?" placeholder,
                // for partial application, an XPath 3.0 feature that isn't ported yet.)
                f.SetRetainedStaticContext(rsc);
                return f;
            }
            catch (XPathException e)
            {
                reasons.Add(e.Message);
                return null;
            }
        }
        return null;
    }

    /// <summary>
    /// Puts the arguments of a call in the order of the function's parameters, filling the
    /// ones not supplied with a <see cref="DefaultedArgumentExpression"/>. (Java
    /// <c>UserFunction.makeExpandedArgumentArray</c>.)
    /// </summary>
    /// <param name="arguments">The arguments as supplied: positional ones, then keyword ones.</param>
    /// <param name="keywords">The position in <paramref name="arguments"/> of each keyword argument, or null.</param>
    /// <param name="fd">The function's definition.</param>
    /// <exception cref="XPathException">A keyword doesn't match a parameter, or a parameter is supplied twice.</exception>
    public static Expression[] MakeExpandedArgumentArray(Expression[] arguments, IDictionary<StructuredQName, int>? keywords,
                                                         IFunctionDefinition fd)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        if (fd is null)
        {
            throw new ArgumentNullException(nameof(fd));
        }
        var maxArity = fd.NumberOfParameters;
        var expandedArgs = new Expression?[maxArity];
        if (keywords is not null)
        {
            var positionalArgs = arguments.Length - keywords.Count;
            Array.Copy(arguments, expandedArgs, positionalArgs);
            foreach (var entry in keywords)
            {
                var key = entry.Key;
                var argPos = entry.Value;
                var paramPos = fd.GetPositionOfParameter(key);
                if (paramPos < 0)
                {
                    throw new XPathException("Keyword " + key +
                                             " does not match the name of any declared parameter of function "
                                             + fd.FunctionName, "XPST0142");
                }
                if (paramPos < positionalArgs)
                {
                    throw new XPathException("Parameter " + key + " of function " + fd.FunctionName +
                                             " is supplied both by position and by keyword", "XPST0017");
                }
                expandedArgs[paramPos] = arguments[argPos];
            }
        }
        else
        {
            Array.Copy(arguments, expandedArgs, Math.Min(arguments.Length, maxArity));
        }
        var result = new Expression[maxArity];
        for (var a = 0; a < maxArity; a++)
        {
            result[a] = expandedArgs[a] ?? new DefaultedArgumentExpression(); // to be fixed up later
        }
        return result;
    }
    /// <inheritdoc/>
    public IFunctionItem? GetFunctionItem(SymbolicName.F functionName, IStaticContext staticContext)
    {
        if (functionName is null)
        {
            throw new ArgumentNullException(nameof(functionName));
        }
        if (staticContext is null)
        {
            throw new ArgumentNullException(nameof(staticContext));
        }
        var qName = functionName.ComponentName;
        var arity = functionName.Arity;
        if (qName.HasUri(Namespace) && GetFunctionDetails(qName.LocalPart, arity) is not null)
        {
            var rsc = staticContext.MakeRetainedStaticContext();
            var fn = MakeFunction(qName.LocalPart, arity);
            if (staticContext.XPathVersion < 40 && fn is Concat31 && arity < 2)
            {
                // concat() is treated specially before 4.0.
                return null;
            }
            fn.RetainedStaticContext = rsc;
            return fn;
        }
        return null;
    }


    /// <summary>Makes a function of this set.</summary>
    /// <param name="name">The local name.</param>
    /// <param name="arity">The number of arguments.</param>
    /// <exception cref="XPathException">XPST0017: there's no such function, or not with that arity.</exception>
    /// <exception cref="NotSupportedException">The function isn't ported yet.</exception>
    public SystemFunction MakeFunction(string name, int arity)
    {
        var entry = GetFunctionDetails(name, arity);
        if (entry is null)
        {
            var diagName = ReferenceEquals(Namespace, NamespaceUri.Fn)
                ? "System function " + name
                : "Function Q{" + Namespace + "}" + name;
            if (GetFunctionDetails(name, -1) is null)
            {
                throw new XPathException(diagName + "() does not exist or is not available in this environment")
                    .WithErrorCode("XPST0017").AsStaticError();
            }
            throw new XPathException(diagName + "() cannot be called with " + PluralArguments(arity))
                .WithErrorCode("XPST0017").AsStaticError();
        }
        entry.EnsurePopulated();
        var f = entry.ImplementationFactory!();
        f.Details = entry;
        f.SetArity(arity);
        return f;
    }

    private static string PluralArguments(int num) => num switch
    {
        0 => "zero arguments",
        1 => "one argument",
        _ => num + " arguments",
    };

    /// <inheritdoc/>
    public bool IsAvailable(SymbolicName.F symbolicName, int languageLevel)
    {
        if (symbolicName is null)
        {
            throw new ArgumentNullException(nameof(symbolicName));
        }
        var qn = symbolicName.ComponentName;
        if (!qn.HasUri(Namespace))
        {
            return false;
        }
        var entry = GetFunctionDetails(qn.LocalPart, symbolicName.Arity);
        if (entry is null)
        {
            return false;
        }
        return languageLevel >= 40 || qn.LocalPart != "concat" || symbolicName.Arity >= 2;
    }

    /// <inheritdoc/>
    public IFunctionLibrary Copy() => this;

    /// <summary>Registers a function with one arity.</summary>
    /// <param name="name">The local name.</param>
    /// <param name="arity">The arity.</param>
    /// <param name="populator">Fills in the function's details when it's first used.</param>
    protected Entry Register(string name, int arity, Func<Entry, Entry> populator)
    {
        var e = new Entry(new StructuredQName(ConventionalPrefix, Namespace, name), this)
        {
            MinArity = arity,
            MaxArity = arity,
            Populator = populator,
        };
        _functionTable[name + "#" + arity] = e;
        return e;
    }

    /// <summary>Registers a function with a range of arities, the extra arguments having defaults.</summary>
    /// <param name="name">The local name.</param>
    /// <param name="minArity">The least arity.</param>
    /// <param name="maxArity">The greatest arity.</param>
    /// <param name="populator">Fills in the function's details when it's first used.</param>
    protected Entry Register(string name, int minArity, int maxArity, Func<Entry, Entry> populator)
    {
        var e = new Entry(new StructuredQName(ConventionalPrefix, Namespace, name), this)
        {
            MinArity = minArity,
            MaxArity = maxArity,
            Populator = populator,
        };
        for (var a = minArity; a <= maxArity; a++)
        {
            _functionTable[name + "#" + a] = e;
        }
        return e;
    }

    /// <summary>Registers a function that takes any number of arguments from <paramref name="arity"/> - 1.</summary>
    /// <param name="name">The local name.</param>
    /// <param name="arity">The arity it's registered with.</param>
    /// <param name="populator">Fills in the function's details when it's first used.</param>
    protected Entry RegisterVariadic(string name, int arity, Func<Entry, Entry> populator)
    {
        var e = Register(name, arity, populator);
        _sequenceVariadicFunctions[name] = arity - 1;
        return e;
    }

    /// <summary>The namespace of the functions.</summary>
    public virtual NamespaceUri Namespace => NamespaceUri.Fn;

    /// <summary>The usual prefix for the namespace.</summary>
    public virtual string ConventionalPrefix => "fn";

    /// <summary>A function's signature, properties and implementation.</summary>
    public sealed class Entry : IFunctionDefinition
    {
        private readonly object _lock = new();

        internal Entry(StructuredQName name, BuiltInFunctionSet functionSet)
        {
            Name = name;
            FunctionSet = functionSet;
        }

        /// <summary>The function's name.</summary>
        public StructuredQName Name { get; }

        /// <summary>Makes an instance of the class that implements the function.</summary>
        public Func<SystemFunction>? ImplementationFactory { get; private set; }

        /// <summary>Fills in the details the first time the function is used.</summary>
        public Func<Entry, Entry>? Populator { get; internal set; }

        /// <summary>The function set.</summary>
        public BuiltInFunctionSet FunctionSet { get; }

        /// <summary>The greatest arity.</summary>
        public int MaxArity { get; internal set; }

        /// <summary>The least arity.</summary>
        public int MinArity { get; internal set; }

        /// <summary>The item type of the result.</summary>
        public IItemType? ItemType { get; private set; }

        /// <summary>The cardinality of the result.</summary>
        public int Cardinality { get; private set; }

        /// <summary>How the function uses each argument.</summary>
        public OperandUsage[] Usage { get; private set; } = [];

        /// <summary>The parameter names.</summary>
        public string[] ParamNames { get; private set; } = [];

        /// <summary>The required type of each argument.</summary>
        public SequenceType?[] ParamTypes { get; private set; } = [];

        /// <summary>For each argument, the function's result when it's empty, or null if that isn't fixed.</summary>
        public ISequence?[] ResultIfEmpty { get; private set; } = [];

        private Dictionary<int, Func<Expression?>>? _defaultValueExpressions;

        /// <summary>The options a function's options map may have, or null (Java <c>optionDetails</c>).</summary>
        public OptionsParameter? OptionDetails { get; private set; }

        /// <summary>Sets the options a function's options map may have.</summary>
        /// <param name="details">The options.</param>
        /// <returns>This entry.</returns>
        public Entry SetOptionDetails(OptionsParameter details)
        {
            OptionDetails = details;
            return this;
        }

        /// <summary>The function's properties: <see cref="AsArg0"/>, <see cref="Late"/> and so on.</summary>
        public int Properties { get; private set; }

        /// <summary>Fills in the details, if they haven't been yet.</summary>
        public void EnsurePopulated()
        {
            lock (_lock)
            {
                if (ImplementationFactory is null)
                {
                    Populator!(this);
                }
            }
        }

        /// <summary>Sets the implementation, the result type and the properties.</summary>
        /// <param name="functionFactory">Makes an instance of the implementing class.</param>
        /// <param name="itemType">The item type of the result.</param>
        /// <param name="cardinality">The cardinality of the result.</param>
        /// <param name="properties">The properties.</param>
        public Entry Populate(Func<SystemFunction> functionFactory, IItemType itemType, int cardinality, int properties)
        {
            ImplementationFactory = functionFactory;
            ItemType = itemType;
            Cardinality = cardinality;
            Properties = properties;
            var n = MaxArity == -1 ? 1 : MaxArity;
            ParamTypes = new SequenceType?[n];
            ResultIfEmpty = new ISequence?[n];
            Usage = new OperandUsage[n];
            if ((properties & Seqv) != 0)
            {
                FunctionSet._sequenceVariadicFunctions[Name.LocalPart] = MaxArity - 1;
            }
            var ns = Name.NamespaceUri;
            IReadOnlyDictionary<string, string> paramNameMap;
            if (ReferenceEquals(ns, NamespaceUri.Fn))
            {
                paramNameMap = ParamKeywords.FnParamNames;
            }
            else if (ReferenceEquals(ns, NamespaceUri.MapFunctions))
            {
                paramNameMap = ParamKeywords.MapParamNames;
            }
            else if (ReferenceEquals(ns, NamespaceUri.ArrayFunctions))
            {
                paramNameMap = ParamKeywords.ArrayParamNames;
            }
            else if (ReferenceEquals(ns, NamespaceUri.Math))
            {
                paramNameMap = ParamKeywords.MathParamNames;
            }
            else
            {
                paramNameMap = new Dictionary<string, string>();
            }
            if (!paramNameMap.TryGetValue(Name.LocalPart, out var keywords) &&
                !paramNameMap.TryGetValue(Name.LocalPart + "#" + MaxArity, out keywords))
            {
                keywords = "a|b|c|d|e|f";
            }
            ParamNames = keywords.Split('|');
            return this;
        }

        /// <summary>Sets the type of an argument, how it's used, and the function's result when it's empty.</summary>
        /// <param name="a">The argument's position (from 0).</param>
        /// <param name="type">Its item type.</param>
        /// <param name="options">Its cardinality, with <see cref="Ins"/>, <see cref="Abs"/>, <see cref="Tra"/> or <see cref="Nav"/>.</param>
        /// <param name="resultIfEmpty">The function's result when the argument is empty, or null if it isn't fixed.</param>
        public Entry Arg(int a, IItemType type, int options, ISequence? resultIfEmpty)
        {
            var cardinality = options & StaticProperty.CardinalityMask;
            var usage = OperandUsage.Navigation;
            if ((options & Abs) != 0)
            {
                usage = OperandUsage.Absorption;
            }
            else if ((options & Tra) != 0)
            {
                usage = OperandUsage.Transmission;
            }
            else if ((options & Ins) != 0)
            {
                usage = OperandUsage.Inspection;
            }
            else if (type is IPlainType)
            {
                usage = OperandUsage.Absorption;
            }
            if (a < ParamTypes.Length)
            {
                ParamTypes[a] = SequenceType.MakeSequenceType(type, cardinality);
                ResultIfEmpty[a] = resultIfEmpty;
                Usage[a] = usage;
            }
            else
            {
                Console.Error.WriteLine("Internal Saxon error: Can't set argument " + a + " of " + Name);
            }
            return this;
        }

        /// <summary>Sets an argument, with an expression giving its value when it isn't supplied.</summary>
        /// <param name="a">The argument's position (from 0).</param>
        /// <param name="type">Its item type.</param>
        /// <param name="options">Its cardinality and usage, as for <see cref="Arg(int, IItemType, int, ISequence?)"/>.</param>
        /// <param name="resultIfEmpty">The function's result when the argument is empty, or null.</param>
        /// <param name="defaultExpr">Makes the expression for the argument's default value.</param>
        public Entry Arg(int a, IItemType type, int options, ISequence? resultIfEmpty, Func<Expression?> defaultExpr)
        {
            Arg(a, type, options, resultIfEmpty);
            _defaultValueExpressions ??= new Dictionary<int, Func<Expression?>>(NumberOfParameters);
            _defaultValueExpressions[a] = defaultExpr;
            return this;
        }

        /// <inheritdoc/>
        public StructuredQName FunctionName => Name;

        /// <inheritdoc/>
        public int NumberOfParameters => MaxArity;

        /// <inheritdoc/>
        public int MinimumArity => MinArity;

        /// <inheritdoc/>
        public StructuredQName GetParameterName(int i) => new("", "", ParamNames[i]);

        /// <inheritdoc/>
        public Func<Expression?>? GetDefaultValueExpression(int i) =>
            _defaultValueExpressions is not null && _defaultValueExpressions.TryGetValue(i, out var f) ? f : null;

        /// <inheritdoc/>
        public int GetPositionOfParameter(StructuredQName name)
        {
            if (name is null)
            {
                throw new ArgumentNullException(nameof(name));
            }
            for (var i = 0; i < MaxArity; i++)
            {
                if (ParamNames[i] == name.LocalPart)
                {
                    return i;
                }
            }
            return -1;
        }
    }
}
