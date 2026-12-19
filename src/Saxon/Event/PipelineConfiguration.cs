// Ported from net/sf/saxon/event/PipelineConfiguration.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Om;

namespace Sagain.Event;

/// <summary>
/// What the receivers of one pipeline share: the configuration, the controller (if any), the
/// parse options and error reporter, the host language, and named components that one stage
/// leaves for another. (Java <c>PipelineConfiguration</c>.)
/// </summary>
/// <remarks>
/// Not ported: <c>setUseXsiSchemaLocation</c>, <c>setRecoverFromValidationErrors</c> and
/// <c>isRecoverFromValidationErrors</c> (schema validation: Saxon-EE).
/// </remarks>
internal class PipelineConfiguration
{
    private Dictionary<string, object?>? _components;

    /// <summary>A pipeline for a configuration, with empty parse options.</summary>
    /// <param name="config">The configuration.</param>
    public PipelineConfiguration(Configuration config)
        : this(config, new Lib.ParseOptions())
    {
    }

    /// <summary>A pipeline for a configuration, with parse options.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="parseOptions">The options for parsing documents in the pipeline.</param>
    public PipelineConfiguration(Configuration config, Lib.ParseOptions parseOptions)
    {
        Configuration = config ?? throw new ArgumentNullException(nameof(config));
        ParseOptions = parseOptions ?? throw new ArgumentNullException(nameof(parseOptions));
    }

    /// <summary>A copy of another pipeline's settings (but not its copy informee).</summary>
    /// <param name="p">The pipeline to copy.</param>
    public PipelineConfiguration(PipelineConfiguration p)
    {
        if (p is null)
        {
            throw new ArgumentNullException(nameof(p));
        }
        Configuration = p.Configuration;
        Controller = p.Controller;
        ParseOptions = p.ParseOptions;
        _hostLanguage = p._hostLanguage;
        HostLanguageVersion = p.HostLanguageVersion;
        XPathContext = p.XPathContext;
        if (p._components is not null)
        {
            _components = new Dictionary<string, object?>(p._components);
        }
    }

    /// <summary>The configuration.</summary>
    public Configuration Configuration { get; set; }

    /// <summary>The options for parsing documents in the pipeline (for <see cref="Sender"/>
    /// when it's given none).</summary>
    public Lib.ParseOptions ParseOptions { get; set; }

    /// <summary>
    /// Where errors and warnings go: the parse options' error reporter if they have one, else the
    /// controller's, else a new one from the configuration. Setting it sets the parse options'.
    /// </summary>
    public Lib.IErrorReporter ErrorReporter
    {
        get => ParseOptions.ErrorReporter ?? Controller?.ErrorReporter ?? Configuration.MakeErrorReporter();
        set => ParseOptions = ParseOptions.WithErrorReporter(value);
    }

    /// <summary>The controller the pipeline is working for, or null if none.</summary>
    public Controller? Controller { get; set; }

    private HostLanguage _hostLanguage = HostLanguage.UNKNOWN;

    /// <summary>
    /// The host language: when it hasn't been set, the controller's executable's, or
    /// <see cref="Sagain.Api.HostLanguage.UNKNOWN"/> if there's no controller.
    /// </summary>
    public HostLanguage HostLanguage
    {
        get
        {
            if (_hostLanguage == HostLanguage.UNKNOWN && Controller?.Executable is { } exec)
            {
                _hostLanguage = exec.HostLanguage;
            }
            return _hostLanguage;
        }
        set => _hostLanguage = value;
    }

    /// <summary>The version of the host language, times ten (31 for 3.1, the default).</summary>
    public int HostLanguageVersion { get; private set; } = 31;

    /// <summary>Whether the pipeline is working for XSLT (Java <c>isXSLT()</c>).</summary>
    public bool IsXslt => HostLanguage == HostLanguage.XSLT;

    /// <summary>Sets the host language and its version.</summary>
    /// <param name="language">The language.</param>
    /// <param name="version">The version, times ten.</param>
    public void SetHostLanguage(HostLanguage language, int version)
    {
        _hostLanguage = language;
        HostLanguageVersion = version;
    }

    /// <summary>Leaves a named component for other stages of the pipeline.</summary>
    /// <param name="name">The component's name.</param>
    /// <param name="value">The component.</param>
    public void SetComponent(string name, object? value)
    {
        _components ??= [];
        _components[name] = value;
    }

    /// <summary>A named component, or null if there's none of that name.</summary>
    /// <param name="name">The component's name.</param>
    public object? GetComponent(string name) =>
        _components is not null && _components.TryGetValue(name, out var value) ? value : null;

    /// <summary>
    /// A function told about each element node that's copied down the pipeline; if it returns
    /// an <see cref="ILocation"/>, that becomes the copied element's location. Null if none.
    /// </summary>
    public Func<INodeInfo, object?>? CopyInformee { get; set; }

    /// <summary>The dynamic context, used for diagnostics during validation to identify the
    /// source node being processed. Null if not known.</summary>
    public Expr.IXPathContext? XPathContext { get; set; }

    /// <summary>
    /// Abandons the output of a pipeline: aborts each <see cref="IAbortable"/> receiver from
    /// the given one down a chain of <see cref="ProxyReceiver"/>s.
    /// </summary>
    /// <param name="receiver">The first receiver of the pipeline.</param>
    public static void Abort(IReceiver receiver)
    {
        var r = receiver;
        while (true)
        {
            if (r is IAbortable abortable)
            {
                abortable.Abort();
            }
            if (r is ProxyReceiver proxy)
            {
                r = proxy.NextReceiver;
            }
            else
            {
                break;
            }
        }
    }
}
