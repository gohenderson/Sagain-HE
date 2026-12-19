// Ported from net/sf/saxon/expr/instruct/AnalyzeString.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Regex;
using Sagain.Str;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>
/// The instruction <c>xsl:analyze-string</c>: it splits a string into the substrings that match
/// a regular expression and those that don't, and evaluates <c>xsl:matching-substring</c> or
/// <c>xsl:non-matching-substring</c> for each, with the substring as the context item.
/// </summary>
/// <remarks>Checking permitted contents against a schema type isn't ported.</remarks>
internal class AnalyzeString : Instruction, IContextOriginator
{
    private static readonly OperandRole Action =
        new(OperandRole.UsesNewFocus | OperandRole.HigherOrder, OperandUsage.Navigation, SequenceType.AnySequence);

    private static readonly OperandRole Select =
        new(OperandRole.SetsNewFocus, OperandUsage.Absorption, SequenceType.SingleString);

    private readonly Operand _selectOp;
    private readonly Operand _regexOp;
    private readonly Operand _flagsOp;
    private Operand? _matchingOp;
    private Operand? _nonMatchingOp;
    private IRegularExpression? _pattern;

    /// <summary>Creates the instruction.</summary>
    /// <param name="select">The string to analyze.</param>
    /// <param name="regex">The regular expression.</param>
    /// <param name="flags">The flags.</param>
    /// <param name="matching">The action for matching substrings, or null.</param>
    /// <param name="nonMatching">The action for non-matching substrings, or null.</param>
    /// <param name="pattern">The regular expression, if it was compiled statically; or null.</param>
    public AnalyzeString(Expression select, Expression regex, Expression flags, Expression? matching,
                         Expression? nonMatching, IRegularExpression? pattern)
    {
        _selectOp = new Operand(this, select, Select);
        _regexOp = new Operand(this, regex, OperandRole.SingleAtomic);
        _flagsOp = new Operand(this, flags, OperandRole.SingleAtomic);
        if (matching is not null)
        {
            _matchingOp = new Operand(this, matching, Action);
        }
        if (nonMatching is not null)
        {
            _nonMatchingOp = new Operand(this, nonMatching, Action);
        }
        _pattern = pattern;
    }

    /// <summary>The string to analyze.</summary>
    public Expression SelectExpression
    {
        get => _selectOp.ChildExpression;
        set => _selectOp.ChildExpression = value;
    }

    /// <summary>The regular expression.</summary>
    public Expression Regex
    {
        get => _regexOp.ChildExpression;
        set => _regexOp.ChildExpression = value;
    }

    /// <summary>The flags.</summary>
    public Expression Flags
    {
        get => _flagsOp.ChildExpression;
        set => _flagsOp.ChildExpression = value;
    }

    /// <summary>The action for matching substrings, or null.</summary>
    public Expression? Matching
    {
        get => _matchingOp?.ChildExpression;
        set => SetAction(ref _matchingOp, value);
    }

    /// <summary>The action for non-matching substrings, or null.</summary>
    public Expression? NonMatching
    {
        get => _nonMatchingOp?.ChildExpression;
        set => SetAction(ref _nonMatchingOp, value);
    }

    private void SetAction(ref Operand? op, Expression? value)
    {
        if (op is not null)
        {
            op.ChildExpression = value!;
        }
        else
        {
            op = new Operand(this, value!, Action);
        }
    }

    /// <inheritdoc/>
    public override int InstructionNameCode => StandardNames.XslAnalyzeString;

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() =>
        OperandSparseList(_selectOp, _regexOp, _flagsOp, _matchingOp, _nonMatchingOp);

    /// <inheritdoc/>
    public override int GetImplementationMethod() => ProcessMethod | IterateMethod;

    /// <summary>The regular expression, if it was compiled statically; or null.</summary>
    public IRegularExpression? PatternExpression => _pattern;

