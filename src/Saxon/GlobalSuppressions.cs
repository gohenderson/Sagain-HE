// New in the port: suppressions of code analysis rules that apply to a whole namespace.
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Diagnostics.CodeAnalysis;

[assembly: SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Scope = "namespace", Target = "~N:Saxon.Lib", Justification = "The Java package net.sf.saxon.lib; it clashes only with VB's Lib.")]
[assembly: SuppressMessage("Naming", "CA1720:Identifier contains type name", Scope = "namespaceanddescendants", Target = "~N:Saxon.Type", Justification = "Members named for the XSD types they stand for: String for xs:string, Double for xs:double, and so on.")]
[assembly: SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Scope = "namespace", Target = "~N:Saxon.Event", Justification = "The Java package net.sf.saxon.event; it clashes only with VB's Event.")]
[assembly: SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Scope = "member", Target = "~M:Saxon.Om.IAttributeMap.Get(Saxon.Om.INodeName)~Saxon.Om.AttributeInfo", Justification = "The Java AttributeMap.get; it clashes only with VB's Get.")]
[assembly: SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Scope = "member", Target = "~M:Saxon.Om.IAttributeMap.Get(Saxon.Om.NamespaceUri,System.String)~Saxon.Om.AttributeInfo", Justification = "The Java AttributeMap.get; it clashes only with VB's Get.")]
[assembly: SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Scope = "member", Target = "~M:Saxon.Om.ISequenceIterator.Next~Saxon.Om.IItem", Justification = "Saxon's iterator protocol, Java next(); it clashes only with VB's Next.")]
[assembly: SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Scope = "member", Target = "~M:Saxon.Tree.Iter.IAtomicIterator.Next~Saxon.Value.AtomicValue", Justification = "Saxon's iterator protocol, Java next(); it clashes only with VB's Next.")]
[assembly: SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Scope = "member", Target = "~M:Saxon.Tree.Iter.ArrayIterator.Next~Saxon.Om.IItem", Justification = "Saxon's iterator protocol, Java next(); it clashes only with VB's Next.")]
[assembly: SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Scope = "member", Target = "~M:Saxon.Tree.Iter.RangeIterator.Next~Saxon.Value.IntegerValue", Justification = "Saxon's iterator protocol, Java next(); it clashes only with VB's Next.")]
[assembly: SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Scope = "member", Target = "~P:Saxon.Tree.Iter.RangeIterator.Step", Justification = "The Java RangeIterator.getStep; it clashes only with VB's Step.")]
[assembly: SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Scope = "type", Target = "~T:Saxon.Tree.Iter.LookaheadIteratorImpl", Justification = "The Java class name, kept so the port traces to it.")]
[assembly: SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Scope = "type", Target = "~T:Saxon.Tree.Tiny.TinyNodeImpl", Justification = "The Java class name, kept so the port traces to it.")]
[assembly: SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Scope = "type", Target = "~T:Saxon.Tree.Tiny.TinyParentNodeImpl", Justification = "The Java class name, kept so the port traces to it.")]
[assembly: SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Scope = "type", Target = "~T:Saxon.Tree.Tiny.TinyElementImpl", Justification = "The Java class name, kept so the port traces to it.")]
[assembly: SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Scope = "type", Target = "~T:Saxon.Tree.Tiny.TinyDocumentImpl", Justification = "The Java class name, kept so the port traces to it.")]
[assembly: SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Scope = "type", Target = "~T:Saxon.Tree.Tiny.TinyAttributeImpl", Justification = "The Java class name, kept so the port traces to it.")]
[assembly: SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Scope = "type", Target = "~T:Saxon.Tree.Tiny.TinyTextImpl", Justification = "The Java class name, kept so the port traces to it.")]
[assembly: SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Scope = "type", Target = "~T:Saxon.Tree.Tiny.WhitespaceTextImpl", Justification = "The Java class name, kept so the port traces to it.")]
[assembly: SuppressMessage("Naming", "CA1708:Identifiers should differ by more than case", Scope = "type", Target = "~T:Saxon.Tree.Tiny.TinyTree", Justification = "The lower-case names are internal fields named after Saxon's Java fields; no caller outside the library sees both names.")]
[assembly: SuppressMessage("Naming", "CA1708:Identifiers should differ by more than case", Scope = "type", Target = "~T:Saxon.Tree.Tiny.TinyNodeImpl", Justification = "The lower-case names are internal fields named after Saxon's Java fields; no caller outside the library sees both names.")]
