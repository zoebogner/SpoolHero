using SpoolManager.Infrastructure.Services;

namespace SpoolManager.Tests;

public class OpenSpoolTagTests
{
    [Fact]
    public void Unusual_subtype_does_not_make_the_tag_unreadable()
    {
        var result = new OpenSpoolService().FromJson("{\"protocol\":\"openspool\",\"type\":\"PLA\",\"brand\":\"X\",\"subtype\":5}");
        Assert.True(result.IsValid);
        Assert.Equal("X", result.Material!.Brand);
    }
}
