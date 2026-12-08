// Ported from net/sf/saxon/serialize/Emitter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Api;
using Saxon.Event;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Serialize.CharCode;
using Saxon.Str;
using Saxon.Trans;

namespace Saxon.Serialize;

/// <summary>
/// The end of a serialization pipeline: a receiver that writes characters to a
/// <see cref="IUnicodeWriter"/>, according to the serialization parameters.
/// </summary>
/// <remarks>
/// The Java's <c>Abortable</c> and <c>ReceiverWithOutputProperties</c> interfaces have one
/// implementation each here, so they are just <see cref="Abort"/> and
/// <see cref="OutputProperties"/>.
/// </remarks>
public abstract class Emitter : SequenceReceiver
{
    private bool _mustClose;

    /// <summary>An emitter; its pipeline is set before it's used.</summary>
    protected Emitter()
        : base(null!)
    {
    }

    /// <summary>Where characters are written.</summary>
    protected IUnicodeWriter? Writer { get; set; }

    /// <summary>The serialization parameters.</summary>
    protected OutputProperties? OutputPropertiesValue { get; set; }

    /// <summary>The characters the encoding can hold.</summary>
    protected ICharacterSet? CharacterSet { get; set; }

    /// <summary>Whether the encoding can hold every character (UTF-8 or UTF-16).</summary>
    protected bool AllCharactersEncodable { get; set; }

    /// <summary>Whether the output was abandoned.</summary>
    protected bool Aborted { get; set; }

    /// <summary>Whether the output was abandoned.</summary>
    public bool IsAborted => Aborted;

    /// <summary>
    /// Sets the serialization parameters, and (the first time) the character set of their encoding.
    /// </summary>
    /// <param name="details">The parameters.</param>
    /// <exception cref="XPathException">The encoding isn't known (SESU0007).</exception>
    public virtual void SetOutputProperties(OutputProperties details)
    {
        if (details is null)
        {
            throw new ArgumentNullException(nameof(details));
        }
        if (CharacterSet is null)
        {
            CharacterSet = Configuration.CharacterSetFactory.GetCharacterSet(details);
            AllCharactersEncodable = CharacterSet is Utf8CharacterSet or Utf16CharacterSet;
        }
        OutputPropertiesValue = details;
    }

    /// <summary>The serialization parameters.</summary>
    public OutputProperties? OutputProperties => OutputPropertiesValue;

    /// <summary>Sets where characters are written.</summary>
    /// <param name="unicodeWriter">The writer.</param>
    public void SetUnicodeWriter(IUnicodeWriter unicodeWriter) => Writer = unicodeWriter;

    /// <summary>Whether to close the writer when the output is closed.</summary>
    /// <param name="mustClose">Whether to.</param>
    public void SetMustClose(bool mustClose) => _mustClose = mustClose;

    /// <summary>Abandons the output, closing the writer.</summary>
    public void Abort()
    {
        Aborted = true;
        Writer?.Close();
    }

    /// <inheritdoc/>
    public override void SetUnparsedEntity(string name, string systemId, string? publicId)
    {
    }

    /// <inheritdoc/>
    public override void Close()
    {
        if (_mustClose && Writer is not null)
        {
            try
            {
                Writer.Close();
            }
            catch (IOException)
            {
                throw new XPathException("Failed to close output stream");
            }
        }
    }

    /// <inheritdoc/>
    public override bool UsesTypeAnnotations => false;

    /// <summary>Appends an item: a node is copied, anything else written as its string value.</summary>
    /// <param name="item">The item.</param>
    /// <param name="location">The location, for diagnostics.</param>
    /// <param name="properties">The options for copying elements.</param>
    public override void Append(IItem item, ILocation location, int properties)
    {
        if (item is INodeInfo)
        {
            Decompose(item, location, properties);
        }
        else
        {
            Characters((item ?? throw new ArgumentNullException(nameof(item))).UnicodeStringValue, location, ReceiverOption.None);
        }
    }
}
