// Ported from net/sf/saxon/query/AnnotationList.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;
using Saxon.Om;
using Saxon.Trans;

namespace Saxon.Query;

/// <summary>The annotations on a declaration or inline function, in order.</summary>
public sealed class AnnotationList : IReadOnlyList<Annotation>
{
    private readonly List<Annotation> _list;

    /// <summary>No annotations.</summary>
    public static readonly AnnotationList Empty = new([]);

    /// <summary>A list of annotations.</summary>
    /// <param name="list">The annotations, which the list keeps.</param>
    public AnnotationList(List<Annotation> list) => _list = list ?? throw new ArgumentNullException(nameof(list));

    /// <summary>The configuration, which finds the handlers that check annotations.</summary>
    public Configuration? Configuration { get; private set; }

    /// <summary>A list of one annotation.</summary>
    /// <param name="ann">The annotation.</param>
    /// <param name="config">The configuration.</param>
    public static AnnotationList Singleton(Annotation ann, Configuration config) =>
        new AnnotationList([ann]).WithConfiguration(config);

    /// <summary>Sets the configuration, returning this list.</summary>
    /// <param name="config">The configuration.</param>
    public AnnotationList WithConfiguration(Configuration? config)
    {
        Configuration = config;
        return this;
    }

    /// <summary>
    /// Checks the annotations with the handler for each namespace: <c>%private</c> twice, for
    /// example, is an error.
    /// </summary>
    /// <param name="config">The configuration.</param>
    /// <param name="where">
    /// Where the annotations are: "DF" on a function declaration, "DV" on a variable
    /// declaration, "IF" on an inline function, "FT" on a function test.
    /// </param>
    /// <exception cref="XPathException">The annotations aren't allowed together, or here.</exception>
    public void Check(Configuration config, string where)
    {
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        foreach (var entry in GroupByNamespace())
        {
            var handler = config.GetFunctionAnnotationHandler(entry.Key);
            handler?.Check(new AnnotationList(entry.Value).WithConfiguration(config), where);
        }
    }

    // The Java groups into a HashMap, so the namespaces are checked in hash order; which one is
    // checked first only matters when two namespaces both have errors, and only the XQuery
    // namespace has a handler.
    private Dictionary<NamespaceUri, List<Annotation>> GroupByNamespace()
    {
        var result = new Dictionary<NamespaceUri, List<Annotation>>();
        foreach (var ann in _list)
        {
            var ns = ann.AnnotationQName.NamespaceUri;
            if (!result.TryGetValue(ns, out var list))
            {
                list = [];
                result[ns] = list;
            }
            list.Add(ann);
        }
        return result;
    }

    /// <summary>The annotations in one namespace.</summary>
    /// <param name="ns">The namespace.</param>
    public AnnotationList FilterByNamespace(NamespaceUri ns)
    {
        var @out = new List<Annotation>();
        foreach (var ann in _list)
        {
            if (ann.AnnotationQName.HasUri(ns))
            {
                @out.Add(ann);
            }
        }
        return new AnnotationList(@out).WithConfiguration(Configuration);
    }

    /// <inheritdoc/>
    public IEnumerator<Annotation> GetEnumerator() => _list.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Whether there are no annotations.</summary>
    public bool IsEmpty => _list.Count == 0;

    /// <inheritdoc/>
    public int Count => _list.Count;

    /// <inheritdoc/>
    public Annotation this[int index] => _list[index];

    /// <summary>Whether there is an annotation with a given name.</summary>
    /// <param name="name">The name.</param>
    public bool Includes(StructuredQName name)
    {
        foreach (var a in _list)
        {
            if (a.AnnotationQName.Equals(name))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Whether there is an annotation with a given local name, in any namespace.</summary>
    /// <param name="localName">The local name.</param>
    public bool Includes(string localName)
    {
        foreach (var a in _list)
        {
            if (a.AnnotationQName.LocalPart == localName)
            {
                return true;
            }
        }
        return false;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is AnnotationList other && ListEquals(_list, other._list);

    // The Java's List.equals: treat the annotation list as ordered.
    private static bool ListEquals(List<Annotation> a, List<Annotation> b)
    {
        if (a.Count != b.Count)
        {
            return false;
        }
        for (var i = 0; i < a.Count; i++)
        {
            if (!Equals(a[i], b[i]))
            {
                return false;
            }
        }
        return true;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var h = 1;
        foreach (var a in _list)
        {
            h = (31 * h) + a.GetHashCode();
        }
        return h;
    }
}
