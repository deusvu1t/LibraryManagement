using System.Net;

using LibraryManagement.Api.Common;
using LibraryManagement.Api.DTOs.Books;
using LibraryManagement.IntegrationTests.Utils;

namespace LibraryManagement.IntegrationTests;

[TestFixture]
internal class BooksTests : IntegrationTestBase
{
    protected override string DatabaseName => nameof(BooksTests);
    protected override string BaseUrl => "/api/books";
    private const int NonExistentId = 99;

    [Test]
    public async Task GetAll_ShouldReturnEmptyCollection_WhenNoBooksExist()
    {
        using var response = await GetAllAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await response.ReadPayloadAsync<List<ReadBookDto>>(), Is.Empty);
        Assert.That(response.GetHeaderValue(ResponseHeaders.TotalCount), Is.EqualTo("0"));
        Assert.That(response.GetHeaderValue(ResponseHeaders.TotalPages), Is.EqualTo("0"));
    }

    [Test]
    public async Task GetAll_ShouldFilterSortAndPaginateBooks()
    {
        var category = await TestDataFactory.CreateCategoryAsync();
        var otherCategory = await TestDataFactory.CreateCategoryAsync("Biography");
        var author = await TestDataFactory.CreateAuthorAsync();
        var otherAuthor = await TestDataFactory.CreateAuthorAsync("Jane");
        var firstBook = await TestDataFactory.CreateBookAsync([author.Id], category.Id, "History A");
        await TestDataFactory.CreateBookAsync([author.Id], category.Id, "History Z");
        await TestDataFactory.CreateBookAsync([otherAuthor.Id], category.Id, "History B");
        await TestDataFactory.CreateBookAsync([author.Id], otherCategory.Id, "History C");
        await TestDataFactory.CreateBookAsync([author.Id], category.Id, "Other Book");

        using var response = await Client.GetAsync(
            $"{BaseUrl}?title=History&categoryId={category.Id}&authorId={author.Id}" +
            "&sortBy=Title&sortDirection=Desc&pageNumber=2&pageSize=1");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var books = await response.ReadPayloadAsync<List<ReadBookDto>>();
        Assert.That(books, Is.Not.Null);
        Assert.That(books.Select(book => book.Id), Is.EqualTo([firstBook.Id]));
        Assert.That(response.GetHeaderValue(ResponseHeaders.TotalCount), Is.EqualTo("2"));
        Assert.That(response.GetHeaderValue(ResponseHeaders.TotalPages), Is.EqualTo("2"));
    }

    [Test]
    public async Task GetById_ShouldReturnBookWithCategoryAndAuthors()
    {
        var category = await TestDataFactory.CreateCategoryAsync();
        var author = await TestDataFactory.CreateAuthorAsync();
        var book = await TestDataFactory.CreateBookAsync([author.Id], category.Id);

        var fetchedBook = await GetBookAsync(book.Id);

        Assert.That(fetchedBook.Id, Is.EqualTo(book.Id));
        Assert.That(fetchedBook.Title, Is.EqualTo(book.Title));
        Assert.That(fetchedBook.CategoryId, Is.EqualTo(category.Id));
        Assert.That(fetchedBook.CategoryName, Is.EqualTo(category.Name));
        Assert.That(fetchedBook.Authors.Select(item => item.Id), Is.EqualTo([author.Id]));
        Assert.That(fetchedBook.Authors.Select(item => item.LastName), Is.EqualTo([author.LastName]));
    }

    [Test]
    public async Task GetById_ShouldReturnNotFound_WhenBookDoesNotExist()
    {
        using var response = await GetByIdAsync(NonExistentId);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await response.AssertThatProblemDetailsContain(NonExistentId.ToString());
    }

    [Test]
    public async Task Create_ShouldReturnCreated_WithAllCopiesAvailableAndUniqueAuthors()
    {
        var category = await TestDataFactory.CreateCategoryAsync();
        var author = await TestDataFactory.CreateAuthorAsync();
        var createDto = new CreateBookDto
        {
            Title = "Some Title",
            TotalCopies = 3,
            CategoryId = category.Id,
            AuthorIds = [author.Id, author.Id]
        };

        using var response = await PostAsync(createDto);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var book = await response.ReadPayloadAsync<ReadBookDto>();
        Assert.That(book, Is.Not.Null);
        Assert.That(book.Id, Is.GreaterThan(0));
        Assert.That(book.Title, Is.EqualTo(createDto.Title));
        Assert.That(book.CategoryId, Is.EqualTo(category.Id));
        Assert.That(book.CategoryName, Is.EqualTo(category.Name));
        Assert.That(book.TotalCopies, Is.EqualTo(createDto.TotalCopies));
        Assert.That(book.AvailableCopies, Is.EqualTo(createDto.TotalCopies));
        Assert.That(book.Authors.Select(item => item.Id), Is.EqualTo([author.Id]));
        Assert.That(response.GetLocation(), Is.EqualTo($"{BaseUrl}/{book.Id}"));

        var fetchedBook = await GetBookAsync(book.Id);
        Assert.That(fetchedBook.Title, Is.EqualTo(createDto.Title));
        Assert.That(fetchedBook.AvailableCopies, Is.EqualTo(createDto.TotalCopies));
    }

    [Test]
    public async Task Create_ShouldReturnBadRequest_WhenTitleIsEmpty()
    {
        var category = await TestDataFactory.CreateCategoryAsync();
        var author = await TestDataFactory.CreateAuthorAsync();
        var createDto = new CreateBookDto
        {
            Title = string.Empty,
            TotalCopies = 3,
            CategoryId = category.Id,
            AuthorIds = [author.Id]
        };

        using var response = await PostAsync(createDto);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await response.AssertThatValidationErrorsContain(nameof(CreateBookDto.Title));
    }

    [TestCase(true, "Category with id")]
    [TestCase(false, "provided author ids")]
    public async Task Create_ShouldReturnBadRequest_WhenCategoryOrAuthorDoesNotExist(
        bool missingCategory,
        string problemDetail)
    {
        var category = await TestDataFactory.CreateCategoryAsync();
        var author = await TestDataFactory.CreateAuthorAsync();
        var createDto = new CreateBookDto
        {
            Title = "Some Title",
            TotalCopies = 3,
            CategoryId = missingCategory ? NonExistentId : category.Id,
            AuthorIds = [missingCategory ? author.Id : NonExistentId]
        };

        using var response = await PostAsync(createDto);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await response.AssertThatProblemDetailsContain(problemDetail);
    }

    [TestCase(1, 0)]
    [TestCase(4, 3)]
    public async Task Update_ShouldAdjustAvailableCopiesAndSaveUpdatedBook(int totalCopies, int availableCopies)
    {
        var category = await TestDataFactory.CreateCategoryAsync();
        var newCategory = await TestDataFactory.CreateCategoryAsync("Biography");
        var newAuthor = await TestDataFactory.CreateAuthorAsync("Jane");
        var book = await TestDataFactory.CreateBookAsync(category.Id, totalCopies: 2);
        var member = await TestDataFactory.CreateMemberAsync();
        await TestDataFactory.CreateLoanAsync(book.Id, member.Id);
        var updateDto = new UpdateBookDto
        {
            Title = "New Title",
            TotalCopies = totalCopies,
            CategoryId = newCategory.Id,
            AuthorIds = [newAuthor.Id]
        };

        using var response = await PutAsync(updateDto, book.Id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var updatedBook = await response.ReadPayloadAsync<ReadBookDto>();
        Assert.That(updatedBook, Is.Not.Null);
        Assert.That(updatedBook.Id, Is.EqualTo(book.Id));
        Assert.That(updatedBook.Title, Is.EqualTo(updateDto.Title));
        Assert.That(updatedBook.TotalCopies, Is.EqualTo(totalCopies));
        Assert.That(updatedBook.AvailableCopies, Is.EqualTo(availableCopies));
        Assert.That(updatedBook.CategoryName, Is.EqualTo(newCategory.Name));
        Assert.That(updatedBook.Authors.Select(author => author.Id), Is.EqualTo([newAuthor.Id]));

        var fetchedBook = await GetBookAsync(book.Id);
        Assert.That(fetchedBook.Title, Is.EqualTo(updateDto.Title));
        Assert.That(fetchedBook.TotalCopies, Is.EqualTo(totalCopies));
        Assert.That(fetchedBook.AvailableCopies, Is.EqualTo(availableCopies));
        Assert.That(fetchedBook.CategoryId, Is.EqualTo(newCategory.Id));
        Assert.That(fetchedBook.Authors.Select(author => author.Id), Is.EqualTo([newAuthor.Id]));
    }

    [Test]
    public async Task Update_ShouldReturnBadRequest_WhenTotalCopiesIsNegative()
    {
        var category = await TestDataFactory.CreateCategoryAsync();
        var book = await TestDataFactory.CreateBookAsync(category.Id);
        var updateDto = new UpdateBookDto
        {
            Title = book.Title,
            TotalCopies = -1,
            CategoryId = category.Id,
            AuthorIds = book.Authors.Select(author => author.Id).ToArray()
        };

        using var response = await PutAsync(updateDto, book.Id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await response.AssertThatValidationErrorsContain(nameof(UpdateBookDto.TotalCopies));
    }

    [Test]
    public async Task Update_ShouldReturnNotFound_WhenBookDoesNotExist()
    {
        var category = await TestDataFactory.CreateCategoryAsync();
        var author = await TestDataFactory.CreateAuthorAsync();
        var updateDto = new UpdateBookDto
        {
            Title = "Some Title",
            TotalCopies = 3,
            CategoryId = category.Id,
            AuthorIds = [author.Id]
        };

        using var response = await PutAsync(updateDto, NonExistentId);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await response.AssertThatProblemDetailsContain(NonExistentId.ToString());
    }

    [TestCase(true, "Category with Id")]
    [TestCase(false, "provided author ids")]
    public async Task Update_ShouldReturnBadRequest_WhenCategoryOrAuthorDoesNotExist(
        bool missingCategory,
        string problemDetail)
    {
        var category = await TestDataFactory.CreateCategoryAsync();
        var author = await TestDataFactory.CreateAuthorAsync();
        var book = await TestDataFactory.CreateBookAsync([author.Id], category.Id);
        var updateDto = new UpdateBookDto
        {
            Title = "New Title",
            TotalCopies = book.TotalCopies,
            CategoryId = missingCategory ? NonExistentId : category.Id,
            AuthorIds = [missingCategory ? author.Id : NonExistentId]
        };

        using var response = await PutAsync(updateDto, book.Id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await response.AssertThatProblemDetailsContain(problemDetail);
    }

    [Test]
    public async Task Update_ShouldReturnConflict_WhenTotalCopiesWouldBeBelowActiveLoanCount()
    {
        var category = await TestDataFactory.CreateCategoryAsync();
        var book = await TestDataFactory.CreateBookAsync(category.Id, totalCopies: 2);
        var member = await TestDataFactory.CreateMemberAsync();
        await TestDataFactory.CreateLoanAsync(book.Id, member.Id);
        var updateDto = new UpdateBookDto
        {
            Title = book.Title,
            TotalCopies = 0,
            CategoryId = category.Id,
            AuthorIds = book.Authors.Select(author => author.Id).ToArray()
        };

        using var response = await PutAsync(updateDto, book.Id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        await response.AssertThatProblemDetailsContain("below the number of currently active loans");
        var fetchedBook = await GetBookAsync(book.Id);
        Assert.That(fetchedBook.TotalCopies, Is.EqualTo(2));
        Assert.That(fetchedBook.AvailableCopies, Is.EqualTo(1));
    }

    [Test]
    public async Task Delete_ShouldReturnNoContentAndRemoveBook()
    {
        var category = await TestDataFactory.CreateCategoryAsync();
        var book = await TestDataFactory.CreateBookAsync(category.Id);

        using var response = await DeleteAsync(book.Id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        using var getResponse = await GetByIdAsync(book.Id);
        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Delete_ShouldReturnNotFound_WhenBookDoesNotExist()
    {
        using var response = await DeleteAsync(NonExistentId);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await response.AssertThatProblemDetailsContain(NonExistentId.ToString());
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Delete_ShouldReturnConflict_WhenBookHasALoan(bool returnLoan)
    {
        var category = await TestDataFactory.CreateCategoryAsync();
        var book = await TestDataFactory.CreateBookAsync(category.Id);
        var member = await TestDataFactory.CreateMemberAsync();
        var loan = await TestDataFactory.CreateLoanAsync(book.Id, member.Id);
        if (returnLoan)
        {
            using var returnResponse = await Client.PatchAsync($"/api/loans/{loan.Id}/return", null);
            await returnResponse.EnsureSuccessStatusCodeWithDetailAsync();
        }

        using var response = await DeleteAsync(book.Id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        await response.AssertThatProblemDetailsContain(book.Id.ToString());
        var fetchedBook = await GetBookAsync(book.Id);
        Assert.That(fetchedBook.Id, Is.EqualTo(book.Id));
    }

    private async Task<ReadBookDto> GetBookAsync(int id)
    {
        using var response = await GetByIdAsync(id);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var book = await response.ReadPayloadAsync<ReadBookDto>();
        Assert.That(book, Is.Not.Null);
        return book;
    }
}
