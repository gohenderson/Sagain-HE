// Ported from net/sf/saxon/expr/Expression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Runtime.CompilerServices;
using System.Text;
using Sagain.Api;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// An expression: a node in the tree a query, stylesheet or XPath expression is compiled to.
/// </summary>
/// <remarks>
/// <para>
/// An expression has operands (its children, <see cref="Operands"/>), static properties
/// computed on demand (cardinality, dependencies and special properties), and a static type.
/// It is type-checked and optimized by a visitor after parsing, and evaluated either directly
/// (<see cref="Iterate"/>, <see cref="EvaluateItem"/>, <see cref="EffectiveBooleanValue"/>) or,
/// as Saxon 13 does for most evaluation, through the functions its <see cref="Elaborator"/>
/// makes.
/// </para>
/// <para>
/// Not ported: streaming and XQuery Update (Saxon-EE). The Java's <c>getStaticBaseURI()</c> is
/// <see cref="StaticBaseUriString"/>.
/// </para>
/// <para>
/// As in the Java, <see cref="GetHashCode"/> is computed once by <see cref="ComputeHashCode"/>
/// and kept; subclasses that compare structurally override <see cref="Equals(object)"/> and
/// <see cref="ComputeHashCode"/>.
/// </para>
/// </remarks>
internal abstract class Expression : IIdentityComparable, IExportAgent, Trace.ITraceable
{
#pragma warning disable CS1591 // The bits of GetImplementationMethod(), as their names say.
    public const int EvaluateMethod = 1;
    public const int IterateMethod = 2;
    public const int ProcessMethod = 4;
    public const int WatchMethod = 8;
    public const int ItemFeedMethod = 16;
    public const int EffectiveBooleanValueMethod = 32;
    public const int UpdateMethod = 64;
#pragma warning restore CS1591

    /// <summary>The largest cost <see cref="Cost"/> adds up to.</summary>
    public const double MaxCost = 1e9;

    /// <summary>The largest string length (Java <c>MAX_STRING_LENGTH</c>).</summary>
    public static readonly IntegerValue MaxStringLength = Int64Value.MakeIntegerValue(int.MaxValue);

    /// <summary>The largest sequence length (Java <c>MAX_SEQUENCE_LENGTH</c>).</summary>
    public static readonly IntegerValue MaxSequenceLength = Int64Value.MakeIntegerValue(int.MaxValue);

    private readonly object _elaboratorLock = new();

    private int _staticProperties = -1;

    private ILocation _location = Loc.None;
    private RetainedStaticContext? _retainedStaticContext;
    private int[]? _slotsUsed;
    private Dictionary<string, object>? _extraProperties;
    private double _cost = -1;
    private int _cachedHashCode = -1;
    private Elaborator? _elaborator;

    /// <summary>The name of the kind of expression, for diagnostics (the class name, unless overridden).</summary>
    public virtual string ExpressionName => GetType().Name;

    /// <summary>The operands: the links to the child expressions. None, unless overridden.</summary>
    public virtual IEnumerable<Operand> Operands() => [];

    /// <summary>
    /// The operands, checking (and repairing) the children's parent pointers and static
    /// contexts on the way.
    /// </summary>
    public IEnumerable<Operand> CheckedOperands()
    {
        var ops = Operands();
        foreach (var o in ops)
        {
            var child = o.ChildExpression;
            var badOperand = !ReferenceEquals(o.ParentExpression, this);
            var badExpression = !ReferenceEquals(child.ParentExpression, this);
            if (badOperand || badExpression)
            {
                throw new InvalidOperationException("*** Bad parent pointer found in " +
                                                    (badOperand ? "operand " : "expression ") +
                                                    child.ToShortString() +
                                                    " at " + child.Location.SystemId + "#" + child.Location.LineNumber + " ***");
            }
            if (child._retainedStaticContext is null)
            {
                child.SetRetainedStaticContext(RetainedStaticContext);
            }
        }
        return ops;
    }

    /// <summary>A list of operands (Java <c>operandList</c>).</summary>
    /// <param name="a">The operands.</param>
    protected static IList<Operand> OperandList(params Operand[] a) => a;

    /// <summary>A list of the operands that aren't null (Java <c>operandSparseList</c>).</summary>
    /// <param name="a">The operands, some of them null.</param>
    protected static IList<Operand> OperandSparseList(params Operand?[] a)
    {
        var operanda = new List<Operand>();
        foreach (var o in a)
        {
            if (o is not null)
            {
                operanda.Add(o);
            }
        }
        return operanda;
    }

