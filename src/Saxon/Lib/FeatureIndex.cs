// Ported from net/sf/saxon/lib/FeatureIndex.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


namespace Saxon.Lib;

/// <summary>Finds a feature's data by its name or code. (Java <c>FeatureIndex</c>.)</summary>
internal static class FeatureIndex
{
    private static readonly Dictionary<string, FeatureData> ByName = IndexByName();

    private static readonly Dictionary<int, FeatureData> ByCode = IndexByCode();

    // The Java's static initializer, which fills both maps from FeatureData.featureList.
    private static Dictionary<string, FeatureData> IndexByName()
    {
        var byName = new Dictionary<string, FeatureData>(StringComparer.Ordinal);
        foreach (var data in FeatureData.FeatureList)
        {
            byName[data.Uri] = data;
        }
        return byName;
    }

    private static Dictionary<int, FeatureData> IndexByCode()
    {
        var byCode = new Dictionary<int, FeatureData>();
        foreach (var data in FeatureData.FeatureList)
        {
            byCode[data.Code] = data;
        }
        return byCode;
    }

    /// <summary>The names of all the features, in order.</summary>
    public static IEnumerable<string> Names => new SortedSet<string>(ByName.Keys, StringComparer.Ordinal);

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
