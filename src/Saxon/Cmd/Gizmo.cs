// Ported from net/sf/saxon/Gizmo.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Event;
using Sagain.Expr.Parser;
using Sagain.Gizmo;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Query;
using Sagain.Serialize;
using Sagain.Str;
using Sagain.Style;
using Sagain.Sxpath;
using Sagain.Trans;
using Sagain.Tree;
using Sagain.Tree.Linked;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Cmd;

/// <summary>
/// Gizmo: a simple tool for making easily specified changes to an XML document, such as
/// deleting or renaming all the elements with a particular name, from a command line
/// (<c>sagain gizmo -s:source -q:script</c>).
/// </summary>
/// <remarks>
/// <para>It is in <c>Sagain.Cmd</c> with the other commands, as the namespace
/// <c>Sagain.Gizmo</c> (the Java's package <c>net.sf.saxon.gizmo</c>) takes the name.</para>
/// <para>Where the Java calls <c>System.exit</c>, the port throws
/// <see cref="CommandExitException"/>, as <see cref="Transform"/> does. Saxon-HE has no schema
/// processing, so <c>schema</c> and <c>validate</c> fail as in the Java's Saxon-HE, and the
/// schema they would load and the typed document they would make aren't kept. The
/// <c>transform</c> command compiles the stylesheet with the port's XSLT compiler (the Java uses
/// JAXP's <c>TransformerFactory</c>).</para>
/// <para>New in the port: <see cref="Gizmo(string[], TextWriter)"/>, which sends the output to a
/// writer, so a program (or a test) can run a script without a console.</para>
/// </remarks>
internal class Gizmo
{
    private readonly Configuration _config;
    private readonly IndependentContext _env;
    private DocumentImpl? _currentDoc;
    private bool _unsaved;
    private readonly Dictionary<StructuredQName, IGroundedValue> _variables = [];
    private readonly Dictionary<string, SubCommand> _subCommands = new(StringComparer.Ordinal);
    private readonly ITalker? _talker;
    private readonly List<DocumentImpl> _undoBuffer = [];
    private TextWriter _sysOut = Console.Out;

    private sealed class SubCommand(string name, string helpText, Action<StringBuilder> action)
    {
        public string Name { get; } = name;

        public string HelpText { get; } = helpText;

        public Action<StringBuilder> Action { get; } = action;
    }

    private void AddCommand(string name, string helpText, Action<StringBuilder> action) =>
        _subCommands[name] = new SubCommand(name, helpText, action);

    private void InitSubCommands()
    {
        AddCommand("call",
                   "call {filename} -- execute script from a file",
                   Call);
        AddCommand("copy",
                   "copy {expression} -- make deep copy of all selected nodes",
                   Copy);
        AddCommand("delete",
                   "delete {expression} -- delete all selected nodes, with their content",
                   Delete);
        AddCommand("follow",
                   "follow {expression} with {query} -- add result of query after each selected node",
                   cmd => Update(cmd, "follow"));
        AddCommand("help",
                   "help {keyword} -- help on a specific command, or '?' for all commands",
                   Help);
        AddCommand("list",
                   "list {expression} -- display paths of selected nodes",
                   List);
        AddCommand("load",
                   "load {fileName} -- load new source document from file",
                   Load);
        AddCommand("namespace",
                   "namespace {prefix} {uri} -- bind namespace prefix to URI",
                   Namespace);
        AddCommand("paths",
                   "paths -- display all distinct element paths in the document",
                   _ => List(new StringBuilder("distinct-values(//*!('/'||string-join(ancestor-or-self::*!name(),'/')))")));
        AddCommand("precede",
                   "precede {expression} with {query} -- add result of query before each selected node",
                   cmd => Update(cmd, "precede"));
        AddCommand("prefix",
                   "prefix {expression} with {query} -- add result of query as first child of each selected node",
                   cmd => Update(cmd, "prefix"));
        AddCommand("quit",
                   "quit [now] -- stop Gizmo",
                   _ => throw new InvalidOperationException());
        AddCommand("rename",
                   "rename {expression-1} as {expression-2} -- change the name of selected nodes",
                   Rename);
        AddCommand("replace",
                   "replace {expression} with {query} -- replace selected nodes with result of query",
                   Replace);
        AddCommand("save",
                   "save {filename} {output-property=value}... -- save current document to file",
                   Save);
        AddCommand("schema",
                   "schema {filename} -- load XSD 1.1 schema for use in validation",
                   Schema);
        AddCommand("set",
                   "set {variable} = {expression} -- set variable to value of expression",
                   Set);
        AddCommand("show",
                   "show {expression} -- display value of expression",
                   Show);
        AddCommand("strip",
                   "strip -- delete whitespace text nodes",
                   _ => Delete(new StringBuilder("//text()[not(normalize-space())]")));
        AddCommand("suffix",
                   "suffix {expression} with {query} -- add result of query as last child of each selected node",
                   cmd => Update(cmd, "suffix"));
        AddCommand("transform",
                   "transform {filename} -- transform current document using stylesheet in named file",
                   TransformCommand);
        AddCommand("undo",
                   "undo -- revert the most recent changes",
                   Undo);
        AddCommand("update",
                   "update {expression} with {query} -- replace content of selected nodes with result of query",
                   cmd => Update(cmd, "content"));
        AddCommand("validate",
                   "validate -- validate against loaded schema and/or xsi:schemaLocation",
                   Validate);
        AddCommand("?", "", Help);
    }

