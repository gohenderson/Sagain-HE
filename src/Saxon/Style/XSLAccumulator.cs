// Ported from net/sf/saxon/style/XSLAccumulator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Accum;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Pattern.NodeTest;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:accumulator</c> declaration.</summary>
/// <remarks>
/// Streaming isn't part of Saxon-HE, so the streamability checks do nothing, as in the Java.
/// The Java's symbolic name has no component name (it is never read, as <c>xsl:original</c>
/// can't refer to an accumulator); the port gives the accumulator's name, as
/// <see cref="Trans.SymbolicName"/> needs one.
/// </remarks>
internal class XSLAccumulator : StyleElement, IStylesheetComponent
{
    private readonly Accumulator _accumulator = new();
    private SlotManager? _slotManager;

    /// <inheritdoc/>
    public Actor? Actor
    {
        get
        {
            if (_accumulator.DeclaringComponent is null)
            {
                _accumulator.MakeDeclaringComponent(Visibility.Private, ContainingPackage!);
            }
            return _accumulator;
        }
    }

    /// <inheritdoc/>
    public SymbolicName? SymbolicName
    {
        get
        {
            var qname = _accumulator.AccumulatorName;
            return qname is null ? null : new SymbolicName(StandardNames.XslAccumulator, qname);
        }
    }

    /// <inheritdoc/>
    public void CheckCompatibility(Component component)
    {
        // no action: accumulators can't be overridden
    }

    /// <inheritdoc/>
    public override bool IsDeclaration => true;

