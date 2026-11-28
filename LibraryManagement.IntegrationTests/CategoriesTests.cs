using System.Net;
using LibraryManagement.Api.DTOs.Categories;
using Microsoft.AspNetCore.Mvc.Testing;

namespace LibraryManagement.IntegrationTests;

[TestFixture]
public class CategoriesTests
{
    private WebApplicationFactory<Program> _factory;
    private HttpClient _client;
    private const string BaseUrl = "/api/categories";

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        _factory = new WebApplicationFactory<Program>();
        _client = _factory.CreateClient();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _factory.Dispose();
        _client.Dispose();
    }

    [Test]
    public async Task Create_ShouldReturnCreated_WithCorrectData()
    {
        var createDto = new CreateCategoryDto { Name = "History" };

        var createResponse = await _client.PostAsJsonAsync(BaseUrl, createDto);
        var createdCategory = await createResponse.Content
            .ReadFromJsonAsync<ReadCategoryDto>();

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(createdCategory, Is.Not.Null);
        Assert.That(createdCategory!.Name, Is.EqualTo(createDto.Name));
        Assert.That(createdCategory!.Id, Is.GreaterThan(0));

        Assert.That(createResponse.Headers.Location?.ToString(),
            Does.Contain($"{BaseUrl}/{createdCategory.Id}"));
    }
}
