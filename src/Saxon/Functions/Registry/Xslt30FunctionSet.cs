// Ported from net/sf/saxon/functions/registry/XSLT30FunctionSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Type;
using Saxon.Type.GNode;
using Saxon.Value;

namespace Saxon.Functions.Registry;

/// <summary>
/// The functions available in XSLT 3.0: XPath 3.1's and XSLT's own. Built-in functions that
/// the optimizer calls are made from this set, as in the Java.
/// </summary>
/// <remarks>XSLT isn't ported yet, so its own functions are registered as <see cref="BuiltInFunctionSet.NotPorted"/>.</remarks>
public sealed class Xslt30FunctionSet : BuiltInFunctionSet
{
    /// <summary>The function set.</summary>
    public static Xslt30FunctionSet Instance { get; } = new();

    private Xslt30FunctionSet()
    {
        ImportFunctionSet(XPath31FunctionSet.Instance);

        Register("accumulator-after", 1, NotPorted("XSLT"));

        Register("accumulator-before", 1, NotPorted("XSLT"));

        Register("available-system-properties", 0, NotPorted("XSLT"));

        Register("current", 0, NotPorted("XSLT"));

        Register("current-group", 0, NotPorted("XSLT"));

        Register("current-grouping-key", 0, NotPorted("XSLT"));

        Register("current-merge-group", 0, NotPorted("XSLT"));

        Register("current-merge-group", 1, NotPorted("XSLT"));

        Register("current-merge-key", 0, NotPorted("XSLT"));

        Register("current-output-uri", 0, NotPorted("XSLT"));

        Register("document", 1, NotPorted("XSLT"));

        Register("document", 2, NotPorted("XSLT"));

        Register("element-available", 1, NotPorted("XSLT"));

        Register("function-available", 1, NotPorted("XSLT"));

        Register("function-available", 2, NotPorted("XSLT"));

        Register("key", 2, NotPorted("XSLT"));

        Register("key", 3, NotPorted("XSLT"));

        Register("regex-group", 1, NotPorted("XSLT"));

        Register("stream-available", 1, NotPorted("XSLT"));

        Register("system-property", 1, NotPorted("XSLT"));

        Register("type-available", 1, NotPorted("XSLT"));

        Register("unparsed-entity-public-id", 1, NotPorted("XSLT"));

        Register("unparsed-entity-public-id", 2, NotPorted("XSLT"));

        Register("unparsed-entity-uri", 1, NotPorted("XSLT"));

        Register("unparsed-entity-uri", 2, NotPorted("XSLT"));
    }
}
