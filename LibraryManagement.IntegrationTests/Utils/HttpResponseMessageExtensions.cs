namespace LibraryManagement.IntegrationTests.Utils;

internal static class HttpResponseMessageExtensions
{
    public static async Task EnsureSuccessStatusCodeWithDetailAsync(
        this HttpResponseMessage httpResponseMessage)
    {
        if (!httpResponseMessage.IsSuccessStatusCode)
        {
            var content = await httpResponseMessage.Content.ReadAsStringAsync();
            Assert.Fail($"Request failed with status {httpResponseMessage.StatusCode}: {content}");
        }
    }
}
