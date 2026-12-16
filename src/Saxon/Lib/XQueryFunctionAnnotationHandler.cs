// Ported from net/sf/saxon/lib/XQueryFunctionAnnotationHandler.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Query;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Lib;

/// <summary>
/// Checks XQuery's own annotations: <c>%public</c>, <c>%private</c>, <c>%updating</c> and
/// <c>%simple</c>.
/// </summary>
internal sealed class XQueryFunctionAnnotationHandler : IFunctionAnnotationHandler
{
    private sealed class DisallowedCombination(StructuredQName one, StructuredQName? two, string errorCode, params string[] where)
    {
        public StructuredQName One { get; } = one;

        public StructuredQName? Two { get; } = two;

        public string ErrorCode { get; } = errorCode;

        public string[] Where { get; } = where;
    }

    private static readonly DisallowedCombination[] BlackList =
    [
        new(Annotation.Simple, null, "XUST0032", "DV"),
        new(Annotation.Updating, null, "XUST0032", "DV"),
        new(Annotation.Public, null, "XQST0125", "IF"),
        new(Annotation.Private, null, "XQST0125", "IF"),
        new(Annotation.Private, Annotation.Private, "XQST0106", "DF"),
        new(Annotation.Private, Annotation.Public, "XQST0106", "DF"),
        new(Annotation.Public, Annotation.Public, "XQST0106", "DF"),
        new(Annotation.Public, Annotation.Private, "XQST0106", "DF"),
        new(Annotation.Private, Annotation.Private, "XQST0116", "DV"),
        new(Annotation.Private, Annotation.Public, "XQST0116", "DV"),
        new(Annotation.Public, Annotation.Public, "XQST0116", "DV"),
        new(Annotation.Public, Annotation.Private, "XQST0116", "DV"),
        new(Annotation.Updating, Annotation.Updating, "XUST0033", "DF", "IF"),
        new(Annotation.Updating, Annotation.Simple, "XUST0033", "DF", "IF"),
        new(Annotation.Simple, Annotation.Simple, "XUST0033", "DF", "IF"),
        new(Annotation.Simple, Annotation.Updating, "XUST0033", "DF", "IF"),
    ];

    /// <inheritdoc/>
    public NamespaceUri AssertionNamespace => NamespaceUri.Of("http://www.w3.org/2012/xquery");

    /// <inheritdoc/>
    public void Check(AnnotationList annotations, string construct)
    {
        if (annotations is null)
        {
            throw new ArgumentNullException(nameof(annotations));
        }
        for (var i = 0; i < annotations.Count; i++)
        {
            var ann = annotations[i];
            foreach (var dc in BlackList)
            {
                if (!dc.One.Equals(ann.AnnotationQName) || Array.IndexOf(dc.Where, construct) < 0)
                {
                    continue;
                }
                if (dc.Two is null)
                {
                    throw new XPathException("Annotation %" + ann.AnnotationQName.LocalPart + " is not allowed here",
                                             dc.ErrorCode);
                }
                for (var j = 0; j < i; j++)
                {
                    var other = annotations[j];
                    if (dc.Two.Equals(other.AnnotationQName))
                    {
                        if (dc.Two.Equals(ann.AnnotationQName))
                        {
                            throw new XPathException("Annotation %" + ann.AnnotationQName.LocalPart +
                                                     " cannot appear more than once", dc.ErrorCode);
                        }
                        throw new XPathException("Annotations %" + ann.AnnotationQName.LocalPart +
                                                 " and " + other.AnnotationQName.LocalPart + " cannot appear together",
                                                 dc.ErrorCode);
                    }
                }
            }
        }
    }

    /// <inheritdoc/>
    public bool SatisfiesAssertion(Annotation assertion, AnnotationList annotationList) => true;

    /// <inheritdoc/>
    public Affinity Relationship(AnnotationList firstList, AnnotationList secondList) => Affinity.Overlaps;
}
