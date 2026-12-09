// Ported from net/sf/saxon/lib/FeatureIndex.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


namespace Saxon.Lib;

/// <summary>Finds a feature's data by its name or code. (Java <c>FeatureIndex</c>.)</summary>
public static class FeatureIndex
{
    private static readonly Dictionary<string, FeatureData> ByName =
        FeatureData.FeatureList.ToDictionary(d => d.Uri, StringComparer.Ordinal);

    private static readonly Dictionary<int, FeatureData> ByCode = FeatureData.FeatureList.ToDictionary(d => d.Code);

    /// <summary>The names of all the features, in order.</summary>
    public static IEnumerable<string> Names => ByName.Keys.OrderBy(k => k, StringComparer.Ordinal);

    /// <summary>Whether a feature has this name.</summary>
    /// <param name="featureName">The name.</param>
    public static bool Exists(string featureName) => ByName.ContainsKey(featureName);

    /// <summary>The data of the feature with this name, or null.</summary>
    /// <param name="featureName">The name.</param>
    public static FeatureData? GetData(string featureName) => ByName.TryGetValue(featureName, out var d) ? d : null;

    /// <summary>The data of the feature with this code, or null.</summary>
    /// <param name="code">The code.</param>
    public static FeatureData? GetData(int code) => ByCode.TryGetValue(code, out var d) ? d : null;

    /// <summary>All the features' data.</summary>
    public static IEnumerable<FeatureData> All => FeatureData.FeatureList;
}
