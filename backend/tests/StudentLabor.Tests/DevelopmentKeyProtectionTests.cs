using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using StudentLabor.Infrastructure.Authentication;
using Xunit;

namespace StudentLabor.Tests;

public sealed class DevelopmentKeyProtectionTests
{
    [Fact]
    public void ExistingProtectedPayloadSurvivesEncryptionOfDevelopmentKey()
    {
        if (!OperatingSystem.IsWindows()) return;
        var directory = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "student-labor-dpapi-" + Guid.NewGuid().ToString("N")));
        var originalServices = new ServiceCollection();
        originalServices.AddDataProtection().PersistKeysToFileSystem(directory).SetApplicationName("StudentLaborKeyTest");
        using var original = originalServices.BuildServiceProvider();
        var payload = original.GetRequiredService<IDataProtectionProvider>().CreateProtector("test").Protect("DEMO payload");

        Assert.Equal(1, DevelopmentKeyProtection.EncryptExistingKeys(directory.FullName));
        Assert.Equal(0, DevelopmentKeyProtection.EncryptExistingKeys(directory.FullName));
        var keyFile = Assert.Single(directory.GetFiles("key-*.xml"));
        var document = XDocument.Load(keyFile.FullName);
        Assert.Empty(document.Descendants("masterKey"));
        Assert.Single(document.Descendants(XName.Get("encryptedSecret", "http://schemas.asp.net/2015/03/dataProtection")));

        var services = new ServiceCollection();
        services.AddDataProtection().PersistKeysToFileSystem(directory).SetApplicationName("StudentLaborKeyTest").ProtectKeysWithDpapi();
        using var restarted = services.BuildServiceProvider();
        Assert.Equal("DEMO payload", restarted.GetRequiredService<IDataProtectionProvider>().CreateProtector("test").Unprotect(payload));
    }
}
