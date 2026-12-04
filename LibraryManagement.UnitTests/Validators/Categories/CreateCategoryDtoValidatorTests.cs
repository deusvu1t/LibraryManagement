using LibraryManagement.Api.DTOs.Categories;
using LibraryManagement.Api.Validators.Categories;

namespace LibraryManagement.UnitTests.Validators.Categories;

[TestFixture]
internal class CreateCategoryDtoValidatorTests
{
    private readonly CreateCategoryDtoValidator _cut = new();

    [Test]
    public async Task ShouldReturnTrue_IfNameIsCorrect()
    {
        var dto = new CreateCategoryDto { Name = "Fiction" };

        var result = await _cut.ValidateAsync(dto);

        Assert.That(result.IsValid, Is.True);
    }

    [Test]
    public async Task ShouldReturnFalse_IfNameIsEmpty()
    {
        var dto = new CreateCategoryDto { Name = string.Empty };

        var result = await _cut.ValidateAsync(dto);

        Assert.That(result.IsValid, Is.False);
    }

    [Test]
    public async Task ShouldReturnFalse_IfNameIsTooLong()
    {
        var dto = new CreateCategoryDto
        {
            Name = "VeryLongName_________________________________________________________________"
        };

        var result = await _cut.ValidateAsync(dto);

        Assert.That(result.IsValid, Is.False);
    }
}
