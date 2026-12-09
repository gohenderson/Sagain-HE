// Ported from net/sf/saxon/tree/linked/ElementImpl.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Saxon.Api;
using Saxon.Event;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Pattern;
using Saxon.Pattern.NodeTest;
using Saxon.Str;
using Saxon.Tree.Util;
using Saxon.Type;
using Saxon.Type.GNode;
using Saxon.Value;

namespace Saxon.Tree.Linked;

/// <summary>
/// An element of the linked tree, with its name, type, attributes and in-scope namespaces.
/// The stylesheet compiler's element classes derive from it. (Java <c>ElementImpl</c>.)
/// </summary>
public class ElementImpl : ParentNodeImpl, INamespaceResolver
{
    private INodeName? _nodeName;
    private ISchemaType _type = Untyped.Instance;
    private IAttributeMap _attributeMap = EmptyAttributeMap.Instance; // this excludes namespace attributes
    private NamespaceMap _namespaceMap = NamespaceMap.Empty;

    /// <summary>An element with no name yet: call <see cref="Initialize"/>.</summary>
    public ElementImpl()
    {
    }

    /// <summary>Replaces the attributes.</summary>
    /// <param name="attributes">The new attributes.</param>
    public override void SetAttributes(IAttributeMap attributes) =>
        _attributeMap = attributes ?? throw new ArgumentNullException(nameof(attributes));

    /// <summary>Sets the element's name.</summary>
    /// <param name="name">The name.</param>
    public void SetNodeName(INodeName name) => _nodeName = name;

    /// <summary>Sets up the element when the builder makes it (Java <c>initialise</c>).</summary>
    /// <param name="elemName">The element's name.</param>
    /// <param name="elementType">Its type annotation.</param>
    /// <param name="atts">Its attributes.</param>
    /// <param name="parent">Its parent (a document or element of the linked tree).</param>
    /// <param name="sequenceNumber">Its number in document order, or -1.</param>
    public virtual void Initialize(INodeName elemName, ISchemaType elementType, IAttributeMap atts, INodeInfo parent,
        int sequenceNumber)
    {
        _nodeName = elemName;
        _type = elementType;
        RawParent = (ParentNodeImpl)parent;
        RawSequenceNumber = sequenceNumber;
        _attributeMap = atts;
    }

    /// <summary>The element's name.</summary>
    public override INodeName? NodeName => _nodeName;

    /// <summary>Records where the element is in its source document.</summary>
    /// <param name="systemId">The system identifier.</param>
    /// <param name="line">The line number.</param>
    /// <param name="column">The column number.</param>
    public void SetLocation(string? systemId, int line, int column)
    {
        var root = RawParent!.PhysicalRoot!;
        root.SetLineAndColumn(RawSequenceNumber, line, column);
        root.SetSystemId(RawSequenceNumber, systemId);
    }

    /// <summary>
    /// The system identifier of the entity the element is in (null if it is in no document);
    /// setting it sets it for this element and those after it.
    /// </summary>
    public override string? SystemId
    {
        get => PhysicalRoot?.GetSystemId(RawSequenceNumber);
        set => PhysicalRoot!.SetSystemId(RawSequenceNumber, value);
    }

    /// <summary>The root of the tree: the document node, or this element if it is the top of a tree with none.</summary>
    public override INodeInfo Root
    {
        get
        {
            var up = RawParent;
            if (up is null || (up is DocumentImpl doc && doc.IsImaginary))
            {
                return this;
            }
            return up.Root;
        }
    }

    /// <summary>The base URI, from <c>xml:base</c> and the entity the element is in.</summary>
    public override string? BaseUri =>
        Navigator.GetBaseUri(this, n => PhysicalRoot!.IsTopWithinEntity((ElementImpl)n));

    /// <summary>Whether the element is nilled.</summary>
    public override bool IsNilled => PhysicalRoot!.IsNilledElement(this);

    /// <summary>Sets the type annotation.</summary>
    /// <param name="type">The type.</param>
    public override void SetTypeAnnotation(ISchemaType type) =>
        _type = type ?? throw new ArgumentNullException(nameof(type));

    /// <summary>Marks the element as nilled.</summary>
    public void SetNilled() => PhysicalRoot!.AddNilledElement(this);

