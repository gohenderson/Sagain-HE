// Ported from net/sf/saxon/s9api/Processor.java and
// net/sf/saxon/lib/ChainedResourceResolver.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using System.Globalization;
using System.Linq;
using Sagain.Event;
using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Serialize;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Api;

/// <summary>
/// The starting point of the API: holds a <see cref="Configuration"/>, and makes the
/// document builders, compilers and serializers that use it. (Java <c>s9api.Processor</c>.)
/// </summary>
/// <remarks>The port is Saxon-HE only, so there is no schema manager, XSD compiler or
/// configuration file. Not ported: <c>newXsdCompiler</c>, <c>getSchemaManager</c>,
/// <c>makeSchemaManager</c> and <c>getLegacySchema</c> (schemas, Saxon-EE), and
/// <c>makeStringCollator</c>, which <see cref="DeclareCollation(string, IComparer{string})"/>
/// does in line, as Saxonica's .NET code does.</remarks>
public class Processor : Configuration.IApiProvider
{
    /// <summary>A processor with a new configuration.</summary>
    public Processor()
        : this(false)
    {
    }

    /// <summary>A processor with a new configuration. Saxon-HE has no licensed edition, so
    /// <paramref name="licensedEdition"/> makes no difference.</summary>
    /// <param name="licensedEdition">Whether to look for a licensed edition (ignored).</param>
    public Processor(bool licensedEdition)
    {
        _ = licensedEdition;
        Implementation = new Configuration();
        Implementation.Processor = this;
    }

    /// <summary>A processor set up by a configuration file (Java <c>Processor(Source)</c>).</summary>
    /// <param name="configurationFile">The configuration file.</param>
    /// <exception cref="SaxonApiException">The file can't be read, or isn't a valid configuration file.</exception>
    public Processor(Stream configurationFile)
        : this(configurationFile, null)
    {
    }

    /// <summary>A processor set up by a configuration file (Java <c>Processor(Source)</c>).</summary>
    /// <param name="configurationFile">The configuration file.</param>
    /// <param name="baseUri">The base URI for relative URIs in the file (package and catalog
    /// locations), or null.</param>
    /// <exception cref="SaxonApiException">The file can't be read, or isn't a valid configuration file.</exception>
    public Processor(Stream configurationFile, Uri? baseUri)
    {
        if (configurationFile is null)
        {
            throw new ArgumentNullException(nameof(configurationFile));
        }
        try
        {
            Implementation = Configuration.ReadConfiguration(
                new Sagain.Lib.StreamSource(configurationFile, baseUri?.ToString()));
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
        Implementation.Processor = this;
    }

    /// <summary>A processor over an existing configuration. As in the Java, the configuration
    /// is not told about the processor.</summary>
    /// <param name="config">The configuration.</param>
    internal Processor(Configuration config)
    {
        Implementation = config ?? throw new ArgumentNullException(nameof(config));
    }

    /// <summary>The configuration. (Java <c>getUnderlyingConfiguration()</c>.)</summary>
    internal Configuration Implementation { get; }

    /// <summary>
    /// Where messages about the configuration and its work go, such as warnings with nowhere
    /// else to go and <c>fn:trace</c> output by default: the standard error unless set.
    /// Setting it sets the configuration's <see cref="Configuration.Logger"/>.
    /// </summary>
    public TextWriter ErrorWriter
    {
        get => Implementation.Logger is StandardLogger { Writer: { } writer } ? writer : Console.Error;
        set => Implementation.Logger = new StandardLogger(value ?? throw new ArgumentNullException(nameof(value)));
    }

    /// <summary>Sets a configuration feature by its name, to a string.</summary>
    /// <param name="name">The feature's name, from <see cref="Api.FeatureKeys"/>.</param>
    /// <param name="value">The value, as a string (such as "true" or "false").</param>
    /// <exception cref="ArgumentException">The name isn't a feature, or the value is wrong for it.</exception>
    /// <exception cref="NotSupportedException">The feature needs something the port hasn't got.</exception>
    public void SetProperty(string name, string value) => SetConfigurationProperty(name, value);

    /// <summary>A configuration feature's value by its name, as a string; null if it has none.</summary>
    /// <param name="name">The feature's name, from <see cref="Api.FeatureKeys"/>.</param>
    /// <exception cref="ArgumentException">The name isn't a feature.</exception>
    public string? GetProperty(string name) => GetConfigurationProperty(name) switch
    {
        null => null,
        bool b => b ? "true" : "false",
        var v => Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture),
    };

