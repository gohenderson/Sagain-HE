// Ported from net/sf/saxon/lib/AugmentedSource.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;

namespace Sagain.Lib;

/// <summary>
/// A source with filters to apply to its events as it is parsed.
/// </summary>
/// <remarks>
/// The Java's <c>AugmentedSource</c> carries a whole <c>ParseOptions</c>; the port's carries only
/// the filters. Not ported: <c>getParseOptions</c>, <c>setParseOptions</c>, <c>setModel</c>,
/// <c>getModel</c>, <c>setSchemaValidationMode</c>, <c>getSchemaValidation</c>,
/// <c>setTopLevelElement</c>, <c>getTopLevelElement</c>, <c>setTopLevelType</c>,
/// <c>getTopLevelType</c>, <c>setDTDValidationMode</c>, <c>getDTDValidation</c>,
/// <c>setLineNumbering</c>, <c>isLineNumbering</c>, <c>isLineNumberingSet</c>,
/// <c>setXMLReader</c>, <c>getXMLReader</c>, <c>setXIncludeAware</c>, <c>isXIncludeAware</c>,
/// <c>isXIncludeAwareSet</c>, <c>setEntityResolver</c>, <c>getEntityResolver</c>,
/// <c>setErrorReporter</c>, <c>getErrorReporter</c>, <c>setRequiredTargetNamespace</c>,
/// <c>getRequiredTargetNamespace</c>, <c>setPleaseCloseAfterUse</c>,
/// <c>isPleaseCloseAfterUse</c> and <c>close</c>. Those options are set on the configuration or
/// on <see cref="Sagain.Api.DocumentBuilder"/> instead. The system ID is copied from the wrapped source
/// when the wrapper is made, where the Java reads it through (Java override not needed:
/// <c>setSystemId</c>, <c>getSystemId</c>, the inherited property does it).
/// </remarks>
internal sealed class AugmentedSource : Source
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
