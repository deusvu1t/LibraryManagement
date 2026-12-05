using System.Net;

using ErrorOr;

using LibraryManagement.Api.CustomResults;
using LibraryManagement.Api.DTOs.Authors;
using LibraryManagement.Api.DTOs.Books;
using LibraryManagement.Api.DTOs.Loans;
using LibraryManagement.Api.RequestParameters;
using LibraryManagement.Api.RequestParameters.Enums;
using LibraryManagement.Api.Services.Contracts;
using LibraryManagement.IntegrationTests.Utils;

using Microsoft.AspNetCore.JsonPatch.SystemTextJson;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LibraryManagement.IntegrationTests;

[TestFixture]
internal class ControllerErrorTests : IntegrationTestBase
{
    protected override string DatabaseName => nameof(ControllerErrorTests);

    [TestCase(ErrorType.Validation, HttpStatusCode.BadRequest)]
    [TestCase(ErrorType.Unauthorized, HttpStatusCode.Unauthorized)]
    [TestCase(ErrorType.Forbidden, HttpStatusCode.Forbidden)]
    [TestCase(ErrorType.NotFound, HttpStatusCode.NotFound)]
    [TestCase(ErrorType.Conflict, HttpStatusCode.Conflict)]
    [TestCase(ErrorType.Failure, HttpStatusCode.InternalServerError)]
    [TestCase(ErrorType.Unexpected, HttpStatusCode.InternalServerError)]
    [TestCase((ErrorType)999, HttpStatusCode.InternalServerError)]
    public async Task GetAuthors_ShouldMapServiceErrorToProblemDetails(
        ErrorType errorType,
        HttpStatusCode expectedStatus)
    {
        var error = Error.Custom((int)errorType, "Authors.ListFailed", "Unable to list authors.");
        using var factory = WithService<IAuthorsService>(new FailingAuthorsService(error));
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/authors");

        await AssertProblemAsync(response, expectedStatus, error.Description);
    }

    [Test]
    public async Task CreateAuthor_ShouldReturnProblemDetails_WhenServiceFails()
    {
        var error = Error.Failure(description: "Unable to save the author.");
        using var factory = WithService<IAuthorsService>(new FailingAuthorsService(error));
        using var client = factory.CreateClient();
        var createDto = new CreateAuthorDto { FirstName = "Jane", LastName = "Doe" };

        using var response = await client.PostAsJsonAsync("/api/authors", createDto);

        await AssertProblemAsync(response, HttpStatusCode.InternalServerError, error.Description);
    }

    [Test]
    public async Task GetBooks_ShouldReturnProblemDetails_WhenServiceFails()
    {
        var error = Error.Failure(description: "Unable to list books.");
        using var factory = WithService<IBooksService>(new FailingBooksService(error));
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/books");

        await AssertProblemAsync(response, HttpStatusCode.InternalServerError, error.Description);
    }

    [Test]
    public async Task GetLoans_ShouldReturnProblemDetails_WhenServiceFails()
    {
        var error = Error.Failure(description: "Unable to list loans.");
        using var factory = WithService<ILoansService>(new FailingLoansService(error));
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/loans");

        await AssertProblemAsync(response, HttpStatusCode.InternalServerError, error.Description);
    }

    private WebApplicationFactory<Program> WithService<TService>(TService service) where TService : class
    {
        return Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TService>();
            services.AddSingleton(service);
        }));
    }

    private static async Task AssertProblemAsync(
        HttpResponseMessage response,
        HttpStatusCode expectedStatus,
        string expectedDetail)
    {
        Assert.That(response.StatusCode, Is.EqualTo(expectedStatus));
        var problem = await response.ReadPayloadAsync<ProblemDetails>();
        Assert.That(problem, Is.Not.Null);
        Assert.That(problem.Status, Is.EqualTo((int)expectedStatus));
        Assert.That(problem.Detail, Is.EqualTo(expectedDetail));
    }

    private sealed class FailingAuthorsService(Error error) : IAuthorsService
    {
        public Task<ErrorOr<PagedResult<ReadAuthorDto>>> GetAllAsync(PaginationParameters pagination)
            => Task.FromResult<ErrorOr<PagedResult<ReadAuthorDto>>>(error);

        public Task<ErrorOr<ReadAuthorDetailDto>> CreateAsync(CreateAuthorDto createDto)
            => Task.FromResult<ErrorOr<ReadAuthorDetailDto>>(error);

        public Task<ErrorOr<ReadAuthorDetailDto>> GetByIdAsync(int id)
            => throw new NotSupportedException();

        public Task<ErrorOr<ReadAuthorDetailDto>> UpdateAsync(int id, UpdateAuthorDto updateDto)
            => throw new NotSupportedException();

        public Task<ErrorOr<ReadAuthorDetailDto>> PatchAsync(int id, JsonPatchDocument<PatchAuthorDto> patchDocument)
            => throw new NotSupportedException();

        public Task<ErrorOr<Deleted>> DeleteAsync(int id)
            => throw new NotSupportedException();
    }

    private sealed class FailingBooksService(Error error) : IBooksService
    {
        public Task<ErrorOr<PagedResult<ReadBookDto>>> GetAllAsync(
            PaginationParameters pagination,
            BookFilteringParameters filteringParameters,
            SortingParameters<BookSortBy> sortingParameters)
            => Task.FromResult<ErrorOr<PagedResult<ReadBookDto>>>(error);

        public Task<ErrorOr<ReadBookDto>> GetByIdAsync(int id)
            => throw new NotSupportedException();

        public Task<ErrorOr<ReadBookDto>> CreateAsync(CreateBookDto createDto)
            => throw new NotSupportedException();

        public Task<ErrorOr<ReadBookDto>> UpdateAsync(int id, UpdateBookDto updateDto)
            => throw new NotSupportedException();

        public Task<ErrorOr<Deleted>> DeleteAsync(int id)
            => throw new NotSupportedException();
    }

    private sealed class FailingLoansService(Error error) : ILoansService
    {
        public Task<ErrorOr<PagedResult<ReadLoanDto>>> GetAllAsync(
            PaginationParameters pagination,
            LoanFilteringParameters filteringParameters,
            SortingParameters<LoanSortBy> sortingParameters)
            => Task.FromResult<ErrorOr<PagedResult<ReadLoanDto>>>(error);

        public Task<ErrorOr<ReadLoanDto>> GetByIdAsync(int id)
            => throw new NotSupportedException();

        public Task<ErrorOr<ReadLoanDto>> CreateAsync(CreateLoanDto createDto)
            => throw new NotSupportedException();

        public Task<ErrorOr<ReadLoanDto>> ReturnAsync(int id)
            => throw new NotSupportedException();
    }
}