    /// <summary>Sets a configuration feature.</summary>
    /// <param name="feature">The feature.</param>
    /// <param name="value">The value, of the feature's type, or a string for it.</param>
    /// <exception cref="ArgumentException">The value is wrong for the feature.</exception>
    /// <exception cref="NotSupportedException">The feature needs something the port hasn't got.</exception>
    public void SetProperty(Api.Feature feature, object value) =>
        SetConfigurationProperty((feature ?? throw new ArgumentNullException(nameof(feature))).Name, value);

    /// <summary>A configuration feature's value; null if it has none.</summary>
    /// <param name="feature">The feature.</param>
    public object? GetProperty(Api.Feature feature) =>
        GetConfigurationProperty((feature ?? throw new ArgumentNullException(nameof(feature))).Name);

    /// <summary>A new document builder.</summary>
    public DocumentBuilder NewDocumentBuilder() => new(Implementation);

    /// <summary>A new XPath compiler.</summary>
    public XPathCompiler NewXPathCompiler() => new(this);

    /// <summary>Makes a compiler for XSLT stylesheets and packages.</summary>
    /// <returns>The compiler.</returns>
    public XsltCompiler NewXsltCompiler() => new(this);

    /// <summary>Makes a compiler for queries.</summary>
    /// <returns>The compiler.</returns>
    public XQueryCompiler NewXQueryCompiler() => new(this);

    /// <summary>A new serializer, with no output set.</summary>
    public Serializer NewSerializer() => new(this);

    /// <summary>Creates a builder that parses JSON text into XDM values.</summary>
    public JsonBuilder NewJsonBuilder() => new(Implementation);

    /// <summary>
    /// Creates a push provider: the application calls its methods to build a document
    /// (<see cref="Push.IPush.Document"/>, then elements, attributes and text), and the events
    /// go to the destination.
    /// </summary>
    /// <param name="destination">The destination.</param>
    /// <returns>The push provider.</returns>
    /// <exception cref="SaxonApiException">The destination can't take the events.</exception>
    public Push.IPush NewPush(IDestination destination)
    {
        if (destination is null)
        {
            throw new ArgumentNullException(nameof(destination));
        }
        var pipe = Implementation.MakePipelineConfiguration();
        var props = new SerializationProperties();
        return new PushToReceiver(destination.GetReceiver(pipe, props));
    }

    /// <summary>A new serializer writing to a stream.</summary>
    /// <param name="stream">The stream.</param>
    public Serializer NewSerializer(Stream stream)
    {
        var s = new Serializer(this);
        s.SetOutputStream(stream);
        return s;
    }

    /// <summary>A new serializer writing to a writer.</summary>
    /// <param name="writer">The writer.</param>
    public Serializer NewSerializer(TextWriter writer)
    {
        var s = new Serializer(this);
        s.SetOutputWriter(writer);
        return s;
    }

    /// <summary>A new serializer writing to a file.</summary>
    /// <param name="file">The file.</param>
    public Serializer NewSerializer(FileInfo file)
    {
        var s = new Serializer(this);
        s.SetOutputFile(file);
        return s;
    }

