using VeriKalkan.Core.Usage;

namespace VeriKalkan.Tests;

public class ByteFormatterTests
{
    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(-5, "0 B")]
    [InlineData(512, "512 B")]
    [InlineData(1536, "2 KB")]
    [InlineData(5 * ByteFormatter.MB + 400 * ByteFormatter.KB, "5,4 MB")]
    [InlineData(250 * ByteFormatter.MB, "250 MB")]
    [InlineData(ByteFormatter.GB + 256 * ByteFormatter.MB, "1,25 GB")]
    public void Okunur_metne_cevirir(long bytes, string expected)
    {
        Assert.Equal(expected, ByteFormatter.Format(bytes));
    }
}
