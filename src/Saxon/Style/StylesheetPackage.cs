// Ported from net/sf/saxon/style/StylesheetPackage.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Functions.Registry;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Query;
using Sagain.Serialize;
using Sagain.Trans;
using Sagain.Trans.Rules;
using Sagain.Type;

namespace Sagain.Style;

/// <summary>
/// A stylesheet package, compiled or being compiled: its components (templates, functions,
/// variables, modes) and what it declares for the whole package (output, space stripping,
/// the global context item).
/// </summary>
/// <remarks>
/// Not ported: exporting packages (SEF files, which needs Saxon-EE).
/// </remarks>
internal class StylesheetPackage : PackageData
{
    private readonly List<StylesheetPackage> _usedPackages = [];
    private readonly List<Action> _completionActions = [];
    private bool _containsGlobalContextItemDeclaration;
    private OutputProperties? _defaultOutputProperties;
    private readonly Dictionary<StructuredQName, OutputProperties> _namedOutputProperties = new(4);
    private ExecutableFunctionLibrary? _overriding;
    private ExecutableFunctionLibrary? _underriding;
    private int _maxFunctionArity = -1;
    private readonly List<Component> _hiddenComponents = [];
    private readonly Dictionary<SymbolicName, Component> _overriddenComponents = [];
    private readonly Dictionary<SymbolicName, Component> _abstractComponents = [];

    /// <summary>Makes an empty package, for XSLT 3.0.</summary>
    /// <param name="config">The configuration.</param>
    public StylesheetPackage(Configuration config)
        : base(config)
    {
        SetHostLanguage(HostLanguage.XSLT, 30);
        AccumulatorRegistry = config.MakeAccumulatorRegistry();
    }

    /// <summary>The package's components, by name.</summary>
    public Dictionary<SymbolicName, Component> ComponentIndex { get; } = new(20);

    /// <summary>The packages this one uses directly.</summary>
    public IEnumerable<StylesheetPackage> UsedPackages => _usedPackages;

    /// <summary>Adds a package that this one uses.</summary>
    /// <param name="pack">The package.</param>
    public void AddUsedPackage(StylesheetPackage pack) => _usedPackages.Add(pack);

