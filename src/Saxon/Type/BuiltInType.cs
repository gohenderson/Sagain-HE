// Ported from net/sf/saxon/type/BuiltInType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;

namespace Saxon.Type;

/// <summary>A register of the built-in schema types, by fingerprint and by local name.</summary>
/// <remarks>
/// Not yet ported: xs:anyType, xs:untyped and xs:error (complex types, which come with the
/// node model) and the built-in list types.
/// </remarks>
public static class BuiltInType
{
    private static readonly Dictionary<int, ISchemaType> Lookup = new(100);
    private static readonly Dictionary<string, ISchemaType> LookupByLocalName = new(100);
    private static readonly object LockObject = new();

    // The Java registers xs:anySimpleType, xs:anyType, xs:untyped and xs:error in a static
    // initializer, and xs:numeric when NumericType is first used. Here they're registered as
    // soon as the lookups are first used, and the built-in atomic and list types register
    // themselves when BuiltInAtomicType and BuiltInListType are initialized.
    //
    // This runs without holding LockObject: the types' static initializers call back into this
    // class, so waiting for another thread's static initializer while holding the lock can
    // deadlock (it did, in parallel tests). Registering twice is harmless, and the flag is set
    // only once everything is registered.
    private static volatile bool _initialized;

    private static void EnsureInitialized()
    {
        if (_initialized)
        {
            return;
        }
        Register(StandardNames.XsAnySimpleType, AnySimpleType.Instance);
        Register(StandardNames.XsAnyType, AnyType.Instance);
        Register(StandardNames.XsUntyped, Untyped.Instance);
        BuiltInAtomicType.EnsureRegistered();
        BuiltInListType.EnsureRegistered();
        Register(StandardNames.XsNumeric, NumericType.Instance);
        Register(StandardNames.XsError, ErrorType.Instance);
        _initialized = true;
    }

    /// <summary>The built-in type with a fingerprint, or null if there's none.</summary>
    public static ISchemaType? GetSchemaType(int fingerprint)
    {
        EnsureInitialized();
        lock (LockObject)
        {
            return Lookup.TryGetValue(fingerprint, out var st) ? st : null;
        }
    }

    /// <summary>The built-in type with a local name, or null if there's none.</summary>
    public static ISchemaType? GetSchemaTypeByLocalName(string name)
    {
        EnsureInitialized();
        lock (LockObject)
        {
            return LookupByLocalName.TryGetValue(name, out var st) ? st : null;
        }
    }

    /// <summary>Registers a built-in type.</summary>
    public static void Register(int fingerprint, ISchemaType type)
    {
        if (type is null)
        {
            throw new ArgumentNullException(nameof(type));
        }
        lock (LockObject)
        {
            Lookup[fingerprint] = type;
            LookupByLocalName[type.Name!] = type;
        }
    }
}
