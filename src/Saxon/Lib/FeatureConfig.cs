// Ported from net/sf/saxon/lib/FeatureConfig.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


namespace Saxon.Lib;

/// <summary>Where a feature is set in a configuration file, if it can be. (Java <c>FeatureConfig</c>.)</summary>
public sealed class FeatureConfig
{
    /// <summary>A feature that can't be set in a configuration file.</summary>
    public FeatureConfig()
    {
    }

    /// <summary>A feature set by an attribute of a section of a configuration file.</summary>
    /// <param name="section">The section (element) name.</param>
    /// <param name="attribute">The attribute name.</param>
    public FeatureConfig(string section, string attribute)
    {
        IsConfiguredThroughFile = true;
        Section = section;
        Attribute = attribute;
    }

    /// <summary>Whether a configuration file can set the feature.</summary>
    public bool IsConfiguredThroughFile { get; }

    /// <summary>The section of the configuration file, or null.</summary>
    public string? Section { get; }

    /// <summary>The attribute of the section, or null.</summary>
    public string? Attribute { get; }
}
