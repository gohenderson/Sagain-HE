// New in the port: SaxonCS's Saxon.Api.StaticContext, over the engine's IStaticContext.
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;

namespace Sagain.Api;

/// <summary>The static context of an extension function call: its base URI, module and namespaces.</summary>
public class StaticContext
{
    internal StaticContext(IStaticContext context, Processor processor)
    {
        Implementation = context;
        Processor = processor;
    }

    /// <summary>The static base URI of the call, or null if it is unknown.</summary>
    public Uri? BaseUri => ToUri(Implementation.StaticBaseUri);

    /// <summary>The URI of the module (stylesheet module or query module) the call is in, or null.</summary>
    public Uri? ModuleUri => ToUri(Implementation.SystemId);

    /// <summary>The engine's static context.</summary>
    internal IStaticContext Implementation { get; }

    /// <summary>The processor.</summary>
    public Processor Processor { get; }

    /// <summary>
    /// The namespace URI bound to a prefix in the call's static context; "" is the default
    /// namespace for elements and types.
    /// </summary>
    /// <param name="prefix">The prefix.</param>
    /// <returns>The URI, empty for no namespace, or null if the prefix isn't declared.</returns>
    public string? GetNamespaceForPrefix(string prefix) =>
        Implementation.NamespaceResolver.GetUriForPrefix(prefix ?? throw new ArgumentNullException(nameof(prefix)), true)?.ToString();

    private static Uri? ToUri(string? uri) =>
        uri is not null && Uri.TryCreate(uri, UriKind.RelativeOrAbsolute, out var u) ? u : null;
}
