// Ported from net/sf/saxon/om/NamespaceMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;
using System.Text;

namespace Saxon.Om;

/// <summary>
/// An immutable map from namespace prefixes to namespace URIs: the namespaces in scope on an
/// element, for example.
/// </summary>
/// <remarks>
/// <para>
/// A namespace map never holds a binding for the XML namespace, though some members act as if
/// it did (<see cref="GetNamespaceUri"/> answers for "xml" even when the map is empty). It may
/// or may not bind the default namespace (the prefix ""). Apart from a
/// <see cref="NamespaceDeltaMap"/>, it never holds an undeclaration (a prefix bound to
/// <see cref="NamespaceUri.Null"/>).
/// </para>
/// <para>
/// The prefixes are kept sorted by UTF-16 code unit (Java's <c>String.compareTo</c>), so
/// lookups are binary searches and enumeration is in that order.
/// </para>
/// </remarks>
public class NamespaceMap : INamespaceBindingSet, INamespaceResolver, IEquatable<NamespaceMap>
{
    // Always sorted by ordinal comparison, for binary search; uris[i] is bound to prefixes[i].
    private protected string[] _prefixes;
    private protected NamespaceUri[] _uris;

    /// <summary>The map with no bindings. (Java <c>emptyMap()</c>.)</summary>
    public static NamespaceMap Empty { get; } = new();

    /// <summary>
    /// The namespaces XQuery 4.0 declares in advance: array, err, fn, local, map, math, output,
    /// saxon, xq, xs and xsi. (Java <c>STANDARD_QUERY_NAMESPACES</c>.)
    /// </summary>
    public static NamespaceMap StandardQueryNamespaces { get; } = new()
    {
        // In order of prefix.
        _prefixes = ["array", "err", "fn", "local", "map", "math", "output", "saxon", "xq", "xs", "xsi"],
        _uris =
        [
            NamespaceUri.ArrayFunctions,
            NamespaceUri.Err,
            NamespaceUri.Fn,
            NamespaceUri.Local,
            NamespaceUri.MapFunctions,
            NamespaceUri.Math,
            NamespaceUri.Output,
            NamespaceUri.Saxon,
            NamespaceUri.Xquery,
            NamespaceUri.Schema,
            NamespaceUri.SchemaInstance,
        ],
    };

    /// <summary>
    /// A map holding one binding; the empty map if it's the binding of "xml" to the XML
    /// namespace.
    /// </summary>
    /// <exception cref="ArgumentException">"xml" is bound to another namespace, or another prefix to the XML namespace.</exception>
    public static NamespaceMap Of(string prefix, NamespaceUri uri)
    {
        if (IsPointlessMapping(prefix, uri))
        {
            return Empty;
        }
        return new NamespaceMap { _prefixes = [prefix], _uris = [uri] };
    }

    /// <summary>An empty map, for subclasses.</summary>
    protected NamespaceMap()
    {
        _prefixes = [];
        _uris = [];
    }

    /// <summary>
    /// An empty map of this map's own kind, which <see cref="Put"/>, <see cref="Remove"/> and the
    /// like fill in.
    /// </summary>
    protected virtual NamespaceMap MakeNamespaceMap() => new();

    /// <summary>
    /// A map from a list of bindings. If a prefix is bound more than once, the last binding wins.
    /// A binding of "xml" to the XML namespace is left out.
    /// </summary>
    /// <exception cref="ArgumentException">"xml" is bound to another namespace, or another prefix to the XML namespace.</exception>
    public NamespaceMap(IEnumerable<NamespaceBinding> bindings)
    {
        if (bindings is null)
        {
            throw new ArgumentNullException(nameof(bindings));
        }
        var bindingArray = new List<NamespaceBinding>(bindings).ToArray();
        // A stable sort, as Java's Arrays.sort of objects is, so the last binding of a prefix stays last.
        bindingArray = Functions.SortBy.StableSort(bindingArray, (a, b) => string.CompareOrdinal(a.Prefix, b.Prefix));
        var prefixes = new List<string>(bindingArray.Length);
        var uris = new List<NamespaceUri>(bindingArray.Length);
        foreach (var binding in bindingArray)
        {
            var prefix = binding.Prefix;
            var uri = binding.NamespaceUri;
            if (prefix == "xml")
            {
                if (uri != NamespaceUri.Xml)
                {
                    throw new ArgumentException("Binds xml prefix to the wrong namespace");
                }
                continue;
            }
            if (uri == NamespaceUri.Xml)
            {
                throw new ArgumentException("Binds xml namespace to the wrong prefix");
            }
            if (prefixes.Count > 0 && prefixes[prefixes.Count - 1] == prefix)
            {
                uris[uris.Count - 1] = uri;
            }
            else
            {
                prefixes.Add(prefix);
                uris.Add(uri);
            }
        }
        _prefixes = [.. prefixes];
        _uris = [.. uris];
    }

