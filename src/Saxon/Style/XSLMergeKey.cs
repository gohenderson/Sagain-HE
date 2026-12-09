// Ported from net/sf/saxon/style/XSLMergeKey.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


namespace Saxon.Style;

/// <summary>An <c>xsl:merge-key</c> element, in an <c>xsl:merge-source</c>.</summary>
public class XSLMergeKey : XSLSortOrMergeKey
{
    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        base.PrepareAttributes();
        if (StableExpression is not null)
        {
            CompileError("The @stable attribute is not allowed in xsl:merge-key", "XTSE0090");
        }
    }

    /// <inheritdoc/>
    protected override string ErrorCode => "XTSE3200";
}
