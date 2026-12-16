// Ported from net/sf/saxon/lib/StandardDiagnostics.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;
using Sagain.Api;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Trans.Rules;
using Sagain.Tree;
using Sagain.Tree.Util;
using Sagain.Value;

namespace Sagain.Lib;

/// <summary>
/// The diagnostics shared by <see cref="StandardErrorReporter"/> and similar classes: where an
/// error is, what the instruction is called, the stack trace after a dynamic error, and
/// word-wrapping of messages.
/// </summary>
/// <remarks>
/// Not ported: <c>formatListOfOffendingNodes</c>, for schema assertions (Saxon-EE), and the
/// locations that are a DOM node (<c>DOMLocator</c>) or a <c>ValidationException</c>, which
/// isn't a location in the port. The values of local variables in a stack trace come from
/// <c>SlotManager.showStackFrame</c>, which does nothing in Saxon-HE, so it isn't called.
/// </remarks>
internal class StandardDiagnostics
{
    /// <summary>
    /// A stack trace showing the call path to a dynamic context. The format isn't defined, and
    /// may change.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <returns>One line for each entry on the context stack, each ending with a newline.</returns>
    public static string StackTrace(IXPathContext context)
    {
        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        var logger = new StandardLogger(writer);
        new StandardDiagnostics().LogStackTrace(context, logger, 2);
        return writer.ToString().Replace("\r", "");
    }

    /// <summary>
    /// Text saying where something is: the element and attribute, the node, the instruction
    /// or the component, then the line, column and module, ending with ':'.
    /// </summary>
    /// <param name="loc">The location, or null.</param>
    /// <returns>The text, such as "at xsl:value-of on line 3 column 6 of test.xsl:".</returns>
    public static string GetLocationMessageText(ILocation? loc)
    {
        var locMessage = "";
        string? systemId = null;
        INodeInfo? node = null;
        string? nodeMessage = null;
        var lineNumber = -1;
        loc ??= Loc.None;
        if (loc is XPathParser.NestedLocation nested)
        {
            loc = nested.ContainingLocation;
        }
        if (loc is AttributeLocation saLoc)
        {
            nodeMessage = "in " + saLoc.ElementName?.DisplayName;
            if (saLoc.AttributeName is not null)
            {
                nodeMessage += "/@" + saLoc.AttributeName;
            }
            nodeMessage += ' ';
        }
        else if (loc is INodeInfo n)
        {
            node = n;
            nodeMessage = "at " + node.DisplayName + ' ';
        }
        else if (loc is Instruction instruction)
        {
            var instructionName = GetInstructionNameDefault(instruction);
            if (instructionName.Length != 0)
            {
                nodeMessage = "at " + instructionName + ' ';
            }
            systemId = loc.SystemId;
            lineNumber = loc.LineNumber;
        }
        else if (loc is Actor actor)
        {
            var kind = actor switch
            {
                UserFunction => "function",
                NamedTemplate => "template",
                AttributeSet => "attribute-set",
                KeyDefinition => "key",
                GlobalParam => "parameter",
                GlobalVariable => "variable",
                Mode => "mode",
                _ => "procedure",
            };
            systemId = loc.SystemId;
            lineNumber = loc.LineNumber;
            nodeMessage = "at " + kind + " ";
            var name = actor.ComponentName;
            if (name is not null)
            {
                var text = name.ToString();
                nodeMessage += (text == "xsl:unnamed" ? "(unnamed)" : text) + " ";
            }
        }
        if (lineNumber == -1)
        {
            lineNumber = loc.LineNumber;
        }
        var containsLineNumber = lineNumber > 0;
        if (node is not null && !containsLineNumber)
        {
            nodeMessage = "at " + Navigator.GetPath(node) + ' ';
        }
        if (nodeMessage is not null)
        {
            locMessage += nodeMessage;
        }
        if (containsLineNumber)
        {
            locMessage += "on line " + Str(lineNumber) + ' ';
            if (loc.ColumnNumber != -1)
            {
                locMessage += "column " + Str(loc.ColumnNumber) + ' ';
            }
        }
        if (string.IsNullOrEmpty(systemId))
        {
            systemId = loc.SystemId;
        }
        if (!string.IsNullOrEmpty(systemId))
        {
            locMessage += (containsLineNumber ? "of " : "in ") + AbbreviateLocationUriDefault(systemId) + ':';
        }
        return locMessage;
    }

    /// <summary>
    /// A name or phrase for the instruction where an error happened; by default
    /// <see cref="GetInstructionNameDefault"/>.
    /// </summary>
    public virtual string GetInstructionName(Instruction inst) => GetInstructionNameDefault(inst);

