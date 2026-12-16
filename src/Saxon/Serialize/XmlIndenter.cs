// Ported from net/sf/saxon/serialize/XMLIndenter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Serialize;

/// <summary>
/// A filter that indents XML output (indent="yes"): it puts a newline and spaces before
/// start and end tags where that doesn't change mixed content, and drops whitespace-only
/// text that it replaces.
/// </summary>
internal class XmlIndenter : ProxyReceiver
{
    private readonly XmlEmitter _emitter;
    private int _level;
    private bool _sameline;
    private bool _afterStartTag;
    private bool _afterEndTag = true;
    private (UnicodeString Chars, ILocation Location, int Properties)? _pendingWhitespace;
    private int _line; // line and column measure the lines and columns
    private int _column; // .. in whitespace text nodes between tags
    private int _suppressedAtLevel = -1;
    private HashSet<INodeName>? _suppressedElements;

    /// <summary>An indenter in front of an XML emitter.</summary>
    /// <param name="next">The emitter.</param>
    public XmlIndenter(XmlEmitter next)
        : base(next)
    {
        _emitter = next;
    }

    /// <summary>Sets the serialization parameters: omit-xml-declaration, doctype-system and suppress-indentation.</summary>
    /// <param name="props">The parameters.</param>
    public void SetOutputProperties(OutputProperties props)
    {
        if (props is null)
        {
            throw new ArgumentNullException(nameof(props));
        }
        var omit = props.GetProperty(OutputKeys.OmitXmlDeclaration);
        _afterEndTag = omit is null || Whitespace.Trim(omit) != "yes" || props.GetProperty(OutputKeys.DoctypeSystem) is not null;
        var s = props.GetProperty(SaxonOutputKeys.SuppressIndentation)
            ?? props.GetProperty("{http://saxon.sf.net/}suppress-indentation");
        if (s is not null)
        {
            _suppressedElements = new HashSet<INodeName>();
            foreach (var eqName in s.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
            {
                _suppressedElements.Add(FingerprintedQName.FromEQName(eqName));
            }
        }
    }

    /// <inheritdoc/>
    public override void Open() => _emitter.Open();

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        if (attributes is null)
        {
            throw new ArgumentNullException(nameof(attributes));
        }
        if (namespaces is null)
        {
            throw new ArgumentNullException(nameof(namespaces));
        }
        if (_afterStartTag || _afterEndTag)
        {
            Indent(IsDoubleSpaced(elemName));
        }
        else
        {
            FlushPendingWhitespace();
        }
        _level++;
        if (_suppressedAtLevel < 0)
        {
            var xmlSpace = attributes.GetValue(NamespaceUri.Xml, "space");
            if (xmlSpace is not null && xmlSpace.Trim() == "preserve")
            {
                _suppressedAtLevel = _level;
            }
        }
        _sameline = true;
        _afterStartTag = true;
        _afterEndTag = false;
        _line = 0;
        if (_suppressedElements is not null && _suppressedAtLevel == -1 && _suppressedElements.Contains(elemName))
        {
            _suppressedAtLevel = _level;
        }
        // (Java: ComplexType.isMixedContent(); only a schema type can be mixed here)
        if (!ReferenceEquals(type, AnyType.Instance) && !ReferenceEquals(type, Untyped.Instance) && _suppressedAtLevel < 0
            && type is IComplexType { Variety: ComplexVariety.Mixed })
        {
            _suppressedAtLevel = _level;
        }
        if (_suppressedAtLevel < 0)
        {
            var len = 0;
            foreach (var binding in namespaces)
            {
                var prefix = binding.Prefix;
                len += prefix.Length == 0
                    ? 9 + binding.NamespaceUri.ToString().Length
                    : prefix.Length + 10 + binding.NamespaceUri.ToString().Length;
            }
            foreach (var att in attributes)
            {
                var name = att.NodeName;
                var prefix = name.Prefix;
                len += name.LocalPart.Length + att.Value.Length + 4 + (prefix.Length == 0 ? 4 : prefix.Length + 5);
            }
            if (len > LineLength)
            {
                _emitter.SetIndentForNextAttribute(((_level - 1) * Indentation) + 2);
            }
        }
        NextReceiver.StartElement(elemName, type, attributes, namespaces, location, properties);
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        _level--;
        if (_afterEndTag && !_sameline)
        {
            Indent(false);
        }
        else
        {
            FlushPendingWhitespace();
        }
        _emitter.EndElement();
        _sameline = false;
        _afterEndTag = true;
        _afterStartTag = false;
        _line = 0;
        if (_level == _suppressedAtLevel - 1)
        {
            _suppressedAtLevel = -1;
        }
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        if (_afterEndTag)
        {
            Indent(false);
        }
        else
        {
            FlushPendingWhitespace();
        }
        _emitter.ProcessingInstruction(name, data, location, properties);
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (chars is null)
        {
            throw new ArgumentNullException(nameof(chars));
        }
        if (_suppressedAtLevel < 0 && Whitespace.IsAllWhite(chars))
        {
            if (_pendingWhitespace is not null)
            {
                FlushPendingWhitespace(); // Saxon bug 6494
            }
            _pendingWhitespace = (chars, location, properties);
        }
        else
        {
            FlushPendingWhitespace();
            foreach (var c in chars.CodePoints())
            {
                if (c == '\n')
                {
                    _sameline = false;
                    _line++;
                    _column = 0;
                }
                _column++;
            }
            _emitter.Characters(chars, location, properties);
            _afterStartTag = false;
            _afterEndTag = false;
        }
    }

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
        if (_afterEndTag)
        {
            Indent(false);
        }
        else
        {
            FlushPendingWhitespace();
        }
        _emitter.Comment(content, location, properties);
    }

    /// <summary>True: a mixed-content schema type turns indentation off.</summary>
    public override bool UsesTypeAnnotations => true;

    private void Indent(bool doubleSpace)
    {
        if (_suppressedAtLevel >= 0)
        {
            FlushPendingWhitespace();
            return;
        }
        _pendingWhitespace = null; // new whitespace replaces what was there
        var spaces = _level * Indentation;
        if (_line > 0)
        {
            spaces -= _column;
            if (spaces <= 0)
            {
                return; // there's already enough white space, don't add more
            }
        }
        _emitter.Characters(IndentWhitespace.Of(_line == 0 ? (doubleSpace ? 2 : 1) : 0, spaces),
            Loc.None, ReceiverOption.NoSpecialChars);
        _sameline = false;
    }

    private void FlushPendingWhitespace()
    {
        if (_pendingWhitespace is { } ws)
        {
            NextReceiver.Characters(ws.Chars, ws.Location, ws.Properties);
            _pendingWhitespace = null;
        }
    }

    /// <summary>Writes a final newline (if the output may have one), then ends the document.</summary>
    public override void EndDocument()
    {
        if (_afterEndTag && !_emitter.IsAborted)
        {
            _emitter.Characters(StringConstants.Newline, Loc.None, ReceiverOption.None);
        }
        base.EndDocument();
    }

    /// <summary>The spaces per level of indentation: 3.</summary>
    protected virtual int Indentation => 3;

    /// <summary>Whether to put a blank line before an element: no.</summary>
    /// <param name="name">The element's name.</param>
    protected virtual bool IsDoubleSpaced(INodeName name) => false;

    /// <summary>The length of line beyond which attributes go on lines of their own: 80.</summary>
    protected virtual int LineLength => 80;
}
