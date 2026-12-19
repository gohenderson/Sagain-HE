// Ported from net/sf/saxon/type/ExternalObjectType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Type;

/// <summary>A named external object type: in the port, one for a .NET type
/// (<see cref="DotNetExternalObjectType"/>).</summary>
internal abstract class ExternalObjectType : AnyExternalObjectType
{
    /// <summary>The type's local name.</summary>
    public abstract string Name { get; }

    /// <summary>The type's namespace URI.</summary>
    public abstract string TargetNamespace { get; }

    /// <summary>The type's name.</summary>
    public abstract StructuredQName TypeName { get; }

    /// <inheritdoc/>
    public sealed override bool IsPlainType => false;

    /// <summary>The type's name, as an EQName.</summary>
    public override string ToString() => TypeName.ToString();
}
