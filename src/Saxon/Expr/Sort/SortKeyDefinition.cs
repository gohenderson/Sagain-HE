// Ported from net/sf/saxon/expr/sort/SortKeyDefinition.java (Saxon-HE 13.1) (in part).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>
/// One sort key: the key expression and how to compare its values (order, collation, empty
/// values first or last). XQuery's <c>order by</c> makes these; so does XSLT's
/// <c>xsl:sort</c>, with its data types (<c>text</c> and <c>number</c>).
/// </summary>
internal class SortKeyDefinition : PseudoExpression
{
    private readonly int _specVersion;
    private Operand? _sortKey;
    private readonly Operand _order;
    private Operand? _dataTypeExpression;
    private readonly Operand _caseOrder;
    private readonly Operand _language;
    private Operand? _collationName;
    private Operand? _stable;

    /// <summary>A sort key with the defaults: ascending, default case order, no language.</summary>
    /// <param name="specVersion">The XPath version (31 or 40), which decides how values compare.</param>
    public SortKeyDefinition(int specVersion)
    {
        _order = new Operand(this, new StringLiteral("ascending"), OperandRole.SingleAtomic);
        _caseOrder = new Operand(this, new StringLiteral("#default"), OperandRole.SingleAtomic);
        _language = new Operand(this, new StringLiteral(StringValue.EmptyString), OperandRole.SingleAtomic);
        _specVersion = specVersion;
    }

    /// <inheritdoc/>
    public override bool IsLiftable(bool forStreaming) => false;

    /// <summary>Sets the key expression.</summary>
    /// <param name="exp">The expression.</param>
    /// <param name="setContext">Whether it is evaluated with each item as the context (XSLT), rather than in the outer focus (XQuery).</param>
    public void SetSortKey(Expression exp, bool setContext)
    {
        var opRole = setContext
            ? new OperandRole(OperandRole.HasSpecialFocusRules | OperandRole.HigherOrder, OperandUsage.Transmission, SequenceType.AnySequence)
            : OperandRole.AtomicSequence;
        _sortKey = new Operand(this, exp, opRole);
        IsSetContextForSortKey = setContext;
    }

    /// <summary>The key expression.</summary>
    public Expression SortKey => SortKeyOperand.ChildExpression;

    /// <summary>The operand holding the key expression.</summary>
    public Operand SortKeyOperand => _sortKey ?? throw new InvalidOperationException("The sort key has no expression");

    /// <summary>Whether the key is evaluated with each item as the context.</summary>
    public bool IsSetContextForSortKey { get; private set; }

    /// <summary>The order: "ascending" or "descending".</summary>
    public Expression Order
    {
        get => _order.ChildExpression;
        set => _order.ChildExpression = value;
    }

    /// <summary>The data type ("text" or "number"), or null.</summary>
    public Expression? DataTypeExpression
    {
        get => _dataTypeExpression?.ChildExpression;
        set
        {
            if (value is null)
            {
                _dataTypeExpression = null;
            }
            else
            {
                _dataTypeExpression ??= new Operand(this, value, OperandRole.SingleAtomic);
                _dataTypeExpression.ChildExpression = value;
            }
        }
    }

    /// <summary>The case order.</summary>
    public Expression CaseOrder
    {
        get => _caseOrder.ChildExpression;
        set => _caseOrder.ChildExpression = value;
    }

    /// <summary>The language.</summary>
    public Expression Language
    {
        get => _language.ChildExpression;
        set => _language.ChildExpression = value;
    }

    /// <summary>The collation name, or null.</summary>
    public Expression? CollationNameExpression
    {
        get => _collationName?.ChildExpression;
        set
        {
            if (value is null)
            {
                _collationName = null;
            }
            else
            {
                _collationName ??= new Operand(this, value, OperandRole.SingleAtomic);
                _collationName.ChildExpression = value;
            }
        }
    }

    /// <summary>The collation, when it is known statically.</summary>
    public IStringCollator? Collation { get; set; }

    /// <summary>The base URI, for a relative collation name.</summary>
    public string? BaseUri { get; set; }

    /// <summary>The <c>stable</c> attribute, or null (it doesn't change anything: sorts are always stable).</summary>
    public Expression? Stable
    {
        get => _stable?.ChildExpression;
        set
        {
            var stableExpr = value ?? new StringLiteral("yes");
            _stable ??= new Operand(this, stableExpr, OperandRole.SingleAtomic);
            _stable.ChildExpression = stableExpr;
        }
    }

    /// <summary>Whether XPath 1.0 compatibility is on.</summary>
    public bool IsBackwardsCompatible { get; set; }

    /// <summary>Whether the empty sequence sorts before everything else (or after it).</summary>
    public bool EmptyLeast { get; set; } = true;