    /// <summary>Sets a configuration feature by its name (Java <c>setConfigurationProperty(String, Object)</c>).</summary>
    /// <param name="name">The feature's name, from <see cref="FeatureKeys"/>.</param>
    /// <param name="value">Its value.</param>
    /// <exception cref="ArgumentException">The name isn't a feature, or the value is wrong for it; or
    /// it is the configuration itself, which the port's processor keeps.</exception>
    /// <exception cref="NotSupportedException">The feature needs something the port hasn't got.</exception>
    public void SetConfigurationProperty(string name, object value)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        if (name == Sagain.Lib.FeatureKeys.Configuration)
        {
            throw new ArgumentException("A processor's configuration can't be replaced in the port", nameof(name));
        }
        Implementation.SetConfigurationProperty(name, value);
    }

    /// <summary>Sets a configuration feature (Java <c>setConfigurationProperty(Feature, T)</c>).</summary>
    /// <typeparam name="T">The type of the feature's value.</typeparam>
    /// <param name="feature">The feature.</param>
    /// <param name="value">Its value.</param>
    /// <exception cref="ArgumentException">The value is wrong for the feature, or the feature is
    /// the configuration itself.</exception>
    /// <exception cref="NotSupportedException">The feature needs something the port hasn't got.</exception>
    internal void SetConfigurationProperty<T>(Feature<T> feature, T value)
    {
        if (feature is null)
        {
            throw new ArgumentNullException(nameof(feature));
        }
        if (feature.Code == FeatureCode.Configuration)
        {
            throw new ArgumentException("A processor's configuration can't be replaced in the port", nameof(feature));
        }
        Implementation.SetConfigurationProperty(feature, value);
    }

    /// <summary>A configuration feature's value by its name (Java <c>getConfigurationProperty(String)</c>).</summary>
    /// <param name="name">The feature's name.</param>
    public object? GetConfigurationProperty(string name) => Implementation.GetConfigurationProperty(name);

    /// <summary>A configuration feature's value (Java <c>getConfigurationProperty(Feature)</c>).</summary>
    /// <typeparam name="T">The type of the feature's value.</typeparam>
    /// <param name="feature">The feature.</param>
    internal T GetConfigurationProperty<T>(Feature<T> feature) => Implementation.GetConfigurationProperty(feature);

    /// <summary>
    /// Registers a collection for a URI. <c>collection()</c> and <c>uri-collection()</c> find
    /// registered collections before asking the collection finder. Register collections while
    /// setting the processor up, not while it's in use.
    /// </summary>
    /// <param name="collectionUri">The collection URI.</param>
    /// <param name="collection">The collection.</param>
    internal void RegisterCollection(string collectionUri, Sagain.Lib.IResourceCollection collection) =>
        Implementation.RegisterCollection(collectionUri, collection);

    /// <summary>Registers a collection of resources, to be found by its URI before the <see cref="CollectionFinder"/> is asked.</summary>
    /// <param name="collectionUri">The collection's absolute URI.</param>
    /// <param name="collection">The resources.</param>
    public void RegisterCollection(Uri collectionUri, IEnumerable<IResource> collection)
    {
        if (collectionUri is null)
        {
            throw new ArgumentNullException(nameof(collectionUri));
        }
        if (collection is null)
        {
            throw new ArgumentNullException(nameof(collection));
        }
        var uri = collectionUri.ToString();
        RegisterCollection(uri, new Sagain.Resource.ExplicitCollection(Implementation, uri,
            collection.Select(ApiResources.AsEngineResource).ToList()));
    }

    /// <summary>
    /// What finds the resources of a collection (for <c>fn:collection</c> and
    /// <c>fn:uri-collection</c>) that isn't registered; by default <see cref="StandardCollectionFinder"/>.
    /// </summary>
    public CollectionFinder CollectionFinder
    {
        get => Implementation.CollectionFinder is { } finder
            ? ApiResources.Unwrap(finder, Implementation)
            : _ => null;
        set => Implementation.CollectionFinder =
            ApiResources.Wrap(value ?? throw new ArgumentNullException(nameof(value)), Implementation);
    }

    /// <summary>The standard collection finder, which reads directories (with the <c>?select=</c> and similar parameters).</summary>
    public CollectionFinder StandardCollectionFinder =>
        ApiResources.Unwrap(new Sagain.Resource.StandardCollectionFinder().FindCollection, Implementation);

    /// <summary>
    /// Sets the resource resolver for the documents and other resources that compilers and
    /// transformations read, unless they have resolvers of their own.
    /// </summary>
    /// <param name="resolver">The resolver.</param>
    /// <param name="combine">
    /// Whether to ask the resolver before the one already set (true), or in its place (false).
    /// </param>
    public void SetResourceResolver(ResourceResolver resolver, bool combine)
    {
        var mine = ResourceResolverWrapper.Wrap(resolver ?? throw new ArgumentNullException(nameof(resolver)))!;
        var current = Implementation.ResourceResolver;
        Implementation.ResourceResolver = combine && current is not null
            ? new ChainedResourceResolver(mine, current)
            : mine;
    }

    // A resolver that tries one resolver, then another if the first returns null.
    private sealed class ChainedResourceResolver(IResourceResolver first, IResourceResolver second) : IResourceResolver
    {
        public Source? Resolve(Sagain.Lib.ResourceRequest request) => first.Resolve(request) ?? second.Resolve(request);
    }

    /// <summary>Registers a simple extension function.</summary>
    /// <param name="function">The function.</param>
    public void RegisterExtensionFunction(IExtensionFunction function) =>
        RegisterExtensionFunction(new ExtensionFunctionDefinitionWrapper(function));

    /// <summary>
    /// Registers an extension function as a .NET function over XDM values. Its argument and
    /// result types are given by a function type, such as the one
    /// <see cref="ParseItemType(string)"/> gives for <c>function(xs:string) as xs:integer</c>.
    /// </summary>
    /// <param name="name">The function's name, which must be in a namespace.</param>
    /// <param name="type">The function's type: a function type with its argument and result types.</param>
    /// <param name="function">The implementation, given the converted arguments.</param>
    /// <exception cref="ArgumentException">The type isn't a function type with argument types.</exception>
    public void RegisterExtensionFunction(QName name, XdmItemType type, Func<XdmValue[], XdmValue> function)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        if (type is null)
        {
            throw new ArgumentNullException(nameof(type));
        }
        if (function is null)
        {
            throw new ArgumentNullException(nameof(function));
        }
        if (type.UnderlyingItemType is not Sagain.Type.SpecificFunctionType ft)
        {
            throw new ArgumentException("The type of an extension function must be a function type with argument types", nameof(type));
        }
        var argumentTypes = Array.ConvertAll(ft.ArgumentTypes, t => XdmSequenceType.FromUnderlyingSequenceType(this, t));
        var resultType = XdmSequenceType.FromUnderlyingSequenceType(this, ft.ResultType);
        RegisterExtensionFunction(new DelegateExtensionFunction(name, argumentTypes, resultType, function));
    }

    private sealed class DelegateExtensionFunction(
        QName name, XdmSequenceType[] argumentTypes, XdmSequenceType resultType, Func<XdmValue[], XdmValue> function)
        : IExtensionFunction
    {
        public QName Name => name;

        public XdmSequenceType ResultType => resultType;

        public XdmSequenceType[] ArgumentTypes => argumentTypes;

        public XdmValue Call(XdmValue[] arguments) => function(arguments);
    }

    /// <summary>
    /// Registers an extension function whose calls are made by the definition, over XDM values.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <exception cref="ArgumentException">The function can't be registered.</exception>
    public void RegisterExtensionFunction(ExtensionFunctionDefinition function) =>
        RegisterExtensionFunction((function ?? throw new ArgumentNullException(nameof(function))).ToEngine(this));

    /// <summary>Registers an extension function written over the engine's types.</summary>
    /// <param name="function">The function.</param>
    /// <exception cref="ArgumentException">The function can't be registered.</exception>
    internal void RegisterExtensionFunction(Sagain.Lib.ExtensionFunctionDefinition function)
    {
        try
        {
            Implementation.RegisterExtensionFunction(function);
        }
#pragma warning disable CA1031 // The Java wraps any failure
        catch (Exception err)
#pragma warning restore CA1031
        {
            throw new ArgumentException(err.Message, nameof(function), err);
        }
    }

