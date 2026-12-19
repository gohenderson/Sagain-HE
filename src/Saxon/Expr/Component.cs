// Ported from net/sf/saxon/expr/Component.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;

namespace Sagain.Expr;

/// <summary>
/// A component of a stylesheet package (a named template, a mode, a function, a global
/// variable or an attribute set): the code (its <see cref="Actor"/>) together with its
/// visibility and the bindings of the references it makes to other components.
/// </summary>
internal class Component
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
    public static Component MakeComponent(Actor actor, Visibility visibility, VisibilityProvenance provenance) =>
        MakeComponent(actor, visibility, provenance, null, null);

    /// <summary>Makes a component in a package.</summary>
    /// <param name="actor">The code of the component.</param>
    /// <param name="visibility">Its visibility.</param>
    /// <param name="provenance">Where its visibility came from.</param>
    /// <param name="containingPackage">The package it is in.</param>
    /// <param name="declaringPackage">The package that declares it (another, if it came from a used package).</param>
    /// <returns>The component: a <see cref="M"/> for a mode.</returns>
    public static Component MakeComponent(Actor actor, Visibility visibility, VisibilityProvenance provenance,
                                          Style.StylesheetPackage? containingPackage, Style.StylesheetPackage? declaringPackage)
    {
        Component c = actor is Mode ? new M() : new Component();
        c._actor = actor ?? throw new ArgumentNullException(nameof(actor));
        c.Visibility = visibility;
        c.VisibilityProvenance = provenance;
        c.ContainingPackage = containingPackage;
        c.DeclaringPackage = declaringPackage;
        return c;
    }

    /// <summary>The package the component is in, or null outside XSLT.</summary>
    public Style.StylesheetPackage? ContainingPackage { get; private set; }

    /// <summary>The package that declares the component, or null outside XSLT.</summary>
    public Style.StylesheetPackage? DeclaringPackage { get; private set; }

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
        Instruct.AttributeSet => StandardNames.XslAttributeSet,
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

    /// <summary>Writes the component to an expression presenter, as an exported package has it.</summary>
    /// <param name="output">The presenter.</param>
    /// <param name="componentIdMap">The numbers given to components so far; new ones are added.</param>
    /// <param name="packageIdMap">The numbers given to packages.</param>
    /// <exception cref="Trans.XPathException">The export fails.</exception>
    public void Export(ExpressionPresenter output, IDictionary<Component, int> componentIdMap,
        IDictionary<Style.StylesheetPackage, int> packageIdMap)
    {
        if (output is null)
        {
            throw new ArgumentNullException(nameof(output));
        }
        if (packageIdMap is null)
        {
            throw new ArgumentNullException(nameof(packageIdMap));
        }
        output.StartElement("co");
        var id = ObtainComponentId(this, componentIdMap);
        output.EmitAttribute("id", id);
        if (VisibilityProvenance != VisibilityProvenance.Defaulted)
        {
            output.EmitAttribute("vis", Visibility.ToString().ToUpperInvariant());
        }
        output.EmitAttribute("binds", ListComponentReferences(componentIdMap));
        if (BaseComponent is not null && ReferenceEquals(Actor, BaseComponent.Actor))
        {
            output.EmitAttribute("base", ObtainComponentId(BaseComponent, componentIdMap));
            output.EmitAttribute("dpack", DeclaringPackage is not null && packageIdMap.TryGetValue(DeclaringPackage, out var pid)
                ? pid.ToString(System.Globalization.CultureInfo.InvariantCulture) : "null");
        }
        else
        {
            Actor.Export(output);
        }
        output.EndElement();
    }

    /// <summary>The numbers of the components this one refers to, separated by spaces.</summary>
    /// <param name="componentIdMap">The numbers given to components so far; new ones are added.</param>
    /// <returns>The list.</returns>
    public string ListComponentReferences(IDictionary<Component, int> componentIdMap)
    {
        var fsb = new System.Text.StringBuilder(128);
        foreach (var r in ComponentBindings)
        {
            var targetId = ObtainComponentId(r.Target, componentIdMap);
            if (fsb.Length != 0)
            {
                fsb.Append(' ');
            }
            fsb.Append(targetId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        return fsb.ToString();
    }

    private static int ObtainComponentId(Component component, IDictionary<Component, int> componentIdMap)
    {
        if (componentIdMap is null)
        {
            throw new ArgumentNullException(nameof(componentIdMap));
        }
        if (!componentIdMap.TryGetValue(component, out var id))
        {
            id = componentIdMap.Count;
            componentIdMap[component] = id;
        }
        return id;
    }
}