    /// <summary>Whether everything but the key itself is fixed, so the comparer can be made statically.</summary>
    public bool IsFixed =>
        _order.ChildExpression is Literal &&
        (_dataTypeExpression is null || _dataTypeExpression.ChildExpression is Literal) &&
        _caseOrder.ChildExpression is Literal &&
        _language.ChildExpression is Literal &&
        (_stable is null || _stable.ChildExpression is Literal) &&
        (_collationName is null || _collationName.ChildExpression is Literal);

    /// <summary>
    /// A copy with each attribute evaluated to a string literal, and the context item as the
    /// sort key: used to check that the merge keys of the sources of <c>xsl:merge</c> agree.
    /// </summary>
    /// <param name="context">The dynamic context.</param>
    public SortKeyDefinition Fix(IXPathContext context)
    {
        var newSkd = CopyDefinition(new RebindingMap());
        newSkd.Language = new StringLiteral(Language.EvaluateAsString(context));
        newSkd.Order = new StringLiteral(Order.EvaluateAsString(context));
        if (_collationName is not null)
        {
            newSkd.CollationNameExpression = new StringLiteral(CollationNameExpression!.EvaluateAsString(context));
        }
        newSkd.CaseOrder = new StringLiteral(CaseOrder.EvaluateAsString(context));
        if (_dataTypeExpression is not null)
        {
            newSkd.DataTypeExpression = new StringLiteral(DataTypeExpression!.EvaluateAsString(context));
        }
        if (Stable is not null)
        {
            newSkd.Stable = new StringLiteral(Stable.EvaluateAsString(context));
        }
        newSkd.SetSortKey(new ContextItemExpression(), true);
        return newSkd;
    }

