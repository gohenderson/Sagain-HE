// Ported from net/sf/saxon/om/NamePool.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections.Concurrent;

namespace Saxon.Om;

/// <summary>
/// A collection of expanded names (namespace URI and local part), each with a unique 20-bit
/// fingerprint from which the URI and local part can be found again.
/// </summary>
/// <remarks>
/// <para>
/// Fingerprints 0 to 1023 are reserved for the well-known names in <see cref="StandardNames"/>
/// (mostly in the XSLT and XML Schema namespaces); -1 means "not known" or "not applicable".
/// Some parts of Saxon (the tiny tree) put a prefix code in the top bits of a 32-bit "name
/// code"; the name pool itself no longer deals with prefixes.
/// </para>
/// <para>
/// As in the Java (since 13.0), names map to fingerprints through a concurrent dictionary and
/// fingerprints to names through an array; allocation is serialized with a lock (Java
/// <c>synchronized</c>), lookups aren't.
/// </para>
/// </remarks>
public sealed class NamePool
{
    /// <summary>
    /// The mask that takes the fingerprint (low 20 bits) from a name code. Note that the "null"
    /// name code -1 doesn't give the "null" fingerprint -1 under this mask. (Java <c>FP_MASK</c>.)
    /// </summary>
    public const int FpMask = 0xfffff;

    /// <summary>
    /// A mask that is zero for the fingerprints of well-known names (0 to 1023) and non-zero for
    /// all others. (Java <c>USER_DEFINED_MASK</c>.)
    /// </summary>
    public const int UserDefinedMask = 0xffc00;

    // The largest fingerprint.
    private const int MaxFingerprint = FpMask;

    // The first fingerprint allocated to a name that isn't well known.
    private const int Offset = 1024;

    private readonly ConcurrentDictionary<StructuredQName, int> _qNameToInteger = new(Environment.ProcessorCount, 1024);

    private volatile StructuredQName?[] _integerToQName = new StructuredQName?[1024];

    private readonly AtomicCounter _unique = new(Offset);

    private readonly ConcurrentDictionary<NamespaceUri, string> _suggestedPrefixes = new();

    private readonly object _allocationLock = new();

