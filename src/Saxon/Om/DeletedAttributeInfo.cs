// Ported from net/sf/saxon/om/AttributeInfo.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>
/// Marks an attribute that has been deleted (in XQuery Update). (Java
/// <c>AttributeInfo.Deleted</c>, a nested class there.)
/// </summary>
public class DeletedAttributeInfo : AttributeInfo
{
    /// <summary>The information of a deleted attribute.</summary>
    public DeletedAttributeInfo(AttributeInfo att)
        : base(
            (att ?? throw new ArgumentNullException(nameof(att))).NodeName,
            att.Type,
            att.Value,
            att.Location,
            att.Properties)
    {
    }
}
