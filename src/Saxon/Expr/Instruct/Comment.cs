// Ported from net/sf/saxon/expr/instruct/Comment.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Type.GNode;

namespace Sagain.Expr.Instruct;

/// <summary>An instruction that constructs a comment node (XQuery's <c>comment {...}</c>, XSLT's <c>xsl:comment</c>).</summary>
internal sealed class Comment : SimpleNodeConstructor
{
    private static readonly UnicodeString TwoHyphensString = new Twine8(StringConstants.TwoHyphens.ToArray());

    /// <inheritdoc/>
    public override int InstructionNameCode => StandardNames.XslComment;

    /// <inheritdoc/>
    public override IItemType ItemType => NodeKindType.Comment;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new Comment();
        ExpressionTool.CopyLocationInfo(this, exp);
        exp.Select = Select.Copy(rebindings);
        return exp;
    }

    /// <inheritdoc/>
    public override void LocalTypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextItemType)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        if (Select is Literal lit)
        {
            var s = lit.GroundedValue.UnicodeStringValue;
            var s2 = CheckContent(s, visitor.StaticContext.MakeEarlyEvaluationContext());
            if (!s2.Equals(s))
            {
                Select = new StringLiteral(s2);
            }
        }
    }

    /// <inheritdoc/>
    public override void ProcessValue(UnicodeString value, IOutputter output, IXPathContext context)
    {
        var comment = CheckContent(value, context);
        (output ?? throw new ArgumentNullException(nameof(output))).Comment(comment, Location, ReceiverOption.None);
    }

    /// <inheritdoc/>
    public override UnicodeString CheckContent(UnicodeString data, IXPathContext context)
    {
        if (IsXslt)
        {
            return CheckContentXslt(data);
        }
        try
        {
            return CheckContentXQuery(data);
        }
        catch (XPathException err) when (StackGuard.PassOn(err.WithXPathContext(context).WithLocation(Location)))
        {
            throw;
        }
    }

    /// <summary>Makes a comment's text valid, as XSLT does: a space after each hyphen followed by a hyphen, and at the end after a hyphen.</summary>
    /// <param name="comment">The text.</param>
    public static UnicodeString CheckContentXslt(UnicodeString comment)
    {
        if (comment is null)
        {
            throw new ArgumentNullException(nameof(comment));
        }
        if (Invalidity(comment) is not null)
        {
            long hh;
            while ((hh = comment.IndexOf(TwoHyphensString, 0)) >= 0)
            {
                comment = comment.Substring(0, hh + 1).Concat(StringConstants.SingleSpace).Concat(comment.Substring(hh + 1));
            }
            if (comment.CodePointAt(comment.Length - 1) == '-')
            {
                comment = comment.Concat(StringConstants.SingleSpace);
            }
        }
        return comment;
    }

    /// <summary>Checks a comment's text, as XQuery does.</summary>
    /// <param name="comment">The text.</param>
    /// <exception cref="XPathException">It has "--" or ends with "-" (XQDY0072).</exception>
    public static UnicodeString CheckContentXQuery(UnicodeString comment)
    {
        var message = Invalidity(comment ?? throw new ArgumentNullException(nameof(comment)));
        if (message is not null)
        {
            throw new XPathException(message, "XQDY0072");
        }
        return comment;
    }

    private static string? Invalidity(UnicodeString comment)
    {
        if (comment.IndexOf(TwoHyphensString, 0) >= 0)
        {
            return "Invalid characters (--) in comment";
        }
        if (!comment.IsEmpty && comment.CodePointAt(comment.Length - 1) == '-')
        {
            return "Comment cannot end in '-'";
        }
        return null;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new CommentElaborator();

    private sealed class CommentElaborator : SimpleNodePushElaborator
    {
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (Comment)Expression;
            var loc = expr.Location;
            var contentEval = expr.Select.MakeElaborator().ElaborateForUnicodeString(true);
            if (expr.IsXslt)
            {
                return (output, context) =>
                    {
                        output.Comment(CheckContentXslt(contentEval(context)!), loc, ReceiverOption.None);
                        return null;
                    };
            }
            return (output, context) =>
            {
                var content = contentEval(context)!;
                CheckContentXQuery(content);
                output.Comment(content, loc, ReceiverOption.None);
                return null;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("comment", this);
        if (IsLocal)
        {
            output.EmitAttribute("flags", "l");
        }
        Select.Export(output);
        output.EndElement();
    }
}