    /// <summary>Runs Gizmo with the command line's arguments.</summary>
    /// <param name="args"><c>-s:</c> the source document, <c>-q:</c> a script to run.</param>
    public static void Main(string[] args) => _ = new Gizmo(args);

    /// <summary>Runs Gizmo: loads the source, then runs the script or talks to the user.</summary>
    /// <param name="args"><c>-s:</c> the source document, <c>-q:</c> a script to run.</param>
    public Gizmo(string[] args)
        : this(args, Console.Out)
    {
    }

    /// <summary>Runs Gizmo, writing its output to <paramref name="output"/>.</summary>
    /// <param name="args"><c>-s:</c> the source document, <c>-q:</c> a script to run.</param>
    /// <param name="output">Where the output goes.</param>
    /// <exception cref="CommandExitException">The source or the script can't be read, or a
    /// command in the script fails.</exception>
    public Gizmo(string[] args, TextWriter output)
    {
        if (args is null)
        {
            throw new ArgumentNullException(nameof(args));
        }
        _sysOut = output ?? throw new ArgumentNullException(nameof(output));
        InitSubCommands();
        _config = Configuration.NewConfiguration();
        var allow40 = _config.IsLicensedFeature(Configuration.LicenseFeature.EnterpriseXQuery);
        if (allow40)
        {
            _config.SetConfigurationProperty(Feature.AllowSyntaxExtensions, true);
        }
        _env = new IndependentContext(_config);
        _env.SetXPathLanguageLevel(allow40 ? 40 : 31);
        string? source = null;
        string? script = null;
        var interactive = true;
        foreach (var arg in args)
        {
            if (arg.StartsWith("-s:", StringComparison.Ordinal))
            {
                source = arg.Substring(3);
            }
            if (arg.StartsWith("-q:", StringComparison.Ordinal))
            {
                script = arg.Substring(3);
                interactive = false;
            }
        }
        _talker = InitTalker(script);

        var sortedNames = new List<string>(Keywords);
        sortedNames.Sort(StringComparer.Ordinal);
        _talker.SetAutoCompletion(sortedNames);

        if (source is not null)
        {
            try
            {
                Load(new StringBuilder(source));
            }
            catch (XPathException e)
            {
                Exit(e.Message);
            }
        }
        else
        {
            try
            {
                const string dummy = "<dummy/>";
                var ss = new StreamSource(new StringReader(dummy), null);
                var options = new ParseOptions()
                    .WithModel(TreeModel.LinkedTree)
                    .WithLineNumbering(true);
                _currentDoc = (DocumentImpl)_config.BuildDocumentTree(ss, options).RootNode;
            }
            catch (XPathException e)
            {
                Exit(e.Message);
            }
        }

        DeclareStandardNamespaces(_env);

        _sysOut.WriteLine("Saxon Gizmo " + SaxonVersion.ProductVersion);
        ExecuteCommands(_talker, interactive);
    }

    /// <summary>A Gizmo for tests: no talker and no document.</summary>
    /// <remarks>The Java sets XPath 4.0 syntax unconditionally here, which Saxon-HE refuses with
    /// a LicenseException, so the constructor can't be used at all (SAXON-BUGS.md 155). The
    /// port makes the same licence check as the main constructor.</remarks>
    public Gizmo()
    {
        InitSubCommands();
        _talker = null;
        _config = Configuration.NewConfiguration();
        var allow40 = _config.IsLicensedFeature(Configuration.LicenseFeature.EnterpriseXQuery);
        if (allow40)
        {
            _config.SetConfigurationProperty(Feature.AllowSyntaxExtensions, true);
        }
        _env = new IndependentContext(_config);
        _env.SetXPathLanguageLevel(allow40 ? 40 : 31);
        DeclareStandardNamespaces(_env);
    }

    // The Java repeats these declarations in both constructors.
    private static void DeclareStandardNamespaces(IndependentContext env)
    {
        env.DeclareNamespace("xml", NamespaceUri.Xml);
        env.DeclareNamespace("xsl", NamespaceUri.Xslt);
        env.DeclareNamespace("saxon", NamespaceUri.Saxon);
        env.DeclareNamespace("xs", NamespaceUri.Schema);
        env.DeclareNamespace("xsi", NamespaceUri.SchemaInstance);
        env.DeclareNamespace("fn", NamespaceUri.Fn);
        env.DeclareNamespace("math", NamespaceUri.Math);
        env.DeclareNamespace("map", NamespaceUri.MapFunctions);
        env.DeclareNamespace("array", NamespaceUri.ArrayFunctions);
        env.DeclareNamespace("", NamespaceUri.Null);

        env.UnprefixedElementMatchingPolicy = Sagain.Api.UnprefixedElementMatchingPolicy.AnyNamespace;
    }

