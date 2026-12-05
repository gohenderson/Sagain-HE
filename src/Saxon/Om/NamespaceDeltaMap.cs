// Ported from net/sf/saxon/om/NamespaceDeltaMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>
/// A <see cref="NamespaceMap"/> of changes: declarations, and undeclarations (prefixes bound to
/// <see cref="NamespaceUri.Null"/>), to apply to another map with
/// <see cref="NamespaceMap.ApplyDifferences"/>.
/// </summary>
/// <remarks>
/// <see cref="Put"/> and <see cref="Remove"/> return a <see cref="NamespaceDeltaMap"/>; they hide
/// the base class's methods (which return one too, typed as <see cref="NamespaceMap"/>) because
/// .NET Framework has no covariant return types.
/// </remarks>
public class NamespaceDeltaMap : NamespaceMap
{
    /// <summary>The delta map with no bindings. (Java <c>emptyMap()</c>.)</summary>
    public static new NamespaceDeltaMap Empty { get; } = new();

    private NamespaceDeltaMap()
    {
    }

    /// <inheritdoc/>
    protected override NamespaceMap MakeNamespaceMap() => new NamespaceDeltaMap();

    /// <summary>Always true.</summary>
    public override bool AllowsNamespaceUndeclarations => true;

    /// <summary>
    /// A delta map with a binding added or replaced. For a prefix this map hasn't got, binding to
    /// <see cref="NamespaceUri.Null"/> adds an undeclaration; for one it has, it removes the
    /// binding (as in the Java).
    /// </summary>
    public new NamespaceDeltaMap Put(string prefix, NamespaceUri? uri) => (NamespaceDeltaMap)base.Put(prefix, uri);

    /// <summary>A delta map without the binding of a prefix.</summary>
    public new NamespaceDeltaMap Remove(string prefix) => (NamespaceDeltaMap)base.Remove(prefix);
}
