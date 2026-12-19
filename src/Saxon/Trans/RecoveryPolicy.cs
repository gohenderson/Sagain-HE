// Ported from net/sf/saxon/trans/RecoveryPolicy.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Trans;

/// <summary>What to do when more than one template rule matches an item with the same
/// precedence and priority (<c>xsl:mode/@on-multiple-match</c>).</summary>
internal enum RecoveryPolicy
{
    /// <summary>Choose the last matching rule, without a warning.</summary>
    RecoverSilently,

    /// <summary>Choose the last matching rule, and report a warning.</summary>
    RecoverWithWarnings,

    /// <summary>Fail with a dynamic error.</summary>
    DoNotRecover,
}

/// <summary>Conversions for <see cref="RecoveryPolicy"/>.</summary>
internal static class RecoveryPolicyExtensions
{
    /// <summary>The recovery policy named in a configuration file.</summary>
    /// <param name="s">One of <c>recoverSilently</c>, <c>recoverWithWarnings</c> or <c>doNotRecover</c>.</param>
    /// <returns>The recovery policy.</returns>
    /// <exception cref="ArgumentException">The name isn't one of these.</exception>
    public static RecoveryPolicy FromString(string s) => s switch
    {
        "recoverSilently" => RecoveryPolicy.RecoverSilently,
        "recoverWithWarnings" => RecoveryPolicy.RecoverWithWarnings,
        "doNotRecover" => RecoveryPolicy.DoNotRecover,
        _ => throw new ArgumentException("Unrecognized value of RECOVERY_POLICY_NAME = '" + s + "'"),
    };
}
