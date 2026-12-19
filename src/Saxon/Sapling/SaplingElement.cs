// Ported from net/sf/saxon/sapling/SaplingElement.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Ma.Trie;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using TreeModel = Sagain.Om.TreeModel;

namespace Sagain.Sapling;

/// <summary>
/// An element node in a sapling tree. An element has a name, attributes, in-scope namespaces
/// and children (element, text, comment and processing-instruction nodes).
/// </summary>
/// <remarks>
/// <para>Like all sapling nodes, a <see cref="SaplingElement"/> is immutable: adding a child,
/// an attribute or a namespace gives a new element. Elements usually exist only while a tree is
/// being built; to use the tree, convert it with <see cref="ToXdmNode(Processor)"/> or
/// <see cref="ToNodeInfo(Configuration)"/>, or wrap it in a <see cref="SaplingDocument"/>.</para>
/// <para>The attributes are delivered in the order they were added in (an attribute added
/// again moves to the end, with its new value), where the Java keeps them in a hash trie and
/// delivers them in an order that depends on identity hash codes, so changes from one program to
/// another (ARCHITECTURE.md, "Differences").</para>
/// </remarks>
internal class SaplingElement : SaplingNode
{
    private readonly StructuredQName _nodeName;
    private ImmutableList<SaplingNode> _reversedChildren;

    // The attributes, the last added first. Deliver puts them in an attribute map in the order
    // they were added, so a name added again replaces the earlier one there.
    private ImmutableList<KeyValuePair<StructuredQName, string>> _reversedAttributes =
        ImmutableList<KeyValuePair<StructuredQName, string>>.Empty;

    private NamespaceMap _namespaces = NamespaceMap.Empty;