    // The Java prints the message to System.err and calls System.exit(2).
    private static void Exit(string message)
    {
        Console.Error.WriteLine(message);
        throw new CommandExitException(2, message);
    }

    /// <summary>The configuration.</summary>
    public Configuration Configuration => _config;

    /// <summary>The current document (for testing purposes).</summary>
    public DocumentImpl? CurrentDoc
    {
        get => _currentDoc;
        set => _currentDoc = value;
    }

    /// <summary>Runs one command (for testing purposes).</summary>
    /// <param name="command">The command.</param>
    /// <returns>What the command wrote.</returns>
    /// <exception cref="XPathException">The command fails.</exception>
    public string ExecuteTestCommand(string command)
    {
        if (command is null)
        {
            throw new ArgumentNullException(nameof(command));
        }
        var outStream = new StringWriter();
        _sysOut = outStream;
        var space = command.IndexOf(' ');
        if (space < 0)
        {
            space = command.Length;
        }
        var keyword = command.Substring(0, space);
        var remainder = Serialize.JsonSerializer.JavaTrim(command.Substring(space));
        if (!_subCommands.TryGetValue(keyword, out var cmd))
        {
            // Saxon bug (SAXON-BUGS.md, 153): the Java's message is the text of its own code.
            throw new XPathException("Unknown command " + keyword);
        }
        cmd.Action(new StringBuilder(remainder));
        return outStream.ToString();
    }

    /// <summary>Makes the talker: the console, or a script's lines.</summary>
    /// <param name="script">The script's file name, or null to talk to the user.</param>
    protected virtual ITalker InitTalker(string? script)
    {
        if (script is null)
        {
            return new ConsoleTalker();
        }
        try
        {
            // The Java reads the script through a FileInputStream it never closes; the port
            // reads it whole, so Gizmo holds no open file (on Windows one can't be deleted).
            return new DefaultTalker(new StringReader(File.ReadAllText(script)), _sysOut);
        }
        catch (IOException e)
        {
            Exit(e.Message);
            throw;
        }
    }

    private void ExecuteCommands(ITalker talker, bool interactive)
    {
        var emptyLines = 0;
        while (true)
        {
            try
            {
                var command = talker.Exchange("");
                if (command.Length == 0 && !interactive)
                {
                    return;
                }
                while (command.Length == 0)
                {
                    if (emptyLines++ > 2)
                    {
                        command = talker.Exchange("To exit, type 'quit'. For help, type 'help'");
                    }
                }
                emptyLines = 0;
                var space = command.IndexOf(' ');
                if (space < 0)
                {
                    space = command.Length;
                }
                var keyword = command.Substring(0, space);
                var remainder = Serialize.JsonSerializer.JavaTrim(command.Substring(space));
                if (keyword == "quit")
                {
                    var quit = true;
                    if (interactive && _unsaved && remainder != "now")
                    {
                        while (true)
                        {
                            var answer = talker.Exchange("Quit without saving? (Y|N)");
                            if (answer.Equals("y", StringComparison.OrdinalIgnoreCase))
                            {
                                break;
                            }
                            if (answer.Equals("n", StringComparison.OrdinalIgnoreCase))
                            {
                                quit = false;
                                break;
                            }
                            // continue
                        }
                    }
                    if (quit)
                    {
                        break;
                    }
                    continue;
                }
                if (!_subCommands.TryGetValue(keyword, out var cmd))
                {
                    if (interactive)
                    {
                        _sysOut.WriteLine("Unknown command " + keyword + " (Use 'quit' to exit)");
                        Help(new StringBuilder("?"));
                    }
                    else
                    {
                        // Saxon bug (SAXON-BUGS.md, 153): the Java's message is the text of its own code.
                        throw new XPathException("Unknown command " + keyword);
                    }
                }
                else
                {
                    cmd.Action(new StringBuilder(remainder));
                }
            }
            catch (XPathException e)
            {
                _sysOut.WriteLine(e.ShowErrorCode() + ": " + e.Message);
                if (!interactive)
                {
                    _sysOut.Flush();
                    throw new CommandExitException(2, e.Message);
                }
            }
        }
    }

    private void Help(StringBuilder? command)
    {
        var cmd = command is null ? null : Serialize.JsonSerializer.JavaTrim(command.ToString());
        if (string.IsNullOrEmpty(cmd) || cmd == "help" || cmd == "?")
        {
            _sysOut.WriteLine("Commands available:");
            var commands = new List<string>(_subCommands.Keys);
            commands.Sort(StringComparer.Ordinal);
            foreach (var c in commands)
            {
                _sysOut.WriteLine("  " + _subCommands[c].HelpText);
            }
        }
        else
        {
            if (!_subCommands.TryGetValue(cmd!, out var entry))
            {
                Help(null);
            }
            else
            {
                _sysOut.WriteLine(entry.HelpText);
            }
        }
    }

