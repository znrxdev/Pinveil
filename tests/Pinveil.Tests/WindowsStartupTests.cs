using Pinveil.Infrastructure;

namespace Pinveil.Tests;

public sealed class WindowsStartupTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PortableStartupPreferenceCanBeReadWithoutChangingRegistration(bool enabled)
    {
        Assert.Equal(enabled, await WindowsStartup.GetEnabledAsync(enabled));
    }
}
