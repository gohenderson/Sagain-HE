// Ported from net/sf/saxon/event/PipelineConfiguration.java (in part) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Api;
using Saxon.Om;

namespace Saxon.Event;

/// <summary>
/// What the receivers of one pipeline share: the configuration, the host language, and
/// named components that one stage leaves for another. (Java <c>PipelineConfiguration</c>.)
/// </summary>
/// <remarks>
/// Not yet ported, because the packages they need come later: the parse options
/// (<c>ParseOptions</c>), the error reporter, the controller, the XPath context and
/// <c>abort</c>. Without a controller, the host language is only what's set here.
/// </remarks>
public class PipelineConfiguration
{
    private Dictionary<string, object?>? _components;

    /// <summary>A pipeline for a configuration.</summary>
    /// <param name="config">The configuration.</param>
    public PipelineConfiguration(Configuration config)
    {
        Configuration = config ?? throw new ArgumentNullException(nameof(config));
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
        HostLanguage = p.HostLanguage;
        HostLanguageVersion = p.HostLanguageVersion;
        XPathContext = p.XPathContext;
        if (p._components is not null)
        {
            _components = new Dictionary<string, object?>(p._components);
        }
    }

    /// <summary>The configuration.</summary>
    public Configuration Configuration { get; set; }

    /// <summary>The host language, <see cref="Api.HostLanguage.Unknown"/> unless set.</summary>
    public HostLanguage HostLanguage { get; set; } = HostLanguage.Unknown;

    /// <summary>The version of the host language, times ten (31 for 3.1, the default).</summary>
    public int HostLanguageVersion { get; private set; } = 31;

    /// <summary>Whether the pipeline is working for XSLT (Java <c>isXSLT()</c>).</summary>
    public bool IsXslt => HostLanguage == HostLanguage.Xslt;

    /// <summary>Sets the host language and its version.</summary>
    /// <param name="language">The language.</param>
    /// <param name="version">The version, times ten.</param>
    public void SetHostLanguage(HostLanguage language, int version)
    {
        HostLanguage = language;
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