    // Reads an XPath expression from the start of the buffer, evaluates it, and returns an
    // iterator over the result; the buffer keeps whatever follows the expression.
    private ISequenceIterator GetSelectedItems(StringBuilder selection, Func<Tokenizer, bool> finished)
    {
        var expr = GetExpression(selection, finished);
        return EvaluateExpression(expr, _currentDoc);
    }

    private List<INodeInfo> ListOfSelectedItems(StringBuilder selection, Func<Tokenizer, bool> terminator)
    {
        // Gather all the items first, then delete them. See bug 5106
        var nodes = new List<INodeInfo>();
        var iter = GetSelectedItems(selection, terminator);
        for (IItem? node; (node = iter.Next()) is not null;)
        {
            nodes.Add((INodeInfo)node);
        }
        return nodes;
    }

    private XPathExpression GetExpression(StringBuilder selection, Func<Tokenizer, bool> terminator)
    {
        var evaluator = new XPathEvaluator(_config) { StaticContext = _env };
        foreach (var var in _variables.Keys)
        {
            _env.DeclareVariable(var);
        }
        var scanner = new XPathParser(_env);
        scanner.Parse(selection.ToString(), 0, terminator, _env);
        var endPoint = scanner.OffsetAfterParsing;
        var expr = evaluator.CreateExpression(selection.ToString(0, endPoint));
        selection.Remove(0, endPoint);
        return expr;
    }

    private XQueryExpression GetQuery(StringBuilder query)
    {
        var sqc = _config.NewStaticQueryContext();
        foreach (var var in _variables)
        {
            sqc.DeclareGlobalVariable(var.Key, SequenceType.AnySequence, var.Value, false);
        }
        foreach (var prefix in _env.Prefixes())
        {
            sqc.DeclareNamespace(prefix, _env.GetUriForPrefix(prefix, true)!);
        }
        return sqc.CompileQuery(query.ToString());
    }

    private ISequenceIterator EvaluateExpression(XPathExpression expr, IItem? contextItem)
    {
        var context = expr.CreateDynamicContext(contextItem);
        foreach (var var in _variables)
        {
            var v = _env.GetExternalVariable(var.Key);
            context.SetVariable(v!, var.Value);
        }
        return expr.Iterate(context);
    }

    private ISequenceIterator EvaluateQuery(XQueryExpression expr, IItem contextItem)
    {
        var context = new DynamicQueryContext(_config);
        context.SetContextItem(contextItem);
        return expr.Iterator(context);
    }

    private StructuredQName GetQName(string @in) =>
        StructuredQName.FromLexicalQName(@in, false, StructuredQName.Qupl, _env.NamespaceResolver);

    private DocumentImpl NeedCurrentDoc() =>
        _currentDoc ?? throw new XPathException("No source document available");

    private void SaveCurrentDoc()
    {
        var builder = new LinkedTreeBuilder(_config.MakePipelineConfiguration(), Durability.Mutable);
        NeedCurrentDoc().Copy(builder, CopyOptions.AllNamespaces, Loc.None);
        var copy = (DocumentImpl)builder.CurrentRoot!;
        _undoBuffer.Add(_currentDoc!);
        _currentDoc = copy;
        if (_undoBuffer.Count > 20)
        {
            _undoBuffer.RemoveAt(0);
        }
    }

    private void Copy(StringBuilder buffer)
    {
        NeedCurrentDoc();
        var iter = GetSelectedItems(buffer, Tokenizer.EndOfInput);
        var builder = new LinkedTreeBuilder(_config.MakePipelineConfiguration(), Durability.Mutable);
        builder.Open();
        builder.StartDocument(0);
        for (IItem? item; (item = iter.Next()) is not null;)
        {
            if (item is INodeInfo node)
            {
                node.Copy(builder, CopyOptions.AllNamespaces, Loc.None);
            }
            else
            {
                throw new XPathException("Selected item is not a node");
            }
        }
        _currentDoc = (DocumentImpl)builder.CurrentRoot!;
        _unsaved = true;
    }

    private void DropElementIndexes() => _currentDoc!.ResetIndexes();

    private void Delete(StringBuilder buffer)
    {
        NeedCurrentDoc();
        SaveCurrentDoc();
        // Gather all the items first, then delete them. See bug 5106
        var nodes = ListOfSelectedItems(buffer, Tokenizer.EndOfInput);
        // Drop element indexes
        DropElementIndexes();
        foreach (IItem item in nodes)
        {
            if (item is IMutableNodeInfo mutable)
            {
                mutable.Delete();
                _unsaved = true;
            }
            else if (item is NamespaceNode ns)
            {
                if (ns.Parent is IMutableNodeInfo parent)
                {
                    try
                    {
                        parent.RemoveNamespace(ns.LocalPart);
                    }
                    catch (Exception e) when (e is not OutOfMemoryException)
                    {
                        throw new XPathException("Cannot remove namespace: " + e.Message);
                    }
                }
                _unsaved = true;
            }
            else
            {
                throw new XPathException("Selected item is not a mutable node");
            }
        }
    }

