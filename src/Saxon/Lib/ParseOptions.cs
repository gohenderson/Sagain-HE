// Ported from net/sf/saxon/lib/ParseOptions.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Event;
using Sagain.Expr.Accum;
using Sagain.Ma.Trie;
using Sagain.Om;
using Sagain.Type;

namespace Sagain.Lib;

/// <summary>
/// Options for parsing a source document: an immutable set, where each <c>With...</c> method
/// gives a copy with one option changed. (Java <c>ParseOptions</c>.)
/// </summary>
/// <remarks>
/// <para>As in the Java, the options are a map from a key to a value, holding only the options
/// that have been set, and each instance remembers the last few copies it made, so that setting
/// the same option to the same value again gives the same object.</para>
/// <para>The port's parser is System.Xml's: it can't validate against a DTD or process
/// XInclude, so <see cref="Configuration.BuildDocumentTree(Source, ParseOptions)"/> refuses
/// those, and a schema validation mode makes no difference, as in Saxon-HE (ARCHITECTURE.md,
/// "Differences"). The validation options (<see cref="TopLevelType"/>,
/// <see cref="IsUseXsiSchemaLocation"/>, <see cref="ValidationErrorLimit"/>,
/// <see cref="IsContinueAfterValidationErrors"/>, <see cref="IsAddCommentsAfterValidationErrors"/>)
/// are kept, as Saxon-HE's Java keeps them, for code that passes them on.</para>
/// <para>Not ported: <c>withSchema</c>, <c>getSchema</c>, <c>withValidationParams</c>,
/// <c>getValidationParams</c>, <c>withValidationStatisticsRecipient</c>,
/// <c>getValidationStatisticsRecipient</c>, <c>withInvalidityHandler</c> and
/// <c>getInvalidityHandler</c> (Saxon-EE's schema validation: Saxon-HE has no schema, and the
/// port has none of those types); <c>withParserFeature</c>, <c>withParserProperty</c>,
/// <c>hasParserFeature</c>, <c>isParserFeatureSet</c>, <c>getParserProperty</c>,
/// <c>getParserFeatures</c>, <c>getParserProperties</c>, <c>withXMLReader</c>,
/// <c>getXMLReader</c>, <c>withXMLReaderMaker</c>, <c>getXMLReaderMaker</c>,
/// <c>obtainXMLReader</c>, <c>withEntityResolver</c>, <c>getEntityResolver</c>,
/// <c>withErrorHandler</c> and <c>getErrorHandler</c> (SAX's parser settings: the port parses
/// with System.Xml's <c>XmlReader</c>, whose settings an <c>XmlReader</c> source carries).</para>
/// <para>Java bugs not kept (SAXON-BUGS.md): <c>withTreeModel</c> and <c>merge</c> write the
/// tree model under a key that nothing reads, so <c>withTreeModel</c> does nothing and
/// <c>merge</c> drops the other options' tree model (121); and <c>merge</c> sets
/// <c>useXsiSchemaLocation</c> where it means <c>addCommentsAfterValidationErrors</c> (122).</para>
/// </remarks>
internal sealed class ParseOptions
{
    // The keys of the options that can be set. (Java ParseOptions.Key; the keys of the options
    // that aren't ported are left out.)
    private enum Key
    {
        XincludeAware,
        AddCommentsAfterValidationErrors,
        ApplicableAccumulators,
        CheckEntityReferences,
        ContinueAfterValidationErrors,
        DtdValidation,
        ErrorReporter,
        ExpandAttributeDefaults,
        Filters,
        LineNumbering,
        Model,
        PleaseClose,
        SchemaValidation,
        SpaceStrippingRule,
        Stable,
        TopLevelElement,
        TopLevelType,
        Trusted,
        UseXsiSchemaLocation,
        ValidationErrorLimit,
    }

    private const int CacheSize = 10;

    private readonly ImmutableHashTrieMap<Key, object> _properties;
    private readonly object _cacheLock = new();
    private List<Key>? _cacheKeys;
    private List<object?>? _cacheValues;
    private List<ParseOptions>? _cacheResults;

    /// <summary>Default options: none set.</summary>
    public ParseOptions()
    {
        _properties = ImmutableHashTrieMap<Key, object>.Empty;
    }

