// Ported from net/sf/saxon/trace/AbstractTraceListener.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using System.Text;
using Saxon.Api;
using Saxon.Expr;
using Saxon.Expr.Instruct;
using Saxon.Expr.Parser;
using Saxon.Functions;
using Saxon.Lib;
using Saxon.Ma.Arrays;
using Saxon.Ma.Map;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Tree;
using Saxon.Tree.Util;
using Saxon.Value;

namespace Saxon.Trace;

/// <summary>
/// The base of the trace listeners that write an XML-like trace of execution: an element for
/// each construct entered, with its properties as attributes, nested as the constructs are.
/// </summary>
/// <remarks>
/// The Java extends <c>StandardDiagnostics</c>; the one method it uses,
/// <c>abbreviateLocationURI</c>, is <see cref="StandardDiagnostics.AbbreviateLocationUriDefault"/> here.
/// The properties are written in the order a Java <c>HashMap</c> holds them
/// (<see cref="JavaHashMapOrder"/>), so that the trace is the same as the Java's.
/// </remarks>
internal abstract class AbstractTraceListener : ITraceListener
{
    private static readonly StringBuilder SpaceBuffer = new("                ");
    private readonly Stack<object> _stack = new();

    /// <summary>The current indentation.</summary>
    protected int Indent { get; set; }

    /// <summary>How much detail is traced: a <see cref="TraceLevel"/> constant, normal by default.</summary>
    protected int Detail { get; private set; } = TraceLevel.Normal;

    /// <summary>Where the trace goes: the standard error stream unless set.</summary>
    protected Logger Out { get; private set; } = new StandardLogger();

    /// <summary>Sets how much detail is traced.</summary>
    /// <param name="level">A <see cref="TraceLevel"/> constant.</param>
    public void SetLevelOfDetail(int level) => Detail = level;

    /// <inheritdoc/>
    public virtual void Open(Controller controller) =>
        Out.LogInfo(Spaces(Indent++) + "<trace " + "saxon-version=\"" + SaxonVersion.ProductVersion + "\" " +
                    GetOpeningAttributes() + '>');

    /// <summary>The attributes of the opening <c>trace</c> element, after the version.</summary>
    protected virtual string GetOpeningAttributes() => "";

    /// <inheritdoc/>
    public virtual void Close() => Out.LogInfo(Spaces(Indent--) + "</trace>");

    /// <inheritdoc/>
    public virtual void Enter(ITraceable instruction, IDictionary<string, object?> properties, IXPathContext context)
    {
        if (instruction is null)
        {
            throw new ArgumentNullException(nameof(instruction));
        }
        if (properties is null)
        {
            throw new ArgumentNullException(nameof(properties));
        }
        if (IsApplicable(instruction))
        {
            _stack.Push(instruction);
            var loc = GetLocation(instruction);
            var file = StandardDiagnostics.AbbreviateLocationUriDefault(loc.SystemId);
            var elementTag = Tag(instruction);
            var msg = new StringBuilder(Spaces(Indent) + '<' + elementTag);
            if (instruction is Expression { IsInstruction: false } exp && !properties.ContainsKey("expr"))
            {
                properties["expr"] = exp.ToShortString();
            }
            foreach (var entry in JavaHashMapOrder(properties))
            {
                var val = entry.Value;
                if (val is StructuredQName qn)
                {
                    val = qn.DisplayName;
                }
                else if (val is StringValue sv)
                {
                    val = sv.UnicodeStringValue.ToString();
                }
                if (val is not null)
                {
                    msg.Append(' ').Append(entry.Key).Append('=').Append(Escape(JavaToString(val)));
                }
            }
            var line = loc.LineNumber;
            if (line >= 0)
            {
                msg.Append(" line=\"").Append(loc.LineNumber).Append('"');
            }
            var col = loc.ColumnNumber;
            if (col >= 0)
            {
                msg.Append(" column=\"").Append(loc.ColumnNumber).Append('"');
            }
            msg.Append(" module=").Append(Escape(file));
            msg.Append('>');
            Out.LogInfo(msg.ToString());
            Indent++;
        }
    }

