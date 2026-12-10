// New in the port: SaxonCS's Saxon.Api.ExtensionFunctionCall, over the engine's Saxon.Lib one.
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api;

/// <summary>
/// One call of an extension function in a query or stylesheet, made by
/// <see cref="ExtensionFunctionDefinition.MakeFunctionCall"/>. It is told the static context
/// of the call when the call is compiled, and runs it each time it is evaluated.
/// </summary>
public abstract class ExtensionFunctionCall
{
    /// <summary>Runs the call.</summary>
    /// <param name="arguments">The values of the arguments, converted to their required types.</param>
    /// <param name="context">The dynamic context of the call.</param>
    /// <returns>The result.</returns>
    /// <exception cref="SaxonApiException">The call fails: a dynamic error.</exception>
#pragma warning disable CA1716 // Named as in SaxonCS
    public abstract XdmValue Call(XdmValue[] arguments, DynamicContext context);
#pragma warning restore CA1716

    /// <summary>
    /// Copies what this call keeps to a copy of it. Saxon's Java no longer calls this (it is
    /// deprecated there), so the port doesn't either; it does nothing by default.
    /// </summary>
    /// <param name="destination">The copy.</param>
    public virtual void CopyLocalData(ExtensionFunctionCall destination)
    {
    }

    /// <summary>
    /// Told the static context of the call when it is compiled, for a call that needs it (its
    /// base URI or namespaces); does nothing by default.
    /// </summary>
    /// <param name="context">The static context.</param>
    public virtual void SupplyStaticContext(StaticContext context)
    {
    }
}
