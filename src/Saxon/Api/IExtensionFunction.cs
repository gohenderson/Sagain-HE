// Ported from net/sf/saxon/s9api/ExtensionFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


namespace Sagain.Api;

/// <summary>
/// A simple extension function, called with XDM values: register it with
/// <see cref="Processor.RegisterExtensionFunction(IExtensionFunction)"/>. For more control
/// (static context, optimization, variable arity), use
/// <see cref="Sagain.Lib.ExtensionFunctionDefinition"/>. (Java <c>ExtensionFunction</c>.)
/// </summary>
/// <remarks>.NET Framework has no default interface methods, so the Java's default
/// <c>getResultType()</c> (<see cref="XdmSequenceType.Any"/>) is implemented by each class.</remarks>
public interface IExtensionFunction
{
    /// <summary>The function's name.</summary>
    QName Name { get; }

    /// <summary>The declared result type (Java's default is <see cref="XdmSequenceType.Any"/>).</summary>
    XdmSequenceType ResultType { get; }

    /// <summary>The declared types of the arguments; their number is the function's arity.</summary>
    XdmSequenceType[] ArgumentTypes { get; }

    /// <summary>Calls the function.</summary>
    /// <param name="arguments">The arguments, converted to the declared types.</param>
    /// <returns>The result.</returns>
    /// <exception cref="SaxonApiException">The function fails.</exception>
    XdmValue Call(XdmValue[] arguments);
}
