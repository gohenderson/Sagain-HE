// Ported from net/sf/saxon/expr/instruct/ValueOf.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Type.GNode;

namespace Sagain.Expr.Instruct;

/// <summary>
/// An instruction that constructs a text node: XQuery's <c>text {...}</c> and the text of
/// direct element constructors (XSLT's <c>xsl:value-of</c> and <c>xsl:text</c>).
/// </summary>
/// <remarks>
/// Not ported yet: XSLT 4.0's <c>cdata</c> option. Not ported: <c>checkPermittedContents</c>
/// (schema-aware).
/// </remarks>
internal sealed class ValueOf : SimpleNodeConstructor
{
    private readonly int _options;

    /// <summary>Creates the instruction.</summary>
    /// <param name="select">The expression that gives the text, or null when the stylesheet
    /// compiler sets it later from the instruction's content (xsl:value-of with no select).</param>
    /// <param name="disable">Whether output escaping is disabled.</param>
    /// <param name="noNodeIfEmpty">Whether an empty value gives no node (otherwise an empty text node).</param>
    public ValueOf(Expression? select, bool disable, bool noNodeIfEmpty)
    {
        if (select is not null)
        {
            Select = select;
        }
        _options = disable ? ReceiverOption.DisableEscaping : ReceiverOption.None;
        IsNoNodeIfEmpty = noNodeIfEmpty;
        AdoptChildExpression(select);
        if (select is StringLiteral lit)
        {
            var special = lit.UnicodeString.IndexWhere(c => c < 33 || c > 126 || c == '<' || c == '>' || c == '&', 0) >= 0;
            if (!special)
            {
                _options |= ReceiverOption.NoSpecialChars;
            }
        }
    }

    /// <summary>Whether the instruction was made by <c>xsl:number</c>.</summary>
    public bool IsNumberingInstruction { get; private set; }

    /// <summary>Marks the instruction as made by <c>xsl:number</c>.</summary>
    public void SetIsNumberingInstruction() => IsNumberingInstruction = true;

    /// <summary>Whether an empty value gives no node.</summary>
    public bool IsNoNodeIfEmpty { get; }

    /// <summary>The options for writing the text (<see cref="ReceiverOption"/>).</summary>
    public int Options => _options;

    /// <summary>Whether output escaping is disabled.</summary>
    public bool IsDisableOutputEscaping => ReceiverOption.Contains(_options, ReceiverOption.DisableEscaping);

    /// <summary>Gives a trace listener the text, if it is fixed.</summary>
    /// <param name="consumer">Takes each property.</param>
    public override void GatherProperties(Action<string, object?> consumer)
    {
        if (Select is StringLiteral lit)
        {
            (consumer ?? throw new ArgumentNullException(nameof(consumer)))("text", lit.GroundedValue.UnicodeStringValue);
        }
    }

    /// <inheritdoc/>
    public override string ToShortString() =>
        Select is StringLiteral lit ? "text{" + Err.Depict(lit.GroundedValue.Head()) + "}" : base.ToShortString();

    /// <inheritdoc/>
    public override int InstructionNameCode =>
        IsNumberingInstruction ? StandardNames.XslNumber
        : Select is StringLiteral ? StandardNames.XslText
        : StandardNames.XslValueOf;

