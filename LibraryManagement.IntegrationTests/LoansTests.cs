using System.Net;

using LibraryManagement.Api.Common;
using LibraryManagement.Api.DTOs.Books;
using LibraryManagement.Api.DTOs.Loans;
using LibraryManagement.Api.Entities;
using LibraryManagement.IntegrationTests.Utils;

namespace LibraryManagement.IntegrationTests;

[TestFixture]
internal class LoansTests : IntegrationTestBase
{
    protected override string DatabaseName => nameof(LoansTests);
    protected override string BaseUrl => "/api/loans";
    private const int NonExistentId = 99;

    [Test]
    public async Task GetAll_ShouldReturnEmptyCollection_WhenNoLoansExist()
    {
        using var response = await GetAllAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await response.ReadPayloadAsync<List<ReadLoanDto>>(), Is.Empty);
        Assert.That(response.GetHeaderValue(ResponseHeaders.TotalCount), Is.EqualTo("0"));
        Assert.That(response.GetHeaderValue(ResponseHeaders.TotalPages), Is.EqualTo("0"));
    }

    [Test]
    public async Task GetAll_ShouldFilterByBookAndMember_AndRespectSortingAndPagination()
    {
        var category = await TestDataFactory.CreateCategoryAsync();
        var book = await TestDataFactory.CreateBookAsync(category.Id);
        var otherBook = await TestDataFactory.CreateBookAsync(category.Id, "Other Book");
        var member = await TestDataFactory.CreateMemberAsync();
        var otherMember = await TestDataFactory.CreateMemberAsync("John");
        var today = DateOnly.FromDateTime(DateTime.Today);
        var firstLoan = await TestDataFactory.CreateLoanAsync(book.Id, member.Id, today, today.AddDays(1));
        await TestDataFactory.CreateLoanAsync(book.Id, member.Id, today.AddDays(-1), today.AddDays(7));
        await TestDataFactory.CreateLoanAsync(book.Id, otherMember.Id, today);
        await TestDataFactory.CreateLoanAsync(otherBook.Id, member.Id, today);

        using var response = await Client.GetAsync(
            $"{BaseUrl}?bookId={book.Id}&memberId={member.Id}" +
            "&sortBy=DueDate&sortDirection=Desc&pageNumber=2&pageSize=1");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var loans = await response.ReadPayloadAsync<List<ReadLoanDto>>();
        Assert.That(loans, Is.Not.Null);
        Assert.That(loans.Select(loan => loan.Id), Is.EqualTo([firstLoan.Id]));
        Assert.That(response.GetHeaderValue(ResponseHeaders.TotalCount), Is.EqualTo("2"));
        Assert.That(response.GetHeaderValue(ResponseHeaders.TotalPages), Is.EqualTo("2"));
    }

    [TestCase(LoanStatus.Active)]
    [TestCase(LoanStatus.Overdue)]
    [TestCase(LoanStatus.Returned)]
    public async Task GetAll_ShouldReturnOnlyLoansWithRequestedStatus(LoanStatus status)
    {
        var category = await TestDataFactory.CreateCategoryAsync();
        var book = await TestDataFactory.CreateBookAsync(category.Id);
        var member = await TestDataFactory.CreateMemberAsync();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var activeLoan = await TestDataFactory.CreateLoanAsync(book.Id, member.Id, today);
        var overdueLoan = await TestDataFactory.CreateLoanAsync(book.Id, member.Id, today.AddDays(-14), today.AddDays(-1));
        var returnedLoan = await TestDataFactory.CreateLoanAsync(book.Id, member.Id, today);
        using var returnResponse = await ReturnLoanAsync(returnedLoan.Id);
        await returnResponse.EnsureSuccessStatusCodeWithDetailAsync();

        int expectedId = status switch
        {
            LoanStatus.Active => activeLoan.Id,
            LoanStatus.Overdue => overdueLoan.Id,
            LoanStatus.Returned => returnedLoan.Id,
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };

        using var response = await Client.GetAsync($"{BaseUrl}?loanStatus={status}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var loans = await response.ReadPayloadAsync<List<ReadLoanDto>>();
        Assert.That(loans, Is.Not.Null);
        Assert.That(loans.Select(loan => loan.Id), Is.EqualTo([expectedId]));
        Assert.That(loans.Select(loan => loan.Status), Is.EqualTo([status]));
        Assert.That(response.GetHeaderValue(ResponseHeaders.TotalCount), Is.EqualTo("1"));
    }

    [Test]
    public async Task GetById_ShouldReturnLoanWithBookAndMemberDetails()
    {
        var category = await TestDataFactory.CreateCategoryAsync();
        var book = await TestDataFactory.CreateBookAsync(category.Id);
        var member = await TestDataFactory.CreateMemberAsync();
        var loan = await TestDataFactory.CreateLoanAsync(book.Id, member.Id);

        using var response = await GetByIdAsync(loan.Id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var fetchedLoan = await response.ReadPayloadAsync<ReadLoanDto>();
        Assert.That(fetchedLoan, Is.Not.Null);
        Assert.That(fetchedLoan.Id, Is.EqualTo(loan.Id));
        Assert.That(fetchedLoan.BookId, Is.EqualTo(book.Id));
        Assert.That(fetchedLoan.BookTitle, Is.EqualTo(book.Title));
        Assert.That(fetchedLoan.MemberId, Is.EqualTo(member.Id));
        Assert.That(fetchedLoan.MemberFirstName, Is.EqualTo(member.FirstName));
        Assert.That(fetchedLoan.MemberLastName, Is.EqualTo(member.LastName));
        Assert.That(fetchedLoan.LoanDate, Is.EqualTo(loan.LoanDate));
        Assert.That(fetchedLoan.DueDate, Is.EqualTo(loan.DueDate));
    }

    [Test]
    public async Task GetById_ShouldReturnNotFound_WhenLoanDoesNotExist()
    {
        using var response = await GetByIdAsync(NonExistentId);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await response.AssertThatProblemDetailsContain(NonExistentId.ToString());
    }

    [Test]
    public async Task Create_ShouldReturnCreatedAndDecreaseAvailableCopies()
    {
        var category = await TestDataFactory.CreateCategoryAsync();
        var book = await TestDataFactory.CreateBookAsync(category.Id);
        var member = await TestDataFactory.CreateMemberAsync();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var createDto = new CreateLoanDto
        {
            BookId = book.Id,
            MemberId = member.Id,
            LoanDate = today,
            DueDate = today.AddDays(14)
        };

        using var response = await PostAsync(createDto);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var loan = await response.ReadPayloadAsync<ReadLoanDto>();
        Assert.That(loan, Is.Not.Null);
        Assert.That(loan.Id, Is.GreaterThan(0));
        Assert.That(loan.BookId, Is.EqualTo(book.Id));
        Assert.That(loan.BookTitle, Is.EqualTo(book.Title));
        Assert.That(loan.MemberId, Is.EqualTo(member.Id));
        Assert.That(loan.MemberFirstName, Is.EqualTo(member.FirstName));
        Assert.That(loan.MemberLastName, Is.EqualTo(member.LastName));
        Assert.That(loan.LoanDate, Is.EqualTo(createDto.LoanDate));
        Assert.That(loan.DueDate, Is.EqualTo(createDto.DueDate));
        Assert.That(loan.Status, Is.EqualTo(LoanStatus.Active));
        Assert.That(loan.ReturnDate, Is.Null);
        Assert.That(response.GetLocation(), Is.EqualTo($"{BaseUrl}/{loan.Id}"));

        using var getResponse = await GetByIdAsync(loan.Id);
        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await getResponse.ReadPayloadAsync<ReadLoanDto>(), Is.EqualTo(loan));
        await AssertAvailableCopiesAsync(book.Id, book.TotalCopies - 1);
    }

    [Test]
    public async Task Create_ShouldReturnBadRequest_WhenLoanDateIsAfterDueDate()
    {
        var category = await TestDataFactory.CreateCategoryAsync();
        var book = await TestDataFactory.CreateBookAsync(category.Id);
        var member = await TestDataFactory.CreateMemberAsync();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var createDto = new CreateLoanDto
        {
            BookId = book.Id,
            MemberId = member.Id,
            LoanDate = today,
            DueDate = today.AddDays(-1)
        };

        using var response = await PostAsync(createDto);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await response.AssertThatProblemDetailsContain("Due date must be after loan date");
        await AssertAvailableCopiesAsync(book.Id, book.TotalCopies);
    }

    [TestCase(true, "book")]
    [TestCase(false, "member")]
    public async Task Create_ShouldReturnBadRequest_WhenBookOrMemberDoesNotExist(bool missingBook, string resource)
    {
        var category = await TestDataFactory.CreateCategoryAsync();
        var book = await TestDataFactory.CreateBookAsync(category.Id);
        var member = await TestDataFactory.CreateMemberAsync();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var createDto = new CreateLoanDto
        {
            BookId = missingBook ? NonExistentId : book.Id,
            MemberId = missingBook ? member.Id : NonExistentId,
            LoanDate = today,
            DueDate = today.AddDays(14)
        };

        using var response = await PostAsync(createDto);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await response.AssertThatProblemDetailsContain($"{resource} with Id {NonExistentId}");
        await AssertAvailableCopiesAsync(book.Id, book.TotalCopies);
    }

    [Test]
    public async Task Create_ShouldReturnConflict_WhenNoCopiesAreAvailable()
    {
        var category = await TestDataFactory.CreateCategoryAsync();
        var book = await TestDataFactory.CreateBookAsync(category.Id, totalCopies: 1);
        var member = await TestDataFactory.CreateMemberAsync();
        var otherMember = await TestDataFactory.CreateMemberAsync("John");
        await TestDataFactory.CreateLoanAsync(book.Id, member.Id);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var createDto = new CreateLoanDto
        {
            BookId = book.Id,
            MemberId = otherMember.Id,
            LoanDate = today,
            DueDate = today.AddDays(14)
        };

        using var response = await PostAsync(createDto);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        await response.AssertThatProblemDetailsContain("no available copies");
        await AssertAvailableCopiesAsync(book.Id, 0);
    }

    [Test]
    public async Task Create_ShouldReturnConflict_WhenMemberIsInactive()
    {
        var category = await TestDataFactory.CreateCategoryAsync();
        var book = await TestDataFactory.CreateBookAsync(category.Id);
        var member = await TestDataFactory.CreateMemberAsync();
        using var deleteResponse = await Client.DeleteAsync($"/api/members/{member.Id}");
        await deleteResponse.EnsureSuccessStatusCodeWithDetailAsync();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var createDto = new CreateLoanDto
        {
            BookId = book.Id,
            MemberId = member.Id,
            LoanDate = today,
            DueDate = today.AddDays(14)
        };

        using var response = await PostAsync(createDto);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        await response.AssertThatProblemDetailsContain("inactive");
        await AssertAvailableCopiesAsync(book.Id, book.TotalCopies);
    }

    [Test]
    public async Task Return_ShouldSetReturnDateAndRestoreAvailableCopies()
    {
        var category = await TestDataFactory.CreateCategoryAsync();
        var book = await TestDataFactory.CreateBookAsync(category.Id, totalCopies: 1);
        var member = await TestDataFactory.CreateMemberAsync();
        var loan = await TestDataFactory.CreateLoanAsync(book.Id, member.Id);
        await AssertAvailableCopiesAsync(book.Id, 0);
        var requestDate = DateOnly.FromDateTime(DateTime.Today);

        using var response = await ReturnLoanAsync(loan.Id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var returnedLoan = await response.ReadPayloadAsync<ReadLoanDto>();
        Assert.That(returnedLoan, Is.Not.Null);
        Assert.That(returnedLoan.Id, Is.EqualTo(loan.Id));
        Assert.That(returnedLoan.Status, Is.EqualTo(LoanStatus.Returned));
        Assert.That(returnedLoan.ReturnDate, Is.Not.Null);
        Assert.That(returnedLoan.ReturnDate.Value, Is.InRange(requestDate, DateOnly.FromDateTime(DateTime.Today)));

        using var getResponse = await GetByIdAsync(loan.Id);
        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await getResponse.ReadPayloadAsync<ReadLoanDto>(), Is.EqualTo(returnedLoan));
        await AssertAvailableCopiesAsync(book.Id, 1);
    }

    [Test]
    public async Task Return_ShouldReturnNotFound_WhenLoanDoesNotExist()
    {
        using var response = await ReturnLoanAsync(NonExistentId);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await response.AssertThatProblemDetailsContain(NonExistentId.ToString());
    }

    [Test]
    public async Task Return_ShouldReturnConflict_WhenLoanHasAlreadyBeenReturned()
    {
        var category = await TestDataFactory.CreateCategoryAsync();
        var book = await TestDataFactory.CreateBookAsync(category.Id, totalCopies: 1);
        var member = await TestDataFactory.CreateMemberAsync();
        var loan = await TestDataFactory.CreateLoanAsync(book.Id, member.Id);
        using var firstResponse = await ReturnLoanAsync(loan.Id);
        await firstResponse.EnsureSuccessStatusCodeWithDetailAsync();

        using var response = await ReturnLoanAsync(loan.Id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        await response.AssertThatProblemDetailsContain("already been returned");
        await AssertAvailableCopiesAsync(book.Id, 1);
    }

    private async Task<HttpResponseMessage> ReturnLoanAsync(int id)
    {
        return await Client.PatchAsync($"{BaseUrl}/{id}/return", null);
    }

    private async Task AssertAvailableCopiesAsync(int bookId, int expectedCopies)
    {
        using var response = await Client.GetAsync($"/api/books/{bookId}");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var book = await response.ReadPayloadAsync<ReadBookDto>();
        Assert.That(book, Is.Not.Null);
        Assert.That(book.AvailableCopies, Is.EqualTo(expectedCopies));
    }
}
