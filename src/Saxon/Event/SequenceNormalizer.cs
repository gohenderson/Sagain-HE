// Ported from net/sf/saxon/event/SequenceNormalizer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Event;

/// <summary>
/// The start of a serialization pipeline: it does sequence normalization (the first steps
/// of serialization), turning a sequence of items into a single document, with the next
/// receiver seeing one <c>startDocument</c> and one <c>endDocument</c>.
/// </summary>
internal abstract class SequenceNormalizer : ProxyReceiver
{
    private List<Action>? _actionList;
    private bool _failed;

    /// <summary>A normalizer that passes the document to another receiver.</summary>
    /// <param name="next">The receiver.</param>
    protected SequenceNormalizer(IReceiver next)
        : base(next)
    {
    }

    /// <summary>The depth of nesting: 0 between top-level items.</summary>
    protected int Level { get; set; }

    /// <inheritdoc/>
    public override void Open()
    {
        Level = 0;
        PreviousAtomic = false;
        base.Open();
        NextReceiver.StartDocument(ReceiverOption.None);
    }

    /// <inheritdoc/>
    public override void StartDocument(int properties)
    {
        Level++;
        PreviousAtomic = false;
    }

    /// <inheritdoc/>
    public override void EndDocument()
    {
        Level--;
        PreviousAtomic = false;
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        try
        {
            Level++;
            base.StartElement(elemName, type, attributes, namespaces, location, properties);
            PreviousAtomic = false;
        }
        catch (XPathException)
        {
            _failed = true;
            throw;
        }
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        try
        {
            base.Characters(chars, location, properties);
            PreviousAtomic = false;
        }
        catch (XPathException)
        {
            _failed = true;
            throw;
        }
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        try
        {
            base.ProcessingInstruction(name, data, location, properties);
            PreviousAtomic = false;
        }
        catch (XPathException)
        {
            _failed = true;
            throw;
        }
    }

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
        try
        {
            base.Comment(content, location, properties);
            PreviousAtomic = false;
        }
        catch (XPathException)
        {
            _failed = true;
            throw;
        }
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        try
        {
            Level--;
            base.EndElement();
            PreviousAtomic = false;
        }
        catch (XPathException)
        {
            _failed = true;
            throw;
        }
    }

    /// <summary>Ends the document (unless an event failed), closes the next receiver, then runs the actions to run on closing.</summary>
    public override void Close()
    {
        if (_failed)
        {
            base.Close();
        }
        else
        {
            NextReceiver.EndDocument();
            base.Close();
            if (_actionList is not null)
            {
                foreach (var action in _actionList)
                {
                    action();
                }
            }
        }
    }

    /// <summary>Sets the actions to run when the output is closed.</summary>
    /// <param name="actionList">The actions.</param>
    public void OnClose(List<Action> actionList) => _actionList = actionList;

    /// <summary>Adds an action to run when the output is closed.</summary>
    /// <param name="action">The action.</param>
    public void OnClose(Action action) => (_actionList ??= []).Add(action);
}