    private ParseOptions(ImmutableHashTrieMap<Key, object> properties)
    {
        _properties = properties;
    }

    // Java searchCache: a copy made earlier with this key set to this same value.
    private ParseOptions? SearchCache(Key key, object? value)
    {
        lock (_cacheLock)
        {
            if (_cacheKeys is null)
            {
                return null;
            }
            for (var i = 0; i < _cacheKeys.Count; i++)
            {
                if (_cacheKeys[i] == key && Same(_cacheValues![i], value))
                {
                    return _cacheResults![i];
                }
            }
            return null;
        }
    }

    // Java addToCache: remembers the copy, starting again once ten are remembered.
    private void AddToCache(Key key, object? value, ParseOptions result)
    {
        lock (_cacheLock)
        {
            if (_cacheKeys is null)
            {
                _cacheKeys = new List<Key>(CacheSize);
                _cacheValues = new List<object?>(CacheSize);
                _cacheResults = new List<ParseOptions>(CacheSize);
            }
            else if (_cacheKeys.Count >= CacheSize)
            {
                _cacheKeys.Clear();
                _cacheValues!.Clear();
                _cacheResults!.Clear();
            }
            _cacheKeys.Add(key);
            _cacheValues!.Add(value);
            _cacheResults!.Add(result);
        }
    }

    // The Java compares with ==: the same object, which for its boxed booleans and small
    // integers means the same value.
    private static bool Same(object? a, object? b) =>
        a is bool or int ? Equals(a, b) : ReferenceEquals(a, b);

    // Java withProperty: this, if the option already has the value; else a copy with it set, or
    // removed for null.
    private ParseOptions WithProperty(Key key, object? value)
    {
        if (Same(value, GetProperty(key)))
        {
            return this;
        }
        var result = SearchCache(key, value);
        if (result is not null)
        {
            return result;
        }
        result = value is null
            ? new ParseOptions(_properties.Remove(key))
            : new ParseOptions(_properties.Put(key, value));
        AddToCache(key, value, result);
        return result;
    }

    private object? GetProperty(Key key) => _properties.TryGetValue(key, out var value) ? value : null;

    private bool HasProperty(Key key) => GetProperty(key) is not null;

    private int GetIntegerProperty(Key key, int defaultValue) => GetProperty(key) is int i ? i : defaultValue;

    private bool GetBooleanProperty(Key key, bool defaultValue) => GetProperty(key) is bool b ? b : defaultValue;

    private ParseOptions WithPropertyIfNotNull(Key key, object? value) =>
        value is not null ? WithProperty(key, value) : this;

    /// <summary>
    /// Merges another set of options into this one, giving a new set. An option set to a value
    /// other than its default in <paramref name="other"/> takes precedence; otherwise this one's
    /// is kept. Filters are added after this one's, and the smaller validation error limit is
    /// kept.
    /// </summary>
    /// <param name="other">The options to merge in.</param>
    /// <returns>The merged options.</returns>
    /// <remarks>The Java drops the other options' tree model (bug 121) and, for
    /// <c>addCommentsAfterValidationErrors</c>, sets <c>useXsiSchemaLocation</c> (bug 122).</remarks>
    public ParseOptions Merge(ParseOptions other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        var result = this;
        if (other.DtdValidationMode != Validation.Default)
        {
            result = result.WithDtdValidationMode(other.DtdValidationMode);
        }
        if (other.SchemaValidationMode != Validation.Default)
        {
            result = result.WithSchemaValidationMode(other.SchemaValidationMode);
        }
        result = result.WithPropertyIfNotNull(Key.TopLevelElement, other.TopLevelElement);
        result = result.WithPropertyIfNotNull(Key.TopLevelType, other.TopLevelType);
        result = result.WithPropertyIfNotNull(Key.SpaceStrippingRule, other.SpaceStrippingRule);
        result = result.WithPropertyIfNotNull(Key.Model, other.GetProperty(Key.Model));
        if (other.HasProperty(Key.LineNumbering))
        {
            result = result.WithLineNumbering(other.IsLineNumbering);
        }
        if (other.IsPleaseCloseAfterUse)
        {
            result = result.WithPleaseCloseAfterUse(true);
        }
        if (other.Filters is { } filters)
        {
            foreach (var ff in filters)
            {
                result = result.WithFilter(ff);
            }
        }
        if (!other.IsExpandAttributeDefaults)
        {
            // Expand defaults unless the other options say don't.
            result = result.WithExpandAttributeDefaults(false);
        }
        if (!other.IsUseXsiSchemaLocation)
        {
            result = result.WithUseXsiSchemaLocation(false);
        }
        if (other.IsAddCommentsAfterValidationErrors)
        {
            // Add comments if either set of options asks for them.
            result = result.WithAddCommentsAfterValidationErrors(true);
        }
        result = result.WithValidationErrorLimit(Math.Min(ValidationErrorLimit, other.ValidationErrorLimit));
        result = result.WithPropertyIfNotNull(Key.ErrorReporter, other.ErrorReporter);
        return result;
    }

