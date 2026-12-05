using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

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

    public static async Task<T?> ReadPayloadAsync<T>(
    this HttpResponseMessage httpResponseMessage)
    {
        return await httpResponseMessage.Content.ReadFromJsonAsync<T>();
    }

    public static string? GetLocation(this HttpResponseMessage createResponse)
    {
        return createResponse.Headers.Location?.AbsolutePath;
    }

    public static async Task AssertThatProblemDetailsContain(
        this HttpResponseMessage response,
        string message)
    {
        var problemDetails = await response.ReadPayloadAsync<ProblemDetails>();

        Assert.That(problemDetails!.Detail, Is.Not.Null);
        Assert.That(problemDetails!.Detail, Does.Contain(message));
    }

    public static async Task AssertThatValidationErrorsContain(
        this HttpResponseMessage response,
        string propertyName)
    {
        var validationProblem = await response.ReadPayloadAsync<HttpValidationProblemDetails>();

        Assert.That(validationProblem!.Errors, Is.Not.Null);
        Assert.That(validationProblem!.Errors, Does.ContainKey(propertyName));
    }

    public static string? GetHeaderValue(this HttpResponseMessage response, string key)
    {
        return response.Headers.GetValues(key).FirstOrDefault();
    }
}