    /// <summary>Creates an element node in no namespace, with no attributes or children
    /// (usually done with <see cref="Saplings.Elem(string)"/>).</summary>
    /// <param name="name">The local name. It must be an NCName, but this isn't checked; an
    /// EQName (<c>Q{uri}local</c>) gives an element in that namespace.</param>
    public SaplingElement(string name)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        _reversedChildren = EmptyNodeList();
        _nodeName = StructuredQName.FromEQName40(name);
    }

    /// <summary>Creates an element node, in a namespace or not, with no attributes or children
    /// (usually done with <see cref="Saplings.Elem(QName)"/>).</summary>
    /// <param name="name">The element's name. The parts of the name aren't checked.</param>
    /// <exception cref="ArgumentException">The name has a prefix but no namespace URI.</exception>
    public SaplingElement(QName name)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        _reversedChildren = EmptyNodeList();
        _nodeName = name.StructuredQName;
        if (_nodeName.HasUri(NamespaceUri.Null))
        {
            if (_nodeName.Prefix.Length != 0)
            {
                throw new ArgumentException("No namespace URI for prefixed element name: " + name);
            }
        }
        else
        {
            _namespaces = NamespaceMap.Of(_nodeName.Prefix, _nodeName.NamespaceUri);
        }
    }

    private SaplingElement(StructuredQName name)
    {
        _nodeName = name;
        _reversedChildren = EmptyNodeList();
    }

    /// <inheritdoc/>
    public override int NodeKind => SaxonType.Element;

    private SaplingElement Copy() =>
        new(_nodeName)
        {
            _reversedChildren = _reversedChildren,
            _reversedAttributes = _reversedAttributes,
            _namespaces = _namespaces,
        };

    /// <summary>
    /// Adds children after any the element has, giving a new element. Neither this element nor
    /// the children are changed.
    /// </summary>
    /// <param name="children">The nodes to add, in order.</param>
    /// <returns>The new element.</returns>
    /// <exception cref="ArgumentException">One of the nodes is a document node.</exception>
    public SaplingElement WithChild(params SaplingNode[] children)
    {
        if (children is null)
        {
            throw new ArgumentNullException(nameof(children));
        }
        var e2 = Copy();
        foreach (var child in children)
        {
            if (child is null)
            {
                throw new ArgumentNullException(nameof(children), "A child is null");
            }
            switch (child.NodeKind)
            {
                case SaxonType.Document:
                    throw new ArgumentException("Cannot add document node as a child of an element node");
                case SaxonType.Element:
                case SaxonType.Text:
                case SaxonType.Comment:
                case SaxonType.ProcessingInstruction:
                    e2._reversedChildren = e2._reversedChildren.Prepend(child);
                    break;
            }
        }
        return e2;
    }

    /// <summary>Adds a text node child after any children the element has, giving a new
    /// element.</summary>
    /// <param name="value">The string value of the text node.</param>
    /// <returns>The new element.</returns>
    public SaplingElement WithText(string value) => WithChild(new SaplingText(value));

    private SaplingElement WithAttribute(StructuredQName name, string value)
    {
        var e2 = Copy();
        e2._reversedAttributes = e2._reversedAttributes.Prepend(new KeyValuePair<StructuredQName, string>(name, value));
        return e2;
    }

    /// <summary>Adds an attribute in no namespace, giving a new element. An attribute of the same
    /// name is replaced.</summary>
    /// <param name="name">The attribute's local name. It must be an NCName, but this isn't
    /// checked.</param>
    /// <param name="value">The attribute's value.</param>
    /// <returns>The new element.</returns>
    public SaplingElement WithAttr(string name, string value) =>
        WithAttribute(new StructuredQName("", NamespaceUri.Null, name), value);

    /// <summary>Adds an attribute, in a namespace or not, giving a new element. An attribute of
    /// the same name is replaced. The binding of the name's prefix to its namespace is added when
    /// the element is delivered.</summary>
    /// <param name="name">The attribute's name. A name in a namespace must have a prefix.</param>
    /// <param name="value">The attribute's value.</param>
    /// <returns>The new element.</returns>
    /// <exception cref="ArgumentException">The name is in a namespace but has no prefix.</exception>
    /// <exception cref="InvalidOperationException">The element binds the name's prefix to another
    /// namespace.</exception>
    public SaplingElement WithAttr(QName name, string value)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        var attName = name.StructuredQName;
        if (attName.Prefix.Length == 0 && !attName.HasUri(NamespaceUri.Null))
        {
            throw new ArgumentException("An attribute whose name is in a namespace must have a prefix");
        }
        // As the Java: the result is dropped, so this only checks the prefix isn't bound to
        // another namespace.
        _ = WithNamespace(attName.Prefix, attName.NamespaceUri.ToString());
        return WithAttribute(attName, value);
    }

    /// <summary>Adds a namespace binding, giving a new element (or this one, if the binding is
    /// already there, or binds no prefix to no namespace).</summary>
    /// <param name="prefix">The prefix, or "" for the default namespace.</param>
    /// <param name="uri">The namespace URI.</param>
    /// <returns>The new element.</returns>
    /// <exception cref="ArgumentException">A prefix is bound to "".</exception>
    /// <exception cref="InvalidOperationException">The element binds the prefix to another
    /// namespace.</exception>
    public SaplingElement WithNamespace(string prefix, string uri)
    {
        if (prefix is null)
        {
            throw new ArgumentNullException(nameof(prefix));
        }
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri));
        }
        if (uri.Length == 0)
        {
            if (prefix.Length == 0)
            {
                return this;
            }
            throw new ArgumentException("Cannot bind non-empty prefix to empty URI");
        }
        var existingUri = _namespaces.GetNamespaceUri(prefix);
        var newUri = NamespaceUri.Of(uri);
        if (existingUri is not null)
        {
            if (existingUri.Equals(newUri))
            {
                return this;
            }
            throw new InvalidOperationException("Inconsistent namespace bindings for prefix '" + prefix + "'");
        }
        var e2 = Copy();
        e2._namespaces = _namespaces.Put(prefix, newUri);
        return e2;
    }

    /// <inheritdoc/>
    public override void Deliver(IReceiver receiver, ParseOptions? options)
    {
        if (receiver is null)
        {
            throw new ArgumentNullException(nameof(receiver));
        }
        var config = receiver.PipelineConfiguration.Configuration;
        var namePool = config.NamePool;
        var ns = _namespaces;
        if (!_nodeName.HasUri(NamespaceUri.Null))
        {
            ns = ns.Put(_nodeName.Prefix, _nodeName.NamespaceUri);
        }
        IAttributeMap atts = EmptyAttributeMap.Instance;
        foreach (var attribute in _reversedAttributes.Reverse())
        {
            var qName = attribute.Key;
            atts = atts.Put(new AttributeInfo(new FingerprintedQName(qName, namePool), BuiltInAtomicType.UntypedAtomic,
                attribute.Value, Loc.None, ReceiverOption.None));
            if (!qName.HasUri(NamespaceUri.Null))
            {
                ns = ns.Put(qName.Prefix, qName.NamespaceUri);
            }
        }
        receiver.StartElement(new FingerprintedQName(_nodeName, namePool), Untyped.Instance,
            atts, ns, Loc.None, ReceiverOption.None);
        foreach (var node in _reversedChildren.Reverse())
        {
            node.Deliver(receiver, null);
        }
        receiver.EndElement();
    }

    /// <summary>
    /// Converts the element to a regular tree (a parentless element), returning its root.
    /// </summary>
    /// <param name="config">The configuration.</param>
    /// <returns>The element at the root of the new tree, in the configuration's tree model.</returns>
    /// <exception cref="XPathException">A constraint was broken.</exception>
    public INodeInfo ToNodeInfo(Configuration config)
    {
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        var pipe = config.MakePipelineConfiguration();
        var treeModel = config.ParseOptions.Model;
        var builder = treeModel.MakeBuilder(pipe);
        builder.Open();
        Deliver(builder, null);
        builder.Close();
        return builder.CurrentRoot!;
    }

    /// <summary>
    /// Converts the element to a regular tree (a parentless element), returning its root as an
    /// <see cref="XdmNode"/>.
    /// </summary>
    /// <param name="processor">The processor that owns the new tree.</param>
    /// <returns>The element at the root of the new tree.</returns>
    /// <exception cref="SaxonApiException">A constraint was broken.</exception>
    public XdmNode ToXdmNode(Processor processor)
    {
        if (processor is null)
        {
            throw new ArgumentNullException(nameof(processor));
        }
        try
        {
            return (XdmNode)XdmValue.Wrap(ToNodeInfo(processor.Implementation));
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>
    /// Converts the element to a regular tree (a parentless element), returning its root as an
    /// <see cref="XdmNode"/>.
    /// </summary>
    /// <param name="configuration">The configuration; a new processor is made over it.</param>
    /// <returns>The element at the root of the new tree.</returns>
    /// <exception cref="SaxonApiException">A constraint was broken.</exception>
    public XdmNode ToXdmNode(Configuration configuration)
    {
        if (configuration is null)
        {
            throw new ArgumentNullException(nameof(configuration));
        }
        try
        {
            var processor = new Processor(configuration);
            return (XdmNode)XdmValue.Wrap(ToNodeInfo(processor.Implementation));
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }
}
