// Ported from net/sf/saxon/event/SequenceNormalizerWithItemSeparator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr.Parser;
using Sagain.Ma.Arrays;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Event;

/// <summary>
/// Sequence normalization with an item-separator, which is written between top-level items
/// (and an atomic value is written as it is, with no space).
/// </summary>
internal class SequenceNormalizerWithItemSeparator : SequenceNormalizer
{
    private readonly UnicodeString _separator;
    private bool _first = true;

    /// <summary>A normalizer with a separator.</summary>
    /// <param name="next">The next receiver.</param>
    /// <param name="separator">The item-separator.</param>
    public SequenceNormalizerWithItemSeparator(IReceiver next, UnicodeString separator)
        : base(next)
    {
        _separator = separator ?? throw new ArgumentNullException(nameof(separator));
    }

    /// <inheritdoc/>
    public override void Open()
    {
        _first = true;
        base.Open();
    }

    /// <inheritdoc/>
    public override void StartDocument(int properties)
    {
        Sep();
        base.StartDocument(properties);
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        Sep();
        base.StartElement(elemName, type, attributes, namespaces, location, properties);
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        Sep();
        base.Characters(chars, location, properties);
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        Sep();
        base.ProcessingInstruction(name, data, location, properties);
    }

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
        Sep();
        base.Comment(content, location, properties);
    }

    /// <inheritdoc/>
    public override void Append(IItem item, ILocation location, int properties)
    {
        if (item is ArrayItem array)
        {
            Flatten(array, location, properties);
        }
        else if (item is AtomicValue)
        {
            Sep();
            NextReceiver.Characters(item.UnicodeStringValue, location, ReceiverOption.None);
        }
        else
        {
            Decompose(item, location, properties);
        }
    }

    private void Sep()
    {
        if (Level == 0 && !_first)
        {
            base.Characters(_separator, Loc.None, ReceiverOption.None);
        }
        else
        {
            _first = false;
        }
    }
}