    /// <summary>Whether this package uses another, directly or indirectly.</summary>
    /// <param name="pack">The other package.</param>
    public bool Contains(StylesheetPackage pack)
    {
        foreach (var p in _usedPackages)
        {
            if (p == pack || p.Contains(pack))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Sets the XSLT version, times ten.</summary>
    /// <param name="version">The version.</param>
    public void SetLanguageVersion(int version) => SetHostLanguage(HostLanguage.XSLT, version);

    /// <summary>The package's name, or null.</summary>
    public string? PackageName { get; set; }

    /// <summary>The package's version (the <c>package-version</c> attribute); 1 by default.</summary>
    public PackageVersion PackageVersion { get; set; } = PackageVersion.One;

    /// <summary>Whether the package is implicit: a stylesheet with no <c>xsl:package</c>.</summary>
    public bool IsImplicitPackage { get; set; }

    /// <summary>Whether template rules are compiled when first used (never, in Saxon-HE).</summary>
    public static bool IsJustInTimeCompilation => false;

    /// <summary>The template rules and modes.</summary>
    public RuleManager? RuleManager { get; set; }

    /// <summary>The name of the default mode, or null for the unnamed mode.</summary>
    public StructuredQName? DefaultMode { get; set; }

    /// <summary>Whether modes must be declared (<c>declared-modes</c>).</summary>
    public bool IsDeclaredModes { get; set; }

    /// <summary>Which whitespace text nodes are stripped from source documents (<c>xsl:strip-space</c>), or null.</summary>
    public ISpaceStrippingRule? SpaceStrippingRule
    {
        get => StripperRules;
        set => StripperRules = value;
    }

    /// <summary>The space-stripping rules.</summary>
    public ISpaceStrippingRule? StripperRules { get; set; }

    /// <summary>The character maps.</summary>
    public CharacterMapIndex? CharacterMapIndex { get; set; }

    /// <summary>Whether the package writes secondary results (<c>xsl:result-document</c>).</summary>
    public bool CreatesSecondaryResultDocuments { get; set; }

    /// <summary>Whether type annotations are stripped from source documents (<c>input-type-annotations="strip"</c>).</summary>
    public bool StripsTypeAnnotations { get; set; }

    /// <summary>Whether whitespace is stripped from source documents.</summary>
    public bool StripsWhitespace { get; set; }

    /// <summary>Sets the serialization parameters of the unnamed output declaration.</summary>
    /// <param name="props">The parameters.</param>
    public void SetDefaultOutputProperties(OutputProperties props) => _defaultOutputProperties = props;

    /// <summary>Sets the serialization parameters of a named output declaration.</summary>
    /// <param name="name">The name.</param>
    /// <param name="props">The parameters.</param>
    public void SetNamedOutputProperties(StructuredQName name, OutputProperties props) => _namedOutputProperties[name] = props;

    /// <summary>The serialization parameters of a named output declaration, or null.</summary>
    /// <param name="name">The name.</param>
    public OutputProperties? GetNamedOutputProperties(StructuredQName name) =>
        _namedOutputProperties.TryGetValue(name, out var p) ? p : null;

    /// <summary>Sets what the package requires of the global context item (<c>xsl:global-context-item</c>).</summary>
    /// <param name="requirement">The requirement.</param>
    /// <exception cref="XPathException">Another declaration conflicts with it (XTSE3087).</exception>
    public void SetContextItemRequirements(GlobalContextRequirement requirement)
    {
        if (requirement is null)
        {
            throw new ArgumentNullException(nameof(requirement));
        }
        if (_containsGlobalContextItemDeclaration)
        {
            if (requirement.ContextValueOptionality != ContextItemRequirements!.ContextValueOptionality)
            {
                throw new XPathException(
                    "The package contains two xsl:global-context-item declarations with conflicting @use attributes", "XTSE3087");
            }
            var th = Configuration.TypeHierarchy;
            if (th.Relationship(requirement.RequiredItemType, ContextItemRequirements.RequiredItemType) != Affinity.SameType)
            {
                throw new XPathException("The package contains two xsl:global-context-item declarations with conflicting item types", "XTSE3087");
            }
        }
        _containsGlobalContextItemDeclaration = true;
        ContextItemRequirements = requirement;
    }

    /// <summary>What the package requires of the global context item, or null.</summary>
    public GlobalContextRequirement? ContextItemRequirements { get; private set; }

    /// <summary>Adds an action to do when the package is complete.</summary>
    /// <param name="action">The action.</param>
    public void AddCompletionAction(Action action) => _completionActions.Add(action);

    /// <summary>Does the completion actions, and gives the global variables their slots.</summary>
    /// <exception cref="XPathException">An action fails.</exception>
    protected internal virtual void Complete()
    {
        foreach (var a in _completionActions)
        {
            a();
        }
        AllocateBinderySlots();
    }

    /// <summary>Gives each global variable (including hidden ones) a slot in the bindery.</summary>
    public void AllocateBinderySlots()
    {
        var slotManager = new SlotManager();
        foreach (var c in ComponentIndex.Values)
        {
            RegisterGlobalVariable(c, slotManager);
        }
        foreach (var c in _hiddenComponents)
        {
            RegisterGlobalVariable(c, slotManager);
        }
        GlobalSlotManager = slotManager;
    }

    private void RegisterGlobalVariable(Component c, SlotManager slotManager)
    {
        if (c.Actor is GlobalVariable var)
        {
            var slot = slotManager.AllocateSlotNumber(var.VariableQName, null);
            var.PackageData = this;
            var.BinderySlotNumber = slot;
        }
    }

    /// <summary>Adds a component to the index (and to the abstract components, if it is abstract and in this package).</summary>
    /// <param name="component">The component.</param>
    public void AddComponent(Component component)
    {
        if (component is null)
        {
            throw new ArgumentNullException(nameof(component));
        }
        var name = component.Actor.SymbolicName;
        ComponentIndex[name] = component;
        if (component.Visibility == Visibility.Abstract && component.ContainingPackage == this)
        {
            _abstractComponents[name] = component;
        }
    }

    /// <summary>Adds a global variable, and its component if there's none with its name.</summary>
    /// <param name="variable">The variable.</param>
    public override void AddGlobalVariable(GlobalVariable variable)
    {
        base.AddGlobalVariable(variable);
        var name = variable.SymbolicName;
        if (!ComponentIndex.ContainsKey(name))
        {
            var comp = variable.DeclaringComponent ?? variable.MakeDeclaringComponent(Visibility.Private, this);
            AddComponent(comp);
        }
    }

    /// <summary>The largest arity of a function in the package (-1 if there's none).</summary>
    public int MaxFunctionArity
    {
        get
        {
            if (_maxFunctionArity == -1)
            {
                foreach (var c in ComponentIndex.Values)
                {
                    if (c.Actor is UserFunction uf && uf.Arity > _maxFunctionArity)
                    {
                        _maxFunctionArity = uf.Arity;
                    }
                }
            }
            return _maxFunctionArity;
        }
    }

    /// <summary>The component with a name, or null.</summary>
    /// <param name="name">The name.</param>
    public Component? GetComponent(SymbolicName name) =>
        ComponentIndex.TryGetValue(name ?? throw new ArgumentNullException(nameof(name)), out var c) ? c : null;

    /// <summary>Adds a hidden component (one that is not visible, but still used).</summary>
    /// <param name="component">The component.</param>
    public void AddHiddenComponent(Component component) => _hiddenComponents.Add(component);

    /// <summary>The component in a used package that a component with a name overrides, or null.</summary>
    /// <param name="name">The name.</param>
    public Component? GetOverriddenComponent(SymbolicName name) =>
        _overriddenComponents.TryGetValue(name, out var c) ? c : null;

    /// <summary>
    /// Adds the components of a used package: each gets a new component in this package, with
    /// the visibility its <c>xsl:accept</c> declarations (or the defaults) give it, and,
    /// once this package is complete, bindings to the new components (or to the overriding
    /// ones).
    /// </summary>
    /// <param name="usedPackage">The used package.</param>
    /// <param name="acceptors">The <c>xsl:accept</c> declarations of the <c>xsl:use-package</c>.</param>
    /// <param name="overrides">The names of the components that this package overrides.</param>
    /// <exception cref="XPathException">A component can't be accepted with the visibility
    /// asked for (XTSE3040), or has the same name as one already here (XTSE3050).</exception>
    public void AddComponentsFromUsedPackage(StylesheetPackage usedPackage, IList<XSLAccept> acceptors, ISet<SymbolicName> overrides)
    {
        if (usedPackage is null)
        {
            throw new ArgumentNullException(nameof(usedPackage));
        }
        _usedPackages.Add(usedPackage);
        var correspondence = new Dictionary<Component, Component>();
        foreach (var namedComponentEntry in usedPackage.ComponentIndex)
        {
            var name = namedComponentEntry.Key;
            var oldC = namedComponentEntry.Value;
            var oldV = oldC.Visibility;
            var newV = Visibility.Undefined;
            if (overrides.Contains(name) && oldC.Actor is not Mode)
            {
                newV = Visibility.Hidden;
            }
            else
            {
                var acceptedVisibility = ExplicitAcceptedVisibility(name, acceptors);
                if (acceptedVisibility != Visibility.Undefined)
                {
                    if (!XSLAccept.IsCompatible(oldV, acceptedVisibility))
                    {
                        throw new XPathException("Cannot accept a " + Err.DescribeVisibility(oldV) +
                                                 " component (" + name + ") from package " + usedPackage.PackageName
                                                 + " with visibility " + Err.DescribeVisibility(acceptedVisibility), "XTSE3040")
                            .MaybeWithLocation(oldC.Actor.Location);
                    }
                    newV = acceptedVisibility;
                }
                else
                {
                    acceptedVisibility = WildcardAcceptedVisibility(name, acceptors);
                    if (acceptedVisibility != Visibility.Undefined && XSLAccept.IsCompatible(oldV, acceptedVisibility))
                    {
                        newV = acceptedVisibility;
                    }
                }
                if (newV == Visibility.Undefined)
                {
                    newV = oldV is Visibility.Public or Visibility.Final ? Visibility.Private : Visibility.Hidden;
                }
            }
            var newC = Component.MakeComponent(oldC.Actor, newV, VisibilityProvenance.Derived, this, oldC.DeclaringPackage);
            correspondence[oldC] = newC;
            newC.BaseComponent = oldC;
            if (overrides.Contains(name))
            {
                _overriddenComponents[name] = newC;
                if (newV != Visibility.Abstract)
                {
                    _abstractComponents.Remove(name);
                }
            }
            if (newC.Visibility == Visibility.Hidden)
            {
                _hiddenComponents.Add(newC);
            }
            else if (ComponentIndex.ContainsKey(name))
            {
                if (oldC.Actor is not Mode)
                {
                    throw new XPathException("Duplicate " + name, "XTSE3050").WithLocation(oldC.Actor.Location);
                }
            }
            else
            {
                ComponentIndex[name] = newC;
                if (oldC.Actor is Mode && oldV is Visibility.Public or Visibility.Final)
                {
                    var existing = RuleManager!.ObtainMode(name.ComponentName, false);
                    if (existing is not null)
                    {
                        throw new XPathException("Duplicate " + name, "XTSE3050").WithLocation(oldC.Actor.Location);
                    }
                }
            }
            if (newC.Actor is Mode && overrides.Contains(name) && newC.Visibility != Visibility.Hidden)
            {
                AddCompletionAction(() =>
                {
                    var oldBindings = newC.BaseComponent.ComponentBindings;
                    var newBindings = newC.ComponentBindings;
                    for (var i = 0; i < oldBindings.Count; i++)
                    {
                        var name12 = oldBindings[i].SymbolicName;
                        Component? target;
                        if (overrides.Contains(name12))
                        {
                            target = GetComponent(name12)
                                ?? throw new InvalidOperationException("We know there's an override for " + name12 + ", but we can't find it");
                        }
                        else if (!correspondence.TryGetValue(oldBindings[i].Target, out target))
                        {
                            throw new InvalidOperationException("Saxon can't find the new component corresponding to " + name12);
                        }
                        newBindings[i] = new ComponentBinding(name12, target);
                    }
                });
            }
            else
            {
                AddCompletionAction(() =>
                {
                    var oldBindings = newC.BaseComponent.ComponentBindings;
                    var newBindings = new List<ComponentBinding>(oldBindings.Count);
                    MakeNewComponentBindings(overrides, correspondence, oldBindings, newBindings);
                    newC.ComponentBindings = newBindings;
                });
            }
        }
        foreach (var oldC in usedPackage._hiddenComponents)
        {
            var newC = Component.MakeComponent(oldC.Actor, Visibility.Hidden, VisibilityProvenance.Derived, this, oldC.DeclaringPackage);
            correspondence[oldC] = newC;
            newC.BaseComponent = oldC;
            _hiddenComponents.Add(newC);
            AddCompletionAction(() =>
            {
                var oldBindings = newC.BaseComponent.ComponentBindings;
                var newBindings = new List<ComponentBinding>(oldBindings.Count);
                MakeNewComponentBindings(overrides, correspondence, oldBindings, newBindings);
                newC.ComponentBindings = newBindings;
            });
        }
        if (usedPackage.CreatesSecondaryResultDocuments)
        {
            CreatesSecondaryResultDocuments = true;
        }
    }

    private void MakeNewComponentBindings(ISet<SymbolicName> overrides, Dictionary<Component, Component> correspondence,
                                          IList<ComponentBinding> oldBindings, List<ComponentBinding> newBindings)
    {
        foreach (var oldBinding in oldBindings)
        {
            var name = oldBinding.SymbolicName;
            Component? target;
            if (overrides.Contains(name))
            {
                target = GetComponent(name)
                    ?? throw new InvalidOperationException("We know there's an override for " + name + ", but we can't find it");
            }
            else if (!correspondence.TryGetValue(oldBinding.Target, out target))
            {
                throw new InvalidOperationException("Saxon can't find the new component corresponding to " + name);
            }
            newBindings.Add(new ComponentBinding(name, target));
        }
    }

    private static Visibility ExplicitAcceptedVisibility(SymbolicName name, IList<XSLAccept> acceptors)
    {
        foreach (var acceptor in acceptors)
        {
            foreach (var test in acceptor.ExplicitComponentTests)
            {
                if (test.Matches(name))
                {
                    return acceptor.Visibility;
                }
            }
        }
        return Visibility.Undefined;
    }

    private static Visibility WildcardAcceptedVisibility(SymbolicName name, IList<XSLAccept> acceptors)
    {
        var vis = Visibility.Undefined;
        foreach (var acceptor in acceptors)
        {
            foreach (var test in acceptor.WildcardComponentTests)
            {
                if (test.IsPartialWildcard && test.Matches(name))
                {
                    vis = acceptor.Visibility;
                }
            }
        }
        if (vis != Visibility.Undefined)
        {
            return vis;
        }
        foreach (var acceptor in acceptors)
        {
            foreach (var test in acceptor.WildcardComponentTests)
            {
                if (test.Matches(name))
                {
                    vis = acceptor.Visibility;
                }
            }
        }
        return vis;
    }

    /// <summary>Records a component in a used package that is overridden.</summary>
    /// <param name="comp">The component.</param>
    public void AddOverriddenComponent(Component comp) =>
        _overriddenComponents[(comp ?? throw new ArgumentNullException(nameof(comp))).Actor.SymbolicName] = comp;

    /// <summary>
    /// Makes the function library used while compiling: XSLT's functions, the package's
    /// functions that override extension functions, the built-in extension functions,
    /// constructor functions, XQuery functions (<c>saxon:import-query</c>), and the package's
    /// other functions.
    /// </summary>
    public void CreateFunctionLibrary()
    {
        var functionLibrary = new FunctionLibraryList();
        functionLibrary.AddFunctionLibrary(Configuration.GetXsltFunctionSet(HostLanguageVersion));
        functionLibrary.AddFunctionLibrary(new StylesheetFunctionLibrary(this, true));
        functionLibrary.AddFunctionLibrary(Configuration.GetBuiltInExtensionLibraryList(HostLanguageVersion == 40 ? 40 : 31));
        functionLibrary.AddFunctionLibrary(new ConstructorFunctionLibrary(Configuration));
        XQueryFunctionLibrary = new XQueryFunctionLibrary(Configuration);
        functionLibrary.AddFunctionLibrary(XQueryFunctionLibrary);
        functionLibrary.AddFunctionLibrary(Configuration.IntegratedFunctionLibrary);
        functionLibrary.AddFunctionLibrary(XSLOriginalLibrary.Instance);
        functionLibrary.AddFunctionLibrary(new StylesheetFunctionLibrary(this, false));
        FunctionLibrary = functionLibrary;
    }

    /// <summary>The function library, once made.</summary>
    public FunctionLibraryList? FunctionLibrary { get; private set; }

    /// <summary>
    /// The library of the functions this package exposes: those whose visibility is public or
    /// final (Java <c>getPublicFunctions()</c>).
    /// </summary>
    public IFunctionLibrary PublicFunctions => new PublicStylesheetFunctionLibrary(FunctionLibrary!);

    /// <summary>The XQuery functions imported with <c>saxon:import-query</c>.</summary>
    public XQueryFunctionLibrary? XQueryFunctionLibrary { get; private set; }

    /// <summary>Sets the function libraries for run time.</summary>
    /// <param name="library">The whole library, or null to keep the one used while compiling.</param>
    /// <param name="overriding">The functions that override extension functions.</param>
    /// <param name="underriding">The other functions.</param>
    public void SetFunctionLibraryDetails(FunctionLibraryList? library, ExecutableFunctionLibrary overriding,
                                          ExecutableFunctionLibrary underriding)
    {
        if (library is not null)
        {
            FunctionLibrary = library;
        }
        _overriding = overriding;
        _underriding = underriding;
    }

    /// <summary>
    /// The function with a name and arity (with arity -1, the first with the name), counting a
    /// reference to it; or null.
    /// </summary>
    /// <param name="name">The name and arity.</param>
    public UserFunction? GetFunction(SymbolicName.F name)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        if (name.Arity == -1)
        {
            const int maximumArity = 20;
            for (var a = 0; a < maximumArity; a++)
            {
                var uf = GetFunction(new SymbolicName.F(name.ComponentName, a));
                if (uf is not null)
                {
                    uf.IncrementReferenceCount();
                    return uf;
                }
            }
            return null;
        }
        if (ComponentIndex.TryGetValue(name, out var component))
        {
            var uf = (UserFunction)component.Actor;
            uf.IncrementReferenceCount();
            return uf;
        }
        return null;
    }

    /// <summary>Whether unused functions are kept (because <c>function-available()</c> or a dynamic call might need them).</summary>
    public bool IsRetainUnusedFunctions { get; private set; }

    /// <summary>Keeps unused functions.</summary>
    public void SetRetainUnusedFunctions() => IsRetainUnusedFunctions = true;

    /// <summary>Copies what a transformation needs of the package into the compiled stylesheet.</summary>
    /// <param name="pss">The compiled stylesheet.</param>
    public void UpdatePreparedStylesheet(PreparedStylesheet pss)
    {
        if (pss is null)
        {
            throw new ArgumentNullException(nameof(pss));
        }
        foreach (var entry in ComponentIndex)
        {
            if (entry.Value.Visibility == Visibility.Abstract)
            {
                _abstractComponents[entry.Key] = entry.Value;
            }
        }
        pss.TopLevelPackage = this;
        if (IsSchemaAware)
        {
            pss.IsSchemaAware = true;
        }
        pss.HostLanguage = HostLanguage.XSLT;

        var libraryList = new FunctionLibraryList();
        foreach (var lib in FunctionLibrary!.LibraryList)
        {
            if (lib is StylesheetFunctionLibrary sfl)
            {
                libraryList.AddFunctionLibrary(sfl.IsOverrideExtensionFunction ? _overriding! : _underriding!);
            }
            else
            {
                libraryList.AddFunctionLibrary(lib);
            }
        }
        pss.FunctionLibrary = libraryList;

        if (!pss.CreatesSecondaryResult)
        {
            pss.CreatesSecondaryResult = MayCreateSecondaryResultDocuments();
        }
        pss.SetDefaultOutputProperties(_defaultOutputProperties ?? new OutputProperties());
        foreach (var entry in _namedOutputProperties)
        {
            pss.SetOutputProperties(entry.Key, entry.Value);
        }
        if (CharacterMapIndex is not null)
        {
            foreach (var cm in CharacterMapIndex)
            {
                pss.CharacterMapIndex.PutCharacterMap(cm.Name, cm);
            }
        }
        pss.RuleManager = RuleManager;
        foreach (var comp in ComponentIndex.Values)
        {
            if (comp.Actor is NamedTemplate t)
            {
                pss.PutNamedTemplate(t.TemplateName!, t);
            }
        }
        pss.SetComponentIndex(ComponentIndex);
        foreach (var comp in ComponentIndex.Values)
        {
            if (comp.Actor is GlobalParam gv)
            {
                pss.RegisterGlobalParameter(gv);
            }
        }
        if (ContextItemRequirements is not null)
        {
            pss.GlobalContextRequirement = ContextItemRequirements;
        }
    }

    private bool MayCreateSecondaryResultDocuments()
    {
        if (CreatesSecondaryResultDocuments)
        {
            return true;
        }
        foreach (var p in _usedPackages)
        {
            if (p.MayCreateSecondaryResultDocuments())
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>The abstract components of the package.</summary>
    public IReadOnlyDictionary<SymbolicName, Component> AbstractComponents => _abstractComponents;

    /// <summary>
    /// Checks that the package has no abstract components (with no overriding component), so
    /// that it can be run.
    /// </summary>
    /// <exception cref="XPathException">It has some (XTSE3080).</exception>
    public void CheckForAbstractComponents()
    {
        foreach (var entry in ComponentIndex)
        {
            if (entry.Value.Visibility == Visibility.Abstract && entry.Value.ContainingPackage == this)
            {
                _abstractComponents[entry.Key] = entry.Value;
            }
        }
        if (_abstractComponents.Count > 0)
        {
            var buff = new System.Text.StringBuilder(256);
            ILocation? loc = null;
            var count = 0;
            foreach (var entry in _abstractComponents)
            {
                loc ??= entry.Value.Actor.Location;
                if (count++ > 0)
                {
                    buff.Append(", ");
                }
                buff.Append(entry.Key);
                if (buff.Length > 300)
                {
                    buff.Append(" ...");
                    break;
                }
            }
            var err = new XPathException("The package is not executable, because it contains abstract components: " + buff, "XTSE3080");
            err.MaybeSetLocation(loc);
            throw err;
        }
    }

    /// <summary>Whether streamable constructs fall back to non-streaming evaluation (always, in Saxon-HE).</summary>
    public static bool IsFallbackToNonStreaming => true;
}
