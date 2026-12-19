// Ported from net/sf/saxon/query/DynamicQueryContext.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr.Instruct;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Query;

/// <summary>
/// The dynamic context a user sets up for running a query: the context item, the values of
/// external variables, the current date and time and so on.
/// </summary>
/// <remarks>
/// Not ported: resource resolvers (documents are read through the configuration's resolver),
/// the error listener (<c>setErrorListener</c>, <c>getErrorListener</c>), trace listeners,
/// schema validation (<c>setSchemaValidationMode</c>, <c>getSchemaValidationMode</c>:
/// Saxon-EE), and a
/// context value that isn't a single item (XQuery 4.0, which needs Java's <c>Parcel</c>).
/// </remarks>
internal class DynamicQueryContext
{
    private IGroundedValue? _contextValue;
    private GlobalParameterSet _parameters = new();
    private DateTimeValue? _currentDateTime;

    /// <summary>An empty dynamic context.</summary>
    /// <param name="config">The configuration.</param>
    public DynamicQueryContext(Configuration config)
    {
        Configuration = config ?? throw new ArgumentNullException(nameof(config));
        TraceFunctionDestination = config.Logger;
    }

    /// <summary>The configuration.</summary>
    public Configuration Configuration { get; }

    /// <summary>
    /// Whether the function conversion rules are applied to the values supplied for external
    /// variables (by default, they are).
    /// </summary>
    public bool ApplyFunctionConversionRulesToExternalVariables { get; set; } = true;

    /// <summary>Sets the context item (Java's <c>setContextValue</c>, for a single item).</summary>
    /// <param name="value">The item.</param>
    /// <exception cref="ArgumentException">The item is a node built under a configuration that
    /// isn't compatible with this one.</exception>
    public void SetContextItem(IItem value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value), "Context item cannot be null");
        }
        if (value is INodeInfo node && !node.Configuration.IsCompatible(Configuration))
        {
            throw new ArgumentException("Supplied node must be built using the same or a compatible Configuration", nameof(value));
        }
        _contextValue = value;
    }

    /// <summary>The context value, or null if there's none.</summary>
    public IGroundedValue? ContextValue => _contextValue;

    /// <summary>The context item, or null if there's none.</summary>
    /// <exception cref="InvalidOperationException">The context value isn't a single item.</exception>
    public IItem? ContextItem => _contextValue is null
        ? null
        : _contextValue.Length == 1
            ? _contextValue.Head()
            : throw new InvalidOperationException("Context value is not a singleton item");

    /// <summary>Supplies the value of an external variable.</summary>
    /// <param name="expandedName">The variable's name.</param>
    /// <param name="value">Its value.</param>
    public void SetParameter(StructuredQName expandedName, IGroundedValue? value) => _parameters.Put(expandedName, value);

    /// <summary>Forgets the values supplied for external variables.</summary>
    public void ClearParameters() => _parameters = new GlobalParameterSet();

    /// <summary>The value supplied for an external variable, or null.</summary>
    /// <param name="expandedName">The variable's name.</param>
    public ISequence? GetParameter(StructuredQName expandedName) => _parameters.Get(expandedName);

    /// <summary>The values supplied for external variables.</summary>
    public GlobalParameterSet Parameters => _parameters;

    /// <summary>The resource resolver for <c>doc()</c> and its relatives, asked before the
    /// configuration's, or null for the configuration's alone.</summary>
    public IResourceResolver? ResourceResolver { get; set; }

    /// <summary>The resolver for <c>unparsed-text()</c>, or null for the configuration's.</summary>
    public IUnparsedTextUriResolver? UnparsedTextUriResolver { get; set; }

    /// <summary>Where dynamic errors and warnings are reported, or null for the controller's
    /// default (the configuration's error reporter).</summary>
    public IErrorReporter? ErrorReporter { get; set; }

    /// <summary>Where <c>trace()</c> writes: the configuration's logger unless set, or null for nowhere.</summary>
    public Logger? TraceFunctionDestination { get; set; }

    /// <summary>The trace listener added to the controller of each run, or null for none.</summary>
    public ITraceListener? TraceListener { get; set; }

    /// <summary>The current date and time, or null to use the clock.</summary>
    public DateTimeValue? CurrentDateTime => _currentDateTime;

    /// <summary>Sets the current date and time, for <c>current-dateTime()</c> and the implicit timezone.</summary>
    /// <param name="dateTime">The date and time, with a timezone.</param>
    /// <exception cref="XPathException">The value has no timezone.</exception>
    public void SetCurrentDateTime(DateTimeValue dateTime)
    {
        _currentDateTime = dateTime ?? throw new ArgumentNullException(nameof(dateTime));
        if (!dateTime.HasTimezone)
        {
            throw new XPathException("Supplied date/time must include a timezone");
        }
    }

    /// <summary>Sets up a controller to run a query with this context.</summary>
    /// <param name="controller">The controller.</param>
    /// <exception cref="XPathException">The values supplied are wrong.</exception>
    public void InitializeController(Controller controller)
    {
        if (controller is null)
        {
            throw new ArgumentNullException(nameof(controller));
        }
        controller.ResourceResolver = ResourceResolver;
        if (UnparsedTextUriResolver is not null)
        {
            controller.UnparsedTextUriResolver = UnparsedTextUriResolver;
        }
        if (ErrorReporter is not null)
        {
            controller.ErrorReporter = ErrorReporter;
        }
        controller.AddTraceListener(TraceListener);
        controller.TraceFunctionDestination = TraceFunctionDestination;
        if (_currentDateTime is not null)
        {
            controller.SetCurrentDateTime(_currentDateTime);
        }
        if (_contextValue is not null)
        {
            controller.SetGlobalContextItem(ContextItem!);
        }
        controller.InitializeController(_parameters);
        controller.SetApplyFunctionConversionRulesToExternalVariables(ApplyFunctionConversionRulesToExternalVariables);
    }
}
