using StudentLabor.Infrastructure.AI;
using Xunit;
namespace StudentLabor.Tests;

public sealed class OpenAiOptionsTests
{
    [Fact]
    public void ServiceEndpointRequiresItsOwnCredential()
    {
        var options = new OpenAiOptions {
            ApiKey = "router-demo-credential",
            Endpoint = "http://127.0.0.1:31415/v1",
            EmbeddingEndpoint = "https://api.openai.com/v1",
            ModerationEndpoint = "https://api.openai.com/v1"
        };
        Assert.Equal("router-demo-credential", options.KeyFor("chat"));
        Assert.Empty(options.KeyFor("embedding"));
        Assert.Empty(options.KeyFor("moderation"));
        options.EmbeddingApiKey = "embedding-demo-credential";
        options.ModerationApiKey = "moderation-demo-credential";
        Assert.Equal("embedding-demo-credential", options.KeyFor("embedding"));
        Assert.Equal("moderation-demo-credential", options.KeyFor("moderation"));
        Assert.Equal("api.openai.com", options.EndpointFor("embedding").Host);
        Assert.True(options.EndpointFor("chat").IsLoopback);
    }

    [Fact]
    public void SharedEndpointPreservesExistingCredentialConfiguration()
    {
        var options = new OpenAiOptions { ApiKey = "shared-demo-credential" };
        Assert.Equal(options.ApiKey, options.KeyFor("embedding"));
        Assert.Equal(options.ApiKey, options.KeyFor("moderation"));
    }

    [Theory]
    [InlineData("https://api.openai.com/v1")]
    [InlineData("http://127.0.0.1:31415/v1")]
    [InlineData("http://localhost:31415/v1")]
    public void EndpointAcceptsOfficialAndLocalRouter(string endpoint) =>
        Assert.True(new OpenAiOptions { Endpoint = endpoint }.EndpointUri().IsAbsoluteUri);

    [Theory]
    [InlineData("http://example.com/v1")]
    [InlineData("https://user:password@example.com/v1")]
    [InlineData("https://example.com/v1?key=demo")]
    [InlineData("https://example.com/v1#demo")]
    [InlineData("/v1")]
    public void EndpointRejectsInvalidConfiguration(string endpoint) =>
        Assert.Throws<InvalidOperationException>(() => new OpenAiOptions { Endpoint = endpoint }.EndpointUri());
}