    /// <summary>Records a preferred prefix for a namespace URI.</summary>
    public void SuggestPrefix(string prefix, NamespaceUri uri)
    {
        if (prefix is null)
        {
            throw new ArgumentNullException(nameof(prefix));
        }
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri));
        }
        _suggestedPrefixes[uri] = prefix;
    }

    /// <summary>
    /// The name for a name code or fingerprint, with no prefix, or null if the fingerprint
    /// hasn't been allocated.
    /// </summary>
    public StructuredQName? GetUnprefixedQName(int nameCode)
    {
        var fp = nameCode & FpMask;
        if ((fp & UserDefinedMask) == 0)
        {
            return StandardNames.GetUnprefixedQName(fp);
        }
        var index = fp - Offset;
        var localArray = _integerToQName;
        return index >= 0 && index < localArray.Length ? localArray[index] : null;
    }

    /// <summary>
    /// The name for a fingerprint, with no prefix, or null if the fingerprint hasn't been
    /// allocated. (The same as <see cref="GetUnprefixedQName"/>.)
    /// </summary>
    public StructuredQName? GetStructuredQName(int fingerprint) => GetUnprefixedQName(fingerprint);

    /// <summary>
    /// Whether a name code has a prefix code in its top bits (and so, for an attribute, is in a
    /// namespace).
    /// </summary>
    public static bool IsPrefixed(int nameCode) => (nameCode & 0x3ff00000) != 0;

    /// <summary>
    /// A prefix suggested for a namespace URI ("xml" for the XML namespace), or null if none has
    /// been.
    /// </summary>
    public string? SuggestPrefixForUri(NamespaceUri uri)
    {
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri));
        }
        if (uri == NamespaceUri.Xml)
        {
            return "xml";
        }
        return _suggestedPrefixes.TryGetValue(uri, out var prefix) ? prefix : null;
    }

    /// <summary>
    /// The fingerprint of a name, allocating a new one if the name isn't in the pool yet.
    /// </summary>
    /// <exception cref="NamePoolLimitException">The pool is full (2^20 names).</exception>
    public int AllocateFingerprint(NamespaceUri uri, string local)
    {
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri));
        }
        lock (_allocationLock)
        {
            if (NamespaceUri.IsReserved(uri) || uri == NamespaceUri.Saxon)
            {
                var fp = StandardNames.GetFingerprint(uri, local);
                if (fp != -1)
                {
                    return fp;
                }
            }
            var qName = new StructuredQName(string.Empty, uri, local);
            if (_qNameToInteger.TryGetValue(qName, out var existing))
            {
                return existing;
            }
            var nextUnique = _unique.GetAndIncrement();
            if (nextUnique > MaxFingerprint)
            {
                throw new NamePoolLimitException("Too many distinct names in NamePool");
            }
            var next = (int)nextUnique;
            var stored = _qNameToInteger.GetOrAdd(qName, next);
            if (stored == next)
            {
                EnsureCapacity(next - Offset);
                _integerToQName[next - Offset] = qName;
            }
            return stored;
        }
    }

    private void EnsureCapacity(int index)
    {
        var current = _integerToQName;
        if (index >= current.Length)
        {
            var newSize = Math.Min(current.Length * 2, MaxFingerprint);
            var newArray = new StructuredQName?[newSize];
            Array.Copy(current, newArray, current.Length);
            _integerToQName = newArray;
        }
    }

    /// <summary>The namespace URI of a name code or fingerprint (<see cref="NamespaceUri.Null"/> for no namespace).</summary>
    /// <exception cref="ArgumentException">A well-known fingerprint that doesn't exist.</exception>
    /// <exception cref="NullReferenceException">A fingerprint the pool hasn't allocated, as in the Java.</exception>
    public NamespaceUri GetUri(int nameCode)
    {
        var fp = nameCode & FpMask;
        if ((fp & UserDefinedMask) == 0)
        {
            return StandardNames.GetUri(fp);
        }
        return GetUnprefixedQName(fp)!.NamespaceUri;
    }

    /// <summary>The local part of a name code or fingerprint.</summary>
    public string GetLocalName(int nameCode) => GetUnprefixedQName(nameCode)!.LocalPart;

    /// <summary>The name for a name code or fingerprint as a lexical QName (with no prefix, so the local part).</summary>
    public string GetDisplayName(int nameCode) => GetStructuredQName(nameCode)!.DisplayName;

    /// <summary>The name for a name code or fingerprint in Clark notation, <c>{uri}local</c> or <c>local</c>.</summary>
    public string GetClarkName(int nameCode) => GetUnprefixedQName(nameCode)!.ClarkName;

    /// <summary>The name for a name code or fingerprint as an EQName, <c>Q{uri}local</c>.</summary>
    public string GetEQName(int nameCode) => GetUnprefixedQName(nameCode)!.EQName;

    /// <summary>
    /// The fingerprint of a name in Clark notation, <c>{uri}local</c> or <c>local</c>, allocating a
    /// new one if necessary.
    /// </summary>
    /// <exception cref="ArgumentException">The name is malformed.</exception>
    public int AllocateClarkName(string expandedName)
    {
        if (expandedName is null)
        {
            throw new ArgumentNullException(nameof(expandedName));
        }
        NamespaceUri ns;
        string localName;
        if (expandedName[0] == '{')
        {
            var closeBrace = expandedName.IndexOf('}');
            if (closeBrace < 0)
            {
                throw new ArgumentException("No closing '}' in Clark name");
            }
            ns = NamespaceUri.Of(expandedName.Substring(1, closeBrace - 1));
            if (closeBrace == expandedName.Length - 1)
            {
                throw new ArgumentException("Missing local part in Clark name");
            }
            localName = expandedName.Substring(closeBrace + 1);
        }
        else
        {
            ns = NamespaceUri.Null;
            localName = expandedName;
        }
        return AllocateFingerprint(ns, localName);
    }

    /// <summary>
    /// The fingerprint of a name that is already in the pool (or well known), or -1 if it isn't.
    /// Never allocates.
    /// </summary>
    public int GetFingerprint(NamespaceUri uri, string localName)
    {
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri));
        }
        if (NamespaceUri.IsReserved(uri) || uri == NamespaceUri.Saxon)
        {
            var fp = StandardNames.GetFingerprint(uri, localName);
            if (fp != -1)
            {
                return fp;
            }
        }
        return _qNameToInteger.TryGetValue(new StructuredQName(string.Empty, uri, localName), out var existing) ? existing : -1;
    }
}
