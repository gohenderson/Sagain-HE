// Ported from net/sf/saxon/expr/Component.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Instruct;
using Saxon.Om;
using Saxon.Trans;

namespace Saxon.Expr;

/// <summary>
/// A component of a stylesheet package (a named template, a mode, a function, a global
/// variable or an attribute set): the code (its <see cref="Actor"/>) together with its
/// visibility and the bindings of the references it makes to other components.
/// </summary>
/// <remarks>
/// Not ported yet: the containing and declaring packages (<c>StylesheetPackage</c>), which come
/// with packages; and exporting components.
/// </remarks>
public class Component
{
    private Actor _actor = null!;

    private protected Component()
    {
    }

    /// <summary>Makes a component.</summary>
    /// <param name="actor">The code of the component.</param>
    /// <param name="visibility">Its visibility.</param>
    /// <param name="provenance">Where its visibility came from.</param>
    /// <returns>The component: a <see cref="M"/> for a mode.</returns>
    public static Component MakeComponent(Actor actor, Visibility visibility, VisibilityProvenance provenance)
    {
        Component c = actor is Mode ? new M() : new Component();
        c._actor = actor ?? throw new ArgumentNullException(nameof(actor));
        c.Visibility = visibility;
        c.VisibilityProvenance = provenance;
        return c;
    }

    /// <summary>The bindings of the references the component makes to other components,
    /// indexed by binding slot.</summary>
    public IList<ComponentBinding> ComponentBindings { get; set; } = new List<ComponentBinding>();

    /// <summary>Sets the component's visibility.</summary>
    /// <param name="visibility">The visibility.</param>
    /// <param name="provenance">Where it came from.</param>
    public void SetVisibility(Visibility visibility, VisibilityProvenance provenance)
    {
        Visibility = visibility;
        VisibilityProvenance = provenance;
    }

    /// <summary>The component's visibility.</summary>
    public Visibility Visibility { get; private set; }

    /// <summary>Where the component's visibility came from.</summary>
    public VisibilityProvenance VisibilityProvenance { get; private set; }

    /// <summary>Whether the component is hidden, and overrides an abstract component.</summary>
    public bool IsHiddenAbstractComponent =>
        Visibility == Visibility.Hidden && BaseComponent is not null &&
        BaseComponent.Visibility == Visibility.Abstract;

    /// <summary>The code of the component.</summary>
    public Actor Actor
    {
        get => _actor;
        private protected set => _actor = value;
    }

    /// <summary>The component this one was derived from, in a package that uses another, or null.</summary>
    public Component? BaseComponent { get; set; }

    /// <summary>The kind of component, as a <see cref="StandardNames"/> fingerprint such as
    /// <see cref="StandardNames.XslTemplate"/>, or -1.</summary>
    public int ComponentKind => _actor switch
    {
        NamedTemplate => StandardNames.XslTemplate,
        GlobalVariable => StandardNames.XslVariable,
        IFunctionItem => StandardNames.XslFunction,
        Mode => StandardNames.XslMode,
        _ => -1,
    };

    /// <summary>A component whose code is a mode.</summary>
    public sealed class M : Component
    {
        /// <summary>The mode.</summary>
        public Mode Mode
        {
            get => (Mode)Actor;
            set => Actor = value;
        }
    }
}
