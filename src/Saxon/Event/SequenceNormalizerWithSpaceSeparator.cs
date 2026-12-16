// Ported from net/sf/saxon/event/SequenceNormalizerWithSpaceSeparator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Om;

namespace Sagain.Event;

/// <summary>
/// Sequence normalization with no item-separator: adjacent atomic values are separated by a
/// space, and nodes are copied.
/// </summary>
internal class SequenceNormalizerWithSpaceSeparator(IReceiver next) : SequenceNormalizer(next)
{
    /// <inheritdoc/>
    public override void Append(IItem item, ILocation location, int properties) => Decompose(item, location, properties);

    /// <summary>SENR0001: a map or function can't be serialized by this method.</summary>
    protected override string ErrorCodeForDecomposingFunctionItems => "SENR0001";
}
