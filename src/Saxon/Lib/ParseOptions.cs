// Ported from net/sf/saxon/lib/ParseOptions.java (in part) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Accum;
using Saxon.Om;

namespace Saxon.Lib;

/// <summary>
/// Options for parsing a source document: an immutable set, where each <c>With...</c> method
/// gives a copy with one option changed. (Java <c>ParseOptions</c>.)
/// </summary>
/// <remarks>
/// Ported in part: the options the port's parser and its callers use (whitespace stripping,
/// the error reporter, the applicable accumulators), and the validation and XInclude settings,
/// which are kept so that callers can see them. The port's parser is System.Xml's: it can't
/// validate against a DTD or process XInclude, so
/// <see cref="Configuration.BuildDocumentTree(Source, ParseOptions)"/> refuses those; a schema
/// validation mode makes no difference, as in Saxon-HE
/// (ARCHITECTURE.md, "Differences"). Not ported: filters, tree models other than the tiny tree,
/// parser features and properties, entity resolvers, SAX error handlers, line numbering,
/// schema types and the rest, and the Java's cache of derived option sets.
/// </remarks>
public sealed class ParseOptions
{
    /// <summary>Default options: no stripping, no validation.</summary>
    public ParseOptions()
    {
    }

    private ParseOptions(ParseOptions other)
    {
        SpaceStrippingRule = other.SpaceStrippingRule;
        SchemaValidationMode = other.SchemaValidationMode;
        DtdValidationMode = other.DtdValidationMode;
        IsXIncludeAware = other.IsXIncludeAware;
        IsXIncludeAwareSet = other.IsXIncludeAwareSet;
        ErrorReporter = other.ErrorReporter;
        ApplicableAccumulators = other.ApplicableAccumulators;
    }

    /// <summary>Which whitespace text nodes to remove, or null for the default (none).</summary>
    public ISpaceStrippingRule? SpaceStrippingRule { get; private set; }

    /// <summary>The schema validation mode (a <see cref="Validation"/> code); the default is
    /// <see cref="Validation.Default"/>.</summary>
    public int SchemaValidationMode { get; private set; } = Validation.Default;

    /// <summary>The DTD validation mode (<see cref="Validation.Strict"/> or
    /// <see cref="Validation.Skip"/>); the default is <see cref="Validation.Skip"/>.</summary>
    public int DtdValidationMode { get; private set; } = Validation.Skip;

    /// <summary>Whether XInclude is to be processed.</summary>
    public bool IsXIncludeAware { get; private set; }

    /// <summary>Whether XInclude processing was set, on or off.</summary>
    public bool IsXIncludeAwareSet { get; private set; }

    /// <summary>Where the parser's errors and warnings go, or null for the default.</summary>
    public IErrorReporter? ErrorReporter { get; private set; }

    /// <summary>The accumulators that apply to the document, or null for all of them.</summary>
    public ISet<Accumulator>? ApplicableAccumulators { get; private set; }

    /// <summary>A copy with another space-stripping rule.</summary>
    /// <param name="rule">The rule, or null.</param>
    public ParseOptions WithSpaceStrippingRule(ISpaceStrippingRule? rule) => new(this) { SpaceStrippingRule = rule };

    /// <summary>A copy with another schema validation mode.</summary>
    /// <param name="option">A <see cref="Validation"/> code.</param>
    public ParseOptions WithSchemaValidationMode(int option) => new(this) { SchemaValidationMode = option };

    /// <summary>A copy with another DTD validation mode.</summary>
    /// <param name="option"><see cref="Validation.Strict"/> or <see cref="Validation.Skip"/>.</param>
    public ParseOptions WithDtdValidationMode(int option) => new(this) { DtdValidationMode = option };

    /// <summary>A copy with XInclude processing on or off.</summary>
    /// <param name="state">True to process XInclude.</param>
    public ParseOptions WithXIncludeAware(bool state) => new(this) { IsXIncludeAware = state, IsXIncludeAwareSet = true };

    /// <summary>A copy with another error reporter.</summary>
    /// <param name="reporter">The reporter, or null for the default.</param>
    public ParseOptions WithErrorReporter(IErrorReporter? reporter) => new(this) { ErrorReporter = reporter };

    /// <summary>A copy with other applicable accumulators.</summary>
    /// <param name="accumulators">The accumulators, or null for all.</param>
    public ParseOptions WithApplicableAccumulators(ISet<Accumulator>? accumulators) => new(this) { ApplicableAccumulators = accumulators };
}