    /// <inheritdoc/>
    public override bool AllowExtractingCommonSubexpressions => false;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var config = visitor.Configuration;
        _selectOp.TypeCheck(visitor, contextInfo);
        _regexOp.TypeCheck(visitor, contextInfo);
        _flagsOp.TypeCheck(visitor, contextInfo);
        _matchingOp?.TypeCheck(visitor, config.MakeContextItemStaticInfo(BuiltInAtomicType.String));
        _nonMatchingOp?.TypeCheck(visitor, config.MakeContextItemStaticInfo(BuiltInAtomicType.String));
        var tc = config.GetTypeChecker(false);
        static RoleDiagnostic SelectRole() => new(RoleDiagnostic.Instruction, "analyze-string/select", 0);
        SelectExpression = tc.StaticTypeCheck(SelectExpression, SequenceType.OptionalString, SelectRole, visitor);
        static RoleDiagnostic RegexRole() => new(RoleDiagnostic.Instruction, "xsl:analyze-string/regex", 0);
        Regex = tc.StaticTypeCheck(Regex, SequenceType.SingleString, RegexRole, visitor);
        static RoleDiagnostic FlagsRole() => new(RoleDiagnostic.Instruction, "xsl:analyze-string/flags", 0);
        Flags = tc.StaticTypeCheck(Flags, SequenceType.SingleString, FlagsRole, visitor);
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var config = visitor.Configuration;
        _selectOp.Optimize(visitor, contextInfo);
        _regexOp.Optimize(visitor, contextInfo);
        _flagsOp.Optimize(visitor, contextInfo);
        _matchingOp?.Optimize(visitor, config.MakeContextItemStaticInfo(BuiltInAtomicType.String));
        _nonMatchingOp?.Optimize(visitor, config.MakeContextItemStaticInfo(BuiltInAtomicType.String));
        var warnings = new List<string>();
        PrecomputeRegex(config, warnings);
        foreach (var w in warnings)
        {
            visitor.StaticContext.IssueWarning(w, SaxonErrorCode.SXWN9022, Location);
        }
        return this;
    }

    /// <summary>Compiles the regular expression now, if it and the flags are string literals.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="warnings">Receives the regex compiler's warnings.</param>
    /// <exception cref="XPathException">The regular expression or the flags are invalid.</exception>
    public void PrecomputeRegex(Configuration config, IList<string> warnings)
    {
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        if (_pattern is null && Regex is StringLiteral regexLiteral && Flags is StringLiteral flagsLiteral)
        {
            try
            {
                var regex = regexLiteral.Stringify();
                var flags = flagsLiteral.Stringify();
                var version = RetainedStaticContext!.PackageData.HostLanguageVersion;
                var hostLang = version >= 40 ? "XP40" : "XP31";
                _pattern = config.CompileRegularExpression(StringView.Tidy(regex), flags, hostLang, warnings);
            }
            catch (XPathException err)
            {
                if (err.HasErrorCode("XTDE1150"))
                {
                    throw;
                }
                // The Java appends the exception's toString(): its class name and message
                var detail = err.GetType().FullName + ": " + err.Message;
                InvalidRegex(err.HasErrorCode("FORX0001")
                                 ? "Error in regular expression flags: " + detail
                                 : "Error in regular expression: " + detail, err.ErrorCodeQName);
            }
        }
    }

    private void InvalidRegex(string message, StructuredQName? errorCode)
    {
        _pattern = null;
        throw new XPathException(message).WithErrorCode(errorCode).WithLocation(Location);
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var a2 = new AnalyzeString(SelectExpression.Copy(rebindings), Regex.Copy(rebindings), Flags.Copy(rebindings),
                                   Matching?.Copy(rebindings), NonMatching?.Copy(rebindings), _pattern);
        ExpressionTool.CopyLocationInfo(this, a2);
        return a2;
    }

    /// <inheritdoc/>
    public override IItemType ItemType
    {
        get
        {
            if (Matching is { } matching)
            {
                return NonMatching is { } nonMatching
                    ? SaxonType.GetCommonSuperType(matching.ItemType, nonMatching.ItemType, Configuration.TypeHierarchy)
                    : matching.ItemType;
            }
            return NonMatching?.ItemType ?? ErrorType.Instance;
        }
    }

    /// <inheritdoc/>
    public override int ComputeDependencies()
    {
        var dependencies = SelectExpression.Dependencies | Regex.Dependencies | Flags.Dependencies;
        const int Mask = ~(StaticProperty.DependsOnFocus | StaticProperty.DependsOnRegexGroup);
        if (Matching is { } matching)
        {
            dependencies |= matching.Dependencies & Mask;
        }
        if (NonMatching is { } nonMatching)
        {
            dependencies |= nonMatching.Dependencies & Mask;
        }
        return dependencies;
    }

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => MakeElaborator().ElaborateForPull()(context);

    /// <inheritdoc/>
    public override string ExpressionName => "analyzeString";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new AnalyzeStringElaborator();

    /// <summary>The elaborator for <see cref="AnalyzeString"/>.</summary>
    public class AnalyzeStringElaborator : PullElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (AnalyzeString)Expression;
            var input = expr.SelectExpression.MakeElaborator().ElaborateForUnicodeString(true);
            var matching = expr.Matching?.MakeElaborator().ElaborateForPull();
            var nonMatching = expr.NonMatching?.MakeElaborator().ElaborateForPull();
            var regexSupplier = GetRegexSupplier(expr);
            return context =>
            {
                var re = regexSupplier(context);
                var iter = re.Analyze(input(context)!);
                var c2 = context.NewContext();
                c2.Origin = expr;
                c2.TrackFocus(iter);
                c2.SetCurrentRegexIterator(iter);
                return new ContextMappingIterator(cxt =>
                {
                    var action = iter.IsMatching ? matching : nonMatching;
                    return action is null ? EmptyIterator.Instance : action(c2);
                }, c2);
            };
        }

        /// <inheritdoc/>
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (AnalyzeString)Expression;
            var input = expr.SelectExpression.MakeElaborator().ElaborateForUnicodeString(true);
            var matching = expr.Matching?.MakeElaborator().ElaborateForPush();
            var nonMatching = expr.NonMatching?.MakeElaborator().ElaborateForPush();
            var regexSupplier = GetRegexSupplier(expr);
            return (output, context) =>
            {
                var re = regexSupplier(context);
                var iter = re.Analyze(input(context)!);
                var c2 = context.NewContext();
                c2.Origin = expr;
                var focus = c2.TrackFocus(iter);
                c2.SetCurrentRegexIterator(iter);
                while (focus.Next() is not null)
                {
                    var action = iter.IsMatching ? matching : nonMatching;
                    Expression.DispatchTailCall(action?.Invoke(output, c2));
                }
                return null;
            };
        }

        private static Func<IXPathContext, IRegularExpression> GetRegexSupplier(AnalyzeString expr)
        {
            if (expr._pattern is { } pattern)
            {
                return _ => pattern;
            }
            var languageVersion = expr.RetainedStaticContext!.PackageData.HostLanguageVersion;
            var regexLang = languageVersion >= 40 ? "XP40" : "XP31";
            var flagsEval = expr.Flags.MakeElaborator().ElaborateForString(true);
            var regexEval = expr.Regex.MakeElaborator().ElaborateForUnicodeString(false);
            return context =>
            {
                var flagsStr = flagsEval(context)!;
                var regexStr = regexEval(context)!;
                return context.Configuration.CompileRegularExpression(regexStr, flagsStr, regexLang, null);
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("analyzeString", this);
        output.SetChildRole("select");
        _selectOp.ChildExpression.Export(output);
        output.SetChildRole("regex");
        _regexOp.ChildExpression.Export(output);
        output.SetChildRole("flags");
        Flags.Export(output);
        if (Matching is not null)
        {
            output.SetChildRole("matching");
            Matching.Export(output);
        }
        if (NonMatching is not null)
        {
            output.SetChildRole("nonMatching");
            NonMatching.Export(output);
        }
        output.EndElement();
    }
}
