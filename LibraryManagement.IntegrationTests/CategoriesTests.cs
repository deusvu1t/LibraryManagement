using System.Net;
using LibraryManagement.Api.Common;
using LibraryManagement.Api.DataAccess;
using LibraryManagement.Api.DTOs.Books;
using LibraryManagement.Api.DTOs.Categories;
using LibraryManagement.IntegrationTests.Utils;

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
    private TestDataFactory _testDataFactory;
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
        _testDataFactory = new TestDataFactory(_client);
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

        var categories = await response.ReadPayloadAsync<List<ReadCategoryDto>>();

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

        var categories = await response.ReadPayloadAsync<List<ReadCategoryDto>>();

        Assert.That(categories, Is.Not.Null);
        Assert.That(categories, Has.Count.EqualTo(0));
    }

    [Test]
    public async Task GetById_ShouldReturnCategory()
    {
        var createdCategory = await CreateAsync(new CreateCategoryDto { Name = CategoryNameHistory });

        var getResponse = await GetByIdAsync(createdCategory!.Id);

        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var fetchedCategory = await getResponse.ReadPayloadAsync<ReadCategoryDto>();

        Assert.That(fetchedCategory!.Name, Is.EqualTo(createdCategory.Name));
        Assert.That(fetchedCategory!.Id, Is.EqualTo(createdCategory.Id));
    }

    [Test]
    public async Task GetById_ShouldReturnNotFound_IfTheCategoryDoesNotExist()
    {
        var nonExistentCategoryId = 99;
        var response = await GetByIdAsync(nonExistentCategoryId);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

        await response.AssertThatProblemDetailsContain(nonExistentCategoryId.ToString());
    }

    [Test]
    public async Task GetBooksByCategory_ShouldReturnBooks_ForThatCategoryOnly()
    {
        var category1 = await CreateAsync(new CreateCategoryDto { Name = CategoryNameHistory });
        var category2 = await CreateAsync(new CreateCategoryDto { Name = CategoryNameBiography });

        await _testDataFactory.CreateBookAsync(category1.Id, title: "Book1");
        await _testDataFactory.CreateBookAsync(category1.Id, title: "Book2");
        await _testDataFactory.CreateBookAsync(category2.Id, title: "Book3");
        await _testDataFactory.CreateBookAsync(category2.Id, title: "Book4");

        var getBooksByCategoryResponse = await GetBooksByCategoryAsync(category1.Id);

        Assert.That(getBooksByCategoryResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var books = await getBooksByCategoryResponse.ReadPayloadAsync<List<ReadBookDto>>();

        Assert.That(books, Is.Not.Null);
        Assert.That(books.Select(book => book.Title), Is.EqualTo(["Book1", "Book2"]));
    }

    [Test]
    public async Task GetBooksByCategory_ShouldRespectPagination_AndSetResponseHeaders()
    {
        var category1 = await CreateAsync(new CreateCategoryDto { Name = CategoryNameHistory });

        for (int i = 1; i <= 5; i++)
        {
            await _testDataFactory.CreateBookAsync(category1.Id, title: $"Book{i}");
        }

        var getBooksByCategoryResponse = await _client.GetAsync(
            $"{BaseUrl}/{category1.Id}/books?pageNumber=2&pageSize=3");

        Assert.That(getBooksByCategoryResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var books = await getBooksByCategoryResponse.ReadPayloadAsync<List<ReadBookDto>>();

        Assert.That(books, Is.Not.Null);
        Assert.That(books.Select(book => book.Title), Is.EqualTo(["Book4", "Book5"]));

        Assert.That(getBooksByCategoryResponse.GetHeaderValue(ResponseHeaders.TotalPages), Is.EqualTo("2"));
        Assert.That(getBooksByCategoryResponse.GetHeaderValue(ResponseHeaders.TotalCount), Is.EqualTo("5"));
    }

    [Test]
    public async Task GetBooksByCategory_ShouldReturnNotFound_WhenCategoryDoesNotExist()
    {
        var nonExistentCategoryId = 99;
        var response = await GetBooksByCategoryAsync(nonExistentCategoryId);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

        await response.AssertThatProblemDetailsContain(nonExistentCategoryId.ToString());
    }

    [Test]
    public async Task Create_ShouldReturnCreated_WithCorrectData()
    {
        var createDto = new CreateCategoryDto { Name = CategoryNameHistory };

        var createResponse = await PostAsync(createDto);

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.Created));

        var createdCategory = await createResponse.ReadPayloadAsync<ReadCategoryDto>();


        Assert.That(createdCategory, Is.Not.Null);
        Assert.That(createdCategory.Name, Is.EqualTo(createDto.Name));
        Assert.That(createdCategory.Id, Is.GreaterThan(0));

        Assert.That(createResponse.GetLocation(),
            Does.Contain($"{BaseUrl}/{createdCategory.Id}"));
    }

    [Test]
    public async Task Create_ShouldReturnConflict_WhenNameIsAlreadyTaken()
    {
        await CreateAsync(new CreateCategoryDto { Name = CategoryNameHistory });
        var createDto = new CreateCategoryDto { Name = CategoryNameHistory };

        var createResponse = await PostAsync(createDto);

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));

        await createResponse.AssertThatProblemDetailsContain(CategoryNameHistory);
    }

    [Test]
    public async Task Create_ShouldReturnBadRequest_WhenNameIsInvalid()
    {
        var createDto = new CreateCategoryDto { Name = string.Empty };

        var createResponse = await PostAsync(createDto);

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Update_ShouldReturnUpdatedCategory()
    {
        var createdCategory = await CreateAsync(new CreateCategoryDto { Name = CategoryNameHistory });

        var updateDto = new UpdateCategoryDto { Name = CategoryNameBiography };
        var updateResponse = await PutAsync(updateDto, createdCategory!.Id);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var updatedCategory = await updateResponse.ReadPayloadAsync<ReadCategoryDto>();

        Assert.That(updatedCategory!.Name, Is.EqualTo(CategoryNameBiography));
        Assert.That(updatedCategory!.Id, Is.EqualTo(createdCategory.Id));
    }

    [Test]
    public async Task Update_ShouldReturnBadRequest_WhenNameIsInvalid()
    {
        var createdCategory = await CreateAsync(new CreateCategoryDto { Name = CategoryNameHistory });

        var updateDto = new UpdateCategoryDto { Name = string.Empty };

        var updateResponse = await PutAsync(updateDto, createdCategory.Id);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Update_ShouldReturnNotFound_WhenNoCategoryWithTheGivenIdExist()
    {
        var nonExistentCategoryId = 99;
        var updateDto = new UpdateCategoryDto { Name = CategoryNameBiography };
        var updateResponse = await PutAsync(updateDto, nonExistentCategoryId);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

        await updateResponse.AssertThatProblemDetailsContain(nonExistentCategoryId.ToString());
    }

    [Test]
    public async Task Update_ShouldReturnConflict_WhenNewNameIsTaken()
    {
        await CreateAsync(new CreateCategoryDto { Name = CategoryNameBiography });
        var createdCategory = await CreateAsync(new CreateCategoryDto { Name = CategoryNameHistory });

        var updateDto = new UpdateCategoryDto { Name = CategoryNameBiography };
        var updateResponse = await PutAsync(updateDto, createdCategory.Id);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));

        await updateResponse.AssertThatProblemDetailsContain(CategoryNameBiography); ;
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

        await problemDetails.AssertThatProblemDetailsContain(nonExistentCategoryId.ToString());
    }

    [Test]
    public async Task Delete_ShouldReturnConflict_WhenCategoryHasBooks()
    {
        var createdCategory = await CreateAsync(new CreateCategoryDto { Name = CategoryNameHistory });

        await _testDataFactory.CreateBookAsync(createdCategory.Id);

        var deleteResponse = await DeleteAsync(createdCategory.Id);

        Assert.That(deleteResponse.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));

        await deleteResponse.AssertThatProblemDetailsContain(createdCategory.Id.ToString());
    }

    private async Task<HttpResponseMessage> PostAsync<T>(T createDto)
    {
        return await _client.PostAsJsonAsync(BaseUrl, createDto);
    }

    private async Task<ReadCategoryDto> CreateAsync(CreateCategoryDto createDto)
    {
        var createResponse = await PostAsync(createDto);

        await createResponse.EnsureSuccessStatusCodeWithDetailAsync();

        return (await createResponse.ReadPayloadAsync<ReadCategoryDto>())!;
    }



    private async Task<HttpResponseMessage> GetAllAsync()
    {
        return await _client.GetAsync(BaseUrl);
    }

    private async Task<HttpResponseMessage> GetByIdAsync(int id)
    {
        return await _client.GetAsync($"{BaseUrl}/{id}");
    }

    private async Task<HttpResponseMessage> GetBooksByCategoryAsync(int id)
    {
        return await _client.GetAsync($"{BaseUrl}/{id}/books");
    }

    private async Task<HttpResponseMessage> PutAsync<T>(T updateDto, int id)
    {
        return await _client.PutAsJsonAsync($"{BaseUrl}/{id}", updateDto);
    }

    private async Task<HttpResponseMessage> DeleteAsync(int id)
    {
        return await _client.DeleteAsync($"{BaseUrl}/{id}");
    }

}