    /// <summary>
    /// Fills in the options that aren't set from a configuration: the DTD and schema validation
    /// modes, the space-stripping rule, line numbering and the error reporter.
    /// </summary>
    /// <param name="config">The configuration.</param>
    /// <returns>The options with the defaults applied.</returns>
    /// <remarks>
    /// As in the Java, the tree model is left as it is: <see cref="Model"/> is never null, so the
    /// Java's test for an unset model never succeeds. The configuration's DTD validation is
    /// always off, as the port's parser can't validate.
    /// </remarks>
    public ParseOptions ApplyDefaults(Configuration config)
    {
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        var result = this;
        if (DtdValidationMode == Validation.Default)
        {
            result = result.WithDtdValidationMode(Validation.Skip);
        }
        if (SchemaValidationMode == Validation.Default)
        {
            result = result.WithSchemaValidationMode(config.ParseOptions.SchemaValidationMode);
        }
        if (SpaceStrippingRule is null)
        {
            result = result.WithSpaceStrippingRule(config.ParseOptions.SpaceStrippingRule);
        }
        if (GetProperty(Key.LineNumbering) is null)
        {
            result = result.WithProperty(Key.LineNumbering, config.LineNumbering);
        }
        if (GetProperty(Key.ErrorReporter) is null)
        {
            result = result.WithErrorReporter(config.MakeErrorReporter());
        }
        return result;
    }

    /// <summary>A copy with a filter added after those already there, to be applied to the
    /// parser's events.</summary>
    /// <param name="filterFactory">What makes the filter.</param>
    public ParseOptions WithFilter(FilterFactory filterFactory)
    {
        if (filterFactory is null)
        {
            throw new ArgumentNullException(nameof(filterFactory));
        }
        // A new list each time, to keep the options immutable; it's never a long list.
        var list = Filters is { } filters ? new List<FilterFactory>(filters) : new List<FilterFactory>(2);
        list.Add(filterFactory);
        return WithProperty(Key.Filters, list.AsReadOnly());
    }

    /// <summary>The filters to apply to the parser's events, in order (the first is nearest the
    /// parser), or null if there are none. (Java <c>getFilters()</c>.)</summary>
    public IReadOnlyList<FilterFactory>? Filters => (IReadOnlyList<FilterFactory>?)GetProperty(Key.Filters);

    /// <summary>Which whitespace text nodes to remove, or null if not set. (Java
    /// <c>getSpaceStrippingRule()</c>.)</summary>
    public ISpaceStrippingRule? SpaceStrippingRule => (ISpaceStrippingRule?)GetProperty(Key.SpaceStrippingRule);

    /// <summary>A copy with another space-stripping rule.</summary>
    /// <param name="rule">The rule, or null.</param>
    public ParseOptions WithSpaceStrippingRule(ISpaceStrippingRule? rule) => WithProperty(Key.SpaceStrippingRule, rule);

    /// <summary>A copy with another tree model, given by its symbolic value
    /// (<see cref="Builder.TinyTreeModel"/>, <see cref="Builder.LinkedTreeModel"/> or
    /// <see cref="Builder.TinyTreeCondensedModel"/>).</summary>
    /// <param name="model">The tree model's symbolic value.</param>
    /// <remarks>The Java sets an option that nothing reads, so this does nothing there (bug 121);
    /// here it sets <see cref="Model"/>.</remarks>
    public ParseOptions WithTreeModel(int model) => WithModel(Om.TreeModel.GetTreeModel(model));

