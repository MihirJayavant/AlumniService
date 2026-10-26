namespace Alumni.Network.Companies;

public record CompanyResponse : Company
{

}

public static class CompanyResponseMapper
{
    extension(CompanyEntity company)
    {
        public CompanyResponse ToCompanyResponse() =>
        new()
        {
            CompanyId = company.CompanyId,
            CompanyName = company.CompanyName,
            Designation = company.Designation,
            YearOfJoining = company.YearOfJoining,
            AnnualSalary = company.AnnualSalary,
        };
    }
}
