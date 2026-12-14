// Ported from net/sf/saxon/query/XQueryParser.java (in part) (Saxon-HE 13.1).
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
using Saxon.Functions.Registry;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Serialize;
using Saxon.Str;
using Saxon.Trans;
using Saxon.Tree.Util;
using Saxon.Type;
using Saxon.Value;
using NamespaceConstant = Saxon.Lib.NamespaceConstant;
using ResourceRequest = Saxon.Lib.ResourceRequest;

namespace Saxon.Query;

/// <summary>
/// The parser for XQuery: the prolog of a module (its declarations), and the query body, whose
/// expressions extend XPath's.
/// </summary>
/// <remarks>
/// <para>
/// Ported: the version and module declarations, the prolog's setters, namespace, variable,
/// context item, function and option declarations, annotations, module imports and library
/// modules, XQuery's string literals (with entity and character references), FLWOR
/// expressions, node constructors, direct and computed (in XQueryParser.Constructors.cs), and
/// <c>typeswitch</c>, <c>switch</c>, <c>try</c>/<c>catch</c>, extension expressions, string
/// constructors and <c>validate</c> (in XQueryParser.Expressions.cs). Static errors are thrown
/// at once: the Java reports each to the error reporter, which this port hasn't got, then
/// throws it.
/// </para>
/// <para>
/// Not ported yet: XQuery 4.0's FLWOR clauses and Saxon's <c>trace</c> clause. Not ported:
/// schema imports and validation (Saxon-EE, so XQST0009), separately compiled libraries,
/// XQuery Update, memo functions, tracing, external functions, item type declarations (XQuery
/// 4.0), and the <c>saxon:output</c> option's parameter documents' character maps.
/// </para>
/// </remarks>
internal partial class XQueryParser : XPathParser
{
    private static readonly System.Text.RegularExpressions.Regex EncNamePattern =
        new("^[A-Za-z]([A-Za-z0-9._\\x2D])*$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private static readonly StructuredQName SaxonMemoFunction = new("saxon", NamespaceUri.Saxon, "memo-function");

    private readonly HashSet<StructuredQName> _outputPropertiesSeen = new();
    private readonly List<Import> _schemaImports = new(5);
    private readonly List<Import> _moduleImports = new(5);
    private int _errorCount;
    private XPathException? _firstError;
    private Executable? _executable;
    private OutputProperties? _parameterDocProperties;
    private bool _foundCopyNamespaces;
    private bool _foundBoundarySpaceDeclaration;
    private bool _foundOrderingDeclaration;
    private bool _foundEmptyOrderingDeclaration;
    private bool _foundDefaultCollation;
    private bool _foundConstructionDeclaration;
    private bool _foundDefaultFunctionNamespace;
    private bool _foundDefaultElementNamespace;
    private bool _foundBaseUriDeclaration;
    private bool _foundContextItemDeclaration;
    private bool _foundDefaultDecimalFormat;
    private bool _preambleProcessed;

    /// <summary>A parser for a module with the given static context.</summary>
    /// <param name="env">The module's static context.</param>
    public XQueryParser(QueryModule env)
        : base(env)
    {
        // Until proved otherwise
        SetLanguage(ParsedLanguage.XQuery, 31);
    }

    /// <summary>The namespaces of the modules imported.</summary>
    public HashSet<NamespaceUri> ImportedModules { get; } = new();

    private QueryModule Module => (QueryModule)StaticContext;

    /// <summary>The executable the query is compiled into.</summary>
    public Executable Executable
    {
        get => _executable ?? throw new InvalidOperationException("No executable");
        set => _executable = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Compiles a query: parses its prolog and body, and compiles them.</summary>
    /// <param name="query">The text of the query.</param>
    /// <param name="mainModule">The main module's static context.</param>
    /// <param name="config">The configuration.</param>
    /// <returns>The compiled query.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    public XQueryExpression MakeXQueryExpression(string query, QueryModule mainModule, Configuration config)
    {
        if (query is null)
        {
            throw new ArgumentNullException(nameof(query));
        }
        if (mainModule is null)
        {
            throw new ArgumentNullException(nameof(mainModule));
        }
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        SetLanguage(ParsedLanguage.XQuery, LanguageVersion);
        // The configuration is always XML 1.0 in the port.
        query = NormalizeLineEndings10(query);
        var exec = mainModule.Executable;
        if (exec is null)
        {
            exec = new Executable(config) { HostLanguage = HostLanguage.XQUERY, TopLevelPackage = mainModule.PackageData };
            Executable = exec;
        }
        var requirement = exec.GlobalContextRequirement;
        if (requirement is not null)
        {
            requirement.AddRequiredSequenceType(mainModule.RequiredContextValueType, true);
        }
        else if (mainModule.RequiredContextItemType != AnyItemType.Instance)
        {
            var req = new GlobalContextRequirement { IsExternal = true };
            req.AddRequiredSequenceType(mainModule.RequiredContextValueType, true);
            exec.GlobalContextRequirement = req;
        }
        var outputProps = new OutputProperties(config.DefaultSerializationProperties);
        if (outputProps.GetProperty(OutputKeys.Method) is null)
        {
            outputProps.SetProperty(OutputKeys.Method, "xml");
        }
        _parameterDocProperties = new OutputProperties(outputProps);
        exec.SetDefaultOutputProperties(new OutputProperties(_parameterDocProperties));
        // The Java starts the executable's function library with an ExecutableFunctionLibrary,
        // which holds XSLT's functions: for a query it's empty.
        exec.FunctionLibrary = new FunctionLibraryList();
        Executable = exec;
        CodeInjector = mainModule.CodeInjector;
        try
        {
            var exp = ParseQuery(query, mainModule);
            exec.FixupQueryModules(mainModule);
            var queryExp = config.MakeXQueryExpression(exp, mainModule);
            CreateRunTimeFunctionLibrary(mainModule, config, exec);
            return queryExp;
        }
        catch (XPathException e)
        {
            // The Java reports each error as it's raised (reportError), and here; the error
            // is reported once either way.
            if (!e.HasBeenReported)
            {
                mainModule.ReportStaticError(e);
            }
            throw;
        }
    }

    /// <summary>
    /// Makes the function library that's available at run time (for <c>function-lookup()</c>):
    /// it includes all the user-defined functions, whichever module they're in.
    /// </summary>
    /// <param name="mainModule">The main module.</param>
    /// <param name="config">The configuration.</param>
    /// <param name="exec">The executable.</param>
    public static void CreateRunTimeFunctionLibrary(QueryModule mainModule, Configuration config, Executable exec)
    {
        if (mainModule is null)
        {
            throw new ArgumentNullException(nameof(mainModule));
        }
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        if (exec is null)
        {
            throw new ArgumentNullException(nameof(exec));
        }
        var languageVersion = mainModule.XPathVersion;
        var userlib = exec.FunctionLibrary;
        var lib = new FunctionLibraryList();
        lib.AddFunctionLibrary(mainModule.BuiltInFunctionSet);
        lib.AddFunctionLibrary(config.GetBuiltInExtensionLibraryList(languageVersion));
        lib.AddFunctionLibrary(new ConstructorFunctionLibrary(config));
        lib.AddFunctionLibrary(config.IntegratedFunctionLibrary);
        lib.AddFunctionLibrary(mainModule.GlobalFunctionLibrary);
        if (userlib is not null)
        {
            lib.AddFunctionLibrary(userlib);
        }
        exec.FunctionLibrary = lib;
    }

    // Normalizes line endings as XML 1.1 does.
    internal static string NormalizeLineEndings11(string input)
    {
        if (input.IndexOf((char)0xd) < 0 && input.IndexOf((char)0x85) < 0 && input.IndexOf((char)0x2028) < 0)
        {
            return input;
        }
        var sb = new StringBuilder(input.Length);
        for (var i = 0; i < input.Length; i++)
        {
            var ch = input[i];
            switch (ch)
            {
                case (char)0x85:
                case (char)0x2028:
                    sb.Append((char)0xa);
                    break;
                case (char)0xd:
                    if (i < input.Length - 1 && (input[i + 1] == (char)0xa || input[i + 1] == (char)0x85))
                    {
                        i++;
                    }
                    sb.Append((char)0xa);
                    break;
                default:
                    sb.Append(ch);
                    break;
            }
        }
        return sb.ToString();
    }

    // Normalizes line endings as XML 1.0 does.
    internal static string NormalizeLineEndings10(string input)
    {
        if (input.IndexOf((char)0xd) < 0)
        {
            return input;
        }
        var sb = new StringBuilder(input.Length);
        for (var i = 0; i < input.Length; i++)
        {
            var ch = input[i];
            if (ch == 0xd)
            {
                if (i < input.Length - 1 && input[i + 1] == (char)0xa)
                {
                    i++;
                }
                sb.Append((char)0xa);
            }
            else
            {
                sb.Append(ch);
            }
        }
        return sb.ToString();
    }

    /// <inheritdoc/>
    protected override void CustomizeTokenizer(Tokenizer t)
    {
        if (t is null)
        {
            throw new ArgumentNullException(nameof(t));
        }
        t.IsXQuery = true;
    }

    // Parses the main module of a query: the version declaration, the prolog and the body.
    private Expression ParseQuery(string queryString, QueryModule env)
    {
        SetStaticContext(env);
        Language = ParsedLanguage.XQuery;
        var t = new Tokenizer { IsXQuery = true };
        LanguageVersion = env.XPathVersion;
        t.LanguageLevel = LanguageVersion;
        SetTokenizer(t);
        try
        {
            t.Tokenize(queryString, 0, -1);
        }
        catch (XPathException err)
        {
            Grumble(err.Message);
        }
        ParseVersionDeclaration();
        // The Java also allows them when the ALLOW_SYNTAX_EXTENSIONS feature is set.
        t.AllowSaxonExtensions = LanguageVersion >= 40 || env.Configuration.AllowSyntaxExtensions;
        env.XPathVersion = LanguageVersion;
        env.InitializeFunctionLibraries();
        var config = env.Configuration;
        QNameParser = new QNameParser(env.LiveNamespaceResolver)
            .WithAcceptEQName(true, LanguageVersion)
            .WithErrorOnBadSyntax("XPST0003")
            .WithErrorOnUnresolvedPrefix("XPST0081")
            .WithUnescaper(new Unescaper(config.ValidCharacterChecker).Unescape);
        ParseProlog();
        ProcessPreamble();
        var exp = ParseExpression();
        exp = MakeTracer(exp, null);
        if (t.CurrentToken != Token.Eof)
        {
            Grumble("Unexpected token " + CurrentTokenDisplay() + ": no further input expected");
        }
        SetLocation(exp);
        ExpressionTool.SetDeepRetainedStaticContext(exp, env.MakeRetainedStaticContext());
        if (_errorCount == 0)
        {
            return exp;
        }
        // The Java throws "One or more static errors were reported during query analysis"
        // with the first error's code; the port throws the first error, which has been
        // reported (ARCHITECTURE.md, "Differences").
        throw _firstError!;
    }

    private static readonly string[] AllowedVersions = ["1.0", "3.0", "3.1", "4.0"];

    // Parses the version declaration, if there is one, and sets the language version.
    private void ParseVersionDeclaration()
    {
        if (TryKeywordPair("xquery", "version"))
        {
            var queryVersion = Unescape(ExpectStringLiteral());
            if (Array.IndexOf(AllowedVersions, queryVersion) < 0)
            {
                Grumble("Invalid XQuery version " + queryVersion, "XQST0031");
            }
            var declaredVersion = queryVersion switch
            {
                "1.0" => 20, // XQuery 1.0 == XPath 2.0
                "3.0" => 30,
                "3.1" => 31,
                "4.0" => 40,
                _ => 31,
            };
            LanguageVersion = Math.Max(LanguageVersion, declaredVersion);
            StaticContext.PackageData.SetHostLanguage(HostLanguage.XQUERY, LanguageVersion);
            NextToken();
            if (IsKeyword("encoding"))
            {
                NextToken();
                var enc = ExpectStringLiteral();
                if (!EncNamePattern.IsMatch(Unescape(enc)))
                {
                    Grumble("Encoding name contains invalid characters", "XQST0087");
                }
                // we ignore the encoding now: it was handled earlier, while decoding the byte stream
                NextToken();
            }
            ReadToken(Token.Semicolon);
        }
        else if (TryKeywordPair("xquery", "encoding"))
        {
            var enc = ExpectStringLiteral();
            if (!EncNamePattern.IsMatch(Unescape(enc)))
            {
                Grumble("Encoding name contains invalid characters", "XQST0087");
            }
            NextToken();
            ReadToken(Token.Semicolon);
        }
    }

    // Parses the prolog: the declarations, each followed by ";".
    private void ParseProlog()
    {
        var allowModuleDecl = true;
        var allowDeclarations = true;
        while (true)
        {
            try
            {
                if (TryKeywordPair("module", "namespace"))
                {
                    var uri = Module.ModuleNamespace;
                    if (uri is null)
                    {
                        Grumble("Module declaration must not be used in a main module");
                    }
                    else
                    {
                        Grumble("Module declaration appears more than once");
                    }
                    if (!allowModuleDecl)
                    {
                        Grumble("Module declaration must precede other declarations in the query prolog");
                    }
                }
                allowModuleDecl = false;
                if (TryKeyword("declare"))
                {
                    if (TryKeyword("namespace"))
                    {
                        if (!allowDeclarations)
                        {
                            Grumble("Namespace declarations cannot follow variables, functions, or options");
                        }
                        ParseNamespaceDeclaration();
                    }
                    else if (Tokenizer.CurrentToken == Token.Percent)
                    {
                        // we have read "declare %"
                        ProcessPreamble();
                        allowDeclarations = false;
                        var annotationList = ParseAnnotationsList();
                        if (IsKeyword("function"))
                        {
                            annotationList.Check(StaticContext.Configuration, "DF");
                            ParseFunctionDeclaration(annotationList);
                        }
                        else if (IsKeyword("variable"))
                        {
                            annotationList.Check(StaticContext.Configuration, "DV");
                            ParseVariableDeclaration(annotationList);
                        }
                        else if (TryKeyword("type"))
                        {
                            annotationList.Check(StaticContext.Configuration, "DI");
                            ParseItemTypeDeclaration();
                        }
                        else
                        {
                            Grumble("Annotations can appear only in 'declare variable' and 'declare function'");
                        }
                    }
                    else if (TryKeyword("fixed"))
                    {
                        CheckLanguageVersion40("a fixed default namespace");
                        ReadKeyword("default");
                        var genre = ExpectName();
                        switch (genre)
                        {
                            case "element":
                                if (!allowDeclarations)
                                {
                                    Grumble("Namespace declarations cannot follow variables, functions, or options");
                                }
                                ParseDefaultElementNamespace(true);
                                break;
                            case "function":
                                if (!allowDeclarations)
                                {
                                    Grumble("Namespace declarations cannot follow variables, functions, or options");
                                }
                                ParseDefaultFunctionNamespace();
                                break;
                            default:
                                Grumble("After 'declare fixed default', expected 'element' or 'function'");
                                break;
                        }
                    }
                    else if (TryKeyword("default"))
                    {
                        var genre = ExpectName();
                        switch (genre)
                        {
                            case "element":
                                if (!allowDeclarations)
                                {
                                    Grumble("Namespace declarations cannot follow variables, functions, or options");
                                }
                                ParseDefaultElementNamespace(false);
                                break;
                            case "function":
                                if (!allowDeclarations)
                                {
                                    Grumble("Namespace declarations cannot follow variables, functions, or options");
                                }
                                ParseDefaultFunctionNamespace();
                                break;
                            case "collation":
                                if (!allowDeclarations)
                                {
                                    Grumble("Collation declarations must appear earlier in the prolog");
                                }
                                ParseDefaultCollation();
                                break;
                            case "order":
                                if (!allowDeclarations)
                                {
                                    Grumble("Order declarations must appear earlier in the prolog");
                                }
                                ParseDefaultOrder();
                                break;
                            case "decimal-format":
                                NextToken();
                                ParseDefaultDecimalFormat();
                                break;
                            default:
                                Grumble("After 'declare default', expected 'element', 'function', or 'collation'");
                                break;
                        }
                    }
                    else if (TryKeyword("boundary-space"))
                    {
                        if (!allowDeclarations)
                        {
                            Grumble("'declare boundary-space' must appear earlier in the query prolog");
                        }
                        ParseBoundarySpaceDeclaration();
                    }
                    else if (TryKeyword("ordering"))
                    {
                        if (!allowDeclarations)
                        {
                            Grumble("'declare ordering' must appear earlier in the query prolog");
                        }
                        ParseOrderingDeclaration();
                    }
                    else if (TryKeyword("copy-namespaces"))
                    {
                        if (!allowDeclarations)
                        {
                            Grumble("'declare copy-namespaces' must appear earlier in the query prolog");
                        }
                        ParseCopyNamespacesDeclaration();
                    }
                    else if (TryKeyword("base-uri"))
                    {
                        if (!allowDeclarations)
                        {
                            Grumble("'declare base-uri' must appear earlier in the query prolog");
                        }
                        ParseBaseUriDeclaration();
                    }
                    else if (TryKeyword("decimal-format"))
                    {
                        if (!allowDeclarations)
                        {
                            Grumble("'declare decimal-format' must appear earlier in the query prolog");
                        }
                        ParseDecimalFormatDeclaration();
                    }
                    else if (IsKeyword("variable"))
                    {
                        allowDeclarations = false;
                        ProcessPreamble();
                        ParseVariableDeclaration(AnnotationList.Empty);
                    }
                    else if (TryKeyword("context"))
                    {
                        allowDeclarations = false;
                        ProcessPreamble();
                        ParseContextItemDeclaration();
                    }
                    else if (IsKeyword("function"))
                    {
                        allowDeclarations = false;
                        ProcessPreamble();
                        ParseFunctionDeclaration(AnnotationList.Empty);
                    }
                    else if (TryKeyword("updating"))
                    {
                        ExpectKeyword("function");
                        allowDeclarations = false;
                        ProcessPreamble();
                        // Saxon-HE's parser extension (needUpdate)
                        Grumble("An updating function requires support for XQuery Update, available in Saxon-EE or higher");
                    }
                    else if (TryKeyword("option"))
                    {
                        allowDeclarations = false;
                        ParseOptionDeclaration();
                    }
                    else if (TryKeyword("type"))
                    {
                        CheckSyntaxExtensions("declare type");
                        allowDeclarations = false;
                        ParseItemTypeDeclaration();
                    }
                    else if (TryKeyword("construction"))
                    {
                        if (!allowDeclarations)
                        {
                            Grumble("'declare construction' must appear earlier in the query prolog");
                        }
                        ParseConstructionDeclaration();
                    }
                    else if (TryKeyword("revalidation"))
                    {
                        if (!allowDeclarations)
                        {
                            Grumble("'declare revalidation' must appear earlier in the query prolog");
                        }
                        ParseRevalidationDeclaration();
                    }
                    else
                    {
                        Grumble("Unknown keyword " + Tokenizer.CurrentToken + " after 'declare'");
                    }
                }
                else if (TryKeyword("import"))
                {
                    if (TryKeyword("schema"))
                    {
                        if (!allowDeclarations)
                        {
                            Grumble("Import schema must appear earlier in the prolog");
                        }
                        ParseSchemaImport();
                    }
                    else if (TryKeyword("module"))
                    {
                        if (!allowDeclarations)
                        {
                            Grumble("Import module must appear earlier in the prolog");
                        }
                        ParseModuleImport();
                    }
                    else
                    {
                        Grumble("Unknown keyword " + Tokenizer.CurrentToken + " after 'import'");
                    }
                }
                else if (Tokenizer.CurrentToken == Token.Eof)
                {
                    if (Module.ModuleNamespace is null)
                    {
                        Grumble("The main module must contain a query expression after any declarations in the prolog");
                    }
                    return;
                }
                else
                {
                    return;
                }
                ReadToken(Token.Semicolon);
            }
            catch (XPathException err)
            {
                err.MaybeSetLocation(MakeLocation());
                if (!err.HasBeenReported)
                {
                    ReportError(err);
                }
                // we've reported an error, attempt to recover by skipping to the
                // next semicolon
                while (Tokenizer.CurrentToken != Token.Semicolon)
                {
                    NextToken();
                    if (Tokenizer.CurrentToken == Token.Eof)
                    {
                        return;
                    }
                }
                NextToken();
            }
        }
    }

    // Counts and reports a static error to the module's error reporter, and throws it.
    // ParseProlog recovers from an error reported here, so that the errors in later
    // declarations are reported too; the query then fails with the first error's code.
    private void ReportError(XPathException exception)
    {
        _errorCount++;
        _firstError ??= exception;
        Module.ReportStaticError(exception);
        throw exception;
    }

    /// <inheritdoc/>
    protected override AnnotationList ParseAnnotationsList()
    {
        // we have read "declare" and have seen "%" as lookahead
        var annotations = new List<Annotation>();
        while (true)
        {
            NextToken();
            var name = ExpectName();
            var qName = MakeStructuredQName(name, NamespaceUri.Xquery);
            var uri = qName.NamespaceUri;
            var annotation = new Annotation(qName);
            if (uri == NamespaceUri.Xquery)
            {
                if (!qName.Equals(Annotation.Private) && !qName.Equals(Annotation.Public) &&
                    !qName.Equals(Annotation.Updating) && !qName.Equals(Annotation.Simple))
                {
                    Grumble("Unrecognized variable or function annotation " + qName.DisplayName, "XQST0045");
                }
            }
            else if (IsReservedInQuery(uri))
            {
                Grumble("The annotation " + Tokenizer.CurrentName() + " is in a reserved namespace", "XQST0045");
            }
            // otherwise ignore namespaced annotations
            NextToken();
            if (Tokenizer.CurrentToken == Token.LParen)
            {
                NextToken();
                if (Tokenizer.CurrentToken == Token.RParen)
                {
                    Grumble("Annotation parameter list cannot be empty");
                }
                while (true)
                {
                    annotation.AddAnnotationParameter(ParseConstant());
                    if (Tokenizer.CurrentToken == Token.RParen)
                    {
                        NextToken();
                        break;
                    }
                    ReadToken(Token.Comma);
                }
            }
            annotations.Add(annotation);
            if (Tokenizer.CurrentToken != Token.Percent)
            {
                return new AnnotationList(annotations).WithConfiguration(StaticContext.Configuration);
            }
        }
    }

    // Parses a literal parameter of an annotation. (XPath 4.0's negative numbers, QNames and
    // true() and false() are rejected in 3.1.)
    private AtomicValue ParseConstant()
    {
        var negative = Tokenizer.CurrentToken == Token.Minus;
        if (negative)
        {
            if (LanguageVersion < 40)
            {
                Grumble("Minus sign in annotation value requires 4.0 to be enabled");
            }
            NextToken();
        }
        if (Tokenizer.CurrentToken is StringLiteralToken str)
        {
            var value = str.Value;
            NextToken();
            return new StringValue(value);
        }
        if (Tokenizer.CurrentToken is NumericLiteralToken num)
        {
            var value = num.Value;
            NextToken();
            return value;
        }
        if ((IsKeyword("true") || IsKeyword("false")) && Tokenizer.PeekAhead() == Token.LParen && LanguageVersion < 40)
        {
            Grumble("Annotation values true() and false() require 4.0 to be enabled");
        }
        Grumble("Annotation parameter must be a literal");
        return new StringValue("");
    }

    // Applies the declarations that must take effect before variables and functions are
    // declared: the default collation, and the schema and module imports.
    private void ProcessPreamble()
    {
        if (_preambleProcessed)
        {
            return;
        }
        _preambleProcessed = true;
        if (_foundDefaultCollation)
        {
            var collationName = StaticContext.DefaultCollationName;
            try
            {
                var collationUri = new JavaUri(collationName);
                // The Java throws NullPointerException when there's no static base URI; the port
                // leaves the name unresolved, so it isn't a recognized collation (SAXON-BUGS.md, 65).
                if (!collationUri.IsAbsolute && StaticContext.StaticBaseUri is { } baseUri)
                {
                    collationName = new JavaUri(baseUri).Resolve(collationUri).ToString();
                }
            }
            catch (FormatException)
            {
                Grumble("Default collation name '" + collationName + "' is not a valid URI", "XQST0046");
                collationName = NamespaceConstant.CodepointCollationUri;
            }
            if (StaticContext.Configuration.GetCollation(collationName) is null)
            {
                Grumble("Default collation name '" + collationName + "' is not a recognized collation", "XQST0038");
                collationName = NamespaceConstant.CodepointCollationUri;
            }
            Module.DefaultCollationName = collationName;
        }
        // The Java applies the schema imports here (Saxon-EE).
        foreach (var imp in _moduleImports)
        {
            try
            {
                ApplyModuleImport(imp);
            }
            catch (XPathException err) when (!err.HasBeenReported)
            {
                throw err.MaybeWithLocation(MakeLocation(imp.Offset));
            }
        }
    }

    private void ParseDefaultCollation()
    {
        // <"default" "collation"> StringLiteral
        if (_foundDefaultCollation)
        {
            Grumble("default collation appears more than once", "XQST0038");
        }
        _foundDefaultCollation = true;
        NextToken();
        var uri = UriLiteral(ExpectStringLiteral());
        Module.DefaultCollationName = uri;
        NextToken();
    }

    private void ParseDefaultOrder()
    {
        if (_foundEmptyOrderingDeclaration)
        {
            Grumble("empty ordering declaration appears more than once", "XQST0069");
        }
        _foundEmptyOrderingDeclaration = true;
        NextToken();
        if (!IsKeyword("empty"))
        {
            Grumble("After 'declare default order', expected keyword 'empty'");
        }
        NextToken();
        if (IsKeyword("least"))
        {
            Module.IsEmptyLeast = true;
        }
        else if (IsKeyword("greatest"))
        {
            Module.IsEmptyLeast = false;
        }
        else
        {
            Grumble("After 'declare default order empty', expected keyword 'least' or 'greatest'");
        }
        NextToken();
    }

    private void ParseBoundarySpaceDeclaration()
    {
        if (_foundBoundarySpaceDeclaration)
        {
            Grumble("'declare boundary-space' appears more than once", "XQST0068");
        }
        _foundBoundarySpaceDeclaration = true;
        var action = ReadName();
        if (action == "preserve")
        {
            Module.IsPreserveBoundarySpace = true;
        }
        else if (action == "strip")
        {
            Module.IsPreserveBoundarySpace = false;
        }
        else
        {
            Grumble("boundary-space must be 'preserve' or 'strip'");
        }
    }

    private void ParseOrderingDeclaration()
    {
        if (_foundOrderingDeclaration)
        {
            Grumble("ordering mode declaration appears more than once", "XQST0065");
        }
        _foundOrderingDeclaration = true;
        var ordering = ReadName();
        if (ordering != "ordered" && ordering != "unordered")
        {
            Grumble("ordering mode must be 'ordered' or 'unordered'");
        }
        // Saxon ignores the ordering mode.
    }

    private void ParseCopyNamespacesDeclaration()
    {
        if (_foundCopyNamespaces)
        {
            Grumble("declare copy-namespaces appears more than once", "XQST0055");
        }
        _foundCopyNamespaces = true;
        var action = ReadName();
        if (action == "preserve")
        {
            Module.IsPreserveNamespaces = true;
        }
        else if (action == "no-preserve")
        {
            Module.IsPreserveNamespaces = false;
        }
        else
        {
            Grumble("copy-namespaces must be followed by 'preserve' or 'no-preserve'");
        }
        ReadToken(Token.Comma);
        action = ReadName();
        if (action == "inherit")
        {
            Module.IsInheritNamespaces = true;
        }
        else if (action == "no-inherit")
        {
            Module.IsInheritNamespaces = false;
        }
        else
        {
            Grumble("After the comma in the copy-namespaces declaration, expected 'inherit' or 'no-inherit'");
        }
    }

    private void ParseConstructionDeclaration()
    {
        if (_foundConstructionDeclaration)
        {
            Grumble("declare construction appears more than once", "XQST0067");
        }
        _foundConstructionDeclaration = true;
        var action = ReadName();
        int val;
        if (action == "preserve")
        {
            val = Validation.Preserve;
        }
        else if (action == "strip")
        {
            val = Validation.Strip;
        }
        else
        {
            Grumble("construction mode must be 'preserve' or 'strip'");
            val = Validation.Strip;
        }
        Module.ConstructionMode = val;
    }

    /// <summary>Parses <c>declare revalidation</c>, which only XQuery Update allows.</summary>
    /// <exception cref="XPathException">Always.</exception>
    protected virtual void ParseRevalidationDeclaration() =>
        // Saxon-HE's parser extension (needUpdate)
        Grumble("A revalidation declaration requires support for XQuery Update, available in Saxon-EE or higher");

    // Parses "import schema", which needs Saxon-EE (XQST0009).
    private static void ParseSchemaImport() => EnsureSchemaAware("import schema");

    /// <summary>Fails unless the configuration is schema-aware (never, in Saxon-HE).</summary>
    /// <param name="featureName">The feature, for the message.</param>
    /// <exception cref="XPathException">XQST0009.</exception>
    protected static void EnsureSchemaAware(string featureName) =>
        throw new XPathException("This Saxon version and license does not allow use of '" + featureName + "'", "XQST0009");

    private string ReadNamespaceBinding()
    {
        NextToken();
        var prefix = ReadName();
        ReadToken(Token.EqualsToken);
        return prefix;
    }

    private void ParseModuleImport()
    {
        var thisModule = Module;
        var mImport = new Import { Offset = Tokenizer.CurrentTokenStartOffset };
        string? prefix = null;
        if (IsKeyword("namespace"))
        {
            prefix = ReadNamespaceBinding();
        }
        if (Tokenizer.CurrentToken is StringLiteralToken)
        {
            var uri = NamespaceUri.Of(UriLiteral(ExpectStringLiteral()));
            CheckProhibitedPrefixes(prefix, uri);
            mImport.NamespaceUri = uri;
            if (uri.IsEmpty)
            {
                Grumble("Imported module namespace cannot be \"\"", "XQST0088");
            }
            if (ImportedModules.Contains(uri))
            {
                Grumble("Two 'import module' declarations specify the same module namespace", "XQST0047");
            }
            ImportedModules.Add(uri);
            thisModule.AddImportedNamespace(uri);
            NextToken();
            if (IsKeyword("at"))
            {
                do
                {
                    NextToken();
                    mImport.LocationUris.Add(UriLiteral(ExpectStringLiteral()));
                    NextToken();
                }
                while (Tokenizer.CurrentToken == Token.Comma);
            }
        }
        else
        {
            Grumble("After 'import module', expected 'namespace' or a string-literal");
        }
        if (prefix is not null)
        {
            var ns = mImport.NamespaceUri!;
            if (ns == thisModule.ModuleNamespace && ns == thisModule.CheckUriForPrefix(prefix))
            {
                // then do nothing: a duplicate declaration in this situation is not an error
            }
            else
            {
                try
                {
                    thisModule.DeclarePrologNamespace(prefix, ns);
                }
                catch (XPathException err)
                {
                    err.SetLocation(MakeLocation());
                    ReportError(err);
                }
            }
        }
        _moduleImports.Add(mImport);
    }

    // Loads and compiles the library modules a module import names, unless they're loaded
    // already. (The Java first looks for a separately compiled library, which isn't ported.)
    private void ApplyModuleImport(Import mImport)
    {
        var env = Module;
        var exec = Executable;

        // resolve the location URIs against the base URI
        for (var i = 0; i < mImport.LocationUris.Count; i++)
        {
            try
            {
                var uri = mImport.LocationUris[i];
                mImport.LocationUris[i] = ResolveUri.MakeAbsolute(uri, env.StaticBaseUri).ToString();
            }
            catch (FormatException e)
            {
                Grumble("Invalid URI " + mImport.LocationUris[i] + ": " + e.Message, "XQST0046", mImport.Offset);
            }
        }

        var ns = mImport.NamespaceUri!;
        if (!env.Configuration.XQueryMultipleModuleImports)
        {
            // Unless this option is set, a module already known for the module URI is used,
            // whatever its location URI.
            var known = exec.GetQueryLibraryModules(ns);
            if (known is not null && known.Count > 0)
            {
                env.AddImportedModule(known[0]);
                return;
            }
        }
        else
        {
            for (var h = mImport.LocationUris.Count - 1; h >= 0; h--)
            {
                if (exec.IsQueryLocationHintProcessed(mImport.LocationUris[h]))
                {
                    mImport.LocationUris.RemoveAt(h);
                }
            }
        }

        // If there are no location URIs left, and a module with the right module URI is known
        if (mImport.LocationUris.Count == 0)
        {
            var list = exec.GetQueryLibraryModules(ns);
            if (list is not null && list.Count > 0)
            {
                foreach (var target in list)
                {
                    env.AddImportedModule(target);
                }
                return;
            }
        }

        // Call the module URI resolver to find the remaining modules
        var resolver = env.UserQueryContext!.ModuleUriResolver;
        var hints = mImport.LocationUris.ToArray();
        StreamSource[]? sources = null;
        if (resolver is not null)
        {
            try
            {
                sources = resolver.Resolve(ns.ToString(), env.StaticBaseUri, hints);
            }
            catch (XPathException err)
            {
                Grumble("Failed to resolve URI of imported module: " + err.Message, "XQST0059", mImport.Offset);
            }
        }
        sources ??= env.Configuration.StandardModuleUriResolver.Resolve(ns.ToString(), env.StaticBaseUri, hints)!;

        foreach (var hint in mImport.LocationUris)
        {
            exec.AddQueryLocationHintProcessed(hint);
        }

        if (sources.Length == 0)
        {
            Grumble("Unable to locate query module " + ns, "XQST0059", mImport.Offset);
        }

        for (var m = 0; m < sources.Length; m++)
        {
            var ss = sources[m];
            var baseUri = ss.SystemId;
            if (baseUri is null)
            {
                baseUri = m < hints.Length ? hints[m] : env.StaticBaseUri;
                ss.SystemId = baseUri;
            }

            // Although the module wasn't loaded when we started, it may have been loaded since,
            // by a reference from another imported module.
            var existingModules = exec.GetQueryLibraryModules(ns);
            var loaded = false;
            if (existingModules is not null && m < hints.Length)
            {
                foreach (var existingModule in existingModules)
                {
                    var uri = existingModule.LocationUri;
                    if (uri is not null && uri.OriginalString == mImport.LocationUris[m])
                    {
                        loaded = true;
                        break;
                    }
                }
            }
            if (loaded)
            {
                break;
            }

            try
            {
                var queryText = QueryReader.ReadSourceQuery(env.Configuration, ss, env.Configuration.ValidCharacterChecker);
                ss.Stream?.Dispose();
                ss.Reader?.Dispose();
                QueryModule.MakeQueryModule(baseUri!, exec, env, queryText, ns);
            }
            catch (XPathException err)
            {
                ReportError(err.MaybeWithLocation(MakeLocation()));
            }
        }
    }

    /// <summary>Parses a library module: the module declaration and the prolog.</summary>
    /// <param name="queryString">The module's text.</param>
    /// <param name="env">The module's static context, which has its executable.</param>
    /// <exception cref="XPathException">A static error.</exception>
    public void ParseLibraryModule(string queryString, QueryModule env)
    {
        if (queryString is null)
        {
            throw new ArgumentNullException(nameof(queryString));
        }
        if (env is null)
        {
            throw new ArgumentNullException(nameof(env));
        }
        SetStaticContext(env);
        Language = ParsedLanguage.XQuery;
        var config = env.Configuration;
        // The configuration is always XML 1.0 in the port.
        queryString = NormalizeLineEndings10(queryString);
        Executable = env.Executable ?? throw new InvalidOperationException("Query library module has no associated Executable");
        var t = new Tokenizer { IsXQuery = true };
        LanguageVersion = env.XPathVersion;
        t.LanguageLevel = LanguageVersion;
        SetTokenizer(t);
        try
        {
            t.Tokenize(queryString, 0, -1);
        }
        catch (XPathException err)
        {
            Grumble(err.Message);
        }
        ParseVersionDeclaration();
        // The Java also allows them when the ALLOW_SYNTAX_EXTENSIONS feature is set.
        t.AllowSaxonExtensions = LanguageVersion >= 40 || config.AllowSyntaxExtensions;
        env.XPathVersion = LanguageVersion;
        QNameParser = new QNameParser(env.LiveNamespaceResolver)
            .WithAcceptEQName(true, LanguageVersion)
            .WithErrorOnBadSyntax("XPST0003")
            .WithErrorOnUnresolvedPrefix("XPST0081")
            .WithUnescaper(new Unescaper(config.ValidCharacterChecker).Unescape);
        env.InitializeFunctionLibraries();
        var startOffset = t.CurrentTokenStartOffset;
        if (!IsKeywordPair("module", "namespace"))
        {
            if (t.CurrentToken == Token.Eof)
            {
                Grumble("The file imported for module " + env.ModuleNamespace +
                        (queryString.Trim().Length == 0 ? " is empty" : " has no significant content"));
            }
            else
            {
                Grumble("The file imported for module " + env.ModuleNamespace + " is not a valid XQuery library module. " +
                        "The content starts: " + Err.Truncate30(StringView.Of(queryString.Substring(startOffset))));
            }
        }
        ParseModuleDeclaration();
        ParseProlog();
        ProcessPreamble();
        if (t.CurrentToken != Token.Eof)
        {
            Grumble("Unrecognized content found after the variable and function declarations in a library module");
        }
        if (_errorCount != 0)
        {
            // The Java throws "Static errors were reported in the imported library module" with
            // the first error's code; the port throws the first error (ARCHITECTURE.md, "Differences").
            throw _firstError!;
        }
    }

    private void ParseModuleDeclaration()
    {
        ReadKeyword("module");
        ReadKeyword("namespace");
        var prefix = ReadName();
        ReadToken(Token.EqualsToken);
        var ns = ExpectStringLiteral();
        var uri = NamespaceUri.Of(UriLiteral(ns));
        CheckProhibitedPrefixes(prefix, uri);
        if (uri.IsEmpty)
        {
            Grumble("Module namespace cannot be \"\"", "XQST0088");
        }
        NextToken();
        ReadToken(Token.Semicolon);
        try
        {
            Module.ModuleNamespace = uri;
            Module.DeclarePrologNamespace(prefix, uri);
            Executable.AddQueryLibraryModule(Module);
        }
        catch (XPathException err)
        {
            err.SetLocation(MakeLocation());
            ReportError(err);
        }
    }

    private void ParseBaseUriDeclaration()
    {
        if (_foundBaseUriDeclaration)
        {
            Grumble("Base URI Declaration may only appear once", "XQST0032");
        }
        _foundBaseUriDeclaration = true;
        var uri = UriLiteral(ExpectStringLiteral());
        try
        {
            // if the supplied URI is relative, try to resolve it
            if (!new JavaUri(uri).IsAbsolute)
            {
                uri = ResolveUri.MakeAbsolute(uri, StaticContext.StaticBaseUri).ToString();
            }
        }
        catch (FormatException)
        {
            // The spec says this "is not intrinsically an error", but can cause a failure later
        }
        Module.StaticBaseUri = uri;
        NextToken();
    }

    private void ParseDecimalFormatDeclaration()
    {
        var name = ReadName();
        var formatName = MakeStructuredQName(name, NamespaceUri.Null);
        if (StaticContext.DecimalFormatManager.GetNamedDecimalFormat(formatName) is not null)
        {
            Grumble("Duplicate declaration of decimal-format " + formatName.DisplayName, "XQST0111");
        }
        ParseDecimalFormatProperties(formatName);
    }

    private void ParseDefaultDecimalFormat()
    {
        if (_foundDefaultDecimalFormat)
        {
            Grumble("Duplicate declaration of default decimal-format", "XQST0111");
        }
        _foundDefaultDecimalFormat = true;
        ParseDecimalFormatProperties(null);
    }

    private void ParseDecimalFormatProperties(StructuredQName? formatName)
    {
        var outerOffset = Tokenizer.CurrentTokenStartOffset;
        var dfm = StaticContext.DecimalFormatManager;
        var dfs = formatName is null ? dfm.DefaultDecimalFormat : dfm.ObtainNamedDecimalFormat(formatName);
        dfs.SetHostLanguage(HostLanguage.XQUERY, 31);
        var propertyNames = new HashSet<string>();
        while (Tokenizer.CurrentToken != Token.Semicolon)
        {
            var offset = Tokenizer.CurrentTokenStartOffset;
            var propertyName = ExpectName();
            if (propertyNames.Contains(propertyName))
            {
                Grumble("Property name " + propertyName + " is defined more than once", "XQST0114", offset);
            }
            NextToken();
            ReadToken(Token.EqualsToken);
            var propertyValue = StringView.Of(Unescape(ExpectStringLiteral()));
            NextToken();
            propertyNames.Add(propertyName);
            dfs.SetProperty(propertyName, propertyValue);
        }
        try
        {
            dfs.CheckConsistency(formatName);
        }
        catch (XPathException err)
        {
            Grumble(err.Message, "XQST0098", outerOffset);
        }
    }

    private void ParseDefaultFunctionNamespace()
    {
        if (_foundDefaultFunctionNamespace)
        {
            Grumble("default function namespace appears more than once", "XQST0066");
        }
        _foundDefaultFunctionNamespace = true;
        NextToken();
        ReadKeyword("namespace");
        var uri = NamespaceUri.Of(UriLiteral(ExpectStringLiteral()));
        if (uri == NamespaceUri.Xml || uri == NamespaceUri.Xmlns)
        {
            Grumble("Reserved namespace used as default element/type namespace", "XQST0070");
        }
        Module.DefaultFunctionNamespace = uri;
        NextToken();
    }

    private void ParseDefaultElementNamespace(bool isFixedDefault)
    {
        if (_foundDefaultElementNamespace)
        {
            Grumble("default element namespace appears more than once", "XQST0066");
        }
        _foundDefaultElementNamespace = true;
        NextToken();
        ReadKeyword("namespace");
        var rawUri = ExpectStringLiteral();
        if (rawUri == "##any")
        {
            Module.UnprefixedElementMatchingPolicy = UnprefixedElementMatchingPolicy.AnyNamespace;
        }
        else
        {
            var uri = NamespaceUri.Of(UriLiteral(rawUri));
            if (uri == NamespaceUri.Xml || uri == NamespaceUri.Xmlns)
            {
                Grumble("Reserved namespace used as default element/type namespace", "XQST0070");
            }
            Module.SetDefaultElementNamespace(uri, isFixedDefault);
        }
        NextToken();
    }

    private void ParseNamespaceDeclaration()
    {
        var prefix = ReadName();
        if (!NameChecker.IsValidNCName(prefix))
        {
            Grumble("Invalid namespace prefix " + Err.Wrap(prefix));
        }
        ReadToken(Token.EqualsToken);
        var uri = NamespaceUri.Of(UriLiteral(ExpectStringLiteral()));
        CheckProhibitedPrefixes(prefix, uri);
        if (prefix == "xml")
        {
            // disallowed here even if bound to the correct namespace - erratum XQ.E19
            Grumble("Namespace prefix 'xml' cannot be declared", "XQST0070");
        }
        try
        {
            Module.DeclarePrologNamespace(prefix, uri);
        }
        catch (XPathException err)
        {
            err.SetLocation(MakeLocation());
            ReportError(err);
        }
        NextToken();
    }

    // Checks that a prefix and namespace may be bound to each other.
    private void CheckProhibitedPrefixes(string? prefix, NamespaceUri? uri)
    {
        if (!string.IsNullOrEmpty(prefix) && !NameChecker.IsValidNCName(prefix!))
        {
            Grumble("The namespace prefix " + Err.Wrap(prefix) + " is not a valid NCName");
        }
        prefix ??= "";
        uri ??= NamespaceUri.Null;
        if (prefix == "xmlns")
        {
            Grumble("The namespace prefix 'xmlns' cannot be redeclared", "XQST0070");
        }
        if (uri == NamespaceUri.Xmlns)
        {
            Grumble("The xmlns namespace URI is reserved", "XQST0070");
        }
        if (uri == NamespaceUri.Xml && prefix != "xml")
        {
            Grumble("The XML namespace cannot be bound to any prefix other than 'xml'", "XQST0070");
        }
        if (prefix == "xml" && uri != NamespaceUri.Xml)
        {
            Grumble("The prefix 'xml' cannot be bound to any namespace other than " + NamespaceConstant.Xml, "XQST0070");
        }
    }

    // Parses a variable declaration: "declare variable" has been read, and the current token
    // is "variable".
    private void ParseVariableDeclaration(AnnotationList annotations)
    {
        var offset = Tokenizer.CurrentTokenStartOffset;
        var env = StaticContext;
        GlobalVariable variable = new()
        {
            PackageData = env.PackageData,
            LineNumber = Tokenizer.LineNumber + 1,
            ColumnNumber = Tokenizer.ColumnNumber + 1,
            SystemId = env.SystemId,
            IsPrivate = annotations.Includes(Annotation.Private),
        };
        NextToken();
        var varQName = ReadVariableName();
        variable.VariableQName = varQName;
        var uri = varQName.NamespaceUri;
        var moduleUri = Module.ModuleNamespace;
        if (moduleUri is not null && moduleUri != uri && !(variable.IsPrivate && LanguageVersion >= 40))
        {
            Grumble("A variable declared in a library module must be in the module namespace", "XQST0048", offset);
        }
        var requiredType = ReadOptionalAsClause(SequenceType.AnySequence);
        variable.RequiredType = requiredType;
        if (Tokenizer.CurrentToken == Token.ColonEquals)
        {
            NextToken();
            var refs = Module.GetForwardReferenceCount(varQName);
            var exp = ParseExprSingle();
            if (Module.GetForwardReferenceCount(varQName) > refs && env.XPathVersion < 40)
            {
                Grumble("Variable $" + varQName.DisplayName + " is referenced within its own declaration", "XPST0008");
            }
            exp = MakeTracer(exp, varQName);
            // The Java type-checks the value against the declared type here in XQuery 4.0.
            variable.Body = exp;
        }
        else if (Tokenizer.CurrentToken is NameToken)
        {
            if (IsKeyword("external"))
            {
                var par = new GlobalParam
                {
                    PackageData = env.PackageData,
                    LineNumber = variable.LineNumber,
                    ColumnNumber = variable.ColumnNumber,
                    SystemId = variable.SystemId,
                    VariableQName = variable.VariableQName,
                    RequiredType = variable.RequiredType,
                };
                variable = par;
                NextToken();
                if (Tokenizer.CurrentToken == Token.ColonEquals)
                {
                    NextToken();
                    var exp = ParseExprSingle();
                    exp = MakeTracer(exp, varQName);
                    variable.Body = exp;
                }
            }
            else
            {
                Grumble("Variable must either be initialized or be declared as external");
            }
        }
        else
        {
            Grumble("Expected ':=' or 'external' in variable declaration");
        }
        var rsc = env.MakeRetainedStaticContext();
        variable.RetainedStaticContext = rsc;
        if (variable.Body is { } body)
        {
            ExpressionTool.SetDeepRetainedStaticContext(body, rsc);
        }
        try
        {
            Module.DeclareVariable(variable);
        }
        catch (XPathException e)
        {
            Grumble(e.Message, e.ErrorCodeQName, -1);
        }
    }

    // Parses a context item declaration: "declare context" has been read.
    private void ParseContextItemDeclaration()
    {
        var offset = Tokenizer.CurrentTokenStartOffset;
        var isItemDeclaration = IsKeyword("item");
        if (!isItemDeclaration)
        {
            if (IsKeyword("value"))
            {
                if (LanguageVersion < 40)
                {
                    Grumble("'declare context value' requires XQuery 4.0");
                }
            }
            else
            {
                Grumble("After 'declare context', expected 'item' (or, in 4.0, 'value')");
            }
        }
        if (_foundContextItemDeclaration)
        {
            Grumble("More than one context item declaration found", "XQST0099", offset);
        }
        _foundContextItemDeclaration = true;
        var env = StaticContext;
        var req = new GlobalContextRequirement { ContextValueOptionality = Optionality.Optional };
        NextToken();
        var requiredSequenceType = isItemDeclaration ? SequenceType.SingleItem : SequenceType.AnySequence;
        if (IsKeyword("as"))
        {
            NextToken();
            requiredSequenceType = isItemDeclaration
                ? SequenceType.MakeSequenceType(ParseItemType(), StaticProperty.ExactlyOne)
                : ParseSequenceType();
        }
        req.AddRequiredSequenceType(requiredSequenceType, Module.IsMainModule);
        if (Tokenizer.CurrentToken == Token.ColonEquals)
        {
            if (!Module.IsMainModule)
            {
                Grumble("The context item must not be initialized in a library module", "XQST0113");
            }
            NextToken();
            var exp = ParseExprSingle();
            exp.SetRetainedStaticContext(env.MakeRetainedStaticContext());
            var visitor = ExpressionVisitor.Make(env);
            exp = exp.Simplify();
            var info = new ContextItemStaticInfo(requiredSequenceType, Optionality.Optional);
            exp.SetRetainedStaticContext(env.MakeRetainedStaticContext());
            exp = exp.TypeCheck(visitor, info);
            req.DefaultValue = exp;
            req.IsExternal = false;
        }
        else if (TryKeyword("external"))
        {
            req.ContextValueOptionality = Optionality.Optional;
            req.IsExternal = true;
            if (Tokenizer.CurrentToken == Token.ColonEquals)
            {
                if (!Module.IsMainModule)
                {
                    Grumble("The context item must not be initialized in a library module", "XQST0113");
                }
                NextToken();
                var exp = ParseExprSingle();
                exp = CardinalityChecker.MakeCardinalityChecker(exp, StaticProperty.ExactlyOne,
                    () => new RoleDiagnostic(RoleDiagnostic.ContextItem, "context item declaration", 0));
                exp.SetRetainedStaticContext(env.MakeRetainedStaticContext());
                req.DefaultValue = exp;
            }
        }
        else
        {
            Grumble("Expected ':=' or 'external' in context item declaration");
        }
        var exec = Executable;
        if (exec.GlobalContextRequirement is { } gcr)
        {
            // the context item is already declared in another module. Compare the required types
            if (gcr.DefaultValue is null && req.DefaultValue is not null)
            {
                gcr.DefaultValue = req.DefaultValue;
            }
            foreach (var otherType in gcr.RequiredTypes)
            {
                if (!otherType.Equals(SequenceType.AnySequence) &&
                    Subsumption.SequenceTypeRelationship(requiredSequenceType, otherType) == Affinity.Disjoint)
                {
                    // the two types are incompatible: fail now
                    Grumble("Different modules specify incompatible requirements for the type of the initial context item", "XPTY0004");
                }
            }
            gcr.AddRequiredSequenceType(requiredSequenceType, Module.IsMainModule);
        }
        else
        {
            exec.GlobalContextRequirement = req;
        }
    }

    /// <summary>
    /// Parses a function declaration: "declare" and the annotations have been read, and the
    /// current token is "function".
    /// </summary>
    /// <param name="annotations">The annotations.</param>
    /// <exception cref="XPathException">A static error.</exception>
    public void ParseFunctionDeclaration(AnnotationList annotations)
    {
        if (annotations is null)
        {
            throw new ArgumentNullException(nameof(annotations));
        }
        // The Java notes here that a function is declared (foundFunctionDeclaration), which
        // only feeds an argument of applyModuleImport that it doesn't use.
        if (annotations.Includes(SaxonMemoFunction))
        {
            Warning("saxon:memo-function option is ignored under Saxon-HE", "SXJX0001");
        }
        var env = StaticContext;
        // the next tokens should be the < QNAME "("> pair - now delivered as two tokens
        var offset = Tokenizer.CurrentTokenStartOffset;
        NextToken();
        var fName = ReadName();
        Expect(Token.LParen);
        NamespaceUri uri;
        StructuredQName qName;
        if (fName.IndexOf(':') < 0)
        {
            if (_foundDefaultFunctionNamespace || LanguageVersion < 40)
            {
                uri = env.DefaultFunctionNamespace;
                qName = new StructuredQName("", uri, fName);
            }
            else
            {
                uri = NamespaceUri.Null;
                qName = new StructuredQName("", NamespaceUri.Null, fName);
            }
            if (IsReservedFunctionName(fName, LanguageVersion))
            {
                Grumble("The name '" + fName + "' is reserved: it cannot be used as an unprefixed function name");
            }
        }
        else
        {
            qName = MakeStructuredQName(fName, NamespaceUri.Null);
            uri = qName.NamespaceUri;
        }
        if (uri.IsEmpty && LanguageVersion < 40)
        {
            Grumble("The function must be in a namespace", "XQST0060");
        }
        if (IsReservedInQuery(uri))
        {
            Grumble("The function name " + fName + " is in a reserved namespace", "XQST0045");
        }
        var func = new XQueryFunction
        {
            FunctionName = qName,
            ResultType = SequenceType.AnySequence,
            Body = null,
            StaticContext = Module,
        };
        func.SetLocation(MakeNestedLocation(env.ContainingLocation, Tokenizer.GetLineNumber(offset),
            Tokenizer.GetColumnNumber(offset), null));
        func.SetAnnotations(annotations);
        var moduleUri = Module.ModuleNamespace;
        if (moduleUri is not null && moduleUri != uri && !(func.IsPrivate && LanguageVersion >= 40))
        {
            Grumble("A function in a library module must be in the module namespace", "XQST0048");
        }
        NextToken();
        var paramNames = new HashSet<StructuredQName>();
        var external = false;
        if (Tokenizer.CurrentToken != Token.RParen)
        {
            while (true)
            {
                //     ParamList   ::=     Param ("," Param)*
                //     Param       ::=     "$" VarName  TypeDeclaration?
                var argQName = ReadVariableName();
                if (!paramNames.Add(argQName))
                {
                    Grumble("Duplicate parameter name " + Err.Wrap(argQName.DisplayName, Err.Variable), "XQST0039");
                }
                var paramType = ReadOptionalAsClause(SequenceType.AnySequence);
                var arg = new UserFunctionParameter { RequiredType = paramType, VariableQName = argQName };
                if (Tokenizer.CurrentToken == Token.ColonEquals)
                {
                    // Default values for parameters are XQuery 4.0, which Saxon-HE doesn't parse.
                    Grumble("Default values for function parameters require XQuery 4.0 to be enabled");
                }
                func.AddParameter(arg);
                if (Tokenizer.CurrentToken == Token.RParen)
                {
                    break;
                }
                if (Tokenizer.CurrentToken == Token.Comma)
                {
                    NextToken();
                }
                else
                {
                    Grumble("Expected ',' or ')' after function argument, found '" + Tokenizer.CurrentToken + '\'');
                }
            }
            // Don't declare the variables until the end, to prevent one parameter being referenced
            // as the default value of another
            foreach (var p in func.ParameterDefinitions)
            {
                DeclareRangeVariable(p);
            }
        }
        NextToken();
        if (TryKeyword("as"))
        {
            func.ResultType = ParseSequenceType();
        }
        if (IsKeyword("external"))
        {
            external = true;
        }
        else
        {
            ReadToken(Token.LCurly);
            if (Tokenizer.CurrentToken == Token.RCurly)
            {
                Expression body = Literal.MakeEmptySequence();
                body.SetRetainedStaticContext(env.MakeRetainedStaticContext());
                SetLocation(body);
                func.Body = body;
            }
            else
            {
                var body = ParseExpression();
                func.Body = body;
                ExpressionTool.SetDeepRetainedStaticContext(body, env.MakeRetainedStaticContext());
            }
            Expect(Token.RCurly);
        }
        foreach (var _ in func.ParameterDefinitions)
        {
            UndeclareRangeVariable();
        }
        NextToken();
        if (external)
        {
            // Saxon-HE's parser extension (needExtension)
            Grumble("External function declarations require support for Saxon extensions, available in Saxon-PE or higher");
        }
        else
        {
            try
            {
                Module.DeclareFunction(func);
            }
            catch (XPathException e)
            {
                Grumble(e.Message, e.ErrorCodeQName, -1);
            }
        }
    }

    /// <summary>Parses an item type declaration (XQuery 4.0, Saxon-PE).</summary>
    /// <exception cref="XPathException">Always, in Saxon-HE.</exception>
    protected virtual void ParseItemTypeDeclaration() =>
        // Saxon-HE's parser extension (needExtension)
        Grumble("Item type declarations require support for Saxon extensions, available in Saxon-PE or higher");

    // Parses an option declaration: "declare option" has been read.
    private void ParseOptionDeclaration()
    {
        var name = ReadName();
        var varName = MakeStructuredQName(name, NamespaceUri.Xquery);
        var uri = varName.NamespaceUri;
        if (uri.IsEmpty)
        {
            Grumble("The QName identifying an option declaration must be prefixed", "XPST0081");
            return;
        }
        var value = Unescape(ExpectStringLiteral());
        if (uri == NamespaceUri.Output)
        {
            ParseOutputDeclaration(varName, value);
        }
        else if (uri == NamespaceUri.Saxon)
        {
            switch (varName.LocalPart)
            {
                case "output":
                    SetOutputProperty(value);
                    break;
                case "memo-function":
                    switch (value.Trim())
                    {
                        case "true":
                            Warning("saxon:memo-function option is ignored under Saxon-HE", "SXJX0001");
                            break;
                        case "false":
                            break;
                        default:
                            Warning("Value of saxon:memo-function must be 'true' or 'false'", "SXWN9042");
                            break;
                    }
                    break;
                case "allow-cycles":
                    Warning("Value of saxon:allow-cycles is ignored", "SXWN9042");
                    break;
                default:
                    Warning("Unknown Saxon option declaration: " + varName.DisplayName, "SXWN9042");
                    break;
            }
        }
        NextToken();
    }

    /// <summary>Handles an output declaration, <c>declare option output:method "xml"</c>.</summary>
    /// <param name="varName">The option's name.</param>
    /// <param name="value">Its value.</param>
    /// <exception cref="XPathException">A static error.</exception>
    protected void ParseOutputDeclaration(StructuredQName varName, string value)
    {
        if (varName is null)
        {
            throw new ArgumentNullException(nameof(varName));
        }
        if (!Module.IsMainModule)
        {
            Grumble("Output declarations must not appear in a library module", "XQST0108");
        }
        var localName = varName.LocalPart;
        if (!_outputPropertiesSeen.Add(varName))
        {
            Grumble("Duplicate output declaration (" + varName + ")", "XQST0110");
        }
        switch (localName)
        {
            case "parameter-document":
                ReadParameterDocument(value);
                break;
            case "use-character-maps":
                Grumble("Output declaration use-character-maps cannot appear except in a parameter file", "XQST0109");
                break;
            default:
                ResultDocument.SetSerializationProperty(Executable.PrimarySerializationProperties.Properties,
                    NamespaceUri.Null, localName, value, StaticContext.NamespaceResolver, false,
                    StaticContext.Configuration);
                break;
        }
    }

    // Reads a serialization parameter document (declare option output:parameter-document) into
    // the parameters that the default output parameters inherit, and its character map, if it
    // has one, into the executable.
    private void ReadParameterDocument(string value)
    {
        var config = StaticContext.Configuration;
        var baseUri = StaticContext.StaticBaseUri;
        var rr = new ResourceRequest { RelativeUri = value, BaseUri = baseUri };
        try
        {
            rr.Uri = ResolveUri.MakeAbsolute(value, baseUri).ToString();
        }
        catch (FormatException err)
        {
            throw new XPathException(err.Message, err);
        }
        rr.Nature = NamespaceConstant.Output;
        rr.Purpose = ResourceRequest.AnyPurpose;
        var source = rr.Resolve(config.ResourceResolver, new DirectResourceResolver(config)) as StreamSource
            ?? throw new XPathException("Cannot read the serialization parameter document " + rr.Uri);
        ITreeInfo doc;
        try
        {
            using var stream = source.Stream ?? Resource.ResourceLoader.UrlStream(config, rr.Uri!);
            doc = config.BuildDocumentTree(stream, source.SystemId);
        }
        catch (IOException err)
        {
            throw new XPathException("Cannot read the serialization parameter document " + rr.Uri, err);
        }
        var ph = new SerializationParamsHandler(_parameterDocProperties!);
        ph.SetSerializationParams(doc.RootNode);
        var characterMap = ph.CharacterMap;
        if (characterMap is not null)
        {
            var index = new CharacterMapIndex();
            index.PutCharacterMap(characterMap.Name, characterMap);
            Executable.CharacterMapIndex = index;
            _parameterDocProperties!.SetProperty(SaxonOutputKeys.UseCharacterMaps, characterMap.Name.ClarkName);
        }
    }

    // Handles "declare option saxon:output 'name=value'".
    private void SetOutputProperty(string property)
    {
        var equals = property.IndexOf('=');
        if (equals < 0)
        {
            BadOutputProperty("no equals sign");
            return;
        }
        if (equals == 0)
        {
            BadOutputProperty("starts with '=");
        }
        var keyword = Whitespace.Trim(property.Substring(0, equals));
        var value = equals == property.Length - 1 ? "" : Whitespace.Trim(property.Substring(equals + 1));
        var props = Executable.PrimarySerializationProperties.Properties;
        try
        {
            var name = MakeStructuredQName(keyword, NamespaceUri.Null);
            ResultDocument.SetSerializationProperty(props, name.NamespaceUri, name.LocalPart, value,
                StaticContext.NamespaceResolver, false, StaticContext.Configuration);
        }
        catch (XPathException e)
        {
            BadOutputProperty(e.Message);
        }
    }

    private void BadOutputProperty(string s) => Warning("Invalid serialization property (" + s + ")", "SXWN9043");

    /// <inheritdoc/>
    protected override Literal MakeStringLiteral(string currentTokenValue, bool unescape)
    {
        if (currentTokenValue is null)
        {
            throw new ArgumentNullException(nameof(currentTokenValue));
        }
        if (!unescape)
        {
            return base.MakeStringLiteral(currentTokenValue, unescape);
        }
        var lit = currentTokenValue.IndexOf('&') == -1
            ? new StringLiteral(currentTokenValue)
            : new StringLiteral(Unescape(currentTokenValue));
        SetLocation(lit);
        return lit;
    }

    /// <inheritdoc/>
    protected override string Unescape(string token) =>
        new Unescaper(StaticContext.Configuration.ValidCharacterChecker).Unescape(token);

    /// <summary>Replaces the entity and character references in an XQuery string.</summary>
    public sealed class Unescaper
    {
        private readonly Func<int, bool> _characterChecker;

        /// <summary>An unescaper that checks characters are allowed in XML.</summary>
        /// <param name="characterChecker">Whether a code point is allowed.</param>
        public Unescaper(Func<int, bool> characterChecker) =>
            _characterChecker = characterChecker ?? throw new ArgumentNullException(nameof(characterChecker));

        /// <summary>Replaces the references in a string.</summary>
        /// <param name="token">The string.</param>
        /// <returns>The string with the references replaced.</returns>
        /// <exception cref="XPathException">A bad reference (XPST0003), or one to a character not allowed (XQST0090).</exception>
        public string Unescape(string token)
        {
            if (token is null)
            {
                throw new ArgumentNullException(nameof(token));
            }
            var sb = new StringBuilder(token.Length);
            for (var i = 0; i < token.Length; i++)
            {
                var c = token[i];
                if (c == '&')
                {
                    var semic = token.IndexOf(';', i);
                    if (semic < 0)
                    {
                        throw new XPathException("No closing ';' found for entity or character reference", "XPST0003");
                    }
                    var entity = token.Substring(i + 1, semic - i - 1);
                    sb.Append(AnalyzeEntityReference(entity));
                    i = semic;
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        /// <summary>The text an entity or character reference stands for.</summary>
        /// <param name="entity">The reference, without <c>&amp;</c> and <c>;</c>.</param>
        /// <exception cref="XPathException">A bad reference.</exception>
        public string AnalyzeEntityReference(string entity)
        {
            if (entity is null)
            {
                throw new ArgumentNullException(nameof(entity));
            }
            return entity switch
            {
                "lt" => "<",
                "gt" => ">",
                "amp" => "&",
                "quot" => "\"",
                "apos" => "'",
                _ when entity.Length < 2 || entity[0] != '#' =>
                    throw new XPathException("invalid character reference &" + entity + ';', "XPST0003"),
                _ => ParseCharacterReference(entity),
            };
        }

        private string ParseCharacterReference(string entity)
        {
            var value = 0;
            if (entity[1] == 'x')
            {
                if (entity.Length < 3)
                {
                    throw new XPathException("No hex digits in hexadecimal character reference", "XPST0003");
                }
                entity = entity.ToLowerInvariant();
                for (var i = 2; i < entity.Length; i++)
                {
                    var digit = "0123456789abcdef".IndexOf(entity[i]);
                    if (digit < 0)
                    {
                        throw new XPathException("Invalid hex digit '" + entity[i] + "' in character reference", "XPST0003");
                    }
                    value = (value * 16) + digit;
                    if (value > 0x10FFFF)
                    {
                        throw new XPathException("Character reference exceeds Unicode codepoint limit", "XQST0090");
                    }
                }
            }
            else
            {
                for (var i = 1; i < entity.Length; i++)
                {
                    var digit = "0123456789".IndexOf(entity[i]);
                    if (digit < 0)
                    {
                        throw new XPathException("Invalid digit '" + entity[i] + "' in decimal character reference", "XPST0003");
                    }
                    value = (value * 10) + digit;
                    if (value > 0x10FFFF)
                    {
                        throw new XPathException("Character reference exceeds Unicode codepoint limit", "XQST0090");
                    }
                }
            }
            if (!_characterChecker(value))
            {
                throw new XPathException("Invalid XML character reference x" + value.ToString("x", System.Globalization.CultureInfo.InvariantCulture), "XQST0090");
            }
            return char.ConvertFromUtf32(value);
        }
    }

    /// <summary>
    /// Parses a FLWOR expression: <c>for</c>, <c>let</c>, <c>window</c>, <c>count</c>,
    /// <c>group by</c>, <c>where</c> and <c>order by</c> clauses, then <c>return</c>.
    /// </summary>
    /// <returns>The expression.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    /// <remarks>
    /// The Java's 4.0 clauses (<c>for member/key/value</c>, <c>while</c>, destructuring
    /// <c>let</c>) aren't ported yet.
    /// </remarks>
    protected override Expression ParseFLWORExpression()
    {
        var flwor = new Expr.Flwor.FlworExpression();
        var exprOffset = Tokenizer.CurrentTokenStartOffset;
        var clauseList = new List<Expr.Flwor.Clause>(4);
        while (true)
        {
            var offset = Tokenizer.CurrentTokenStartOffset;
            if (IsKeyword("for"))
            {
                var second = Tokenizer.PeekAhead();
                if (IsKeyword(second, "tumbling") || IsKeyword(second, "sliding"))
                {
                    ParseWindowClause(flwor, clauseList);
                }
                else
                {
                    if (IsKeyword(second, "member") || IsKeyword(second, "key") || IsKeyword(second, "value"))
                    {
                        if (LanguageVersion < 40)
                        {
                            Grumble("The 'for member/key/value' clause requires XQuery 4.0 to be enabled");
                        }
                        throw new NotSupportedException("The 'for member/key/value' clause isn't ported yet");
                    }
                    ParseForClause(flwor, clauseList);
                }
            }
            else if (IsKeyword("let"))
            {
                ParseLetClause(flwor, clauseList);
            }
            else if (TryKeyword("count"))
            {
                ParseCountClause(clauseList);
            }
            else if (TryKeywordPair("group", "by"))
            {
                ParseGroupByClause(flwor, clauseList);
            }
            else if (TryKeyword("where"))
            {
                var condition = ParseExprSingle();
                var clause = new Expr.Flwor.WhereClause(flwor, condition);
                SetLocation(clause, Tokenizer.CurrentTokenStartOffset);
                clause.IsRepeated = ContainsLoopingClause(clauseList);
                clauseList.Add(clause);
            }
            else if (IsKeyword("while"))
            {
                if (LanguageVersion < 40)
                {
                    Grumble("The 'while' clause requires XQuery 4.0 to be enabled");
                }
                throw new NotSupportedException("The 'while' clause isn't ported yet");
            }
            else if (IsKeyword("trace"))
            {
                ParseTraceClause(flwor, clauseList);
            }
            else if (IsKeyword("stable") || IsKeyword("order"))
            {
                // "stable" is read and ignored: Saxon's ordering is always stable.
                if (IsKeyword("stable"))
                {
                    NextToken();
                    if (!IsKeyword("order"))
                    {
                        Grumble("'stable' must be followed by 'order by'");
                    }
                }
                var tupleExpression = new Expr.Flwor.TupleExpression();
                var vars = new List<LocalVariableReference>();
                foreach (var c in clauseList)
                {
                    foreach (var b in c.RangeVariables)
                    {
                        vars.Add(new LocalVariableReference(b));
                    }
                }
                tupleExpression.SetVariables(vars);
                NextToken();
                if (!IsKeyword("by"))
                {
                    Grumble("'order' must be followed by 'by'");
                }
                NextToken();
                var sortSpecList = ParseSortDefinition();
                var keys = new Expr.Sort.SortKeyDefinition[sortSpecList.Count];
                for (var i = 0; i < keys.Length; i++)
                {
                    var spec = sortSpecList[i];
                    var key = new Expr.Sort.SortKeyDefinition(LanguageVersion);
                    key.SetSortKey(spec.SortKey, false);
                    key.Order = new StringLiteral(spec.Ascending ? "ascending" : "descending");
                    key.EmptyLeast = spec.EmptyLeast;
                    if (spec.Collation is not null)
                    {
                        var comparator = StaticContext.Configuration.GetCollation(spec.Collation);
                        if (comparator is null)
                        {
                            Grumble("Unknown collation '" + spec.Collation + '\'', "XQST0076");
                        }
                        key.Collation = comparator;
                    }
                    keys[i] = key;
                }
                var orderBy = new Expr.Flwor.OrderByClause(flwor, keys, tupleExpression)
                {
                    IsRepeated = ContainsLoopingClause(clauseList),
                };
                clauseList.Add(orderBy);
            }
            else
            {
                break;
            }
            SetLocation(clauseList[clauseList.Count - 1], offset);
        }

        var returnOffset = Tokenizer.CurrentTokenStartOffset;
        ReadKeyword("return");
        var returnExpression = ParseExprSingle();
        SetLocation(returnExpression, returnOffset);
        returnExpression = MakeTracer(returnExpression, null);

        for (var i = clauseList.Count - 1; i >= 0; i--)
        {
            for (var n = 0; n < clauseList[i].RangeVariables.Length; n++)
            {
                UndeclareRangeVariable();
            }
        }

        flwor.Init(clauseList, returnExpression);
        SetLocation(flwor, exprOffset);
        return flwor;
    }

    /// <summary>Whether any of the clauses can give more than one tuple.</summary>
    /// <param name="clauseList">The clauses.</param>
    protected static bool ContainsLoopingClause(List<Expr.Flwor.Clause> clauseList) =>
        clauseList is not null && clauseList.Exists(Expr.Flwor.FlworExpression.IsLoopingClause);

    // ForClause ::= "for" ForBinding ("," ForBinding)*
    // ForBinding ::= "$" VarName TypeDeclaration? ("allowing" "empty")? PositionalVar? "in" ExprSingle
    private void ParseForClause(Expr.Flwor.FlworExpression flwor, List<Expr.Flwor.Clause> clauseList)
    {
        var first = true;
        do
        {
            NextToken();
            if (IsKeyword("member") || IsKeyword("key") || IsKeyword("value"))
            {
                if (LanguageVersion < 40)
                {
                    Grumble("The 'for member/key/value' syntax requires XQuery 4.0 to be enabled");
                }
                throw new NotSupportedException("The 'for member/key/value' clause isn't ported yet");
            }

            var offset = Tokenizer.CurrentTokenStartOffset;
            var clause = new Expr.Flwor.ForClause
            {
                IsRepeated = !first || ContainsLoopingClause(clauseList),
            };
            first = false;
            SetLocation(clause, offset);
            clauseList.Add(clause);

            var varQName = ReadVariableName();
            var iterandType = SequenceType.SingleItem;

            var explicitType = false;
            if (IsKeyword("as"))
            {
                explicitType = true;
                NextToken();
                iterandType = ParseSequenceType();
            }

            var allowingEmpty = false;
            if (IsKeyword("allowing"))
            {
                allowingEmpty = true;
                clause.IsAllowingEmpty = true;
                if (!explicitType)
                {
                    iterandType = SequenceType.OptionalItem;
                }
                NextToken();
                if (!IsKeyword("empty"))
                {
                    Grumble("After 'allowing', expected 'empty'");
                }
                NextToken();
            }

            if (explicitType && !allowingEmpty && iterandType.Cardinality != StaticProperty.ExactlyOne)
            {
                Warning("Occurrence indicator on singleton range variable has no effect", "SXWN9039");
                iterandType = SequenceType.MakeSequenceType(iterandType.PrimaryType, StaticProperty.ExactlyOne);
            }

            var binding = new Expr.Flwor.LocalVariableBinding(varQName, iterandType);
            clause.RangeVariable = binding;

            if (IsKeyword("at"))
            {
                NextToken();
                var posQName = ReadVariableName();
                if (!ScanOnly && posQName.Equals(varQName))
                {
                    Grumble("The two variables declared in a single 'for' clause must have different names", "XQST0089");
                }
                var positionVarType = allowingEmpty
                    ? BuiltInAtomicType.NonNegativeInteger.One()
                    : BuiltInAtomicType.PositiveInteger.One();
                clause.PositionVariable = new Expr.Flwor.LocalVariableBinding(posQName, positionVarType);
            }
            ReadKeyword("in");
            var collection = ParseExprSingle();
            clause.InitSequence(flwor, collection);
            DeclareRangeVariable(binding);
            if (clause.PositionVariable is { } pos)
            {
                DeclareRangeVariable(pos);
            }
            if (allowingEmpty)
            {
                CheckForClauseAllowingEmpty(clause);
            }
        }
        while (Tokenizer.CurrentToken == Token.Comma);
    }

    private void CheckForClauseAllowingEmpty(Expr.Flwor.ForClause clause)
    {
        if (LanguageVersion < 30)
        {
            Grumble("The 'allowing empty' option requires XQuery 3.0");
        }
        var type = clause.RangeVariable.RequiredType;
        if (!Value.Cardinality.AllowsZero(type.Cardinality))
        {
            Warning("When 'allowing empty' is specified, the occurrence indicator on the range variable type should be '?'", "SXWN9039");
        }
    }

    // LetClause ::= "let" "$" VarName TypeDeclaration? ":=" ExprSingle ("," "$" VarName TypeDeclaration? ":=" ExprSingle)*
    private void ParseLetClause(Expr.Flwor.FlworExpression flwor, List<Expr.Flwor.Clause> clauseList)
    {
        do
        {
            var clause = new Expr.Flwor.LetClause();
            SetLocation(clause, Tokenizer.CurrentTokenStartOffset);
            clause.IsRepeated = ContainsLoopingClause(clauseList);
            clauseList.Add(clause);
            NextToken();
            ReadToken(Token.Dollar);

            if (LanguageVersion >= 40 && Tokenizer.CurrentToken is var tok &&
                (tok == Token.LParen || tok == Token.LSqB || tok == Token.LCurly))
            {
                throw new NotSupportedException("Destructuring 'let' clauses aren't ported yet");
            }
            var name = ReadName();
            var varQName = MakeStructuredQName(name, NamespaceUri.Null);
            var requiredType = ReadOptionalAsClause(SequenceType.AnySequence);

            var v = new Expr.Flwor.LocalVariableBinding(varQName, requiredType);
            ReadToken(Token.ColonEquals);
            clause.InitSequence(flwor, ParseExprSingle());
            clause.RangeVariable = v;
            DeclareRangeVariable(v);
        }
        while (Tokenizer.CurrentToken == Token.Comma);
    }

    private void ParseCountClause(List<Expr.Flwor.Clause> clauseList)
    {
        var clause = new Expr.Flwor.CountClause();
        SetLocation(clause, Tokenizer.CurrentTokenStartOffset);
        clause.IsRepeated = ContainsLoopingClause(clauseList);
        clauseList.Add(clause);
        var varQName = ReadVariableName();
        var v = new Expr.Flwor.LocalVariableBinding(varQName, SequenceType.AnySequence);
        clause.RangeVariable = v;
        DeclareRangeVariable(v);
    }

    // TraceClause ::= "trace" Expr (a Saxon extension)
    private void ParseTraceClause(Expr.Flwor.FlworExpression flwor, List<Expr.Flwor.Clause> clauseList)
    {
        var clause = new Expr.Flwor.DiagnosticClause();
        SetLocation(clause, Tokenizer.CurrentTokenStartOffset);
        clause.IsRepeated = ContainsLoopingClause(clauseList);
        clauseList.Add(clause);
        NextToken();
        clause.InitSequence(flwor, ParseExpression());
    }

    private void ParseGroupByClause(Expr.Flwor.FlworExpression flwor, List<Expr.Flwor.Clause> clauseList)
    {
        var clause = new Expr.Flwor.GroupByClause(StaticContext.Configuration);
        SetLocation(clause, Tokenizer.CurrentTokenStartOffset);
        clause.IsRepeated = ContainsLoopingClause(clauseList);
        var variableNames = new List<StructuredQName>();
        var collations = new List<string>();
        while (true)
        {
            var type = SequenceType.AnySequence;
            var varQName = ReadVariableName();
            if (IsKeyword("as"))
            {
                NextToken();
                type = ParseSequenceType();
                if (Tokenizer.CurrentToken != Token.ColonEquals)
                {
                    Grumble("In group by, if the type is declared then it must be followed by ':= value'");
                }
            }
            if (Tokenizer.CurrentToken == Token.ColonEquals)
            {
                // As in the Java, the location set here is the group by clause's (it already has one).
                var letClause = new Expr.Flwor.LetClause();
                SetLocation(clause, Tokenizer.CurrentTokenStartOffset);
                clauseList.Add(letClause);
                NextToken();

                var v = new Expr.Flwor.LocalVariableBinding(varQName, type);
                var value = ParseExprSingle();
                var atomizedValue = Atomizer.MakeAtomizer(value, () => new RoleDiagnostic(RoleDiagnostic.Misc, "grouping key", 0));
                letClause.InitSequence(flwor, atomizedValue);
                letClause.RangeVariable = v;
                DeclareRangeVariable(v);
            }
            variableNames.Add(varQName);
            if (IsKeyword("collation"))
            {
                NextToken();
                collations.Add(ExpectStringLiteral());
                NextToken();
            }
            else
            {
                collations.Add(StaticContext.DefaultCollationName);
            }
            if (Tokenizer.CurrentToken == Token.Comma)
            {
                NextToken();
            }
            else
            {
                break;
            }
        }
        // Each grouping variable is both a reference (to a variable of the stream before the
        // grouping) and a declaration (of a variable of the stream after it).
        var groupingTupleExpr = new Expr.Flwor.TupleExpression();
        var retainedTupleExpr = new Expr.Flwor.TupleExpression();
        var groupingRefs = new List<LocalVariableReference>();
        var retainedRefs = new List<LocalVariableReference>();
        var groupedBindings = new List<Expr.Flwor.LocalVariableBinding>();
        foreach (var q in variableNames)
        {
            if (!LocateDeclaration(clauseList, groupingRefs, groupedBindings, q))
            {
                Grumble("The grouping variable " + q.DisplayName + " must be the name of a variable bound earlier in the FLWOR expression",
                    "XQST0094");
            }
        }
        groupingTupleExpr.SetVariables(groupingRefs);
        clause.InitGroupingTupleExpression(flwor, groupingTupleExpr);

        var ungroupedBindings = new List<Expr.Flwor.LocalVariableBinding>();
        for (var i = clauseList.Count - 1; i >= 0; i--)
        {
            foreach (var b in clauseList[i].RangeVariables)
            {
                if (!groupedBindings.Contains(b))
                {
                    ungroupedBindings.Add(b);
                    retainedRefs.Add(new LocalVariableReference(b));
                }
            }
        }

        retainedTupleExpr.SetVariables(retainedRefs);
        clause.InitRetainedTupleExpression(flwor, retainedTupleExpr);

        var bindings = new Expr.Flwor.LocalVariableBinding[groupedBindings.Count + ungroupedBindings.Count];
        var k = 0;
        foreach (var b in groupedBindings)
        {
            bindings[k++] = new Expr.Flwor.LocalVariableBinding(b.VariableQName, b.RequiredType);
        }
        foreach (var b in ungroupedBindings)
        {
            var itemType = b.RequiredType.PrimaryType;
            bindings[k++] = new Expr.Flwor.LocalVariableBinding(b.VariableQName, SequenceType.MakeSequenceType(itemType, StaticProperty.AllowsZeroOrMore));
        }

        for (var z = groupedBindings.Count; z < bindings.Length; z++)
        {
            DeclareRangeVariable(bindings[z]);
        }
        for (var z = 0; z < groupedBindings.Count; z++)
        {
            DeclareRangeVariable(bindings[z]);
        }

        clause.SetVariableBindings(bindings);
        var stringCollators = new IStringCollator[collations.Count];
        for (var i = 0; i < collations.Count; i++)
        {
            stringCollators[i] = StaticContext.Configuration.GetCollation(collations[i])!;
        }
        clause.SetStringCollators(stringCollators);
        clauseList.Add(clause);
    }

    private static bool LocateDeclaration(List<Expr.Flwor.Clause> clauseList, List<LocalVariableReference> groupingRefs,
        List<Expr.Flwor.LocalVariableBinding> groupedBindings, StructuredQName q)
    {
        for (var i = clauseList.Count - 1; i >= 0; i--)
        {
            foreach (var b in clauseList[i].RangeVariables)
            {
                if (q.Equals(b.VariableQName))
                {
                    groupedBindings.Add(b);
                    groupingRefs.Add(new LocalVariableReference(b));
                    return true;
                }
            }
        }
        return false;
    }

    private void ParseWindowClause(Expr.Flwor.FlworExpression flwor, List<Expr.Flwor.Clause> clauseList)
    {
        var clause = new Expr.Flwor.WindowClause();
        SetLocation(clause, Tokenizer.CurrentTokenStartOffset);
        clause.IsRepeated = ContainsLoopingClause(clauseList);
        NextToken();
        clause.IsSlidingWindow = IsKeyword("sliding");
        NextToken();
        if (!IsKeyword("window"))
        {
            Grumble("after 'sliding' or 'tumbling', expected 'window', but found " + CurrentTokenDisplay());
        }
        NextToken();
        var windowVarName = ReadVariableName();
        var windowType = ReadOptionalAsClause(SequenceType.AnySequence);

        var windowVar = new Expr.Flwor.LocalVariableBinding(windowVarName, windowType);
        clause.SetVariableBinding(Expr.Flwor.WindowClause.WindowVar, windowVar);

        // The items of the input needn't all be of the window's item type (test case SlidingWindowExpr507).
        var windowItemTypeMandatory = SequenceType.SingleItem;
        var windowItemTypeOptional = SequenceType.OptionalItem;

        ReadKeyword("in");
        clause.InitSequence(flwor, ParseExprSingle());
        if (IsKeyword("start"))
        {
            NextToken();
            ParseWindowVariables(clause, Expr.Flwor.WindowClause.StartItem, windowItemTypeMandatory, windowItemTypeOptional);
            if (IsKeyword("when"))
            {
                NextToken();
                clause.InitStartCondition(flwor, ParseExprSingle());
            }
            else if (LanguageVersion >= 40)
            {
                clause.InitStartCondition(flwor, Literal.MakeLiteral(BooleanValue.True, flwor));
            }
            else
            {
                Grumble("Expected 'when' condition for window start, but found " + CurrentTokenDisplay());
            }
        }
        else if (LanguageVersion >= 40)
        {
            clause.InitStartCondition(flwor, Literal.MakeLiteral(BooleanValue.True, flwor));
        }
        else
        {
            Grumble("in window clause, expected 'start', but found " + CurrentTokenDisplay());
        }
        if (IsKeyword("only"))
        {
            clause.IsIncludeUnclosedWindows = false;
            NextToken();
        }
        if (IsKeyword("end"))
        {
            NextToken();
            ParseWindowVariables(clause, Expr.Flwor.WindowClause.EndItem, windowItemTypeMandatory, windowItemTypeOptional);
            if (IsKeyword("when"))
            {
                NextToken();
                clause.InitEndCondition(flwor, ParseExprSingle());
            }
            else if (LanguageVersion >= 40)
            {
                clause.InitEndCondition(flwor, Literal.MakeLiteral(BooleanValue.True, flwor));
            }
            else
            {
                Grumble("Expected 'when' condition for window end, but found " + CurrentTokenDisplay());
            }
        }
        else if (clause.IsSlidingWindow)
        {
            Grumble("A sliding window requires an end condition");
        }
        DeclareRangeVariable(windowVar);
        clauseList.Add(clause);
    }

    // Reads the variables of a window's start or end: "$item", "at $pos", "previous $p" and
    // "next $n", each optional. The roles follow the item's: item, position, previous, next.
    private void ParseWindowVariables(Expr.Flwor.WindowClause clause, int itemRole, SequenceType mandatory, SequenceType optional)
    {
        if (Tokenizer.CurrentToken == Token.Dollar)
        {
            var itemVar = new Expr.Flwor.LocalVariableBinding(ReadVariableName(), mandatory);
            clause.SetVariableBinding(itemRole, itemVar);
            DeclareRangeVariable(itemVar);
        }
        if (IsKeyword("at"))
        {
            NextToken();
            var positionVar = new Expr.Flwor.LocalVariableBinding(ReadVariableName(), BuiltInAtomicType.Integer.One());
            clause.SetVariableBinding(itemRole + 1, positionVar);
            DeclareRangeVariable(positionVar);
        }
        if (IsKeyword("previous"))
        {
            NextToken();
            var previousVar = new Expr.Flwor.LocalVariableBinding(ReadVariableName(), optional);
            clause.SetVariableBinding(itemRole + 2, previousVar);
            DeclareRangeVariable(previousVar);
        }
        if (IsKeyword("next"))
        {
            NextToken();
            var nextVar = new Expr.Flwor.LocalVariableBinding(ReadVariableName(), optional);
            clause.SetVariableBinding(itemRole + 3, nextVar);
            DeclareRangeVariable(nextVar);
        }
    }

    private List<SortSpec> ParseSortDefinition()
    {
        var sortSpecList = new List<SortSpec>(5);
        while (true)
        {
            var sortSpec = new SortSpec(ParseExprSingle())
            {
                Ascending = true,
                EmptyLeast = Module.IsEmptyLeast,
                Collation = StaticContext.DefaultCollationName,
            };
            if (IsKeyword("ascending"))
            {
                NextToken();
            }
            else if (IsKeyword("descending"))
            {
                sortSpec.Ascending = false;
                NextToken();
            }
            if (IsKeyword("empty"))
            {
                NextToken();
                if (IsKeyword("greatest"))
                {
                    sortSpec.EmptyLeast = false;
                    NextToken();
                }
                else if (IsKeyword("least"))
                {
                    sortSpec.EmptyLeast = true;
                    NextToken();
                }
                else
                {
                    Grumble("'empty' must be followed by 'greatest' or 'least'");
                }
            }
            if (IsKeyword("collation"))
            {
                sortSpec.Collation = ReadCollationName();
            }
            sortSpecList.Add(sortSpec);
            if (Tokenizer.CurrentToken == Token.Comma)
            {
                NextToken();
            }
            else
            {
                break;
            }
        }
        return sortSpecList;
    }

    /// <summary>Reads <c>collation "uri"</c>'s URI, resolving it against the static base URI.</summary>
    /// <returns>The collation name.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    protected string ReadCollationName()
    {
        NextToken();
        var collationName = UriLiteral(ExpectStringLiteral());
        try
        {
            var collationUri = new JavaUri(collationName);
            // The Java throws NullPointerException when there's no static base URI; the port
            // leaves the name unresolved, so it isn't a known collation (SAXON-BUGS.md, 66).
            if (!collationUri.IsAbsolute && StaticContext.StaticBaseUri is { } baseUri)
            {
                collationName = new JavaUri(baseUri).Resolve(collationUri).ToString();
            }
        }
        catch (FormatException)
        {
            Grumble("Collation name '" + collationName + "' is not a valid URI", "XQST0046");
            collationName = NamespaceConstant.CodepointCollationUri;
        }
        NextToken();
        return collationName;
    }

    private sealed class SortSpec(Expression sortKey)
    {
        public Expression SortKey { get; } = sortKey;

        public bool Ascending { get; set; }

        public bool EmptyLeast { get; set; }

        public string? Collation { get; set; }
    }

    /// <inheritdoc/>
    protected override void RequireXQuery(string construct)
    {
        // No action in XQuery
    }

    /// <summary>A URI literal: unescaped, with whitespace collapsed.</summary>
    /// <param name="input">The literal as written.</param>
    /// <exception cref="XPathException">A bad reference.</exception>
    public string UriLiteral(string input) => Whitespace.CollapseWhitespace(Unescape(input));

    /// <inheritdoc/>
    protected override bool AtStartOfRelativePath() =>
        // "<" after "/" is recognized in XQuery but not in XPath. In XQuery 3.1, `/ < 5` is
        // an error, but in 4.0 it is a general comparison
        base.AtStartOfRelativePath()
        || Tokenizer.CurrentToken is DirectElementConstructorToken
        || Tokenizer.CurrentToken is StringConstructorToken
        || (LanguageVersion < 40 && Tokenizer.CurrentToken == Token.LT);

    /// <inheritdoc/>
    protected override void TestPermittedAxis(int axis, string errorCode)
    {
        base.TestPermittedAxis(axis, errorCode);
        if (axis == AxisInfo.Namespace && Language == ParsedLanguage.XQuery)
        {
            Grumble("The namespace axis is not available in XQuery", errorCode);
        }
    }

    /// <summary>A schema or module import, as declared.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:Nested types should not be visible", Justification = "Keeps the Java's structure: XQueryParser.Import.")]
    public sealed class Import
    {
        /// <summary>The namespace imported.</summary>
        public NamespaceUri? NamespaceUri { get; set; }

        /// <summary>The location hints, resolved.</summary>
        public List<string> LocationUris { get; } = new(5);

        /// <summary>Where the import is in the module's text.</summary>
        public int Offset { get; set; }
    }
}
