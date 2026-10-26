namespace Alumni.Network;

[RecordView(typeof(Member))]
public partial record MemberResponse
{

}

public static class MemberResponseMapper
{
    extension(MemberEntity member)
    {
        public MemberResponse ToMemberResponse() =>
        new()
        {
            MemberId = member.MemberId,
            FirstName = member.FirstName,
            LastName = member.LastName,
            MobileNo = member.MobileNo,
            Extension = member.Extension,
            Gender = member.Gender,
            DateOfBirth = member.DateOfBirth,
            Email = member.Email,
            Branch = member.Branch,
            CurrentAddress = member.CurrentAddress,
            CorrespondenceAddress = member.CorrespondenceAddress,
            AdmissionYear = member.AdmissionYear,
            PassingYear = member.PassingYear,
        };
    }
}