    // The attributes needed when indexing: the name, streamable and saxon:trace.
    private void PrepareSimpleAttributes()
    {
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var value = att.Value;
            var f = attName.DisplayName;
            if (f == "name")
            {
                var name = Whitespace.Trim(value);
                _accumulator.AccumulatorName = MakeQName(name, null, "name");
            }
            else if (f == "streamable")
            {
                _accumulator.IsDeclaredStreamable = false;
                var streamable = ProcessStreamableAtt(value);
                _accumulator.IsDeclaredStreamable = streamable;
            }
            else if (attName.NamespaceUri == NamespaceUri.Saxon && attName.LocalPart == "trace")
            {
                if (IsExtensionAttributeAllowed(attName.DisplayName))
                {
                    _accumulator.IsTracing = ProcessBooleanAttribute("saxon:trace", value);
                }
            }
            // other attributes are checked by PrepareAttributes
        }
        if (_accumulator.AccumulatorName is null)
        {
            ReportAbsence("name");
            _accumulator.AccumulatorName = new StructuredQName("anon", NamespaceUri.Anonymous, "acc" + GetHashCode());
        }
    }

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var f = attName.DisplayName;
            var value = att.Value;
            if (f is "name" or "streamable")
            {
                // done in PrepareSimpleAttributes
            }
            else if (f == "initial-value")
            {
                _accumulator.InitialValueExpression = MakeExpression(value, att);
            }
            else if (f == "as")
            {
                try
                {
                    _accumulator.Type = MakeSequenceType(value);
                }
                catch (XPathException e)
                {
                    CompileErrorInAttribute(e, "as");
                }
            }
            else if (attName.NamespaceUri == NamespaceUri.Saxon && attName.LocalPart == "trace")
            {
                if (IsExtensionAttributeAllowed(attName.DisplayName))
                {
                    _accumulator.IsTracing = ProcessBooleanAttribute("saxon:trace", value);
                }
            }
            else
            {
                CheckUnknownAttribute(attName);
            }
        }
        _accumulator.Type ??= SequenceType.AnySequence;
        if (_accumulator.InitialValueExpression is null)
        {
            ReportAbsence("initial-value");
            var zls = new StringLiteral(Value.StringValue.EmptyString);
            zls.SetRetainedStaticContext(MakeRetainedStaticContext());
            _accumulator.InitialValueExpression = zls;
        }
    }

    /// <inheritdoc/>
    public override void CompileDeclaration(Compilation compilation, ComponentDeclaration decl)
    {
        if (compilation is null)
        {
            throw new ArgumentNullException(nameof(compilation));
        }
        if (decl is null)
        {
            throw new ArgumentNullException(nameof(decl));
        }
        var config = compilation.Configuration;
        {
            _accumulator.PackageData = compilation.PackageData;
            _accumulator.ObtainDeclaringComponent(decl.SourceElement);
            var init = _accumulator.InitialValueExpression!;
            var visitor = MakeExpressionVisitor();
            init = init.TypeCheck(visitor, config.DefaultContextItemStaticInfo);
            RoleDiagnostic Role() => new(RoleDiagnostic.Instruction, "xsl:accumulator-rule/select", 0);
            init = config.GetTypeChecker(false).StaticTypeCheck(init, _accumulator.Type!, Role, visitor);
            init = init.Optimize(visitor, config.DefaultContextItemStaticInfo);
            var stackFrameMap = new SlotManager();
            ExpressionTool.AllocateSlots(init, 0, stackFrameMap);
            _accumulator.SlotManagerForInitialValueExpression = stackFrameMap;
            _accumulator.InitialValueExpression = init;
            _accumulator.AddChildExpression(init);
        }
        var position = 0;
        foreach (var curr in Children())
        {
            if (curr is not XSLAccumulatorRule rule)
            {
                continue;
            }
            var pattern = rule.Match!;
            var newValueExp = rule.GetNewValueExpression(compilation, decl);
            var visitor = MakeExpressionVisitor();
            newValueExp = newValueExp.TypeCheck(visitor, config.MakeContextItemStaticInfo(pattern.ItemType));
            RoleDiagnostic Role() => new(RoleDiagnostic.Instruction, "xsl:accumulator-rule/select", 0);
            newValueExp = config.GetTypeChecker(false).StaticTypeCheck(newValueExp, _accumulator.Type!, Role, visitor);
            newValueExp = newValueExp.Optimize(visitor, Configuration.MakeContextItemStaticInfo(pattern.ItemType));
            var valueSlot = _slotManager!.AllocateSlotNumber(NamespaceUri.Null.QName("value"), null);
            ExpressionTool.AllocateSlots(newValueExp, valueSlot + 1, _slotManager);
            var isPreDescent = !rule.IsPostDescent;
            var mode = isPreDescent ? _accumulator.PreDescentRules : _accumulator.PostDescentRules;
            var action = new AccumulatorRule(newValueExp, _slotManager, rule.IsPostDescent)
            {
                Location = rule.SaveLocation(),
                AccumulatorName = ((XSLAccumulator)rule.Parent!).ObjectName,
            };
            mode.AddRule(pattern, action, decl.Module.Precedence, decl.Module.MinImportPrecedence, 1, position++, 0);
            if (_accumulator.IsDeclaredStreamable && rule.IsPostDescent && rule.IsCapture)
            {
                action.IsCapturing = true;
            }
            var itemType = pattern.ItemType;
            if (itemType is INodeTest)
            {
                if (!itemType.UType.Overlaps(UType.Document.Union(UType.ChildNodeKinds)))
                {
                    rule.IssueWarning("An accumulator rule that matches attribute or namespace nodes has no effect", "SXWN9999");
                }
            }
            else if (itemType is IAtomicType)
            {
                rule.IssueWarning("An accumulator rule that matches atomic values has no effect", "SXWN9999");
            }
            _accumulator.AddChildExpression(newValueExp);
            _accumulator.AddChildExpression(pattern);
            Compilation.CompilerInfo.CodeInjector?.Process(action);
        }
        _accumulator.PreDescentRules.AllocateAllPatternSlots();
        _accumulator.PostDescentRules.AllocateAllPatternSlots();
    }

    /// <summary>The accumulator's name, worked out from the attribute if need be.</summary>
    public override StructuredQName? ObjectName
    {
        get
        {
            var qn = base.ObjectName;
            if (qn is null)
            {
                var nameAtt = GetAttributeValue(NamespaceUri.Null, "name") is { } na ? Whitespace.Trim(na) : null;
                if (nameAtt is null)
                {
                    return new StructuredQName("saxon", NamespaceUri.Saxon, "badly-named-accumulator" + GenerateIdString());
                }
                qn = MakeQName(nameAtt, null, "name");
                base.ObjectName = qn;
            }
            return qn;
        }
        set => base.ObjectName = value;
    }

    /// <inheritdoc/>
    public override void Index(ComponentDeclaration decl, PrincipalStylesheetModule top)
    {
        if (decl is null)
        {
            throw new ArgumentNullException(nameof(decl));
        }
        if (top is null)
        {
            throw new ArgumentNullException(nameof(top));
        }
        if (_accumulator.AccumulatorName is null)
        {
            PrepareSimpleAttributes();
        }
        _accumulator.ImportPrecedence = decl.Precedence;
        if (top.AccumulatorManager is null)
        {
            var styleNodeFactory = Compilation.GetStyleNodeFactory(true);
            var manager = styleNodeFactory.MakeAccumulatorManager();
            top.AccumulatorManager = manager;
            Compilation.PackageData!.AccumulatorRegistry = manager;
        }
        var mgr = top.AccumulatorManager;
        var existing = mgr.GetAccumulator(_accumulator.AccumulatorName!);
        if (existing is not null)
        {
            var existingPrec = existing.ImportPrecedence;
            if (existingPrec == decl.Precedence)
            {
                CompileError("There are two accumulators with the same name (" +
                             _accumulator.AccumulatorName!.DisplayName + ") and the same import precedence", "XTSE3350");
            }
            if (existingPrec > decl.Precedence)
            {
                return;
            }
        }
        mgr.AddAccumulator(_accumulator);
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        _slotManager = new SlotManager();
        CheckTopLevel("XTSE0010", true);
        var foundRule = false;
        foreach (var curr in Children())
        {
            if (curr is XSLAccumulatorRule)
            {
                foundRule = true;
            }
            else
            {
                CompileError("Only xsl:accumulator-rule is allowed here", "XTSE0010");
            }
        }
        if (!foundRule)
        {
            CompileError("xsl:accumulator must contain at least one xsl:accumulator-rule", "XTSE0010");
        }
    }

    /// <inheritdoc/>
    public SlotManager? SlotManager => _slotManager;

    /// <inheritdoc/>
    public void Optimize(ComponentDeclaration declaration)
    {
        // no action
    }

    /// <summary>The declared type of the accumulator's value.</summary>
    public SequenceType? ResultType => _accumulator.Type;
}
