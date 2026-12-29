using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// Png.ReadRgb: gray, gray with alpha and 16-bit pictures read as 8-bit colours, and what it refuses: another file, a
/// picture without its header, of no size, of a depth its kind does not have, cut short, or with a damaged palette.
/// </summary>
public class PngColourKindsTests
{
    [Fact]
    public void AGrayPictureHasItsGrayInEveryChannel()
    {
        Assert.Equal([7, 7, 7, 200, 200, 200], Png.ReadRgb(TestPng.Make(2, 1, 8, 0, null, [7, 200])).Rgb);
        // Gray then alpha, two bytes a pixel: the alpha is dropped.
        Assert.Equal([7, 7, 7, 200, 200, 200], Png.ReadRgb(TestPng.Make(2, 1, 8, 4, null, [7, 1, 200, 2])).Rgb);
    }

    [Fact]
    public void ASixteenBitPictureIsRoundedToEightBits()
    {
        // 0xFFFF is 255, 0x0000 is 0, 0x8080 (128 × 257) is 128.
        Assert.Equal([255, 0, 128], Png.ReadRgb(TestPng.Make(1, 1, 16, 2, null, [0xFF, 0xFF, 0, 0, 0x80, 0x80])).Rgb);
    }

    [Theory]
    [InlineData(1, 0b0100_0000)]
    [InlineData(2, 0b0001_0000)]
    public void APaletteOfFewColoursIsReadAtOneOrTwoBitsAPixel(int depth, int row)
    {
        // Two pixels: the palette's first colour, then its second.
        Assert.Equal([1, 2, 3, 4, 5, 6], Png.ReadRgb(TestPng.Make(2, 1, depth, 3, [1, 2, 3, 4, 5, 6], [(byte)row])).Rgb);
    }

    [Fact]
    public void AFileThatIsNoPngIsRefused()
    {
        Assert.Contains("not a PNG", Refused([1, 2, 3]));
        Assert.Contains("not a PNG", Refused([.. "BM a bitmap, not a PNG"u8]));
    }

    [Fact]
    public void APictureWithoutItsHeaderIsRefused()
    {
        byte[] png = [137, 80, 78, 71, 13, 10, 26, 10, .. TestPng.Chunk("IEND", [])];

        Assert.Contains("no header", Refused(png));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(16384, 16384)]
    public void APictureOfNoSizeOrTooLargeIsRefused(int width, int height) =>
        Assert.Contains("empty or too large", Refused(TestPng.Make(width, height, 8, 2, null, [0, 0, 0])));

    [Theory]
    [InlineData(4, 0)]
    [InlineData(4, 2)]
    [InlineData(16, 3)]
    public void ADepthItsKindDoesNotHaveIsRefused(int depth, int colour) =>
        Assert.Contains($"{depth}-bit PNG pictures of this kind", Refused(TestPng.Make(1, 1, depth, colour, [1, 2, 3], [0, 0, 0])));

    [Fact]
    public void APictureOfFewerRowsThanItsHeightIsRefused() =>
        Assert.Contains("cut short", Refused(TestPng.Make(1, 2, 8, 2, null, [1, 2, 3])));

    [Fact]
    public void APaletteOfNoWholeNumberOfColoursIsRefused()
    {
        Assert.Contains("palette is damaged", Refused(TestPng.Make(1, 1, 8, 3, [1, 2, 3, 4], [0])));
        Assert.Contains("palette is damaged", Refused(TestPng.Make(1, 1, 8, 3, [], [0])));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" spaced")]
    [InlineData("two  spaces")]
    public void ANoteOfNoKeywordIsNotWrittenInAnRgbaPicture(string keyword) =>
        Assert.Throws<ArgumentException>(() => Png.WriteRgba8(1, 1, new byte[4], new Dictionary<string, string> { [keyword] = "text" }));

    [Fact]
    public void ANoteThatIsNotLatin1TextIsNotWrittenInAnRgbaPicture()
    {
        foreach (string text in new[] { "a\0b", "ท่าเรือ" })
        {
            Assert.Throws<ArgumentException>(() => Png.WriteRgba8(1, 1, new byte[4], new Dictionary<string, string> { ["note"] = text }));
        }
    }

    [Fact]
    public void AGrayPictureOfNoHeightIsNotWritten()
    {
        Assert.Equal("height", Assert.Throws<ArgumentException>(() => Png.WriteGray16(1, 0, [])).ParamName);
        Assert.Equal("width", Assert.Throws<ArgumentException>(() => Png.WriteGray16(0, 1, [])).ParamName);
    }

    /// <summary>Why a picture is not read.</summary>
    private static string Refused(byte[] png) => Assert.Throws<InvalidDataException>(() => Png.ReadRgb(png)).Message;
}