    /// <summary>
    /// A map with everything a namespace resolver knows: the resolver itself if it's a
    /// <see cref="NamespaceMap"/>.
    /// </summary>
    public static NamespaceMap FromNamespaceResolver(INamespaceResolver resolver)
    {
        if (resolver is null)
        {
            throw new ArgumentNullException(nameof(resolver));
        }
        if (resolver is NamespaceMap map)
        {
            return map;
        }
        var bindings = new List<NamespaceBinding>();
        foreach (var prefix in resolver.Prefixes())
        {
            var uri = resolver.GetUriForPrefix(prefix, true)!;
            bindings.Add(new NamespaceBinding(prefix, uri));
        }
        return new NamespaceMap(bindings);
    }

    /// <summary>Whether the map can hold undeclarations: false, except for a <see cref="NamespaceDeltaMap"/>.</summary>
    public virtual bool AllowsNamespaceUndeclarations => false;

    /// <summary>The number of bindings (not counting the XML namespace). (Java <c>size()</c>.)</summary>
    public int Count => _prefixes.Length;

    /// <summary>Whether the map has no bindings.</summary>
    public bool IsEmpty => _prefixes.Length == 0;

    /// <summary>
    /// The URI bound to a prefix ("" for the default namespace), or null if there is none, even
    /// for "". "xml" always gives the XML namespace.
    /// </summary>
    public NamespaceUri? GetNamespaceUri(string prefix)
    {
        if (prefix == "xml")
        {
            return NamespaceUri.Xml;
        }
        var position = Array.BinarySearch(_prefixes, prefix, StringComparer.Ordinal);
        return position >= 0 ? _uris[position] : null;
    }

    /// <summary>The URI bound to "", or <see cref="NamespaceUri.Null"/> if there is none.</summary>
    public NamespaceUri DefaultNamespace =>
        // If "" is there, it sorts first.
        _prefixes.Length > 0 && _prefixes[0].Length == 0 ? _uris[0] : NamespaceUri.Null;

    /// <summary>
    /// A map with a binding added or replaced; binding to <see cref="NamespaceUri.Null"/> (or
    /// null) removes an existing binding. Binding "xml" to the XML namespace changes nothing.
    /// </summary>
    /// <returns>A new map, or this one if nothing changed.</returns>
    /// <exception cref="ArgumentException">"xml" is bound to another namespace, or another prefix to the XML namespace.</exception>
    public NamespaceMap Put(string prefix, NamespaceUri? uri)
    {
        uri ??= NamespaceUri.Null;
        if (IsPointlessMapping(prefix, uri))
        {
            return this;
        }
        var position = Array.BinarySearch(_prefixes, prefix, StringComparer.Ordinal);
        if (position >= 0)
        {
            if (_uris[position] == uri)
            {
                return this;
            }
            var n2 = MakeNamespaceMap();
            if (uri == NamespaceUri.Null)
            {
                // Delete the binding.
                if (_prefixes.Length > 1)
                {
                    n2._prefixes = Without(_prefixes, position);
                    n2._uris = Without(_uris, position);
                }
                return n2;
            }
            // Replace the binding.
            n2._prefixes = (string[])_prefixes.Clone();
            n2._uris = (NamespaceUri[])_uris.Clone();
            n2._uris[position] = uri;
            return n2;
        }
        return PutNoExistingEntry(position, prefix, uri);
    }

    private NamespaceMap PutNoExistingEntry(int position, string prefix, NamespaceUri uri)
    {
        var n2 = MakeNamespaceMap();
        if (_prefixes.Length == 0)
        {
            n2._prefixes = [prefix];
            n2._uris = [uri];
            return n2;
        }
        var insertionPoint = ~position;
        var p2 = new string[_prefixes.Length + 1];
        var u2 = new NamespaceUri[_uris.Length + 1];
        Array.Copy(_prefixes, 0, p2, 0, insertionPoint);
        Array.Copy(_uris, 0, u2, 0, insertionPoint);
        p2[insertionPoint] = prefix;
        u2[insertionPoint] = uri;
        Array.Copy(_prefixes, insertionPoint, p2, insertionPoint + 1, _prefixes.Length - insertionPoint);
        Array.Copy(_uris, insertionPoint, u2, insertionPoint + 1, _prefixes.Length - insertionPoint);
        n2._prefixes = p2;
        n2._uris = u2;
        return n2;
    }

