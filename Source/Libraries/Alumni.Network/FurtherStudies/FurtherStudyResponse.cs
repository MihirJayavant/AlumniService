namespace Alumni.Network.FurtherStudies;

[RecordView(typeof(FurtherStudy))]
public sealed partial record FurtherStudyResponse;

public static class FurtherStudyResponseMapper
{
    extension(FurtherStudyEntity furtherStudy)
    {
        public FurtherStudyResponse ToFurtherStudyResponse() =>
        new()
        {
            FurtherStudyId = furtherStudy.FurtherStudyId,
            InstituteName = furtherStudy.InstituteName,
            Degree = furtherStudy.Degree,
            AdmissionYear = furtherStudy.AdmissionYear,
            PassingYear = furtherStudy.PassingYear,
            Country = furtherStudy.Country,
            City = furtherStudy.City,
        };
    }
}
