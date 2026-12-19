// New in the port: a receiver that writes to a System.Xml XmlWriter, for SaxonCS's XmlWriterDestination,
// DomDestination, LinqDestination and XdmNode.WriteTo.
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Xml;
using Sagain.Event;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Api;

/// <summary>
/// Writes a document's events to an <see cref="XmlWriter"/>: elements, attributes, namespace
/// declarations (those that differ from the parent's), text, comments and processing
/// instructions. A sequence is made into a document first (by the destination's sequence
/// normalizer), and anything else that arrives is decomposed into events. Type annotations
/// are dropped, as an <see cref="XmlWriter"/> has no place for them. Closing the receiver
/// closes the writer, or just flushes it.
/// </summary>
internal sealed class XmlWriterReceiver(PipelineConfiguration pipe, XmlWriter writer, bool closeWriter) : SequenceReceiver(pipe)
{
    private const string XmlnsUri = "http://www.w3.org/2000/xmlns/";
    private readonly Stack<NamespaceMap> _namespaces = new();

    public override void Open() => base.Open();

    public override void StartDocument(int properties)
    {
    }

    public override void EndDocument()
    {
    }

    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        var parent = _namespaces.Count == 0 ? NamespaceMap.Empty : _namespaces.Peek();
        _namespaces.Push(namespaces);
        Wrap(() =>
        {
            writer.WriteStartElement(elemName.Prefix, elemName.LocalPart, elemName.NamespaceUri.ToString());
            foreach (var binding in namespaces.GetDifferences(parent, false))
            {
                if (binding.Prefix == "xml")
                {
                    continue;
                }
                if (binding.Prefix.Length == 0)
                {
                    if (elemName.Prefix.Length != 0 || !binding.NamespaceUri.Equals(elemName.NamespaceUri))
                    {
                        writer.WriteAttributeString("xmlns", "", XmlnsUri, binding.NamespaceUri.ToString());
                    }
                }
                else if (binding.Prefix != elemName.Prefix)
                {
                    writer.WriteAttributeString("xmlns", binding.Prefix, XmlnsUri, binding.NamespaceUri.ToString());
                }
            }
            foreach (var att in attributes)
            {
                var name = att.NodeName;
                writer.WriteAttributeString(name.Prefix, name.LocalPart, name.NamespaceUri.ToString(), att.Value);
            }
        });
    }

    public override void EndElement()
    {
        _namespaces.Pop();
        Wrap(writer.WriteEndElement);
    }

    public override void Characters(UnicodeString chars, ILocation location, int properties) =>
        Wrap(() => writer.WriteString(chars.ToString()));

    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties) =>
        Wrap(() => writer.WriteProcessingInstruction(name, data.ToString()));

    public override void Comment(UnicodeString content, ILocation location, int properties) =>
        Wrap(() => writer.WriteComment(content.ToString()));

    public override void Append(IItem item, ILocation location, int properties) =>
        Decompose(item, location, properties);

    public override void Close() => Wrap(closeWriter ? writer.Close : writer.Flush);

    // The writer's own errors (a name it can't write, text outside an element in a document
    // that needs one) are dynamic errors.
    private static void Wrap(Action write)
    {
        try
        {
            write();
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or XmlException)
        {
            // As Saxon's ContentHandlerProxy reports an error from a SAX ContentHandler
            throw new XPathException("The XmlWriter rejected the output: " + e.Message, e).WithErrorCode("SXCH0003");
        }
    }
}
