// Ported from net/sf/saxon/query/SequenceWrapper.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Runtime.CompilerServices;
using Sagain.Api;
using Sagain.Event;
using Sagain.Expr.Parser;
using Sagain.Ma.Arrays;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Str;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Query;

/// <summary>
/// Wraps a sequence in elements that show what each item is, so that any sequence can be
/// serialized as XML: a <c>result:sequence</c> element holding a <c>result:document</c>,
/// <c>result:element</c>, <c>result:attribute</c>, <c>result:atomic-value</c>, <c>result:map</c>
/// (and so on) for each item, in the namespace <see cref="QueryResult.ResultNs"/>.
/// </summary>
/// <remarks>An external object's <c>class</c> attribute is its .NET type's full name, where the
/// Java gives its Java class name.</remarks>
internal class SequenceWrapper : SequenceReceiver
{
    /// <summary>The namespace of the wrapper elements.</summary>
    public static readonly NamespaceUri ResultNamespace = NamespaceUri.Of(QueryResult.ResultNs);

    private readonly ComplexContentOutputter _out;
    private int _depth;
    private FingerprintedQName _resultDocument = null!;
    private FingerprintedQName _resultElement = null!;
    private FingerprintedQName _resultAttribute = null!;
    private FingerprintedQName _resultText = null!;
    private FingerprintedQName _resultComment = null!;
    private FingerprintedQName _resultPi = null!;
    private FingerprintedQName _resultNamespace = null!;
    private FingerprintedQName _resultAtomicValue = null!;
    private FingerprintedQName _resultFunction = null!;
    private FingerprintedQName _resultMap = null!;
    private FingerprintedQName _resultMapEntry = null!;
    private FingerprintedQName _resultMapKey = null!;
    private FingerprintedQName _resultMapValue = null!;
    private FingerprintedQName _resultArray = null!;
    private FingerprintedQName _resultArrayMember = null!;
    private FingerprintedQName _resultExternalValue = null!;
    private FingerprintedQName _xsiType = null!;

    /// <summary>Creates a sequence wrapper.</summary>
    /// <param name="destination">Where the wrapped sequence goes.</param>
    public SequenceWrapper(IReceiver destination)
        : base((destination ?? throw new ArgumentNullException(nameof(destination))).PipelineConfiguration)
    {
        _out = new ComplexContentOutputter(destination);
    }

    /// <summary>The outputter the wrapped sequence is written to.</summary>
    public ComplexContentOutputter Destination => _out;

    private void StartWrapper(INodeName name)
    {
        _out.StartElement(name, Untyped.Instance, Loc.None, ReceiverOption.None);
        _out.DeclareNamespace("xs", NamespaceUri.Schema, ReceiverOption.None);
        _out.DeclareNamespace("xsi", NamespaceUri.SchemaInstance, ReceiverOption.None);
        _out.StartContent();
    }

    private void EndWrapper() => _out.EndElement();

    /// <inheritdoc/>
    public override void Open()
    {
        var resultSequence = new FingerprintedQName("result", ResultNamespace, "sequence");
        _resultDocument = new FingerprintedQName("result", ResultNamespace, "document");
        _resultElement = new FingerprintedQName("result", ResultNamespace, "element");
        _resultAttribute = new FingerprintedQName("result", ResultNamespace, "attribute");
        _resultText = new FingerprintedQName("result", ResultNamespace, "text");
        _resultComment = new FingerprintedQName("result", ResultNamespace, "comment");
        _resultPi = new FingerprintedQName("result", ResultNamespace, "processing-instruction");
        _resultNamespace = new FingerprintedQName("result", ResultNamespace, "namespace");
        _resultAtomicValue = new FingerprintedQName("result", ResultNamespace, "atomic-value");
        _resultFunction = new FingerprintedQName("result", ResultNamespace, "function");
        _resultArray = new FingerprintedQName("result", ResultNamespace, "array");
        _resultArrayMember = new FingerprintedQName("result", ResultNamespace, "array-member");
        _resultMap = new FingerprintedQName("result", ResultNamespace, "map");
        _resultMapEntry = new FingerprintedQName("result", ResultNamespace, "map-entry");
        _resultMapKey = new FingerprintedQName("result", ResultNamespace, "map-key");
        _resultMapValue = new FingerprintedQName("result", ResultNamespace, "map-value");
        _resultExternalValue = new FingerprintedQName("result", ResultNamespace, "external-object");
        _xsiType = new FingerprintedQName("xsi", NamespaceUri.SchemaInstance, "type");
        _out.Open();
        _out.StartDocument(ReceiverOption.None);
        StartWrapper(resultSequence);
    }

    /// <inheritdoc/>
    public override void StartDocument(int properties)
    {
        StartWrapper(_resultDocument);
        _depth++;
    }

