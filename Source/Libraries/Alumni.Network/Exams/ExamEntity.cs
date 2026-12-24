namespace Alumni.Network.Exams;

[RecordView(typeof(Exam))]
public partial record ExamEntity : IEntity
{
    public required int Id { get; init; }
    public int MemberId { get; set; }
    public MemberEntity Member { get; set; } = default!;
}