    /// <summary>The type annotation.</summary>
    public override ISchemaType? SchemaType => _type;

    /// <summary>The line number, or -1 if line numbers aren't kept.</summary>
    public override int LineNumber
    {
        get
        {
            var root = PhysicalRoot;
            return root is null ? -1 : root.GetLineNumber(RawSequenceNumber);
        }
    }

    /// <summary>The column number, or -1 if line numbers aren't kept.</summary>
    public override int ColumnNumber
    {
        get
        {
            var root = PhysicalRoot;
            return root is null ? -1 : root.GetColumnNumber(RawSequenceNumber);
        }
    }

    /// <summary>
    /// Appends an ID unique to this element: the document's ID, "e" and the sequence number;
    /// or, for an element added after the tree was built, the parent's ID, "f" and the
    /// position among its siblings.
    /// </summary>
    /// <param name="buffer">The buffer.</param>
    public override void GenerateId(StringBuilder buffer)
    {
        if (buffer is null)
        {
            throw new ArgumentNullException(nameof(buffer));
        }
        var sequence = RawSequenceNumber;
        if (sequence >= 0)
        {
            PhysicalRoot!.GenerateId(buffer);
            buffer.Append('e');
            buffer.Append(sequence);
        }
        else
        {
            RawParent!.GenerateId(buffer);
            buffer.Append('f');
            buffer.Append(SiblingPosition);
        }
    }

    /// <summary><see cref="SaxonType.Element"/>.</summary>
    public sealed override int NodeKind => SaxonType.Element;

    /// <summary>The attributes.</summary>
    public override IAttributeMap Attributes() => _attributeMap;

    /// <summary>The attributes that satisfy the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public override ISequenceIterator IterateAttributeAxis(INodePredicate? predicate)
    {
        if (_attributeMap is AttributeMapWithIdentity withIdentity)
        {
            return Navigator.Filter(withIdentity.IterateAttributes(this), predicate);
        }
        return new AttributeAxisIterator(this, predicate);
    }

    /// <summary>Copies the element and its subtree to a receiver.</summary>
    /// <param name="receiver">The receiver.</param>
    /// <param name="copyOptions">Which namespaces and types to copy (<see cref="CopyOptions"/>).</param>
    /// <param name="location">The location to give the copies.</param>
    /// <exception cref="Trans.XPathException">A namespace-sensitive value would be copied without its namespaces (XTTE0950, XQTY0086).</exception>
    public override void Copy(IReceiver receiver, int copyOptions, ILocation location)
    {
        if (receiver is null)
        {
            throw new ArgumentNullException(nameof(receiver));
        }
        var copyTypes = CopyOptions.Includes(copyOptions, CopyOptions.TypeAnnotations);
        var copyForUpdate = CopyOptions.Includes(copyOptions, CopyOptions.ForUpdate);
        var typeCode = copyTypes ? SchemaType! : Untyped.Instance;
        var informee = receiver.PipelineConfiguration.CopyInformee;
        if (informee is not null)
        {
            if (informee(this) is ILocation loc)
            {
                location = loc;
            }
        }

        NamespaceMap nsMap;
        var gatherAttributeNamespaces = false;
        if (CopyOptions.Includes(copyOptions, CopyOptions.AllNamespaces))
        {
            nsMap = AllNamespaces!;
        }
        else
        {
            nsMap = NamespaceMap.Of(Prefix, NamespaceUri);
            gatherAttributeNamespaces = true;
        }

        var disallowNamespaceSensitiveContent =
            ((copyOptions & CopyOptions.TypeAnnotations) != 0) && ((copyOptions & CopyOptions.AllNamespaces) == 0);
        if (copyTypes && disallowNamespaceSensitiveContent)
        {
            try
            {
                CheckNotNamespaceSensitiveElement(SchemaType!);
            }
            catch (CopyNamespaceSensitiveException e)
            {
                throw e.WithErrorCode(receiver.PipelineConfiguration.IsXslt ? "XTTE0950" : "XQTY0086");
            }
        }

        var atts = new List<AttributeInfo>(Attributes().Count);
        foreach (var att in Attributes())
        {
            ISimpleType attributeType = BuiltInAtomicType.UntypedAtomic;
            if (copyTypes)
            {
                attributeType = att.Type;
                if (disallowNamespaceSensitiveContent)
                {
                    try
                    {
                        CheckNotNamespaceSensitiveAttribute(attributeType, att);
                    }
                    catch (CopyNamespaceSensitiveException e)
                    {
                        throw e.WithErrorCode(receiver.PipelineConfiguration.IsXslt ? "XTTE0950" : "XQTY0086");
                    }
                }
            }
            atts.Add(new AttributeInfo(att.NodeName, attributeType, att.Value, att.Location, 0));
            if (gatherAttributeNamespaces && att.NodeName.Prefix.Length != 0)
            {
                nsMap = nsMap.Put(att.NodeName.Prefix, att.NodeName.NamespaceUri);
            }
        }

        var receiverOptions = ReceiverOption.BequeathInheritedNamespacesOnly | ReceiverOption.NamespaceOk;
        if (copyForUpdate)
        {
            receiverOptions |= ReceiverOption.MutableTree;
        }
        receiver.StartElement(NameOfNode.MakeName(this), typeCode, SequenceTool.AttributeMapFromList(atts),
            nsMap, location, receiverOptions);

        // output the children
        var next = FirstChild;
        while (next is not null)
        {
            next.Copy(receiver, copyOptions, location);
            next = next.NextSibling;
        }

        receiver.EndElement();
    }

