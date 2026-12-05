using Microsoft.AspNetCore.Http.HttpResults;

namespace LibraryManagement.Api.Errors;

public static class CategoryErrors
{
    public static ProblemHttpResult NotFound(int id) =>
        TypedResults.Problem(
            $"A category with Id {id} has not been found.",
            statusCode: StatusCodes.Status404NotFound);

    public static ProblemHttpResult NameAlreadyTaken(string name) =>
        TypedResults.Problem(
            detail: $"A category with Name {name} already exists.",
            statusCode: StatusCodes.Status409Conflict);

    public static ProblemHttpResult HasBooks(int id) =>
        TypedResults.Problem(
            detail: $"Cannot delete the category with Id {id}, " +
                    $"because it has books assigned. " +
                    $"Please remove or reassign the books first.",
            statusCode: StatusCodes.Status409Conflict);
}