    /// <summary>The parent expression, or null at the root.</summary>
    public Expression? ParentExpression { get; set; }

    /// <summary>Checks the parent pointers in this subtree, throwing if one is wrong.</summary>
    /// <exception cref="InvalidOperationException">A parent pointer is wrong.</exception>
    public Expression VerifyParentPointers()
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        foreach (var o in Operands())
        {
            var parent = o.ChildExpression.ParentExpression;
            if (!ReferenceEquals(parent, this))
            {
                throw new InvalidOperationException("Invalid parent pointer in " + parent?.ToShortString() +
                                                    " subexpression " + o.ChildExpression.ToShortString());
            }
            if (!ReferenceEquals(o.ParentExpression, this))
            {
                throw new InvalidOperationException("Invalid parent pointer in operand object " + parent.ToShortString() +
                                                    " subexpression " + o.ChildExpression.ToShortString());
            }
            o.ChildExpression.VerifyParentPointers();
        }
        return this;
    }

    /// <summary>Sets every child's parent pointer, all the way down.</summary>
    public void RestoreParentPointers()
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        foreach (var o in Operands())
        {
            var child = o.ChildExpression;
            child.ParentExpression = this;
            child.RestoreParentPointers();
        }
    }

    /// <summary>
    /// Which evaluation methods the expression implements natively: a combination of
    /// <see cref="EvaluateMethod"/>, <see cref="IterateMethod"/> and <see cref="ProcessMethod"/>.
    /// </summary>
    public abstract int GetImplementationMethod();

    /// <summary>Whether the expression does its own static type checking (<see cref="StaticTypeCheck"/>).</summary>
    public virtual bool ImplementsStaticTypeCheck => false;

    /// <summary>Whether the expression binds a variable.</summary>
    /// <param name="binding">The variable.</param>
    public virtual bool HasVariableBinding(IBinding binding) => false;

    /// <summary>Whether the expression can be lifted out of a loop.</summary>
    /// <param name="forStreaming">Whether for streaming.</param>
    public virtual bool IsLiftable(bool forStreaming)
    {
        var p = SpecialProperties;
        var d = Dependencies;
        return (p & StaticProperty.NoNodesNewlyCreated) != 0 && (p & StaticProperty.HasSideEffects) == 0
            && (d & StaticProperty.DependsOnAssignableGlobals) == 0
            && (d & StaticProperty.DependsOnPosition) == 0 // bug 3758
            && (d & StaticProperty.DependsOnLast) == 0;
    }

    /// <summary>Whether the expression can be evaluated lazily (it doesn't depend on position, last, or the XSLT context).</summary>
    public virtual bool SupportsLazyEvaluation() =>
        (Dependencies &
         (StaticProperty.DependsOnPosition |
          StaticProperty.DependsOnLast |
          StaticProperty.DependsOnCurrentItem |
          StaticProperty.DependsOnCurrentGroup |
          StaticProperty.DependsOnRegexGroup)) == 0;

    /// <summary>Whether the expression is evaluated in several threads.</summary>
    /// <param name="config">The configuration.</param>
    public virtual bool IsMultiThreaded(Configuration config) => false;

    /// <summary>
    /// The expression that sets what this one depends on (the focus or the context document),
    /// or null if it depends on neither: an expression can't be moved out of it.
    /// </summary>
    public virtual Expression? ScopingExpression
    {
        get
        {
            var d = IntrinsicDependencies & StaticProperty.DependsOnFocus;
            if (d == 0)
            {
                return null;
            }
            return d == StaticProperty.DependsOnContextDocument
                ? ExpressionTool.GetContextDocumentSettingContainer(this)
                : ExpressionTool.GetFocusSettingContainer(this);
        }
    }

    /// <summary>Whether common subexpressions may be extracted from this expression.</summary>
    public virtual bool AllowExtractingCommonSubexpressions => true;

    /// <summary>Simplifies the expression (and its children), returning the result.</summary>
    /// <exception cref="XPathException">A static error.</exception>
    public virtual Expression Simplify()
    {
        SimplifyChildren();
        return this;
    }

    /// <summary>Simplifies each child, replacing it with the result.</summary>
    protected void SimplifyChildren()
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep, Location);
        foreach (var o in Operands())
        {
            if (o is not null)
            {
                o.ChildExpression = o.ChildExpression.Simplify();
            }
        }
    }

    /// <summary>
    /// Sets the retained static context, and on any child that hasn't one. Null is ignored.
    /// </summary>
    /// <param name="rsc">The retained static context.</param>
    public virtual void SetRetainedStaticContext(RetainedStaticContext? rsc)
    {
        if (rsc is not null)
        {
            _retainedStaticContext = rsc;
            foreach (var o in Operands())
            {
                var child = o?.ChildExpressionOrNull;
                if (child is not null && child._retainedStaticContext is null)
                {
                    child.SetRetainedStaticContext(rsc);
                }
            }
        }
    }

    /// <summary>
    /// Sets the retained static context here and all the way down, except below an expression
    /// that has its own.
    /// </summary>
    /// <param name="rsc">The retained static context.</param>
    public void SetRetainedStaticContextThoroughly(RetainedStaticContext? rsc)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep, Location);
        if (rsc is not null)
        {
            _retainedStaticContext = rsc;
            foreach (var o in Operands())
            {
                var child = o?.ChildExpression;
                if (child is null)
                {
                    continue;
                }
                if (child.LocalRetainedStaticContext is null)
                {
                    child.SetRetainedStaticContextThoroughly(rsc);
                }
                else
                {
                    rsc = child.LocalRetainedStaticContext;
                    foreach (var p in child.Operands())
                    {
                        p.ChildExpression?.SetRetainedStaticContextThoroughly(rsc);
                    }
                }
            }
        }
    }

    /// <summary>Sets the retained static context on this expression only. Null is ignored.</summary>
    /// <param name="rsc">The retained static context.</param>
    public void SetRetainedStaticContextLocally(RetainedStaticContext? rsc)
    {
        if (rsc is not null)
        {
            _retainedStaticContext = rsc;
        }
    }

    /// <summary>The retained static context: this expression's own, or else its parent's.</summary>
    /// <exception cref="InvalidOperationException">Neither this expression nor its ancestors have one.</exception>
    public RetainedStaticContext RetainedStaticContext
    {
        get
        {
            if (_retainedStaticContext is null)
            {
                _retainedStaticContext = ParentExpression?.RetainedStaticContext
                                        ?? throw new InvalidOperationException("No retained static context at " + ToShortString());
            }
            return _retainedStaticContext;
        }
    }

    /// <summary>This expression's own retained static context, or null.</summary>
    public RetainedStaticContext? LocalRetainedStaticContext => _retainedStaticContext;

    /// <summary>The static base URI, as a string, or null.</summary>
    public string? StaticBaseUriString => RetainedStaticContext.StaticBaseUriString;

    /// <summary>
    /// Type-checks the expression (after its children), returning the expression to use
    /// instead, which may be this one.
    /// </summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    /// <exception cref="XPathException">A static error.</exception>
    public virtual Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        TypeCheckChildren(visitor, contextInfo);
        return this;
    }

    /// <summary>Type-checks each child, replacing it with the result.</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    protected void TypeCheckChildren(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        foreach (var o in Operands())
        {
            o.TypeCheck(visitor, contextInfo);
        }
    }

    /// <summary>
    /// Checks the expression against a required type itself, for expressions where
    /// <see cref="ImplementsStaticTypeCheck"/> is true.
    /// </summary>
    /// <param name="req">The required type.</param>
    /// <param name="backwardsCompatible">Whether XPath 1.0 compatibility mode is on.</param>
    /// <param name="roleSupplier">Describes the expression's role, for error messages.</param>
    /// <param name="visitor">The expression visitor.</param>
    /// <exception cref="XPathException">A static type error.</exception>
    public virtual Expression StaticTypeCheck(SequenceType req, bool backwardsCompatible,
                                              Func<RoleDiagnostic> roleSupplier, ExpressionVisitor visitor) =>
        throw new NotSupportedException("staticTypeCheck");

    /// <summary>
    /// Optimizes the expression (after its children), returning the expression to use
    /// instead, which may be this one.
    /// </summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    /// <exception cref="XPathException">A static error.</exception>
    public virtual Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        if (visitor.IncrementAndTestDepth())
        {
            OptimizeChildren(visitor, contextInfo);
            visitor.DecrementDepth();
        }
        return this;
    }

    /// <summary>Optimizes each child, replacing it with the result.</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    protected void OptimizeChildren(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        foreach (var o in Operands())
        {
            o.Optimize(visitor, contextInfo);
        }
    }

    /// <summary>A rough cost of evaluating the expression, this one's and its children's (capped at <see cref="MaxCost"/>).</summary>
    public virtual double Cost
    {
        get
        {
            if (_cost < 0)
            {
                double i = NetCost;
                foreach (var o in Operands())
                {
                    i += o.ChildExpression.Cost;
                    if (i > MaxCost)
                    {
                        break;
                    }
                }
                _cost = i;
            }
            return _cost;
        }
    }

    /// <summary>The cost of this expression alone, without its children.</summary>
    public virtual int NetCost => 1;

    /// <summary>
    /// The expression to use when the order of the result doesn't matter (this one, unless
    /// overridden).
    /// </summary>
    /// <param name="retainAllNodes">Whether duplicate nodes must be kept.</param>
    /// <param name="forStreaming">Whether for streaming.</param>
    public virtual Expression Unordered(bool retainAllNodes, bool forStreaming) => this;

    /// <summary>The special properties (<see cref="StaticProperty.SpecialPropertyMask"/>).</summary>
    public int SpecialProperties
    {
        get
        {
            if (_staticProperties == -1)
            {
                ComputeStaticProperties();
            }
            return _staticProperties & StaticProperty.SpecialPropertyMask;
        }
    }

    /// <summary>Whether the expression has a special property.</summary>
    /// <param name="property">The property bit.</param>
    public bool HasSpecialProperty(int property) => (SpecialProperties & property) != 0;

    /// <summary>The static cardinality (<see cref="StaticProperty.CardinalityMask"/>).</summary>
    public virtual int Cardinality
    {
        get
        {
            if (_staticProperties == -1)
            {
                ComputeStaticProperties();
            }
            return _staticProperties & StaticProperty.CardinalityMask;
        }
    }

    /// <summary>The static item type of the result.</summary>
    public abstract IItemType ItemType { get; }

    /// <summary>The static type: <see cref="ItemType"/> with <see cref="Cardinality"/>.</summary>
    public virtual SequenceType StaticType => SequenceType.MakeSequenceType(ItemType, Cardinality);

    /// <summary>The static type as a <see cref="UType"/>, given the context item's.</summary>
    /// <param name="contextItemType">The context item's type.</param>
    public virtual UType GetStaticUType(UType contextItemType) => UType.Any;

    /// <summary>The dependencies (<see cref="StaticProperty.DependencyMask"/>).</summary>
    public virtual int Dependencies
    {
        get
        {
            if (_staticProperties == -1)
            {
                ComputeStaticProperties();
            }
            return _staticProperties & StaticProperty.DependencyMask;
        }
    }

    /// <summary>Tells the expression its result will be flattened (as by <c>xsl:value-of</c>).</summary>
    /// <param name="flattened">Whether it will be.</param>
    public virtual void SetFlattened(bool flattened)
    {
    }

    /// <summary>Tells the expression its result will be filtered.</summary>
    /// <param name="filtered">Whether it will be.</param>
    public virtual void SetFiltered(bool filtered)
    {
    }

    /// <summary>Evaluates the expression as one item, or null for an empty sequence.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">A dynamic error.</exception>
    public virtual IItem? EvaluateItem(IXPathContext context) => Iterate(context).Next();

    /// <summary>
    /// Evaluates the expression as a sequence. This default suits expressions with at most
    /// one item; others override it.
    /// </summary>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">A dynamic error.</exception>
    public virtual ISequenceIterator Iterate(IXPathContext context)
    {
        var value = EvaluateItem(context);
        return SequenceTool.ItemOrEmpty(value).Iterate();
    }

    /// <summary>The effective boolean value of the expression.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">A dynamic error, or a value with no effective boolean value.</exception>
    public virtual bool EffectiveBooleanValue(IXPathContext context)
    {
        try
        {
            return ExpressionTool.EffectiveBooleanValue(Iterate(context));
        }
        catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithFailingExpression(this).MaybeWithContext(context)))
        {
            throw;
        }
    }

    /// <summary>
    /// Evaluates an expression known to return one string, untyped atomic or URI, or nothing
    /// (which gives a zero-length string).
    /// </summary>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">A dynamic error.</exception>
    public virtual UnicodeString EvaluateAsString(IXPathContext context)
    {
        var o = EvaluateItem(context);
        return o is null ? EmptyUnicodeString.Instance : o.UnicodeStringValue;
    }

    /// <summary>The expression as text: its name, with its operands in parentheses.</summary>
    public override string ToString()
    {
        var buff = new StringBuilder(64);
        buff.Append(ExpressionName);
        var first = true;
        foreach (var o in Operands())
        {
            buff.Append(first ? "(" : ", ");
            buff.Append(o.ChildExpression);
            first = false;
        }
        if (!first)
        {
            buff.Append(')');
        }
        return buff.ToString();
    }

    /// <summary>A short description, for diagnostics.</summary>
    public virtual string ToShortString() => ExpressionName;

    /// <summary>Writes the expression tree to an expression presenter, as XML.</summary>
    /// <param name="output">The presenter.</param>
    /// <exception cref="XPathException">The export fails, for example because an expression
    /// won't work in the target environment.</exception>
    public abstract void Export(Trace.ExpressionPresenter output);

    /// <summary>Writes the expression tree to a logger, as XML (what <c>explain</c> shows).</summary>
    /// <param name="output">The logger.</param>
    public void Explain(Lib.Logger output)
    {
        var ep = new Trace.ExpressionPresenter(Configuration, output);
        ep.Options = new Trace.ExpressionPresenter.ExportOptions { Explaining = true };
        try
        {
            Export(ep);
        }
        catch (XPathException e)
        {
            ep.StartElement("failure");
            ep.EmitAttribute("message", e.Message);
            ep.EndElement();
        }
        ep.Close();
    }

    /// <summary>
    /// Makes this expression the parent of a child: sets the child's parent pointer, shares
    /// static context and location as needed, and forgets this expression's static properties.
    /// </summary>
    /// <param name="child">The child, or null.</param>
    public void AdoptChildExpression(Expression? child)
    {
        if (child is null)
        {
            return;
        }
        child.ParentExpression = this;
        child._retainedStaticContext ??= _retainedStaticContext;
        if (ReferenceEquals(Location, Loc.None))
        {
            ExpressionTool.CopyLocationInfo(child, this);
        }
        else if (ReferenceEquals(child.Location, Loc.None))
        {
            ExpressionTool.CopyLocationInfo(this, child);
        }
        ResetLocalStaticProperties();
    }

    /// <summary>Sets the location.</summary>
    /// <param name="id">The location.</param>
    public void SetLocation(ILocation? id) => _location = id ?? Loc.None;

    /// <summary>This expression, with its location set.</summary>
    /// <param name="id">The location.</param>
    public Expression WithLocation(ILocation? id)
    {
        SetLocation(id);
        return this;
    }

    /// <summary>
    /// The location: this expression's own, or else the nearest ancestor's (looking up to ten
    /// levels).
    /// </summary>
    public ILocation Location
    {
        get
        {
            var limit = 0;
            var exp = this;
            while (limit < 10)
            {
                if (ReferenceEquals(exp._location, Loc.None) && exp.ParentExpression is not null)
                {
                    exp = exp.ParentExpression;
                    limit++;
                }
                else
                {
                    break;
                }
            }
            return exp._location;
        }
    }

    /// <summary>The configuration, from the retained static context.</summary>
    public virtual Configuration Configuration => RetainedStaticContext.Configuration;

    /// <summary>The package data, from the retained static context.</summary>
    public PackageData PackageData => RetainedStaticContext.PackageData;

    /// <summary>Whether this is an XSLT instruction.</summary>
    public virtual bool IsInstruction => false;

    /// <summary>Computes the static properties: dependencies, cardinality and special properties.</summary>
    public void ComputeStaticProperties()
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        _staticProperties = ComputeDependencies() | ComputeCardinality() | ComputeSpecialProperties();
    }

    /// <summary>Forgets the static properties (and hash code), so they are computed again.</summary>
    public virtual void ResetLocalStaticProperties()
    {
        _staticProperties = -1;
        _cachedHashCode = -1;
    }

    /// <summary>Whether the static properties have been computed.</summary>
    public bool IsStaticPropertiesKnown => _staticProperties != -1;

    /// <summary>The combined static properties as stored, or -1 if not computed yet.</summary>
    protected int StoredStaticProperties
    {
        get => _staticProperties;
        set => _staticProperties = value;
    }

    /// <summary>Computes the cardinality (Java <c>computeCardinality</c>; a Java subclass that overrides <c>getCardinality</c> instead overrides this here).</summary>
    protected abstract int ComputeCardinality();

    /// <summary>Computes the special properties (none, unless overridden).</summary>
    protected virtual int ComputeSpecialProperties() => 0;

    /// <summary>
    /// Computes the dependencies: this expression's own, and its children's (without the
    /// focus, for children evaluated with a new focus) (Java <c>computeDependencies</c>; a Java
    /// subclass that overrides <c>getDependencies</c> instead overrides this here).
    /// </summary>
    public virtual int ComputeDependencies()
    {
        var dependencies = IntrinsicDependencies;
        foreach (var o in Operands())
        {
            if (o.HasSameFocus)
            {
                dependencies |= o.ChildExpression.Dependencies;
            }
            else
            {
                dependencies |= o.ChildExpression.Dependencies & ~StaticProperty.DependsOnFocus;
            }
        }
        return dependencies;
    }

    /// <summary>The dependencies of this expression itself, not counting its children.</summary>
    public virtual int IntrinsicDependencies => 0;

    /// <summary>Adds a static property.</summary>
    /// <param name="prop">The property bit.</param>
    public void SetStaticProperty(int prop)
    {
        if (_staticProperties == -1)
        {
            ComputeStaticProperties();
        }
        _staticProperties |= prop;
    }

    /// <summary>Whether this is an XQuery updating expression (if any child is).</summary>
    public virtual bool IsUpdatingExpression
    {
        get
        {
            foreach (var o in Operands())
            {
                if (o.ChildExpression.IsUpdatingExpression)
                {
                    return true;
                }
            }
            return false;
        }
    }

    /// <summary>Whether the expression is vacuous (returns nothing, or always fails).</summary>
    public virtual bool IsVacuousExpression => false;

    /// <summary>Whether the expression is a call on a system function of the given class.</summary>
    /// <typeparam name="T">The class of system function.</typeparam>
    public virtual bool IsCallOn<T>() where T : Functions.SystemFunction => false;

    /// <summary>
    /// Converts the expression, parsed from the text of an XSLT pattern, to a pattern. This
    /// default makes a pattern that matches the nodes the expression selects, when it selects
    /// nodes and doesn't depend on the focus (other than the context document), or is a
    /// variable reference, <c>key()</c> or <c>id()</c>.
    /// </summary>
    /// <param name="config">The configuration.</param>
    /// <param name="firstInPath">Whether the expression is the first step of a path.</param>
    /// <returns>The pattern.</returns>
    /// <exception cref="XPathException">The expression can't be a pattern.</exception>
    public virtual Pattern.MatchPattern ToPattern(Configuration config, bool firstInPath)
    {
        var type = ItemType;
        if ((Dependencies & StaticProperty.DependsOnNonDocumentFocus) == 0 &&
            (type is Type.GNode.XNodeType || this is VariableReference))
        {
            return new Pattern.NodeSetPattern(this);
        }
        if (IsCallOn<Functions.KeyFn>() || IsCallOn<Functions.SuperId>())
        {
            return new Pattern.NodeSetPattern(this);
        }
        throw new XPathException("Cannot convert the expression {" + this + "} to a pattern");
    }

    /// <summary>A deep copy of the expression.</summary>
    /// <param name="rebindings">Variables to rebind in the copy.</param>
    public abstract Expression Copy(RebindingMap rebindings);

    /// <summary>The slot numbers of the local variables the expression uses, in order.</summary>
    public int[] GetSlotsUsed()
    {
        lock (_elaboratorLock)
        {
            if (_slotsUsed is not null)
            {
                return _slotsUsed;
            }
            var slots = new SortedSet<int>();
            GatherSlotsUsed(this, slots);
            _slotsUsed = [.. slots];
            return _slotsUsed;
        }
    }

    private static void GatherSlotsUsed(Expression exp, SortedSet<int> slots)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        if (exp is LocalVariableReference lvr)
        {
            slots.Add(lvr.SlotNumber);
        }
        else if (exp is SuppliedParameterReference spr)
        {
            slots.Add(spr.SlotNumber);
        }
        else
        {
            foreach (var o in exp.Operands())
            {
                GatherSlotsUsed(o.ChildExpression, slots);
            }
        }
    }

    /// <summary>Throws a dynamic error from this expression.</summary>
    /// <param name="message">The message.</param>
    /// <param name="code">The error code.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">Always.</exception>
    protected void DynamicError(string message, string code, IXPathContext? context) =>
        throw new XPathException(message, code, Location)
            .WithXPathContext(context)
            .WithFailingExpression(this);

    /// <summary>Throws a type error from this expression.</summary>
    /// <param name="message">The message.</param>
    /// <param name="errorCode">The error code.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">Always.</exception>
    protected void TypeError(string message, string errorCode, IXPathContext? context) =>
        throw new XPathException(message, errorCode, Location)
            .AsTypeError()
            .WithXPathContext(context)
            .WithFailingExpression(this);

    /// <summary>The name used for the expression in traces.</summary>
    public virtual string TracingTag => ExpressionName;

    /// <summary>The name of the construct, for traces (a variable's name, say), or null.</summary>
    public virtual StructuredQName? ObjectName => null;

    /// <summary>Passes the properties of interest to a trace listener to <paramref name="consumer"/>;
    /// by default there are none.</summary>
    /// <param name="consumer">Takes each property's name and value.</param>
    public virtual void GatherProperties(Action<string, object?> consumer)
    {
    }

    /// <summary>A property for traces: "expression" gives the location; any other, null.</summary>
    /// <param name="name">The property's name.</param>
    public virtual object? GetProperty(string name) =>
        (name ?? throw new ArgumentNullException(nameof(name))) == "expression" ? Location : null;

    /// <summary>The names of the properties for traces.</summary>
    public virtual IEnumerable<string> GetProperties() => ["expression"];

    /// <summary>
    /// Whether the expression only selects nodes within the subtree of the context node.
    /// </summary>
    public virtual bool IsSubtreeExpression
    {
        get
        {
            if (!ExpressionTool.DependsOnFocus(this))
            {
                return true;
            }
            if ((IntrinsicDependencies & StaticProperty.DependsOnFocus) != 0)
            {
                return false;
            }
            foreach (var o in Operands())
            {
                if (!o.ChildExpression.IsSubtreeExpression)
                {
                    return false;
                }
            }
            return true;
        }
    }

    /// <summary>How the expression is to be evaluated, when the evaluator chooses.</summary>
    public int EvaluationMethod { get; set; }

    /// <summary>Whether two expressions are equal: the same object, or equal with the same hash code.</summary>
    /// <param name="other">The other expression.</param>
    public bool IsEqual(Expression other) =>
        ReferenceEquals(this, other) || (other is not null && GetHashCode() == other.GetHashCode() && Equals(other));

    /// <summary>
    /// Whether this is equal to another object: the same object, or an expression that
    /// <see cref="EqualsExpression"/> accepts.
    /// </summary>
    /// <param name="obj">The other object.</param>
    public sealed override bool Equals(object? obj) =>
        ReferenceEquals(this, obj) || (obj is Expression other && EqualsExpression(other));

    /// <summary>
    /// Whether this is structurally equal to another expression. False unless a subclass compares
    /// structurally (Java's subclasses override <c>equals()</c>; here they override this, so that
    /// <see cref="Equals(object)"/> and <see cref="GetHashCode"/> stay together in this class).
    /// </summary>
    /// <param name="other">The other expression.</param>
    protected virtual bool EqualsExpression(Expression other) => false;

    /// <summary>The hash code, computed once by <see cref="ComputeHashCode"/>.</summary>
    public sealed override int GetHashCode()
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep);
        if (_cachedHashCode == -1)
        {
            _cachedHashCode = ComputeHashCode();
        }
        return _cachedHashCode;
    }

    /// <summary>
    /// Whether two expressions' static contexts allow them to be treated as equal (they are
    /// the same, or neither expression depends on it).
    /// </summary>
    /// <param name="other">The other expression.</param>
    protected bool HasCompatibleStaticContext(Expression other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        var d1 = (IntrinsicDependencies & StaticProperty.DependsOnStaticContext) != 0;
        var d2 = (other.IntrinsicDependencies & StaticProperty.DependsOnStaticContext) != 0;
        if (d1 != d2)
        {
            return false;
        }
        return !d1 || RetainedStaticContext.Equals(other.RetainedStaticContext);
    }

    /// <summary>Computes the hash code (the object's identity, unless a subclass compares structurally).</summary>
    protected virtual int ComputeHashCode() => RuntimeHelpers.GetHashCode(this);

    /// <summary>Whether this is the same expression object.</summary>
    /// <param name="other">The other.</param>
    public bool IsIdentical(IIdentityComparable other) => ReferenceEquals(this, other);

    /// <summary>A hash code for identity comparison (of the location object).</summary>
    public int IdentityHashCode() => RuntimeHelpers.GetHashCode(Location);

    /// <summary>Sets an extra property (null removes it).</summary>
    /// <param name="name">The property's name.</param>
    /// <param name="value">Its value, or null.</param>
    public void SetExtraProperty(string name, object? value)
    {
        if (_extraProperties is null)
        {
            if (value is null)
            {
                return;
            }
            _extraProperties = new Dictionary<string, object>(4);
        }
        if (value is null)
        {
            _extraProperties.Remove(name);
        }
        else
        {
            _extraProperties[name] = value;
        }
    }

    /// <summary>An extra property, or null.</summary>
    /// <param name="name">The property's name.</param>
    public object? GetExtraProperty(string name) =>
        _extraProperties is not null && _extraProperties.TryGetValue(name, out var v) ? v : null;

    /// <summary>
    /// Tells an element constructor that its parent validates the content in the given mode, so
    /// that it needn't validate the element itself. Only element constructors, and expressions
    /// that pass it on, do anything.
    /// </summary>
    /// <param name="parentValidationMode">The parent's validation mode.</param>
    public virtual void SuppressValidation(int parentValidationMode)
    {
    }

    /// <summary>Writes a warning about this expression to the configuration's logger.</summary>
    /// <param name="message">The warning.</param>
    /// <param name="code">Its code, such as <c>SXWN9030</c>.</param>
    public void Warning(string message, string code) => LogWarning(Configuration, message, code, Location);

    /// <summary>Writes a warning to a configuration's logger, in the form <see cref="Warning"/> uses.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="message">The warning.</param>
    /// <param name="code">Its code.</param>
    /// <param name="loc">Where it applies.</param>
    internal static void LogWarning(Configuration config, string message, string code, Sagain.Api.ILocation loc) =>
        config.Logger.LogWarning("Warning " + code + " " + Lib.StandardDiagnostics.GetLocationMessageText(loc) + ": " + message);

    /// <summary>The elaborator for this expression (a <see cref="FallbackElaborator"/>, unless overridden).</summary>
    public virtual Elaborator GetElaborator() => new FallbackElaborator();

    /// <summary>
    /// The expression's elaborator, made once and then reused for every evaluation, in any
    /// thread.
    /// </summary>
    public Elaborator MakeElaborator()
    {
        StackGuard.Check(StackGuard.EvaluationTooDeep, SaxonErrorCode.SXLM0001, Location, null);
        lock (_elaboratorLock)
        {
            if (_elaborator is null)
            {
                var elab = GetElaborator();
                elab.Expression = this;
                _elaborator = elab;
            }
            return _elaborator;
        }
    }

    /// <summary>
    /// Evaluates the expression in push mode, writing its result to the outputter: by evaluating
    /// it as one item when it has an evaluation method and can't give more than one, otherwise by
    /// iterating over it.
    /// </summary>
    /// <param name="output">The outputter.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">A dynamic error.</exception>
    public virtual void Process(Event.IOutputter output, IXPathContext context)
    {
        var m = GetImplementationMethod();
        var hasEvaluateMethod = (m & EvaluateMethod) != 0;
        var hasIterateMethod = (m & IterateMethod) != 0;
        try
        {
            if (hasEvaluateMethod && (!hasIterateMethod || !Sagain.Value.Cardinality.AllowsMany(Cardinality)))
            {
                var item = EvaluateItem(context);
                if (item is not null)
                {
                    output.Append(item, Location, Event.ReceiverOption.AllNamespaces);
                }
            }
            else if (hasIterateMethod)
            {
                SequenceTool.Supply(Iterate(context), it => output.Append(it, Location, Event.ReceiverOption.AllNamespaces));
            }
            else
            {
                throw new InvalidOperationException("process() is not implemented in the subclass " + GetType());
            }
        }
        catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(Location).MaybeWithContext(context)))
        {
            throw;
        }
    }

    /// <summary>
    /// Processes a tail call returned by a push evaluator, and any tail call that returns, until
    /// there are none left.
    /// </summary>
    /// <param name="tc">The tail call, or null.</param>
    /// <exception cref="XPathException">A dynamic error in a call.</exception>
    public static void DispatchTailCall(Instruct.ITailCall? tc)
    {
        while (tc is not null)
        {
            tc = tc.ProcessLeavingTail();
        }
    }

    /// <summary>
    /// Marks the calls on user functions in a tail position of this expression as tail calls. For
    /// most expressions this does nothing.
    /// </summary>
    /// <param name="qName">The name of the function whose body this is.</param>
    /// <param name="arity">Its arity.</param>
    /// <returns>
    /// <see cref="UserFunctionCall.NotTailCall"/> if no tail call was found;
    /// <see cref="UserFunctionCall.ForeignTailCall"/> if a tail call on another function was found;
    /// <see cref="UserFunctionCall.SelfTailCall"/> if a tail call on the function itself was found.
    /// </returns>
    public virtual int MarkTailFunctionCalls(StructuredQName qName, int arity) => UserFunctionCall.NotTailCall;
}
