// Ported from net/sf/saxon/lib/FunctionAnnotationHandler.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;
using Saxon.Query;
using Saxon.Type;

namespace Saxon.Lib;

/// <summary>Checks the function annotations in one namespace, and the assertions they make in function tests.</summary>
public interface IFunctionAnnotationHandler
{
    /// <summary>The namespace of the annotations handled.</summary>
    NamespaceUri AssertionNamespace { get; }

    /// <summary>Checks the annotations in this namespace on one construct.</summary>
    /// <param name="annotations">The annotations.</param>
    /// <param name="construct">"DF", "DV", "IF" or "FT" (see <see cref="AnnotationList.Check"/>).</param>
    /// <exception cref="Trans.XPathException">The annotations aren't allowed.</exception>
    void Check(AnnotationList annotations, string construct);

    /// <summary>Whether a function with the given annotations satisfies an assertion in a function test.</summary>
    /// <param name="assertion">The assertion.</param>
    /// <param name="annotationList">The function's annotations.</param>
    bool SatisfiesAssertion(Annotation assertion, AnnotationList annotationList);

    /// <summary>How the sets of functions two lists of assertions allow are related.</summary>
    /// <param name="firstList">The first list.</param>
    /// <param name="secondList">The second list.</param>
    Affinity Relationship(AnnotationList firstList, AnnotationList secondList);
}
