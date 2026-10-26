using Alumni.Network.Companies;
using Xunit;

namespace Alumni.Network.UnitTests.Companies;

public sealed class CompanyResponseMapperTests
{
    [Fact]
    public void ToCompanyResponse_WhenCompanyHasValues_PreservesAllExposedFields()
    {
        var member = MemberTestData.ValidAddMember().ToMember() with { Id = 17 };
        var company = new CompanyEntity
        {
            Id = 42,
            MemberId = member.Id,
            Member = member,
            CompanyId = Guid.Parse("cf3a4b49-7b78-4bd2-b51c-5ea3a428f99a"),
            CompanyName = "Alumni Systems",
            Designation = "Software Engineer",
            YearOfJoining = 2023,
            AnnualSalary = 1234567
        };

        var response = company.ToCompanyResponse();

        Assert.Equal(company.CompanyId, response.CompanyId);
        Assert.Equal(company.CompanyName, response.CompanyName);
        Assert.Equal(company.Designation, response.Designation);
        Assert.Equal(company.YearOfJoining, response.YearOfJoining);
        Assert.Equal(company.AnnualSalary, response.AnnualSalary);
    }
}
