using System.Net;

using LibraryManagement.Api.DataAccess;
using LibraryManagement.Api.DTOs.Authors;
using LibraryManagement.Api.DTOs.Books;
using LibraryManagement.Api.DTOs.Categories;
using LibraryManagement.IntegrationTests.Utils;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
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
    private const string CategoryNameHistory = "History";
    private const string CategoryNameBiography = "Biography";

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
    public async Task GetAll_ShouldReturnAllCategories()
    {
        await CreateAsync(new CreateCategoryDto { Name = CategoryNameHistory });
        await CreateAsync(new CreateCategoryDto { Name = CategoryNameBiography });

        var response = await GetAllAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var categories = await ReadResponsePayloadAsync<List<ReadCategoryDto>>(response);

        Assert.That(categories, Is.Not.Null);
        Assert.That(categories, Has.Count.EqualTo(2));
        Assert.That(categories.Select(category => category.Name),
            Is.EqualTo([CategoryNameBiography, CategoryNameHistory]));
    }

    [Test]
    public async Task GetAll_ShouldReturnEmptyCollection_WhenNoCategoriesExist()
    {
        var response = await GetAllAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var categories = await ReadResponsePayloadAsync<List<ReadCategoryDto>>(response);

        Assert.That(categories, Is.Not.Null);
        Assert.That(categories, Has.Count.EqualTo(0));
    }

    [Test]
    public async Task GetById_ShouldReturnCategory()
    {
        var createdCategory = await CreateAsync(new CreateCategoryDto { Name = CategoryNameHistory });

        var getResponse = await GetByIdAsync(createdCategory!.Id);

        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var fetchedCategory = await ReadResponsePayloadAsync<ReadCategoryDto>(getResponse);

        Assert.That(fetchedCategory!.Name, Is.EqualTo(createdCategory.Name));
        Assert.That(fetchedCategory!.Id, Is.EqualTo(createdCategory.Id));
    }

    [Test]
    public async Task GetById_ShouldReturnNotFound_IfTheCategoryDoesNotExist()
    {
        var nonExistentCategoryId = 99;

        var response = await GetByIdAsync(nonExistentCategoryId);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

        await AssertThatProblemDetailsContain(nonExistentCategoryId.ToString(), response);
    }

    [Test]
    public async Task Create_ShouldReturnCreated_WithCorrectData()
    {
        var createDto = new CreateCategoryDto { Name = CategoryNameHistory };

        var createResponse = await PostAsync(createDto);

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.Created));

        var createdCategory = await ReadResponsePayloadAsync<ReadCategoryDto>(createResponse);


        Assert.That(createdCategory, Is.Not.Null);
        Assert.That(createdCategory.Name, Is.EqualTo(createDto.Name));
        Assert.That(createdCategory.Id, Is.GreaterThan(0));

        Assert.That(GetLocationFrom(createResponse),
            Does.Contain($"{BaseUrl}/{createdCategory.Id}"));
    }

    [Test]
    public async Task Create_ShouldReturnConflict_WhenNameIsAlreadyTaken()
    {
        await CreateAsync(new CreateCategoryDto { Name = CategoryNameHistory });
        var createDto = new CreateCategoryDto { Name = CategoryNameHistory };

        var createResponse = await PostAsync(createDto);

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));

        await AssertThatProblemDetailsContain(CategoryNameHistory, createResponse);
    }

    [Test]
    public async Task Update_ShouldReturnUpdatedCategory()
    {
        var createdCategory = await CreateAsync(new CreateCategoryDto { Name = CategoryNameHistory });

        var updateDto = new UpdateCategoryDto { Name = CategoryNameBiography };
        var updateResponse = await PutAsync(updateDto, createdCategory!.Id);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var updatedCategory = await ReadResponsePayloadAsync<ReadCategoryDto>(updateResponse);

        Assert.That(updatedCategory!.Name, Is.EqualTo(CategoryNameBiography));
        Assert.That(updatedCategory!.Id, Is.EqualTo(createdCategory.Id));
    }

    [Test]
    public async Task Update_ShouldReturnNotFound_WhenNoCategoryWithTheGivenIdExist()
    {
        var nonExistentCategoryId = 99;
        var updateDto = new UpdateCategoryDto { Name = CategoryNameBiography };
        var updateResponse = await PutAsync(updateDto, nonExistentCategoryId);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

        await AssertThatProblemDetailsContain(nonExistentCategoryId.ToString(), updateResponse);
    }

    [Test]
    public async Task Update_ShouldReturnConflict_WhenNewNameIsTaken()
    {
        await CreateAsync(new CreateCategoryDto { Name = CategoryNameBiography });
        var createdCategory = await CreateAsync(new CreateCategoryDto { Name = CategoryNameHistory });

        var updateDto = new UpdateCategoryDto { Name = CategoryNameBiography };
        var updateResponse = await PutAsync(updateDto, createdCategory.Id);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));

        await AssertThatProblemDetailsContain(CategoryNameBiography, updateResponse); ;
    }

    [Test]
    public async Task Delete_ShouldReturnNoContentAndRemoveCategory()
    {
        var createdCategory = await CreateAsync(new CreateCategoryDto { Name = CategoryNameHistory });

        var deleteResponse = await DeleteAsync(createdCategory.Id);

        Assert.That(deleteResponse.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        var getResponse = await GetByIdAsync(createdCategory.Id);

        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Delete_ShouldReturnNotFound_IfTheCategoryDoesNotExist()
    {
        var nonExistentCategoryId = 99;
        var problemDetails = await DeleteAsync(nonExistentCategoryId);

        Assert.That(problemDetails.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

        await AssertThatProblemDetailsContain(nonExistentCategoryId.ToString(), problemDetails);
    }

    [Test]
    public async Task Delete_ShouldReturnConflict_WhenCategoryHasBooks()
    {
        var createdCategory = await CreateAsync(new CreateCategoryDto { Name = CategoryNameHistory });

        var createAuthorDto = new CreateAuthorDto
        {
            FirstName = "John",
            LastName = "Doe",
            YearOfBirth = 1980
        };

        var createAuthorResponse = await _client.PostAsJsonAsync("api/authors", createAuthorDto);
        var createdAuthor = await ReadResponsePayloadAsync<ReadAuthorDetailDto>(createAuthorResponse);

        var createBookDto = new CreateBookDto
        {
            Title = "Some Title",
            TotalCopies = 3,
            AuthorIds = [createdAuthor!.Id],
            CategoryId = createdCategory.Id
        };
        await _client.PostAsJsonAsync("api/books", createBookDto);

        var deleteResponse = await DeleteAsync(createdCategory.Id);

        Assert.That(deleteResponse.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));

        await AssertThatProblemDetailsContain(createdCategory.Id.ToString(), deleteResponse);
    }

    private async Task<HttpResponseMessage> PostAsync<T>(T createDto)
    {
        return await _client.PostAsJsonAsync(BaseUrl, createDto);
    }

    private async Task<ReadCategoryDto> CreateAsync(CreateCategoryDto createDto)
    {
        var createResponse = await PostAsync(createDto);

        await createResponse.EnsureSuccessStatusCodeWithDetailAsync();

        return (await ReadResponsePayloadAsync<ReadCategoryDto>(createResponse))!;
    }

    private static async Task<T?> ReadResponsePayloadAsync<T>(
    HttpResponseMessage httpResponseMessage)
    {
        return await httpResponseMessage.Content.ReadFromJsonAsync<T>();
    }

    private static async Task AssertThatProblemDetailsContain(
    string message,
    HttpResponseMessage response)
    {
        var problemDetails = await ReadResponsePayloadAsync<ProblemDetails>(response);

        Assert.That(problemDetails!.Detail, Is.Not.Null);
        Assert.That(problemDetails!.Detail, Does.Contain(message));
    }

    private async Task<HttpResponseMessage> GetAllAsync()
    {
        return await _client.GetAsync(BaseUrl);
    }

    private async Task<HttpResponseMessage> GetByIdAsync(int id)
    {
        return await _client.GetAsync($"{BaseUrl}/{id}");
    }


    private async Task<HttpResponseMessage> PutAsync<T>(T updateDto, int id)
    {
        return await _client.PutAsJsonAsync($"{BaseUrl}/{id}", updateDto);
    }

    private async Task<HttpResponseMessage> DeleteAsync(int id)
    {
        return await _client.DeleteAsync($"{BaseUrl}/{id}");
    }

    private static string? GetLocationFrom(HttpResponseMessage createResponse)
    {
        return createResponse.Headers.Location?.ToString();
    }
}
