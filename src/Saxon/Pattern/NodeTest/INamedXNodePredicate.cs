// Ported from net/sf/saxon/pattern/nodetest/NamedXNodePredicate.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Pattern.NodeTest;

/// <summary>
/// A predicate that matches XML nodes of one kind with names that pass a test, so a tree can
/// look nodes up by name instead of testing each. (Java <c>NamedXNodePredicate</c>.)
/// </summary>
internal interface INamedXNodePredicate : INodePredicate
{
    /// <summary>The kind of node matched, such as <see cref="Type.SaxonType.Element"/>.</summary>
    int NodeKind { get; }

    /// <summary>The fingerprint a node must have, or -1 if the name isn't one fixed name.</summary>
    int RequiredFingerprint { get; }

    /// <summary>The name a node must have, or null if the name isn't one fixed name.</summary>
    StructuredQName? MatchingNodeName { get; }

    /// <summary>
    /// Whether a node of the right kind with the right fingerprint is sure to match (there's
    /// no condition on its type annotation or on xsi:nil).
    /// </summary>
    bool IsFingerprintSufficient { get; }
}
