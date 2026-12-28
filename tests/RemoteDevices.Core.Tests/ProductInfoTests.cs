using RemoteDevices.Core.Platform;

namespace RemoteDevices.Core.Tests;

public sealed class ProductInfoTests
{
    [Fact]
    public void Reads_name_and_version_from_the_build()
    {
        Assert.NotEqual("App", ProductInfo.Name);
        Assert.Matches(@"^\d+\.\d+\.\d+", ProductInfo.Version);
    }

    [Fact]
    public void User_folder_ends_with_the_product_name()
    {
        Assert.Equal(ProductInfo.Name, Path.GetFileName(AppPaths.ForCurrentUser().Root));
    }
}
