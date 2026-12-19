// Ported from net/sf/saxon/trace/ContextStackFrame.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Lib;
using Sagain.Ma.Arrays;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Util;
using Sagain.Value;

namespace Sagain.Trace;

/// <summary>
/// One entry in the context stack, as <see cref="IXPathContext.IterateStackFrames"/> returns
/// them: what was being evaluated, where, and with what context item.
/// </summary>
internal abstract class ContextStackFrame
{
    /// <summary>The dynamic context of this frame.</summary>
    public IXPathContext? Context { get; set; }

    /// <summary>The location of the instruction or declaration of this frame.</summary>
    public ILocation? Location { get; set; }

    /// <summary>The system ID (module URI) of the location.</summary>
    public string? SystemId => Location?.SystemId;

    /// <summary>The line number of the location.</summary>
    public int LineNumber => Location?.LineNumber ?? -1;

    /// <summary>The component (global variable, function, template, ...) that holds the frame. (Java <c>getContainer</c>.)</summary>
    public object? Component { get; set; }

    /// <summary>The context item when the frame was made.</summary>
    public IItem? ContextItem { get; set; }

    /// <summary>Writes a description of the frame to a logger.</summary>
    public abstract void Print(Logger output);

    /// <summary>The location in brackets, "(module#line)", or "" if the module isn't known.</summary>
    protected string ShowLocation()
    {
        if (SystemId is null)
        {
            return "";
        }
        var line = LineNumber;
        return line is -1 or 0xfffff
            ? "(" + SystemId + ")"
            : "(" + SystemId + "#" + line.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")";
    }

    /// <summary>The frame of the application that called Saxon; it prints nothing.</summary>
    public class CallingApplication : ContextStackFrame
    {
        /// <inheritdoc/>
        public override void Print(Logger output)
        {
        }
    }

    /// <summary>A built-in template rule.</summary>
    public class BuiltInTemplateRule : ContextStackFrame
    {
        /// <summary>The frame of a built-in template rule invoked in a context.</summary>
        public BuiltInTemplateRule(IXPathContext context)
        {
            Context = context;
        }

        /// <inheritdoc/>
        public override void Print(Logger output)
        {
            if (output is null)
            {
                throw new ArgumentNullException(nameof(output));
            }
            var contextItem = Context!.ContextItem;
            var diag = contextItem switch
            {
                INodeInfo node => Navigator.GetPath(node),
                AtomicValue value => "value " + value,
                MapItem => "map",
                ArrayItem => "array",
                IFunctionItem => "function",
                _ => "item",
            };
            output.LogError("  in built-in template rule for " + diag + " in " +
                            Context.CurrentMode!.Mode.GetModeTitle(false));
        }
    }

    /// <summary>A call on a function.</summary>
    public class FunctionCall : ContextStackFrame
    {
        /// <summary>The function's name, or null for an anonymous function.</summary>
        public StructuredQName? FunctionName { get; set; }

        /// <inheritdoc/>
        public override void Print(Logger output)
        {
            if (output is null)
            {
                throw new ArgumentNullException(nameof(output));
            }
            output.LogError("  at " + (FunctionName is null ? "(anonymous)" : FunctionName.DisplayName) + "() " + ShowLocation());
        }
    }

    /// <summary>An <c>xsl:apply-templates</c> instruction.</summary>
    public class ApplyTemplates : ContextStackFrame
    {
        /// <inheritdoc/>
        public override void Print(Logger output)
        {
            if (output is null)
            {
                throw new ArgumentNullException(nameof(output));
            }
            output.LogError("  at xsl:apply-templates " + ShowLocation());
            if (ContextItem is INodeInfo node)
            {
                output.LogError("     processing " + Navigator.GetPath(node));
            }
        }
    }

    /// <summary>An <c>xsl:call-template</c> instruction.</summary>
    public class CallTemplate : ContextStackFrame
    {
        /// <summary>The name of the template called.</summary>
        public StructuredQName? TemplateName { get; set; }

        /// <inheritdoc/>
        public override void Print(Logger output)
        {
            if (output is null)
            {
                throw new ArgumentNullException(nameof(output));
            }
            var name = TemplateName is null ? "??" : TemplateName.DisplayName;
            output.LogError("  at xsl:call-template name=\"" + name + "\" " + ShowLocation());
        }
    }

    /// <summary>The evaluation of a global variable.</summary>
    public class VariableEvaluation : ContextStackFrame
    {
        /// <summary>The variable's name.</summary>
        public StructuredQName? VariableName { get; set; }

        /// <inheritdoc/>
        public override void Print(Logger output)
        {
            if (output is null)
            {
                throw new ArgumentNullException(nameof(output));
            }
            output.LogError("  in " + DisplayContainer(Component) + " " + ShowLocation());
        }
    }

    private static string DisplayContainer(object? container)
    {
        if (container is Actor actor)
        {
            var name = actor.ComponentName;
            var objectName = name is null ? "" : name.DisplayName;
            switch (container)
            {
                case NamedTemplate:
                    return "template name=\"" + objectName + "\"";
                case UserFunction:
                    return "function " + objectName + "()";
                case AttributeSet:
                    return "attribute-set " + objectName;
                case KeyDefinition:
                    return "key " + objectName;
                case GlobalVariable gv:
                    var qName = gv.VariableQName;
                    return qName.HasUri(NamespaceUri.SaxonGeneratedVariable)
                        ? "optimizer-created global variable"
                        : "global variable $" + qName.DisplayName;
            }
        }
        else if (container is TemplateRule rule)
        {
            return "template match=\"" + rule.MatchPattern + "\"";
        }
        return "";
    }
}
