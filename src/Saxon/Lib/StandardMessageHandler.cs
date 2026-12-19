// Ported from net/sf/saxon/lib/StandardMessageHandler.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Query;
using Sagain.Serialize;
using Sagain.Str;
using Sagain.Trans;

namespace Sagain.Lib;

/// <summary>
/// The default handler for <c>xsl:message</c> output: it serializes each message as indented XML
/// with no XML declaration, to the configuration's <see cref="Configuration.Logger"/> unless
/// another writer is set.
/// </summary>
internal class StandardMessageHandler
{
    private readonly Configuration _config;
    private readonly object _lock = new();

    /// <summary>Makes the handler.</summary>
    /// <param name="config">The configuration.</param>
    public StandardMessageHandler(Configuration config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        SerializationProperties = MakeSerializationProperties();
    }

    /// <summary>The serialization parameters used for messages: <c>method=xml indent=yes omit-xml-declaration=yes</c>.</summary>
    public SerializationProperties SerializationProperties { get; }

    private static SerializationProperties MakeSerializationProperties()
    {
        var props = new OutputProperties();
        props.SetProperty("method", "xml");
        props.SetProperty("indent", "yes");
        props.SetProperty("omit-xml-declaration", "yes");
        return new SerializationProperties(props);
    }

    /// <summary>Where messages are written; the configuration's logger unless set.</summary>
    public IUnicodeWriter? UnicodeWriter { get; set; }

    /// <summary>Writes a message. A serialization error is ignored, as in the Java.</summary>
    /// <param name="message">The message.</param>
    public void Accept(Message message)
    {
        if (message is null)
        {
            throw new ArgumentNullException(nameof(message));
        }
        lock (_lock)
        {
            try
            {
                UnicodeWriter ??= new UnicodeWriterToWriter(_config.Logger.AsWriter());
                QueryResult.Serialize(message.Content.UnderlyingNode, UnicodeWriter, SerializationProperties);
            }
            catch (XPathException)
            {
                // ignored, as in the Java
            }
        }
    }
}
