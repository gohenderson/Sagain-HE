// Ported from net/sf/saxon/ma/map/KeyValuePair.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Value;

namespace Sagain.Ma.Map;

/// <summary>A key and the corresponding value held in a map.</summary>
/// <remarks>A class rather than a record (the Java's is a record), which .NET Framework 4.8 can't compile; equal when the keys and values are.</remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "Keeps the Java's name.")]
internal sealed class KeyValuePair : IEquatable<KeyValuePair>
{
    /// <summary>Creates the pair.</summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    public KeyValuePair(AtomicValue key, IGroundedValue value)
    {
        Key = key;
        Value = value;
    }

    /// <summary>The key.</summary>
    public AtomicValue Key { get; }

    /// <summary>The value.</summary>
    public IGroundedValue Value { get; }

    /// <inheritdoc/>
    public bool Equals(KeyValuePair? other) => other is not null && Equals(Key, other.Key) && Equals(Value, other.Value);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as KeyValuePair);

    /// <inheritdoc/>
    public override int GetHashCode() => (31 * (Key?.GetHashCode() ?? 0)) + (Value?.GetHashCode() ?? 0);
}
