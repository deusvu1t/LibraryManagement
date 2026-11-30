using System.Net;
using LibraryManagement.Api.DataAccess;
using LibraryManagement.Api.DTOs.Categories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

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
        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.ConfigureServices(services =>
                {
                    services.RemoveAll(typeof(IDbContextOptionsConfiguration<LibraryDbContext>));
                    services.RemoveAll(typeof(LibraryDbContext));

                    services.AddDbContext<LibraryDbContext>(options =>
                        options.UseInMemoryDatabase("CategoriesTests"));
                });
            });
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
