// Ported from net/sf/saxon/tree/wrapper/VirtualTreeInfo.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Saxon.Om;

namespace Saxon.Tree.Wrapper;

/// <summary>The tree of a virtual copy (<see cref="VirtualCopy"/>) or snapshot (<see cref="SnapshotNode"/>).</summary>
public class VirtualTreeInfo : GenericTreeInfo
{
    /// <summary>Creates the tree, with no root yet.</summary>
    /// <param name="config">The configuration.</param>
    public VirtualTreeInfo(Configuration config) : base(config)
    {
    }

    /// <summary>Creates the tree with its root.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="vc">The root of the virtual copy.</param>
    public VirtualTreeInfo(Configuration config, VirtualCopy vc) : base(config, vc)
    {
    }

    /// <summary>Whether accumulator values are copied with the tree (accumulators aren't ported yet).</summary>
    public bool IsCopyAccumulators { get; set; }

    /// <inheritdoc/>
    public override IEnumerable<string> GetUnparsedEntityNames() =>
        ((VirtualCopy)RootNode).OriginalNode.TreeInfo.GetUnparsedEntityNames();

    /// <inheritdoc/>
    public override IReadOnlyList<string>? GetUnparsedEntity(string name) =>
        ((VirtualCopy)RootNode).OriginalNode.TreeInfo.GetUnparsedEntity(name);
}
