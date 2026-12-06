// Ported from net/sf/saxon/ma/map/KeyValuePair.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;
using Saxon.Value;

namespace Saxon.Ma.Map;

/// <summary>A key and the corresponding value held in a map.</summary>
/// <param name="Key">The key.</param>
/// <param name="Value">The value.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "Keeps the Java's name.")]
public sealed record KeyValuePair(AtomicValue Key, IGroundedValue Value);
