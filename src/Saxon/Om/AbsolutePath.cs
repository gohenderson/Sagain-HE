// Ported from net/sf/saxon/om/AbsolutePath.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Tree.Util;
using Sagain.Type;

namespace Sagain.Om;

/// <summary>
/// The path from the root of a tree to a node, kept as a list of steps, for messages (such as
/// where a validation error happened). (Java <c>AbsolutePath</c>.)
/// </summary>
internal class AbsolutePath : IEquatable<AbsolutePath>
{
    private readonly List<PathElement> _path;

    /// <summary>A path of the given steps, from the root down.</summary>
    /// <param name="path">The steps.</param>
    public AbsolutePath(IEnumerable<PathElement> path)
    {
        _path = new List<PathElement>(path ?? throw new ArgumentNullException(nameof(path)));
    }

    /// <summary>
    /// Adds an attribute step at the end, replacing the last step if it's an attribute.
    /// </summary>
    /// <param name="attributeName">The attribute's name.</param>
    public void AppendAttributeName(INodeName attributeName)
    {
        if (_path.Count > 0 && _path[_path.Count - 1].NodeKind == SaxonType.Attribute)
        {
            _path.RemoveAt(_path.Count - 1);
        }
        _path.Add(new PathElement(SaxonType.Attribute, attributeName, 1));
    }

    /// <summary>The path to <paramref name="node"/>, numbering each step among its like-named siblings.</summary>
    /// <param name="node">The node.</param>
    public static AbsolutePath PathToNode(INodeInfo? node)
    {
        var list = new List<PathElement>();
        while (node is not null && node.NodeKind != SaxonType.Document)
        {
            list.Add(new PathElement(node.NodeKind, NameOfNode.MakeName(node), Navigator.GetNumberSimple(node)));
            node = (INodeInfo?)node.Parent;
        }
        list.Reverse();
        return new AbsolutePath(list);
    }

    /// <summary>The path with names written with their prefixes: <c>/a/p:b[2]/@c</c>.</summary>
    public string GetPathUsingPrefixes() => Build('p');

    /// <summary>The path with names written as EQNames: <c>/Q{}a[1]/Q{uri}b[2]/@c</c>.</summary>
    public string GetPathUsingUris() => Build('u');

    /// <summary>The path with names written as EQNames with shortened URIs.</summary>
    public string GetPathUsingAbbreviatedUris() => Build('s');

    private string Build(char option)
    {
        var fsb = new StringBuilder(256);
        foreach (var pe in _path)
        {
            fsb.Append('/');
            pe.AddToString(fsb, option);
        }
        return fsb.ToString();
    }

    /// <summary>The path with names as EQNames (<see cref="GetPathUsingUris"/>).</summary>
    public override string ToString() => GetPathUsingUris();

    /// <summary>Whether <paramref name="obj"/> is a path that's written the same way.</summary>
    public override bool Equals(object? obj) => Equals(obj as AbsolutePath);

    /// <summary>Whether <paramref name="other"/> is a path that's written the same way.</summary>
    public bool Equals(AbsolutePath? other) => other is not null && other.ToString() == ToString();

    /// <summary>A hash code of the path as written.</summary>
    public override int GetHashCode() => Str.StringTool.JavaHashCode(ToString());

    /// <summary>The system identifier of the document, if known.</summary>
    public string? SystemId { get; set; }

    /// <summary>The steps, from the root down. (Java <c>getPathElements()</c>, which returns the list itself.)</summary>
    public IReadOnlyList<PathElement> PathElements => _path;
}
