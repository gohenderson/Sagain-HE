// Ported from net/sf/saxon/query/XQueryParser.java (Saxon-HE 13.1) (in part).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Serialize.CharCode;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Query;

// The node constructors: computed (element {...} {...}) and direct (<a b="{...}">...</a>).
internal partial class XQueryParser
{
    private static readonly HashSet<string> ReservedNames =
    [
        "and", "case", "div", "else", "eq", "except", "follows", "follows-or-is",
        "for", "ge", "gt", "idiv", "intersect", "is", "is-not", "le", "let", "lt", "mod", "ne", "or", "otherwise",
        "precedes", "precedes-or-is", "return", "satisfies", "to", "union", "where", "while",
    ];

    /// <inheritdoc/>
    /// <remarks>The Java also allows <c>update map</c> and <c>update array</c> (XQuery 4.0's deep
    /// update), which aren't ported.</remarks>
    protected override bool IsMaybeNamedConstructor()
    {
        var kind = Tokenizer.CurrentName();
        if (Tokenizer.PeekAhead() is not NameToken ahead)
        {
            return false;
        }
        var qname = ahead.Value;
        return kind switch
        {
            "element" or "attribute" or "processing-instruction" or "namespace" =>
                !(LanguageVersion >= 40 && ReservedNames.Contains(qname)),
            _ => false,
        };
    }

    /// <inheritdoc/>
    protected override Expression ParseComputedNodeConstructor()
    {
        var offset = Tokenizer.CurrentTokenStartOffset;
        var nodeKind = ReadName();
        if (Tokenizer.CurrentToken == Token.LCurly)
        {
            return nodeKind switch
            {
                "document" => ParseDocumentConstructor(offset),
                "element" => ParseComputedElementConstructor(offset),
                "attribute" => ParseComputedAttributeConstructor(offset),
                "text" => ParseTextNodeConstructor(offset),
                "comment" => ParseCommentConstructor(offset),
                "processing-instruction" => ParseProcessingInstructionConstructor(offset),
                "namespace" => ParseNamespaceConstructor(offset),
                _ => Failure("Unrecognized keyword '" + nodeKind + "' before {...} "),
            };
        }
        string? name = null;
        StructuredQName? qName = null;
        switch (nodeKind)
        {
            case "element":
            case "attribute":
                if (Tokenizer.CurrentToken == Token.Hash && LanguageVersion >= 40)
                {
                    qName = ParseEQName();
                }
                else
                {
                    name = ExpectName();
                    if (LanguageVersion >= 40)
                    {
                        CheckUnreserved(name);
                    }
                }
                break;
            case "namespace":
            case "processing-instruction":
                if (Tokenizer.CurrentToken == Token.Hash && LanguageVersion >= 40)
                {
                    NextToken();
                    name = ExpectName();
                }
                else
                {
                    name = ExpectName();
                    if (LanguageVersion >= 40)
                    {
                        CheckUnreserved(name);
                    }
                }
                break;
            default:
                Grumble("Unknown constructor for named node: " + nodeKind);
                return new ErrorExpression();
        }
        return nodeKind switch
        {
            "element" => ParseNamedElementConstructor(name, qName, offset),
            "attribute" => ParseNamedAttributeConstructor(name, qName, offset),
            "namespace" => ParseNamedNamespaceConstructor(name!, offset),
            "processing-instruction" => ParseNamedProcessingInstructionConstructor(name!, offset),
            _ => Failure("Unknown constructor for named node: " + nodeKind),
        };
    }

    private ErrorExpression Failure(string message)
    {
        Grumble(message);
        return new ErrorExpression();
    }

    private void CheckUnreserved(string name)
    {
        if (ReservedNames.Contains(name))
        {
            Grumble("Keyword `" + name + "` is reserved in XQuery 4.0 - it needs to be written in quotes");
        }
    }

    /// <inheritdoc/>
    protected override Expression ParseDirectPIConstructor()
    {
        var token = (DirectProcessingInstructionConstructorToken)Tokenizer.CurrentToken;
        var body = token.Content;
        var firstSpace = -1;
        for (var i = 0; i < body.Length; i++)
        {
            if (Whitespace.IsWhite(body[i]))
            {
                firstSpace = i;
                break;
            }
        }
        string target;
        var data = "";
        if (firstSpace < 0)
        {
            target = body;
        }
        else
        {
            target = body.Substring(0, firstSpace);
            firstSpace++;
            while (firstSpace < body.Length && " \t\r\n".IndexOf(body[firstSpace]) >= 0)
            {
                firstSpace++;
            }
            data = body.Substring(firstSpace);
        }
        if (!NameChecker.IsValidNCName(target))
        {
            Grumble("Invalid processing instruction name " + Err.Wrap(target));
        }
        if (string.Equals(target, "xml", StringComparison.OrdinalIgnoreCase))
        {
            Grumble("A processing instruction must not be named 'xml' in any combination of upper and lower case");
        }
        var instruction = new Expr.Instruct.ProcessingInstruction(new StringLiteral(target))
        {
            Select = new StringLiteral(data),
        };
        SetLocation(instruction);
        NextToken();
        return MakeTracer(instruction, null);
    }

    private DocumentInstr ParseDocumentConstructor(int offset)
    {
        NextToken();
        Expression content;
        if (Tokenizer.CurrentToken == Token.RCurly && LanguageVersion >= 31)
        {
            content = Literal.MakeEmptySequence();
        }
        else
        {
            content = ParseExpression();
        }
        ReadToken(Token.RCurly);
        var doc = new DocumentInstr(false, null);
        if (!Module.IsPreserveNamespaces)
        {
            content = new CopyOf(content, false, Validation.Preserve, null, true);
        }
        doc.SetValidationAction(Module.ConstructionMode, null);
        doc.ContentExpression = content;
        SetLocation(doc, offset);
        return doc;
    }