    /// <summary>The symbolic value of the tree model (<see cref="Builder.TinyTreeModel"/> unless
    /// set). (Java <c>getTreeModel()</c>.)</summary>
    public int TreeModel => Model.SymbolicValue;

    /// <summary>A copy with another tree model.</summary>
    /// <param name="model">The tree model, or null for the default (the tiny tree).</param>
    public ParseOptions WithModel(Om.TreeModel? model) => WithProperty(Key.Model, model);

    /// <summary>The tree model to build: the tiny tree unless set. (Java <c>getModel()</c>.)</summary>
    public Om.TreeModel Model => (Om.TreeModel?)GetProperty(Key.Model) ?? Om.TreeModel.TinyTree;

    /// <summary>A copy with another schema validation mode.</summary>
    /// <param name="option">A <see cref="Validation"/> code.</param>
    public ParseOptions WithSchemaValidationMode(int option) => WithProperty(Key.SchemaValidation, option);

    /// <summary>The schema validation mode (a <see cref="Validation"/> code); the default is
    /// <see cref="Validation.Default"/>. (Java <c>getSchemaValidationMode()</c>.)</summary>
    public int SchemaValidationMode => GetIntegerProperty(Key.SchemaValidation, Validation.Default);

    /// <summary>A copy that does or doesn't expand attribute defaults from the DTD or schema.</summary>
    /// <param name="expand">True to expand them (the default).</param>
    public ParseOptions WithExpandAttributeDefaults(bool expand) => WithProperty(Key.ExpandAttributeDefaults, expand);

    /// <summary>Whether attribute defaults from the DTD or schema are expanded; true unless set.
    /// (Java <c>isExpandAttributeDefaults()</c>.)</summary>
    public bool IsExpandAttributeDefaults => GetBooleanProperty(Key.ExpandAttributeDefaults, true);

    /// <summary>A copy with the name the document element must have when validated.</summary>
    /// <param name="elementName">The name, or null for any.</param>
    public ParseOptions WithTopLevelElement(StructuredQName? elementName) => WithProperty(Key.TopLevelElement, elementName);

    /// <summary>The name the document element must have when validated, or null. (Java
    /// <c>getTopLevelElement()</c>.)</summary>
    public StructuredQName? TopLevelElement => (StructuredQName?)GetProperty(Key.TopLevelElement);

    /// <summary>A copy with the type the document element must have when validated.</summary>
    /// <param name="type">The type, or null for any.</param>
    public ParseOptions WithTopLevelType(ISchemaType? type) => WithProperty(Key.TopLevelType, type);

    /// <summary>The type the document element must have when validated, or null. (Java
    /// <c>getTopLevelType()</c>.)</summary>
    public ISchemaType? TopLevelType => (ISchemaType?)GetProperty(Key.TopLevelType);

    /// <summary>A copy that does or doesn't load schemas named by <c>xsi:schemaLocation</c>
    /// when validating.</summary>
    /// <param name="use">True to load them (the default).</param>
    public ParseOptions WithUseXsiSchemaLocation(bool use) => WithProperty(Key.UseXsiSchemaLocation, use);

    /// <summary>Whether schemas named by <c>xsi:schemaLocation</c> are loaded when validating;
    /// true unless set. (Java <c>isUseXsiSchemaLocation()</c>.)</summary>
    public bool IsUseXsiSchemaLocation => GetBooleanProperty(Key.UseXsiSchemaLocation, true);

    /// <summary>How many validation errors are reported before validation stops;
    /// <see cref="int.MaxValue"/> unless set. (Java <c>getValidationErrorLimit()</c>.)</summary>
    public int ValidationErrorLimit => GetIntegerProperty(Key.ValidationErrorLimit, int.MaxValue);

    /// <summary>A copy with another validation error limit.</summary>
    /// <param name="validationErrorLimit">How many errors to report before stopping.</param>
    public ParseOptions WithValidationErrorLimit(int validationErrorLimit) => WithProperty(Key.ValidationErrorLimit, validationErrorLimit);

