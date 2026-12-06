using LibraryManagement.Api.Entities;
using LibraryManagement.Api.RequestParameters;
using LibraryManagement.Api.RequestParameters.Enums;

namespace LibraryManagement.Api.Extensions;

public static class LoanQueryableExtensions
{
    public static IQueryable<Loan> ApplyFiltering(
        this IQueryable<Loan> query,
        LoanFilteringParameters loanFilteringParameters)
    {
        if (loanFilteringParameters.BookId is not null)
        {
            query = query.Where(
                loan => loan.BookId == loanFilteringParameters.BookId);
        }

        if (loanFilteringParameters.MemberId is not null)
        {
            query = query.Where(
                loan => loan.MemberId == loanFilteringParameters.MemberId);
        }

        if (loanFilteringParameters.LoanStatus is not null)
        {
            query = loanFilteringParameters.LoanStatus switch
            {
                LoanStatus.Returned =>
                    query.Where(loan => loan.ReturnDate != null),
                LoanStatus.Overdue =>
                    query.Where(loan => loan.ReturnDate == null &&
                                        loan.DueDate < DateOnly.FromDateTime(DateTime.Today)),
                LoanStatus.Active =>
                    query.Where(loan => loan.ReturnDate == null &&
                                        loan.DueDate >= DateOnly.FromDateTime(DateTime.Today)),
                _ => query
            };
        }

        return query;
    }

    public static IOrderedQueryable<Loan> ApplySorting(
        this IQueryable<Loan> query,
        SortingParameters<LoanSortBy> sortingParameters)
    {
        IOrderedQueryable<Loan> orderedQuery = sortingParameters.SortBy switch
        {
            LoanSortBy.DueDate => sortingParameters.SortDirection == SortDirection.Acs ?
                query.OrderBy(loan => loan.DueDate) :
                query.OrderByDescending(loan => loan.DueDate),

            LoanSortBy.LoanDate => sortingParameters.SortDirection == SortDirection.Acs ?
                query.OrderBy(loan => loan.LoanDate) :
                query.OrderByDescending(loan => loan.LoanDate),

            _ => query.OrderBy(loan => loan.Id)
        };

        return orderedQuery.ThenBy(loan => loan.Id);
    }
}
