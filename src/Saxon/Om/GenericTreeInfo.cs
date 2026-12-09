// Ported from net/sf/saxon/om/GenericTreeInfo.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>
/// An <see cref="ITreeInfo"/> for any tree model that has nothing better: it knows the root,
/// gives the tree a document number when first asked, and keeps user data. (Java
/// <c>GenericTreeInfo</c>.)
/// </summary>
/// <remarks>
/// It isn't a JAXP <c>Source</c> as in the Java.
/// </remarks>
public class GenericTreeInfo : ITreeInfo
{
    private readonly object _lock = new();
    private INodeInfo? _root;
    private Dictionary<string, object?>? _userData;
    private long _documentNumber = -1;
    private Durability _durability = Durability.Undefined;

    /// <summary>A tree in a configuration; its root is set later.</summary>
    /// <param name="config">The configuration.</param>
    public GenericTreeInfo(Configuration config)
    {
        Configuration = config ?? throw new ArgumentNullException(nameof(config));
    }

    /// <summary>A tree in a configuration, with its root.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="root">The root node, which must have no parent.</param>
    public GenericTreeInfo(Configuration config, INodeInfo root)
        : this(config)
    {
        RootNode = root;
    }

    /// <summary>The configuration the tree belongs to.</summary>
    public Configuration Configuration { get; set; }

    /// <summary>
    /// The root node. It must have no parent; reading it before it has been set throws
    /// <see cref="InvalidOperationException"/>.
    /// </summary>
    /// <exception cref="ArgumentException">The node has a parent.</exception>
    public virtual INodeInfo RootNode
    {
        get => _root ?? throw new InvalidOperationException("The tree's root node hasn't been set");
        set
        {
            if (value is null)
            {
                throw new ArgumentNullException(nameof(value));
            }
            if (value.Parent is not null)
            {
                throw new ArgumentException("The root node of a tree must be parentless", nameof(value));
            }
            _root = value;
        }
    }

    /// <summary>False: a generic tree doesn't use the name pool.</summary>
    public virtual bool IsFingerprinted => false;

    /// <summary>The tree's system identifier, if one has been set.</summary>
    public string? SystemId { get; set; }

    /// <summary>The tree's public identifier: null.</summary>
    public virtual string? PublicId => null;

    /// <summary>
    /// The document number, allocated by the configuration the first time it's asked for, or
    /// set by the tree's builder.
    /// </summary>
    public long DocumentNumber
    {
        get
        {
            lock (_lock)
            {
                if (_documentNumber == -1)
                {
                    _documentNumber = Configuration.DocumentNumberAllocator.AllocateDocumentNumber();
                }
                return _documentNumber;
            }
        }
        set
        {
            lock (_lock)
            {
                _documentNumber = value;
            }
        }
    }

    /// <summary>False: a generic tree has no type annotations.</summary>
    public virtual bool IsTyped => false;

    /// <summary>Null: a generic tree knows no IDs.</summary>
    /// <param name="id">The ID.</param>
    /// <param name="getParent">Ignored.</param>
    public virtual INodeInfo? SelectId(string id, bool getParent) => null;

    /// <summary>
    /// How long the tree's nodes are expected to last: the value set, or, if none has been,
    /// <see cref="Om.Durability.Mutable"/> for a mutable tree and
    /// <see cref="Om.Durability.Lasting"/> otherwise.
    /// </summary>
    public Durability Durability
    {
        get => _durability == Durability.Undefined
            ? (IsMutable ? Durability.Mutable : Durability.Lasting)
            : _durability;
        set => _durability = value;
    }

    /// <inheritdoc/>
    public ISpaceStrippingRule SpaceStrippingRule { get; set; } = NoElementsSpaceStrippingRule.Instance;

    /// <summary>Whether the durability has been set to <see cref="Om.Durability.Mutable"/>.</summary>
    public bool IsMutable => _durability == Durability.Mutable;

    /// <summary>None.</summary>
    public virtual IEnumerable<string> GetUnparsedEntityNames() => [];

    /// <summary>Null: a generic tree knows no unparsed entities.</summary>
    /// <param name="name">The entity's name.</param>
    public virtual IReadOnlyList<string>? GetUnparsedEntity(string name) => null;

    /// <inheritdoc/>
    public void SetUserData(string key, object? value)
    {
        _userData ??= [];
        _userData[key] = value;
    }

    /// <inheritdoc/>
    public object? GetUserData(string key) =>
        _userData is not null && _userData.TryGetValue(key, out var value) ? value : null;

    /// <summary>False: streaming needs Saxon-EE.</summary>
    public virtual bool IsStreamed => false;
}