    private Expression ParseComputedElementConstructor(int offset)
    {
        NextToken();
        var name = ParseExpression();
        ReadToken(Token.RCurly);
        ReadToken(Token.LCurly);
        Expression? content = null;
        if (Tokenizer.CurrentToken != Token.RCurly)
        {
            content = ParseExpression();
            if (content is ElementCreator ec && ec.SchemaType is null)
            {
                ec.SetValidationAction(Validation.Preserve, null);
            }
            Expect(Token.RCurly);
        }
        NextToken();
        if (name is Literal lit)
        {
            var vName = lit.GroundedValue;
            INodeName elemName;
            if (vName is StringValue sv && vName is not AnyUriValue)
            {
                var lex = sv.StringValue;
                try
                {
                    var oldQP = QNameParser!;
                    QNameParser = oldQP.WithUnescaper(null);
                    elemName = MakeNodeName(lex, true);
                    QNameParser = oldQP;
                    elemName.ObtainFingerprint(StaticContext.Configuration.NamePool);
                }
                catch (XPathException staticError)
                {
                    if (staticError.HasErrorCode("XPST0008", "XPST0081"))
                    {
                        staticError.SetErrorCode("XQDY0074");
                    }
                    else if (staticError.HasErrorCode("XPST0003"))
                    {
                        Grumble("Invalid QName in element constructor: " + lex, "XQDY0074", offset);
                        return new ErrorExpression();
                    }
                    staticError.SetLocation(MakeLocation());
                    staticError.IsStaticError = false;
                    return new ErrorExpression(staticError);
                }
            }
            else if (vName is QualifiedNameValue qnv)
            {
                elemName = new FingerprintedQName("", qnv.NamespaceUri, qnv.LocalName);
                elemName.ObtainFingerprint(StaticContext.Configuration.NamePool);
            }
            else
            {
                Grumble("Element name must be either a string or a QName", "XPTY0004", offset);
                return new ErrorExpression();
            }
            var inst = new FixedElement(elemName, Module.ActiveNamespaceBindings, Module.IsInheritNamespaces,
                                        true, null, Module.ConstructionMode);
            content ??= Literal.MakeEmptySequence();
            if (!Module.IsPreserveNamespaces)
            {
                content = new CopyOf(content, false, Validation.Preserve, null, true);
            }
            inst.ContentExpression = content;
            SetLocation(inst, offset);
            return MakeTracer(inst, elemName.StructuredQName);
        }
        else
        {
            // The Java makes a NamespaceResolverWithDefault here, which it doesn't use.
            var inst = new ComputedElement(name, null, null, Module.ConstructionMode, Module.IsInheritNamespaces, true);
            SetLocation(inst);
            content ??= Literal.MakeEmptySequence();
            if (!Module.IsPreserveNamespaces)
            {
                content = new CopyOf(content, false, Validation.Preserve, null, true);
            }
            inst.ContentExpression = content;
            SetLocation(inst, offset);
            return MakeTracer(inst, null);
        }
    }

    private Expression ParseNamedElementConstructor(string? name, StructuredQName? qName, int offset)
    {
        INodeName nodeName;
        if (qName is null)
        {
            nodeName = MakeNodeName(name!, true);
            NextToken();
        }
        else
        {
            nodeName = new FingerprintedQName(qName, StaticContext.Configuration.NamePool);
        }
        Expression? content = null;
        ReadToken(Token.LCurly);
        if (Tokenizer.CurrentToken != Token.RCurly)
        {
            content = ParseExpression();
            Expect(Token.RCurly);
        }
        NextToken();
        var el2 = new FixedElement(nodeName, Module.ActiveNamespaceBindings, Module.IsInheritNamespaces,
                                   true, null, Module.ConstructionMode);
        SetLocation(el2, offset);
        content ??= Literal.MakeEmptySequence();
        if (!Module.IsPreserveNamespaces)
        {
            content = new CopyOf(content, false, Validation.Preserve, null, true);
        }
        el2.ContentExpression = content;
        return MakeTracer(el2, nodeName.StructuredQName);
    }

    private Expression ParseComputedAttributeConstructor(int offset)
    {
        NextToken();
        var name = ParseExpression();
        ReadToken(Token.RCurly);
        ReadToken(Token.LCurly);
        Expression? content = null;
        if (Tokenizer.CurrentToken != Token.RCurly)
        {
            content = ParseExpression();
            Expect(Token.RCurly);
        }
        NextToken();
        if (name is Literal lit)
        {
            var vName = lit.GroundedValue;
            if (vName is StringValue sv && vName is not AnyUriValue)
            {
                var lex = sv.StringValue;
                if (lex == "xmlns" || lex.StartsWith("xmlns:", StringComparison.Ordinal))
                {
                    Grumble("Cannot create a namespace using an attribute constructor", "XQDY0044", offset);
                }
                INodeName attributeName;
                try
                {
                    var oldQP = QNameParser!;
                    QNameParser = oldQP.WithUnescaper(null);
                    attributeName = MakeNodeName(lex, false);
                    QNameParser = oldQP;
                }
                catch (XPathException staticError)
                {
                    staticError.SetLocation(MakeLocation());
                    if (staticError.HasErrorCode("XPST0008", "XPST0081"))
                    {
                        staticError.SetErrorCode("XQDY0074");
                    }
                    else if (staticError.HasErrorCode("XPST0003"))
                    {
                        Grumble("Invalid QName in attribute constructor: " + lex, "XQDY0074", offset);
                        return new ErrorExpression();
                    }
                    throw;
                }
                if (attributeName.Prefix.Length == 0 && !attributeName.HasUri(NamespaceUri.Null))
                {
                    attributeName = new FingerprintedQName("_", attributeName.NamespaceUri, attributeName.LocalPart,
                                                           attributeName.Fingerprint);
                }
                var fatt = new FixedAttribute(attributeName, Validation.Strip, null);
                fatt.SetRejectDuplicates();
                MakeSimpleContent(content, fatt, offset);
                return MakeTracer(fatt, null);
            }
            if (vName is QNameValue qnv)
            {
                var attributeName = new FingerprintedQName(qnv.Prefix, qnv.NamespaceUri, qnv.LocalName);
                attributeName.ObtainFingerprint(StaticContext.Configuration.NamePool);
                var fatt = new FixedAttribute(attributeName, Validation.Strip, null);
                fatt.SetRejectDuplicates();
                MakeSimpleContent(content, fatt, offset);
                return MakeTracer(fatt, null);
            }
        }
        var att = new ComputedAttribute(name, null, Validation.Strip, null, true);
        att.SetRejectDuplicates();
        MakeSimpleContent(content, att, offset);
        return MakeTracer(att, null);
    }

