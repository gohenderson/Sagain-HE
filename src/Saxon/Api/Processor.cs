// Ported from net/sf/saxon/s9api/Processor.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Saxon.Event;
using Saxon.Expr.Parser;
using Saxon.Expr.Sort;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Serialize;
using Saxon.Trans;
using Saxon.Value;

namespace Saxon.Api;

/// <summary>
/// The starting point of the API: holds a <see cref="Configuration"/>, and makes the
/// document builders, compilers and serializers that use it. (Java <c>s9api.Processor</c>.)
/// </summary>
/// <remarks>The port is Saxon-HE only, so there is no schema manager, XSD compiler or
/// configuration file; JSON building and the push API come with the rest of the port.</remarks>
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
        UnderlyingConfiguration = new Configuration();
        UnderlyingConfiguration.Processor = this;
    }

    /// <summary>A processor over an existing configuration. As in the Java, the configuration
    /// is not told about the processor.</summary>
    /// <param name="config">The configuration.</param>
    public Processor(Configuration config)
    {
        UnderlyingConfiguration = config ?? throw new ArgumentNullException(nameof(config));
    }

    /// <summary>The configuration.</summary>
    public Configuration UnderlyingConfiguration { get; }

    /// <summary>A new document builder.</summary>
    public DocumentBuilder NewDocumentBuilder() => new(UnderlyingConfiguration);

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
    public JsonBuilder NewJsonBuilder() => new(UnderlyingConfiguration);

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
        var pipe = UnderlyingConfiguration.MakePipelineConfiguration();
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
        if (name == FeatureKeys.Configuration)
        {
            throw new ArgumentException("A processor's configuration can't be replaced in the port", nameof(name));
        }
        UnderlyingConfiguration.SetConfigurationProperty(name, value);
    }

    /// <summary>Sets a configuration feature (Java <c>setConfigurationProperty(Feature, T)</c>).</summary>
    /// <typeparam name="T">The type of the feature's value.</typeparam>
    /// <param name="feature">The feature.</param>
    /// <param name="value">Its value.</param>
    /// <exception cref="ArgumentException">The value is wrong for the feature, or the feature is
    /// the configuration itself.</exception>
    /// <exception cref="NotSupportedException">The feature needs something the port hasn't got.</exception>
    public void SetConfigurationProperty<T>(Feature<T> feature, T value)
    {
        if (feature is null)
        {
            throw new ArgumentNullException(nameof(feature));
        }
        if (feature.Code == FeatureCode.Configuration)
        {
            throw new ArgumentException("A processor's configuration can't be replaced in the port", nameof(feature));
        }
        UnderlyingConfiguration.SetConfigurationProperty(feature, value);
    }

    /// <summary>A configuration feature's value by its name (Java <c>getConfigurationProperty(String)</c>).</summary>
    /// <param name="name">The feature's name.</param>
    public object? GetConfigurationProperty(string name) => UnderlyingConfiguration.GetConfigurationProperty(name);

    /// <summary>A configuration feature's value (Java <c>getConfigurationProperty(Feature)</c>).</summary>
    /// <typeparam name="T">The type of the feature's value.</typeparam>
    /// <param name="feature">The feature.</param>
    public T GetConfigurationProperty<T>(Feature<T> feature) => UnderlyingConfiguration.GetConfigurationProperty(feature);

    /// <summary>
    /// Registers a collection for a URI. <c>collection()</c> and <c>uri-collection()</c> find
    /// registered collections before asking the collection finder. Register collections while
    /// setting the processor up, not while it's in use.
    /// </summary>
    /// <param name="collectionUri">The collection URI.</param>
    /// <param name="collection">The collection.</param>
    public void RegisterCollection(string collectionUri, Lib.IResourceCollection collection) =>
        UnderlyingConfiguration.RegisterCollection(collectionUri, collection);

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
        RegisterCollection(uri, new Resource.ExplicitCollection(UnderlyingConfiguration, uri,
            collection.Select(ApiResources.AsEngineResource).ToList()));
    }

    /// <summary>
    /// What finds the resources of a collection (for <c>fn:collection</c> and
    /// <c>fn:uri-collection</c>) that isn't registered; by default <see cref="StandardCollectionFinder"/>.
    /// </summary>
    public CollectionFinder CollectionFinder
    {
        get => UnderlyingConfiguration.CollectionFinder is { } finder
            ? ApiResources.Unwrap(finder, UnderlyingConfiguration)
            : _ => null;
        set => UnderlyingConfiguration.CollectionFinder =
            ApiResources.Wrap(value ?? throw new ArgumentNullException(nameof(value)), UnderlyingConfiguration);
    }

    /// <summary>The standard collection finder, which reads directories (with the <c>?select=</c> and similar parameters).</summary>
    public CollectionFinder StandardCollectionFinder =>
        ApiResources.Unwrap(new Resource.StandardCollectionFinder().FindCollection, UnderlyingConfiguration);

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
        var current = UnderlyingConfiguration.ResourceResolver;
        UnderlyingConfiguration.ResourceResolver = combine && current is not null
            ? new ChainedResourceResolver(mine, current)
            : mine;
    }

    private sealed class ChainedResourceResolver(IResourceResolver first, IResourceResolver second) : IResourceResolver
    {
        public Source? Resolve(Lib.ResourceRequest request) => first.Resolve(request) ?? second.Resolve(request);
    }

    /// <summary>Registers a simple extension function.</summary>
    /// <param name="function">The function.</param>
    public void RegisterExtensionFunction(IExtensionFunction function) =>
        RegisterExtensionFunction(new ExtensionFunctionDefinitionWrapper(function));

    /// <summary>Registers an extension function.</summary>
    /// <param name="function">The function.</param>
    /// <exception cref="ArgumentException">The function can't be registered.</exception>
    public void RegisterExtensionFunction(ExtensionFunctionDefinition function)
    {
        try
        {
            UnderlyingConfiguration.RegisterExtensionFunction(function);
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

    /// <summary>The Saxon product version, such as "13.1".</summary>
    public string SaxonProductVersion => SaxonVersion.ProductVersion;

    /// <summary>The Saxon edition: "HE".</summary>
    public string SaxonEdition => UnderlyingConfiguration.EditionCode;

    /// <summary>The XML version: "1.0". The port reads XML 1.0 only, so setting "1.1" throws
    /// <see cref="NotSupportedException"/>; any other value throws <see cref="ArgumentException"/>.</summary>
    public string XmlVersion
    {
        get => "1.0";
        set
        {
            switch (value)
            {
                case "1.0":
                    break;
                case "1.1":
                    throw new NotSupportedException("The port supports XML 1.0 only");
                default:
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
        if (uri == NamespaceConstant.CodepointCollationUri)
        {
            throw new ArgumentException("Cannot redeclare the Unicode codepoint collation URI", nameof(uri));
        }
        if (uri == NamespaceConstant.Html5CaseBlindCollationUri)
        {
            throw new ArgumentException("Cannot redeclare the HTML5 case-blind collation URI", nameof(uri));
        }
        if (uri == NamespaceConstant.UnicodeCaseBlindCollationUri)
        {
            // The Java says "HTML5 case-blind" here too (SAXON-BUGS.md).
            throw new ArgumentException("Cannot redeclare the Unicode case-blind collation URI", nameof(uri));
        }
        UnderlyingConfiguration.RegisterCollation(uri, new SimpleCollation(uri, collation));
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
                var config = UnderlyingConfiguration;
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

    private sealed class ExtensionFunctionDefinitionWrapper : ExtensionFunctionDefinition
    {
        private readonly IExtensionFunction _function;

        public ExtensionFunctionDefinitionWrapper(IExtensionFunction function) =>
            _function = function ?? throw new ArgumentNullException(nameof(function));

        public override StructuredQName FunctionQName => _function.Name.StructuredQName;

        public override int MinimumNumberOfArguments => _function.ArgumentTypes.Length;

        public override int MaximumNumberOfArguments => _function.ArgumentTypes.Length;

        public override SequenceType[] ArgumentTypes =>
            _function.ArgumentTypes.Select(ToUnderlying).ToArray();

        public override SequenceType GetResultType(SequenceType[] suppliedArgumentTypes) =>
            ToUnderlying(_function.ResultType);

        public override bool TrustResultType => false;

        public override bool DependsOnFocus => false;

        public override bool HasSideEffects => false;

        public override ExtensionFunctionCall MakeCallExpression() => new WrapperCall(_function);

        private static SequenceType ToUnderlying(XdmSequenceType declared) =>
            SequenceType.MakeSequenceType(declared.ItemType.UnderlyingItemType,
                Cardinality.StaticPropertyFromOccurrenceIndicator(declared.Occurrence));

        private sealed class WrapperCall : ExtensionFunctionCall
        {
            private readonly IExtensionFunction _function;

            public WrapperCall(IExtensionFunction function) => _function = function;

            public override ISequence Call(Expr.IXPathContext context, ISequence[] arguments)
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
