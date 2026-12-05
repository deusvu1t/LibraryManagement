using System.Net;

using LibraryManagement.Api.Common;
using LibraryManagement.Api.DTOs.Loans;
using LibraryManagement.Api.DTOs.Members;
using LibraryManagement.IntegrationTests.Utils;

namespace LibraryManagement.IntegrationTests;

[TestFixture]
internal class MembersTests : IntegrationTestBase
{
    protected override string DatabaseName => nameof(MembersTests);
    protected override string BaseUrl => "/api/members";
    private const int NonExistentMemberId = 99;

    [TestCase("", new[] { true })]
    [TestCase("?status=inactive", new[] { false })]
    [TestCase("?status=all", new[] { true, false })]
    public async Task GetAll_ShouldFilterMembersByStatus(string query, bool[] expectedStatuses)
    {
        await TestDataFactory.CreateMemberAsync("Jane");
        var inactiveMember = await TestDataFactory.CreateMemberAsync("John");
        using var deleteResponse = await DeleteAsync(inactiveMember.Id);
        await deleteResponse.EnsureSuccessStatusCodeWithDetailAsync();

        using var response = await Client.GetAsync($"{BaseUrl}{query}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var members = await response.ReadPayloadAsync<List<ReadMemberDto>>();
        Assert.That(members, Is.Not.Null);
        Assert.That(members.Select(member => member.IsActive), Is.EqualTo(expectedStatuses));
        Assert.That(response.GetHeaderValue(ResponseHeaders.TotalCount), Is.EqualTo(expectedStatuses.Length.ToString()));
        Assert.That(response.GetHeaderValue(ResponseHeaders.TotalPages), Is.EqualTo("1"));
    }

    [TestCase(2, false)]
    [TestCase(3, true)]
    public async Task GetAll_ShouldRespectPaginationAndSetResponseHeaders(int pageNumber, bool isEmpty)
    {
        await TestDataFactory.CreateMemberAsync("Jane");
        var secondMember = await TestDataFactory.CreateMemberAsync("John");

        using var response = await Client.GetAsync($"{BaseUrl}?pageNumber={pageNumber}&pageSize=1");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var members = await response.ReadPayloadAsync<List<ReadMemberDto>>();
        Assert.That(members, Is.Not.Null);
        int[] expectedIds = isEmpty ? [] : [secondMember.Id];
        Assert.That(members.Select(member => member.Id), Is.EqualTo(expectedIds));
        Assert.That(response.GetHeaderValue(ResponseHeaders.TotalCount), Is.EqualTo("2"));
        Assert.That(response.GetHeaderValue(ResponseHeaders.TotalPages), Is.EqualTo("2"));
    }

    [Test]
    public async Task GetAll_ShouldReturnBadRequest_WhenStatusIsInvalid()
    {
        using var response = await Client.GetAsync($"{BaseUrl}?status=unknown");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await response.AssertThatProblemDetailsContain("Status must be active, inactive, or all.");
    }

    [Test]
    public async Task GetById_ShouldReturnMember()
    {
        var member = await TestDataFactory.CreateMemberAsync();

        using var response = await GetByIdAsync(member.Id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var fetchedMember = await response.ReadPayloadAsync<ReadMemberDto>();
        Assert.That(fetchedMember, Is.Not.Null);
        Assert.That(fetchedMember.Id, Is.EqualTo(member.Id));
        Assert.That(fetchedMember.FirstName, Is.EqualTo(member.FirstName));
        Assert.That(fetchedMember.LastName, Is.EqualTo(member.LastName));
        Assert.That(fetchedMember.IsActive, Is.True);
    }

    [Test]
    public async Task GetById_ShouldReturnNotFound_WhenMemberDoesNotExist()
    {
        using var response = await GetByIdAsync(NonExistentMemberId);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await response.AssertThatProblemDetailsContain(NonExistentMemberId.ToString());
    }

    [Test]
    public async Task GetLoans_ShouldReturnOnlyMembersLoans_InDescendingLoanDateOrder()
    {
        var member = await TestDataFactory.CreateMemberAsync();
        var otherMember = await TestDataFactory.CreateMemberAsync("John");
        var category = await TestDataFactory.CreateCategoryAsync();
        var book = await TestDataFactory.CreateBookAsync(category.Id);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var earlierLoan = await TestDataFactory.CreateLoanAsync(book.Id, member.Id, today.AddDays(-1));
        var laterLoan = await TestDataFactory.CreateLoanAsync(book.Id, member.Id, today);
        await TestDataFactory.CreateLoanAsync(book.Id, otherMember.Id, today);

        using var response = await Client.GetAsync($"{BaseUrl}/{member.Id}/loans");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var loans = await response.ReadPayloadAsync<List<ReadLoanDto>>();
        Assert.That(loans, Is.Not.Null);
        Assert.That(loans.Select(loan => loan.Id), Is.EqualTo([laterLoan.Id, earlierLoan.Id]));
        Assert.That(loans.Select(loan => loan.MemberFirstName), Has.All.EqualTo(member.FirstName));
        Assert.That(loans.Select(loan => loan.BookTitle), Has.All.EqualTo(book.Title));
    }

    [Test]
    public async Task GetLoans_ShouldReturnEmptyCollection_WhenMemberHasNoLoans()
    {
        var member = await TestDataFactory.CreateMemberAsync();

        using var response = await Client.GetAsync($"{BaseUrl}/{member.Id}/loans");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await response.ReadPayloadAsync<List<ReadLoanDto>>(), Is.Empty);
    }

    [Test]
    public async Task GetLoans_ShouldReturnNotFound_WhenMemberDoesNotExist()
    {
        using var response = await Client.GetAsync($"{BaseUrl}/{NonExistentMemberId}/loans");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await response.AssertThatProblemDetailsContain(NonExistentMemberId.ToString());
    }

    [Test]
    public async Task Create_ShouldReturnCreated_WithActiveMemberAndLocation()
    {
        var createDto = new CreateMemberDto { FirstName = "Jane", LastName = "Doe" };

        using var response = await PostAsync(createDto);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var member = await response.ReadPayloadAsync<ReadMemberDto>();
        Assert.That(member, Is.Not.Null);
        Assert.That(member.Id, Is.GreaterThan(0));
        Assert.That(member.FirstName, Is.EqualTo(createDto.FirstName));
        Assert.That(member.LastName, Is.EqualTo(createDto.LastName));
        Assert.That(member.IsActive, Is.True);
        Assert.That(response.GetLocation(), Is.EqualTo($"{BaseUrl}/{member.Id}"));

        using var getResponse = await GetByIdAsync(member.Id);
        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var fetchedMember = await getResponse.ReadPayloadAsync<ReadMemberDto>();
        Assert.That(fetchedMember, Is.Not.Null);
        Assert.That(fetchedMember.FirstName, Is.EqualTo(createDto.FirstName));
        Assert.That(fetchedMember.LastName, Is.EqualTo(createDto.LastName));
    }

    [Test]
    public async Task Create_ShouldReturnBadRequest_WhenFirstNameIsEmpty()
    {
        var createDto = new CreateMemberDto { FirstName = string.Empty, LastName = "Doe" };

        using var response = await PostAsync(createDto);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await response.AssertThatValidationErrorsContain(nameof(CreateMemberDto.FirstName));
    }

    [Test]
    public async Task Update_ShouldReturnUpdatedMember()
    {
        var member = await TestDataFactory.CreateMemberAsync();
        var updateDto = new UpdateMemberDto { FirstName = "Alice", LastName = "Smith" };

        using var response = await PutAsync(updateDto, member.Id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var updatedMember = await response.ReadPayloadAsync<ReadMemberDto>();
        Assert.That(updatedMember, Is.Not.Null);
        Assert.That(updatedMember.Id, Is.EqualTo(member.Id));
        Assert.That(updatedMember.FirstName, Is.EqualTo(updateDto.FirstName));
        Assert.That(updatedMember.LastName, Is.EqualTo(updateDto.LastName));

        using var getResponse = await GetByIdAsync(member.Id);
        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var fetchedMember = await getResponse.ReadPayloadAsync<ReadMemberDto>();
        Assert.That(fetchedMember, Is.Not.Null);
        Assert.That(fetchedMember.FirstName, Is.EqualTo(updateDto.FirstName));
        Assert.That(fetchedMember.LastName, Is.EqualTo(updateDto.LastName));
    }

    [Test]
    public async Task Update_ShouldReturnBadRequest_WhenLastNameIsEmpty()
    {
        var member = await TestDataFactory.CreateMemberAsync();
        var updateDto = new UpdateMemberDto { FirstName = "Jane", LastName = string.Empty };

        using var response = await PutAsync(updateDto, member.Id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await response.AssertThatValidationErrorsContain(nameof(UpdateMemberDto.LastName));
    }

    [Test]
    public async Task Update_ShouldReturnNotFound_WhenMemberDoesNotExist()
    {
        var updateDto = new UpdateMemberDto { FirstName = "Jane", LastName = "Doe" };

        using var response = await PutAsync(updateDto, NonExistentMemberId);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await response.AssertThatProblemDetailsContain(NonExistentMemberId.ToString());
    }

    [Test]
    public async Task Delete_ShouldReturnNoContentAndDeactivateMember()
    {
        var member = await TestDataFactory.CreateMemberAsync();

        using var response = await DeleteAsync(member.Id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        await AssertMemberActiveStatusAsync(member.Id, false);
    }

    [Test]
    public async Task Delete_ShouldReturnConflict_WhenMemberHasAnActiveLoan()
    {
        var member = await TestDataFactory.CreateMemberAsync();
        var category = await TestDataFactory.CreateCategoryAsync();
        var book = await TestDataFactory.CreateBookAsync(category.Id);
        await TestDataFactory.CreateLoanAsync(book.Id, member.Id);

        using var response = await DeleteAsync(member.Id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        await response.AssertThatProblemDetailsContain("active loans");
        await AssertMemberActiveStatusAsync(member.Id, true);
    }

    [Test]
    public async Task Delete_ShouldReturnNotFound_WhenMemberDoesNotExist()
    {
        using var response = await DeleteAsync(NonExistentMemberId);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await response.AssertThatProblemDetailsContain(NonExistentMemberId.ToString());
    }

    [Test]
    public async Task Restore_ShouldReturnNoContentAndReactivateMember()
    {
        var member = await TestDataFactory.CreateMemberAsync();
        using var deleteResponse = await DeleteAsync(member.Id);
        await deleteResponse.EnsureSuccessStatusCodeWithDetailAsync();
        await AssertMemberActiveStatusAsync(member.Id, false);

        using var response = await Client.PatchAsync($"{BaseUrl}/{member.Id}/restore", null);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        await AssertMemberActiveStatusAsync(member.Id, true);
    }

    [Test]
    public async Task Restore_ShouldReturnNotFound_WhenMemberDoesNotExist()
    {
        using var response = await Client.PatchAsync($"{BaseUrl}/{NonExistentMemberId}/restore", null);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await response.AssertThatProblemDetailsContain(NonExistentMemberId.ToString());
    }

    private async Task AssertMemberActiveStatusAsync(int memberId, bool isActive)
    {
        using var response = await GetByIdAsync(memberId);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var member = await response.ReadPayloadAsync<ReadMemberDto>();
        Assert.That(member, Is.Not.Null);
        Assert.That(member.IsActive, Is.EqualTo(isActive));
    }
}
