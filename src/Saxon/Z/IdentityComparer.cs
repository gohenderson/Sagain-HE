// New in the port: Java's IdentityHashMap compares keys by identity; .NET Framework has no
// ReferenceEqualityComparer, so this is the comparer for dictionaries that need it.
// Copyright (c) the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Runtime.CompilerServices;

namespace Saxon.Z;

/// <summary>
/// Compares objects by identity, for dictionaries keyed by identity (Java's
/// <c>IdentityHashMap</c>). .NET 5 and later have <c>ReferenceEqualityComparer</c>; .NET
/// Framework hasn't.
/// </summary>
/// <typeparam name="T">The type of the keys.</typeparam>
internal sealed class IdentityComparer<T> : IEqualityComparer<T>
    where T : class
{
    public static IdentityComparer<T> Instance { get; } = new();

    public bool Equals(T? x, T? y) => ReferenceEquals(x, y);

    public int GetHashCode(T obj) => RuntimeHelpers.GetHashCode(obj);
}
