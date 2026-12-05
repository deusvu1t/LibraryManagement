using System.Net;
using System.Net.Http.Headers;

using LibraryManagement.Api.Common;
using LibraryManagement.Api.DTOs.Authors;
using LibraryManagement.IntegrationTests.Utils;

namespace LibraryManagement.IntegrationTests;

[TestFixture]
internal class AuthorsTests : IntegrationTestBase
{
    protected override string DatabaseName => nameof(AuthorsTests);
    protected override string BaseUrl => "/api/authors";
    private const int NonExistentAuthorId = 99;

    [Test]
    public async Task GetAll_ShouldReturnEmptyCollection_WhenNoAuthorsExist()
    {
        using var response = await GetAllAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await response.ReadPayloadAsync<List<ReadAuthorDto>>(), Is.Empty);
        Assert.That(response.GetHeaderValue(ResponseHeaders.TotalCount), Is.EqualTo("0"));
        Assert.That(response.GetHeaderValue(ResponseHeaders.TotalPages), Is.EqualTo("0"));
    }

    [Test]
    public async Task GetAll_ShouldRespectPaginationAndSetResponseHeaders()
    {
        var firstAuthor = await TestDataFactory.CreateAuthorAsync("John");
        var secondAuthor = await TestDataFactory.CreateAuthorAsync("Jane");
        await TestDataFactory.CreateAuthorAsync("Alice");

        using var response = await Client.GetAsync($"{BaseUrl}?pageNumber=1&pageSize=2");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var authors = await response.ReadPayloadAsync<List<ReadAuthorDto>>();
        Assert.That(authors, Is.Not.Null);
        Assert.That(authors.Select(author => author.Id), Is.EqualTo([firstAuthor.Id, secondAuthor.Id]));
        Assert.That(response.GetHeaderValue(ResponseHeaders.TotalCount), Is.EqualTo("3"));
        Assert.That(response.GetHeaderValue(ResponseHeaders.TotalPages), Is.EqualTo("2"));
    }

    [Test]
    public async Task GetById_ShouldReturnAuthorWithAssignedBooks()
    {
        var author = await TestDataFactory.CreateAuthorAsync();
        var otherAuthor = await TestDataFactory.CreateAuthorAsync("Jane");
        var category = await TestDataFactory.CreateCategoryAsync();
        var book = await TestDataFactory.CreateBookAsync([author.Id], category.Id, "Assigned Book");
        await TestDataFactory.CreateBookAsync([otherAuthor.Id], category.Id, "Other Book");

        using var response = await GetByIdAsync(author.Id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var fetchedAuthor = await response.ReadPayloadAsync<ReadAuthorDetailDto>();
        Assert.That(fetchedAuthor, Is.Not.Null);
        Assert.That(fetchedAuthor.Id, Is.EqualTo(author.Id));
        Assert.That(fetchedAuthor.FirstName, Is.EqualTo(author.FirstName));
        Assert.That(fetchedAuthor.LastName, Is.EqualTo(author.LastName));
        Assert.That(fetchedAuthor.YearOfBirth, Is.EqualTo(author.YearOfBirth));
        Assert.That(fetchedAuthor.Books.Select(item => item.Id), Is.EqualTo([book.Id]));
        Assert.That(fetchedAuthor.Books.Select(item => item.Title), Is.EqualTo([book.Title]));
    }

    [Test]
    public async Task GetById_ShouldReturnNotFound_WhenAuthorDoesNotExist()
    {
        using var response = await GetByIdAsync(NonExistentAuthorId);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await response.AssertThatProblemDetailsContain(NonExistentAuthorId.ToString());
    }

    [Test]
    public async Task Create_ShouldReturnCreated_WithCorrectDataAndLocation()
    {
        var createDto = new CreateAuthorDto { FirstName = "Jane", LastName = "Doe", YearOfBirth = 1980 };

        using var response = await PostAsync(createDto);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var author = await response.ReadPayloadAsync<ReadAuthorDetailDto>();
        Assert.That(author, Is.Not.Null);
        Assert.That(author.Id, Is.GreaterThan(0));
        Assert.That(author.FirstName, Is.EqualTo(createDto.FirstName));
        Assert.That(author.LastName, Is.EqualTo(createDto.LastName));
        Assert.That(author.YearOfBirth, Is.EqualTo(createDto.YearOfBirth));
        Assert.That(author.Books, Is.Empty);
        Assert.That(response.GetLocation(), Is.EqualTo($"{BaseUrl}/{author.Id}"));

        await AssertAuthorDetailsAsync(author.Id, createDto.FirstName, createDto.LastName, createDto.YearOfBirth);
    }

    [Test]
    public async Task Create_ShouldReturnBadRequest_WhenFirstNameIsEmpty()
    {
        var createDto = new CreateAuthorDto { FirstName = string.Empty, LastName = "Doe" };

        using var response = await PostAsync(createDto);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await response.AssertThatValidationErrorsContain(nameof(CreateAuthorDto.FirstName));
    }

    [Test]
    public async Task Update_ShouldReturnUpdatedAuthor()
    {
        var author = await TestDataFactory.CreateAuthorAsync();
        var updateDto = new UpdateAuthorDto { FirstName = "Jane", LastName = "Smith", YearOfBirth = 1990 };

        using var response = await PutAsync(updateDto, author.Id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var updatedAuthor = await response.ReadPayloadAsync<ReadAuthorDetailDto>();
        Assert.That(updatedAuthor, Is.Not.Null);
        Assert.That(updatedAuthor.Id, Is.EqualTo(author.Id));
        Assert.That(updatedAuthor.FirstName, Is.EqualTo(updateDto.FirstName));
        Assert.That(updatedAuthor.LastName, Is.EqualTo(updateDto.LastName));
        Assert.That(updatedAuthor.YearOfBirth, Is.EqualTo(updateDto.YearOfBirth));

        await AssertAuthorDetailsAsync(author.Id, updateDto.FirstName, updateDto.LastName, updateDto.YearOfBirth);
    }

    [Test]
    public async Task Update_ShouldReturnBadRequest_WhenYearOfBirthIsOutOfRange()
    {
        var author = await TestDataFactory.CreateAuthorAsync();
        var updateDto = new UpdateAuthorDto { FirstName = "John", LastName = "Doe", YearOfBirth = -2001 };

        using var response = await PutAsync(updateDto, author.Id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await response.AssertThatValidationErrorsContain(nameof(UpdateAuthorDto.YearOfBirth));
    }

    [Test]
    public async Task Update_ShouldReturnNotFound_WhenAuthorDoesNotExist()
    {
        var updateDto = new UpdateAuthorDto { FirstName = "Jane", LastName = "Doe" };

        using var response = await PutAsync(updateDto, NonExistentAuthorId);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await response.AssertThatProblemDetailsContain(NonExistentAuthorId.ToString());
    }

    [Test]
    public async Task Patch_ShouldUpdateOnlyTheSpecifiedField()
    {
        var author = await TestDataFactory.CreateAuthorAsync();
        const string newFirstName = "Jane";

        using var response = await PatchAuthorAsync(author.Id, "/firstName", newFirstName);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var updatedAuthor = await response.ReadPayloadAsync<ReadAuthorDetailDto>();
        Assert.That(updatedAuthor, Is.Not.Null);
        Assert.That(updatedAuthor.Id, Is.EqualTo(author.Id));
        Assert.That(updatedAuthor.FirstName, Is.EqualTo(newFirstName));
        Assert.That(updatedAuthor.LastName, Is.EqualTo(author.LastName));
        Assert.That(updatedAuthor.YearOfBirth, Is.EqualTo(author.YearOfBirth));

        await AssertAuthorDetailsAsync(author.Id, newFirstName, author.LastName, author.YearOfBirth);
    }

    [TestCase("/firstName", "", nameof(PatchAuthorDto.FirstName))]
    [TestCase("/unknown", "Jane", nameof(PatchAuthorDto))]
    public async Task Patch_ShouldReturnBadRequest_WhenPatchIsInvalid(string path, string value, string errorKey)
    {
        var author = await TestDataFactory.CreateAuthorAsync();

        using var response = await PatchAuthorAsync(author.Id, path, value);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await response.AssertThatValidationErrorsContain(errorKey);
        await AssertAuthorDetailsAsync(author.Id, author.FirstName, author.LastName, author.YearOfBirth);
    }

    [Test]
    public async Task Patch_ShouldReturnNotFound_WhenAuthorDoesNotExist()
    {
        using var response = await PatchAuthorAsync(NonExistentAuthorId, "/firstName", "Jane");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await response.AssertThatProblemDetailsContain(NonExistentAuthorId.ToString());
    }

    [Test]
    public async Task Delete_ShouldReturnNoContentAndRemoveAuthor()
    {
        var author = await TestDataFactory.CreateAuthorAsync();

        using var response = await DeleteAsync(author.Id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        using var getResponse = await GetByIdAsync(author.Id);
        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Delete_ShouldReturnNotFound_WhenAuthorDoesNotExist()
    {
        using var response = await DeleteAsync(NonExistentAuthorId);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await response.AssertThatProblemDetailsContain(NonExistentAuthorId.ToString());
    }

    [Test]
    public async Task Delete_ShouldReturnConflict_WhenAuthorHasBooks()
    {
        var author = await TestDataFactory.CreateAuthorAsync();
        var category = await TestDataFactory.CreateCategoryAsync();
        await TestDataFactory.CreateBookAsync([author.Id], category.Id);

        using var response = await DeleteAsync(author.Id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        await response.AssertThatProblemDetailsContain("books assigned");
        await AssertAuthorDetailsAsync(author.Id, author.FirstName, author.LastName, author.YearOfBirth);
    }

    private async Task<HttpResponseMessage> PatchAuthorAsync(int id, string path, string value)
    {
        using var content = JsonContent.Create(
            new[] { new { op = "replace", path, value } },
            new MediaTypeHeaderValue("application/json-patch+json"));

        return await Client.PatchAsync($"{BaseUrl}/{id}", content);
    }

    private async Task AssertAuthorDetailsAsync(int id, string firstName, string lastName, int? yearOfBirth)
    {
        using var response = await GetByIdAsync(id);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var author = await response.ReadPayloadAsync<ReadAuthorDetailDto>();
        Assert.That(author, Is.Not.Null);
        Assert.That(author.FirstName, Is.EqualTo(firstName));
        Assert.That(author.LastName, Is.EqualTo(lastName));
        Assert.That(author.YearOfBirth, Is.EqualTo(yearOfBirth));
    }
}