    /// <summary>
    /// Throws if an element's type is namespace-sensitive (a QName or NOTATION, or a list or
    /// union whose value contains one), for a copy that keeps types but not namespaces.
    /// </summary>
    /// <param name="type">The element's type.</param>
    /// <exception cref="CopyNamespaceSensitiveException">It is.</exception>
    protected void CheckNotNamespaceSensitiveElement(ISchemaType type)
    {
        if (type is ISimpleType simple && simple.IsNamespaceSensitive)
        {
            if (type.IsAtomicType)
            {
                throw new CopyNamespaceSensitiveException("Cannot copy QName or NOTATION values without copying namespaces");
            }
            // For a union or list type, we need to check whether the actual value is namespace-sensitive
            var value = Atomize();
            foreach (var val in value)
            {
                if (val.PrimitiveType.IsNamespaceSensitive)
                {
                    throw new CopyNamespaceSensitiveException("Cannot copy QName or NOTATION values without copying namespaces");
                }
            }
        }
    }

    private void CheckNotNamespaceSensitiveAttribute(ISimpleType type, AttributeInfo att)
    {
        if (type.IsNamespaceSensitive)
        {
            if (type.IsAtomicType)
            {
                throw new CopyNamespaceSensitiveException("Cannot copy QName or NOTATION values without copying namespaces");
            }
            // For a union or list type, we need to check whether the actual value is namespace-sensitive
            var value = type.GetTypedValue(att.XdmStringValue.UnicodeStringValue, _namespaceMap,
                Configuration.ConversionRules);
            foreach (var val in value)
            {
                if (val.PrimitiveType.IsNamespaceSensitive)
                {
                    throw new CopyNamespaceSensitiveException("Cannot copy QName or NOTATION values without copying namespaces");
                }
            }
        }
    }

    /// <summary>
    /// Deletes the element, and takes it and its descendants out of the document's indexes.
    /// </summary>
    /// <remarks>
    /// The Java takes the deleted element's own ID attributes out of the ID index once for
    /// each element in its subtree, and the descendants' never, so <c>id()</c> still finds a
    /// deleted descendant; here each element's own are taken out (SAXON-BUGS.md, bug 74).
    /// </remarks>
    public override void Delete()
    {
        // Note: Deleting an element can also delete descendant namespace nodes, attributes and
        // ID values
        var root = PhysicalRoot;
        base.Delete();
        if (root is not null)
        {
            var iter = IterateDescendantOrSelfAxis(NodeKindType.Element);
            while (true)
            {
                var n = (ElementImpl?)iter.Next();
                if (n is null)
                {
                    break;
                }
                foreach (var att in n._attributeMap)
                {
                    if (att.IsId)
                    {
                        root.DeregisterId(att.Value);
                    }
                }
                root.DeIndex(n);
            }
        }
    }

