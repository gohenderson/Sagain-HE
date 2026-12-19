// Ported from net/sf/saxon/serialize/SerializationParamsHandler.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using Sagain.Api;
using Sagain.Expr.Instruct;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Serialize;

/// <summary>
/// Reads serialization parameters from an <c>output:serialization-parameters</c> element (the
/// second argument of <c>fn:serialize</c>, or a parameter document).
/// </summary>
internal class SerializationParamsHandler
{
    /// <summary>The namespace of the elements.</summary>
    public static readonly NamespaceUri Namespace = NamespaceUri.Output;

    private OutputProperties? _properties;

    /// <summary>A handler that starts with no parameters.</summary>
    public SerializationParamsHandler()
    {
    }

    /// <summary>A handler that adds to some parameters.</summary>
    /// <param name="props">The parameters.</param>
    public SerializationParamsHandler(OutputProperties props)
    {
        _properties = props;
    }

    /// <summary>The location to give errors, or null.</summary>
    public ILocation? Locator { get; set; }

    /// <summary>The character map from use-character-maps, or null.</summary>
    public CharacterMap? CharacterMap { get; private set; }

    /// <summary>Reads the parameters from an element, or the element of a document.</summary>
    /// <param name="node">The element, or its document.</param>
    /// <exception cref="XPathException">The element or a parameter isn't valid (SEPM0017, SEPM0019, SEPM0016).</exception>
    public void SetSerializationParams(INodeInfo node)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        _properties ??= new OutputProperties();
        if (node.NodeKind == SaxonType.Document)
        {
            node = Navigator.GetOutermostElement(node.TreeInfo)
                ?? throw new XPathException("Serialization params: node must be a document or element node");
        }
        if (node.NodeKind != SaxonType.Element)
        {
            throw new XPathException("Serialization params: node must be a document or element node");
        }
        if (node.LocalPart != "serialization-parameters")
        {
            throw new XPathException("Serialization params: element name must be 'serialization-parameters'");
        }
        if (!node.NamespaceUri.Equals(Namespace))
        {
            throw new XPathException("Serialization params: element namespace must be " + Namespace);
        }
        RestrictAttributes(node);
        var nodeNames = new HashSet<INodeName>();
        var kids = node.IterateChildAxis(NodeKindType.Element);
        for (var child = (INodeInfo?)kids.Next(); child is not null; child = (INodeInfo?)kids.Next())
        {
            if (!nodeNames.Add(NameOfNode.MakeName(child)))
            {
                throw new XPathException("Duplicated serialization parameter " + child.DisplayName, "SEPM0019");
            }
            var lname = child.LocalPart;
            var uri = child.NamespaceUri;
            if (uri.IsEmpty)
            {
                throw new XPathException("Serialization parameter " + lname + " is in no namespace", "SEPM0017");
            }
            if (NamespaceUri.Output.Equals(uri))
            {
                uri = NamespaceUri.Null;
            }
            if (uri.IsEmpty && lname == "use-character-maps")
            {
                RestrictAttributes(child);
                var gKids = child.IterateChildAxis(NodeKindType.Element);
                var map = new Dictionary<int, string>();
                for (var gChild = (INodeInfo?)gKids.Next(); gChild is not null; gChild = (INodeInfo?)gKids.Next())
                {
                    RestrictAttributes(gChild, "character", "map-string");
                    if (!(gChild.NamespaceUri.Equals(Namespace) && gChild.LocalPart == "character-map")
                        && (gChild.NamespaceUri.Equals(Namespace) || gChild.NamespaceUri.IsEmpty))
                    {
                        throw new XPathException("Invalid child of use-character-maps: " + gChild.DisplayName, "SEPM0017");
                    }
                    var ch = GetAttribute(gChild, "character");
                    var str = GetAttribute(gChild, "map-string");
                    var chValue = new StringValue(ch);
                    if (chValue.StringLength != 1)
                    {
                        throw new XPathException("In the serialization parameters, the value of @character in the character map " +
                            "must be a single Unicode character", "SEPM0017");
                    }
                    var code = chValue.Content.CodePointAt(0);
                    if (map.ContainsKey(code))
                    {
                        throw new XPathException("In the serialization parameters, the character map contains two entries for the character \\u" +
                            (65536 + code).ToString("x", CultureInfo.InvariantCulture).Substring(1), "SEPM0018");
                    }
                    map[code] = str;
                }
                CharacterMap = new CharacterMap(NameOfNode.MakeName(node).StructuredQName, map);
            }
            else
            {
                RestrictAttributes(child, "value");
                var value = GetAttribute(child, "value");
                try
                {
                    ResultDocument.SetSerializationProperty(_properties, uri, lname, value,
                        child.AllNamespaces, false, node.Configuration);
                }
                catch (XPathException err)
                {
                    if (!err.HasErrorCode("XQST0109", "SEPM0016"))
                    {
                        throw;
                    }
                    if (uri.IsEmpty)
                    {
                        err.SetErrorCode("SEPM0017");
                        err.MaybeSetLocation(Locator);
                        throw;
                    }
                }
            }
        }
    }

    // An attribute in no namespace must be one of those allowed.
    private static void RestrictAttributes(INodeInfo element, params string[] allowedNames)
    {
        foreach (var att in element.Attributes())
        {
            var name = att.NodeName;
            if (name.HasUri(NamespaceUri.Null) && Array.IndexOf(allowedNames, name.LocalPart) < 0)
            {
                throw new XPathException("In serialization parameters, attribute @" + name.LocalPart +
                    " must not appear on element " + element.DisplayName, "SEPM0017");
            }
        }
    }

    private static string GetAttribute(INodeInfo element, string localName) =>
        element.GetAttributeValue(NamespaceUri.Null, localName)
            ?? throw new XPathException("In serialization parameters, attribute @" + localName +
                " is missing on element " + element.DisplayName);

    /// <summary>The parameters read, with the character map (if any) as the map named charMap.</summary>
    public SerializationProperties GetSerializationProperties()
    {
        _properties ??= new OutputProperties();
        var index = new CharacterMapIndex();
        if (CharacterMap is not null)
        {
            index.PutCharacterMap(NamespaceUri.Null.QName("charMap"), CharacterMap);
            _properties.SetProperty(SaxonOutputKeys.UseCharacterMaps, "charMap");
        }
        return new SerializationProperties(_properties, index);
    }
}
