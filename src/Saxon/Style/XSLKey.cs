// Ported from net/sf/saxon/style/XSLKey.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:key</c> declaration.</summary>
/// <remarks>
/// <c>saxon:range-key</c> is an error, as in SaxonCS. On .NET every collation can give collation
/// keys, so the Java's check that the collation can doesn't arise.
/// </remarks>
internal class XSLKey : StyleElement, IStylesheetComponent
{
    private MatchPattern? _match;
    private Expression? _use;
    private string? _collationName;
    private StructuredQName? _keyName;
    private SlotManager? _stackFrameMap;
    private bool _rangeKey;
    private bool _composite;
    private KeyDefinition? _keyDefinition;

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">Always: a key isn't a component with an actor.</exception>
    public Actor? Actor => throw new NotSupportedException();

    /// <inheritdoc/>
    public SymbolicName? SymbolicName => null;

    /// <inheritdoc/>
    public void CheckCompatibility(Component component)
    {
        // no action: keys can't be overridden
    }

    /// <inheritdoc/>
    public override bool IsDeclaration => true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    public SlotManager? SlotManager => _stackFrameMap;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? nameAtt = null;
        string? matchAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var value = att.Value;
            var uri = attName.NamespaceUri;
            var local = attName.LocalPart;
            if (uri.IsEmpty)
            {
                switch (local)
                {
                    case "name":
                        nameAtt = Whitespace.Trim(value);
                        break;
                    case "use":
                        _use = MakeExpression(value, att);
                        break;
                    case "match":
                        matchAtt = value;
                        break;
                    case "collation":
                        _collationName = Whitespace.Trim(value);
                        break;
                    case "composite":
                        _composite = ProcessBooleanAttribute("composite", value);
                        break;
                    default:
                        CheckUnknownAttribute(attName);
                        break;
                }
            }
            else if (local == "range-key" && uri == NamespaceUri.Saxon)
            {
                CompileError("saxon:range-key is not supported in SaxonCS");
                _rangeKey = ProcessBooleanAttribute("range-key", value);
            }
            else
            {
                CheckUnknownAttribute(attName);
            }
        }

        if (nameAtt is null)
        {
            ReportAbsence("name");
            nameAtt = "_dummy_key_name";
        }
        _keyName = MakeQName(nameAtt, null, "name");
        ObjectName = _keyName;

        if (matchAtt is null)
        {
            ReportAbsence("match");
            matchAtt = "*";
        }
        _match = MakePattern(matchAtt, "match") ?? new ItemTypePattern(ErrorType.Instance);
    }

    /// <summary>The key's name (worked out from the attribute if the attributes haven't been prepared).</summary>
    public StructuredQName? KeyName
    {
        get
        {
            if (ObjectName is null)
            {
                var nameAtt = GetAttributeValue(NamespaceUri.Null, "name");
                if (nameAtt is not null)
                {
                    ObjectName = MakeQName(nameAtt, null, "name");
                }
            }
            return ObjectName;
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        var config = Configuration;
        _stackFrameMap = new SlotManager();
        CheckTopLevel("XTSE0010", false);
        if (_use is not null)
        {
            // the value can be supplied as a content constructor in place of a use expression
            if (HasChildNodes)
            {
                CompileError("An xsl:key element with a @use attribute must be empty", "XTSE1205");
            }
            try
            {
                RoleDiagnostic Role() => new(RoleDiagnostic.Instruction, "xsl:key/use", 0);
                _use = config.GetTypeChecker(false).StaticTypeCheck(_use, SequenceType.AtomicSequence, Role, MakeExpressionVisitor());
            }
            catch (XPathException err)
            {
                CompileError(err);
            }
        }
        else if (!HasChildNodes)
        {
            CompileError("An xsl:key element must either have a @use attribute or have content", "XTSE1205");
        }
        _use = TypeCheck("use", _use);
        _match = TypeCheck("match", _match);
        if (_use is not null)
        {
            _use = _use.TypeCheck(MakeExpressionVisitor(), config.MakeContextItemStaticInfo(_match!.ItemType));
        }

        if (_collationName is not null)
        {
            try
            {
                var collationUri = new Uri(_collationName, UriKind.RelativeOrAbsolute);
                if (!collationUri.IsAbsoluteUri)
                {
                    _collationName = ResolveUri.MakeAbsolute(_collationName, BaseUri).ToString();
                }
            }
            catch (Exception e) when (e is UriFormatException or XPathException or ArgumentException)
            {
                CompileError("Collation name '" + _collationName + "' is not a valid URI");
            }
        }
        else
        {
            _collationName = DefaultCollationName;
        }
    }

    // Whether an expression refers to a global variable, a function or a template, so that an
    // index built for the key can't be shared between transformations
    private static bool ContainsGlobalVariable(Expression e) =>
        e is GlobalVariableReference or UserFunctionCall or CallTemplate or ApplyTemplates;

    /// <inheritdoc/>
    public override void Index(ComponentDeclaration decl, PrincipalStylesheetModule top)
    {
        if (top is null)
        {
            throw new ArgumentNullException(nameof(top));
        }
        if (KeyName is { } keyName)
        {
            top.KeyManager.PreRegisterKeyDefinition(keyName);
        }
    }

    /// <inheritdoc/>
    public override void CompileDeclaration(Compilation compilation, ComponentDeclaration decl)
    {
        if (compilation is null)
        {
            throw new ArgumentNullException(nameof(compilation));
        }
        var config = Configuration;
        IStringCollator? collator = null;
        if (_collationName is not null)
        {
            try
            {
                collator = FindCollation(_collationName, BaseUri);
            }
            catch (Exception err) when (err is XPathException or UriFormatException or ArgumentException)
            {
                CompileError("Failed to load collation " + _collationName + ": " + err.Message, "XTSE1210");
                collator = CodepointCollator.Instance; // for recovery paths
            }
            if (collator is null)
            {
                CompileError("The collation name " + Err.Wrap(_collationName, Err.Uri) + " is not recognized", "XTSE1210");
                collator = CodepointCollator.Instance;
            }
            if (collator is CodepointCollator)
            {
                // if the user explicitly specifies the codepoint collation, treat it as if no collation was specified
                collator = null;
                _collationName = null;
            }
            else if (collator is SimpleCollation { CanReturnCollationKeys: false })
            {
                CompileError("The collation used for xsl:key must be capable of generating collation keys", "XTSE1210");
            }
        }

        if (_use is null)
        {
            var body = CompileSequenceConstructor(compilation, decl, true);
            try
            {
                _use = Atomizer.MakeAtomizer(body, null);
                _use = _use.Simplify();
            }
            catch (XPathException e)
            {
                CompileError(e);
            }
            try
            {
                RoleDiagnostic Role() => new(RoleDiagnostic.Instruction, "xsl:key/use", 0);
                _use = config.GetTypeChecker(false).StaticTypeCheck(_use!, SequenceType.AtomicSequence, Role, MakeExpressionVisitor());
                _use = _use.TypeCheck(MakeExpressionVisitor(), config.MakeContextItemStaticInfo(_match!.ItemType));
            }
            catch (XPathException err)
            {
                CompileError(err);
            }
        }
        var useItemType = _use!.ItemType;
        if (useItemType == ErrorType.Instance)
        {
            useItemType = BuiltInAtomicType.String; // corner case, prevents crashing
        }
        var useType = (BuiltInAtomicType)useItemType.PrimitiveItemType;
        if (XPath10ModeIsEnabled())
        {
            if (!useType.Equals(BuiltInAtomicType.String) && !useType.Equals(BuiltInAtomicType.UntypedAtomic))
            {
                var converter = new AtomicSequenceConverter(_use, BuiltInAtomicType.String);
                converter.Converter = converter.AllocateConverter(config, false);
                _use = converter;
                useType = BuiltInAtomicType.String;
            }
        }

        // first slot in pattern is reserved for current()
        var nextFree = 0;
        if ((_match!.Dependencies & StaticProperty.DependsOnCurrentItem) != 0)
        {
            nextFree = 1;
        }
        _match.AllocateSlots(_stackFrameMap!, nextFree);

        // If either the match pattern or the use expression references a global variable or
        // parameter, or a call on a function or template that might reference one, then the
        // key indexes can't be reused across multiple transformations
        var sensitive = ExpressionTool.Contains(_use, false, ContainsGlobalVariable) ||
                        ExpressionTool.Contains(_match, false, ContainsGlobalVariable);

        var km = Compilation.PrincipalStylesheetModule!.KeyManager;
        var symbolicName = new SymbolicName(StandardNames.XslKey, _keyName!);
        var keydef = new KeyDefinition(symbolicName, _match, _use, _collationName, collator)
        {
            PackageData = Compilation.PackageData,
            IsRangeKey = _rangeKey,
            IndexedItemType = useType,
            IsBackwardsCompatible = XPath10ModeIsEnabled(),
            IsComposite = _composite,
        };
        keydef.SetStackFrameMap(_stackFrameMap);
        keydef.SetLocation(this);
        keydef.ObtainDeclaringComponent(this);
        try
        {
            km.AddKeyDefinition(_keyName!, keydef, !sensitive, compilation.Configuration);
        }
        catch (XPathException err)
        {
            CompileError(err);
        }
        _keyDefinition = keydef;
    }

    /// <inheritdoc/>
    public void Optimize(ComponentDeclaration declaration)
    {
        var visitor = MakeExpressionVisitor();
        var contextItemType = Configuration.MakeContextItemStaticInfo(_match!.ItemType);
        var useExp = _keyDefinition!.Use;
        useExp = useExp.Optimize(visitor, contextItemType);
        AllocateLocalSlots(useExp);
        _keyDefinition.Body = useExp;
    }
}