    /// <summary>Renames the element, adding a namespace binding for the new name if one is needed.</summary>
    /// <param name="newName">The new name.</param>
    /// <param name="inherit">Whether a namespace added for the name is inherited by the children.</param>
    /// <exception cref="ArgumentException">The new name's prefix is bound to another namespace.</exception>
    public override void Rename(INodeName newName, bool inherit)
    {
        if (newName is null)
        {
            throw new ArgumentNullException(nameof(newName));
        }
        var prefix = newName.Prefix;
        var uri = newName.NamespaceUri;
        var ns = new NamespaceBinding(prefix, uri);
        var uc = GetUriForPrefix(prefix, true) ?? NamespaceUri.Null;
        if (!uc.Equals(uri))
        {
            if (uc.IsEmpty)
            {
                AddNamespace(ns, inherit);
            }
            else
            {
                throw new ArgumentException("Namespace binding of new name conflicts with existing namespace binding");
            }
        }
        _nodeName = newName;
    }

    /// <summary>Adds a namespace binding, and passes it down to the children if asked.</summary>
    /// <param name="binding">The binding.</param>
    /// <param name="inherit">Whether the children inherit it.</param>
    /// <exception cref="ArgumentException">It undeclares a namespace, or conflicts with a binding the element has.</exception>
    public override void AddNamespace(NamespaceBinding binding, bool inherit)
    {
        if (binding is null)
        {
            throw new ArgumentNullException(nameof(binding));
        }
        if (binding.NamespaceUri.IsEmpty)
        {
            throw new ArgumentException("Cannot add a namespace undeclaration");
        }
        var existing = _namespaceMap.GetNamespaceUri(binding.Prefix);
        if (existing is not null)
        {
            if (!existing.Equals(binding.NamespaceUri))
            {
                throw new ArgumentException("New namespace conflicts with existing namespace binding");
            }
        }
        else
        {
            var oldMap = _namespaceMap;
            _namespaceMap = _namespaceMap.Put(binding.Prefix, binding.NamespaceUri);
            if (inherit && !ReferenceEquals(_namespaceMap, oldMap))
            {
                foreach (var child in Children(NodeKindType.Element))
                {
                    ((ElementImpl)child).InheritParentNamespaces(binding, oldMap, _namespaceMap);
                }
            }
        }
    }

    private void InheritParentNamespaces(NamespaceBinding binding, NamespaceMap oldParentMap, NamespaceMap newParentMap)
    {
        var oldMap = _namespaceMap;
        if (oldMap.GetUriForPrefix(binding.Prefix, false) is null)
        {
            if (ReferenceEquals(_namespaceMap, oldParentMap))
            {
                _namespaceMap = newParentMap;
            }
            else
            {
                _namespaceMap = _namespaceMap.Put(binding.Prefix, binding.NamespaceUri);
            }
            foreach (var child in Children(NodeKindType.Element))
            {
                ((ElementImpl)child).InheritParentNamespaces(binding, oldMap, _namespaceMap);
            }
        }
    }

    /// <summary>Replaces the children with a single text node (none, for an empty value).</summary>
    /// <param name="stringValue">The new value.</param>
    public override void ReplaceStringValue(UnicodeString stringValue)
    {
        if (stringValue is null)
        {
            throw new ArgumentNullException(nameof(stringValue));
        }
        if (stringValue.IsEmpty)
        {
            SetChildren(null);
        }
        else
        {
            var text = new TextImpl(stringValue);
            text.RawParent = this;
            SetChildren(text);
        }
    }

    /// <summary>Replaces the attribute at a position (or adds one at the end).</summary>
    /// <param name="index">The position.</param>
    /// <param name="attInfo">The attribute.</param>
    public void SetAttributeInfo(int index, AttributeInfo attInfo)
    {
        var attMap = PrepareAttributesForUpdate();
        attMap = attMap.Set(index, attInfo);
        SetAttributes(attMap);
    }

    private AttributeMapWithIdentity PrepareAttributesForUpdate()
    {
        if (Attributes() is AttributeMapWithIdentity withIdentity)
        {
            return withIdentity;
        }
        var newAtts = new AttributeMapWithIdentity(Attributes().AsList());
        SetAttributes(newAtts);
        return newAtts;
    }

