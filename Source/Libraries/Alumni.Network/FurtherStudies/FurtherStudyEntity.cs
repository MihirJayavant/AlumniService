namespace Alumni.Network.FurtherStudies;

[RecordView(typeof(FurtherStudy))]
public partial record FurtherStudyEntity : IEntity
{
    public required int Id { get; init; }
    public int MemberId { get; set; }
    public MemberEntity Member { get; set; } = default!;
}
