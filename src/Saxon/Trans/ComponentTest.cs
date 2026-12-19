// Ported from net/sf/saxon/trans/ComponentTest.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Pattern.QName;

namespace Sagain.Trans;

/// <summary>
/// A test that a component's kind and name match, as in the <c>component</c> and
/// <c>names</c> of <c>xsl:accept</c> and <c>xsl:expose</c>.
/// </summary>
internal sealed class ComponentTest : IEquatable<ComponentTest>
{
    /// <summary>Makes the test.</summary>
    /// <param name="componentKind">The component's kind (the fingerprint of the declaring
    /// element, such as <c>xsl:function</c>), or -1 for any.</param>
    /// <param name="nameTest">The test of the name.</param>
    /// <param name="arity">For a function, the arity, or -1 for any.</param>
    public ComponentTest(int componentKind, IQNameTest nameTest, int arity)
    {
        ComponentKind = componentKind;
        QNameTest = nameTest ?? throw new ArgumentNullException(nameof(nameTest));
        Arity = arity;
    }

    /// <summary>The component's kind, or -1 for any.</summary>
    public int ComponentKind { get; }

    /// <summary>The test of the name.</summary>
    public IQNameTest QNameTest { get; }

    /// <summary>For a function, the arity, or -1 for any.</summary>
    public int Arity { get; }

    /// <summary>Whether the name test is <c>*:local</c> or <c>prefix:*</c>.</summary>
    public bool IsPartialWildcard => QNameTest is LocalQNameTest or NamespaceQNameTest;

    /// <summary>Whether a component matches.</summary>
    /// <param name="component">The component.</param>
    public bool Matches(Actor component) => Matches((component ?? throw new ArgumentNullException(nameof(component))).SymbolicName);

    /// <summary>Whether a symbolic name matches.</summary>
    /// <param name="sn">The name.</param>
    public bool Matches(SymbolicName sn)
    {
        if (sn is null)
        {
            throw new ArgumentNullException(nameof(sn));
        }
        return (ComponentKind == -1 || sn.ComponentKind == ComponentKind) &&
               QNameTest.Matches(sn.ComponentName) &&
               !(ComponentKind == StandardNames.XslFunction && Arity != -1 && Arity != ((SymbolicName.F)sn).Arity);
    }

    /// <summary>The symbolic name, if the test names one component; otherwise null.</summary>
    public SymbolicName? SymbolicNameIfExplicit
    {
        get
        {
            if (QNameTest is SpecificQNameTest specific)
            {
                var name = specific.StructuredQName;
                return ComponentKind == StandardNames.XslFunction
                    ? new SymbolicName.F(name, Arity)
                    : new SymbolicName(ComponentKind, name);
            }
            return null;
        }
    }

    /// <inheritdoc/>
    public bool Equals(ComponentTest? other) =>
        other is not null && other.ComponentKind == ComponentKind && other.Arity == Arity && other.QNameTest.Equals(QNameTest);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as ComponentTest);

    /// <inheritdoc/>
    public override int GetHashCode() => ComponentKind ^ Arity ^ QNameTest.GetHashCode();
}