    /// <summary>
    /// The entries of a dictionary in the order a Java <c>HashMap</c> of the default capacity
    /// gives them: by bucket (16 of them, doubled as the map grows past three quarters full), and
    /// in order of insertion within a bucket. The properties given to trace listeners come from
    /// such maps in the Java.
    /// </summary>
    /// <param name="properties">The properties, in order of insertion.</param>
    public static IEnumerable<KeyValuePair<string, T>> JavaHashMapOrder<T>(IEnumerable<KeyValuePair<string, T>> properties)
    {
        if (properties is null)
        {
            throw new ArgumentNullException(nameof(properties));
        }
        var list = new List<KeyValuePair<string, T>>(properties);
        var buckets = 16;
        while (list.Count > buckets * 3 / 4)
        {
            buckets *= 2;
        }
        var table = new List<KeyValuePair<string, T>>?[buckets];
        foreach (var e in list)
        {
            (table[JavaBucket(e.Key, buckets)] ??= []).Add(e);
        }
        var ordered = new List<KeyValuePair<string, T>>(list.Count);
        foreach (var bucket in table)
        {
            if (bucket is not null)
            {
                ordered.AddRange(bucket);
            }
        }
        return ordered;
    }

    private static int JavaBucket(string key, int buckets)
    {
        // java.lang.String.hashCode, then HashMap.hash's spreading of the high bits
        var h = 0;
        foreach (var c in key)
        {
            h = unchecked((31 * h) + c);
        }
        h ^= (int)((uint)h >> 16);
        return h & (buckets - 1);
    }

    // What Java's toString gives for the values in the properties: the port's own ToString
    // for the rest (the Java's toString for these is the same where it matters).
    private static string JavaToString(object val) => val switch
    {
        bool b => b ? "true" : "false",
        _ => val.ToString() ?? "",
    };

    /// <summary>
    /// The location of a construct, for the trace: for an expression in an attribute of a
    /// stylesheet, the attribute's location.
    /// </summary>
    /// <param name="info">The construct.</param>
    public static ILocation GetLocation(ITraceable info)
    {
        var rawLocation = (info ?? throw new ArgumentNullException(nameof(info))).Location;
        if (rawLocation is XPathParser.NestedLocation nested && nested.ContainingLocation is AttributeLocation container)
        {
            return container;
        }
        return rawLocation;
    }

    /// <summary>
    /// A string as an attribute value: whitespace collapsed, quoted with " (or ' if it contains
    /// "), and &lt;, &gt;, &amp;, the quote and control characters escaped.
    /// </summary>
    /// <param name="input">The string, or null for "".</param>
#pragma warning disable CA1822 // An instance member, as in the Java
    public string Escape(string? input)
#pragma warning restore CA1822
    {
        if (input is null)
        {
            return "\"\"";
        }
        var quot = input.IndexOf('"') >= 0 ? '\'' : '"';
        var collapsed = Whitespace.CollapseWhitespace(input);
        var sb = new StringBuilder(collapsed.Length + 10).Append(quot);
        foreach (var c in collapsed)
        {
            if (c == '<')
            {
                sb.Append("&lt;");
            }
            else if (c == '>')
            {
                sb.Append("&gt;");
            }
            else if (c == '&')
            {
                sb.Append("&amp;");
            }
            else if (c == quot)
            {
                sb.Append(quot == '"' ? "&quot;" : "&apos;");
            }
            else if (c == '\n')
            {
                sb.Append("&#xA;");
            }
            else if (c == '\r')
            {
                sb.Append("&#xD;");
            }
            else if (c == '\t')
            {
                sb.Append("&#x9;");
            }
            else
            {
                sb.Append(c);
            }
        }
        return sb.Append(quot).ToString();
    }

    /// <inheritdoc/>
    public virtual void Leave(ITraceable instruction)
    {
        if (IsApplicable(instruction))
        {
            _stack.Pop();
            Indent--;
            Out.LogInfo(Spaces(Indent) + "</" + Tag(instruction) + '>');
        }
    }

    /// <summary>Whether a construct is traced at the current level of detail.</summary>
    /// <param name="info">The construct.</param>
    protected virtual bool IsApplicable(ITraceable info) => Level(info) <= Detail;

    /// <summary>The element name for a construct.</summary>
    /// <param name="info">The construct.</param>
    protected virtual string Tag(ITraceable info) => "expr";

