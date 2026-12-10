// Ported from net/sf/saxon/s9api/Axis.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;

namespace Saxon.Api;

/// <summary>The XPath axes.</summary>
/// <remarks>
/// The Java's <c>s9api.Axis</c>, named <c>XdmAxis</c> as in SaxonCS's published API (which has no
/// XPath 4.0 <c>...OrSelf</c> axes beyond <c>AncestorOrSelf</c> and <c>DescendantOrSelf</c>). The
/// Java's enum carries its <c>AxisInfo</c> number; here that's <see cref="XdmAxisExtensions.AxisNumber"/>.
/// </remarks>
public enum XdmAxis
{
#pragma warning disable CS1591 // The axes are named as in XPath.
    Ancestor,
    AncestorOrSelf,
    Attribute,
    Child,
    Descendant,
    DescendantOrSelf,
    Following,
    FollowingOrSelf,
    FollowingSibling,
    FollowingSiblingOrSelf,
    Parent,
    Preceding,
    PrecedingOrSelf,
    PrecedingSibling,
    PrecedingSiblingOrSelf,
    Self,
    Namespace,
#pragma warning restore CS1591
}

/// <summary>The axis numbers of <see cref="XdmAxis"/>.</summary>
public static class XdmAxisExtensions
{
    /// <summary>The axis's number in <see cref="AxisInfo"/>.</summary>
    /// <param name="axis">The axis.</param>
    public static int AxisNumber(this XdmAxis axis) => axis switch
    {
        XdmAxis.Ancestor => AxisInfo.Ancestor,
        XdmAxis.AncestorOrSelf => AxisInfo.AncestorOrSelf,
        XdmAxis.Attribute => AxisInfo.Attribute,
        XdmAxis.Child => AxisInfo.Child,
        XdmAxis.Descendant => AxisInfo.Descendant,
        XdmAxis.DescendantOrSelf => AxisInfo.DescendantOrSelf,
        XdmAxis.Following => AxisInfo.Following,
        XdmAxis.FollowingOrSelf => AxisInfo.FollowingOrSelf,
        XdmAxis.FollowingSibling => AxisInfo.FollowingSibling,
        XdmAxis.FollowingSiblingOrSelf => AxisInfo.FollowingSiblingOrSelf,
        XdmAxis.Parent => AxisInfo.Parent,
        XdmAxis.Preceding => AxisInfo.Preceding,
        XdmAxis.PrecedingOrSelf => AxisInfo.PrecedingOrSelf,
        XdmAxis.PrecedingSibling => AxisInfo.PrecedingSibling,
        XdmAxis.PrecedingSiblingOrSelf => AxisInfo.PrecedingSiblingOrSelf,
        XdmAxis.Self => AxisInfo.Self,
        XdmAxis.Namespace => AxisInfo.Namespace,
        _ => throw new ArgumentOutOfRangeException(nameof(axis)),
    };
}
