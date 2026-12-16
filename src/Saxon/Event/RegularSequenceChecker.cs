// Ported from net/sf/saxon/event/RegularSequenceChecker.java (Saxon-HE 13.1).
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
/// A filter on the push pipeline that checks the events form a regular sequence: <c>Open</c>,
/// then items, documents and elements, properly nested, then <c>Close</c>. A wrong event throws
/// <see cref="InvalidOperationException"/>.
/// </summary>
internal class RegularSequenceChecker : ProxyReceiver
{
    /// <summary>The states of the checker.</summary>
    public enum State
    {
        /// <summary>Before <c>Open</c>.</summary>
        Initial,

        /// <summary>Open, at the top level.</summary>
        Open,

        /// <summary>In a start tag (not used by this checker's machine).</summary>
        StartTag,

        /// <summary>Within a document or element.</summary>
        Content,

        /// <summary>Closed.</summary>
        Final,

        /// <summary>A receiver further down the pipeline failed.</summary>
        Failed,
    }

    private enum Transition
    {
        Open,
        Append,
        Text,
        Comment,
        PI,
        StartDocument,
        StartElement,
        EndElement,
        EndDocument,
        Close,
    }

    private static readonly Dictionary<State, Dictionary<Transition, State>> Machine = MakeMachine();

    private readonly Stack<short> _stack = new();
    private readonly bool _fullChecking;
    private State _state;

    /// <summary>Makes a checker in front of a receiver.</summary>
    /// <param name="nextReceiver">The receiver the events go to.</param>
    /// <param name="fullChecking">Whether to check each start tag's names and namespaces too.</param>
    public RegularSequenceChecker(IReceiver nextReceiver, bool fullChecking)
        : base(nextReceiver)
    {
        _state = State.Initial;
        _fullChecking = fullChecking;
    }

    private static Dictionary<State, Dictionary<Transition, State>> MakeMachine()
    {
        var machine = new Dictionary<State, Dictionary<Transition, State>>();
        void Edge(State from, Transition @event, State to)
        {
            if (!machine.TryGetValue(from, out var edges))
            {
                edges = new Dictionary<Transition, State>();
                machine[from] = edges;
            }
            edges[@event] = to;
        }
        Edge(State.Initial, Transition.Open, State.Open);
        Edge(State.Open, Transition.Append, State.Open);
        Edge(State.Open, Transition.Text, State.Open);
        Edge(State.Open, Transition.Comment, State.Open);
        Edge(State.Open, Transition.PI, State.Open);
        Edge(State.Open, Transition.StartDocument, State.Content);
        Edge(State.Open, Transition.StartElement, State.Content);
        Edge(State.Content, Transition.Text, State.Content);
        Edge(State.Content, Transition.Comment, State.Content);
        Edge(State.Content, Transition.PI, State.Content);
        Edge(State.Content, Transition.StartElement, State.Content);
        Edge(State.Content, Transition.EndElement, State.Content); // or Open if the stack is empty
        Edge(State.Content, Transition.EndDocument, State.Open);
        Edge(State.Open, Transition.Close, State.Final);
        Edge(State.Failed, Transition.Close, State.Failed);
        return machine;
    }