    /// <summary>
    /// The level of detail at which a construct is traced: low for components,
    /// <c>xsl:apply-templates</c> and <c>xsl:call-template</c>, normal for other instructions
    /// and calls on <c>fn:transform</c>, high for the rest.
    /// </summary>
    /// <param name="info">The construct.</param>
    protected virtual int Level(ITraceable info)
    {
        if (info is ITraceableComponent or ApplyTemplates or CallTemplate)
        {
            return 1;
        }
        if (info is Expression e && (e.IsInstruction || e.IsCallOn<TransformFn>()))
        {
            return 2;
        }
        return 3;
    }

    /// <inheritdoc/>
    public virtual void StartCurrentItem(IItem currentItem)
    {
        if (currentItem is INodeInfo curr && Detail > 0)
        {
            _stack.Push(currentItem);
            Out.LogInfo(Spaces(Indent) + "<source node=\"" + Navigator.GetPath(curr)
                        + "\" line=\"" + curr.LineNumber
                        + "\" column=\"" + curr.ColumnNumber
                        + "\" file=\"" + StandardDiagnostics.AbbreviateLocationUriDefault(curr.SystemId)
                        + "\">");
            Indent++;
        }
        else if (currentItem is MapItem && Detail > 0)
        {
            _stack.Push(currentItem);
            Out.LogInfo(Spaces(Indent) + "<source map='" + Err.Depict(currentItem) + "'>");
        }
        else if (currentItem is ArrayItem && Detail > 0)
        {
            _stack.Push(currentItem);
            Out.LogInfo(Spaces(Indent) + "<source array='" + Err.Depict(currentItem) + "'>");
        }
    }

    /// <inheritdoc/>
    public virtual void EndCurrentItem(IItem currentItem)
    {
        if (currentItem is INodeInfo curr && Detail > 0)
        {
            Indent--;
            Out.LogInfo(Spaces(Indent) + "</source><!-- " + Navigator.GetPath(curr) + " -->");
            _stack.Pop();
        }
        else if (currentItem is MapItem && Detail > 0)
        {
            Out.LogInfo(Spaces(Indent) + "</source><!-- map -->");
            _stack.Pop();
        }
        else if (currentItem is ArrayItem && Detail > 0)
        {
            Out.LogInfo(Spaces(Indent) + "</source><!-- array -->");
            _stack.Pop();
        }
    }

    /// <summary>A string of spaces.</summary>
    /// <param name="n">How many; a negative number gives none.</param>
    protected static string Spaces(int n)
    {
        n = Math.Max(n, 0);
        lock (SpaceBuffer)
        {
            while (SpaceBuffer.Length < n)
            {
                SpaceBuffer.Append(' ', SpaceBuffer.Length);
            }
            return SpaceBuffer.ToString(0, n);
        }
    }

    /// <summary>The depth of the stack of constructs and items being traced.</summary>
    public virtual object? Checkpoint() => _stack.Count;

    /// <summary>
    /// Reports a caught error, and leaves every construct and item entered since the checkpoint.
    /// </summary>
    /// <param name="checkpoint">The checkpoint: the depth of the stack then.</param>
    /// <param name="err">The error.</param>
    public virtual void Recover(object? checkpoint, XPathException err)
    {
        if (err is null)
        {
            throw new ArgumentNullException(nameof(err));
        }
        Out.LogInfo(Spaces(Indent) + "<error code='" + err.ErrorCodeQName!.LocalPart + "'>" + err.Message + "</error>");
        while (_stack.Count > (int)checkpoint!)
        {
            var size = _stack.Count;
            var o = _stack.Peek();
            if (o is ITraceable t)
            {
                Leave(t);
            }
            else if (o is IItem item)
            {
                EndCurrentItem(item);
            }
            if (_stack.Count == size)
            {
                _stack.Pop();
            }
        }
        Out.LogInfo(Spaces(Indent) + "<catch/>");
    }

    /// <inheritdoc/>
    public virtual void SetOutputDestination(Logger stream) => Out = stream ?? throw new ArgumentNullException(nameof(stream));

    /// <summary>Where the trace goes.</summary>
    public Logger OutputDestination => Out;

    /// <inheritdoc/>
    public virtual void EndRuleSearch(object rule, Mode mode, IItem item)
    {
    }

    /// <inheritdoc/>
    public virtual void StartRuleSearch()
    {
    }
}