    /// <summary>
    /// A name or phrase for an instruction, in terms neutral between XQuery and XSLT where the
    /// instruction isn't in a stylesheet: "text node constructor" rather than "xsl:text", for
    /// example.
    /// </summary>
    /// <param name="inst">The instruction.</param>
    /// <returns>The name, or "" if it has none.</returns>
    public static string GetInstructionNameDefault(Instruction inst)
    {
        if (inst is null)
        {
            throw new ArgumentNullException(nameof(inst));
        }
        try
        {
            if (inst is FixedElement)
            {
                return "element constructor <" + inst.ObjectName!.DisplayName + '>';
            }
            if (inst is FixedAttribute)
            {
                return "attribute constructor " + inst.ObjectName!.DisplayName + "=\"{...}\"";
            }
            var construct = inst.InstructionNameCode;
            if (construct < 0)
            {
                return "";
            }
            if (construct < 1024 && construct != StandardNames.XslFunction && construct != StandardNames.XslTemplate)
            {
                // it's a standard name
                if (inst.PackageData.IsXslt)
                {
                    return StandardNames.GetDisplayName(construct);
                }
                var s = StandardNames.GetDisplayName(construct);
                var colon = s.IndexOf(':');
                if (colon > 0)
                {
                    var local = s.Substring(colon + 1);
                    switch (local)
                    {
                        case "document":
                            return "document node constructor";
                        case "text":
                            return "text node constructor";
                        case "element":
                            return "computed element constructor";
                        case "attribute":
                            return "computed attribute constructor";
                        case "variable":
                            return "variable declaration";
                        case "param":
                            return "external variable declaration";
                        case "comment":
                            return "comment constructor";
                        case "processing-instruction":
                            return "processing-instruction constructor";
                        case "namespace":
                            return "namespace node constructor";
                    }
                }
                return s;
            }
            return "";
        }
#pragma warning disable CA1031 // As the Java: any failure gives no name.
        catch (Exception)
#pragma warning restore CA1031
        {
            return "";
        }
    }

    /// <summary>Writes a stack trace to a logger.</summary>
    /// <param name="context">
    /// The dynamic context, which holds the head of a linked list of contexts: the execution stack.
    /// </param>
    /// <param name="output">Where the trace is written.</param>
    /// <param name="level">
    /// The detail: 0 for none, 1 for the name and location of each function and template, 2 to
    /// add the values of variables (Saxon-EE only, so the same as 1 here).
    /// </param>
    public virtual void LogStackTrace(IXPathContext? context, Logger output, int level)
    {
        if (output is null)
        {
            throw new ArgumentNullException(nameof(output));
        }
        if (level <= 0)
        {
            return;
        }
        var depth = 20;
        while (depth-- > 0 && context is not null)
        {
            var originator = (context as XPathContextMajor)?.Origin;
            var component = context.CurrentComponent;
            if (originator is Closure { Expression: { } expr })
            {
                output.LogError("During lazy evaluation of " + expr.ToShortString() + " on line " +
                                Str(expr.Location.LineNumber) + " of " + (expr.Location.SystemId ?? "null"));
            }
            else if (component is not null)
            {
                if (component.Actor is Mode)
                {
                    var rule = context.CurrentTemplateRule;
                    if (rule is not null)
                    {
                        var sb = new StringBuilder();
                        var loc = rule.Pattern.Location;
                        sb.Append("  In template rule with match=\"").Append(rule.Pattern.ToShortString()).Append("\" ");
                        if (loc is not null && loc.LineNumber != -1)
                        {
                            sb.Append("on line ").Append(Str(loc.LineNumber)).Append(' ');
                        }
                        if (loc?.SystemId is not null)
                        {
                            sb.Append("of ").Append(AbbreviateLocationUri(loc.SystemId));
                        }
                        output.LogError(sb.ToString());
                    }
                }
                else
                {
                    var text = GetLocationMessageText(component.Actor);
                    output.LogError(text.StartsWith("at ", StringComparison.Ordinal) ? "In " + text.Substring(3) : text);
                }
            }
            // The Java calls the stack frame map's showStackFrame here, which does nothing in Saxon-HE.
            context = context.MajorContext;
            if (originator is Controller)
            {
                return;
            }
            if (originator is not null and not Closure)
            {
                output.LogError("     invoked by " + ShowOriginator(originator));
            }
            context = context.Caller;
        }
    }

