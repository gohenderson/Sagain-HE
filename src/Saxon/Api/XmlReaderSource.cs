// New in the port: a Source that an XmlReader parses, for SaxonCS's XmlReader overloads.
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Xml;
using Sagain.Event;
using Sagain.Lib;
using Sagain.Trans;

namespace Sagain.Api;

/// <summary>
/// A document that an <see cref="XmlReader"/> parses, with its own settings, as
/// <see cref="DocumentBuilder.Build(XmlReader)"/> reads one. Its system ID is the reader's
/// <see cref="XmlReader.BaseURI"/>, or a given base URI if the reader has none. It can be
/// delivered once. The caller closes the reader.
/// </summary>
internal sealed class XmlReaderSource : Source, IActiveSource
{
    private readonly XmlReader _reader;

    public XmlReaderSource(XmlReader reader, Uri? baseUri)
    {
        _reader = reader ?? throw new ArgumentNullException(nameof(reader));
        SystemId = string.IsNullOrEmpty(reader.BaseURI) ? baseUri?.ToString() : reader.BaseURI;
    }

    public void Deliver(IReceiver receiver, ParseOptions? options)
    {
        try
        {
            XmlReaderSender.Send(_reader, receiver, SystemId);
        }
        catch (IOException e)
        {
            throw new XPathException("I/O error reported by XML parser processing " + SystemId + ": " + e.Message, e)
                .WithErrorCode("SXXP0003");
        }
    }
}