    private static T[] Without<T>(T[] array, int position)
    {
        var result = new T[array.Length - 1];
        Array.Copy(array, 0, result, 0, position);
        Array.Copy(array, position + 1, result, position, array.Length - position - 1);
        return result;
    }

    private static bool IsPointlessMapping(string prefix, NamespaceUri uri)
    {
        if (prefix is null)
        {
            throw new ArgumentNullException(nameof(prefix));
        }
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri));
        }
        if (prefix == "xml")
        {
            if (uri != NamespaceUri.Xml)
            {
                throw new ArgumentException("Invalid URI for xml prefix");
            }
            return true;
        }
        if (uri == NamespaceUri.Xml)
        {
            throw new ArgumentException("Invalid prefix for XML namespace");
        }
        return false;
    }

    /// <summary>
    /// A map with a binding added, or removed if the URI is <see cref="NamespaceUri.Null"/>.
    /// </summary>
    /// <returns>A new map, or this one if nothing changed.</returns>
    public NamespaceMap Bind(string prefix, NamespaceUri uri) =>
        uri == NamespaceUri.Null ? Remove(prefix) : Put(prefix, uri);

    /// <summary>A map without the binding of a prefix: a new map, or this one if the prefix isn't bound.</summary>
    public NamespaceMap Remove(string prefix)
    {
        var position = Array.BinarySearch(_prefixes, prefix, StringComparer.Ordinal);
        if (position < 0)
        {
            return this;
        }
        var n2 = MakeNamespaceMap();
        n2._prefixes = Without(_prefixes, position);
        n2._uris = Without(_uris, position);
        return n2;
    }

    /// <summary>
    /// The bindings of this map and another together; where both bind a prefix, the other's
    /// binding wins. Returns this map or the other where one of them already is the result.
    /// </summary>
    public NamespaceMap PutAll(NamespaceMap delta)
    {
        if (delta is null)
        {
            throw new ArgumentNullException(nameof(delta));
        }
        if (Equals(delta))
        {
            return this;
        }
        if (IsEmpty)
        {
            return delta;
        }
        if (delta.IsEmpty)
        {
            return this;
        }
        return MergePutAll(delta);
    }

    private NamespaceMap MergePutAll(NamespaceMap delta)
    {
        // A merge of two sorted arrays. Where one of the maps is already the result, it's
        // returned instead of a new one.
        var p1 = _prefixes;
        var u1 = _uris;
        var p2 = delta._prefixes;
        var u2 = delta._uris;
        var sameAsMap1 = true;
        var sameAsMap2 = true;
        var lengthSum = p1.Length + p2.Length;
        var p3 = new string[lengthSum];
        var u3 = new NamespaceUri[lengthSum];
        var i1 = 0;
        var i2 = 0;
        var writePos = 0;
        while (true)
        {
            var c = string.CompareOrdinal(p1[i1], p2[i2]);
            if (c < 0)
            {
                p3[writePos] = p1[i1];
                u3[writePos++] = u1[i1];
                sameAsMap2 = false;
                if (++i1 >= p1.Length)
                {
                    break;
                }
            }
            else if (c > 0)
            {
                p3[writePos] = p2[i2];
                u3[writePos++] = u2[i2];
                sameAsMap1 = false;
                if (++i2 >= p2.Length)
                {
                    break;
                }
            }
            else
            {
                p3[writePos] = p2[i2];
                u3[writePos++] = u2[i2];
                if (u1[i1] != u2[i2])
                {
                    sameAsMap1 = false;
                }
                i1++;
                i2++;
                if (i1 >= p1.Length || i2 >= p2.Length)
                {
                    break;
                }
            }
        }
        while (i1 < p1.Length)
        {
            p3[writePos] = p1[i1];
            u3[writePos++] = u1[i1];
            sameAsMap2 = false;
            i1++;
        }
        while (i2 < p2.Length)
        {
            p3[writePos] = p2[i2];
            u3[writePos++] = u2[i2];
            sameAsMap1 = false;
            i2++;
        }
        if (sameAsMap1)
        {
            return this;
        }
        if (sameAsMap2)
        {
            return delta;
        }
        // Always a plain NamespaceMap, as in the Java.
        if (writePos != lengthSum)
        {
            Array.Resize(ref p3, writePos);
            Array.Resize(ref u3, writePos);
        }
        return new NamespaceMap { _prefixes = p3, _uris = u3 };
    }

    /// <summary>
    /// This map with a set of bindings added: as <see cref="PutAll"/> for a namespace map,
    /// otherwise by <see cref="Put"/> for each binding in turn.
    /// </summary>
    public NamespaceMap AddAll(INamespaceBindingSet namespaces)
    {
        if (namespaces is null)
        {
            throw new ArgumentNullException(nameof(namespaces));
        }
        if (namespaces is NamespaceMap map)
        {
            return PutAll(map);
        }
        var result = this;
        foreach (var nb in namespaces)
        {
            result = result.Put(nb.Prefix, nb.NamespaceUri);
        }
        return result;
    }

    /// <summary>
    /// This map with the declarations in a delta map added, and its undeclarations (prefixes bound
    /// to <see cref="NamespaceUri.Null"/>) removed. Always a plain <see cref="NamespaceMap"/> when
    /// it isn't this map.
    /// </summary>
    public NamespaceMap ApplyDifferences(NamespaceDeltaMap delta)
    {
        if (delta is null)
        {
            throw new ArgumentNullException(nameof(delta));
        }
        if (delta.IsEmpty)
        {
            return this;
        }
        // If every binding in the delta is already here, nothing changes.
        var foundDifferences = false;
        foreach (var prefix in delta._prefixes)
        {
            if (delta.GetNamespaceUri(prefix) != GetNamespaceUri(prefix))
            {
                foundDifferences = true;
                break;
            }
        }
        if (!foundDifferences)
        {
            return this;
        }
        var p1 = _prefixes;
        var u1 = _uris;
        var p2 = delta._prefixes;
        var u2 = delta._uris;
        var prefixList = new List<string>(p1.Length + p2.Length);
        var uriList = new List<NamespaceUri>(p1.Length + p2.Length);
        var i1 = 0;
        var i2 = 0;
        while (i1 < p1.Length && i2 < p2.Length)
        {
            var c = string.CompareOrdinal(p1[i1], p2[i2]);
            if (c < 0)
            {
                prefixList.Add(p1[i1]);
                uriList.Add(u1[i1]);
                i1++;
            }
            else if (c > 0)
            {
                if (u2[i2] != NamespaceUri.Null)
                {
                    prefixList.Add(p2[i2]);
                    uriList.Add(u2[i2]);
                }
                i2++;
            }
            else
            {
                // The same prefix: the delta's URI wins, unless it's an undeclaration, which
                // drops both (Saxon bug 6866).
                if (u2[i2] != NamespaceUri.Null)
                {
                    prefixList.Add(p2[i2]);
                    uriList.Add(u2[i2]);
                }
                i1++;
                i2++;
            }
        }
        while (i1 < p1.Length)
        {
            prefixList.Add(p1[i1]);
            uriList.Add(u1[i1]);
            i1++;
        }
        while (i2 < p2.Length)
        {
            if (u2[i2] != NamespaceUri.Null)
            {
                prefixList.Add(p2[i2]);
                uriList.Add(u2[i2]);
            }
            i2++;
        }
        return new NamespaceMap { _prefixes = [.. prefixList], _uris = [.. uriList] };
    }

    /// <summary>The bindings, in order of prefix.</summary>
    public IEnumerator<NamespaceBinding> GetEnumerator()
    {
        for (var i = 0; i < _prefixes.Length; i++)
        {
            yield return new NamespaceBinding(_prefixes[i], _uris[i]);
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>The bindings as a new array, in order of prefix.</summary>
    public NamespaceBinding[] GetNamespaceBindings()
    {
        var result = new NamespaceBinding[_prefixes.Length];
        for (var i = 0; i < _prefixes.Length; i++)
        {
            result[i] = new NamespaceBinding(_prefixes[i], _uris[i]);
        }
        return result;
    }

    /// <summary>
    /// The declarations and undeclarations that turn another map (typically a parent element's)
    /// into this one.
    /// </summary>
    /// <param name="other">The map to compare with.</param>
    /// <param name="addUndeclarations">If true, a prefix bound in <paramref name="other"/> but not
    /// here gives an undeclaration (the prefix bound to <see cref="NamespaceUri.Null"/>); if false,
    /// only the default namespace does.</param>
    public NamespaceBinding[] GetDifferences(NamespaceMap other, bool addUndeclarations)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        var result = new List<NamespaceBinding>();
        int i = 0, j = 0;
        while (true)
        {
            if (i < _prefixes.Length && j < other._prefixes.Length)
            {
                var c = string.CompareOrdinal(_prefixes[i], other._prefixes[j]);
                if (c < 0)
                {
                    // Bound here, not in the other.
                    result.Add(new NamespaceBinding(_prefixes[i], _uris[i]));
                    i++;
                }
                else if (c == 0)
                {
                    // Bound in both: needed only if the URIs differ.
                    if (_uris[i] != other._uris[j])
                    {
                        result.Add(new NamespaceBinding(_prefixes[i], _uris[i]));
                    }
                    i++;
                    j++;
                }
                else
                {
                    // Bound in the other, not here.
                    if (addUndeclarations || other._prefixes[j].Length == 0)
                    {
                        result.Add(new NamespaceBinding(other._prefixes[j], NamespaceUri.Null));
                    }
                    j++;
                }
            }
            else if (i < _prefixes.Length)
            {
                result.Add(new NamespaceBinding(_prefixes[i], _uris[i]));
                i++;
            }
            else if (j < other._prefixes.Length)
            {
                // As in the Java, the default namespace isn't undeclared here unless addUndeclarations is set.
                if (addUndeclarations)
                {
                    result.Add(new NamespaceBinding(other._prefixes[j], NamespaceUri.Null));
                }
                j++;
            }
            else
            {
                return [.. result];
            }
        }
    }

    /// <summary>
    /// The URI bound to a prefix, or null if it isn't bound. "xml" gives the XML namespace; ""
    /// gives the default namespace if <paramref name="useDefault"/> is true, otherwise
    /// <see cref="NamespaceUri.Null"/>.
    /// </summary>
    public NamespaceUri? GetUriForPrefix(string prefix, bool useDefault)
    {
        if (prefix == "xml")
        {
            return NamespaceUri.Xml;
        }
        if (prefix is not null && prefix.Length == 0)
        {
            return useDefault ? DefaultNamespace : NamespaceUri.Null;
        }
        return GetNamespaceUri(prefix!);
    }

    /// <summary>The prefixes, in order, then "xml". (Java <c>iteratePrefixes()</c>.)</summary>
    public IEnumerable<string> Prefixes()
    {
        foreach (var prefix in _prefixes)
        {
            yield return prefix;
        }
        yield return "xml";
    }

    /// <summary>The prefixes, in order, without "xml". (Java <c>getPrefixArray()</c>.)</summary>
    public ReadOnlySpan<string> PrefixArray => _prefixes;

    /// <summary>The URIs, in the order of <see cref="PrefixArray"/>. (Java <c>getURIsAsArray()</c>.)</summary>
    public ReadOnlySpan<NamespaceUri> UriArray => _uris;

    /// <summary><c>prefix=uri </c> for each binding.</summary>
    public override string ToString()
    {
        var sb = new StringBuilder();
        foreach (var nb in this)
        {
            sb.Append(nb.Prefix).Append('=').Append(nb.NamespaceUri).Append(' ');
        }
        return sb.ToString();
    }

    /// <summary>This map without any undeclarations: this map itself if it has none.</summary>
    public NamespaceMap WithoutUndeclarations()
    {
        if (!Array.Exists(_uris, uri => uri.IsEmpty))
        {
            return this;
        }
        var m2 = this;
        foreach (var binding in GetNamespaceBindings())
        {
            if (binding.NamespaceUri.IsEmpty)
            {
                m2 = m2.Remove(binding.Prefix);
            }
        }
        return m2;
    }

    /// <summary>A hash code from the bindings.</summary>
    public override int GetHashCode()
    {
        // Java's Arrays.hashCode of each array.
        var h1 = 1;
        foreach (var p in _prefixes)
        {
            h1 = unchecked((31 * h1) + Str.StringTool.JavaHashCode(p));
        }
        var h2 = 1;
        foreach (var u in _uris)
        {
            h2 = unchecked((31 * h2) + u.GetHashCode());
        }
        return h1 ^ h2;
    }

    /// <summary>Whether another map has the same bindings.</summary>
    public override bool Equals(object? obj) => Equals(obj as NamespaceMap);

    /// <summary>Whether another map has the same bindings (of either kind of map).</summary>
    public bool Equals(NamespaceMap? other) =>
        ReferenceEquals(this, other)
        || (other is not null && ArraysEqual(_prefixes, other._prefixes) && ArraysEqual(_uris, other._uris));

    // The Java's Arrays.equals: the same length, and equal elements at each position.
    private static bool ArraysEqual<T>(T[] a, T[] b)
    {
        if (a.Length != b.Length)
        {
            return false;
        }
        for (var i = 0; i < a.Length; i++)
        {
            if (!Equals(a[i], b[i]))
            {
                return false;
            }
        }
        return true;
    }
}
