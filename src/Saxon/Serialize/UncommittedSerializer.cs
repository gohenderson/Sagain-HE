// Ported from net/sf/saxon/serialize/UncommittedSerializer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Api;
using Saxon.Event;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Str;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Serialize;

/// <summary>
/// The serializer used when no output method is given: it holds back the events until the first
/// element (or other content) shows which method to use (html for an element named html in no
/// namespace, xhtml for an XHTML html element, otherwise xml), then makes that serializer and
/// sends everything on to it.
/// </summary>
/// <remarks>
/// The destination is an <see cref="IUnicodeWriter"/>, as for <see cref="SerializerFactory"/>
/// (the Java's <c>Result</c>). The Java's <c>Abortable</c> interface is just <see cref="Abort"/>.
/// </remarks>
public class UncommittedSerializer : ProxyReceiver
{
    private readonly IUnicodeWriter _finalResult;
    private readonly SerializationProperties _properties;
    private bool _committed;
    private bool _aborted;
    private EventBuffer? _pending;

    /// <summary>Creates the serializer.</summary>
    /// <param name="finalResult">Where the serialized output goes.</param>
    /// <param name="next">The receiver to use until the method is chosen (it gets no events).</param>
    /// <param name="parameters">The serialization parameters, without a method.</param>
    public UncommittedSerializer(IUnicodeWriter finalResult, IReceiver next, SerializationProperties parameters)
        : base(next)
    {
        _finalResult = finalResult ?? throw new ArgumentNullException(nameof(finalResult));
        _properties = parameters ?? throw new ArgumentNullException(nameof(parameters));
    }

    /// <inheritdoc/>
    public override void Open() => _committed = false;

    /// <inheritdoc/>
    public override void Close()
    {
        if (!_committed && !_aborted)
        {
            SwitchToMethod("xml");
        }
        NextReceiver.Close();
    }

    private EventBuffer Pending => _pending ??= new EventBuffer(PipelineConfiguration);

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (_committed)
        {
            NextReceiver.Characters(chars, location, properties);
        }
        else
        {
            Pending.Characters(chars, location, properties);
            if (!Whitespace.IsAllWhite(chars))
            {
                SwitchToMethod("xml");
            }
        }
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        if (_committed)
        {
            NextReceiver.ProcessingInstruction(name, data, location, properties);
        }
        else
        {
            Pending.ProcessingInstruction(name, data, location, properties);
        }
    }

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
        if (_committed)
        {
            NextReceiver.Comment(content, location, properties);
        }
        else
        {
            Pending.Comment(content, location, properties);
        }
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        if (elemName is null)
        {
            throw new ArgumentNullException(nameof(elemName));
        }
        if (!_committed)
        {
            var name = elemName.LocalPart;
            var uri = elemName.NamespaceUri;
            if (name.Equals("html", StringComparison.OrdinalIgnoreCase) && uri.IsEmpty)
            {
                SwitchToMethod("html");
            }
            else if (name == "html" && uri.Equals(NamespaceUri.Xhtml))
            {
                var version = _properties.Properties.GetProperty(SaxonOutputKeys.SpecVersion);
                SwitchToMethod(version is "10" or "1.0" ? "xml" : "xhtml");
            }
            else
            {
                SwitchToMethod("xml");
            }
        }
        NextReceiver.StartElement(elemName, type, attributes, namespaces, location, properties);
    }

    /// <inheritdoc/>
    public override void StartDocument(int properties)
    {
        if (_committed)
        {
            NextReceiver.StartDocument(properties);
        }
        else
        {
            Pending.StartDocument(properties);
        }
    }

    /// <inheritdoc/>
    public override void EndDocument()
    {
        if (!_committed)
        {
            SwitchToMethod("xml");
        }
        NextReceiver.EndDocument();
    }

    private void SwitchToMethod(string method)
    {
        if (_aborted)
        {
            return;
        }
        var newProperties = new OutputProperties(_properties.Properties);
        newProperties.SetProperty(OutputKeys.Method, method);
        var newParams = new SerializationProperties(newProperties, _properties.CharacterMapIndex);
        var target = Configuration.SerializerFactory.GetReceiver(_finalResult, newParams, PipelineConfiguration);
        _committed = true;
        target.Open();
        if (_pending is not null)
        {
            _pending.Replay(target);
            _pending = null;
        }
        NextReceiver = target;
    }

    /// <inheritdoc/>
    public override void Append(IItem item, ILocation location, int properties)
    {
        if (item is INodeInfo node)
        {
            if (node.NodeKind is SaxonType.Attribute or SaxonType.Namespace)
            {
                throw new XPathException("Cannot write a free-standing attribute or namespace node directly to the serializer", "SENR0001");
            }
            node.Copy(this, CopyOptions.AllNamespaces | CopyOptions.TypeAnnotations, location);
        }
        else
        {
            if (!_committed)
            {
                SwitchToMethod("xml");
            }
            NextReceiver.Append(item);
        }
    }

    /// <summary>Stops the output: nothing more is written, not even on <see cref="Close"/>.</summary>
    public void Abort() => _aborted = true;
}
