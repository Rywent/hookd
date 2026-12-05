using Hookd.Application.DTOs.Requests;
using Hookd.Application.Validators;

namespace Hookd.Tests.Unit.Validators;

public class PaginationRequestValidatorTests
{
    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(10, true)]
    public void Validate_ShouldAcceptOnlyPositiveNumbers(int page, bool expectedIsValid)
    {
        var validator = new PaginationRequestValidator();

        var request = new PaginationRequest
        {
            Page = page,
            PageSize = 1,
        };
        
        var result = validator.Validate(request);
        
        Assert.Equal(expectedIsValid, result.IsValid);

        if (!expectedIsValid)
        {
            var error = Assert.Single(result.Errors);
            Assert.Equal(nameof(PaginationRequest.Page), error.PropertyName);
        }
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(PaginationRequest.MaxPageSize, true)]
    [InlineData(PaginationRequest.MaxPageSize + 1, false)]
    public void Validate_ShouldAcceptOnlyPageSizesWithinRange(int pageSize, bool expectedIsValid)
    {
        var validator = new PaginationRequestValidator();

        var request = new PaginationRequest
        {
            Page = 1,
            PageSize = pageSize,
        };
        
        var result = validator.Validate(request);
        
        Assert.Equal(expectedIsValid, result.IsValid);
        
        if (!expectedIsValid)
        {
            var error = Assert.Single(result.Errors);
            Assert.Equal(nameof(PaginationRequest.PageSize), error.PropertyName);
        }
    }


    [Theory]
    [InlineData(1, PaginationRequest.MaxPageSize, true)]
    [InlineData(10, PaginationRequest.MaxPageSize, true)]
    [InlineData(int.MaxValue, 1, true)]
    [InlineData(int.MaxValue, PaginationRequest.MaxPageSize, false)]
    [InlineData(21_474_837, 100, true)]
    [InlineData(21_474_838, 100, false)]
    public void Validate_ShouldRejectSkipExceedingIntMaxValue(int page, int pageSize, bool expectedIsValid)
    {
        var validator = new PaginationRequestValidator();

        var request = new PaginationRequest
        {
            Page = page,
            PageSize = pageSize,
        };
        
        var result = validator.Validate(request);
        
        Assert.Equal(expectedIsValid, result.IsValid);

        if (!expectedIsValid)
        {
            var error = Assert.Single(result.Errors);

            Assert.Equal(nameof(PaginationRequest.Page), error.PropertyName);
            Assert.Equal("Requested page is too large.", error.ErrorMessage);
        }
    }
}