    private Expression ParseNamedAttributeConstructor(string? attName, StructuredQName? qName, int offset)
    {
        string? warningMessage = null;
        INodeName attributeName;
        if (qName is null)
        {
            if (attName == "xmlns" || attName!.StartsWith("xmlns:", StringComparison.Ordinal))
            {
                warningMessage = "Cannot create a namespace declaration using an attribute constructor";
            }
            attributeName = MakeNodeName(attName!, false);
            NextToken();
        }
        else
        {
            attributeName = new FingerprintedQName(qName, StaticContext.Configuration.NamePool);
        }
        if (!attributeName.HasUri(NamespaceUri.Null) && attributeName.Prefix.Length == 0)
        {
            attributeName = new FingerprintedQName(attributeName.HasUri(NamespaceUri.Xml) ? "xml" : "_",
                                                   attributeName.NamespaceUri, attributeName.LocalPart);
        }
        Expression? attContent = null;
        ReadToken(Token.LCurly);
        if (Tokenizer.CurrentToken != Token.RCurly)
        {
            attContent = ParseExpression();
            Expect(Token.RCurly);
        }
        NextToken();
        if (warningMessage is null)
        {
            var att2 = new FixedAttribute(attributeName, Validation.Strip, null);
            att2.SetRejectDuplicates();
            att2.SetRetainedStaticContext(StaticContext.MakeRetainedStaticContext());
            MakeSimpleContent(attContent, att2, offset);
            return MakeTracer(att2, attributeName.StructuredQName);
        }
        Warning(warningMessage, "XQDY0044");
        return new ErrorExpression(warningMessage, "XQDY0044", false);
    }

    private Expression ParseTextNodeConstructor(int offset)
    {
        NextToken();
        Expression value;
        if (Tokenizer.CurrentToken == Token.RCurly && LanguageVersion >= 31)
        {
            value = Literal.MakeEmptySequence();
        }
        else
        {
            value = ParseExpression();
        }
        ReadToken(Token.RCurly);
        var select = Stringify(value, true, StaticContext);
        var vof = new ValueOf(select, false, true);
        SetLocation(vof, offset);
        return MakeTracer(vof, null);
    }

    private Expression ParseCommentConstructor(int offset)
    {
        NextToken();
        Expression value;
        if (Tokenizer.CurrentToken == Token.RCurly && LanguageVersion >= 31)
        {
            value = Literal.MakeEmptySequence();
        }
        else
        {
            value = ParseExpression();
        }
        ReadToken(Token.RCurly);
        var com = new Comment();
        MakeSimpleContent(value, com, offset);
        return MakeTracer(com, null);
    }

    private Expression ParseProcessingInstructionConstructor(int offset)
    {
        NextToken();
        var name = ParseExpression();
        ReadToken(Token.RCurly);
        ReadToken(Token.LCurly);
        Expression? content = null;
        if (Tokenizer.CurrentToken != Token.RCurly)
        {
            content = ParseExpression();
            Expect(Token.RCurly);
        }
        NextToken();
        var pi = new Expr.Instruct.ProcessingInstruction(name);
        MakeSimpleContent(content, pi, offset);
        return MakeTracer(pi, null);
    }

    private Expression ParseNamedProcessingInstructionConstructor(string target, int offset)
    {
        string? warningMessage = null;
        if (string.Equals(target, "xml", StringComparison.OrdinalIgnoreCase))
        {
            warningMessage = "A processing instruction must not be named 'xml' in any combination of upper and lower case";
        }
        if (!NameChecker.IsValidNCName(target))
        {
            Grumble("Invalid processing instruction name " + Err.Wrap(target));
        }
        Expression piName = new StringLiteral(target);
        Expression? piContent = null;
        NextToken();
        ReadToken(Token.LCurly);
        if (Tokenizer.CurrentToken != Token.RCurly)
        {
            piContent = ParseExpression();
            Expect(Token.RCurly);
        }
        NextToken();
        if (warningMessage is null)
        {
            var pi2 = new Expr.Instruct.ProcessingInstruction(piName);
            MakeSimpleContent(piContent, pi2, offset);
            return MakeTracer(pi2, null);
        }
        Warning(warningMessage, "XQDY0064");
        return new ErrorExpression(warningMessage, "XQDY0064", false);
    }

    private Expression ParseNamespaceConstructor(int offset)
    {
        if (LanguageVersion < 30)
        {
            Grumble("Namespace node constructors require XQuery 3.0");
        }
        NextToken();
        var nameExpr = ParseExpression();
        ReadToken(Token.RCurly);
        ReadToken(Token.LCurly);
        Expression? content = null;
        if (Tokenizer.CurrentToken != Token.RCurly)
        {
            content = ParseExpression();
            Expect(Token.RCurly);
        }
        NextToken();
        var instr = new NamespaceConstructor(nameExpr);
        SetLocation(instr);
        MakeSimpleContent(content, instr, offset);
        return MakeTracer(instr, null);
    }

