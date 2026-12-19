// Ported from net/sf/saxon/lib/ConfigurableResourceResolver.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib.Catalog;

namespace Sagain.Lib;

/// <summary>
/// A resource resolver whose catalog resolver features can be set and read, such as the
/// catalog files (<see cref="ResolverFeatures.CatalogFiles"/>), which the <c>-catalog</c>
/// command line option sets.
/// </summary>
internal interface IConfigurableResourceResolver
{
    /// <summary>A feature's value.</summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="feature">The feature.</param>
    T? GetFeature<T>(ResolverFeature<T> feature);

    /// <summary>Sets a feature.</summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="feature">The feature.</param>
    /// <param name="value">The value.</param>
    void SetFeature<T>(ResolverFeature<T> feature, T value);
}
