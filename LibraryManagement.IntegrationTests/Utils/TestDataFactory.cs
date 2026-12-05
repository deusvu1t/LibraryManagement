using LibraryManagement.Api.DTOs.Authors;
using LibraryManagement.Api.DTOs.Books;
using LibraryManagement.Api.DTOs.Categories;
using LibraryManagement.Api.DTOs.Loans;
using LibraryManagement.Api.DTOs.Members;

namespace LibraryManagement.IntegrationTests.Utils;

internal class TestDataFactory
{
    private readonly HttpClient _client;

    public TestDataFactory(HttpClient client)
    {
        _client = client;
    }

    public async Task<ReadAuthorDetailDto> CreateAuthorAsync(
        string firstName = "John",
        string lastName = "Doe",
        int yearOfBirth = 1980)
    {
        var createAuthorDto = new CreateAuthorDto
        {
            FirstName = firstName,
            LastName = lastName,
            YearOfBirth = yearOfBirth
        };

        var createAuthorResponse = await _client.PostAsJsonAsync("api/authors", createAuthorDto);
        await createAuthorResponse.EnsureSuccessStatusCodeWithDetailAsync();
        var createdAuthor = await createAuthorResponse.ReadPayloadAsync<ReadAuthorDetailDto>();

        return createdAuthor!;
    }

    public async Task<ReadBookDto> CreateBookAsync(
        int[] authorIds,
        int categoryId,
        string title = "Some Title",
        int totalCopies = 3)
    {
        var createBookDto = new CreateBookDto
        {
            Title = title,
            TotalCopies = totalCopies,
            AuthorIds = authorIds,
            CategoryId = categoryId
        };

        var createBookResponse = await _client.PostAsJsonAsync("api/books", createBookDto);

        await createBookResponse.EnsureSuccessStatusCodeWithDetailAsync();

        var createdBook = await createBookResponse.ReadPayloadAsync<ReadBookDto>();

        return createdBook!;
    }

    public async Task<ReadBookDto> CreateBookAsync(
        int categoryId,
        string title = "Some Title",
        int totalCopies = 3)
    {
        var author = await CreateAuthorAsync();

        return await CreateBookAsync(
            [author!.Id],
            categoryId,
            title,
            totalCopies);
    }

    public async Task<ReadCategoryDto> CreateCategoryAsync(string name = "History")
    {
        using var response = await _client.PostAsJsonAsync("/api/categories", new CreateCategoryDto { Name = name });
        await response.EnsureSuccessStatusCodeWithDetailAsync();
        return (await response.ReadPayloadAsync<ReadCategoryDto>())!;
    }

    public async Task<ReadMemberDto> CreateMemberAsync(string firstName = "Jane", string lastName = "Doe")
    {
        var createDto = new CreateMemberDto { FirstName = firstName, LastName = lastName };

        using var response = await _client.PostAsJsonAsync("/api/members", createDto);
        await response.EnsureSuccessStatusCodeWithDetailAsync();
        return (await response.ReadPayloadAsync<ReadMemberDto>())!;
    }

    public async Task<ReadLoanDto> CreateLoanAsync(
        int bookId,
        int memberId,
        DateOnly? loanDate = null,
        DateOnly? dueDate = null)
    {
        var startDate = loanDate ?? DateOnly.FromDateTime(DateTime.Today);
        var createDto = new CreateLoanDto
        {
            BookId = bookId,
            MemberId = memberId,
            LoanDate = startDate,
            DueDate = dueDate ?? startDate.AddDays(14)
        };

        using var response = await _client.PostAsJsonAsync("/api/loans", createDto);
        await response.EnsureSuccessStatusCodeWithDetailAsync();
        return (await response.ReadPayloadAsync<ReadLoanDto>())!;
    }
}