    private Expression ParseNamedNamespaceConstructor(string prefix, int offset)
    {
        if (LanguageVersion < 30)
        {
            Grumble("Namespace node constructors require XQuery 3.0");
        }
        if (!NameChecker.IsValidNCName(prefix))
        {
            Grumble("Invalid namespace prefix " + Err.Wrap(prefix));
        }
        Expression nsName = new StringLiteral(prefix);
        Expression? nsContent = null;
        NextToken();
        ReadToken(Token.LCurly);
        if (Tokenizer.CurrentToken != Token.RCurly)
        {
            nsContent = ParseExpression();
            Expect(Token.RCurly);
        }
        NextToken();
        var instr = new NamespaceConstructor(nsName);
        MakeSimpleContent(nsContent, instr, offset);
        return MakeTracer(instr, null);
    }

    /// <summary>Sets the content of a text, comment, attribute, processing instruction or namespace
    /// constructor: the strings of the content's atomized items, space-separated.</summary>
    /// <param name="content">The content expression, or null for none.</param>
    /// <param name="inst">The constructor.</param>
    /// <param name="offset">Where it is, for its location.</param>
    protected void MakeSimpleContent(Expression? content, SimpleNodeConstructor inst, int offset)
    {
        if (inst is null)
        {
            throw new ArgumentNullException(nameof(inst));
        }
        inst.Select = content is null ? new StringLiteral(StringValue.EmptyString) : Stringify(content, false, StaticContext);
        SetLocation(inst, offset);
    }

    private Expression ParsePseudoXML(bool allowEndTag)
    {
        var t = Tokenizer;
        Expression exp;
        var offset = t.InputOffset;
        var c = t.NextChar();
        switch (c)
        {
            case '!':
                c = t.NextChar();
                if (c == '-')
                {
                    exp = ParseCommentConstructor();
                }
                else if (c == '[')
                {
                    Grumble("A CDATA section is allowed only in element content");
                    return new ErrorExpression();
                }
                else
                {
                    Grumble("Expected '--' or '[CDATA[' after '<!'");
                    return new ErrorExpression();
                }
                break;
            case '?':
                exp = ParsePIConstructor();
                break;
            case '/':
                if (allowEndTag)
                {
                    var sb = new StringBuilder(16);
                    while (true)
                    {
                        c = t.NextChar();
                        if (c == '>')
                        {
                            break;
                        }
                        if (c == Tokenizer.Nul)
                        {
                            Grumble("Expected '>' after '/'; found end of input");
                        }
                        sb.Append(c);
                    }
                    return new StringLiteral(sb.ToString());
                }
                Grumble("Unmatched XML end tag");
                return new ErrorExpression();
            case Tokenizer.Nul:
                Grumble("End of input encountered while parsing direct constructor");
                return new ErrorExpression();
            default:
                t.UnreadChar();
                exp = ParseDirectElementConstructor(allowEndTag);
                break;
        }
        SetLocation(exp, offset);
        return exp;
    }

    // The Java's record AttributeDetails: a class here, as .NET Framework 4.8 has no init accessors.
    private sealed class AttributeDetails(string lexicalName, string value, int startOffset)
    {
        public string LexicalName { get; } = lexicalName;

        public string Value { get; } = value;

        public int StartOffset { get; } = startOffset;
    }

