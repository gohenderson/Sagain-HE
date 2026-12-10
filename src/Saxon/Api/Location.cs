// New in the port: the location of an error or message, as SaxonCS's published API has it,
// over the Java's s9api.Location (ILocation).
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api;

/// <summary>Where a construct is in its resource: its URI, line and column.</summary>
/// <remarks>The SaxonCS shape of <see cref="ILocation"/>, which <see cref="Implementation"/> gives.</remarks>
public class Location
{
    internal Location(ILocation location)
    {
        Implementation = location ?? throw new ArgumentNullException(nameof(location));
    }

    /// <summary>The location, or null for null.</summary>
    internal static Location? Of(ILocation? location) => location is null ? null : new Location(location);

    /// <summary>The underlying location.</summary>
    public ILocation Implementation { get; }

    /// <summary>The URI of the resource, or null if it isn't known or isn't a valid URI.</summary>
    public Uri? SystemId =>
        Implementation.SystemId is { Length: > 0 } s && System.Uri.TryCreate(s, UriKind.RelativeOrAbsolute, out var uri) ? uri : null;

    /// <summary>The line number, or -1 if it isn't known.</summary>
    public int LineNumber => Implementation.LineNumber;

    /// <summary>The column number, or -1 if it isn't known.</summary>
    public int ColumnNumber => Implementation.ColumnNumber;

    /// <summary>The URI, line and column, as the underlying location gives them.</summary>
    public override string ToString() => Implementation.ToString() ?? "";
}