    /// <summary>A copy of the sort key (the Java's <c>copy</c>, which returns a sort key definition).</summary>
    /// <param name="rm">The variables rebound so far.</param>
    public SortKeyDefinition CopyDefinition(RebindingMap rm)
    {
        var sk2 = new SortKeyDefinition(_specVersion);
        sk2.SetSortKey(SortKey.Copy(rm), true);
        sk2.Order = Order.Copy(rm);
        sk2.DataTypeExpression = DataTypeExpression?.Copy(rm);
        sk2.CaseOrder = CaseOrder.Copy(rm);
        sk2.Language = Language.Copy(rm);
        sk2.Stable = Stable?.Copy(rm);
        sk2.CollationNameExpression = CollationNameExpression?.Copy(rm);
        sk2.Collation = Collation;
        sk2.EmptyLeast = EmptyLeast;
        sk2.BaseUri = BaseUri;
        sk2.IsBackwardsCompatible = IsBackwardsCompatible;
        sk2.FinalComparator = FinalComparator;
        sk2.IsSetContextForSortKey = IsSetContextForSortKey;
        ExpressionTool.CopyLocationInfo(this, sk2);
        return sk2;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings) => CopyDefinition(rebindings);

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        foreach (var o in Operands())
        {
            if (o.HasSameFocus)
            {
                o.TypeCheck(visitor, contextInfo);
            }
        }
        if (Language is StringLiteral lang && !lang.UnicodeString.IsEmpty)
        {
            var vf = StringConverter.StringToLanguage.Instance.Validate(lang.GroundedValue.UnicodeStringValue);
            if (vf is not null)
            {
                throw new XPathException("The lang attribute of xsl:sort must be a valid language code", "XTDE0030");
            }
        }
        return this;
    }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands()
    {
        var list = new List<Operand>(8) { SortKeyOperand, _order };
        if (_dataTypeExpression is not null)
        {
            list.Add(_dataTypeExpression);
        }
        list.Add(_caseOrder);
        list.Add(_language);
        if (_stable is not null)
        {
            list.Add(_stable);
        }
        if (_collationName is not null)
        {
            list.Add(_collationName);
        }
        return list;
    }

    /// <summary>Makes the comparer the sort key's settings call for.</summary>
    /// <param name="context">The dynamic context (an early evaluation context, when the settings are fixed).</param>
    /// <exception cref="XPathException">A setting isn't valid.</exception>
    public IAtomicComparer MakeComparator(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var orderX = _order.ChildExpression.EvaluateAsString(context).ToString();
        var config = context.Configuration;
        IStringCollator? stringCollator;
        if (Collation is not null)
        {
            stringCollator = Collation;
        }
        else if (_collationName is not null)
        {
            var cname = _collationName.ChildExpression.EvaluateAsString(context).ToString();
            JavaUri collationUri;
            try
            {
                collationUri = new JavaUri(cname);
                if (!collationUri.IsAbsolute)
                {
                    if (BaseUri is null)
                    {
                        throw new XPathException("Collation URI is relative, and base URI is unknown");
                    }
                    collationUri = new JavaUri(BaseUri).Resolve(collationUri);
                }
            }
            catch (FormatException err)
            {
                throw new XPathException("Collation name " + cname + " is not a valid URI: " + err.Message);
            }
            stringCollator = config.GetCollation(collationUri.ToString())
                ?? throw new XPathException("Unknown collation " + collationUri, "XTDE1035");
        }
        else
        {
            var caseOrderX = _caseOrder.ChildExpression.EvaluateAsString(context).ToString();
            var languageX = _language.ChildExpression.EvaluateAsString(context).ToString();
            var uri = "http://saxon.sf.net/collation";
            var firstParam = true;
            var props = new Dictionary<string, string>();
            if (languageX.Length > 0)
            {
                var vf = StringConverter.StringToLanguage.Instance.Validate(StringView.Of(languageX).Tidy());
                if (vf is not null)
                {
                    throw new XPathException("The lang attribute of xsl:sort must be a valid language code", "XTDE0030");
                }
                props["lang"] = languageX;
                uri += "?lang=" + languageX;
                firstParam = false;
            }
            if (caseOrderX != "#default")
            {
                props["case-order"] = caseOrderX;
                uri += (firstParam ? "?" : ";") + "case-order=" + caseOrderX;
            }
            stringCollator = CollationFactory.MakeCollation(config, uri, props);
        }
        IAtomicComparer atomicComparer;
        if (_dataTypeExpression is null)
        {
            atomicComparer = AtomicSortComparer.MakeSortComparer(stringCollator,
                SortKey.ItemType.AtomizedItemType.PrimitiveType, _specVersion, context);
            if (!EmptyLeast)
            {
                atomicComparer = new EmptyGreatestComparer(atomicComparer);
            }
        }
        else
        {
            var dataType = _dataTypeExpression.ChildExpression.EvaluateAsString(context).ToString();
            atomicComparer = dataType switch
            {
                "text" => new TextComparer(AtomicSortComparer.MakeSortComparer(stringCollator,
                    StandardNames.XsString, _specVersion, context)),
                "number" => context.Configuration.XsdVersion == Configuration.Xsd10
                    ? NumericComparer.Instance
                    : NumericComparer11.Instance,
                _ => throw new XPathException("data-type on xsl:sort must be 'text' or 'number'", "XTDE0030"),
            };
        }
        if (_stable is not null)
        {
            var stableVal = (StringValue)_stable.ChildExpression.EvaluateItem(context)!;
            var s = Whitespace.Trim(stableVal.StringValue);
            if (s is not ("yes" or "no" or "true" or "false" or "1" or "0"))
            {
                throw new XPathException("Value of 'stable' on xsl:sort must be yes|no|true|false|1|0", "XTDE0030");
            }
        }
        return orderX switch
        {
            "ascending" => atomicComparer,
            "descending" => new DescendingComparer(atomicComparer),
            _ => throw new XPathException("order must be 'ascending' or 'descending'", "XTDE0030"),
        };
    }

    /// <summary>The comparer made at compile time, when the settings are fixed; or null.</summary>
    public IAtomicComparer? FinalComparator { get; set; }

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is SortKeyDefinition s2 &&
        Equals(SortKey, s2.SortKey) &&
        Equals(Order, s2.Order) &&
        Equals(Language, s2.Language) &&
        Equals(DataTypeExpression, s2.DataTypeExpression) &&
        Equals(Stable, s2.Stable) &&
        Equals(CollationNameExpression, s2.CollationNameExpression);

    /// <inheritdoc/>
    protected override int ComputeHashCode()
    {
        var h = 0;
        h ^= Order.GetHashCode();
        h ^= CaseOrder.GetHashCode();
        h ^= Language.GetHashCode();
        if (DataTypeExpression is not null)
        {
            h ^= DataTypeExpression.GetHashCode();
        }
        if (Stable is not null)
        {
            h ^= Stable.GetHashCode();
        }
        if (CollationNameExpression is not null)
        {
            h ^= CollationNameExpression.GetHashCode();
        }
        return h;
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("sortKey", this);
        if (FinalComparator is not null)
        {
            output.EmitAttribute("comp", FinalComparator.Save());
        }
        output.SetChildRole("select");
        _sortKey!.ChildExpression.Export(output);
        output.SetChildRole("order");
        _order.ChildExpression.Export(output);
        if (_dataTypeExpression is not null)
        {
            output.SetChildRole("dataType");
            _dataTypeExpression.ChildExpression.Export(output);
        }
        output.SetChildRole("lang");
        _language.ChildExpression.Export(output);
        output.SetChildRole("caseOrder");
        _caseOrder.ChildExpression.Export(output);
        if (_stable is not null)
        {
            output.SetChildRole("stable");
            _stable.ChildExpression.Export(output);
        }
        if (_collationName is not null)
        {
            output.SetChildRole("collation");
            _collationName.ChildExpression.Export(output);
        }
        output.EndElement();
    }
}