    private static readonly string[] Keywords =
    [
        "ancestor::", "ancestor-or-self::", "array", "attribute", "cast as", "castable as", "child::",
        "comment()", "descendant::", "descendant-or-self::", "document-node()", "element()", "else",
        "empty-sequence()", "every", "except", "following::", "following-sibling::", "function",
        "instance of", "intersect", "item()", "namespace::", "namespace-node()", "node()", "parent::",
        "preceding::", "preceding-sibling::", "processing-instruction()", "return", "satisfies",
        "schema-attribute", "schema-element", "self::", "some", "text()", "then", "treat as",
        "union",
    ];

    // Java String.replaceFirst("^~", home): a leading ~ is the user's home directory. The
    // home directory goes in as it is; the Java's replacement string would read a backslash or
    // '$' in it as an escape (see ARCHITECTURE.md, Gizmo).
    private static string ExpandHome(string fileName) =>
        fileName.StartsWith("~", StringComparison.Ordinal)
            ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + fileName.Substring(1)
            : fileName;

    private void Load(StringBuilder source)
    {
        var fileName = ExpandHome(source.ToString());
        var ss = new StreamSource { SystemId = Resource.JavaFile.ToUri(fileName) };
        var options = new ParseOptions()
            .WithModel(TreeModel.LinkedTree)
            .WithLineNumbering(true);
        _currentDoc = (DocumentImpl)_config.BuildDocumentTree(ss, options).RootNode;
        var names = new HashSet<string>(StringComparer.Ordinal);
        var allElements = _currentDoc.IterateDescendantAxis(NodeKindType.Element);
        for (INodeInfo? element; (element = (INodeInfo?)allElements.Next()) is not null;)
        {
            names.Add(element.LocalPart);
            var allAtts = element.IterateAttributeAxis(AnyGNode.Instance);
            for (INodeInfo? att; (att = (INodeInfo?)allAtts.Next()) is not null;)
            {
                names.Add("@" + att.LocalPart);
            }
        }
        var sortedNames = new List<string>(names);
        sortedNames.AddRange(Keywords);
        sortedNames.Sort(StringComparer.Ordinal);
        _talker!.SetAutoCompletion(sortedNames);
    }

    private void Call(StringBuilder source)
    {
        StreamReader input;
        try
        {
            input = new StreamReader(source.ToString());
        }
        catch (IOException e)
        {
            throw new XPathException("Script not found: " + e.Message);
        }
        using (input)
        {
            var talker = new DefaultTalker(input, _sysOut);
            ExecuteCommands(talker, false);
        }
    }

    private void Namespace(StringBuilder buffer)
    {
        var ws = buffer.ToString().IndexOf(' ');
        if (ws < 0)
        {
            throw new XPathException("No namespace prefix supplied");
        }
        var prefix = Serialize.JsonSerializer.JavaTrim(buffer.ToString(0, ws));
        var uri = Serialize.JsonSerializer.JavaTrim(buffer.ToString(ws, buffer.Length - ws));
        _env.DeclareNamespace(prefix, NamespaceUri.Of(uri));
    }

    private void Rename(StringBuilder buffer)
    {
        NeedCurrentDoc();
        SaveCurrentDoc();
        var nodes = ListOfSelectedItems(buffer, Tokenizer.FinishOnKeyword("as"));
        DropElementIndexes();
        buffer.Remove(0, Math.Min(3, buffer.Length));
        var renamer = GetExpression(buffer, Tokenizer.EndOfInput);
        foreach (var item in nodes)
        {
            if (item is IMutableNodeInfo mutable)
            {
                var newName = EvaluateExpression(renamer, item).Next();
                StructuredQName newQName;
                if (newName is QNameValue qName)
                {
                    newQName = qName.StructuredQName;
                }
                else if (newName is AtomicValue)
                {
                    newQName = GetQName(newName.StringValue);
                }
                else
                {
                    throw new XPathException("New name must evaluate to a string or QName");
                }
                mutable.Rename(new FingerprintedQName(newQName, _config.NamePool), true);
            }
            else
            {
                throw new XPathException("Selected item is not a renameable node");
            }
        }
    }

    private Orphan TextOrphan(UnicodeString value)
    {
        var orphan = new Orphan(_config);
        orphan.SetNodeKind(SaxonType.Text);
        orphan.SetStringValue(value);
        return orphan;
    }

