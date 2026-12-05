using LibraryManagement.Api.DTOs.Authors;
using LibraryManagement.Api.Validators.Authors;

namespace LibraryManagement.UnitTests.Validators.Authors;

[TestFixture]
internal class CreateAuthorDtoValidatorTests
{
    private readonly CreateAuthorDtoValidator _validator = new();

    [TestCase(null)]
    [TestCase(-2000)]
    [TestCase(1980)]
    [TestCase(2026)]
    public async Task Validate_ShouldAcceptValidAuthor(int? yearOfBirth)
    {
        var dto = new CreateAuthorDto
        {
            FirstName = new string('A', 50),
            LastName = new string('B', 50),
            YearOfBirth = yearOfBirth
        };

        var result = await _validator.ValidateAsync(dto);

        Assert.That(result.Errors, Is.Empty);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase(" ")]
    public async Task Validate_ShouldRejectMissingNames(string? name)
    {
        var dto = new CreateAuthorDto { FirstName = name!, LastName = name! };

        var result = await _validator.ValidateAsync(dto);

        Assert.That(result.Errors.Select(error => error.PropertyName),
            Is.EquivalentTo(new[] { nameof(CreateAuthorDto.FirstName), nameof(CreateAuthorDto.LastName) }));
    }

    [Test]
    public async Task Validate_ShouldRejectNamesLongerThan50Characters()
    {
        var name = new string('A', 51);
        var dto = new CreateAuthorDto { FirstName = name, LastName = name };

        var result = await _validator.ValidateAsync(dto);

        Assert.That(result.Errors.Select(error => error.PropertyName),
            Is.EquivalentTo(new[] { nameof(CreateAuthorDto.FirstName), nameof(CreateAuthorDto.LastName) }));
    }

    [TestCase(-2001)]
    [TestCase(2027)]
    public async Task Validate_ShouldRejectYearOfBirthOutsideAllowedRange(int yearOfBirth)
    {
        var dto = new CreateAuthorDto { FirstName = "Jane", LastName = "Doe", YearOfBirth = yearOfBirth };

        var result = await _validator.ValidateAsync(dto);

        Assert.That(result.Errors.Select(error => error.PropertyName),
            Is.EqualTo(new[] { nameof(CreateAuthorDto.YearOfBirth) }));
    }
}
