// Ported from net/sf/saxon/om/DocumentPool.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Trans;

namespace Sagain.Om;

/// <summary>
/// The documents loaded by one evaluation, by their URIs, so that <c>doc()</c> gives the same
/// document each time it's asked for the same URI, and <c>document-uri()</c> knows a
/// document's URI. It also remembers the URIs found not to be available.
/// </summary>
/// <remarks>
/// The Java's <c>discardIndexes</c> comes with XSLT keys.
/// </remarks>
internal sealed class DocumentPool
{
    private readonly object _lock = new();
    private readonly Dictionary<DocumentKey, ITreeInfo> _documentNameMap = new(10);
    private readonly HashSet<DocumentKey> _unavailableDocuments = new();

    /// <summary>Adds a document under a URI (nothing, when the URI is null).</summary>
    /// <param name="doc">The document.</param>
    /// <param name="uri">The URI, or null.</param>
    /// <exception cref="XPathException">Another document has the same URI.</exception>
    public void Add(ITreeInfo doc, string? uri)
    {
        if (uri is not null)
        {
            Add(doc, new DocumentKey(uri));
        }
    }

    /// <summary>Adds a document under a key (nothing, when the key is null).</summary>
    /// <param name="doc">The document.</param>
    /// <param name="uri">The key, or null.</param>
    /// <exception cref="XPathException">Another document has the same key.</exception>
    public void Add(ITreeInfo doc, DocumentKey? uri)
    {
        if (uri is null)
        {
            return;
        }
        lock (_lock)
        {
            if (_documentNameMap.TryGetValue(uri, out var existing) && !ReferenceEquals(existing, doc))
            {
                throw new XPathException("Cannot have two different documents with the same document-uri " + uri.AbsoluteUri);
            }
            _documentNameMap[uri] = doc;
        }
    }

    /// <summary>The document with a URI, or null.</summary>
    /// <param name="uri">The URI.</param>
    public ITreeInfo? Find(string uri) => Find(new DocumentKey(uri));

    /// <summary>The document with a key, or null.</summary>
    /// <param name="uri">The key.</param>
    public ITreeInfo? Find(DocumentKey uri)
    {
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri));
        }
        lock (_lock)
        {
            return _documentNameMap.TryGetValue(uri, out var doc) ? doc : null;
        }
    }

    /// <summary>The URI a document node was loaded from, or null if it isn't in the pool.</summary>
    /// <param name="doc">The document node.</param>
    public string? GetDocumentUri(INodeInfo doc)
    {
        lock (_lock)
        {
            foreach (var entry in _documentNameMap)
            {
                if (entry.Value.RootNode.Equals(doc))
                {
                    return entry.Key.ToString();
                }
            }
            return null;
        }
    }

    /// <summary>Drops the key indexes a key manager holds for the documents in the pool.</summary>
    /// <param name="keyManager">The key manager.</param>
    public void DiscardIndexes(Trans.KeyManager keyManager)
    {
        if (keyManager is null)
        {
            throw new ArgumentNullException(nameof(keyManager));
        }
        lock (_lock)
        {
            foreach (var doc in _documentNameMap.Values)
            {
                keyManager.ClearDocumentIndexes(doc);
            }
        }
    }

    /// <summary>Whether a document is in the pool.</summary>
    /// <param name="doc">The document.</param>
    public bool Contains(ITreeInfo doc)
    {
        lock (_lock)
        {
            return _documentNameMap.ContainsValue(doc);
        }
    }

    /// <summary>Takes a document out of the pool (the first entry for it).</summary>
    /// <param name="doc">The document.</param>
    /// <returns>The document.</returns>
    public ITreeInfo Discard(ITreeInfo doc)
    {
        lock (_lock)
        {
            foreach (var entry in _documentNameMap)
            {
                if (entry.Value.Equals(doc))
                {
                    _documentNameMap.Remove(entry.Key);
                    return doc;
                }
            }
            return doc;
        }
    }

    /// <summary>Remembers that the document at a URI isn't available.</summary>
    /// <param name="uri">The key.</param>
    public void MarkUnavailable(DocumentKey uri)
    {
        lock (_lock)
        {
            _unavailableDocuments.Add(uri);
        }
    }

    /// <summary>Whether the document at a URI was found not to be available.</summary>
    /// <param name="uri">The key.</param>
    public bool IsMarkedUnavailable(DocumentKey uri)
    {
        lock (_lock)
        {
            return _unavailableDocuments.Contains(uri);
        }
    }
}
