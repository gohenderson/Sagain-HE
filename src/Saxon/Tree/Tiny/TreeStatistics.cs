// Ported from net/sf/saxon/tree/tiny/TreeStatistics.java (Saxon-HE 13.1).
// Copyright (c) 2020 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Tree.Tiny;

/// <summary>
/// The <see cref="Statistics"/> a configuration keeps for each family of tiny trees.
/// (Java <c>TreeStatistics</c>; its fields are properties here.)
/// </summary>
public class TreeStatistics
{
    /// <summary>For source documents (Java <c>SOURCE_DOCUMENT_STATISTICS</c>).</summary>
    public Statistics SourceDocumentStatistics { get; } = new();

    /// <summary>For temporary trees (Java <c>TEMPORARY_TREE_STATISTICS</c>).</summary>
    public Statistics TemporaryTreeStatistics { get; } = new();

    /// <summary>For result trees (Java <c>RESULT_TREE_STATISTICS</c>).</summary>
    public Statistics ResultTreeStatistics { get; } = new();

    /// <summary>For trees built by assertions (Java <c>ASSERTION_TREE_STATISTICS</c>).</summary>
    public Statistics AssertionTreeStatistics { get; } = new();

    /// <summary>For trees built by <c>fn:parse-xml</c> (Java <c>FN_PARSE_STATISTICS</c>).</summary>
    public Statistics FnParseStatistics { get; } = new();
}