    private void Replace(StringBuilder buffer)
    {
        NeedCurrentDoc();
        SaveCurrentDoc();
        var nodes = ListOfSelectedItems(buffer, Tokenizer.FinishOnKeyword("with"));
        DropElementIndexes();
        buffer.Remove(0, Math.Min(5, buffer.Length));
        var replacement = GetQuery(buffer);
        foreach (var item in nodes)
        {
            if (item is IMutableNodeInfo target)
            {
                var newValue = SequenceTool.ToGroundedValue(EvaluateQuery(replacement, item));
                if (newValue is AtomicValue atomic)
                {
                    newValue = TextOrphan(atomic.UnicodeStringValue);
                }
                switch (target.NodeKind)
                {
                    case SaxonType.Document:
                        throw new XPathException("Cannot replace a document node");
                    case SaxonType.Element:
                    case SaxonType.Comment:
                    case SaxonType.Text:
                    case SaxonType.ProcessingInstruction:
                        var newChildren = new List<INodeInfo>();
                        foreach (var it in newValue.Items())
                        {
                            if (it is INodeInfo node)
                            {
                                switch (node.NodeKind)
                                {
                                    case SaxonType.Attribute:
                                        throw new XPathException("Cannot replace non-attribute with attribute");
                                    case SaxonType.Namespace:
                                        throw new XPathException("Cannot replace non-namespace node with namespace node");
                                    case SaxonType.Document:
                                        foreach (var kid in node.Children())
                                        {
                                            newChildren.Add(kid);
                                        }
                                        break;
                                    default:
                                        newChildren.Add(node);
                                        break;
                                }
                            }
                            else if (it is AtomicValue)
                            {
                                newChildren.Add(TextOrphan(it.UnicodeStringValue));
                            }
                        }
                        if (newChildren.Count != 0)
                        {
                            target.Replace([.. newChildren], true);
                        }
                        break;
                    case SaxonType.Attribute:
                        // Saxon bug (SAXON-BUGS.md, 154): the Java asks for the attribute's parent
                        // after removing it, when it has none (a NullPointerException), and then
                        // falls through to "Cannot replace a namespace node".
                        var parent = (IMutableNodeInfo)target.Parent!;
                        parent.RemoveAttribute(target);
                        if (newValue.Length > 0)
                        {
                            if (newValue.Length == 1
                                && newValue.ItemAt(0) is INodeInfo { NodeKind: SaxonType.Attribute } att)
                            {
                                parent.AddAttribute(
                                    NameOfNode.MakeName(att), (ISimpleType)att.SchemaType!, att.StringValue, 0, true);
                            }
                            else
                            {
                                throw new XPathException("Replacement for an attribute must be an attribute");
                            }
                        }
                        break;
                    default:
                        throw new XPathException("Cannot replace a namespace node");
                }
            }
            else
            {
                throw new XPathException("Selected item is not a mutable node");
            }
        }
        _unsaved = true;
    }

    private void Undo(StringBuilder buffer)
    {
        var len = _undoBuffer.Count;
        if (len > 0)
        {
            _currentDoc = _undoBuffer[len - 1];
            _undoBuffer.RemoveAt(len - 1);
        }
        else
        {
            throw new XPathException("Nothing to undo");
        }
    }

    private void Update(StringBuilder buffer, string where)
    {
        NeedCurrentDoc();
        SaveCurrentDoc();
        var nodes = ListOfSelectedItems(buffer, Tokenizer.FinishOnKeyword("with"));
        DropElementIndexes();
        buffer.Remove(0, Math.Min("with".Length, buffer.Length));
        var newContent = GetQuery(buffer);
        foreach (var item in nodes)
        {
            if (item is IMutableNodeInfo target)
            {
                var newValue = SequenceTool.ToGroundedValue(EvaluateQuery(newContent, item));
                if (newValue is AtomicValue atomic && where == "content")
                {
                    target.ReplaceStringValue(atomic.UnicodeStringValue);
                }
                else
                {
                    var replacement = new List<INodeInfo>();
                    var replacementAtts = new List<INodeInfo>();
                    foreach (var it in newValue.Items())
                    {
                        if (it is INodeInfo node)
                        {
                            switch (node.NodeKind)
                            {
                                case SaxonType.Attribute:
                                    replacementAtts.Add(node);
                                    break;
                                case SaxonType.Namespace:
                                    throw new XPathException("Cannot replace namespace nodes");
                                case SaxonType.Document:
                                    foreach (var kid in node.Children())
                                    {
                                        replacement.Add(kid);
                                    }
                                    break;
                                default:
                                    replacement.Add(node);
                                    break;
                            }
                        }
                        else if (it is AtomicValue)
                        {
                            replacement.Add(TextOrphan(it.UnicodeStringValue));
                        }
                    }
                    if (replacementAtts.Count != 0 && !(where == "prefix" || where == "update"))
                    {
                        throw new XPathException("Cannot supply attributes for " + where + " command (use 'prefix')");
                    }
                    if (replacement.Count != 0)
                    {
                        // Bug 6489 - copy the replacement elements
                        var childArray = CopyNodes(_config, replacement);
                        switch (where)
                        {
                            case "content":
                                target.Replace(childArray, true);
                                break;
                            case "precede":
                                target.InsertSiblings(childArray, true, true);
                                break;
                            case "follow":
                                target.InsertSiblings(childArray, false, true);
                                break;
                            case "prefix":
                                target.InsertChildren(childArray, true, true);
                                break;
                            default: // "suffix"
                                target.InsertChildren(childArray, false, true);
                                break;
                        }
                    }

                    foreach (var att in replacementAtts)
                    {
                        var attName = NameOfNode.MakeName(att);
                        var existing = (INodeInfo?)target.IterateAttributeAxis(
                            NamedXNodeType.Make(SaxonType.Attribute, att.NamespaceUri, att.LocalPart, _config)).Next();
                        if (existing is not null)
                        {
                            target.RemoveAttribute(existing);
                        }
                        target.AddAttribute(attName, BuiltInAtomicType.UntypedAtomic, att.StringValue, 0, true);
                    }
                }
            }
            else
            {
                throw new XPathException("Selected item is not a mutable node");
            }
        }
        _unsaved = true;
    }