    /// <summary>Adds an attribute, with a namespace binding for its name if one is needed.</summary>
    /// <param name="name">The attribute's name.</param>
    /// <param name="attType">Its type annotation.</param>
    /// <param name="value">Its string value.</param>
    /// <param name="properties">Receiver options: <see cref="ReceiverOption.IsId"/> registers it as an ID.</param>
    /// <param name="inheritNamespaces">Whether a namespace added for its name is inherited by the children.</param>
    /// <exception cref="InvalidOperationException">The name's prefix is bound to another namespace.</exception>
    public override void AddAttribute(INodeName name, ISimpleType attType, string value, int properties,
        bool inheritNamespaces)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        var atts = PrepareAttributesForUpdate();
        atts = atts.Add(new AttributeInfo(name, attType, value, Loc.None, ReceiverOption.None));
        SetAttributes(atts);
        if (!name.HasUri(NamespaceUri.Null))
        {
            // The new attribute name is in a namespace
            var binding = name.NamespaceBinding;
            var prefix = binding.Prefix;
            var uc = GetUriForPrefix(prefix, false);
            if (uc is null)
            {
                // The namespace is not already declared on the element
                AddNamespace(binding, inheritNamespaces);
            }
            else if (!uc.Equals(binding.NamespaceUri))
            {
                throw new InvalidOperationException(
                    "Namespace binding of new name conflicts with existing namespace binding");
            }
        }
        if (ReceiverOption.Contains(properties, ReceiverOption.IsId))
        {
            var root = PhysicalRoot;
            root?.RegisterId(this, Whitespace.Trim(value));
        }
    }

    /// <summary>Removes one of this element's attributes; does nothing for any other node.</summary>
    /// <param name="attribute">The attribute node.</param>
    public override void RemoveAttribute(INodeInfo attribute)
    {
        if (attribute is not AttributeImpl att)
        {
            return; // no action
        }
        var index = att.SiblingPosition;
        var info = Attributes()[index];
        var atts = PrepareAttributesForUpdate();
        atts = atts.Remove(index);
        SetAttributes(atts);
        if (index >= 0 && info.IsId)
        {
            var root = PhysicalRoot!;
            root.DeregisterId(info.Value);
        }
        att.RawParent = null;
    }

    /// <summary>Removes a namespace binding the element's name and attributes don't use.</summary>
    /// <param name="prefix">The prefix.</param>
    /// <exception cref="InvalidOperationException">The element's name or an attribute's uses the prefix.</exception>
    public override void RemoveNamespace(string prefix)
    {
        if (prefix is null)
        {
            throw new ArgumentNullException(nameof(prefix));
        }
        if (prefix == Prefix)
        {
            throw new InvalidOperationException("Cannot remove binding of namespace prefix used on the element name");
        }
        foreach (var att in _attributeMap)
        {
            if (att.NodeName.Prefix == prefix)
            {
                throw new InvalidOperationException(
                    "Cannot remove binding of namespace prefix used on an existing attribute name");
            }
        }
        _namespaceMap = _namespaceMap.Remove(prefix);
    }

    /// <summary>Adds a namespace binding (not passed to the children).</summary>
    /// <param name="prefix">The prefix.</param>
    /// <param name="uri">The namespace.</param>
    /// <exception cref="InvalidOperationException">The prefix is bound to another namespace.</exception>
    public override void AddNamespace(string prefix, NamespaceUri uri)
    {
        var existingUri = _namespaceMap.GetNamespaceUri(prefix);
        if (existingUri is null)
        {
            _namespaceMap = _namespaceMap.Put(prefix, uri);
        }
        else if (!existingUri.Equals(uri))
        {
            throw new InvalidOperationException("New namespace binding conflicts with existing namespace binding");
        }
    }

    /// <summary>Sets the type annotation to xs:anyType, and removes the ancestors' too.</summary>
    public override void RemoveTypeAnnotation()
    {
        if (!ReferenceEquals(SchemaType, Untyped.Instance))
        {
            _type = AnyType.Instance;
            RawParent!.RemoveTypeAnnotation();
        }
    }

    /// <summary>Sets the in-scope namespaces.</summary>
    /// <param name="map">The namespaces.</param>
    public void SetNamespaceMap(NamespaceMap map) => _namespaceMap = map ?? throw new ArgumentNullException(nameof(map));

    /// <summary>The namespace bound to a prefix in scope on the element, or null if there is none.</summary>
    /// <param name="prefix">The prefix ("" for the default namespace).</param>
    /// <param name="useDefault">Whether "" means the default namespace (otherwise no namespace).</param>
    public NamespaceUri? GetUriForPrefix(string prefix, bool useDefault)
    {
        if (prefix is null)
        {
            throw new ArgumentNullException(nameof(prefix));
        }
        if (prefix.Length == 0)
        {
            return useDefault ? _namespaceMap.DefaultNamespace : NamespaceUri.Null;
        }
        return _namespaceMap.GetNamespaceUri(prefix);
    }

    /// <summary>The prefixes of the in-scope namespaces.</summary>
    public IEnumerable<string> Prefixes() => _namespaceMap.Prefixes();

    /// <summary>Whether a namespace is in scope on the element, under any prefix.</summary>
    /// <param name="uri">The namespace.</param>
    public bool IsInScopeNamespace(NamespaceUri uri)
    {
        foreach (var b in _namespaceMap)
        {
            if (b.NamespaceUri.Equals(uri))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>The namespace bindings of the element: all of those in scope.</summary>
    /// <param name="buffer">Not used.</param>
    public override NamespaceBinding[]? GetDeclaredNamespaces(NamespaceBinding[]? buffer) => [.. _namespaceMap];

    /// <summary>
    /// Gives an element just inserted under another element the namespaces of its new parent,
    /// if it is to inherit them.
    /// </summary>
    /// <param name="inherit">Whether it inherits them.</param>
    protected internal void FixupInsertedNamespaces(bool inherit)
    {
        if (RawParent!.NodeKind == SaxonType.Document)
        {
            return;
        }
        var parent = (ElementImpl)RawParent;
        var parentNamespaces = parent._namespaceMap;
        if (inherit)
        {
            DeepAddNamespaces(parentNamespaces);
        }
    }

    private void DeepAddNamespaces(NamespaceMap inheritedNamespaces)
    {
        var childNamespaces = _namespaceMap;
        foreach (var binding in inheritedNamespaces)
        {
            if (childNamespaces.GetNamespaceUri(binding.Prefix) is null)
            {
                childNamespaces = childNamespaces.Put(binding.Prefix, binding.NamespaceUri);
            }
            else
            {
                inheritedNamespaces = inheritedNamespaces.Remove(binding.Prefix);
            }
        }
        _namespaceMap = childNamespaces;
        foreach (var child in Children(NodePredicateLambda.Of(n => n is ElementImpl)))
        {
            ((ElementImpl)child).DeepAddNamespaces(inheritedNamespaces);
        }
    }

    /// <summary>The in-scope namespaces.</summary>
    public override NamespaceMap? AllNamespaces => _namespaceMap;

    /// <summary>The value of an attribute, or null if the element hasn't got it.</summary>
    /// <param name="uri">The attribute's namespace.</param>
    /// <param name="local">The attribute's local name.</param>
    public override string? GetAttributeValue(NamespaceUri uri, string local) => _attributeMap?.GetValue(uri, local);

    /// <summary>Whether the element has the is-id property (its type is xs:ID, or derived from it, with an NCName value).</summary>
    public override bool IsId
    {
        get
        {
            try
            {
                var type = SchemaType!;
                return type.Fingerprint == StandardNames.XsId
                       || (type.IsIdType && NameChecker.IsValidNCName(UnicodeStringValue.CodePoints()));
            }
            catch (MissingComponentException)
            {
                return false;
            }
        }
    }

    /// <summary>Whether the element has the is-idref property.</summary>
    public override bool IsIdref => IsIdRefNode(this);

    /// <summary>Whether a node of the linked tree has the is-idref property, from its type and typed value.</summary>
    /// <param name="node">The node.</param>
    public static bool IsIdRefNode(NodeImpl node)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        var type = node.SchemaType!;
        try
        {
            if (type.IsIdRefType)
            {
                if (ReferenceEquals(type, BuiltInAtomicType.IdRef))
                {
                    // (and xs:IDREFS in the Java: list types aren't ported yet)
                    return true;
                }
                try
                {
                    foreach (var av in node.Atomize())
                    {
                        if (av.ItemType.IsIdRefType)
                        {
                            return true;
                        }
                    }
                }
                catch (Trans.XPathException)
                {
                    // no action
                }
            }
        }
        catch (MissingComponentException)
        {
            return false;
        }
        return false;
    }
}
