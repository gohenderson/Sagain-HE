// Ported from net/sf/saxon/trace/ExpressionPresenter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;
using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Serialize;
using Sagain.Str;
using Sagain.Style;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Trace;

/// <summary>
/// Writes an expression tree as XML: what <c>explain</c> shows (Java <c>ExpressionPresenter</c>).
/// Each expression's <see cref="Expression.Export"/> writes its element, with
/// <see cref="StartElement(string, Expression)"/>, <see cref="EmitAttribute(string, string?)"/>
/// and <see cref="EndElement"/>, and its operands inside it.
/// </summary>
/// <remarks>
/// <para>The output goes to a <see cref="TextWriter"/> or a <see cref="Logger"/> (serialized as
/// indented XML with single quotes, as the Java's default properties say), or to a receiver.
/// The Java's <c>StreamResult</c> is a <see cref="TextWriter"/> here.</para>
/// <para>With a checksum (the <c>checksum</c> argument of <see cref="Init(Configuration, TextWriter, bool)"/>),
/// the output ends with the checksum and digest that SEF loading checks
/// (<see cref="CheckSumFilter"/>).</para>
/// </remarks>
internal class ExpressionPresenter
{
    private Configuration _config = null!;
    private IReceiver _receiver = null!;
    private ComplexContentOutputter _cco = null!;
    private int _depth;
    private string? _nextRole;
    private readonly Stack<Expression> _expressionStack = new();
    private readonly Stack<string> _nameStack = new();
    private NamespaceMap _namespaceMap = NamespaceMap.Empty;
    private NamespaceUri? _defaultNamespace;

    /// <summary>A presenter with no output yet (call <see cref="Init(Configuration, IReceiver)"/>).</summary>
    public ExpressionPresenter()
    {
    }

    /// <summary>A presenter that writes to the configuration's logger.</summary>
    /// <param name="config">The configuration.</param>
    public ExpressionPresenter(Configuration config)
        : this(config ?? throw new ArgumentNullException(nameof(config)), config.Logger)
    {
    }

    /// <summary>A presenter that writes serialized XML to a writer (Java: a <c>StreamResult</c>).</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="output">Where the XML goes.</param>
    public ExpressionPresenter(Configuration config, TextWriter output)
    {
        Init(config, output);
    }

    /// <summary>A presenter that writes to a logger.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="output">The logger.</param>
    public ExpressionPresenter(Configuration config, Logger output)
        : this(config, (output ?? throw new ArgumentNullException(nameof(output))).AsWriter())
    {
    }

    /// <summary>A presenter that builds a tree.</summary>
    /// <param name="builder">The tree builder.</param>
    public ExpressionPresenter(Builder builder)
    {
        if (builder is null)
        {
            throw new ArgumentNullException(nameof(builder));
        }
        Init(builder.PipelineConfiguration.Configuration, builder);
    }

