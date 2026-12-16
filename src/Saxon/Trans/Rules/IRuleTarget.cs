// Ported from net/sf/saxon/trans/rules/RuleTarget.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Trans.Rules;

/// <summary>The action of a rule: a template rule, or an accumulator rule.</summary>
internal interface IRuleTarget
{
    /// <summary>Writes the target to an expression presenter.</summary>
    /// <param name="output">The presenter.</param>
    /// <exception cref="XPathException">The export fails.</exception>
    void Export(Trace.ExpressionPresenter output);

    /// <summary>Registers a rule that has this target.</summary>
    /// <param name="rule">The rule.</param>
    void RegisterRule(Rule rule);
}
