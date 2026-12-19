// Ported from net/sf/saxon/trans/SymbolicName.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Trans;

/// <summary>
/// The name of a component (a function, template, variable and so on): its kind, as a
/// <see cref="StandardNames"/> fingerprint such as <see cref="StandardNames.XslFunction"/>, and
/// its name.
/// </summary>
internal class SymbolicName : IEquatable<SymbolicName>
{
    /// <summary>Creates a symbolic name.</summary>
    /// <param name="kind">The kind of component, a <see cref="StandardNames"/> fingerprint.</param>
    /// <param name="name">The component's name.</param>
    public SymbolicName(int kind, StructuredQName name)
    {
        ComponentKind = kind;
        ComponentName = name ?? throw new ArgumentNullException(nameof(name));
    }

    /// <summary>The kind of component, a <see cref="StandardNames"/> fingerprint.</summary>
    public int ComponentKind { get; }

    /// <summary>The component's name.</summary>
    public StructuredQName ComponentName { get; }

    /// <inheritdoc/>
    public override int GetHashCode() => ComponentKind << 16 ^ ComponentName.GetHashCode();

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as SymbolicName);

    /// <inheritdoc/>
    public virtual bool Equals(SymbolicName? other) =>
        other is not null && other.ComponentKind == ComponentKind && other.ComponentName.Equals(ComponentName);

    /// <inheritdoc/>
    public override string ToString() => StandardNames.GetLocalName(ComponentKind) + " " + ComponentName.DisplayName;

    /// <summary>The name for diagnostics, without the kind.</summary>
    public virtual string ShortName => ComponentName.DisplayName;

    /// <summary>The symbolic name of a function: its name and arity.</summary>
    public sealed class F : SymbolicName
    {
        /// <summary>Creates the name of a function.</summary>
        /// <param name="name">The function's name.</param>
        /// <param name="arity">Its number of arguments.</param>
        public F(StructuredQName name, int arity)
            : base(StandardNames.XslFunction, name)
        {
            Arity = arity;
        }

        /// <summary>The number of arguments.</summary>
        public int Arity { get; }

        /// <inheritdoc/>
        public override int GetHashCode() => base.GetHashCode() ^ Arity;

        /// <inheritdoc/>
        public override bool Equals(SymbolicName? other) =>
            other is F f && base.Equals(other) && f.Arity == Arity;

        /// <inheritdoc/>
        public override string ToString() => base.ToString() + "#" + Arity;

        /// <inheritdoc/>
        public override string ShortName => base.ShortName + "#" + Arity;
    }
}
