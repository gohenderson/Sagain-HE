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