    /// <summary>A copy with another DTD validation mode.</summary>
    /// <param name="option"><see cref="Validation.Strict"/> or <see cref="Validation.Skip"/>.</param>
    /// <remarks>The Java also sets SAX's validation feature, which the port's parser hasn't
    /// (SaxonCS sets only the mode, as here).</remarks>
    public ParseOptions WithDtdValidationMode(int option) => WithProperty(Key.DtdValidation, option);

    /// <summary>The DTD validation mode (<see cref="Validation.Strict"/> or
    /// <see cref="Validation.Skip"/>); the default is <see cref="Validation.Skip"/>. (Java
    /// <c>getDTDValidationMode()</c>.)</summary>
    public int DtdValidationMode => GetIntegerProperty(Key.DtdValidation, Validation.Skip);

    /// <summary>A copy that does or doesn't keep line and column numbers in the tree.</summary>
    /// <param name="lineNumbering">True to keep them.</param>
    public ParseOptions WithLineNumbering(bool lineNumbering) => WithProperty(Key.LineNumbering, lineNumbering);

    /// <summary>Whether line and column numbers are kept in the tree; false unless set. (Java
    /// <c>isLineNumbering()</c>.)</summary>
    public bool IsLineNumbering => GetBooleanProperty(Key.LineNumbering, false);

    /// <summary>Whether line numbering has been set, on or off. (Java
    /// <c>isLineNumberingSet()</c>.)</summary>
    public bool IsLineNumberingSet => HasProperty(Key.LineNumbering);

    /// <summary>A copy with XInclude processing on or off.</summary>
    /// <param name="state">True to process XInclude.</param>
    /// <remarks>The Java sets SAX's XInclude feature; the port keeps the setting, and
    /// <see cref="Configuration.BuildDocumentTree(Source, ParseOptions)"/> refuses it, as its
    /// parser can't process XInclude.</remarks>
    public ParseOptions WithXIncludeAware(bool state) => WithProperty(Key.XincludeAware, state);

    /// <summary>Whether XInclude processing was set, on or off. (Java
    /// <c>isXIncludeAwareSet()</c>.)</summary>
    public bool IsXIncludeAwareSet => HasProperty(Key.XincludeAware);

    /// <summary>Whether XInclude is to be processed. (Java <c>isXIncludeAware()</c>.)</summary>
    public bool IsXIncludeAware => GetBooleanProperty(Key.XincludeAware, false);

    /// <summary>A copy with another error reporter.</summary>
    /// <param name="reporter">The reporter, or null for a new <see cref="StandardErrorReporter"/>.</param>
    public ParseOptions WithErrorReporter(IErrorReporter? reporter) =>
        WithProperty(Key.ErrorReporter, reporter ?? new StandardErrorReporter());

    /// <summary>Where the parser's errors and warnings go, or null if not set. (Java
    /// <c>getErrorReporter()</c>.)</summary>
    public IErrorReporter? ErrorReporter => (IErrorReporter?)GetProperty(Key.ErrorReporter);

    /// <summary>A copy that does or doesn't go on after a validation error.</summary>
    /// <param name="keepGoing">True to go on.</param>
    public ParseOptions WithContinueAfterValidationErrors(bool keepGoing) => WithProperty(Key.ContinueAfterValidationErrors, keepGoing);

    /// <summary>Whether validation goes on after an error; false unless set. (Java
    /// <c>isContinueAfterValidationErrors()</c>.)</summary>
    public bool IsContinueAfterValidationErrors => GetBooleanProperty(Key.ContinueAfterValidationErrors, false);

    /// <summary>A copy that does or doesn't add a comment to the result after each validation
    /// error.</summary>
    /// <param name="addComments">True to add them.</param>
    public ParseOptions WithAddCommentsAfterValidationErrors(bool addComments) => WithProperty(Key.AddCommentsAfterValidationErrors, addComments);

    /// <summary>Whether a comment is added after each validation error; false unless set. (Java
    /// <c>isAddCommentsAfterValidationErrors()</c>.)</summary>
    public bool IsAddCommentsAfterValidationErrors => GetBooleanProperty(Key.AddCommentsAfterValidationErrors, false);

