// Ported from net/sf/saxon/expr/StaticContext.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// The static context of an expression: what is known about it when it is compiled, such as
/// its namespaces, variables, base URI and default collation.
/// </summary>
/// <remarks>
/// Not ported: the imported schema (<c>getImportedSchema</c>: Saxon-EE), type aliases
/// (<c>resolveTypeAlias</c>: XPath 4.0), and <c>getKeyManager</c> (keys are found through
/// <c>PackageData.KeyManager</c>). <c>declarePrologNamespace</c> is on the classes that have a
/// prolog (<see cref="Sxpath.AbstractStaticContext"/> and the query module) rather than here
/// (Java override not needed: <c>declarePrologNamespace</c>, on the implementations).
/// </remarks>
internal interface IStaticContext
{
    /// <summary>The configuration.</summary>
    Configuration Configuration { get; }

    /// <summary>The package the expression belongs to.</summary>
    PackageData PackageData { get; }

    /// <summary>The decimal formats that <c>format-number()</c> can name.</summary>
    Trans.DecimalFormatManager DecimalFormatManager { get; }

    /// <summary>A dynamic context for evaluating expressions at compile time (constant folding).</summary>
    IXPathContext MakeEarlyEvaluationContext();

    /// <summary>A retained static context: the parts of this one needed at run time.</summary>
    RetainedStaticContext MakeRetainedStaticContext();

    /// <summary>Where the expression is: the location of its containing construct.</summary>
    ILocation ContainingLocation { get; }

    /// <summary>Reports a warning.</summary>
    /// <param name="message">The message.</param>
    /// <param name="errorCode">The warning's code, or null.</param>
    /// <param name="locator">Where, or null.</param>
    void IssueWarning(string message, string? errorCode, ILocation? locator);

    /// <summary>The system identifier of the module, or null.</summary>
    string? SystemId { get; }

    /// <summary>The static base URI, or null.</summary>
    string? StaticBaseUri { get; }

    /// <summary>A reference to a variable declared outside the expression (not a range variable).</summary>
    /// <param name="qName">The variable's name.</param>
    /// <exception cref="Trans.XPathException">The variable isn't declared (XPST0008).</exception>
    Expression BindVariable(StructuredQName qName);

    /// <summary>The default collation's URI.</summary>
    string DefaultCollationName { get; }

    /// <summary>The functions available: the function library that binds function calls.</summary>
    Functions.IFunctionLibrary FunctionLibrary { get; }

    /// <summary>The default namespace for element names.</summary>
    NamespaceUri DefaultElementNamespace { get; }

    /// <summary>How unprefixed element names match namespaces.</summary>
    UnprefixedElementMatchingPolicy UnprefixedElementMatchingPolicy { get; set; }

    /// <summary>The default namespace for function names.</summary>
    NamespaceUri DefaultFunctionNamespace { get; }

    /// <summary>Whether XPath 1.0 compatibility mode is on.</summary>
    bool IsInBackwardsCompatibleMode { get; }

    /// <summary>The namespace bindings.</summary>
    INamespaceResolver NamespaceResolver { get; }

    /// <summary>The required type of the context item.</summary>
    IItemType RequiredContextItemType { get; }

    /// <summary>The required type of the context value.</summary>
    SequenceType RequiredContextValueType { get; }

    /// <summary>The XPath version, times ten (for example 31).</summary>
    int XPathVersion { get; }

    /// <summary>
    /// The optimizations enabled. (The Java's default method returns the configuration's; .NET
    /// Framework has no default interface methods, so each implementation does.)
    /// </summary>
    Parser.OptimizerOptions OptimizerOptions { get; }
}
