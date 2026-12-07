// Ported from net/sf/saxon/lib/LocalizerFactory.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Lib;

/// <summary>Makes numberers for languages other than English (none are built in to Saxon-HE).</summary>
public abstract class LocalizerFactory
{
    /// <summary>Sets properties for a language (no action by default).</summary>
    /// <param name="lang">The language.</param>
    /// <param name="properties">The properties.</param>
    public virtual void SetLanguageProperties(string lang, IDictionary<string, string> properties)
    {
        // no action
    }

    /// <summary>A numberer for a language and country, or null to use English.</summary>
    /// <param name="language">The language, or null.</param>
    /// <param name="country">The country, or null.</param>
    public abstract INumberer? GetNumberer(string? language, string? country);

    /// <summary>A copy of the factory (this one, by default).</summary>
    public virtual LocalizerFactory Copy() => this;
}
