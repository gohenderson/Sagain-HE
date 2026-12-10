// Ported from net/sf/saxon/s9api/XdmExternalObject.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Value;

namespace Saxon.Api;

/// <summary>
/// An external object: an XDM item that wraps a .NET object, so that it can be passed to a
/// stylesheet or query (as a parameter) and on to extension functions.
/// </summary>
public class XdmExternalObject : XdmItem
{
    /// <summary>Wraps an object as an external object (an <see cref="IAnyExternalObject"/> is used as it is).</summary>
    /// <param name="value">The object; not null.</param>
    public XdmExternalObject(object value)
        : base(value is IAnyExternalObject external ? external : new ObjectValue<object>(value))
    {
    }

    /// <summary>The wrapped object.</summary>
    public object ExternalObject => ((IAnyExternalObject)UnderlyingValue).WrappedObject;

    /// <summary>The wrapped object: <see cref="ExternalObject"/>.</summary>
    public object GetObject() => ExternalObject;

    /// <summary>The wrapped object's string (its <c>ToString()</c>).</summary>
    public override string ToString() => ExternalObject.ToString() ?? "";

    /// <summary>Two external objects are equal if their objects are.</summary>
    /// <param name="obj">The other.</param>
    public override bool Equals(object? obj) =>
        obj is XdmExternalObject other && UnderlyingValue.Equals(other.UnderlyingValue);

    /// <inheritdoc/>
    public override int GetHashCode() => UnderlyingValue.GetHashCode();
}
