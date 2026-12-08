// Ported from net/sf/saxon/Controller.java (in part) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Expr.Instruct;
using Saxon.Om;
using Saxon.Value;

namespace Saxon;

/// <summary>
/// The run-time state of one evaluation of a query, stylesheet or XPath expression: the
/// current date and time, the implicit timezone, and how the focus is tracked.
/// </summary>
/// <remarks>
/// Only what XPath evaluation needs is ported so far. The rest of the Java class (global variables and parameters, the principal result, resource resolvers,
/// error reporting, tracing) comes with XQuery and XSLT.
/// </remarks>
public class Controller : IContextOriginator
{
    private DateTimeValue? _currentDateTime;
    private Func<ISequenceIterator, IFocusIterator> _focusTrackerFactory = FocusTrackingIterator.Track;

    /// <summary>A controller for an executable.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="executable">The executable, or null.</param>
    public Controller(Configuration config, Executable? executable)
    {
        Configuration = config ?? throw new ArgumentNullException(nameof(config));
        Executable = executable;
        TraceFunctionDestination = config.Logger;
        UnparsedTextUriResolver = config.UnparsedTextUriResolver;
    }

    /// <summary>
    /// Where <c>fn:trace</c> writes, or null to write nothing; the configuration's logger
    /// unless set.
    /// </summary>
    public Lib.Logger? TraceFunctionDestination { get; set; }

    /// <summary>What reads the text of <c>unparsed-text()</c> and its relatives: the configuration's unless set.</summary>
    public Lib.IUnparsedTextUriResolver UnparsedTextUriResolver { get; set; }

    /// <summary>The configuration.</summary>
    public Configuration Configuration { get; }

    /// <summary>The documents this evaluation has loaded (by <c>doc()</c>), by their URIs.</summary>
    public DocumentPool DocumentPool { get; } = new();

    /// <summary>Adds a document to the document pool, under a URI (or none).</summary>
    /// <param name="doc">The document.</param>
    /// <param name="uri">The URI, or null.</param>
    /// <exception cref="Trans.XPathException">Another document has the same URI.</exception>
    /// <remarks>
    /// The Java first checks that a schema-validated document is only used by a schema-aware
    /// query or stylesheet; there are no schema-validated documents here yet.
    /// </remarks>
    public void RegisterDocument(ITreeInfo doc, DocumentKey? uri)
    {
        if (doc is null)
        {
            throw new ArgumentNullException(nameof(doc));
        }
        if (uri is not null)
        {
            DocumentPool.Add(doc, uri);
        }
    }

    /// <summary>The executable, or null.</summary>
    public Executable? Executable { get; }

    /// <summary>
    /// The current date and time: fixed for the whole evaluation, set by
    /// <see cref="SetCurrentDateTime"/> or else read from the clock the first time it's asked for.
    /// </summary>
    public DateTimeValue CurrentDateTime => _currentDateTime ??= DateTimeValue.Now();

    /// <summary>Sets the current date and time, which must have a timezone; it can only be set once.</summary>
    /// <param name="dateTime">The date and time.</param>
    /// <exception cref="Trans.XPathException">The value has no timezone.</exception>
    /// <exception cref="InvalidOperationException">The current date and time is already known.</exception>
    public void SetCurrentDateTime(DateTimeValue dateTime)
    {
        if (dateTime is null)
        {
            throw new ArgumentNullException(nameof(dateTime));
        }
        if (_currentDateTime is not null)
        {
            throw new InvalidOperationException("Current date and time can only be set once, and cannot subsequently be changed");
        }
        if (!dateTime.HasTimezone)
        {
            throw new Trans.XPathException("No timezone is present in supplied value of current date/time");
        }
        _currentDateTime = dateTime;
    }

    /// <summary>The implicit timezone, in minutes: the current date and time's.</summary>
    public int ImplicitTimezone => CurrentDateTime.TimezoneInMinutes;

    /// <summary>
    /// An iterator that tracks the focus over another (the iterator itself, if it does already).
    /// </summary>
    /// <param name="iter">The iterator.</param>
    /// <param name="multithreaded">Whether for multithreaded use (no different here).</param>
    public IFocusIterator MakeFocusTracker(ISequenceIterator iter, bool multithreaded) =>
        iter as IFocusIterator ?? _focusTrackerFactory(iter);

    /// <summary>
    /// Sets the factory that makes focus-tracking iterators, for example to add diagnostics
    /// for a debugger.
    /// </summary>
    /// <param name="factory">The factory.</param>
    public void SetFocusTrackerFactory(Func<ISequenceIterator, IFocusIterator> factory) =>
        _focusTrackerFactory = factory ?? throw new ArgumentNullException(nameof(factory));

    /// <summary>A new dynamic context for evaluating expressions under this controller.</summary>
    public XPathContextMajor NewXPathContext() => new(this);
}