    /// <inheritdoc/>
    public override void EndDocument()
    {
        EndWrapper();
        _depth--;
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        if (_depth++ == 0)
        {
            StartWrapper(_resultElement);
        }
        _out.StartElement(elemName, type, location, properties);
        foreach (var att in attributes ?? throw new ArgumentNullException(nameof(attributes)))
        {
            _out.Attribute(att.NodeName, att.Type, att.Value, att.Location, att.Properties);
        }
        _out.StartContent();
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        _out.EndElement();
        if (--_depth == 0)
        {
            EndWrapper();
        }
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (_depth == 0)
        {
            StartWrapper(_resultText);
            _out.Characters(chars, location, properties);
            EndWrapper();
        }
        else
        {
            _out.Characters(chars, location, properties);
        }
    }

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
        if (_depth == 0)
        {
            StartWrapper(_resultComment);
            _out.Comment(content, location, properties);
            EndWrapper();
        }
        else
        {
            _out.Comment(content, location, properties);
        }
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        if (_depth == 0)
        {
            StartWrapper(_resultPi);
            _out.ProcessingInstruction(name, data, location, properties);
            EndWrapper();
        }
        else
        {
            _out.ProcessingInstruction(name, data, location, properties);
        }
    }

    /// <inheritdoc/>
    public override void Append(IItem item, ILocation location, int properties)
    {
        if (item is AtomicValue atomic)
        {
            _out.StartElement(_resultAtomicValue, Untyped.Instance, Loc.None, ReceiverOption.None);
            var name = atomic.ItemType.StructuredQName!;
            var prefix = name.Prefix;
            var localName = name.LocalPart;
            var uri = name.NamespaceUri;
            if (prefix.Length == 0)
            {
                // The Java's NamespaceUri has an identity hash code too
                prefix = NamePool.SuggestPrefixForUri(uri) ?? "p" + RuntimeHelpers.GetHashCode(uri);
            }
            var displayName = prefix + ':' + localName;
            _out.DeclareNamespace(prefix, uri, ReceiverOption.None);
            _out.Attribute(_xsiType, BuiltInAtomicType.UntypedAtomic, displayName, location, ReceiverOption.None);
            _out.StartContent();
            _out.Characters(item.UnicodeStringValue, location, ReceiverOption.None);
            _out.EndElement();
        }
        else if (item is INodeInfo node)
        {
            var kind = node.NodeKind;
            if (kind == SaxonType.Attribute)
            {
                WrapAttribute(NameOfNode.MakeName(node), (ISimpleType)node.SchemaType!, node.StringValue);
            }
            else if (kind == SaxonType.Namespace)
            {
                WrapNamespace(new NamespaceBinding(node.LocalPart, NamespaceUri.Of(node.StringValue)));
            }
            else
            {
                node.Copy(this, CopyOptions.AllNamespaces | CopyOptions.TypeAnnotations, location);
            }
        }
        else if (item is MapItem map)
        {
            _out.StartElement(_resultMap, Untyped.Instance, location, ReceiverOption.None);
            foreach (var pair in map.KeyValuePairs())
            {
                _out.StartElement(_resultMapEntry, Untyped.Instance, location, ReceiverOption.None);
                _out.StartElement(_resultMapKey, Untyped.Instance, location, ReceiverOption.None);
                Append(pair.Key);
                _out.EndElement();
                _out.StartElement(_resultMapValue, Untyped.Instance, location, ReceiverOption.None);
                var value = pair.Value.Iterate();
                for (var valItem = value.Next(); valItem is not null; valItem = value.Next())
                {
                    Append(valItem);
                }
                _out.EndElement();
                _out.EndElement();
            }
            _out.EndElement();
        }
        else if (item is ArrayItem array)
        {
            _out.StartElement(_resultArray, Untyped.Instance, Loc.None, ReceiverOption.None);
            _out.StartContent();
            foreach (var mem in array.Members())
            {
                _out.StartElement(_resultArrayMember, Untyped.Instance, Loc.None, ReceiverOption.None);
                var value = mem.Iterate();
                for (var valItem = value.Next(); valItem is not null; valItem = value.Next())
                {
                    Append(valItem);
                }
                _out.EndElement();
            }
            _out.EndElement();
        }
        else if (item is IFunctionItem function)
        {
            _out.StartElement(_resultFunction, Untyped.Instance, Loc.None, ReceiverOption.None);
            _out.StartContent();
            _out.Characters(StringView.Of(function.Description), location, ReceiverOption.None);
            _out.EndElement();
        }
        else if (item.Genre == Genre.External)
        {
            var obj = ((IAnyExternalObject)item).WrappedObject;
            _out.StartElement(_resultExternalValue, Untyped.Instance, Loc.None, ReceiverOption.None);
            _out.Attribute(new NoNamespaceName("class"), BuiltInAtomicType.UntypedAtomic,
                obj.GetType().FullName ?? obj.GetType().Name, Loc.None, ReceiverOption.None);
            _out.StartContent();
            _out.Characters(StringView.Of(obj.ToString() ?? ""), location, ReceiverOption.None);
            _out.EndElement();
        }
    }

    /// <inheritdoc/>
    public override void Close()
    {
        EndWrapper(); // close the result:sequence element
        _out.EndDocument();
        _out.Close();
    }

    /// <inheritdoc/>
    public override bool UsesTypeAnnotations => true;

    private void WrapAttribute(INodeName attName, ISimpleType typeCode, string value)
    {
        var atts = SingletonAttributeMap.Of(new AttributeInfo(attName, typeCode, value, Loc.None, ReceiverOption.None));
        var ns = NamespaceMap.Empty;
        if (!attName.HasUri(NamespaceUri.Null))
        {
            ns = ns.Put(attName.Prefix, attName.NamespaceUri);
        }
        _out.StartElement(_resultAttribute, Untyped.Instance, atts, ns, Loc.None, 0);
        _out.StartContent();
        _out.EndElement();
    }

    private void WrapNamespace(NamespaceBinding namespaceBinding)
    {
        var ns = NamespaceMap.Empty.AddAll(namespaceBinding);
        _out.StartElement(_resultNamespace, Untyped.Instance, EmptyAttributeMap.Instance, ns, Loc.None, 0);
        _out.StartContent();
        _out.EndElement();
    }
}