    /// <summary>A presenter that sends its events to a receiver as they are.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="receiver">The receiver.</param>
    public ExpressionPresenter(Configuration config, IReceiver receiver)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _receiver = receiver ?? throw new ArgumentNullException(nameof(receiver));
        _cco = new ComplexContentOutputter(receiver);
        _cco.Open();
        _cco.StartDocument(ReceiverOption.None);
    }

    /// <summary>Starts writing serialized XML to a writer (Java <c>init</c> with a <c>StreamResult</c>).</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="output">Where the XML goes.</param>
    public void Init(Configuration config, TextWriter output) => Init(config, output, false);

    /// <summary>Starts writing serialized XML to a writer, with or without a checksum at the end
    /// (Java <c>init</c> with a <c>StreamResult</c>).</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="output">Where the XML goes.</param>
    /// <param name="checksum">Whether to end the output with a checksum.</param>
    public void Init(Configuration config, TextWriter output, bool checksum)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        if (output is null)
        {
            throw new ArgumentNullException(nameof(output));
        }
        var props = MakeDefaultProperties(config);
        if (config.XmlVersion == Configuration.Xml11)
        {
            props.SetProperty(OutputKeys.Version, "1.1");
        }
        var receiver = config.SerializerFactory.GetReceiver(new UnicodeWriterToWriter(output), props,
            config.MakePipelineConfiguration());
        Start(new NamespaceReducer(receiver), checksum);
    }

    /// <summary>Starts sending events to a receiver, through a namespace reducer (Java <c>init</c>).</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="output">The receiver.</param>
    public void Init(Configuration config, IReceiver output) => Init(config, output, false);

    /// <summary>Starts sending events to a receiver, through a namespace reducer, with or without
    /// a checksum at the end (Java <c>init</c>).</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="output">The receiver.</param>
    /// <param name="checksum">Whether to end the output with a checksum.</param>
    public void Init(Configuration config, IReceiver output, bool checksum)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        Start(new NamespaceReducer(output ?? throw new ArgumentNullException(nameof(output))), checksum);
    }

    private void Start(IReceiver receiver, bool checksum = false)
    {
        if (checksum)
        {
            receiver = new CheckSumFilter(receiver);
        }
        _receiver = receiver;
        _cco = new ComplexContentOutputter(receiver);
        _cco.Open();
        _cco.StartDocument(ReceiverOption.None);
    }

    /// <summary>The receiver the events go to.</summary>
    public IReceiver Receiver => _receiver;

    /// <summary>The outputter that writes the events.</summary>
    public ComplexContentOutputter ComplexContentOutputter => _cco;

    /// <summary>Puts the elements written from now on in a namespace.</summary>
    /// <param name="ns">The namespace.</param>
    public void SetDefaultNamespace(NamespaceUri ns)
    {
        _defaultNamespace = ns;
        _namespaceMap = _namespaceMap.Put("", ns);
    }

    /// <summary>The options of this export or explanation.</summary>
    public ExportOptions Options { get; set; } = new();

    /// <summary>Whether the output may be moved: base URIs aren't written, and module names are
    /// cut to their last part.</summary>
    public bool IsRelocatable
    {
        set => Options.Relocatable = value;
    }

    /// <summary>A serializer for the explanation, writing to a logger (Java <c>defaultDestination</c>).</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="output">The logger.</param>
    public static IReceiver DefaultDestination(Configuration config, Logger output)
    {
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        if (output is null)
        {
            throw new ArgumentNullException(nameof(output));
        }
        return config.SerializerFactory.GetReceiver(new UnicodeWriterToWriter(output.AsWriter()),
            MakeDefaultProperties(config), config.MakePipelineConfiguration());
    }

    /// <summary>The serialization parameters of an explanation: indented XML in UTF-8, with single quotes.</summary>
    /// <param name="config">The configuration.</param>
    public static SerializationProperties MakeDefaultProperties(Configuration config)
    {
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        var props = new SerializationProperties();
        props.SetProperty(OutputKeys.Method, "xml");
        props.SetProperty(OutputKeys.Indent, "yes");
        if (config.IsLicensedFeature(Configuration.LicenseFeature.ProfessionalEdition))
        {
            props.SetProperty(SaxonOutputKeys.IndentSpaces, "1");
            props.SetProperty(SaxonOutputKeys.LineLength, "4096");
        }
        props.SetProperty(OutputKeys.OmitXmlDeclaration, "no");
        props.SetProperty(OutputKeys.Encoding, "utf-8");
        props.SetProperty(OutputKeys.Version, "1.0");
        props.SetProperty(SaxonOutputKeys.SingleQuotes, "yes");
        return props;
    }

    /// <summary>
    /// Starts the element for an expression, with its static context, module and line where they
    /// differ from its parent's.
    /// </summary>
    /// <param name="name">The element name.</param>
    /// <param name="expr">The expression.</param>
    /// <returns>The depth before the element.</returns>
    public int StartElement(string name, Expression expr)
    {
        if (expr is null)
        {
            throw new ArgumentNullException(nameof(expr));
        }
        var parent = _expressionStack.Count == 0 ? null : _expressionStack.Peek();
        _expressionStack.Push(expr);
        _nameStack.Push("*" + name);
        var n = StartElementInternal(name);
        if (parent is null || !ReferenceEquals(expr.RetainedStaticContext, parent.RetainedStaticContext))
        {
            if (expr.RetainedStaticContext is { } rsc)
            {
                EmitRetainedStaticContext(rsc, parent?.RetainedStaticContext);
            }
        }
        var mod = expr.Location.SystemId;
        if (mod is not null && parent is not null && (parent.Location.SystemId is null || parent.Location.SystemId != mod))
        {
            EmitAttribute("module", TruncatedModuleName(mod));
        }
        var lineNr = expr.Location.LineNumber;
        if (parent is null || (parent.Location.LineNumber != lineNr && lineNr != -1))
        {
            EmitAttribute("line", lineNr.ToString(CultureInfo.InvariantCulture));
        }
        return n;
    }

    private string TruncatedModuleName(string module)
    {
        if (Options.Relocatable)
        {
            // Without the base URI, the file name used for locating errors is cut to its last part.
            var parts = module.Split('/');
            for (var p = parts.Length - 1; p >= 0; p--)
            {
                if (parts[p].Length > 0)
                {
                    return parts[p];
                }
            }
        }
        return module;
    }

    /// <summary>Writes the parts of a static context that differ from its parent's.</summary>
    /// <param name="sc">The static context.</param>
    /// <param name="parentSC">The parent's, or null.</param>
    public void EmitRetainedStaticContext(RetainedStaticContext sc, RetainedStaticContext? parentSC)
    {
        if (sc is null)
        {
            throw new ArgumentNullException(nameof(sc));
        }
        if (!Options.SuppressStaticContext && !Options.Relocatable && sc.StaticBaseUriString is not null &&
            (parentSC is null || sc.StaticBaseUriString != parentSC.StaticBaseUriString))
        {
            EmitAttribute("baseUri", sc.StaticBaseUriString);
        }
        if (sc.DefaultCollationName != NamespaceConstant.CodepointCollationUri &&
            (parentSC is null || sc.DefaultCollationName != parentSC.DefaultCollationName))
        {
            EmitAttribute("defaultCollation", sc.DefaultCollationName);
        }
        if (!sc.DefaultElementNamespace.IsEmpty &&
            (parentSC is null || !sc.DefaultElementNamespace.Equals(parentSC.DefaultElementNamespace)))
        {
            EmitAttribute("defaultElementNS", sc.DefaultElementNamespace.ToString());
        }
        if (!Options.SuppressStaticContext && (parentSC is null || !sc.DeclaresSameNamespaces(parentSC)))
        {
            var includeXmlNamespace = Options.Target == "JS" && Options.TargetVersion >= 2;
            EmitAttribute("ns", GetNamespacesAsString(sc.NamespaceMap, includeXmlNamespace));
        }
    }

    /// <summary>The namespaces of a map as <c>prefix=uri</c> pairs separated by spaces, with
    /// <c>~</c> for a prefix's conventional namespace.</summary>
    /// <param name="sc">The namespaces.</param>
    /// <param name="includeXmlNamespace">Whether to include the <c>xml</c> prefix.</param>
    /// <exception cref="XPathException">A namespace URI contains whitespace.</exception>
    public static string GetNamespacesAsString(NamespaceMap sc, bool includeXmlNamespace)
    {
        if (sc is null)
        {
            throw new ArgumentNullException(nameof(sc));
        }
        var ub = new StringBuilder();
        foreach (var p in sc.Prefixes())
        {
            if (includeXmlNamespace || p != "xml")
            {
                // Saxon bugs 6198, 6274
                var uri = sc.GetUriForPrefix(p, true)!;
                ub.Append(p).Append('=');
                if (uri.Equals(NamespaceUri.GetUriForConventionalPrefix(p)))
                {
                    ub.Append('~');
                }
                else
                {
                    var uUri = uri.UnicodeString;
                    if (Whitespace.ContainsWhitespace(uUri.CodePoints()))
                    {
                        throw new XPathException("Cannot export a stylesheet if namespaces contain whitespace: '" + uri + "'");
                    }
                    ub.Append(uUri.ToString());
                }
                ub.Append(' ');
            }
        }
        return ub.ToString().Trim();
    }

    /// <summary>Starts an element that isn't an expression's.</summary>
    /// <param name="name">The element name.</param>
    /// <returns>The depth before the element.</returns>
    public int StartElement(string name)
    {
        Trans.StackGuard.CheckStatic(Trans.StackGuard.ExpressionTooDeep);
        _nameStack.Push(name);
        return StartElementInternal(name);
    }

    private int StartElementInternal(string name)
    {
        INodeName nodeName = _defaultNamespace is null
            ? new NoNamespaceName(name)
            : new FingerprintedQName("", _defaultNamespace, name);
        _cco.StartElement(nodeName, Untyped.Instance, Loc.None, ReceiverOption.None);
        if (_nextRole is not null)
        {
            EmitAttribute("role", _nextRole);
            _nextRole = null;
        }
        return _depth++;
    }

    /// <summary>Gives the next element a <c>role</c> attribute: the part it plays in its parent.</summary>
    /// <param name="role">The role.</param>
    public void SetChildRole(string role) => _nextRole = role;

    /// <summary>Writes an attribute of the current element (nothing if the value is null).</summary>
    /// <param name="name">The attribute name.</param>
    /// <param name="value">The value, or null.</param>
    public void EmitAttribute(string name, string? value)
    {
        if (value is null)
        {
            return;
        }
        if (name == "module")
        {
            value = TruncatedModuleName(value);
        }
        _cco.Attribute(new NoNamespaceName(name), BuiltInAtomicType.UntypedAtomic, value, Loc.None, ReceiverOption.None);
    }

    /// <summary>Writes a number as an attribute (the Java's <c>"" + n</c>).</summary>
    /// <param name="name">The attribute name.</param>
    /// <param name="value">The number.</param>
    public void EmitAttribute(string name, long value) =>
        EmitAttribute(name, value.ToString(CultureInfo.InvariantCulture));

    /// <summary>Writes a QName attribute, as an EQName.</summary>
    /// <param name="name">The attribute name.</param>
    /// <param name="value">The QName.</param>
    /// <remarks>As in the Java, the value mustn't be null; the parameter is nullable so that
    /// callers can pass a name that is known not to be null without a cast.</remarks>
    public void EmitAttribute(string name, StructuredQName? value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        _cco.Attribute(new NoNamespaceName(name), BuiltInAtomicType.UntypedAtomic, value.EQName, Loc.None, ReceiverOption.None);
    }

    /// <summary>Declares a namespace on the current element.</summary>
    /// <param name="prefix">The prefix.</param>
    /// <param name="uri">The namespace.</param>
    public void Namespace(string prefix, NamespaceUri uri) => _cco.DeclareNamespace(prefix, uri, ReceiverOption.None);

    /// <summary>Ends the current element.</summary>
    /// <returns>The depth after it.</returns>
    public int EndElement()
    {
        _cco.EndElement();
        var name = _nameStack.Pop();
        if (name.StartsWith("*", StringComparison.Ordinal))
        {
            _expressionStack.Pop();
        }
        return --_depth;
    }

    /// <summary>Starts an element that isn't an expression's (as <see cref="StartElement(string)"/>).</summary>
    /// <param name="name">The element name.</param>
    public void StartSubsidiaryElement(string name) => StartElement(name);

    /// <summary>Ends an element started by <see cref="StartSubsidiaryElement"/>.</summary>
    public void EndSubsidiaryElement() => EndElement();

    /// <summary>Ends the document and closes the output.</summary>
    public void Close()
    {
        if (_receiver is CheckSumFilter filter)
        {
            _cco.ProcessingInstruction(CheckSumFilter.Sigma,
                BmpString.Of(filter.Checksum.ToString("x", CultureInfo.InvariantCulture)), Loc.None, ReceiverOption.None);
            _cco.ProcessingInstruction(CheckSumFilter.Sigma2, BmpString.Of(filter.Digest), Loc.None, ReceiverOption.None);
        }
        _cco.EndDocument();
        _cco.Close();
    }

    /// <summary>The configuration.</summary>
    public Configuration Configuration => _config;

    /// <summary>The configuration's name pool.</summary>
    public NamePool NamePool => _config.NamePool;

    /// <summary>The configuration's type hierarchy.</summary>
    public TypeHierarchy TypeHierarchy => _config.TypeHierarchy;

    /// <summary>Escapes a string for a JavaScript string literal (for SEF files targeting SaxonJS).</summary>
    /// <param name="input">The string.</param>
    public static string JsEscape(string input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        var output = new StringBuilder(input.Length);
        foreach (var c in input)
        {
            switch (c)
            {
                case '\'':
                    output.Append("\\'");
                    break;
                case '"':
                    output.Append("\\\"");
                    break;
                case '\b':
                    output.Append("\\b");
                    break;
                case '\f':
                    output.Append("\\f");
                    break;
                case '\n':
                    output.Append("\\n");
                    break;
                case '\r':
                    output.Append("\\r");
                    break;
                case '\t':
                    output.Append("\\t");
                    break;
                case '\\':
                    output.Append("\\\\");
                    break;
                default:
                    if (c < 32 || (c > 127 && c < 160) || c > '\uD800')
                    {
                        output.Append("\\u").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        output.Append(c);
                    }
                    break;
            }
        }
        return output.ToString();
    }

    /// <summary>Reverses <see cref="JsEscape"/>, for a string assumed to be valid.</summary>
    /// <param name="input">The escaped string.</param>
    /// <exception cref="ArgumentException">An escape isn't recognized.</exception>
    public static string JsUnescape(string input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        var sb = new StringBuilder(input.Length);
        for (var i = 0; i < input.Length; i++)
        {
            var c = input[i];
            if (c != '\\')
            {
                sb.Append(c);
                continue;
            }
            c = input[++i];
            switch (c)
            {
                case '\'':
                case '\\':
                case '/':
                case '"':
                    sb.Append(c);
                    break;
                case 'b':
                    sb.Append('\b');
                    break;
                case 'f':
                    sb.Append('\f');
                    break;
                case 'n':
                    sb.Append('\n');
                    break;
                case 'r':
                    sb.Append('\r');
                    break;
                case 't':
                    sb.Append('\t');
                    break;
                case 'u':
                    // Java bug 143: the Java takes "uXXX" (from the 'u') and parses it as a decimal
                    // number, so every \u escape fails with NumberFormatException; the port reads
                    // the four hexadecimal digits after the 'u'.
                    sb.Append((char)int.Parse(input.Substring(i + 1, 4), NumberStyles.AllowHexSpecifier,
                        CultureInfo.InvariantCulture));
                    i += 4;
                    break;
                default:
                    throw new ArgumentException("Invalid escape \\" + c);
            }
        }
        return sb.ToString();
    }

    /// <summary>The options of an export or explanation (Java <c>ExpressionPresenter.ExportOptions</c>).</summary>
    public class ExportOptions
    {
        /// <summary>The target edition ("", "HE", "EE", "JS").</summary>
        public string Target { get; set; } = "";

        /// <summary>The target's version (for "JS").</summary>
        public int TargetVersion { get; set; }

        /// <summary>Whether the output may be moved (no base URIs).</summary>
        public bool Relocatable { get; set; }

        /// <summary>The package being exported.</summary>
        public StylesheetPackage? RootPackage { get; set; }

        /// <summary>The number of each component exported.</summary>
        public Dictionary<Component, int>? ComponentMap { get; set; }

        /// <summary>The number of each package exported.</summary>
        public Dictionary<StylesheetPackage, int>? PackageMap { get; set; }

        /// <summary>Whether this is an explanation (<c>explain</c>) rather than an export.</summary>
        public bool Explaining { get; set; }

        /// <summary>Whether to leave out static base URIs and namespaces.</summary>
        public bool SuppressStaticContext { get; set; }
    }
}
