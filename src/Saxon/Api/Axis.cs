// Ported from net/sf/saxon/s9api/Axis.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;

namespace Saxon.Api;

/// <summary>The XPath axes.</summary>
/// <remarks>The Java's enum carries its <c>AxisInfo</c> number; here that's <see cref="AxisExtensions.AxisNumber"/>.</remarks>
public enum Axis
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

/// <summary>The axis numbers of <see cref="Axis"/>.</summary>
public static class AxisExtensions
{
    /// <summary>The axis's number in <see cref="AxisInfo"/>.</summary>
    /// <param name="axis">The axis.</param>
    public static int AxisNumber(this Axis axis) => axis switch
    {
        Axis.Ancestor => AxisInfo.Ancestor,
        Axis.AncestorOrSelf => AxisInfo.AncestorOrSelf,
        Axis.Attribute => AxisInfo.Attribute,
        Axis.Child => AxisInfo.Child,
        Axis.Descendant => AxisInfo.Descendant,
        Axis.DescendantOrSelf => AxisInfo.DescendantOrSelf,
        Axis.Following => AxisInfo.Following,
        Axis.FollowingOrSelf => AxisInfo.FollowingOrSelf,
        Axis.FollowingSibling => AxisInfo.FollowingSibling,
        Axis.FollowingSiblingOrSelf => AxisInfo.FollowingSiblingOrSelf,
        Axis.Parent => AxisInfo.Parent,
        Axis.Preceding => AxisInfo.Preceding,
        Axis.PrecedingOrSelf => AxisInfo.PrecedingOrSelf,
        Axis.PrecedingSibling => AxisInfo.PrecedingSibling,
        Axis.PrecedingSiblingOrSelf => AxisInfo.PrecedingSiblingOrSelf,
        Axis.Self => AxisInfo.Self,
        Axis.Namespace => AxisInfo.Namespace,
        _ => throw new ArgumentOutOfRangeException(nameof(axis)),
    };
}
