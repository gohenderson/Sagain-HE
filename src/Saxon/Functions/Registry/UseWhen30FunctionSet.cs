// Ported from net/sf/saxon/functions/registry/UseWhen30FunctionSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Type;

namespace Sagain.Functions.Registry;

/// <summary>
/// The functions available in XSLT 3.0 static expressions (<c>use-when</c> and static
/// variables): XPath 3.1's, with the XSLT functions that make sense at compile time.
/// </summary>
internal class UseWhen30FunctionSet : BuiltInFunctionSet
{
    private static readonly UseWhen30FunctionSet TheInstance = new(31);

    /// <summary>The function set for an XSLT version (the same one for every version in Saxon-HE).</summary>
    /// <param name="version">The XSLT version times ten.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Style", "IDE0060:Remove unused parameter", Justification = "As in the Java; Saxon-PE has a 4.0 set.")]
    public static UseWhen30FunctionSet GetInstance(int version) => TheInstance;

    /// <summary>Makes the set.</summary>
    /// <param name="version">The XPath version times ten.</param>
    protected UseWhen30FunctionSet(int version)
    {
        AddXPathFunctions(version);
        Register("available-system-properties", 0, e => e.Populate(() => new AvailableSystemProperties(), BuiltInAtomicType.QName, Star, Late));
        Register("element-available", 1, e => e.Populate(() => new ElementAvailable(), BuiltInAtomicType.Boolean, One, Ns)
                .Arg(0, BuiltInAtomicType.String, One, null));
        Register("function-available", 1, e => e.Populate(() => new FunctionAvailable(), BuiltInAtomicType.Boolean, One, Ns | Late)
                .Arg(0, BuiltInAtomicType.String, One, null));
        Register("function-available", 2, e => e.Populate(() => new FunctionAvailable(), BuiltInAtomicType.Boolean, One, Ns | Late)
                .Arg(0, BuiltInAtomicType.String, One, null)
                .Arg(1, BuiltInAtomicType.Integer, One, null));
        Register("system-property", 1, e => e.Populate(() => new SystemProperty(), BuiltInAtomicType.String, One, Ns | Late)
                .Arg(0, BuiltInAtomicType.String, One, null));
        Register("type-available", 1, e => e.Populate(() => new TypeAvailable(), BuiltInAtomicType.Boolean, One, Ns)
                .Arg(0, BuiltInAtomicType.String, One, null));
    }

    /// <summary>Adds the XPath functions.</summary>
    /// <param name="version">The XPath version times ten.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Style", "IDE0060:Remove unused parameter", Justification = "As in the Java; Saxon-PE adds 4.0's.")]
    protected void AddXPathFunctions(int version) => ImportFunctionSet(XPath31FunctionSet.Instance);
}