    /// <inheritdoc/>
    public override IItemType ItemType => NodeKindType.Text;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => IsNoNodeIfEmpty ? StaticProperty.AllowsZeroOrOne : StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override void LocalTypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextItemType)
    {
    }

    /// <inheritdoc/>
    public override int IntrinsicDependencies =>
        base.IntrinsicDependencies | (IsDisableOutputEscaping ? StaticProperty.DependsOnAssignableGlobals : 0);

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new ValueOf(Select.Copy(rebindings), IsDisableOutputEscaping, IsNoNodeIfEmpty);
        ExpressionTool.CopyLocationInfo(this, exp);
        if (IsNumberingInstruction)
        {
            exp.SetIsNumberingInstruction();
        }
        return exp;
    }

    /// <summary>The instruction as a cast to <c>xs:untypedAtomic</c>, for where only the string value is needed.</summary>
    public Expression ConvertToCastAsString()
    {
        if (IsNoNodeIfEmpty || !Value.Cardinality.AllowsZero(Select.Cardinality))
        {
            return new CastExpression(Select, BuiltInAtomicType.UntypedAtomic, true);
        }
        var sf = SystemFunction.MakeCall("string", RetainedStaticContext, Select);
        return new CastExpression(sf, BuiltInAtomicType.UntypedAtomic, false);
    }

    /// <inheritdoc/>
    public override void ProcessValue(UnicodeString value, IOutputter output, IXPathContext context) =>
        (output ?? throw new ArgumentNullException(nameof(output))).Characters(value, Location, _options);

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context)
    {
        try
        {
            var content = Select.MakeElaborator().ElaborateForItem()(context);
            return MakeTextNode(content, IsNoNodeIfEmpty, IsDisableOutputEscaping, context);
        }
        catch (XPathException err) when (StackGuard.PassOn(err.MaybeWithLocation(Location).MaybeWithContext(context)))
        {
            throw;
        }
    }

    private static Orphan? MakeTextNode(IItem? content, bool noNodeIfEmpty, bool doe, IXPathContext context)
    {
        UnicodeString val;
        if (content is null)
        {
            if (noNodeIfEmpty)
            {
                return null;
            }
            val = EmptyUnicodeString.Instance;
        }
        else
        {
            val = content.UnicodeStringValue;
        }
        var o = new Orphan(context.Configuration);
        o.SetNodeKind(SaxonType.Text);
        o.SetStringValue(val);
        if (doe)
        {
            o.SetDisableOutputEscaping(true);
        }
        return o;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new ValueOfElaborator();

    private sealed class ValueOfElaborator : SimpleNodePushElaborator
    {
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (ValueOf)Expression;
            var loc = expr.Location;
            var options = expr.Options;
            if (expr.IsNoNodeIfEmpty)
            {
                var itemEval = expr.Select.MakeElaborator().ElaborateForItem();
                return (output, context) =>
                {
                    try
                    {
                        var value = itemEval(context);
                        if (value is not null)
                        {
                            output.Characters(value.UnicodeStringValue, loc, options);
                        }
                    }
                    catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(expr.Select.Location)))
                    {
                        throw;
                    }
                    return null;
                };
            }
            if (ReferenceEquals(expr.Select.ItemType, BuiltInAtomicType.String)
                && !expr.IsDisableOutputEscaping
                && !Sagain.Value.Cardinality.AllowsZero(expr.Cardinality))
            {
                // Try to stream the value direct to the serializer where possible
                // Note: see bug 4944, which is why we don't use this path if the select
                //       expression might return an empty sequence.
                var pushEval = expr.Select.MakeElaborator().ElaborateForPush();
                return (output, context) =>
                {
                    try
                    {
                        IOutputter streamer = new TextNodeOutputStreamer(output, loc, options);
                        return pushEval(streamer, context);
                    }
                    catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(expr.Select.Location)))
                    {
                        throw;
                    }
                };
            }
            var contentEval = expr.Select.MakeElaborator().ElaborateForUnicodeString(true);
            return (output, context) =>
            {
                try
                {
                    output.Characters(contentEval(context)!, loc, options);
                }
                catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(expr.Select.Location)))
                {
                    throw;
                }
                return null;
            };
        }

        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (ValueOf)Expression;
            var contentEval = expr.Select.MakeElaborator().ElaborateForItem();
            var noNodeIfEmpty = expr.IsNoNodeIfEmpty;
            var doe = expr.IsDisableOutputEscaping;
            return context =>
            {
                try
                {
                    return MakeTextNode(contentEval(context), noNodeIfEmpty, doe, context);
                }
                catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(expr.Select.Location)))
                {
                    throw;
                }
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("valueOf", this);
        var flags = "";
        if (IsDisableOutputEscaping)
        {
            flags += "d";
        }
        if (ReceiverOption.Contains(Options, ReceiverOption.NoSpecialChars))
        {
            flags += "S";
        }
        if (IsNoNodeIfEmpty)
        {
            flags += "e";
        }
        if (IsLocal)
        {
            flags += "l";
        }
        if (flags.Length != 0)
        {
            output.EmitAttribute("flags", flags);
        }
        output.SetChildRole("select");
        Select.Export(output);
        output.EndElement();
    }

    // An outputter that streams the text node to the destination as it comes, rather than
    // evaluating it first as a string in memory.
    private sealed class TextNodeOutputStreamer(IOutputter output, ILocation instructionLoc, int options)
        : ProxyOutputter(output)
    {
        public override void Append(IItem item) =>
            NextOutputter.Characters(item.UnicodeStringValue, instructionLoc, options);

        public override void Append(IItem item, ILocation location, int properties)
        {
            var loc = location.LineNumber == -1 ? instructionLoc : location;
            NextOutputter.Characters(item.UnicodeStringValue, loc, properties | options);
        }

        public override IUniStringConsumer GetStringReceiver(bool asTextNode, ILocation loc)
        {
            var location = loc.LineNumber == -1 ? instructionLoc : loc;
            return NextOutputter.GetStringReceiver(true, location);
        }
    }
}