    // The Java's enum constants print as START_ELEMENT and so on.
    private static string JavaName(string name)
    {
        if (name == "PI")
        {
            return name;
        }
        var sb = new System.Text.StringBuilder();
        for (var i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i]))
            {
                sb.Append('_');
            }
            sb.Append(char.ToUpperInvariant(name[i]));
        }
        return sb.ToString();
    }

    /// <summary>Makes a transition, or fails (Java <c>transition</c>; <c>Transition</c> is the enum).</summary>
    private void DoTransition(Transition @event)
    {
        // Bug 106: the Java asserts every state has edges, but Final has none, so an event
        // after Close (a second Push.document) fails with a NullPointerException there.
        if (Machine.TryGetValue(_state, out var map) && map.TryGetValue(@event, out var next))
        {
            _state = next;
        }
        else
        {
            throw new InvalidOperationException("Event " + JavaName(@event.ToString()) + " is not permitted in state " +
                                                JavaName(_state.ToString()));
        }
    }

    /// <inheritdoc/>
    public override void Append(IItem item, ILocation location, int properties)
    {
        try
        {
            DoTransition(Transition.Append);
            NextReceiver.Append(item, location, properties);
        }
        catch (XPathException)
        {
            _state = State.Failed;
            throw;
        }
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        DoTransition(Transition.Text);
        if (chars.IsEmpty && _stack.Count != 0)
        {
            throw new InvalidOperationException("Zero-length text nodes not allowed within document/element content");
        }
        try
        {
            NextReceiver.Characters(chars, location, properties);
        }
        catch (XPathException)
        {
            _state = State.Failed;
            throw;
        }
    }

    /// <inheritdoc/>
    public override void Close()
    {
        if (_state != State.Final && _state != State.Failed)
        {
            if (_stack.Count != 0)
            {
                throw new InvalidOperationException("Unclosed element or document nodes at end of stream");
            }
            NextReceiver.Close();
            _state = State.Final;
        }
    }

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
        DoTransition(Transition.Comment);
        try
        {
            NextReceiver.Comment(content, location, properties);
        }
        catch (XPathException)
        {
            _state = State.Failed;
            throw;
        }
    }

    /// <inheritdoc/>
    public override void EndDocument()
    {
        DoTransition(Transition.EndDocument);
        if (_stack.Count == 0 || _stack.Pop() != SaxonType.Document)
        {
            throw new InvalidOperationException("Unmatched endDocument() call");
        }
        try
        {
            NextReceiver.EndDocument();
        }
        catch (XPathException)
        {
            _state = State.Failed;
            throw;
        }
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        DoTransition(Transition.EndElement);
        if (_stack.Count == 0 || _stack.Pop() != SaxonType.Element)
        {
            throw new InvalidOperationException("Unmatched endElement() call");
        }
        if (_stack.Count == 0)
        {
            _state = State.Open;
        }
        try
        {
            NextReceiver.EndElement();
        }
        catch (XPathException)
        {
            _state = State.Failed;
            throw;
        }
    }

    /// <inheritdoc/>
    public override void Open()
    {
        DoTransition(Transition.Open);
        try
        {
            NextReceiver.Open();
        }
        catch (XPathException)
        {
            _state = State.Failed;
            throw;
        }
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        DoTransition(Transition.PI);
        try
        {
            NextReceiver.ProcessingInstruction(name, data, location, properties);
        }
        catch (XPathException)
        {
            _state = State.Failed;
            throw;
        }
    }

    /// <inheritdoc/>
    public override void StartDocument(int properties)
    {
        DoTransition(Transition.StartDocument);
        _stack.Push(SaxonType.Document);
        try
        {
            NextReceiver.StartDocument(properties);
        }
        catch (XPathException)
        {
            _state = State.Failed;
            throw;
        }
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        DoTransition(Transition.StartElement);
        _stack.Push(SaxonType.Element);
        if (_fullChecking)
        {
            attributes.Verify();
            var prefix = elemName.Prefix;
            if (prefix.Length == 0)
            {
                var declaredDefaultUri = namespaces.DefaultNamespace;
                if (!declaredDefaultUri.Equals(elemName.NamespaceUri))
                {
                    throw new InvalidOperationException("URI of element Q{" + elemName.NamespaceUri +
                                                        "}" + elemName.LocalPart +
                                                        " does not match declared default namespace {"
                                                        + declaredDefaultUri + "}");
                }
            }
            else
            {
                var declaredUri = namespaces.GetNamespaceUri(prefix);
                if (declaredUri is null)
                {
                    throw new InvalidOperationException("Prefix " + prefix + " has not been declared");
                }
                else if (!declaredUri.Equals(elemName.NamespaceUri))
                {
                    throw new InvalidOperationException("Prefix " + prefix + " is bound to the wrong namespace");
                }
            }
            foreach (var att in attributes)
            {
                var name = att.NodeName;
                if (!name.NamespaceUri.IsEmpty)
                {
                    var attPrefix = name.Prefix;
                    var declaredUri = namespaces.GetNamespaceUri(attPrefix);
                    if (declaredUri is null)
                    {
                        throw new InvalidOperationException("Prefix " + attPrefix + " has not been declared for attribute " +
                                                            att.NodeName.DisplayName);
                    }
                    else if (!declaredUri.Equals(name.NamespaceUri))
                    {
                        throw new InvalidOperationException("Prefix " + prefix + " is bound to the wrong namespace {" +
                                                            declaredUri + "}");
                    }
                }
            }
        }
        try
        {
            NextReceiver.StartElement(elemName, type, attributes, namespaces, location, properties);
        }
        catch (XPathException)
        {
            _state = State.Failed;
            throw;
        }
    }
}
