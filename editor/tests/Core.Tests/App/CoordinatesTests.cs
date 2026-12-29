using System.Globalization;
using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// Coordinates read as people type and paste them, those that can be read in two ways refused, and written so that they
/// are read again.
/// </summary>
public class CoordinatesTests
{
    [Theory]
    [InlineData("812, -260", 812, -260)]
    [InlineData("812,-260", 812, -260)]
    [InlineData("812 -260", 812, -260)]
    [InlineData("812;-260", 812, -260)]
    [InlineData("  812 ;  -260  ", 812, -260)]
    [InlineData("812 , -260", 812, -260)]
    [InlineData("812\t-260", 812, -260)]
    [InlineData("812\u00a0-260", 812, -260)]
    [InlineData("812.5, -260.25", 812.5, -260.25)]
    [InlineData("812.5,-260.25", 812.5, -260.25)]
    [InlineData("+812, .5", 812, 0.5)]
    [InlineData("812., 0", 812, 0)]
    [InlineData("0 0", 0, 0)]
    [InlineData("-0, -0", 0, 0)]
    // Minus signs as texts carry them: the typographic one, dashes, the full-width one.
    [InlineData("812, \u2212260", 812, -260)]
    [InlineData("\u2013812, \u2010260", -812, -260)]
    [InlineData("\u2011812, \u2012260", -812, -260)]
    [InlineData("\uFE63812 \uFF0D260", -812, -260)]
    // In brackets, whole or cut off.
    [InlineData("(812, -260)", 812, -260)]
    [InlineData("[812 -260]", 812, -260)]
    [InlineData("{812;-260}", 812, -260)]
    [InlineData("<812, -260>", 812, -260)]
    [InlineData("(812, -260", 812, -260)]
    [InlineData("the camp (812, -260) by the river", 812, -260)]
    // With the letters.
    [InlineData("x 812, z -260", 812, -260)]
    [InlineData("X: 812 Z: -260", 812, -260)]
    [InlineData("x=812;z=-260", 812, -260)]
    [InlineData("x812 z-260", 812, -260)]
    public void TwoNumbersAreXAndZ(string text, float x, float z) => Assert.Equal(new Coordinates.Place(x, null, z), Coordinates.Read(text));

    [Theory]
    [InlineData("812 34 -260")]
    [InlineData("812, 34, -260")]
    [InlineData("812,34,-260")]
    [InlineData("812; 34; -260")]
    [InlineData("(812.0, 34.0, -260.0)")]
    [InlineData("x: 812, y: 34, z: -260")]
    [InlineData("X 812 Y 34 Z -260")]
    public void OfThreeNumbersTheMiddleOneIsTheHeight(string text) => Assert.Equal(new Coordinates.Place(812, 34, -260), Coordinates.Read(text));

    // What the game's pos command prints since it names the zone and the distance too, and the older, shorter line.
    [Theory]
    [InlineData("Player position (X,Y,Z): (812, 34, -260) , Zone: 13,-4, Center dist: 852.6124")]
    [InlineData("Player position (X,Y,Z): (812, 34, -260) , Zone: 13,-4, Center dist: 852,6124")]
    [InlineData("Player position (X,Y,Z):(812, 34, -260)")]
    [InlineData("[Info   : Unity Log] Player position (X,Y,Z): (812, 34, -260)")]
    [InlineData("[19:39:33] Player position (X,Y,Z): (812, 34, -260) , Zone: 13,-4, Center dist: 852.6124")]
    public void TheLineOfTheGamesPosCommandIsRead(string line) => Assert.Equal(new Coordinates.Place(812, 34, -260), Coordinates.Read(line));

    // A comma alone parts numbers; one inside a number parted from the others by a space or a semicolon is a decimal
    // comma. The same whatever the computer's language.
    [Theory]
    [InlineData("12,5", 12, null, 5)]
    [InlineData("12,5,30", 12, 5.0, 30)]
    [InlineData("12,5 30,2", 12.5, null, 30.2)]
    [InlineData("12,5 -30", 12.5, null, -30)]
    [InlineData("12 30,2", 12, null, 30.2)]
    [InlineData("12,5; 30", 12.5, null, 30)]
    [InlineData("12,5, 30,2", 12.5, null, 30.2)]
    [InlineData("12,5 34 30,2", 12.5, 34.0, 30.2)]
    [InlineData("12,5; 34,75; -30,2", 12.5, 34.75, -30.2)]
    [InlineData("0,125 1234,567", 0.125, null, 1234.567)]
    [InlineData("812,-260", 812, null, -260)]
    public void ACommaIsReadTheSameInEveryLanguage(string text, double x, double? y, double z)
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            foreach (string language in new[] { "en-US", "de-DE", "fr-FR", "th-TH" })
            {
                CultureInfo.CurrentCulture = new CultureInfo(language);
                Assert.Equal(new Coordinates.Place((float)x, (float?)y, (float)z), Coordinates.Read(text));
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("812")]
    [InlineData("(812)")]
    [InlineData("1 2 3 4")]
    [InlineData("1,2,3,4")]
    [InlineData("the camp")]
    [InlineData("12a, 5")]
    [InlineData("12, 5 m")]
    [InlineData("1e3, 5")]
    [InlineData("812,, -260")]
    [InlineData("812, ")]
    [InlineData("- 812, 5")]
    [InlineData("1.2.3, 5")]
    [InlineData("NaN, 5")]
    [InlineData("Infinity 5")]
    // Letters that are not x, z or x, y, z in that order, or not one a number.
    [InlineData("z 1, x 2")]
    [InlineData("x 1, y 2")]
    [InlineData("x 1, 2")]
    [InlineData("x 1, 2, z 3")]
    // Two ways to read them.
    [InlineData("12,5, 30")]
    [InlineData("100, 35,20")]
    [InlineData("1,234 5")]
    [InlineData("1,234, 5,678")]
    [InlineData("1,234.5 6")]
    [InlineData("10 500, -260")]
    [InlineData("812, 10 500")]
    public void WhatIsNoPlaceIsRefused(string? text) => Assert.Null(Coordinates.Read(text));

    [Fact]
    public void NumbersNoFloatHoldsAndWholePagesAreRefused()
    {
        Assert.Null(Coordinates.Read(new string('9', 60) + ", 5"));
        Assert.Null(Coordinates.Read("1, 2" + new string(' ', 1000)));
        Assert.NotNull(Coordinates.Read("1, 2" + new string(' ', 900)));
    }

    [Theory]
    [InlineData(812.4f, -260.6f, "812, -261")]
    [InlineData(-0.3f, 0.3f, "0, 0")]
    [InlineData(-10499.6f, 10500f, "-10500, 10500")]
    public void APlaceIsWrittenInWholeMetresAndReadAgain(float x, float z, string text)
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            // Swedish writes the typographic minus: not here, so that any program reads it.
            CultureInfo.CurrentCulture = new CultureInfo("sv-SE");
            Assert.Equal(text, Coordinates.Write(x, z));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
        var read = Coordinates.Read(text);
        Assert.NotNull(read);
        Assert.Equal(MathF.Round(x), read.Value.X);
        Assert.Equal(MathF.Round(z), read.Value.Z);
    }

    [Theory]
    [InlineData(0, 0, false)]
    [InlineData(10500, 0, false)]
    [InlineData(0, -10501, true)]
    [InlineData(8000, 8000, true)]
    [InlineData(-7400, 7400, false)]
    [InlineData(3e38f, 3e38f, true)]
    public void TheWorldsEdgeIsACircle(float x, float z, bool outside) => Assert.Equal(outside, Coordinates.IsOutside(x, z, 10500));
}
