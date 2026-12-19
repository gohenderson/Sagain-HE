// Ported from net/sf/saxon/ma/map/MapUntypedContains.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Ma.Map;

/// <summary>
/// <c>saxon:map-untyped-contains(map, key)</c>: like <c>map:contains</c>, except that an
/// untyped atomic key matches a key of any type it can be cast to (an
/// <c>xs:untypedAtomic</c> "1" matches the integer 1). (Java <c>MapUntypedContains</c>.)
/// </summary>
/// <remarks>
/// The Java remembers the types of the keys of the first map it is called with, in a field of
/// the function, and uses them for every later map (bug 100); the port finds the types of each
/// map's keys. The Java fails with a <c>NullPointerException</c> when the first argument (whose
/// type allows any number of maps) is an empty sequence (bug 99); the port returns false. With
/// more than one map, only the first is used, as in the Java.
/// </remarks>
internal class MapUntypedContains : SystemFunction
{
    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var rules = context.Configuration.ConversionRules;
        if (arguments[0].Head() is not MapItem map)
        {
            return BooleanValue.False;
        }
        var key = (AtomicValue)arguments[1].Head()!;
        if (key.IsUntypedAtomic)
        {
            var typesPresent = UType.Void;
            foreach (var pair in map.KeyValuePairs())
            {
                typesPresent = typesPresent.Union(pair.Key.UType);
            }
            foreach (var prim in typesPresent.Decompose())
            {
                var t = (BuiltInAtomicType)UType.ToItemType(prim);
                var converter = t.GetStringConverter(rules);
                var av = converter.Convert(key);
                if (av is ValidationFailure)
                {
                    if (prim == PrimitiveUType.Decimal)
                    {
                        converter = BuiltInAtomicType.Double.GetStringConverter(rules);
                        av = converter.Convert(key);
                        if (av is AtomicValue && map.Get(av.AsAtomic()) is not null)
                        {
                            return BooleanValue.True;
                        }
                    }
                }
                else if (map.Get(av.AsAtomic()) is not null)
                {
                    return BooleanValue.True;
                }
            }
            return BooleanValue.False;
        }
        if (key.IsNaN)
        {
            return BooleanValue.False;
        }
        return BooleanValue.Get(map.Get(key) is not null);
    }
}
