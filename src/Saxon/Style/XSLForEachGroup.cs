// Ported from net/sf/saxon/style/XSLForEachGroup.java (Saxon-HE 13.1).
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

/// <summary>An <c>xsl:for-each-group</c> instruction.</summary>
internal sealed class XSLForEachGroup : StyleElement
{
    private Expression? _select;
    private Expression? _groupBy;
    private Expression? _groupAdjacent;
    private Expression? _splitWhen;
    private MatchPattern? _starting;
    private MatchPattern? _ending;
    private Expression? _collationName;
    private bool _composite;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool IsPermittedChild(StyleElement child) => child is XSLSort;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? groupByAtt = null;
        string? groupAdjacentAtt = null;
        string? startingAtt = null;
        string? endingAtt = null;
        string? splitWhenAtt = null;
        string? collationAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var value = att.Value;
            switch (attName.DisplayName)
            {
                case "select":
                    _select = MakeExpression(value, att);
                    break;
                case "group-by":
                    groupByAtt = value;
                    _groupBy = MakeExpression(groupByAtt, att);
                    break;
                case "group-adjacent":
                    groupAdjacentAtt = value;
                    _groupAdjacent = MakeExpression(groupAdjacentAtt, att);
                    break;
                case "group-starting-with":
                    startingAtt = value;
                    break;
                case "group-ending-with":
                    endingAtt = value;
                    break;
                case "break-when":
                case "split-when":
                    if (RequireXslt40Attribute(attName.DisplayName))
                    {
                        splitWhenAtt = "function($group as item()*, $next as item()) as Q{http://www.w3.org/2001/XMLSchema}boolean " +
                                       "{ Q{http://www.w3.org/2005/xpath-functions}boolean(" + value + ") }";
                        _splitWhen = MakeExpression(splitWhenAtt, att);
                    }
                    break;
                case "collation":
                    collationAtt = Whitespace.Trim(value);
                    _collationName = MakeAttributeValueTemplate(collationAtt, att);
                    break;
                case "composite":
                    _composite = ProcessBooleanAttribute("composite", value);
                    break;
                default:
                    CheckUnknownAttribute(attName);
                    break;
            }
        }

        if (_select is null)
        {
            _select = Literal.MakeEmptySequence();
            ReportAbsence("select");
        }

        var c = (groupByAtt is null ? 0 : 1) +
                (groupAdjacentAtt is null ? 0 : 1) +
                (startingAtt is null ? 0 : 1) +
                (endingAtt is null ? 0 : 1) +
                (splitWhenAtt is null ? 0 : 1);
        if (c != 1)
        {
            CompileError("Exactly one of the attributes group-by, group-adjacent, group-starting-with, " +
                         "group-ending-with, and split-when must be specified", "XTSE1080");
        }

        if (startingAtt is not null)
        {
            _starting = MakePattern(startingAtt, "group-starting-with");
        }
        if (endingAtt is not null)
        {
            _ending = MakePattern(endingAtt, "group-ending-with");
        }

        if (collationAtt is not null)
        {
            if (_groupBy is null && _groupAdjacent is null)
            {
                CompileError("A collation may be specified only if group-by or group-adjacent is specified", "XTSE1090");
            }
            else if (_collationName is StringLiteral literal)
            {
                var collation = literal.Stringify();
                try
                {
                    var collationUri = new Uri(collation, UriKind.RelativeOrAbsolute);
                    if (!collationUri.IsAbsoluteUri)
                    {
                        _collationName = new StringLiteral(ResolveUri.MakeAbsolute(collation, BaseUri).ToString());
                    }
                }
                catch (Exception e) when (e is UriFormatException or ArgumentException or XPathException)
                {
                    CompileError("Collation name '" + _collationName + "' is not a valid URI", "XTDE1110");
                    _collationName = new StringLiteral(NamespaceConstant.CodepointCollationUri);
                }
            }
        }
        else
        {
            _collationName = new StringLiteral(DefaultCollationName);
        }

        if (_composite && (_starting is not null || _ending is not null))
        {
            CompileError("The composite attribute cannot be used with " +
                         (_starting is null ? "grouping-ending-with" : "group-starting-with"), "XTSE1090");
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        CheckSortComesFirst(false);
        var tc = Configuration.GetTypeChecker(false);
        _select = TypeCheck("select", _select);
        var visitor = MakeExpressionVisitor();
        if (_groupBy is not null)
        {
            _groupBy = TypeCheck("group-by", _groupBy);
            try
            {
                RoleDiagnostic Role() => new(RoleDiagnostic.Instruction, "xsl:for-each-group/group-by", 0);
                _groupBy = tc.StaticTypeCheck(_groupBy!, SequenceType.AtomicSequence, Role, visitor);
            }
            catch (XPathException err)
            {
                CompileError(err);
            }
        }
        else if (_groupAdjacent is not null)
        {
            _groupAdjacent = TypeCheck("group-adjacent", _groupAdjacent);
            try
            {
                RoleDiagnostic Role() => new(RoleDiagnostic.Instruction, "xsl:for-each-group/group-adjacent", 0, "XTTE1100");
                _groupAdjacent = tc.StaticTypeCheck(_groupAdjacent!,
                    _composite ? SequenceType.AtomicSequence : SequenceType.SingleAtomic, Role, visitor);
            }
            catch (XPathException err)
            {
                CompileError(err);
            }
        }
        else if (_splitWhen is not null)
        {
            _splitWhen = TypeCheck("split-when", _splitWhen);
            try
            {
                var splitWhenType = new SpecificFunctionType(SequenceType.AnySequence, SequenceType.SingleItem, SequenceType.SingleBoolean);
                RoleDiagnostic Role() => new(RoleDiagnostic.Instruction, "xsl:for-each-group/split-when", 0, "XTTE1100");
                _splitWhen = tc.StaticTypeCheck(_splitWhen!, splitWhenType.One(), Role, visitor);
            }
            catch (XPathException err)
            {
                CompileError(err);
            }
        }
        _starting = TypeCheck("group-starting-with", _starting);
        _ending = TypeCheck("group-ending-with", _ending);

        if ((_starting is not null || _ending is not null) && visitor.StaticContext.XPathVersion < 30)
        {
            try
            {
                RoleDiagnostic Role() => new(RoleDiagnostic.Instruction, "xsl:for-each-group/select", 0, "XTTE1120");
                _select = tc.StaticTypeCheck(_select!, SequenceType.NodeSequence, Role, visitor);
            }
            catch (XPathException err)
            {
                var prefix = _starting is not null
                    ? "With group-starting-with attribute: "
                    : "With group-ending-with attribute: ";
                CompileError(prefix + err.Message, err.ErrorCodeQName!);
            }
        }
        if (!HasChildNodes)
        {
            IssueWarning("An empty xsl:for-each-group instruction has no effect", SaxonErrorCode.SXWN9009);
        }
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        IStringCollator? collator = null;
        if (_collationName is StringLiteral literal)
        {
            var uri = literal.Stringify();
            try
            {
                collator = FindCollation(uri, BaseUri);
            }
            catch (Exception err) when (err is XPathException or UriFormatException or ArgumentException)
            {
                CompileError("Failed to load collation " + uri + ": " + err.Message, "XTDE1110");
                collator = CodepointCollator.Instance; // for recovery paths
            }
            if (collator is null)
            {
                CompileError("The collation name '" + uri + "' has not been defined", "XTDE1110");
                collator = CodepointCollator.Instance;
            }
        }

        var algorithm = ForEachGroup.GroupBy;
        Expression? key = null;
        if (_groupBy is not null)
        {
            algorithm = ForEachGroup.GroupBy;
            key = _groupBy;
        }
        else if (_groupAdjacent is not null)
        {
            algorithm = ForEachGroup.GroupAdjacent;
            key = _groupAdjacent;
        }
        else if (_starting is not null)
        {
            algorithm = ForEachGroup.GroupStarting;
            key = _starting;
        }
        else if (_ending is not null)
        {
            algorithm = ForEachGroup.GroupEnding;
            key = _ending;
        }
        else if (_splitWhen is not null)
        {
            algorithm = ForEachGroup.GroupSplitWhen;
            key = _splitWhen;
        }

        var action = CompileSequenceConstructor(compilation, decl, true);
        try
        {
            var instr = new ForEachGroup(_select!, action.Simplify(), algorithm, key!, collator, _collationName,
                                         MakeSortKeys(compilation, decl))
            {
                IsInFork = (Parent as StyleElement)?.Fingerprint == StandardNames.XslFork,
                IsComposite = _composite,
            };
            instr.SetLocation(AllocateLocation());
            return instr;
        }
        catch (XPathException e)
        {
            CompileError(e);
            return null;
        }
    }
}