    /// <summary>
    /// Text naming what made a new dynamic context, for a phrase such as "invoked by ...".
    /// </summary>
    protected virtual string ShowOriginator(IContextOriginator? originator)
    {
        var sb = new StringBuilder();
        switch (originator)
        {
            case null:
                sb.Append("unknown caller (null)");
                break;
            case Instruction inst:
                sb.Append(GetInstructionName(inst));
                if (inst is CallTemplate { UsesTailRecursion: true } || inst is ApplyTemplates { UseTailRecursion: true })
                {
                    sb.Append(" (tail calls omitted)");
                }
                break;
            case UserFunctionCall:
                sb.Append("function call");
                break;
            case Controller:
                sb.Append("external application");
                break;
            case IBuiltInRuleSet ruleSet:
                sb.Append("built-in template rule (").Append(ruleSet.Name).Append(')');
                break;
            case KeyDefinition:
                sb.Append("xsl:key definition");
                break;
            case GlobalParam param:
                sb.Append("global parameter ").Append(param.VariableQName.DisplayName);
                break;
            case GlobalVariable variable:
                sb.Append(variable.Description);
                break;
            case MemoClosure memo:
                AppendLazyEvaluation(sb, memo.Expression, "lazy evaluation of expression");
                break;
            case SingletonClosure singleton:
                AppendLazyEvaluation(sb, singleton.Expression, "lazy evaluation of singleton expression");
                break;
            default:
                sb.Append("unknown caller (class ").Append(originator.GetType().FullName).Append(')');
                break;
        }
        if (originator is Trace.ITraceable locatable)
        {
            var loc = locatable.Location;
            if (loc.LineNumber != -1)
            {
                sb.Append(" at ").Append(loc.SystemId is null ? "line " : loc.SystemId + "#");
                sb.Append(Str(loc.LineNumber));
            }
        }
        return sb.ToString();
    }

    private static void AppendLazyEvaluation(StringBuilder sb, Expression? expr, string unknown)
    {
        if (expr is null)
        {
            sb.Append(unknown);
        }
        else
        {
            sb.Append("lazy evaluation of ").Append(expr.ToShortString())
                .Append(" on line ").Append(Str(expr.Location.LineNumber));
        }
    }

    /// <summary>
    /// A location URI shortened for a message; by default <see cref="AbbreviateLocationUriDefault"/>.
    /// Only for location URIs, not namespace URIs.
    /// </summary>
    public virtual string AbbreviateLocationUri(string? uri) => AbbreviateLocationUriDefault(uri);

    /// <summary>
    /// A location URI shortened for a message: the part after the last '/', or "*unknown*" for
    /// null. Only for location URIs, not namespace URIs.
    /// </summary>
    public static string AbbreviateLocationUriDefault(string? uri)
    {
        if (uri is null)
        {
            return "*unknown*";
        }
        var slash = uri.LastIndexOf('/');
        return slash >= 0 && slash < uri.Length - 1 ? uri.Substring(slash + 1) : uri;
    }

    /// <summary>The longest message; <see cref="WordWrap"/> cuts longer ones. 2000 by default.</summary>
    public int MaxMessageLength { get; set; } = 2000;

    /// <summary>The length above which <see cref="WordWrap"/> breaks a line. 100 by default.</summary>
    public int MaxMessageLineLength { get; set; } = 100;

    /// <summary>The shortest part <see cref="WordWrap"/> breaks a line into. 10 by default.</summary>
    public int MinMessageLineLength { get; set; } = 10;

    /// <summary>
    /// Where <see cref="WordWrap"/> breaks a line: at the last space before this column. 90 by default.
    /// </summary>
    public int TargetMessageLineLength { get; set; } = 90;

    /// <summary>
    /// Breaks a message into lines of <see cref="TargetMessageLineLength"/> characters or less
    /// where it can, indenting the lines after the first; newlines in the message are kept.
    /// </summary>
    public virtual string WordWrap(string message)
    {
        if (message is null)
        {
            throw new ArgumentNullException(nameof(message));
        }
        if (message.Length > MaxMessageLength)
        {
            message = message.Substring(0, MaxMessageLength);
        }
        var nl = message.IndexOf('\n');
        if (nl < 0)
        {
            nl = message.Length;
        }
        if (nl > MaxMessageLineLength)
        {
            var i = TargetMessageLineLength;
            while (message[i] != ' ' && i > 0)
            {
                i--;
            }
            return i > MinMessageLineLength ? message.Substring(0, i) + "\n  " + WordWrap(message.Substring(i + 1)) : message;
        }
        return nl < message.Length ? message.Substring(0, nl) + '\n' + WordWrap(message.Substring(nl + 1)) : message;
    }

    /// <summary>
    /// A message with each character above a threshold followed by its code in hexadecimal,
    /// such as "§[xa7]".
    /// </summary>
    /// <param name="input">The message.</param>
    /// <param name="threshold">The highest character written as it is.</param>
    public virtual string ExpandSpecialCharacters(string input, int threshold)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        if (threshold >= 0x10FFFF)
        {
            return input;
        }
        var sb = new StringBuilder(input.Length * 2);
        for (var i = 0; i < input.Length; i++)
        {
            var ch = char.IsSurrogatePair(input, i) ? char.ConvertToUtf32(input, i) : input[i];
            if (ch > 0xFFFF)
            {
                sb.Append(input, i++, 2);
            }
            else
            {
                sb.Append(input[i]);
            }
            if (ch > threshold)
            {
                sb.Append("[x").Append(ch.ToString("x", CultureInfo.InvariantCulture)).Append(']');
            }
        }
        return sb.ToString();
    }

    private static string Str(int i) => i.ToString(CultureInfo.InvariantCulture);
}