    private static INodeInfo[] CopyNodes(Configuration config, IEnumerable<INodeInfo> supplied)
    {
        // Make copies of the inserted nodes, and convert them to use the same object model implementation
        // as the node into which they are being inserted

        var pipe = config.MakePipelineConfiguration();
        var builder = new LinkedTreeBuilder(pipe, Durability.Mutable) { AllocateSequenceNumbers = false };

        var @out = new TreeReceiver(builder) { PipelineConfiguration = pipe };

        @out.Open();
        @out.StartDocument(ReceiverOption.None);

        var copyNs = ReceiverOption.AllNamespaces;
        foreach (var n in supplied)
        {
            @out.Append(n, Loc.None, copyNs);
        }

        @out.EndDocument();
        @out.Close();

        var root = builder.CurrentRoot!;
        var top = root.IterateChildAxis(AnyGNode.Instance);
        var extent = SequenceExtent.From(top);
        var len = extent.Length;
        var array = new INodeInfo[len];
        for (var i = 0; i < len; i++)
        {
            array[i] = (INodeInfo)extent.ItemAt(i)!;
        }
        return array;
    }

    private void Save(StringBuilder buffer)
    {
        var doc = NeedCurrentDoc();
        using var tokens = Whitespace.Tokens(buffer.ToString()).GetEnumerator();
        if (!tokens.MoveNext())
        {
            throw new XPathException("No file name supplied");
        }
        var fileName = tokens.Current;
        var dest = new FileInfo(fileName.StringValue);
        if (dest.Exists)
        {
            while (true)
            {
                var answer = _talker!.Exchange("Overwrite existing file? (Y|N)");
                if (answer.Equals("y", StringComparison.OrdinalIgnoreCase))
                {
                    break;
                }
                if (answer.Equals("n", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
                //continue;
            }
        }
        var props = new SerializationProperties();
        while (tokens.MoveNext())
        {
            var prop = tokens.Current;
            try
            {
                var parts = prop.StringValue.Split('=');
                props.SetProperty(Serialize.JsonSerializer.JavaTrim(parts[0]), Serialize.JsonSerializer.JavaTrim(parts[1]));
            }
            catch (Exception e) when (e is IndexOutOfRangeException or ArgumentException or XPathException)
            {
                _sysOut.WriteLine("Unrecognized output property '" + prop);
            }
        }
        var encoding = StandardResultDocumentResolver.GetEncoding(props.GetProperty(OutputKeys.Encoding));
        var writer = new UnicodeWriterToWriter(new StreamWriter(dest.FullName, false, encoding));
        try
        {
            var s = _config.SerializerFactory.GetReceiver(writer, props, _config.MakePipelineConfiguration());
            s.Open();
            doc.Copy(s, CopyOptions.AllNamespaces, Loc.None);
            s.Close();
        }
        finally
        {
            writer.Close();
        }
        _sysOut.WriteLine("Written to " + new FileInfo(fileName.StringValue).FullName);
        _unsaved = false;
    }

    private void Schema(StringBuilder buffer)
    {
        if (!_config.IsLicensedFeature(Configuration.LicenseFeature.SchemaValidation))
        {
            throw new XPathException("Schema processing is not supported in this Saxon configuration");
        }
        // Not reached in Saxon-HE, which has no schema processing.
        throw new XPathException("Schema processing is not supported in this Saxon configuration");
    }

    private void Set(StringBuilder buffer)
    {
        var text = buffer.ToString();
        var ws = text.IndexOf('=');
        if (ws < 0 || ws == text.Length - 1)
        {
            throw new XPathException("Format: set name = value");
        }
        var varName = Serialize.JsonSerializer.JavaTrim(text.Substring(0, ws));
        if (varName.StartsWith("$", StringComparison.Ordinal))
        {
            // forgive use of a leading '$'
            varName = varName.Substring(1);
        }
        if (varName.EndsWith(":", StringComparison.Ordinal))
        {
            // forgive use of `:=` in place of `=`
            varName = Serialize.JsonSerializer.JavaTrim(varName.Substring(0, varName.Length - 1));
        }
        var saved = _currentDoc;

        var value = SequenceTool.ToGroundedValue(
            GetSelectedItems(new StringBuilder(text.Substring(ws + 1)), Tokenizer.EndOfInput));
        if (varName == ".")
        {
            SaveCurrentDoc();
            if (value.Length == 1 && value.ItemAt(0) is DocumentImpl doc)
            {
                _currentDoc = doc;
            }
            else
            {
                try
                {
                    var builder = new LinkedTreeBuilder(_config.MakePipelineConfiguration(), Durability.Mutable);
                    var cco = new ComplexContentOutputter(builder);
                    cco.Open();
                    cco.StartDocument(0);
                    foreach (var it in value.Items())
                    {
                        cco.Append(it);
                    }
                    cco.EndDocument();
                    cco.Close();
                    _currentDoc = (DocumentImpl)builder.CurrentRoot!;
                }
                catch (XPathException e)
                {
                    throw new XPathException("Cannot save the value as a document (" + e.Message + ")");
                }
            }
        }
        else
        {
            var name = GetQName(varName);
            _variables[name] = value;
            _currentDoc = saved;
        }
    }

    private void Validate(StringBuilder buffer)
    {
        if (!_config.IsLicensedFeature(Configuration.LicenseFeature.SchemaValidation))
        {
            throw new XPathException("Schema processing is not supported in this Saxon configuration");
        }
        // Not reached in Saxon-HE, which has no schema processing.
        throw new XPathException("Schema processing is not supported in this Saxon configuration");
    }

    private void List(StringBuilder buffer)
    {
        NeedCurrentDoc();
        var iter = GetSelectedItems(buffer, Tokenizer.EndOfInput);
        var value = SequenceTool.ToGroundedValue(iter);
        var size = value.Length;
        if (size != 1)
        {
            _sysOut.WriteLine("Found " + size.ToString(System.Globalization.CultureInfo.InvariantCulture) + " items");
        }

        foreach (var item in value.Items())
        {
            if (item is INodeInfo node)
            {
                var lineNumber = node.LineNumber;
                var prefix = lineNumber >= 0
                    ? "Line " + lineNumber.ToString(System.Globalization.CultureInfo.InvariantCulture) + ": "
                    : "";
                _sysOut.WriteLine(prefix + Navigator.GetPath(node));
            }
            else
            {
                _sysOut.WriteLine(item.UnicodeStringValue.ToString());
            }
        }
    }

    private void Show(StringBuilder buffer)
    {
        NeedCurrentDoc();
        if (Serialize.JsonSerializer.JavaTrim(buffer.ToString()).Length == 0)
        {
            buffer = new StringBuilder(".");
        }
        var iter = GetSelectedItems(buffer, Tokenizer.EndOfInput);
        var value = SequenceTool.ToGroundedValue(iter);
        var size = value.Length;
        if (size != 1)
        {
            _sysOut.WriteLine("Found " + size.ToString(System.Globalization.CultureInfo.InvariantCulture) + " items");
        }
        foreach (var item in value.Items())
        {
            if (item is INodeInfo node)
            {
                _sysOut.WriteLine(QueryResult.Serialize(node));
            }
            else if (item is AtomicValue)
            {
                _sysOut.WriteLine(item.UnicodeStringValue.ToString());
            }
            else
            {
                var sw = new StringWriter();
                var props = new SerializationProperties();
                props.SetProperty("method", "adaptive");
                props.SetProperty("indent", "yes");
                var pipe = _config.MakePipelineConfiguration();
                pipe.SetHostLanguage(Sagain.Api.HostLanguage.XPATH, 40);
                var r = _config.SerializerFactory.GetReceiver(new UnicodeWriterToWriter(sw), props, pipe);
                r.Append(item);
                _sysOut.WriteLine(sw);
            }
        }
    }

    private void TransformCommand(StringBuilder buffer)
    {
        var doc = NeedCurrentDoc();
        SaveCurrentDoc();
        doc = _currentDoc!;
        var fileName = ExpandHome(buffer.ToString());
        var ss = new StreamSource { SystemId = Resource.JavaFile.ToUri(fileName) };
        var pss = Compilation.CompileSingletonPackage(_config, new CompilerInfo(_config), ss);
        var controller = pss.NewController();
        controller.InitializeController(new Expr.Instruct.GlobalParameterSet());
        var pipe = _config.MakePipelineConfiguration();
        var result = new LinkedTreeBuilder(pipe, Durability.Mutable);
        // As the Java's JAXP transformer (through XsltTransformer) does: the result is normalized
        // into a document, which the normalizer opens and closes.
        var destination = new SequenceNormalizerWithSpaceSeparator(result) { PipelineConfiguration = pipe };
        controller.SetGlobalContextItem(doc);
        controller.ApplyTemplates(doc, destination);
        _currentDoc = (DocumentImpl)result.CurrentRoot!;
    }
}
