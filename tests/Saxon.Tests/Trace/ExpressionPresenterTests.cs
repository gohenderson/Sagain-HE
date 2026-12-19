// New in the port: tests of the expression presenter that the explain reference test
// (ExplainReferenceTests) can't reach: the escapes it writes for SEF files, and Java bugs 143
// and 144 (SAXON-BUGS.md).
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Trace;

namespace Sagain.Tests.Trace;

public class ExpressionPresenterTests
{
    [Fact]
    public void JsEscapeEscapesAsTheJavaDoes()
    {
        // As the Java's jsEscape: quotes, backslash and the named controls by name, other controls
        // and everything from U+D800 up as \u with four upper-case hexadecimal digits.
        Assert.Equal("a\\'b\\\"c\\\\d\\n\\t\\u0001\\u0085\\uE000", ExpressionPresenter.JsEscape("a'b\"c\\d\n\t\u0001\u0085"));
    }

    // Java bug 143: the Java's jsUnescape fails with NumberFormatException on every \u escape.
    [Theory]
    [InlineData("A\u0001B")]
    [InlineData("tab\there, quote\" and  ")]
    public void JsUnescapeReadsWhatJsEscapeWrites(string s)
    {
        Assert.Equal(s, ExpressionPresenter.JsUnescape(ExpressionPresenter.JsEscape(s)));
    }

    // Java bug 144: the Java writes isTypeErr="0" for a type error and "1" otherwise, the
    // reverse of what its package loader reads.
    [Theory]
    [InlineData(true, "1")]
    [InlineData(false, "0")]
    public void AnErrorExpressionSaysWhetherItIsATypeError(bool isTypeError, string flag)
    {
        var config = new Configuration();
        var sw = new StringWriter();
        var presenter = new ExpressionPresenter(config, sw);
        var error = new ErrorExpression("m", "XPTY0004", isTypeError);
        error.SetRetainedStaticContext(new RetainedStaticContext(config));
        error.Export(presenter);
        presenter.Close();
        Assert.Contains("isTypeErr='" + flag + "'", sw.ToString(), StringComparison.Ordinal);
    }
}