#pragma warning disable CA1822 // An instance member, as in the Java
    /// <summary>Whether the processor is schema-aware: never, in Saxon-HE.</summary>
    public bool IsSchemaAware => false;

    /// <summary>The Saxon product version, such as "13.1". (Java <c>getSaxonProductVersion()</c>.)</summary>
    public string ProductVersion => SaxonVersion.ProductVersion;

    /// <summary>The Saxon edition: "HE". (Java <c>getSaxonEdition()</c>.)</summary>
    public string Edition => Implementation.EditionCode;

    /// <summary>The product's name, edition and version, as the command line's <c>-t</c> shows it.</summary>
    public string ProductTitle => SaxonVersion.ProductTitle;

    /// <summary>The XML version: 1.0. The port reads XML 1.0 only, so setting 1.1 throws
    /// <see cref="NotSupportedException"/>; any other value throws <see cref="ArgumentException"/>.</summary>
    public decimal XmlVersion
    {
        get => 1.0m;
        set
        {
            if (value == 1.1m)
            {
                throw new NotSupportedException("The port supports XML 1.0 only");
            }
            if (value != 1.0m)
            {
                throw new ArgumentException("XmlVersion", nameof(value));
            }
        }
    }
#pragma warning restore CA1822

    /// <summary>Declares a collation: compares strings with a .NET comparer.</summary>
    /// <param name="uri">The collation URI.</param>
    /// <param name="collation">The comparer.</param>
    /// <exception cref="ArgumentException">The URI is one of the standard collations.</exception>
    public void DeclareCollation(string uri, IComparer<string> collation)
    {
        if (uri == Sagain.Lib.NamespaceConstant.CodepointCollationUri)
        {
            throw new ArgumentException("Cannot redeclare the Unicode codepoint collation URI", nameof(uri));
        }
        if (uri == Sagain.Lib.NamespaceConstant.Html5CaseBlindCollationUri)
        {
            throw new ArgumentException("Cannot redeclare the HTML5 case-blind collation URI", nameof(uri));
        }
        if (uri == Sagain.Lib.NamespaceConstant.UnicodeCaseBlindCollationUri)
        {
            // The Java says "HTML5 case-blind" here too (SAXON-BUGS.md).
            throw new ArgumentException("Cannot redeclare the Unicode case-blind collation URI", nameof(uri));
        }
        Implementation.RegisterCollation(uri, new SimpleCollation(uri, collation));
    }

    /// <summary>
    /// Declares a collation that compares strings as a .NET <see cref="CompareInfo"/> does, with
    /// the given options.
    /// </summary>
    /// <param name="uri">The collation URI.</param>
    /// <param name="compareInfo">The culture's comparer.</param>
    /// <param name="options">The options, such as <see cref="CompareOptions.IgnoreCase"/>.</param>
    /// <exception cref="ArgumentException">The URI is one of the standard collations.</exception>
    public void DeclareCollation(Uri uri, CompareInfo compareInfo, CompareOptions options)
    {
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri));
        }
        if (compareInfo is null)
        {
            throw new ArgumentNullException(nameof(compareInfo));
        }
        DeclareCollation(uri.ToString(), new CompareInfoComparer(compareInfo, options));
    }

    private sealed class CompareInfoComparer(CompareInfo compareInfo, CompareOptions options) : IComparer<string>
    {
        public int Compare(string? x, string? y) => compareInfo.Compare(x, y, options);
    }

    /// <summary>A system function (such as <c>fn:concat#3</c>) as a function item.</summary>
    /// <param name="name">The function's name.</param>
    /// <param name="arity">The number of arguments.</param>
    /// <returns>The function, or null if there's none with that name and arity.</returns>
    public XdmFunctionItem? GetSystemFunction(QName name, int arity) => XdmFunctionItem.GetSystemFunction(this, name, arity);

    /// <summary>An item type from its XPath syntax, such as <c>xs:integer</c> or <c>element(foo)</c>.</summary>
    /// <param name="input">The item type, with no occurrence indicator; the prefix <c>xs</c> is declared.</param>
    /// <exception cref="SaxonApiException">The syntax isn't valid.</exception>
    public XdmItemType ParseItemType(string input)
    {
        var factory = new ItemTypeFactory(this);
        return factory.ExposeSpecificItemType(factory.ParseItemType(input).UnderlyingItemType);
    }

    /// <summary>A sequence type from its XPath syntax, such as <c>xs:integer*</c>.</summary>
    /// <param name="input">The sequence type; the prefix <c>xs</c> is declared.</param>
    /// <exception cref="SaxonApiException">The syntax isn't valid.</exception>
    public XdmSequenceType ParseSequenceType(string input) => new ItemTypeFactory(this).ParseSequenceType(input);

    /// <summary>Says which media type a file extension has, for <c>collection()</c> and the like.</summary>
    /// <param name="extension">The extension, such as "xml", without the dot.</param>
    /// <param name="mediaType">The media type, such as "application/xml".</param>
    public void RegisterFileExtension(string extension, string mediaType) =>
        Implementation.RegisterFileExtension(extension, mediaType);

    /// <summary>The media type registered for a file extension, or null if none is.</summary>
    /// <param name="extension">The extension, without the dot.</param>
    public string? GetMediaTypeForFileExtension(string extension) =>
        Implementation.GetMediaTypeForFileExtension(extension);

    /// <summary>
    /// Sets the XML catalogs that resolve URIs of documents, stylesheet modules, queries and
    /// the like, as the command line's <c>-catalog</c> does.
    /// </summary>
    /// <param name="fileNames">The catalog files' names.</param>
    /// <exception cref="SaxonApiException">A catalog file doesn't exist.</exception>
    /// <exception cref="InvalidOperationException">The configuration's resource resolver can't use catalogs.</exception>
    public void SetCatalogFiles(string[] fileNames)
    {
        if (fileNames is null)
        {
            throw new ArgumentNullException(nameof(fileNames));
        }
        var catalogs = new List<string>(fileNames.Length);
        foreach (var name in fileNames)
        {
            if (!File.Exists(name) && !Directory.Exists(name))
            {
                throw new SaxonApiException("Catalog file not found: " + name);
            }
            catalogs.Add(Sagain.Resource.JavaFile.ToUri(name));
        }
        CommandLineOptions.SetCatalogFiles(Implementation, catalogs);
    }

    /// <summary>Writes a value to a destination: a serializer serializes it; any other
    /// destination gets a document holding the items.</summary>
    /// <param name="value">The value.</param>
    /// <param name="destination">The destination.</param>
    /// <exception cref="SaxonApiException">Writing fails.</exception>
    public void WriteXdmValue(XdmValue value, IDestination destination)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        if (destination is null)
        {
            throw new ArgumentNullException(nameof(destination));
        }
        try
        {
            if (destination is Serializer serializer)
            {
                serializer.SerializeXdmValue(value);
            }
            else
            {
                var config = Implementation;
                var output = destination.GetReceiver(config.MakePipelineConfiguration(),
                    config.ObtainDefaultSerializationProperties());
                var tree = new ComplexContentOutputter(output);
                tree.Open();
                tree.StartDocument(ReceiverOption.None);
                foreach (var item in value)
                {
                    tree.Append(item.UnderlyingValue, Loc.None, ReceiverOption.AllNamespaces);
                }
                tree.EndDocument();
                tree.Close();
                destination.CloseAndNotify();
            }
        }
        catch (XPathException err)
        {
            throw new SaxonApiException(err);
        }
    }

    private sealed class ExtensionFunctionDefinitionWrapper : Sagain.Lib.ExtensionFunctionDefinition
    {
        private readonly IExtensionFunction _function;

        public ExtensionFunctionDefinitionWrapper(IExtensionFunction function) =>
            _function = function ?? throw new ArgumentNullException(nameof(function));

        public override StructuredQName FunctionQName => _function.Name.StructuredQName;

        public override int MinimumNumberOfArguments => _function.ArgumentTypes.Length;

        public override int MaximumNumberOfArguments => _function.ArgumentTypes.Length;

        public override SequenceType[] ArgumentTypes
        {
            get
            {
                var declared = _function.ArgumentTypes;
                var types = new SequenceType[declared.Length];
                for (var i = 0; i < types.Length; i++)
                {
                    types[i] = ToUnderlying(declared[i]);
                }
                return types;
            }
        }

        public override SequenceType GetResultType(SequenceType[] suppliedArgumentTypes) =>
            ToUnderlying(_function.ResultType);

        public override bool TrustResultType => false;

        public override bool DependsOnFocus => false;

        public override bool HasSideEffects => false;

        public override Sagain.Lib.ExtensionFunctionCall MakeCallExpression() => new WrapperCall(_function);

        private static SequenceType ToUnderlying(XdmSequenceType declared) =>
            SequenceType.MakeSequenceType(declared.ItemType.UnderlyingItemType,
                Cardinality.StaticPropertyFromOccurrenceIndicator(declared.Occurrence));

        private sealed class WrapperCall : Sagain.Lib.ExtensionFunctionCall
        {
            private readonly IExtensionFunction _function;

            public WrapperCall(IExtensionFunction function) => _function = function;

            public override ISequence Call(Sagain.Expr.IXPathContext context, ISequence[] arguments)
            {
                var args = new XdmValue[arguments.Length];
                for (var i = 0; i < args.Length; i++)
                {
                    args[i] = XdmValue.Wrap(arguments[i].Materialize());
                }
                try
                {
                    return _function.Call(args).UnderlyingValue;
                }
                catch (SaxonApiException e)
                {
                    throw new XPathException(e);
                }
            }
        }
    }
}