    /// <summary>A copy that does or doesn't check that entity references are to unparsed
    /// entities declared in the DTD.</summary>
    /// <param name="check">True to check them.</param>
    public ParseOptions WithCheckEntityReferences(bool check) => WithProperty(Key.CheckEntityReferences, check);

    /// <summary>Whether entity references are checked against the DTD; false unless set. (Java
    /// <c>isCheckEntityReferences()</c>.)</summary>
    public bool IsCheckEntityReferences => GetBooleanProperty(Key.CheckEntityReferences, false);

    /// <summary>Whether the document is stable: reading it twice in a transformation gives the
    /// same document; true unless set. (Java <c>isStable()</c>.)</summary>
    public bool IsStable => GetBooleanProperty(Key.Stable, true);

    /// <summary>A copy that says whether the document is stable.</summary>
    /// <param name="stable">True if it is.</param>
    public ParseOptions WithStable(bool stable) => WithProperty(Key.Stable, stable);

    /// <summary>Whether the document comes from a trusted source, so it may, for example, call
    /// extension functions; false unless set. (Java <c>isTrusted()</c>.)</summary>
    public bool IsTrusted => GetBooleanProperty(Key.Trusted, false);

    /// <summary>A copy that says whether the document comes from a trusted source.</summary>
    /// <param name="trusted">True if it does.</param>
    public ParseOptions WithTrusted(bool trusted) => WithProperty(Key.Trusted, trusted);

    /// <summary>A copy with other applicable accumulators.</summary>
    /// <param name="accumulators">The accumulators, or null for all.</param>
    public ParseOptions WithApplicableAccumulators(ISet<Accumulator>? accumulators) => WithProperty(Key.ApplicableAccumulators, accumulators);

    /// <summary>The accumulators that apply to the document, or null for all of them. (Java
    /// <c>getApplicableAccumulators()</c>.)</summary>
    public ISet<Accumulator>? ApplicableAccumulators => (ISet<Accumulator>?)GetProperty(Key.ApplicableAccumulators);

    /// <summary>A copy that does or doesn't ask for the source's stream or reader to be closed
    /// once it has been read.</summary>
    /// <param name="close">True to close it.</param>
    public ParseOptions WithPleaseCloseAfterUse(bool close) => WithProperty(Key.PleaseClose, close);

    /// <summary>Whether the source's stream or reader is to be closed once read; false unless
    /// set. (Java <c>isPleaseCloseAfterUse()</c>.)</summary>
    public bool IsPleaseCloseAfterUse => GetBooleanProperty(Key.PleaseClose, false);

    /// <summary>
    /// Closes the stream or reader of a <see cref="StreamSource"/>, or of the source an
    /// <see cref="AugmentedSource"/> wraps. An error in closing is ignored, as in the Java.
    /// </summary>
    /// <param name="source">The source.</param>
    /// <remarks>The Java also closes a SAX source's input; the port has no SAX sources.</remarks>
    public static void Close(Source source)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        try
        {
            switch (source)
            {
                case StreamSource ss:
                    ss.Stream?.Dispose();
                    ss.Reader?.Dispose();
                    break;
                case AugmentedSource aug:
                    Close(aug.ContainedSource);
                    break;
            }
        }
        catch (IOException)
        {
            // no action
        }
    }

    /// <summary>The options that are set, each as <c>KEY=value</c> followed by a space. (Java
    /// <c>toString()</c>, whose keys have the Java's names.)</summary>
    public override string ToString()
    {
        var sb = new StringBuilder();
        foreach (var kvp in _properties)
        {
            sb.Append(JavaKeyName(kvp.Key));
            sb.Append('=');
            sb.Append(kvp.Value is bool b ? (b ? "true" : "false") : kvp.Value);
            sb.Append(' ');
        }
        return sb.ToString();
    }

    // The Java's name for a key: LineNumbering is LINE_NUMBERING.
    private static string JavaKeyName(Key key)
    {
        var name = key.ToString();
        var sb = new StringBuilder(name.Length + 4);
        for (var i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i]))
            {
                sb.Append('_');
            }
            sb.Append(char.ToUpperInvariant(name[i]));
        }
        return sb.ToString();
    }
}
