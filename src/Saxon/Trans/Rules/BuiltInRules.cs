// Ported from net/sf/saxon/trans/rules/BuiltInRules.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Trans.Rules;

/// <summary>The actions a built-in template rule can take for an item.</summary>
public enum BuiltInRules
{
    /// <summary>Copy the item and its descendants.</summary>
    DeepCopy,

    /// <summary>Do nothing.</summary>
    DeepSkip,

    /// <summary>Fail with a dynamic error.</summary>
    Fail,

    /// <summary>Copy the item, without its content.</summary>
    ShallowCopy,

    /// <summary>Apply templates to the item's attributes.</summary>
    ApplyTemplatesToAttributes,

    /// <summary>Apply templates to the item's children.</summary>
    ApplyTemplatesToChildren,
}
