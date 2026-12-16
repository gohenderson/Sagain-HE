// New in the port: tests of format-date(), format-time() and format-dateTime() for the Java bugs
// the port doesn't keep (SAXON-BUGS.md 51 to 54), which the reference answers
// (XPathReferenceTests) can't hold because the Java gets them wrong. The Java's answers are
// noted with each test.

using Sagain.Sxpath;

namespace Sagain.Tests.Functions;

public class FormatDateTests
{
    private readonly Configuration _config = new();

    private string Run(string xpath)
    {
        var evaluator = new XPathEvaluator(_config);
        var xpe = evaluator.CreateExpression(xpath);
        return string.Join(" ", xpe.Evaluate(xpe.CreateDynamicContext(null)).Select(i => i.StringValue));
    }

    [Fact]
    public void AWideTimezoneNameIsTheIanaName()
    {
        // SAXON-BUGS.md 51. The Java gives "EDT" and "CST": it drops the width before looking
        // at it, so the IANA name is never given.
        Assert.Equal("America/New_York*",
            Run("format-dateTime(xs:dateTime('2024-07-05T14:05:09-04:00'), '[ZN,6]', 'en', (), 'us')"));
        Assert.Equal("America/Chicago",
            Run("format-dateTime(xs:dateTime('2024-01-05T14:05:09-06:00'), '[ZN,6]', 'en', (), 'us')"));
        Assert.Equal("EDT",
            Run("format-dateTime(xs:dateTime('2024-07-05T14:05:09-04:00'), '[ZN,5]', 'en', (), 'us')"));
    }

    [Fact]
    public void UnknownTimezoneNamesGiveTheOffset()
    {
        // SAXON-BUGS.md 52. The Java fails with ZoneRulesException for an unknown European
        // timezone, and its table's "Pacific/Aukland" for New Zealand isn't a timezone. (A place
        // with a "/" that isn't known moves the value to UTC first, as in the Java.)
        Assert.Equal("Z",
            Run("format-dateTime(xs:dateTime('2024-01-15T10:00:00-05:00'), '[ZN]', 'en', (), 'Europe/Foo')"));
        Assert.Equal("+13:00",
            Run("format-dateTime(xs:dateTime('2024-01-15T10:00:00+13:00'), '[ZN,6]', 'en', (), 'nz')"));
    }

    [Fact]
    public void AComponentWithNoNamesIsANumber()
    {
        // SAXON-BUGS.md 53. The Java gives "" for each of the first three.
        Assert.Equal("5 2024 14 MARCH",
            Run("format-dateTime(xs:dateTime('2024-03-05T14:05:09'), '[DN] [Yn] [HNn] [MN]')"));
    }

    [Fact]
    public void ZForZeroWithNoPictureIsTheDefault()
    {
        // SAXON-BUGS.md 54. The Java fails with IndexOutOfBoundsException for a timezone that
        // isn't zero.
        Assert.Equal("-05:00 Z",
            Run("format-time(xs:time('14:05:09-05:00'), '[Zt]'), format-time(xs:time('14:05:09Z'), '[Zt]')"));
    }
}
