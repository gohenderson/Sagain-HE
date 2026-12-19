// Ported from net/sf/saxon/type/coercion/RecordCoercionPlan.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Type.Coercion;

/// <summary>
/// The coercion plan for a record type: a map is rebuilt with the record's fields, in the
/// record's order, each value coerced to its field's type.
/// </summary>
/// <remarks>
/// As in the Java, the new map holds only the record's declared fields (an extensible record's
/// other entries are left out), and its builder is given the supplied map's size where it takes
/// an XPath version (which only matters for keys that aren't strings, and there are none).
/// </remarks>
internal sealed class RecordCoercionPlan : CoercionPlan
{
    /// <summary>The shared instance.</summary>
    public static RecordCoercionPlan Instance { get; } = new();

    private RecordCoercionPlan()
    {
    }

    /// <inheritdoc/>
    public override IGroundedValue CoerceItem(IItem item, IItemType requiredType, CoercionRequest request)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }
        if (item is not MapItem suppliedMap)
        {
            throw CoercionError(item, requiredType, request, null);
        }
        var test = (RecordType)requiredType;
        // the entries are reordered, starting with the record's fields
        var builder = new StringMapBuilder(suppliedMap.Size); // the Java's new StringMapBuilder(suppliedMap.size())
        foreach (var s in test.FieldNames)
        {
            var key = new StringValue(s);
            var val = suppliedMap.Get(key);
            if (val is null)
            {
                if (!test.IsOptionalField(s))
                {
                    throw CoercionError(item, requiredType, request, "Field '" + s + "' is required");
                }
                continue;
            }
            var fieldType = test.GetFieldType(s);
            if (fieldType is null)
            {
                continue;
            }
            var fieldPlan = fieldType.PrimaryType.GetCoercionPlan(40);
            if (fieldType.Matches(val))
            {
                builder.Put(key.UnicodeStringValue, val);
            }
            else
            {
                var subRequest = new CoercionRequest(SequenceType.AnySequence, request.Config,
                    () => new RoleDiagnostic(RoleDiagnostic.Option, s, 0), request.Locator);
                ISequenceIterator convertedValue;
                try
                {
                    convertedValue = fieldPlan!.CoerceSequence(val.Iterate(), fieldType, subRequest);
                }
                catch (XPathException e)
                {
                    throw CoercionError(item, requiredType, request,
                        "Failed to convert value of field '" + s + "': " + e.Message);
                }
                builder.Put(key.UnicodeStringValue, SequenceTool.ToGroundedValue(convertedValue));
            }
        }
        return builder.GetCompletedMapConfidently();
    }
}