    /// <inheritdoc/>
    protected override Expression ParseDirectElementConstructor(bool isNested)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep, MakeLocation());
        var t = Tokenizer;
        var pool = StaticContext.Configuration.NamePool;
        var changesContext = false;
        var offset = t.InputOffset - 1;
        char c;
        var buff = new StringBuilder(64);
        var namespaceCount = 0;
        while (true)
        {
            c = t.NextChar();
            if (c is ' ' or '\n' or '\r' or '\t' or '/' or '>')
            {
                break;
            }
            if (c == Tokenizer.Nul)
            {
                Grumble("Found end of input while reading element name in XQuery element constructor");
            }
            buff.Append(c);
        }
        var elname = buff.ToString();
        if (elname.Length == 0)
        {
            Grumble("Expected element name after '<'");
        }
        var lexicalNames = new HashSet<string>();
        var attributes = new List<AttributeDetails>(10);
        while (true)
        {
            c = SkipSpaces(c);
            if (c is '/' or '>')
            {
                break;
            }
            if (c == Tokenizer.Nul)
            {
                Grumble("End of input encountered within element start tag");
            }
            var attOffset = t.InputOffset - 1;
            buff.Clear();
            do
            {
                buff.Append(c);
                c = t.NextChar();
            } while (c != ' ' && c != '\n' && c != '\r' && c != '\t' && c != '=' && c != Tokenizer.Nul);
            var attName = buff.ToString();
            if (!NameChecker.IsQName(StringTool.CodePoints(attName)))
            {
                Grumble("Invalid attribute name " + Err.Wrap(attName, Err.Attribute));
            }
            c = SkipSpaces(c);
            ExpectChar(c, '=');
            c = t.NextChar();
            c = SkipSpaces(c);
            if (c != '"' && c != '\'')
            {
                if (c == Tokenizer.Nul)
                {
                    Grumble("End of input encountered within element start tag");
                }
                else
                {
                    Grumble("Expected ' or \" as attribute delimiter - found '" + c + "'");
                }
            }
            var delim = c;
            var isNamespace = attName == "xmlns" || attName.StartsWith("xmlns:", StringComparison.Ordinal);
            int end;
            attOffset = t.InputOffset;
            if (isNamespace)
            {
                attOffset--;
                end = MakeNamespaceContent(t.Input, t.InputOffset, delim) + 1;
                changesContext = true;
            }
            else
            {
                // The error is raised after the catch block, not in it, and a nearly full stack
                // passes untouched: attribute values nest (ARCHITECTURE.md, "Deep recursion")
                XPathException? scanError = null;
                try
                {
                    end = ScanAttributeContent(delim);
                }
                catch (XPathException err) when (!err.HasBeenReported && err is not XPathException.StackOverflow)
                {
                    scanError = err;
                    end = 0;
                }
                if (scanError is not null)
                {
                    Grumble(scanError.Message);
                }
            }
            if (end >= t.Input.Length)
            {
                Grumble("Reached end of input while processing attributes in start tag");
            }
            var val = t.Input.Substring(attOffset - 1, end - (attOffset - 1));
            var rval = t.Input.Substring(attOffset, end - 1 - attOffset);
            var tail = val;
            int pos;
            while ((pos = tail.IndexOf('\n')) >= 0)
            {
                t.IncrementLineNumber(t.InputOffset - 1 + pos);
                tail = tail.Substring(pos + 1);
            }
            t.InputOffset = end + 1;
            if (isNamespace)
            {
                var sb = new StringBuilder(rval.Length);
                var prevDelim = false;
                var prevOpenCurly = false;
                var prevCloseCurly = false;
                foreach (var n in rval)
                {
                    if (n == delim)
                    {
                        prevDelim = !prevDelim;
                        if (prevDelim)
                        {
                            continue;
                        }
                    }
                    if (n == '{')
                    {
                        prevOpenCurly = !prevOpenCurly;
                        if (prevOpenCurly)
                        {
                            continue;
                        }
                    }
                    else if (prevOpenCurly)
                    {
                        Grumble("Namespace must not contain an unescaped opening brace", "XQST0022");
                    }
                    if (n == '}')
                    {
                        prevCloseCurly = !prevCloseCurly;
                        if (prevCloseCurly)
                        {
                            continue;
                        }
                    }
                    else if (prevCloseCurly)
                    {
                        Grumble("Namespace must not contain an unescaped closing brace", "XPST0003");
                    }
                    sb.Append(n);
                }
                if (prevOpenCurly)
                {
                    Grumble("Namespace must not contain an unescaped opening brace", "XQST0022");
                }
                if (prevCloseCurly)
                {
                    Grumble("Namespace must not contain an unescaped closing brace", "XPST0003");
                }
                rval = sb.ToString();
                var uri = NamespaceUri.Of(UriLiteral(rval));
                if (!StandardUriChecker.Instance.IsValidUri(uri.ToString()))
                {
                    Grumble("Namespace must be a valid URI value", "XQST0046");
                }
                string prefix;
                if (attName == "xmlns")
                {
                    prefix = "";
                    if (uri.Equals(NamespaceUri.Xml))
                    {
                        Grumble("Cannot have the XML namespace as the default namespace", "XQST0070");
                    }
                }
                else
                {
                    prefix = attName.Substring(6);
                    if (prefix == "xml" && !uri.Equals(NamespaceUri.Xml))
                    {
                        Grumble("Cannot bind the prefix 'xml' to a namespace other than the XML namespace", "XQST0070");
                    }
                    else if (uri.Equals(NamespaceUri.Xml) && prefix != "xml")
                    {
                        Grumble("Cannot bind a prefix other than 'xml' to the XML namespace", "XQST0070");
                    }
                    else if (prefix == "xmlns")
                    {
                        Grumble("Cannot use xmlns as a namespace prefix", "XQST0070");
                    }
                    // The Java allows an empty URI under XML 1.1; the port is XML 1.0 only.
                    if (uri.IsEmpty)
                    {
                        Grumble("Namespace URI must not be empty", "XQST0085");
                    }
                }
                namespaceCount++;
                Module.DeclareConstructedNamespace(prefix, uri);
            }
            if (lexicalNames.Contains(attName))
            {
                if (isNamespace)
                {
                    Grumble("Duplicate namespace declaration " + attName, "XQST0071", attOffset);
                }
                else
                {
                    Grumble("Duplicate attribute name " + attName, "XQST0040", attOffset);
                }
            }
            lexicalNames.Add(attName);
            attributes.Add(new AttributeDetails(attName, val, attOffset));
            c = t.Input[t.InputOffset - 1];
            if (!(c is ' ' or '\n' or '\r' or '\t' or '/' or '>'))
            {
                Grumble("There must be whitespace after every attribute except the last");
            }
        }
        StructuredQName qName;
        if (ScanOnly)
        {
            qName = StandardNames.GetStructuredQName(StandardNames.XslElement);
        }
        else
        {
            try
            {
                var parts = NameChecker.GetQNameParts(elname);
                var ns = Module.CheckUriForPrefix(parts[0]);
                if (ns is null)
                {
                    Grumble("Undeclared prefix in element name " + Err.Wrap(elname, Err.Element), "XPST0081", offset);
                }
                qName = new StructuredQName(parts[0], ns!, parts[1]);
            }
            catch (QNameException)
            {
                Grumble("Invalid element name " + Err.Wrap(elname, Err.Element), "XPST0003", offset);
                qName = StandardNames.GetStructuredQName(StandardNames.XslElement);
            }
        }
        var validationMode = Module.ConstructionMode;
        var fqn = new FingerprintedQName(qName.Prefix, qName.NamespaceUri, qName.LocalPart,
                                         pool.AllocateFingerprint(qName.NamespaceUri, qName.LocalPart));
        var elInst = new FixedElement(fqn, Module.ActiveNamespaceBindings, Module.IsInheritNamespaces,
                                      !isNested, null, validationMode);
        SetLocation(elInst, offset);
        var contents = new List<Expression>(10);
        var attFingerprints = new HashSet<int>();
        foreach (var a in attributes)
        {
            var attName = a.LexicalName;
            var attValue = a.Value;
            var attOffset = a.StartOffset;
            if (attName == "xmlns" || attName.StartsWith("xmlns:", StringComparison.Ordinal) || ScanOnly)
            {
                // do nothing: namespaces are handled above, and nothing is made when only scanning
                continue;
            }
            FingerprintedQName? attributeName = null;
            try
            {
                var parts = NameChecker.GetQNameParts(attName);
                var attNamespace = parts[0].Length == 0 ? NamespaceUri.Null : Module.CheckUriForPrefix(parts[0]);
                if (attNamespace is null)
                {
                    Grumble("Undeclared prefix in attribute name " + Err.Wrap(attName, Err.Attribute), "XPST0081", attOffset);
                }
                attributeName = new FingerprintedQName(parts[0], attNamespace!, parts[1]);
                var key = attributeName.ObtainFingerprint(pool);
                if (!attFingerprints.Add(key))
                {
                    Grumble("Duplicate expanded attribute name " + attName, "XQST0040", attOffset);
                }
            }
            catch (QNameException)
            {
                Grumble("Invalid attribute name " + Err.Wrap(attName, Err.Attribute), "XPST0003", attOffset);
            }
            var attInst = new FixedAttribute(attributeName!, Validation.Strip, null);
            SetLocation(attInst);
            Expression select;
            try
            {
                select = MakeAttributeContent(attValue, attOffset);
            }
            catch (XPathException err) when (StackGuard.PassOn(err.AsStaticError()))
            {
                throw;
            }
            attInst.SetRetainedStaticContext(StaticContext.MakeRetainedStaticContext());
            attInst.Select = select;
            attInst.SetRejectDuplicates();
            SetLocation(attInst);
            contents.Add(MakeTracer(attInst, attributeName!.StructuredQName));
        }
        if (c == '/')
        {
            ExpectChar(t.NextChar(), '>');
        }
        else
        {
            ReadElementContent(elname, contents);
        }
        var elk = new Expression[contents.Count];
        for (var i = 0; i < contents.Count; i++)
        {
            if (validationMode != Validation.Strip)
            {
                contents[i].SuppressValidation(validationMode);
            }
            elk[i] = contents[i];
        }
        var block = new Block(elk);
        if (changesContext)
        {
            block.SetRetainedStaticContext(StaticContext.MakeRetainedStaticContext());
        }
        elInst.ContentExpression = block;
        for (var n = 0; n < namespaceCount; n++)
        {
            Module.UndeclareNamespace();
        }
        if (!isNested)
        {
            t.Restart();
        }
        return MakeTracer(elInst, qName);
    }

    private int ScanAttributeContent(char delimiter)
    {
        var t = Tokenizer;
        while (true)
        {
            var c = t.NextChar();
            if (c == Tokenizer.Nul)
            {
                Grumble("Unclosed attribute in element constructor");
                return t.Input.Length;
            }
            if (c == delimiter)
            {
                if (t.PeekChar() == delimiter)
                {
                    t.NextChar();
                }
                else
                {
                    return t.InputOffset;
                }
            }
            else if (c == '{' && t.PeekChar() != '{')
            {
                var offset = t.InputOffset;
                t.StartEmbeddedExpression();
                if (t.CurrentToken != Token.Eof)
                {
                    var savedScanOnly = ScanOnly;
                    ScanOnly = true;
                    ParseExpression();
                    ScanOnly = savedScanOnly;
                    Expect(Token.Eof);
                }
                if (t.InputOffset >= t.Input.Length)
                {
                    Grumble("Embedded expression not terminated", "XPST0003", offset);
                }
                t.EndEmbeddedExpression();
            }
        }
    }

    private Expression MakeAttributeContent(string avt, int offset)
    {
        var components = new List<Expression>();
        var currentPart = new StringBuilder();
        var delimiter = avt[0];
        var pos = 1;
        while (true)
        {
            var c = avt[pos++];
            if (c == delimiter)
            {
                if (pos == avt.Length)
                {
                    if (currentPart.Length > 0)
                    {
                        AddStringComponent(components, currentPart.ToString(), 0, currentPart.Length);
                        currentPart.Clear();
                    }
                    var result = SystemFunction.MakeCall("concat", StaticContext.MakeRetainedStaticContext(), components.ToArray());
                    SetLocation(result, offset);
                    return result;
                }
                currentPart.Append(delimiter);
                pos++;
            }
            else if (c == Tokenizer.Nul)
            {
                Grumble("Unclosed attribute in element constructor");
                return new ErrorExpression();
            }
            else if (c == '{')
            {
                if (avt[pos] == '{')
                {
                    currentPart.Append('{');
                    pos++;
                }
                else
                {
                    if (currentPart.Length > 0)
                    {
                        AddStringComponent(components, currentPart.ToString(), 0, currentPart.Length);
                        currentPart.Clear();
                    }
                    var savedTokenizer = Tokenizer;
                    var t = new Tokenizer
                    {
                        IsXQuery = true,
                        LanguageLevel = savedTokenizer.LanguageLevel,
                    };
                    SetTokenizer(t);
                    t.SetFinishCondition(Tokenizer.ClosingCurly);
                    t.Tokenize(avt, pos, avt.Length);
                    if (t.CurrentToken != Token.Eof)
                    {
                        var exp = ParseExpression();
                        var rscSJ = new RetainedStaticContext(StaticContext);
                        var fnSJ = SystemFunction.MakeCall("string-join", rscSJ, exp, new StringLiteral(StringValue.SingleSpace));
                        ExpressionTool.CopyLocationInfo(exp, fnSJ);
                        components.Add(fnSJ);
                        Expect(Token.Eof);
                    }
                    pos = t.InputOffset + 1;
                    SetTokenizer(savedTokenizer);
                }
            }
            else if (c == '}')
            {
                if (avt[pos] == '}')
                {
                    currentPart.Append('}');
                    pos++;
                }
                else
                {
                    Grumble("Closing brace ('}') in direct element constructor must be doubled");
                }
            }
            else
            {
                currentPart.Append(c);
            }
        }
    }

    private void AddStringComponent(List<Expression> components, string avt, int start, int end)
    {
        if (start >= end)
        {
            return;
        }
        var sb = new StringBuilder(end - start);
        for (var i = start; i < end; i++)
        {
            var c = avt[i];
            switch (c)
            {
                case '&':
                    {
                        var semic = avt.IndexOf(';', i);
                        if (semic < 0)
                        {
                            Grumble("No closing ';' found for entity or character reference");
                        }
                        else
                        {
                            var entity = avt.Substring(i + 1, semic - i - 1);
                            sb.Append(new Unescaper(StaticContext.Configuration.ValidCharacterChecker).AnalyzeEntityReference(entity));
                            i = semic;
                        }
                        break;
                    }
                case '<':
                    Grumble("The < character must not appear in attribute content");
                    break;
                case '\n':
                case '\t':
                    sb.Append(' ');
                    break;
                case '\r':
                    sb.Append(' ');
                    if (i + 1 < end && avt[i + 1] == '\n')
                    {
                        i++;
                    }
                    break;
                default:
                    sb.Append(c);
                    break;
            }
        }
        components.Add(new StringLiteral(sb.ToString()));
    }

    private static int MakeNamespaceContent(string avt, int start, char terminator)
    {
        var last = start;
        var len = avt.Length;
        while (last < len)
        {
            var i2 = avt.IndexOf(terminator, last);
            if (i2 < 0)
            {
                var e = new XPathException("Namespace declaration is not properly terminated")
                {
                    IsStaticError = true,
                };
                throw e;
            }
            if (i2 + 1 < avt.Length && avt[i2 + 1] == terminator)
            {
                last = i2 + 2;
            }
            else
            {
                last = i2;
                break;
            }
        }
        return last;
    }

    private void ReadElementContent(string startTag, List<Expression> components)
    {
        var t = Tokenizer;
        var charChecker = StaticContext.Configuration.ValidCharacterChecker;
        var afterEnclosedExpr = false;
        while (true)
        {
            var text = new StringBuilder(64);
            char c;
            var containsEntities = false;
            while (true)
            {
                c = t.NextChar();
                if (c == '<')
                {
                    if (t.NextChar() == '!')
                    {
                        if (t.NextChar() == '[')
                        {
                            ReadCDATASection(text);
                            containsEntities = true;
                            continue;
                        }
                        t.UnreadChar();
                        t.UnreadChar();
                    }
                    else
                    {
                        t.UnreadChar();
                    }
                    break;
                }
                if (c == '&')
                {
                    text.Append(ReadEntityReference());
                    containsEntities = true;
                }
                else if (c == '}')
                {
                    c = t.NextChar();
                    if (c != '}')
                    {
                        Grumble("'}' must be written as '}}' within element content");
                    }
                    text.Append(c);
                }
                else if (c == '{')
                {
                    if (t.PeekChar() == '{')
                    {
                        text.Append('{');
                        t.NextChar();
                    }
                    else
                    {
                        break;
                    }
                }
                else if (c == Tokenizer.Nul)
                {
                    Grumble("Reached end of input while reading XQuery element content");
                }
                else
                {
                    if (!charChecker(c) && !Utf16CharacterSet.IsSurrogate(c))
                    {
                        Grumble("Character code " + c + " is not a valid XML character");
                    }
                    text.Append(c);
                }
            }
            var textStr = text.ToString();
            if (textStr.Length > 0 &&
                (containsEntities | Module.IsPreserveBoundarySpace ||
                 !Whitespace.IsAllWhite(StringView.Of(textStr))))
            {
                var inst = new ValueOf(new StringLiteral(new StringValue(textStr)), false, false);
                SetLocation(inst);
                components.Add(inst);
                afterEnclosedExpr = false;
            }
            if (c == '<')
            {
                var exp = ParsePseudoXML(true);
                if (exp is StringLiteral sl)
                {
                    var endTag = sl.Stringify();
                    if (Whitespace.IsWhite(endTag[0]))
                    {
                        Grumble("End tag contains whitespace before the name");
                    }
                    endTag = Whitespace.Trim(endTag);
                    if (endTag == startTag)
                    {
                        return;
                    }
                    Grumble("End tag </" + endTag + "> does not match start tag <" + startTag + '>', "XQST0118");
                }
                else
                {
                    components.Add(exp);
                }
            }
            else
            {
                if (afterEnclosedExpr)
                {
                    var previousComponent = components[components.Count - 1];
                    var previousItemType = previousComponent.GetStaticUType(UType.Any);
                    var previousComponentIsNodeTest = UType.XNode.Subsumes(previousItemType);
                    if (!previousComponentIsNodeTest)
                    {
                        // Add a zero-length text node, so that adjacent atomic values are separated
                        // by a space only within one enclosed expression.
                        var inst = new ValueOf(new StringLiteral(StringValue.EmptyString), false, false);
                        SetLocation(inst);
                        components.Add(inst);
                    }
                }
                t.StartEmbeddedExpression();
                if (t.CurrentToken != Token.Eof)
                {
                    var exp = ParseExpression();
                    if (!Module.IsPreserveNamespaces)
                    {
                        exp = new CopyOf(exp, false, Validation.Preserve, null, true);
                    }
                    components.Add(exp);
                    Expect(Token.Eof);
                }
                t.EndEmbeddedExpression();
                afterEnclosedExpr = true;
            }
        }
    }

    private Expr.Instruct.ProcessingInstruction ParsePIConstructor()
    {
        var t = Tokenizer;
        var pi = new StringBuilder(64);
        var firstSpace = -1;
        while (!(pi.Length >= 2 && pi[pi.Length - 2] == '?' && pi[pi.Length - 1] == '>'))
        {
            var c = t.NextChar();
            if (c == Tokenizer.Nul)
            {
                Grumble("Found end of input while reading processing instruction constructor");
            }
            if (firstSpace < 0 && " \t\r\n".IndexOf(c) >= 0)
            {
                firstSpace = pi.Length;
            }
            pi.Append(c);
        }
        pi.Length -= 2;
        string target;
        var data = "";
        if (firstSpace < 0)
        {
            target = pi.ToString();
        }
        else
        {
            target = pi.ToString(0, firstSpace);
            firstSpace++;
            while (firstSpace < pi.Length && " \t\r\n".IndexOf(pi[firstSpace]) >= 0)
            {
                firstSpace++;
            }
            data = pi.ToString(firstSpace, pi.Length - firstSpace);
        }
        if (!NameChecker.IsValidNCName(target))
        {
            Grumble("Invalid processing instruction name " + Err.Wrap(target));
        }
        if (string.Equals(target, "xml", StringComparison.OrdinalIgnoreCase))
        {
            Grumble("A processing instruction must not be named 'xml' in any combination of upper and lower case");
        }
        var instruction = new Expr.Instruct.ProcessingInstruction(new StringLiteral(target))
        {
            Select = new StringLiteral(data),
        };
        SetLocation(instruction);
        return instruction;
    }

    private void ReadCDATASection(StringBuilder cdata)
    {
        var t = Tokenizer;
        foreach (var expected in "CDATA[")
        {
            ExpectChar(t.NextChar(), expected);
        }
        // The Java tests the whole buffer (including any text before the section) for "]]>".
        while (!(cdata.Length >= 3 && cdata[cdata.Length - 3] == ']' && cdata[cdata.Length - 2] == ']' && cdata[cdata.Length - 1] == '>'))
        {
            var cc = t.NextChar();
            if (cc == Tokenizer.Nul)
            {
                Grumble("No closing ']]>' found for CDATA section");
            }
            cdata.Append(cc);
        }
        cdata.Length -= 3;
    }

    private Comment ParseCommentConstructor()
    {
        var t = Tokenizer;
        var c = t.NextChar();
        ExpectChar(c, '-');
        var comment = new StringBuilder(256);
        while (!(comment.Length >= 2 && comment[comment.Length - 2] == '-' && comment[comment.Length - 1] == '-'))
        {
            var cc = t.NextChar();
            if (cc == Tokenizer.Nul)
            {
                Grumble("Reached end of input while reading XML comment constructor");
            }
            comment.Append(cc);
        }
        if (t.NextChar() != '>')
        {
            Grumble("'--' is not permitted in an XML comment");
        }
        var commentText = comment.ToString(0, comment.Length - 2);
        var instruction = new Comment
        {
            Select = new StringLiteral(new StringValue(commentText)),
        };
        SetLocation(instruction);
        return instruction;
    }

    /// <summary>
    /// Converts a constructor's content to a string: the atomized items, converted to strings and
    /// joined with single spaces.
    /// </summary>
    /// <param name="exp">The content.</param>
    /// <param name="noNodeIfEmpty">Whether an empty content gives an empty sequence (no node) rather than "".</param>
    /// <param name="env">The static context.</param>
    /// <returns>The expression giving the string.</returns>
    public static Expression Stringify(Expression exp, bool noNodeIfEmpty, IStaticContext env)
    {
        if (exp is null || env is null)
        {
            throw new ArgumentNullException(exp is null ? nameof(exp) : nameof(env));
        }
        if (exp is StringLiteral)
        {
            return exp;
        }
        if (exp.LocalRetainedStaticContext is null)
        {
            exp.SetRetainedStaticContext(env.MakeRetainedStaticContext());
        }
        exp = Atomizer.MakeAtomizer(exp, null);
        exp = new AtomicSequenceConverter(exp, BuiltInAtomicType.String);
        exp = SystemFunction.MakeCall("string-join", exp.RetainedStaticContext, exp, new StringLiteral(StringValue.SingleSpace));
        if (noNodeIfEmpty)
        {
            ((StringJoin)((SystemFunctionCall)exp).TargetFunction).ReturnEmptyIfEmpty = true;
        }
        return exp;
    }

    private string ReadEntityReference()
    {
        var t = Tokenizer;
        var sb = new StringBuilder(64);
        while (true)
        {
            var c = t.NextChar();
            if (c == ';')
            {
                break;
            }
            if (c == Tokenizer.Nul)
            {
                Grumble("No closing ';' found for entity or character reference");
                return "";
            }
            sb.Append(c);
        }
        return new Unescaper(StaticContext.Configuration.ValidCharacterChecker).AnalyzeEntityReference(sb.ToString());
    }

    private char SkipSpaces(char c)
    {
        while (c is ' ' or '\n' or '\r' or '\t')
        {
            c = Tokenizer.NextChar();
        }
        return c;
    }

    private void ExpectChar(char actual, char expected)
    {
        if (actual != expected)
        {
            Grumble("Expected '" + expected + "', found " + (actual == Tokenizer.Nul ? "end of input" : "'" + actual + "'"));
        }
    }
}
