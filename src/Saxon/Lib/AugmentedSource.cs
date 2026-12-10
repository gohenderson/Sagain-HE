// Ported from net/sf/saxon/lib/AugmentedSource.java (in part) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Event;

namespace Saxon.Lib;

/// <summary>
/// A source with filters to apply to its events as it is parsed: what the port has of Java's
/// <c>AugmentedSource</c>, whose other parse options aren't ported.
/// </summary>
public sealed class AugmentedSource : Source
{
    private readonly List<FilterFactory> _filters = [];

    private AugmentedSource(Source source)
    {
        ContainedSource = source;
        SystemId = source.SystemId;
    }

    /// <summary>The source this wraps (never itself an <see cref="AugmentedSource"/>).</summary>
    public Source ContainedSource { get; }

    /// <summary>The filters, in the order they see the events (the first is nearest the parser).</summary>
    public IReadOnlyList<FilterFactory> Filters => _filters;

    /// <summary>
    /// Wraps a source, or returns it as it is if it is already an <see cref="AugmentedSource"/>
    /// (so filters added to the result are added to it).
    /// </summary>
    /// <param name="source">The source.</param>
    /// <returns>An augmented source.</returns>
    public static AugmentedSource MakeAugmentedSource(Source source) =>
        source as AugmentedSource ?? new AugmentedSource(source ?? throw new ArgumentNullException(nameof(source)));

    /// <summary>Adds a filter, applied after those already added.</summary>
    /// <param name="filter">A factory for the filter.</param>
    public void AddFilter(FilterFactory filter) =>
        _filters.Add(filter ?? throw new ArgumentNullException(nameof(filter)));
}
