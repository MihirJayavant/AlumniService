namespace Alumni.Network.Companies;

[RecordView(typeof(Company))]
public partial record CompanyEntity : IEntity
{
    public required int Id { get; init; }
    public required int MemberId { get; init; }
    public required MemberEntity Member { get; init; }
}
