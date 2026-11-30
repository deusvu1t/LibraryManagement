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
                    services.RemoveAll<IDbContextOptionsConfiguration<LibraryDbContext>>();
                    services.RemoveAll<LibraryDbContext>();

                    services.AddDbContext<LibraryDbContext>(options =>
                        options.UseInMemoryDatabase("CategoriesTests"));
                });
            });
        _client = _factory.CreateClient();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public async Task SetUp()
    {
        using var scope = _factory.Services.CreateScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();

        await dbContext.Database.EnsureDeletedAsync();
        await dbContext.Database.EnsureCreatedAsync();
    }

    [Test]
    public async Task GetById_ShouldReturnCategory()
    {
        var createDto = new CreateCategoryDto { Name = "History" };
        var createResponse = await _client.PostAsJsonAsync(BaseUrl, createDto);
        var createCategory = await createResponse.Content
            .ReadFromJsonAsync<ReadCategoryDto>();

        var getResponse = await _client.GetAsync($"{BaseUrl}/{createCategory!.Id}");

        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var fetchedCategory = await getResponse.Content
            .ReadFromJsonAsync<ReadCategoryDto>();

        Assert.That(fetchedCategory!.Name, Is.EqualTo(createDto.Name));
        Assert.That(fetchedCategory!.Id, Is.EqualTo(createCategory.Id));
    }

    [Test]
    public async Task Create_ShouldReturnCreated_WithCorrectData()
    {
        var createDto = new CreateCategoryDto { Name = "History" };

        var createResponse = await _client.PostAsJsonAsync(BaseUrl, createDto);

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.Created));

        var createdCategory = await createResponse.Content
            .ReadFromJsonAsync<ReadCategoryDto>();


        Assert.That(createdCategory, Is.Not.Null);
        Assert.That(createdCategory.Name, Is.EqualTo(createDto.Name));
        Assert.That(createdCategory.Id, Is.GreaterThan(0));

        Assert.That(createResponse.Headers.Location?.ToString(),
            Does.Contain($"{BaseUrl}/{createdCategory.Id}"));
    }
}
